using System;
using System.Collections.Generic;
using System.Globalization;
using System.Xml;
using UnityEngine;

namespace ProjectCypher.Import
{
    public class RigNodeDef
    {
        public string Name;
        public bool IsMacro;
        public bool IsCloth;
        public Vector3 BindPosition;
        public string[] ChildNodes;
        public float[] LccWeights;
    }

    public struct RigEdgeDef
    {
        public string Name;
        public string End1;
        public string End2;
        public float Length;
    }

    public struct RigTriangleDef
    {
        public string Node1;
        public string Node2;
        public string Node3;
    }

    public struct RigCapsuleDef
    {
        public string EdgeName;
        public float Radius1;
        public float Radius2;
    }

    public class XmlModelData
    {
        public readonly List<RigNodeDef> Nodes = new List<RigNodeDef>();
        public readonly Dictionary<string, int> NodeIndexByName = new Dictionary<string, int>();
        public readonly Dictionary<string, RigEdgeDef> Edges = new Dictionary<string, RigEdgeDef>();
        public readonly List<RigTriangleDef> Triangles = new List<RigTriangleDef>();
        public readonly List<RigCapsuleDef> Capsules = new List<RigCapsuleDef>();
    }

    /// <summary>
    /// Parses Shadow Fight 2 skeleton.xml, body.xml, head.xml, and weapon_*.xml files.
    /// Captures regular nodes, cloth nodes, MacroNodes (with LCC weights), edges (with rest lengths),
    /// triangles, and capsules.
    /// </summary>
    public static class XmlModelParser
    {
        public static XmlModelData Parse(string xmlText)
        {
            var model = new XmlModelData();
            if (string.IsNullOrEmpty(xmlText)) return model;

            var doc = new XmlDocument();
            doc.LoadXml(xmlText);
            var scene = doc.SelectSingleNode("/Scene");
            if (scene == null) return model;

            var nodesParent = scene.SelectSingleNode("Nodes");
            if (nodesParent != null)
            {
                foreach (XmlNode n in nodesParent.ChildNodes)
                {
                    if (n.NodeType != XmlNodeType.Element) continue;
                    string typeAttr = n.Attributes?["Type"]?.Value ?? "Node";
                    string clothAttr = n.Attributes?["Cloth"]?.Value ?? "0";
                    var def = new RigNodeDef
                    {
                        Name = n.Name,
                        IsMacro = typeAttr == "MacroNode",
                        IsCloth = clothAttr == "1",
                        BindPosition = new Vector3(
                            ParseFloat(n.Attributes?["X"]?.Value),
                            ParseFloat(n.Attributes?["Y"]?.Value),
                            ParseFloat(n.Attributes?["Z"]?.Value))
                    };

                    if (def.IsMacro)
                    {
                        int count = (int)ParseFloat(n.Attributes?["NodesCount"]?.Value, 4);
                        def.ChildNodes = new string[count];
                        def.LccWeights = new float[count];
                        for (int i = 0; i < count; i++)
                        {
                            def.ChildNodes[i] = n.Attributes?[$"ChildNode{i + 1}"]?.Value ?? string.Empty;
                            def.LccWeights[i] = ParseFloat(n.Attributes?[$"LCC{i + 1}"]?.Value);
                        }
                    }

                    model.NodeIndexByName[def.Name] = model.Nodes.Count;
                    model.Nodes.Add(def);
                }
            }

            var edgesParent = scene.SelectSingleNode("Edges");
            if (edgesParent != null)
            {
                foreach (XmlNode e in edgesParent.ChildNodes)
                {
                    if (e.NodeType != XmlNodeType.Element) continue;
                    string end1 = e.Attributes?["End1"]?.Value ?? e.Attributes?["Node1"]?.Value ?? string.Empty;
                    string end2 = e.Attributes?["End2"]?.Value ?? e.Attributes?["Node2"]?.Value ?? string.Empty;
                    float len = ParseFloat(e.Attributes?["Length"]?.Value, 15f);
                    model.Edges[e.Name] = new RigEdgeDef
                    {
                        Name = e.Name,
                        End1 = end1,
                        End2 = end2,
                        Length = len
                    };
                }
            }

            var figuresParent = scene.SelectSingleNode("Figures");
            if (figuresParent != null)
            {
                foreach (XmlNode fig in figuresParent.ChildNodes)
                {
                    if (fig.NodeType != XmlNodeType.Element) continue;
                    string typeAttr = fig.Attributes?["Type"]?.Value ?? string.Empty;
                    if (typeAttr == "Triangle")
                    {
                        model.Triangles.Add(new RigTriangleDef
                        {
                            Node1 = fig.Attributes?["Node1"]?.Value ?? string.Empty,
                            Node2 = fig.Attributes?["Node2"]?.Value ?? string.Empty,
                            Node3 = fig.Attributes?["Node3"]?.Value ?? string.Empty
                        });
                    }
                    else if (typeAttr == "Capsule")
                    {
                        model.Capsules.Add(new RigCapsuleDef
                        {
                            EdgeName = fig.Attributes?["Edge"]?.Value ?? string.Empty,
                            Radius1 = ParseFloat(fig.Attributes?["Radius1"]?.Value, 3f),
                            Radius2 = ParseFloat(fig.Attributes?["Radius2"]?.Value, 3f)
                        });
                    }
                }
            }

            return model;
        }

        private static float ParseFloat(string s, float def = 0f) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : def;
    }
}
