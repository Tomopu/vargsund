using System;
using UnityEngine;
using Vargsund.Core;

namespace Vargsund.Game
{
    /// <summary>最初は端末の言語に合わせ（日本語以外は英語）、設定で選んだらそれを覚える。</summary>
    public static class LanguageChoice
    {
        const string Key = "language";
        public static event Action Changed;

        public static Language ForSystem(SystemLanguage s) => s == SystemLanguage.Japanese ? Language.Japanese : Language.English;

        public static void Load() => Words.Current = PlayerPrefs.HasKey(Key) ? (Language)PlayerPrefs.GetInt(Key) : ForSystem(Application.systemLanguage);

        public static void Choose(Language l)
        {
            Words.Current = l;
            PlayerPrefs.SetInt(Key, (int)l);
            Changed?.Invoke();
        }
    }
}
