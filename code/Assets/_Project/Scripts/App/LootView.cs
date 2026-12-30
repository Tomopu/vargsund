using System.Collections.Generic;
using UnityEngine;
using Vargsund.Core;

namespace Vargsund.App
{
    /// <summary>落ちている物を見せる。近くの物だけを使い回しの入れ物で出し、材質は、銃と照準器のほかは全品目で1つ。</summary>
    public sealed class LootView : MonoBehaviour
    {
        public const float Far = 38;
        LootField field; LootShapes shapes; Transform player;
        readonly Dictionary<object, MeshFilter> shown = new Dictionary<object, MeshFilter>();
        readonly Stack<MeshFilter> spare = new Stack<MeshFilter>();
        readonly List<object> gone = new List<object>();
        readonly HashSet<object> wanted = new HashSet<object>();
        readonly Dictionary<int, object> keys = new Dictionary<int, object>();
        float checkIn;

        public int Shown => shown.Count;
        public void Bind(LootField f, LootShapes s, Transform p) { field = f; shapes = s; player = p; f.Changed += () => checkIn = 0; }

        void LateUpdate()
        {
            if (field == null || (checkIn -= Time.deltaTime) > 0) return;
            checkIn = 0.4f; wanted.Clear();
            Vector3 me = player.position;
            for (int i = 0; i < field.Spots; i++)
            {
                Vector3 p = field.Position(i);
                if ((p - me).sqrMagnitude > Far * Far) continue;
                var s = field.At(i); if (s == null) continue;
                if (!keys.TryGetValue(i, out var k)) keys[i] = k = i;
                Show(k, s, p, i);
            }
            foreach (var d in field.Dropped)
            {
                var p = new Vector3(d.X, d.Y, d.Z);
                if ((p - me).sqrMagnitude <= Far * Far) Show(d, d.Item, p, (int)(d.X * 131 + d.Z * 977));
            }
            gone.Clear(); foreach (var k in shown.Keys) if (!wanted.Contains(k)) gone.Add(k);
            foreach (var k in gone) { shown[k].gameObject.SetActive(false); spare.Push(shown[k]); shown.Remove(k); }
        }

        static Mesh quad;
        static Mesh Quad()
        {
            if (quad != null) return quad;
            quad = new Mesh { name = "Contact", vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) }, uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            quad.RecalculateBounds(); return quad;
        }

        void Show(object key, ItemStack s, Vector3 p, int salt)
        {
            var mesh = shapes.Get(s.Id); if (mesh == null) return;
            wanted.Add(key);
            if (shown.TryGetValue(key, out var f)) { if (f.sharedMesh != mesh) { f.sharedMesh = mesh; f.GetComponent<MeshRenderer>().sharedMaterial = shapes.Look(s.Id); } return; }
            if (spare.Count > 0) { f = spare.Pop(); f.gameObject.SetActive(true); }
            else
            {
                var o = new GameObject("Loot"); o.transform.SetParent(transform, false); f = o.AddComponent<MeshFilter>();
                if (shapes.contact != null)
                {
                    var g = new GameObject("Contact"); g.transform.SetParent(o.transform, false); g.AddComponent<MeshFilter>().sharedMesh = Quad();
                    var q = g.AddComponent<MeshRenderer>(); q.sharedMaterial = shapes.contact; q.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; q.receiveShadows = false;
                }
                var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = shapes.material; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            }
            f.sharedMesh = mesh; f.GetComponent<MeshRenderer>().sharedMaterial = shapes.Look(s.Id); shown[key] = f;
            if (f.transform.childCount > 0)      // 品物の輪郭より少し広い、柔らかい暗がり
            { var b = mesh.bounds; var c = f.transform.GetChild(0); c.localPosition = new Vector3(b.center.x, 0.004f, b.center.z); c.localScale = new Vector3(b.size.x * 1.5f + 0.05f, 1, b.size.z * 1.5f + 0.05f); }
            // 棚や床の面に載せ、斜面では地面に沿わせる
            Vector3 up = Vector3.up;
            if (Physics.Raycast(p + Vector3.up * 0.35f, Vector3.down, out var h, 1.4f, WorldLink.Walls, QueryTriggerInteraction.Ignore)) { p = h.point; if (h.normal.y > 0.75f) up = h.normal; }
            f.transform.SetPositionAndRotation(p, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0, Mathf.Repeat(salt * 137.508f, 360), 0));
        }
    }
}
