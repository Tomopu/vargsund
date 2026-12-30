using UnityEngine;
using Vargsund.World;

namespace Vargsund.UI
{
    /// <summary>音量と画質。端末に残し、起動の時に当てる。</summary>
    public static class UserSettings
    {
        const string VolumeKey = "volume", QualityKey = "quality", ShakeKey = "shake", TextKey = "text", HearKey = "hearing";
        /// <summary>true の間は、音量を変えても鳴らさない。シミュレータと試験で使う。</summary>
        public static bool Silent = System.Environment.GetEnvironmentVariable("SIMULATOR_UDID") != null && System.Environment.GetEnvironmentVariable("VARGSUND_SOUND") != "1";

        public static float Volume { get => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1)); set { PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value)); ApplyVolume(); } }
        /// <summary>0 は自動、1〜3 は低・中・高で固定。</summary>
        public static int Quality { get => Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, 0), 0, 3); set { PlayerPrefs.SetInt(QualityKey, value); ApplyQuality(); } }

        /// <summary>画面の揺れ。0 切、1 弱、2 標準。</summary>
        public static int Shake { get => Mathf.Clamp(PlayerPrefs.GetInt(ShakeKey, 2), 0, 2); set { PlayerPrefs.SetInt(ShakeKey, value); ApplyShake(); } }
        static void ApplyShake() => Vargsund.App.Feel.ShakeScale = Shake == 0 ? 0 : Shake == 1 ? 0.45f : 1;
        /// <summary>音の向きを弧で出すか。毎フレーム見るので、値を手元に置く。</summary>
        public static bool Hearing { get { hearing ??= PlayerPrefs.GetInt(HearKey, 0) == 1; return hearing.Value; } set { hearing = value; PlayerPrefs.SetInt(HearKey, value ? 1 : 0); } }
        static bool? hearing;
        /// <summary>小さい文字を大きくするか。</summary>
        public static bool LargeText { get { large ??= PlayerPrefs.GetInt(TextKey, 0) == 1; return large.Value; } set { large = value; PlayerPrefs.SetInt(TextKey, value ? 1 : 0); } }
        static bool? large;
        /// <summary>左にも撃つボタンを置くか。最初は置く。</summary>
        public static bool LeftFire { get => PlayerPrefs.GetInt("leftfire", 1) == 1; set => PlayerPrefs.SetInt("leftfire", value ? 1 : 0); }
        /// <summary>端末に残した値を読み直す。</summary>
        public static void Reload() { hearing = large = null; ApplyShake(); }

        public static void Apply() { Reload(); if (PlayerPrefs.HasKey(VolumeKey)) ApplyVolume(); if (PlayerPrefs.HasKey(QualityKey)) ApplyQuality(); }
        static void ApplyVolume() { float v = Volume; AudioListener.volume = Silent ? 0 : v * v; }      // 耳には2乗の方が均等に聞こえる
        static void ApplyQuality()
        {
            var a = Object.FindFirstObjectByType<AdaptiveQuality>(); if (a == null) return; int q = Quality;
            a.automatic = q == 0; if (q > 0) a.Set(q == 1 ? 0 : q == 2 ? 2 : 4);
        }
        public static void Save() => PlayerPrefs.Save();
    }
}
