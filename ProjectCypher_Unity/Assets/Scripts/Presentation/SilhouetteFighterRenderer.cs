using System.Collections.Generic;
using ProjectCypher.Combat;
using ProjectCypher.Import;
using UnityEngine;
using UnityEngine.Rendering;

namespace ProjectCypher.Presentation
{
    /// <summary>
    /// Complete XML-driven silhouette renderer for Shadow Fight 2 models:
    /// - Evaluates all 67 base skeleton nodes + 8 extra Nunchaku nodes (indices 67..74).
    /// - Resolves skeleton.xml edges (82 capsules in body.xml + 2 in head.xml reference skeleton.xml edges).
    /// - Evaluates MacroNodes before cloth nodes and relaxes cloth nodes along their XML edge lengths.
    /// - Renders rounded capsule endcaps, triangles, and weapon blade trail with zero per-frame GC allocations.
    /// </summary>
    public class SilhouetteFighterRenderer : MonoBehaviour, IFighterAnimator
    {
        private const float ModelScale = 1f / 110f;

        private static readonly string[] ExtraNunchakuNodeNames =
        {
            "Nunchaka2-Weapon-Node2_1",
            "Nunchaka2-Weapon-Node1_1",
            "Nunchaka2-Weapon-Node3_1",
            "Nunchaka2-Weapon-Node4_1",
            "Nunchaka2-Weapon-Node2_2",
            "Nunchaka2-Weapon-Node1_2",
            "Nunchaka2-Weapon-Node3_2",
            "Nunchaka2-Weapon-Node4_2"
        };

        private XmlModelData _skeleton;
        private readonly List<XmlModelData> _bodyParts = new List<XmlModelData>();
        private readonly List<XmlModelData> _weaponPartsList = new List<XmlModelData>(1);
        private XmlModelData _weaponPart;
        private readonly Dictionary<string, BinaryAnimationClip> _clips = new Dictionary<string, BinaryAnimationClip>();
        private readonly Dictionary<string, RigEdgeDef> _mergedEdges = new Dictionary<string, RigEdgeDef>();

        private readonly Dictionary<string, Vector3> _nodePos = new Dictionary<string, Vector3>(256);
        private readonly Dictionary<string, Vector3> _prevClipNodePos = new Dictionary<string, Vector3>(128);

        private Mesh _bodyMesh;
        private Mesh _weaponMesh;
        private MeshRenderer _bodyRenderer;
        private MeshRenderer _weaponRenderer;
        private TrailRenderer _weaponTrail;
        private Transform _weaponTipAnchor;

        private readonly List<Vector3> _verts = new List<Vector3>(2048);
        private readonly List<int> _tris = new List<int>(4096);

        private WeaponType _equippedWeapon = WeaponType.Katana;
        private string _activeClipKey = "stance_idle";
        private string _prevClipKey = "stance_idle";
        private FighterActionState _lastActionState = FighterActionState.Idle;
        private int _lastMoveFrame;
        private float _blendFactor = 1f;
        private float _stateAnimClock;
        private float _prevClipFrame;
        private float _flashTimer;
        private Vector3 _lastPos;

        private Color _bodyColor = new Color(0.05f, 0.05f, 0.07f, 1f);
        private Color _weaponColor = new Color(0.14f, 0.14f, 0.18f, 1f);

        public void Initialize(string resourceBase = "SF2", WeaponType weapon = WeaponType.Katana)
        {
            EnsureMeshObjects();

            var skelTxt = Resources.Load<TextAsset>($"{resourceBase}/models/skeleton");
            if (skelTxt != null) _skeleton = XmlModelParser.Parse(skelTxt.text);

            _bodyParts.Clear();
            foreach (var part in new[] { "body", "head" })
            {
                var txt = Resources.Load<TextAsset>($"{resourceBase}/models/{part}");
                if (txt != null) _bodyParts.Add(XmlModelParser.Parse(txt.text));
            }

            LoadAllAnimations(resourceBase);
            SetWeapon(weapon, resourceBase);
        }

        public void SetWeapon(WeaponType weapon, string resourceBase = "SF2")
        {
            _equippedWeapon = weapon;
            var def = WeaponCatalog.Get(weapon);
            if (string.IsNullOrEmpty(def.WeaponXmlName))
            {
                _weaponPart = null;
            }
            else
            {
                var txt = Resources.Load<TextAsset>($"{resourceBase}/models/{def.WeaponXmlName}");
                _weaponPart = txt != null ? XmlModelParser.Parse(txt.text) : null;
            }
            RebuildMergedEdges();
        }

        public void ConfigureColors(Color bodyCol, Color weaponCol)
        {
            _bodyColor = bodyCol;
            _weaponColor = weaponCol;
            if (_bodyRenderer != null) _bodyRenderer.material.color = _bodyColor;
            if (_weaponRenderer != null) _weaponRenderer.material.color = _weaponColor;
        }

        private void RebuildMergedEdges()
        {
            _mergedEdges.Clear();
            if (_skeleton != null)
            {
                foreach (var kv in _skeleton.Edges) _mergedEdges[kv.Key] = kv.Value;
            }
            foreach (var bp in _bodyParts)
            {
                foreach (var kv in bp.Edges) _mergedEdges[kv.Key] = kv.Value;
            }
            if (_weaponPart != null)
            {
                foreach (var kv in _weaponPart.Edges) _mergedEdges[kv.Key] = kv.Value;
            }
        }

        private void LoadAllAnimations(string resourceBase)
        {
            _clips.Clear();
            var assets = Resources.LoadAll<TextAsset>($"{resourceBase}/animations/binary");
            foreach (var asset in assets)
            {
                string cleanName = asset.name.EndsWith(".bin")
                    ? asset.name.Substring(0, asset.name.Length - 4)
                    : asset.name;
                if (BinaryAnimationParser.TryParse(cleanName, asset.bytes, out var clip))
                {
                    _clips[cleanName] = clip;
                }
            }
        }

        public void SyncFromState(FighterState state)
        {
            if (_skeleton == null) return;

            if (state.EquippedWeapon != _equippedWeapon)
            {
                SetWeapon(state.EquippedWeapon);
            }

            Vector3 newPos = new Vector3(state.PosX, state.PosY, 0f);
            if ((newPos - _lastPos).sqrMagnitude > 1.2f && _weaponTrail != null)
            {
                _weaponTrail.Clear();
            }
            _lastPos = newPos;
            transform.position = newPos;
            transform.localScale = new Vector3(state.Facing, 1f, 1f);

            string desiredClip = ResolveClipKey(state);
            bool restartedAttack = state.ActionState == FighterActionState.Attack && state.MoveFrame < _lastMoveFrame;
            if (desiredClip != _activeClipKey || restartedAttack)
            {
                _prevClipFrame = ResolveFrameCursor(_activeClipKey, _lastActionState, _stateAnimClock, _lastMoveFrame);
                _prevClipKey = _activeClipKey;
                _activeClipKey = desiredClip;
                _stateAnimClock = 0f;
                _blendFactor = 0f;
            }
            else
            {
                _stateAnimClock += Time.deltaTime * 30f;
            }

            _lastActionState = state.ActionState;
            _lastMoveFrame = state.MoveFrame;

            if (_blendFactor < 1f)
            {
                _blendFactor = Mathf.MoveTowards(_blendFactor, 1f, Time.deltaTime * 12f);
            }

            float frameCursor = ResolveFrameCursor(_activeClipKey, state.ActionState, _stateAnimClock, state.MoveFrame);

            EvaluateSkeletonPose(_activeClipKey, _prevClipKey, frameCursor, _prevClipFrame, _blendFactor);
            EvaluateDerivedAndClothNodes(_bodyParts);
            RebuildMesh(_bodyParts, _bodyMesh);

            if (_weaponPart != null)
            {
                _weaponPartsList.Clear();
                _weaponPartsList.Add(_weaponPart);
                EvaluateDerivedAndClothNodes(_weaponPartsList);
                RebuildMesh(_weaponPartsList, _weaponMesh);
                UpdateWeaponTrail(state);
            }
            else
            {
                _weaponMesh.Clear();
                if (_weaponTrail != null) _weaponTrail.emitting = false;
            }

            if (_flashTimer > 0f)
            {
                _flashTimer -= Time.deltaTime;
                _bodyRenderer.material.color = Color.white;
            }
            else
            {
                _bodyRenderer.material.color = _bodyColor;
            }
        }

        private float ResolveFrameCursor(string clipKey, FighterActionState actionState, float stateClock, int moveFrame)
        {
            float raw = actionState == FighterActionState.Attack ? moveFrame * 0.5f : stateClock;
            if (!_clips.TryGetValue(clipKey, out var clip) || clip.FrameCount <= 1) return 0f;

            if (IsLoopingClip(clipKey))
            {
                return Mathf.Repeat(raw, clip.FrameCount);
            }

            return Mathf.Clamp(raw, 0f, clip.FrameCount - 1.001f);
        }

        private static bool IsLoopingClip(string clipKey)
        {
            return clipKey == "stance_idle" ||
                   clipKey == "katana_stance_idle" ||
                   clipKey == "nunchaku_stance_idle" ||
                   clipKey == "katana_idle" ||
                   clipKey == "step_forward" ||
                   clipKey == "step_back" ||
                   clipKey == "katana_step_forward" ||
                   clipKey == "katana_step_back";
        }

        public void TriggerHitFlash(bool blocked)
        {
            _flashTimer = blocked ? 0.06f : 0.12f;
        }

        private string ResolveClipKey(FighterState state)
        {
            if (state.ActionState == FighterActionState.Attack && !string.IsNullOrEmpty(state.ActiveAnimationKey))
            {
                if (_clips.ContainsKey(state.ActiveAnimationKey))
                    return state.ActiveAnimationKey;
            }

            var wDef = WeaponCatalog.Get(_equippedWeapon);

            return state.ActionState switch
            {
                FighterActionState.WalkForward => _equippedWeapon == WeaponType.Katana && _clips.ContainsKey("katana_step_forward")
                    ? "katana_step_forward" : "step_forward",
                FighterActionState.WalkBackward => _equippedWeapon == WeaponType.Katana && _clips.ContainsKey("katana_step_back")
                    ? "katana_step_back" : "step_back",
                FighterActionState.Jump => "jump",
                FighterActionState.Duck => "duck",
                FighterActionState.Block => state.ActiveAnimationKey == "middle_block" && _clips.ContainsKey("middle_block")
                    ? "middle_block" : "high_block",
                FighterActionState.HitStun => state.ActiveAnimationKey == "middle_hit" && _clips.ContainsKey("middle_hit")
                    ? "middle_hit" : "high_hit",
                FighterActionState.Knockdown => "high_hit_fall",
                FighterActionState.Defeat => "high_hit_fall",
                FighterActionState.GetUp => "standup",
                FighterActionState.Victory => _equippedWeapon == WeaponType.Katana && _clips.ContainsKey("katana_stance")
                    ? "katana_stance"
                    : (_equippedWeapon == WeaponType.Nunchaku && _clips.ContainsKey("nunchaku_stance") ? "nunchaku_stance" : wDef.IdleAnimKey),
                _ => _clips.ContainsKey(wDef.IdleAnimKey) ? wDef.IdleAnimKey : "stance_idle"
            };
        }

        private void EvaluateSkeletonPose(string clipKey, string prevClipKey, float frameCursor, float prevFrameCursor, float blend)
        {
            SampleClipInto(clipKey, frameCursor, _nodePos);

            if (blend < 0.999f && !string.IsNullOrEmpty(prevClipKey) && prevClipKey != clipKey)
            {
                SampleClipInto(prevClipKey, prevFrameCursor, _prevClipNodePos);
                foreach (var kv in _prevClipNodePos)
                {
                    if (_nodePos.TryGetValue(kv.Key, out var cur))
                    {
                        _nodePos[kv.Key] = Vector3.Lerp(kv.Value, cur, blend);
                    }
                }
            }
        }

        private void SampleClipInto(string clipKey, float frameCursor, Dictionary<string, Vector3> dest)
        {
            dest.Clear();
            if (!_clips.TryGetValue(clipKey, out var clip) || clip.FrameCount == 0)
            {
                for (int i = 0; i < _skeleton.Nodes.Count; i++)
                {
                    var n = _skeleton.Nodes[i];
                    dest[n.Name] = new Vector3(n.BindPosition.x * ModelScale, n.BindPosition.y * ModelScale, 0f);
                }
                return;
            }

            int f0 = Mathf.Clamp(Mathf.FloorToInt(frameCursor), 0, clip.FrameCount - 1);
            int f1 = IsLoopingClip(clipKey) ? (f0 + 1) % clip.FrameCount : Mathf.Min(f0 + 1, clip.FrameCount - 1);
            float frac = frameCursor - Mathf.Floor(frameCursor);

            var nodes0 = clip.Frames[f0];
            var nodes1 = clip.Frames[f1];

            Vector3 pivot = Vector3.zero;
            int h1 = _skeleton.NodeIndexByName.TryGetValue("NHeel_1", out int idx1) ? idx1 : 0;
            int h2 = _skeleton.NodeIndexByName.TryGetValue("NHeel_2", out int idx2) ? idx2 : 0;
            if (h1 < nodes0.Length && h2 < nodes0.Length)
            {
                Vector3 p0 = Vector3.Lerp(nodes0[h1], nodes1[h1], frac);
                Vector3 p1 = Vector3.Lerp(nodes0[h2], nodes1[h2], frac);
                pivot = new Vector3((p0.x + p1.x) * 0.5f, Mathf.Min(p0.y, p1.y), 0f);
            }

            for (int i = 0; i < _skeleton.Nodes.Count; i++)
            {
                var n = _skeleton.Nodes[i];
                Vector3 raw = i < nodes0.Length ? Vector3.Lerp(nodes0[i], nodes1[i], frac) : n.BindPosition;
                dest[n.Name] = new Vector3((raw.x - pivot.x) * ModelScale, (raw.y - pivot.y) * ModelScale, 0f);
            }

            // Extra 8 nodes (indices 67..74) used by Nunchaku animations
            for (int e = 0; e < ExtraNunchakuNodeNames.Length; e++)
            {
                int nodeIdx = 67 + e;
                if (nodeIdx < nodes0.Length)
                {
                    Vector3 raw = Vector3.Lerp(nodes0[nodeIdx], nodes1[nodeIdx], frac);
                    dest[ExtraNunchakuNodeNames[e]] = new Vector3((raw.x - pivot.x) * ModelScale, (raw.y - pivot.y) * ModelScale, 0f);
                }
                else if (_equippedWeapon == WeaponType.Nunchaku && _weaponPart != null &&
                         _weaponPart.NodeIndexByName.TryGetValue(ExtraNunchakuNodeNames[e], out int wIdx))
                {
                    // Fallback for 67-node animations (walk/jump/kick/hit): anchor nunchaku tip at Nunchaku-MacroNode12_* (0.75*Node2 + 0.25*Node1)
                    bool isSecond = ExtraNunchakuNodeNames[e].EndsWith("_2");
                    string n2Name = isSecond ? "Weapon-Node2_2" : "Weapon-Node2_1";
                    string n1Name = isSecond ? "Weapon-Node1_2" : "Weapon-Node1_1";
                    if (dest.TryGetValue(n2Name, out var p2))
                    {
                        Vector3 anchorPos = dest.TryGetValue(n1Name, out var p1) ? (p2 * 0.75f + p1 * 0.25f) : p2;
                        var bindOffset = _weaponPart.Nodes[wIdx].BindPosition - new Vector3(-150f, 175f, 0f);
                        dest[ExtraNunchakuNodeNames[e]] = anchorPos + new Vector3(bindOffset.x * ModelScale, bindOffset.y * ModelScale, 0f);
                    }
                }
            }
        }

        private void EvaluateDerivedAndClothNodes(List<XmlModelData> parts)
        {
            foreach (var part in parts)
            {
                // Pass 1a: MacroNodes whose child nodes are already in _nodePos (skeleton-backed)
                foreach (var n in part.Nodes)
                {
                    if (!n.IsMacro || n.ChildNodes == null) continue;
                    if (!AllChildrenPresent(n.ChildNodes)) continue;
                    EvaluateSingleMacroNode(n);
                }

                // Pass 2: Regular cloth/auxiliary nodes not already populated by animation
                string anchorName = _nodePos.ContainsKey("NPivot") ? "NPivot" : "NNeck";
                Vector3 rootDelta = _nodePos.TryGetValue(anchorName, out var anchorNow) &&
                                    _skeleton.NodeIndexByName.TryGetValue(anchorName, out int anchorIdx)
                    ? anchorNow - new Vector3(_skeleton.Nodes[anchorIdx].BindPosition.x * ModelScale,
                                              _skeleton.Nodes[anchorIdx].BindPosition.y * ModelScale, 0f)
                    : Vector3.zero;

                foreach (var n in part.Nodes)
                {
                    if (n.IsMacro || _nodePos.ContainsKey(n.Name)) continue;
                    _nodePos[n.Name] = new Vector3(n.BindPosition.x * ModelScale, n.BindPosition.y * ModelScale, 0f) + rootDelta;
                }

                // Relax cloth nodes toward connected anchor nodes using XML edge lengths
                for (int iter = 0; iter < 5; iter++)
                {
                    foreach (var kv in part.Edges)
                    {
                        var edge = kv.Value;
                        if (!_nodePos.TryGetValue(edge.End1, out var p1) ||
                            !_nodePos.TryGetValue(edge.End2, out var p2)) continue;

                        bool c1 = part.NodeIndexByName.TryGetValue(edge.End1, out int i1) && !part.Nodes[i1].IsMacro && !IsExtraAnimated(edge.End1);
                        bool c2 = part.NodeIndexByName.TryGetValue(edge.End2, out int i2) && !part.Nodes[i2].IsMacro && !IsExtraAnimated(edge.End2);
                        if (!c1 && !c2) continue;

                        float targetLen = edge.Length * ModelScale;
                        Vector3 delta = p2 - p1;
                        float dist = delta.magnitude;
                        if (dist < 1e-5f) continue;
                        Vector3 corr = delta.normalized * (dist - targetLen);

                        if (c1 && c2)
                        {
                            _nodePos[edge.End1] = p1 + corr * 0.5f;
                            _nodePos[edge.End2] = p2 - corr * 0.5f;
                        }
                        else if (c1)
                        {
                            _nodePos[edge.End1] = p2 - delta.normalized * targetLen;
                        }
                        else
                        {
                            _nodePos[edge.End2] = p1 + delta.normalized * targetLen;
                        }
                    }
                }

                // Pass 1b: MacroNodes whose child nodes include cloth/extra nodes (e.g. WZ6N-L3-MacroNode61_*)
                foreach (var n in part.Nodes)
                {
                    if (!n.IsMacro || n.ChildNodes == null) continue;
                    EvaluateSingleMacroNode(n);
                }
            }
        }

        private bool AllChildrenPresent(string[] children)
        {
            for (int i = 0; i < children.Length; i++)
            {
                if (!_nodePos.ContainsKey(children[i])) return false;
            }
            return true;
        }

        private void EvaluateSingleMacroNode(RigNodeDef n)
        {
            Vector3 pos = Vector3.zero;
            for (int c = 0; c < n.ChildNodes.Length; c++)
            {
                if (_nodePos.TryGetValue(n.ChildNodes[c], out var parentPos))
                    pos += parentPos * n.LccWeights[c];
            }
            _nodePos[n.Name] = pos;
        }

        private static bool IsExtraAnimated(string nodeName)
        {
            for (int i = 0; i < ExtraNunchakuNodeNames.Length; i++)
            {
                if (ExtraNunchakuNodeNames[i] == nodeName) return true;
            }
            return false;
        }

        private void RebuildMesh(List<XmlModelData> parts, Mesh targetMesh)
        {
            _verts.Clear();
            _tris.Clear();

            foreach (var part in parts)
            {
                foreach (var t in part.Triangles)
                {
                    if (!_nodePos.TryGetValue(t.Node1, out var p1) ||
                        !_nodePos.TryGetValue(t.Node2, out var p2) ||
                        !_nodePos.TryGetValue(t.Node3, out var p3)) continue;

                    AddDoubleSidedTriangle(p1, p2, p3);
                }

                foreach (var cap in part.Capsules)
                {
                    if (!_mergedEdges.TryGetValue(cap.EdgeName, out var edge)) continue;
                    if (!_nodePos.TryGetValue(edge.End1, out var a) ||
                        !_nodePos.TryGetValue(edge.End2, out var b)) continue;

                    AddCapsuleWithEndcaps(a, b, cap.Radius1 * ModelScale, cap.Radius2 * ModelScale);
                }
            }

            targetMesh.Clear();
            targetMesh.SetVertices(_verts);
            targetMesh.SetTriangles(_tris, 0);
            targetMesh.RecalculateBounds();
        }

        private void AddDoubleSidedTriangle(Vector3 p1, Vector3 p2, Vector3 p3)
        {
            int b = _verts.Count;
            _verts.Add(p1);
            _verts.Add(p2);
            _verts.Add(p3);
            _tris.Add(b); _tris.Add(b + 1); _tris.Add(b + 2);
            _tris.Add(b); _tris.Add(b + 2); _tris.Add(b + 1);
        }

        private void AddCapsuleWithEndcaps(Vector3 a, Vector3 b, float r1, float r2)
        {
            Vector3 dir = b - a;
            if (dir.sqrMagnitude < 1e-6f) return;
            Vector3 u = dir.normalized;
            Vector3 n = new Vector3(-u.y, u.x, 0f);

            int baseIdx = _verts.Count;
            _verts.Add(a + n * r1);
            _verts.Add(a - n * r1);
            _verts.Add(b - n * r2);
            _verts.Add(b + n * r2);
            _verts.Add(a - u * r1); // endcap A tip
            _verts.Add(b + u * r2); // endcap B tip

            // Main quad (double-sided)
            _tris.Add(baseIdx); _tris.Add(baseIdx + 1); _tris.Add(baseIdx + 2);
            _tris.Add(baseIdx); _tris.Add(baseIdx + 2); _tris.Add(baseIdx + 1);
            _tris.Add(baseIdx); _tris.Add(baseIdx + 2); _tris.Add(baseIdx + 3);
            _tris.Add(baseIdx); _tris.Add(baseIdx + 3); _tris.Add(baseIdx + 2);

            // Endcap A
            _tris.Add(baseIdx); _tris.Add(baseIdx + 4); _tris.Add(baseIdx + 1);
            _tris.Add(baseIdx); _tris.Add(baseIdx + 1); _tris.Add(baseIdx + 4);

            // Endcap B
            _tris.Add(baseIdx + 3); _tris.Add(baseIdx + 2); _tris.Add(baseIdx + 5);
            _tris.Add(baseIdx + 3); _tris.Add(baseIdx + 5); _tris.Add(baseIdx + 2);
        }

        private void UpdateWeaponTrail(FighterState state)
        {
            if (_weaponTrail == null || _weaponTipAnchor == null) return;
            bool attacking = state.ActionState == FighterActionState.Attack;
            _weaponTrail.emitting = attacking;

            if (_nodePos.TryGetValue("WEAPON_KATANA-MacroNode26_1", out var tip) ||
                _nodePos.TryGetValue("WZ6N-L3-MacroNode61_2", out tip) ||
                _nodePos.TryGetValue("Weapon-Node1_1", out tip))
            {
                _weaponTipAnchor.localPosition = tip;
            }
        }

        private void EnsureMeshObjects()
        {
            if (_bodyMesh != null) return;

            Shader shader = GraphicsSettings.currentRenderPipeline != null
                ? (Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"))
                : (Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color"));
            if (shader == null) shader = Shader.Find("Hidden/Internal-Colored");
            var bodyMat = new Material(shader) { color = _bodyColor };
            var weaponMat = new Material(shader) { color = _weaponColor };

            var bodyGo = new GameObject("SilhouetteMesh");
            bodyGo.transform.SetParent(transform, false);
            _bodyMesh = new Mesh { name = "FighterBodyMesh" };
            _bodyMesh.MarkDynamic();
            bodyGo.AddComponent<MeshFilter>().sharedMesh = _bodyMesh;
            _bodyRenderer = bodyGo.AddComponent<MeshRenderer>();
            _bodyRenderer.sharedMaterial = bodyMat;
            _bodyRenderer.sortingOrder = 10;

            var weaponGo = new GameObject("WeaponMesh");
            weaponGo.transform.SetParent(transform, false);
            _weaponMesh = new Mesh { name = "FighterWeaponMesh" };
            _weaponMesh.MarkDynamic();
            weaponGo.AddComponent<MeshFilter>().sharedMesh = _weaponMesh;
            _weaponRenderer = weaponGo.AddComponent<MeshRenderer>();
            _weaponRenderer.sharedMaterial = weaponMat;
            _weaponRenderer.sortingOrder = 11;

            var tipGo = new GameObject("WeaponTipTrail");
            tipGo.transform.SetParent(transform, false);
            _weaponTipAnchor = tipGo.transform;
            _weaponTrail = tipGo.AddComponent<TrailRenderer>();
            _weaponTrail.time = 0.14f;
            _weaponTrail.startWidth = 0.08f;
            _weaponTrail.endWidth = 0.0f;
            _weaponTrail.material = new Material(shader) { color = new Color(0.9f, 0.2f, 0.2f, 0.65f) };
            _weaponTrail.sortingOrder = 12;
            _weaponTrail.emitting = false;
        }
    }
}
