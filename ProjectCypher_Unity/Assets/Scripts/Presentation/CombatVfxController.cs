using System.Collections.Generic;
using System.Linq;
using ProjectCypher.Combat;
using ProjectCypher.Import;
using UnityEngine;

namespace ProjectCypher.Presentation
{
    /// <summary>
    /// Pooled VFX manager that slices and plays original SF2 hit_blade, block, and critical
    /// Cocos .plist/.png sprite animations on impact.
    /// </summary>
    public class CombatVfxController : MonoBehaviour
    {
        private readonly Dictionary<string, List<SlicedSpriteEntry>> _effectFrames = new Dictionary<string, List<SlicedSpriteEntry>>();
        private readonly List<ActiveEffect> _pool = new List<ActiveEffect>(12);

        private class ActiveEffect
        {
            public GameObject Go;
            public Transform SpriteTransform;
            public SpriteRenderer Renderer;
            public List<SlicedSpriteEntry> Frames;
            public float Timer;
            public bool InUse;
        }

        public void Initialize(string resourceBase = "SF2")
        {
            foreach (var fxName in new[] { "hit_blade", "block", "critical" })
            {
                var plist = Resources.Load<TextAsset>($"{resourceBase}/768/textures/effects/fight/{fxName}.plist");
                var tex = Resources.Load<Texture2D>($"{resourceBase}/768/textures/effects/fight/{fxName}");
                if (plist != null && tex != null)
                {
                    var dict = CocosPlistParser.SliceAtlasWithMeta(plist.text, tex, 100f);
                    var ordered = dict
                        .Where(kv => kv.Key.EndsWith(".png"))
                        .OrderBy(kv => ExtractFrameNumber(kv.Key))
                        .Select(kv => kv.Value)
                        .ToList();
                    if (ordered.Count > 0) _effectFrames[fxName] = ordered;
                }
            }

            for (int i = 0; i < 8; i++)
            {
                var go = new GameObject($"PooledVfx_{i}");
                go.transform.SetParent(transform, false);
                var spriteGo = new GameObject("Sprite");
                spriteGo.transform.SetParent(go.transform, false);
                var sr = spriteGo.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 25;
                go.SetActive(false);
                _pool.Add(new ActiveEffect { Go = go, SpriteTransform = spriteGo.transform, Renderer = sr, InUse = false });
            }
        }

        public void SpawnHitEffect(HitEvent evt)
        {
            string fxKey = evt.WasBlocked ? "block" : (evt.CausedKnockdown ? "critical" : "hit_blade");
            if (!_effectFrames.TryGetValue(fxKey, out var frames) || frames.Count == 0) return;

            var slot = _pool.FirstOrDefault(p => !p.InUse) ?? _pool[0];
            slot.InUse = true;
            slot.Frames = frames;
            slot.Timer = 0f;
            slot.Go.transform.position = new Vector3(evt.HitX, evt.HitY, -0.1f);
            ApplyFrame(slot, 0);
            slot.Go.SetActive(true);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            foreach (var slot in _pool)
            {
                if (!slot.InUse || slot.Frames == null) continue;
                slot.Timer += dt * 35f;
                int idx = Mathf.FloorToInt(slot.Timer);
                if (idx >= slot.Frames.Count)
                {
                    slot.InUse = false;
                    slot.Go.SetActive(false);
                }
                else
                {
                    ApplyFrame(slot, idx);
                }
            }
        }

        private static void ApplyFrame(ActiveEffect slot, int idx)
        {
            var entry = slot.Frames[idx];
            slot.Renderer.sprite = entry.Sprite;
            slot.SpriteTransform.localPosition = new Vector3(entry.Offset.x / 100f, entry.Offset.y / 100f, 0f);
            slot.SpriteTransform.localRotation = Quaternion.Euler(0f, 0f, entry.Rotated ? 90f : 0f);
        }

        private static int ExtractFrameNumber(string name)
        {
            int us = name.LastIndexOf('_');
            int dot = name.LastIndexOf('.');
            if (us >= 0 && dot > us && int.TryParse(name.Substring(us + 1, dot - us - 1), out int n))
                return n;
            return 0;
        }
    }
}
