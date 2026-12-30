using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Vargsund.Core;
using Vargsund.World;

namespace Vargsund.App
{
    /// <summary>出来事の現場1つの見た目。今は仮の形（燃える輸送車と補給箱）。墜落の形ができたら差し替える。</summary>
    public sealed class EventScene : MonoBehaviour
    {
        static readonly int Thick = Shader.PropertyToID("_Thick");
        static Mesh column; MeshRenderer plume; Campfire blaze; Transform crate; MaterialPropertyBlock mb; float shown = -1; bool opened;
        public Vector3 CrateAt => crate.position + Vector3.up * 0.25f;

        public static EventScene Make(Happening h, Transform parent, LayerMask ground)
        {
            var s = new GameObject("Scene " + (HappeningKind)h.Kind).AddComponent<EventScene>(); s.transform.SetParent(parent, false); s.transform.SetPositionAndRotation(new Vector3(h.X, h.Y, h.Z), Quaternion.Euler(0, h.Heading, 0));
            s.Build(h, Resources.Load<EventShapes>("EventShapes"), ground); return s;
        }

        void Build(Happening h, EventShapes art, LayerMask ground)
        {
            mb = new MaterialPropertyBlock(); bool convoy = h.Kind == (int)HappeningKind.Convoy;
            if (convoy)
            {   // 片側の車輪が溝に落ちて傾いた車
                var v = Part("vehicle", art != null ? art.vehicle : null, art != null ? art.vehicleMat : null, new Vector3(0, 0, 0), Quaternion.identity, new Vector3(2.0f, 1.9f, 4.6f), ground, true); Settle(v, 0.8f, 1.5f, ground); v.rotation *= Quaternion.Euler(0, 0, 4); v.position -= v.up * 0.16f;
                var fire = Resources.Load<GameObject>("Campfire");
                if (fire != null)
                {
                    var o = Instantiate(fire, transform, false); o.name = "blaze"; o.transform.localPosition = new Vector3(0.1f, 0.75f, -1.75f); o.transform.localScale = Vector3.one * 2.1f; blaze = o.GetComponent<Campfire>();
                    var body = o.transform.Find("body"); if (body != null) body.gameObject.SetActive(false); foreach (var c in o.GetComponentsInChildren<Collider>()) c.enabled = false;
                }
            }
            crate = Part("crate", art != null ? art.crate : null, art != null ? art.crateMat : null, convoy ? new Vector3(1.9f, 0, -2.6f) : Vector3.zero, Quaternion.Euler(0, 24, 0), new Vector3(0.8f, 0.3f, 0.47f), ground, false);
            crate.localScale = Vector3.one * 1.5f; opened = !h.Opened; Open(h.Opened);
            var p = new GameObject("plume"); p.transform.SetParent(transform, false); p.transform.localPosition = convoy ? new Vector3(0.1f, 1.1f, -1.75f) : new Vector3(-1.2f, 0.1f, 0.6f);
            p.AddComponent<MeshFilter>().sharedMesh = Column(); plume = p.AddComponent<MeshRenderer>(); plume.sharedMaterial = art != null ? art.plume : null; plume.shadowCastingMode = ShadowCastingMode.Off; plume.receiveShadows = false; plume.enabled = false;
        }

        Transform Part(string n, Mesh m, Material mat, Vector3 at, Quaternion turn, Vector3 size, LayerMask ground, bool blocks)
        {
            var o = new GameObject(n).transform; o.SetParent(transform, false); o.localPosition = at; o.localRotation = turn;
            if (Physics.Raycast(o.position + Vector3.up * 2, Vector3.down, out var h, 5, ground, QueryTriggerInteraction.Ignore)) o.position = new Vector3(o.position.x, h.point.y + at.y, o.position.z);
            if (m != null) { o.gameObject.AddComponent<MeshFilter>().sharedMesh = m; var r = o.gameObject.AddComponent<MeshRenderer>(); var set = new Material[m.subMeshCount]; for (int i = 0; i < set.Length; i++) set[i] = mat; r.sharedMaterials = set; }
            var c = o.gameObject.AddComponent<BoxCollider>(); c.size = size; c.center = Vector3.up * size.y / 2;
            if (blocks) { var b = o.gameObject.AddComponent<NavMeshObstacle>(); b.shape = NavMeshObstacleShape.Box; b.size = size; b.center = c.center; b.carving = true; }
            return o;
        }

        /// <summary>四隅の地面の高さから、傾きを合わせて置く。車輪が浮かないように。</summary>
        static void Settle(Transform t, float halfWide, float halfLong, LayerMask ground)
        {
            Vector3 P(float x, float z) { var q = t.position + t.right * x + t.forward * z; return Physics.Raycast(q + Vector3.up * 3, Vector3.down, out var h, 7, ground, QueryTriggerInteraction.Ignore) && h.transform != t ? h.point : q; }
            var c = t.GetComponent<Collider>(); if (c != null) c.enabled = false; Vector3 a = P(-halfWide, halfLong), b = P(halfWide, halfLong), d = P(-halfWide, -halfLong), e = P(halfWide, -halfLong); if (c != null) c.enabled = true;
            Vector3 way = (a + b - d - e).normalized, up = Vector3.Cross(way, (b + e - a - d).normalized); t.SetPositionAndRotation((a + b + d + e) / 4, Quaternion.LookRotation(way, up));
        }

        /// <summary>開けた箱は、ふたを開けた代わりに手前へ横倒しにする（仮）。</summary>
        public void Open(bool on) { if (opened == on) return; opened = on; if (on) { crate.localRotation *= Quaternion.Euler(90, 0, 0); crate.localPosition += Vector3.up * 0.34f; } }

        public void Show(float smoke)
        {
            if (Mathf.Abs(smoke - shown) < 0.002f) return; shown = smoke; bool on = smoke > 0.01f;
            if (plume.enabled != on) plume.enabled = on; if (on) { mb.SetFloat(Thick, smoke); plume.SetPropertyBlock(mb); }
            if (blaze == null) return; blaze.Fuel = Mathf.Clamp(smoke, 0.1f, 0.96f); if (on && !blaze.Lit) blaze.Light(); else if (!on && blaze.Lit) blaze.Die();
        }

        /// <summary>煙の柱。44枚の柔らかい塊で、動きは VPlume.shader が作る。描画は1回。</summary>
        static Mesh Column()
        {
            if (column != null) return column; const int n = 44; var v = new Vector3[n * 4]; var u = new Vector2[n * 4]; var s = new Vector2[n * 4]; var t = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                for (int k = 0; k < 4; k++) { int j = i * 4 + k; u[j] = new Vector2(k is 1 or 2 ? 1 : 0, k > 1 ? 1 : 0); s[j] = new Vector2((i + 0.5f * Mathf.Repeat(i * 0.618f, 1)) / n, 0); }
                int a = i * 4, b = i * 6; t[b] = a; t[b + 1] = a + 2; t[b + 2] = a + 1; t[b + 3] = a; t[b + 4] = a + 3; t[b + 5] = a + 2;
            }
            column = new Mesh { name = "plume", vertices = v, uv = u, uv2 = s, triangles = t, bounds = new Bounds(new Vector3(0, 35, 0), new Vector3(150, 90, 150)) }; return column;
        }
    }
}
