using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vargsund.App
{
    /// <summary>品物の形の一覧。Art/Loot/Loot.fbx から LootShapesBuilder が作る。</summary>
    public sealed class LootShapes : ScriptableObject
    {
        [Serializable] public struct Shape { public string id; public Mesh mesh; [Tooltip("空なら共通の材質")] public Material material; }
        public Shape[] shapes; public Material material, contact;       // contact は接地の影
        Dictionary<string, Mesh> map; Dictionary<string, Material> own;
        public Material Look(string id)
        {
            if (own == null) { own = new Dictionary<string, Material>(); foreach (var s in shapes) if (s.material != null) own[s.id] = s.material; }
            return own.TryGetValue(id, out var m) ? m : material;
        }
        public Mesh Get(string id)
        {
            if (map == null) { map = new Dictionary<string, Mesh>(); foreach (var s in shapes) map[s.id] = s.mesh; }
            return map.TryGetValue(id, out var m) ? m : null;
        }
    }
}
