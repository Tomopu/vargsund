using System.Collections.Generic;
using UnityEngine;

namespace Vargsund.World
{
    public enum MarkerType { Loot, Infected, Shelter, Note, PlayerStart, Water, Site, Lamp, Sign }

    /// <summary>物資・感染者・開始地点などの位置と種類。種類の一覧は docs/WORLD.md。</summary>
    public sealed class WorldMarker : MonoBehaviour
    {
        public MarkerType type;
        public string kind;
        [Tooltip("どの場所に属するか（beach, village など）")] public string site;
        [Tooltip("危険と物の良さ。0 = 海岸、3 = 内陸の奥")] public int tier;
        public bool indoor;
        [Tooltip("Site の時の半径")] public float radius;

        static readonly List<WorldMarker> all = new();
        public static IReadOnlyList<WorldMarker> All => all;
        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        void OnDrawGizmos()
        {
            Gizmos.color = type switch { MarkerType.Loot => Color.yellow, MarkerType.Infected => Color.red, MarkerType.PlayerStart => Color.green, MarkerType.Water => Color.cyan, _ => Color.white };
            Gizmos.DrawWireSphere(transform.position + Vector3.up * .1f, .12f);
        }
    }
}
