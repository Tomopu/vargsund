using UnityEngine;
using UnityEngine.UI;
using Vargsund.App;

namespace Vargsund.UI
{
    /// <summary>ゲームの絵が画面に出てから、iOS 側で重ねている起動画面の絵（iOS/LaunchCover.mm）を外す。</summary>
    sealed class Uncover : MonoBehaviour
    {
#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void VargsundUncover();
#else
        static void VargsundUncover() { }
#endif
        void Awake() => DontDestroyOnLoad(gameObject);
        System.Collections.IEnumerator Start() { for (int i = 0; i < 3; i++) yield return new WaitForEndOfFrame(); yield return null; VargsundUncover(); Destroy(gameObject); }
    }

    /// <summary>絵で画面いっぱいを満たす。開いた直後に向きが変わっても、いまの画面の大きさに合わせ続ける。</summary>
    sealed class Fill : MonoBehaviour
    {
        public float Aspect = 1;
        void Start() => LateUpdate();
        void LateUpdate() { var r = (RectTransform)transform; var all = ((RectTransform)r.parent).rect.size; if (all.x <= 0 || all.y <= 0) return; float h = Mathf.Max(all.y, all.x / Aspect); r.anchorMin = r.anchorMax = r.pivot = Vector2.one * 0.5f; r.anchoredPosition = Vector2.zero; r.sizeDelta = new Vector2(h * Aspect, h); }
    }

    /// <summary>GameBoot が世界の用意を終えたら、画面を重ねる。場面に置く物は要らない。</summary>
    public static class UiStart
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Listen() { GameBoot.Ready -= Open; GameBoot.Ready += Open; }

        /// <summary>起動の場面だけ：iOS の起動画面と同じ絵を続けて出し、世界を読み込む間も途切れさせない。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Cover() { if (Object.FindFirstObjectByType<GameBoot>() != null) Curtain = Make(); new GameObject("Uncover").AddComponent<Uncover>(); }
        /// <summary>今かぶせている覆い。開始画面の準備が済んだら Hud が薄くして消す。</summary>
        public static GameObject Curtain;

        public static GameObject Make()
        {
            var top = new GameObject("Curtain", typeof(RectTransform)) { layer = 5 }; Object.DontDestroyOnLoad(top); var c = top.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 100; top.AddComponent<CanvasGroup>().blocksRaycasts = false;
            var ground = UiKit.Box("Black", top.transform).gameObject.AddComponent<Image>(); ground.raycastTarget = false; ground.color = new Color32(9, 11, 13, 255); ground.Stretch();
            var art = Resources.Load<Texture2D>("launch_screen"); if (art == null) return top; var pic = UiKit.Box("Launch", top.transform).gameObject.AddComponent<RawImage>(); pic.texture = art; pic.raycastTarget = false; pic.gameObject.AddComponent<Fill>().Aspect = (float)art.width / art.height; return top;
        }

        static void Open(WorldRun run) { var h = Hud.Attach(run); h.Bench = new WorkshopBench(run); h.Boot(); }
    }
}
