using UnityEngine;

namespace Vargsund.Game
{
    /// <summary>1pt が何画素か。押せる範囲と絵の両方が、必ずここを使う。Screen.dpi からの計算は iPad で小さく出るので使わない。</summary>
    public static class DisplayScale
    {
#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern float VargsundViewWidth();
        public static float PixelsPerPoint { get { float w = VargsundViewWidth(); return w > 1 ? Mathf.Max(1, Screen.width / w) : Mathf.Max(1, Screen.dpi / 160); } }
#else
        public static float PixelsPerPoint => Mathf.Max(1, Screen.dpi / 160);
#endif
    }
}
