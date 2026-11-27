using System;
using System.IO;
using UnityEngine;

namespace ProjectCypher.Import
{
    public class BinaryAnimationClip
    {
        public string ClipName;
        public int FrameCount;
        public int NodeCount;
        public Vector3[][] Frames; // [frameIndex][nodeIndex]
    }

    /// <summary>
    /// Verified decoder for Shadow Fight 2 assets/animations/binary/*.bin files:
    /// - uint32 FrameCount
    /// - Per frame: byte Flag (1), uint32 NodeCount (67 standard/katana, 75 nunchaku),
    ///   NodeCount * Vector3(float32 X, float32 Y, float32 Z).
    /// </summary>
    public static class BinaryAnimationParser
    {
        public static bool TryParse(string clipName, byte[] bytes, out BinaryAnimationClip clip)
        {
            clip = null;
            if (bytes == null || bytes.Length < 9) return false;

            using var ms = new MemoryStream(bytes);
            using var br = new BinaryReader(ms);

            int frameCount = br.ReadInt32();
            if (frameCount <= 0 || frameCount > 10000) return false;

            var frames = new Vector3[frameCount][];
            int firstNodeCount = 0;

            for (int f = 0; f < frameCount; f++)
            {
                if (ms.Position + 5 > ms.Length) return false;
                br.ReadByte(); // Frame flag
                int nodeCount = br.ReadInt32();
                if (f == 0) firstNodeCount = nodeCount;
                if (nodeCount <= 0 || nodeCount > 512 || ms.Position + nodeCount * 12 > ms.Length)
                    return false;

                var nodes = new Vector3[nodeCount];
                for (int n = 0; n < nodeCount; n++)
                {
                    float x = br.ReadSingle();
                    float y = br.ReadSingle();
                    float z = br.ReadSingle();
                    nodes[n] = new Vector3(x, y, z);
                }
                frames[f] = nodes;
            }

            clip = new BinaryAnimationClip
            {
                ClipName = clipName,
                FrameCount = frameCount,
                NodeCount = firstNodeCount,
                Frames = frames
            };
            return true;
        }
    }
}
