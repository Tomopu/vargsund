using UnityEngine;
using Vargsund.App;
using Vargsund.Characters;

namespace Vargsund.UI
{
    /// <summary>
    /// 「今の格好」の人物。主人公の今の姿を写し取り、世界から離れた所で別のカメラに映す。
    /// 着せ替え（Outfit）の画面用カメラができたら、この中だけを差し替える。変わった時だけ描く。
    /// </summary>
    public sealed class PackFigure
    {
        const int Layer = 10; static readonly Vector3 Stage = new Vector3(0, 900, 0);
        readonly WorldRun run; readonly Transform root; readonly Camera cam; GameObject person; float yaw, wanted; bool dirty, stale; Outfit outfit;
        public RenderTexture Picture { get; private set; }

        public PackFigure(WorldRun run)
        {
            this.run = run; root = new GameObject("Pack figure").transform; root.position = Stage;
            var c = new GameObject("Camera"); c.transform.SetParent(root, false); c.transform.localPosition = new Vector3(0, 0.96f, 6.2f); c.transform.localRotation = Quaternion.Euler(0, 180, 0);
            cam = c.AddComponent<Camera>(); cam.enabled = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.clear; cam.cullingMask = 1 << Layer; cam.fieldOfView = 2 * Mathf.Atan(1.02f / 6.2f) * Mathf.Rad2Deg; cam.nearClipPlane = 1; cam.farClipPlane = 12; cam.allowHDR = false;
            Lamp(new Vector3(1.8f, 2.4f, 2.6f), 9, new Color(1, 0.96f, 0.9f)); Lamp(new Vector3(-2.2f, 1.7f, -1.6f), 7, new Color(0.84f, 0.92f, 1)); Lamp(new Vector3(-1.6f, 1, 2.8f), 3.5f, new Color(0.9f, 0.95f, 1));
            root.gameObject.SetActive(false);
        }

        void Lamp(Vector3 at, float power, Color c) { var l = new GameObject("Lamp").AddComponent<Light>(); l.transform.SetParent(root, false); l.transform.localPosition = at; l.type = LightType.Point; l.range = 8; l.intensity = power; l.color = c; l.cullingMask = 1 << Layer; l.shadows = LightShadows.None; }

        public void Open(int height)
        {
            int w = Mathf.RoundToInt(height * 0.56f);
            if (Picture == null || Picture.height != height) { if (Picture != null) Picture.Release(); Picture = new RenderTexture(w, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4, name = "Pack figure" }; cam.targetTexture = Picture; }
            yaw = wanted = -22; Listen(run.Game.Player.GetComponentInChildren<Outfit>()); Copy();
        }

        void Listen(Outfit o) { if (outfit != null) outfit.Changed -= Renew; outfit = o; if (outfit != null) outfit.Changed += Renew; }
        void Renew() => stale = true;
        /// <summary>持ち物が変わった。姿の切り替えが知らせを出すなら、それを待つ。</summary>
        public void Stale() { if (outfit == null) stale = true; }

        /// <summary>今の姿を写し取る。動きの仕組みは止め、形だけを使う。</summary>
        public void Copy()
        {
            stale = false; Drop(); var look = run.Game.Player.GetComponentInChildren<Animator>(); if (look == null) return;
            root.gameObject.SetActive(false); person = Object.Instantiate(look.gameObject, root, false);
            foreach (var b in person.GetComponentsInChildren<Behaviour>(true)) b.enabled = false;
            foreach (var t in person.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            foreach (var g in person.GetComponentsInChildren<LODGroup>(true)) { var all = g.GetLODs(); for (int i = 1; i < all.Length; i++) foreach (var r in all[i].renderers) if (r != null && System.Array.IndexOf(all[0].renderers, r) < 0) r.enabled = false; g.enabled = false; }
            person.transform.localPosition = Vector3.zero; dirty = true;
        }

        void Drop() { if (person == null) return; person.SetActive(false); Object.Destroy(person); person = null; }
        public void Close() { Listen(null); Drop(); root.gameObject.SetActive(false); }
        public void Destroy() { Listen(null); if (root != null) Object.Destroy(root.gameObject); if (Picture != null) Picture.Release(); }

        public void Turn(float degrees) { yaw = wanted = yaw + degrees; dirty = true; }
        public void Face(bool back) { float t = back ? -160 : -22; wanted = yaw + Mathf.DeltaAngle(yaw, t); }
        public bool FacingBack => Mathf.Abs(Mathf.DeltaAngle(wanted, -160)) < 60;
        /// <summary>体の点へ線を引いてよい向きか。なぞって回した後は、位置が合わないので引かない。</summary>
        public bool Posed => Mathf.Abs(Mathf.DeltaAngle(yaw, -22)) < 3 || Mathf.Abs(Mathf.DeltaAngle(yaw, -160)) < 3;

        public void Tick(float dt)
        {
            if (Mathf.Abs(wanted - yaw) > 0.1f) { yaw = Mathf.Lerp(yaw, wanted, 1 - Mathf.Exp(-12 * dt)); if (Mathf.Abs(wanted - yaw) <= 0.1f) yaw = wanted; dirty = true; }
            if (stale) Copy();
            if (!dirty || person == null) return; dirty = false;
            person.transform.localRotation = Quaternion.Euler(0, yaw, 0); root.gameObject.SetActive(true); cam.Render(); root.gameObject.SetActive(false);
        }
    }
}
