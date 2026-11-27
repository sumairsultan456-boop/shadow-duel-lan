using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using UnityEngine;

namespace ProjectCypher.Import
{
    public struct PlistFrame
    {
        public string Name;
        public Rect FrameRect;
        public Vector2 Offset;
        public bool Rotated;
        public Vector2 SourceSize;
    }

    public struct SlicedSpriteEntry
    {
        public Sprite Sprite;
        public bool Rotated;
        public Vector2 Offset;
        public Vector2 SourceSize;
    }

    /// <summary>
    /// Parses Cocos2d-x TexturePacker .plist files and slices a Unity Texture2D into Sprites.
    /// </summary>
    public static class CocosPlistParser
    {
        public static Dictionary<string, Sprite> SliceAtlas(string plistXml, Texture2D texture, float pixelsPerUnit = 100f)
        {
            var meta = SliceAtlasWithMeta(plistXml, texture, pixelsPerUnit);
            var result = new Dictionary<string, Sprite>(meta.Count);
            foreach (var kv in meta)
                result[kv.Key] = kv.Value.Sprite;
            return result;
        }

        public static Dictionary<string, SlicedSpriteEntry> SliceAtlasWithMeta(string plistXml, Texture2D texture, float pixelsPerUnit = 100f)
        {
            var result = new Dictionary<string, SlicedSpriteEntry>();
            if (string.IsNullOrEmpty(plistXml) || texture == null) return result;

            var doc = new XmlDocument();
            doc.LoadXml(plistXml);

            var rootDict = doc.SelectSingleNode("/plist/dict");
            if (rootDict == null) return result;

            var framesDict = FindDictValue(rootDict, "frames");
            if (framesDict == null) return result;

            var children = framesDict.ChildNodes;
            for (int i = 0; i < children.Count - 1; i++)
            {
                if (children[i].Name != "key") continue;
                string frameName = children[i].InnerText.Trim();
                XmlNode valNode = children[i + 1];
                if (valNode.Name != "dict") continue;

                var pf = ParseFrameDict(frameName, valNode);
                // Cocos origin is top-left; Unity Texture2D origin is bottom-left.
                // When Rotated=true in TexturePacker Cocos2d format, the sub-rect in the atlas is rotated 90 deg CW,
                // so its width in atlas is FrameRect.height and height in atlas is FrameRect.width.
                float w = pf.Rotated ? pf.FrameRect.height : pf.FrameRect.width;
                float h = pf.Rotated ? pf.FrameRect.width : pf.FrameRect.height;
                float x = pf.FrameRect.x;
                float y = texture.height - pf.FrameRect.y - h;

                if (x >= 0 && y >= 0 && x + w <= texture.width && y + h <= texture.height)
                {
                    var sprite = Sprite.Create(texture, new Rect(x, y, w, h), new Vector2(0.5f, 0.5f), pixelsPerUnit);
                    sprite.name = frameName;
                    var entry = new SlicedSpriteEntry
                    {
                        Sprite = sprite,
                        Rotated = pf.Rotated,
                        Offset = pf.Offset,
                        SourceSize = pf.SourceSize.sqrMagnitude > 0.1f ? pf.SourceSize : new Vector2(pf.FrameRect.width, pf.FrameRect.height)
                    };
                    result[frameName] = entry;
                    // Also index without .png extension for ClassName lookup in params.xml
                    string noExt = frameName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                        ? frameName.Substring(0, frameName.Length - 4)
                        : frameName;
                    result[noExt] = entry;
                }
            }

            return result;
        }

        private static XmlNode FindDictValue(XmlNode dictNode, string targetKey)
        {
            var children = dictNode.ChildNodes;
            for (int i = 0; i < children.Count - 1; i++)
            {
                if (children[i].Name == "key" && children[i].InnerText.Trim() == targetKey)
                {
                    return children[i + 1];
                }
            }
            return null;
        }

        private static PlistFrame ParseFrameDict(string name, XmlNode dictNode)
        {
            var pf = new PlistFrame { Name = name };
            var children = dictNode.ChildNodes;
            for (int i = 0; i < children.Count - 1; i++)
            {
                if (children[i].Name != "key") continue;
                string k = children[i].InnerText.Trim();
                XmlNode v = children[i + 1];

                if (k == "frame" || k == "textureRect")
                    pf.FrameRect = ParseRect(v.InnerText);
                else if (k == "offset" || k == "spriteOffset")
                    pf.Offset = ParseVec2(v.InnerText);
                else if (k == "rotated" || k == "textureRotated")
                    pf.Rotated = v.Name == "true";
                else if (k == "sourceSize" || k == "spriteSourceSize")
                    pf.SourceSize = ParseVec2(v.InnerText);
            }
            return pf;
        }

        private static Rect ParseRect(string s)
        {
            var nums = ExtractNumbers(s);
            return nums.Count >= 4 ? new Rect(nums[0], nums[1], nums[2], nums[3]) : Rect.zero;
        }

        private static Vector2 ParseVec2(string s)
        {
            var nums = ExtractNumbers(s);
            return nums.Count >= 2 ? new Vector2(nums[0], nums[1]) : Vector2.zero;
        }

        private static List<float> ExtractNumbers(string s)
        {
            var list = new List<float>();
            string cleaned = s.Replace("{", " ").Replace("}", " ").Replace(",", " ");
            foreach (var tok in cleaned.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (float.TryParse(tok, NumberStyles.Float, CultureInfo.InvariantCulture, out float val))
                    list.Add(val);
            }
            return list;
        }
    }
}
