using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Vargsund.Characters;
using Vargsund.Core;
using Vargsund.Game;

namespace Vargsund.App
{
    /// <summary>
    /// 銃を構えると、目の位置を照準の後ろへ移す。照準器が無ければ照門と照星で、あればガラスを通して狙う。
    /// スコープは、レンズの中だけを2台目のカメラの絵にする。外側は等倍のまま。倍率は品物ごとに決まっていて、画面では変えられない。
    /// 自動で狙いを合わせることはしない。
    /// </summary>
    [DefaultExecutionOrder(250)]        // 体の動き、両手と銃（GunHands 200）が決まった後に、銃の向きと目の位置を合わせる。前腕のねじれ（300）はこの後
    public sealed class Sights : MonoBehaviour
    {
        WorldRun run; GameSession game; Outfit outfit; GunHands hands; Animator body; Transform chest; Camera far; RenderTexture picture; Material lens; Shader shader;
        readonly List<Renderer> head = new List<Renderer>(); GameObject gun, glass; string mounted; Renderer lensShape; Quaternion lag = Quaternion.identity; Vector2 pupil, pupilSpeed; bool hidden; float fov = 58;
        Anchors at;

        /// <summary>覗き込みの進み 0〜1。</summary>
        public float Blend { get; private set; }
        public bool Through => Blend > 0.98f;
        /// <summary>今の倍率。照準器が無い時とドットは 1。</summary>
        public float Zoom { get; private set; } = 1;
        /// <summary>見回しの速さに掛ける。倍率が高いほどゆっくりにして、画面の中の動きをそろえる。</summary>
        public float LookScale => Mathf.Lerp(1, 1 / Mathf.Pow(Zoom, 0.85f), Blend);
        /// <summary>この画面を描いた、最終の目の位置と向き。狙いはここから出る。</summary>
        public Pose Final { get; private set; }
        public bool ScopeOn => far != null && far.enabled;

        // 銃と手だけを狭い画角で描く（景色は等倍のまま）。目を少し引いて望遠で見る形になり、照準器の台座・つまみ・レールが後ろの輪に隠れない
        const float IronTan = 0.287f, ScopeTan = 0.205f, LongBack = 0.04f, HandBack = 0.19f, HandTan = 0.182f; static NearView[] near; readonly List<GameObject> moved = new List<GameObject>(); float tan = 0.5f, grow = 1; GameObject plinth;
        /// <summary>銃と手が、景色より何倍大きく描かれているか。</summary>
        public float Grow => grow;
        /// <summary>銃の側の点を、画面で同じ所に見える景色側の点へ直す。銃口の火や煙を合わせるのに使う。</summary>
        public Vector3 Seen(Vector3 p) { if (grow <= 1.001f) return p; var l = Quaternion.Inverse(Final.rotation) * (p - Final.position); l.x *= grow; l.y *= grow; return Final.position + Final.rotation * l; }
        /// <summary>レールの無い機関部に足す台の高さ（m）。</summary>
        const float Plinth = 0.0094f;

        struct Anchors { public Vector3 eye, rear, front; public Transform rail; }

        public void Bind(WorldRun r)
        {
            run = r; game = r.Game; shader = Resources.Load<Material>("Lens")?.shader;
            var look = game.Player.GetComponentInChildren<Outfit>(); outfit = look; hands = look != null ? look.GetComponentInChildren<GunHands>() : null; body = look != null ? look.GetComponentInChildren<Animator>() : null; if (body == null) body = game.Player.GetComponentInChildren<Animator>();
            chest = body != null ? body.GetBoneTransform(HumanBodyBones.Chest) ?? body.GetBoneTransform(HumanBodyBones.Spine) : null;
            if (body != null) foreach (var s in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { string n = s.name; if (n.Contains("_Head") || n.Contains("Hair") || n.Contains("wool_cap") || n.Contains("Eye") || n.Contains("Lash") || n.Contains("Teeth")) head.Add(s); }
        }

        void OnDestroy() { Layer(false); if (outfit != null) outfit.ShowCloseHands(false); if (picture != null) picture.Release(); if (lens != null) Destroy(lens); }

        /// <summary>手の銃の目印。無い形は、外形から照準の線を推し量る。</summary>
        void Find()
        {
            var now = outfit != null ? outfit.Held : null; string sight = game.Life?.Pack.Held?.Sight ?? "";
            if (now == gun && sight == mounted) return;
            Layer(false); if (glass != null) Destroy(glass); if (plinth != null) Destroy(plinth); glass = plinth = null; lensShape = null; gun = now; mounted = sight; if (gun == null) return;
            var t = gun.transform; Transform rear = Deep(t, "sight_rear"), front = Deep(t, "sight_front"), eye = Deep(t, "eye"); at.rail = Deep(t, "rail");
            if (rear != null && front != null) { at.rear = t.InverseTransformPoint(rear.position); at.front = t.InverseTransformPoint(front.position); at.eye = eye != null ? t.InverseTransformPoint(eye.position) : at.rear - (at.front - at.rear).normalized * 0.12f; }
            else
            {
                var b = Box(t); Vector3 axis = b.size.z >= b.size.x ? Vector3.forward : Vector3.right; float half = Vector3.Dot(b.extents, axis);
                if (Vector3.Dot(t.TransformDirection(axis), game.Player.View.forward) < 0) axis = -axis;
                Vector3 up = Vector3.up * (b.extents.y + 0.004f); at.rear = b.center - axis * half * 0.35f + up; at.front = b.center + axis * half * 0.95f + up; at.eye = at.rear - axis * 0.13f;
            }
            // 長い銃は、機関部の後ろの面が画面の高さの4〜5割に収まるよう、目を少し引く
            if (sight == "" && rear != null && game.Life.Pack.Held.Type.Size > 2) at.eye -= (at.front - at.rear).normalized * LongBack;
            // 拳銃は腕を伸ばして構える。目から照門まで約52cm。画角を狭めて、画面での大きさは変えない
            if (sight == "" && rear != null && game.Life.Pack.Held.Type.Size <= 2) at.eye -= (at.front - at.rear).normalized * HandBack;
            if (sight == "") return;
            var prefab = Resources.Load<GameObject>("Sights/" + sight); if (prefab == null) return;
            var hold = at.rail != null ? at.rail : t; glass = Instantiate(prefab, hold, false); foreach (var c in glass.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = gun.layer;
            if (at.rail == null) glass.transform.localPosition = (at.rear + at.front) * 0.5f;
            else if (game.Life.Pack.Held.Id == "rifle" && Resources.Load<GameObject>("Sights/rail_base") is GameObject b) { plinth = Instantiate(b, hold, false); plinth.transform.localPosition = glass.transform.localPosition = Vector3.up * Plinth; foreach (var c in plinth.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = gun.layer; }
            Take(glass.transform);
        }

        /// <summary>照準器を使って狙う。eye と rear・front があればそれを、無ければ筒の中心を使う。</summary>
        void Take(Transform g)
        {
            var t = gun.transform; Transform eye = Deep(g, "eye"); Vector3 ahead = t.InverseTransformDirection(g.forward); Vector3 from = eye != null ? t.InverseTransformPoint(eye.position) : t.InverseTransformPoint(g.position) - ahead * 0.16f;
            at.eye = from; at.rear = from; at.front = from + ahead * 0.5f;
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials; bool any = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    string n = ms[i] != null ? ms[i].name.ToLowerInvariant() : ""; if (!n.Contains("lens")) continue; any = true;
                    if (n.Contains("rear") || Catalog.Get(mounted).Zoom <= 1 && lensShape == null) { if (lens == null) lens = new Material(shader); ms[i] = lens; lensShape = r; } else { var plain = new Material(shader); plain.SetFloat("_Mode", 0); ms[i] = plain; }
                }
                if (any) { r.sharedMaterials = ms; r.shadowCastingMode = ShadowCastingMode.Off; }
            }
        }

        static Transform Deep(Transform t, string name) { foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name == name) return c; return null; }
        static Bounds Box(Transform t) { bool any = false; Bounds b = default; foreach (var f in t.GetComponentsInChildren<MeshFilter>()) { var m = f.sharedMesh.bounds; for (int i = 0; i < 8; i++) { var p = t.InverseTransformPoint(f.transform.TransformPoint(m.center + Vector3.Scale(m.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1)))); if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); } } return b; }

        void Update() { if (hands != null && game != null) hands.Look = run.Aiming || Blend > 0 ? game.Player.View.rotation : (Quaternion?)null; }

        void LateUpdate()
        {
            if (game == null || chest == null) return; float dt = Time.deltaTime; var held = game.Life?.Pack.Held;
            Find();
            bool want = run.Aiming && gun != null && held != null && held.Type.Kind == ItemKind.Gun && game.Weapon.Reloading <= 0 && !game.Player.Vaulting;
            Zoom = held != null && !string.IsNullOrEmpty(held.Sight) && glass != null ? Mathf.Max(1, Catalog.Get(held.Sight).Zoom) : 1;
            Blend = Mathf.MoveTowards(Blend, want ? 1 : 0, dt / (Zoom > 1 ? 0.30f : 0.20f));
            Hide(Blend > 0.55f); if (outfit != null) outfit.ShowCloseHands(Blend > 0.35f);
            if (Blend <= 0) { if (far != null) far.enabled = false; lag = Quaternion.identity; Layer(false); Final = new Pose(run.Eye.transform.position, run.Eye.transform.rotation); return; }
            float k = Mathf.SmoothStep(0, 1, Blend); var eye = run.Eye; Quaternion look = eye.transform.rotation;

            // 銃は見ている向きへ少し遅れて付いてくる。胸から上をまとめて回すので、手と銃はずれない
            lag = Quaternion.Slerp(lag * Quaternion.Inverse(look) * last, Quaternion.identity, 1 - Mathf.Exp(-16 * dt)); if (Quaternion.Angle(lag, Quaternion.identity) > 6) lag = Quaternion.RotateTowards(Quaternion.identity, lag, 6); last = look;
            if (gun != null)
            {
                var t = gun.transform; Vector3 line = t.TransformDirection((at.front - at.rear).normalized); Quaternion nowAt = Quaternion.LookRotation(line, t.up), goal = Quaternion.Slerp(Quaternion.identity, lag, 0.5f) * look;
                Quaternion turn = goal * Quaternion.Inverse(nowAt); turn.ToAngleAxis(out float a, out Vector3 axis); if (a > 180) a -= 360; if (axis.sqrMagnitude > 0.5f) chest.rotation = Quaternion.AngleAxis(a * k, axis) * chest.rotation;
                Vector3 spot = t.TransformPoint(at.eye); eye.transform.position = Vector3.Lerp(eye.transform.position, spot, k);
            }
            eye.nearClipPlane = Mathf.Lerp(0.08f, 0.015f, k); fov = Mathf.Lerp(eye.fieldOfView, 54, k); eye.fieldOfView = fov;
            Layer(true); float wide = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad); tan = Mathf.Lerp(wide, Mathf.Min(wide, glass != null ? ScopeTan : held != null && held.Type.Size <= 2 ? HandTan : IronTan), k); grow = wide / tan; if (near != null) foreach (var n in near) n.Degrees = 2 * Mathf.Atan(tan) * Mathf.Rad2Deg;
            Glass(eye, k, dt); Final = new Pose(eye.transform.position, eye.transform.rotation);
        }
        Quaternion last = Quaternion.identity;

        /// <summary>覗いている間だけ、体と銃を「手前」の層へ移す。描き終わりは元の層に戻す。</summary>
        void Layer(bool on)
        {
            if (!on) { if (moved.Count == 0) return; foreach (var o in moved) if (o != null) o.layer = WorldLink.PlayerLayer; moved.Clear(); grow = 1; return; }
            if (moved.Count > 0) return; near ??= Resources.FindObjectsOfTypeAll<NearView>();
            foreach (var r in game.Player.GetComponentsInChildren<Renderer>(true)) if (r.gameObject.layer == WorldLink.PlayerLayer) { r.gameObject.layer = WorldLink.NearLayer; moved.Add(r.gameObject); }
        }

        void Hide(bool on)
        {
            if (hidden == on) return; hidden = on; foreach (var r in head) if (r != null) r.shadowCastingMode = on ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            if (!on && run.Eye != null) run.Eye.nearClipPlane = 0.08f;
        }

        void Glass(Camera eye, float k, float dt)
        {
            if (lens == null || lensShape == null) { if (far != null) far.enabled = false; return; }
            var g = glass.transform; bool scope = Zoom > 1;
            lens.SetFloat("_Mode", scope ? (Blend > 0.35f ? 1 : 0) : 2); lens.SetVector("_Forward", g.forward); lens.SetVector("_Up", g.up); lens.SetFloat("_Zoom", Zoom); lens.SetFloat("_Grow", grow);
            if (!scope) { if (far != null) far.enabled = false; return; }

            // レンズが画面で占める丸
            Vector3 mid = lensShape.bounds.center; float size = Mathf.Min(LensRadius(), 0.03f); Vector3 c = eye.WorldToViewportPoint(mid), up = eye.WorldToViewportPoint(mid + eye.transform.up * size);
            float radius = Mathf.Abs(up.y - c.y) * grow; c.x = 0.5f + (c.x - 0.5f) * grow; c.y = 0.5f + (c.y - 0.5f) * grow; lens.SetVector("_Lens", new Vector4(c.x, c.y, radius, 0));
            // 目のずれ。素早く振ると、ひとみの影が縁から差し込む
            Vector3 off = Quaternion.Inverse(eye.transform.rotation) * (lag * eye.transform.forward); pupil = Vector2.SmoothDamp(pupil, new Vector2(-off.x, -off.y) * 7, ref pupilSpeed, 0.07f, 50, Mathf.Max(dt, 0.0001f)); lens.SetVector("_Pupil", pupil); lens.SetFloat("_Open", Mathf.Lerp(0.2f, 1.02f, Mathf.InverseLerp(0.55f, 1, Blend)));

            if (far == null)
            {
                far = new GameObject("ScopeEye").AddComponent<Camera>(); far.transform.SetParent(transform, false); int px = SystemInfo.systemMemorySize > 5000 ? 768 : 512;
                picture = new RenderTexture(px, px, 24, RenderTextureFormat.DefaultHDR) { name = "Scope", antiAliasing = 2 }; far.targetTexture = picture; far.nearClipPlane = 0.4f; far.farClipPlane = 1600; far.allowHDR = true; far.depth = eye.depth - 1;
                far.cullingMask = eye.cullingMask & ~(1 << WorldLink.PlayerLayer | 1 << WorldLink.NearLayer); far.clearFlags = eye.clearFlags; far.backgroundColor = eye.backgroundColor;
                var u = far.GetUniversalAdditionalCameraData(); u.renderPostProcessing = false; u.renderShadows = true; u.requiresColorOption = CameraOverrideOption.Off; u.requiresDepthOption = CameraOverrideOption.Off;
                lens.SetTexture("_View", picture);
            }
            // レンズの丸が占める角度を倍率で割った範囲だけを写す
            float seen = Mathf.Atan(Mathf.Tan(eye.fieldOfView * 0.5f * Mathf.Deg2Rad) * radius * 2) * Mathf.Rad2Deg; far.fieldOfView = Mathf.Clamp(2 * seen / Zoom, 0.6f, 30);
            far.transform.SetPositionAndRotation(eye.transform.position + eye.transform.forward * 0.5f, eye.transform.rotation); far.enabled = Blend > 0.35f;
        }

        float LensRadius() { var e = lensShape.localBounds.extents; var s = lensShape.transform.lossyScale; float x = e.x * Mathf.Abs(s.x), y = e.y * Mathf.Abs(s.y), z = e.z * Mathf.Abs(s.z); float most = Mathf.Max(x, Mathf.Max(y, z)), least = Mathf.Min(x, Mathf.Min(y, z)); return lensShape.GetComponent<MeshFilter>() != null && lensShape.sharedMaterials.Length == 1 ? x + y + z - most - least : 0.017f; }
    }
}
