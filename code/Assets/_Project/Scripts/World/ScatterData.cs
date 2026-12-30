using System;
using UnityEngine;

namespace Vargsund.World
{
    /// <summary>木・岩・草の配置と、高さ・屋根・水の地図。WorldBuilder が書き出す。</summary>
    public sealed class ScatterData : ScriptableObject
    {
        [Serializable] public struct Part { public Mesh mesh; public int sub; public Material mat; }
        [Serializable] public class Kind
        {
            public string name; public Part[] near, mid; [Tooltip("影だけの形。空なら mid を使う")] public Part[] shade; public float nearEnd, midEnd; public float radius, height; public bool shadow;
            [Tooltip("1個ごとに x,y,z,向き(度),大きさ")] public float[] data; [Tooltip("区画ごとの始まり（区画数+1）")] public int[] cells;
        }
        public Kind[] kinds; public int cellCount; public float cellSize; public Vector2 origin; public float worldSize;
        public Kind[] grass;
        [HideInInspector] public byte[] grassMap; // 1 画素 = 1m。下位 5 ビット = 濃さ、上位 3 ビット = 種類
        [HideInInspector] public byte[] roofMap;  // 0.5m ごと。地面から屋根までの高さ
        [HideInInspector] public byte[] waterMap; // 1m ごと。0 = なし、1 = 海、2 = 川、3 = 池
        [HideInInspector] public ushort[] heights, waterY; public int heightRes, mapRes = 1024, roofRes = 2048; public float heightMin, heightRange, roofMax;

        public float Height(float x, float z)
        {
            float u = Mathf.Clamp((x - origin.x) / worldSize, 0, .99999f) * (heightRes - 1), v = Mathf.Clamp((z - origin.y) / worldSize, 0, .99999f) * (heightRes - 1);
            int i = (int)u, j = (int)v; u -= i; v -= j; int k = j * heightRes + i;
            float a = heights[k], b = heights[k + 1], c = heights[k + heightRes], d = heights[k + heightRes + 1];
            return heightMin + heightRange / 65535f * ((a * (1 - u) + b * u) * (1 - v) + (c * (1 - u) + d * u) * v);
        }
        public Vector3 Normal(float x, float z) => new Vector3(Height(x - .7f, z) - Height(x + .7f, z), 1.4f, Height(x, z - .7f) - Height(x, z + .7f)).normalized;
        int At(float x, float z, int res) { int i = Mathf.FloorToInt((x - origin.x) / worldSize * res), j = Mathf.FloorToInt((z - origin.y) / worldSize * res); return i < 0 || j < 0 || i >= res || j >= res ? -1 : j * res + i; }
        /// <summary>地面から屋根までの高さ。0 = 屋根なし。</summary>
        public float Roof(float x, float z) { int k = At(x, z, roofRes); return k < 0 ? 0 : roofMap[k] / 255f * roofMax; }
        /// <summary>水の種類（1 海 / 2 川 / 3 池）と水面の高さ。</summary>
        public int Water(float x, float z, out float y) { int k = At(x, z, mapRes); if (k < 0) { y = 0; return 1; } y = heightMin + waterY[k] / 65535f * heightRange; return waterMap[k]; }
        public byte Grass(float x, float z) { int k = At(x, z, mapRes); return k < 0 ? (byte)0 : grassMap[k]; }
    }
}
