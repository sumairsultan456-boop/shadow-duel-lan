using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using UnityEngine;

namespace ProjectCypher.Import
{
    /// <summary>
    /// Loads Shadow Fight 2 location params.xml + Cocos .plist/.png atlases from Resources/SF2/
    /// and constructs layered parallax arena GameObjects in Unity.
    /// </summary>
    public class DojoArenaLoader : MonoBehaviour
    {
        private const float WorldScale = 1f / 100f;
        private const float FloorOffsetY = 2.26f;
        private readonly List<(Transform tr, float factor)> _parallaxLayers = new List<(Transform, float)>();
        private readonly List<SpriteRenderer> _pulsingBeams = new List<SpriteRenderer>();
        private Camera _cam;

        public bool LoadDojo(string resourceBase = "SF2")
        {
            _cam = Camera.main;
            var paramsAsset = Resources.Load<TextAsset>($"{resourceBase}/locations/dojo/params");
            if (paramsAsset == null)
            {
                Debug.LogWarning("[DojoArenaLoader] params.xml not found in Resources/SF2/locations/dojo/");
                return false;
            }

            var atlases = new Dictionary<string, Dictionary<string, SlicedSpriteEntry>>();
            foreach (var atlasName in new[] { "bg", "atlas_layer1", "atlas_layer2", "atlas_layer3" })
            {
                var plist = Resources.Load<TextAsset>($"{resourceBase}/768/locations/dojo/{atlasName}.plist");
                var tex = Resources.Load<Texture2D>($"{resourceBase}/768/locations/dojo/{atlasName}");
                if (plist != null && tex != null)
                {
                    atlases[atlasName] = CocosPlistParser.SliceAtlasWithMeta(plist.text, tex, 100f);
                }
            }

            var doc = new XmlDocument();
            doc.LoadXml(paramsAsset.text);
            var root = doc.SelectSingleNode("/Root");
            if (root == null) return false;

            int order = -50;
            bool passedFighterLayer = false;
            foreach (XmlNode layerNode in root.SelectNodes("Layer"))
            {
                string typeAttr = layerNode.Attributes?["Type"]?.Value ?? "1";
                if (typeAttr == "2")
                {
                    passedFighterLayer = true;
                    order = 15; // Fighters render at 10..11; foreground beams/frames render above or mat below
                    continue;
                }

                float factor = ParseFloat(layerNode.Attributes?["Factor"]?.Value, 1f);
                string atlasName = layerNode.Attributes?["Atlas"]?.Value ?? string.Empty;
                if (!atlases.TryGetValue(atlasName, out var sprites)) continue;

                var layerGo = new GameObject($"DojoLayer_{atlasName}_{order}");
                layerGo.transform.SetParent(transform, false);
                _parallaxLayers.Add((layerGo.transform, factor));

                foreach (XmlNode childNode in layerNode.ChildNodes)
                {
                    if (childNode.NodeType != XmlNodeType.Element) continue;
                    bool isEffect = childNode.Name == "SimpleEffect";
                    if (childNode.Name != "Image" && !isEffect) continue;

                    string className = childNode.Attributes?["ClassName"]?.Value ?? string.Empty;
                    if (!sprites.TryGetValue(className, out var entry)) continue;

                    float x = ParseFloat(childNode.Attributes?["X"]?.Value, 0f) * WorldScale;
                    float y = ParseFloat(childNode.Attributes?["Y"]?.Value, 0f) * WorldScale + FloorOffsetY;
                    float targetW = ParseFloat(childNode.Attributes?["Width"]?.Value, entry.SourceSize.x);
                    float targetH = ParseFloat(childNode.Attributes?["Height"]?.Value, entry.SourceSize.y);

                    var piece = new GameObject(className);
                    piece.transform.SetParent(layerGo.transform, false);
                    piece.transform.localPosition = new Vector3(x, y, 0f);

                    float sx = entry.SourceSize.x > 0.01f ? targetW / entry.SourceSize.x : 1f;
                    float sy = entry.SourceSize.y > 0.01f ? targetH / entry.SourceSize.y : 1f;
                    piece.transform.localScale = new Vector3(sx, sy, 1f);

                    var spriteGo = new GameObject("Sprite");
                    spriteGo.transform.SetParent(piece.transform, false);
                    spriteGo.transform.localPosition = new Vector3(entry.Offset.x * WorldScale, entry.Offset.y * WorldScale, 0f);
                    if (entry.Rotated)
                    {
                        spriteGo.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    }

                    var sr = spriteGo.AddComponent<SpriteRenderer>();
                    sr.sprite = entry.Sprite;
                    // Floor shadow mat (layer_5) sits beneath fighters; foreground walls/beams sit above
                    sr.sortingOrder = (passedFighterLayer && className == "layer_5") ? 5 : order;

                    string colorAttr = childNode.Attributes?["Color"]?.Value;
                    if (!string.IsNullOrEmpty(colorAttr) && TryParseHexColor(colorAttr, out var tint))
                    {
                        sr.color = tint;
                    }
                    else if (isEffect)
                    {
                        sr.color = new Color(1f, 0.96f, 0.85f, 0.55f);
                        _pulsingBeams.Add(sr);
                    }
                }
                order += 5;
            }

            return _parallaxLayers.Count > 0;
        }

        private void LateUpdate()
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam != null)
            {
                float camX = _cam.transform.position.x;
                foreach (var (tr, factor) in _parallaxLayers)
                {
                    tr.position = new Vector3(camX * (1f - factor), 0f, 0f);
                }
            }

            if (_pulsingBeams.Count > 0)
            {
                float pulse = Mathf.Lerp(0.45f, 0.72f, 0.5f + 0.5f * Mathf.Sin(Time.time * 1.3f));
                for (int i = 0; i < _pulsingBeams.Count; i++)
                {
                    var c = _pulsingBeams[i].color;
                    c.a = pulse;
                    _pulsingBeams[i].color = c;
                }
            }
        }

        private static bool TryParseHexColor(string hex, out Color color)
        {
            color = Color.white;
            if (hex.StartsWith("0x") || hex.StartsWith("0X"))
                hex = "#" + hex.Substring(2);
            return ColorUtility.TryParseHtmlString(hex, out color);
        }

        private static float ParseFloat(string s, float def) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : def;
    }
}
