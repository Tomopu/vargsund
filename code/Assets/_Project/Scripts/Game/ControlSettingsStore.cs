using System;
using UnityEngine;
using Vargsund.Core;

namespace Vargsund.Game
{
    /// <summary>操作の設定を端末に残す。生存者の記録とは別なので、死んでも消えない。</summary>
    public static class ControlSettingsStore
    {
        const string Key = "controls";

        public static ControlSettings Load()
        {
            var c = new ControlSettings();
            try { if (PlayerPrefs.HasKey(Key)) JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Key), c); }
            catch (ArgumentException) { c = new ControlSettings(); }
            c.Repair();
            return c;
        }

        public static void Save(ControlSettings c) { PlayerPrefs.SetString(Key, JsonUtility.ToJson(c)); PlayerPrefs.Save(); }
        public static void Reset() => PlayerPrefs.DeleteKey(Key);
    }
}
