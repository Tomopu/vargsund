using UnityEngine;
using UnityEngine.InputSystem;
using Vargsund.Core;

namespace Vargsund.App
{
    /// <summary>手に伝わる振動。指で遊ぶ時は端末、コントローラーの時はコントローラーを震わせる。</summary>
    public sealed class Haptics : MonoBehaviour
    {
        public enum Kind { Light, Medium, Heavy, Rigid }
        const string Key = "haptics";
#if UNITY_IOS && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void VargsundTap(int kind, float strength);
#else
        static void VargsundTap(int kind, float strength) { }
#endif
        public static bool On { get => PlayerPrefs.GetInt(Key, 1) == 1; set { PlayerPrefs.SetInt(Key, value ? 1 : 0); PlayerPrefs.Save(); } }
        public WorldRun Run; float left, low, high; public int Taps { get; private set; }

        public void Tap(Kind k, float strength, float seconds = 0.12f)
        {
            if (!On) return; Taps++;
            if (Run.ActiveDevice == Device.Gamepad && Gamepad.current != null) { low = Mathf.Max(low, strength * (k == Kind.Heavy ? 0.9f : 0.5f)); high = Mathf.Max(high, strength * (k == Kind.Rigid ? 0.9f : 0.4f)); left = Mathf.Max(left, seconds); Gamepad.current.SetMotorSpeeds(low, high); }
            else VargsundTap((int)k, Mathf.Clamp01(strength));
        }

        void Update() { if (left <= 0) return; left -= Time.unscaledDeltaTime; if (left <= 0) Quiet(); }
        void Quiet() { left = low = high = 0; Gamepad.current?.ResetHaptics(); }
        void OnDisable() => Quiet();
        void OnApplicationPause(bool p) { if (p) Quiet(); }
    }
}
