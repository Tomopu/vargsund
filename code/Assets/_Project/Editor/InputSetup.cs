using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;
#if UNITY_IOS
using UnityEditor.iOS.Xcode;
#endif

namespace Vargsund.EditorTools
{
    /// <summary>新しい入力方式を有効にし、iOS にコントローラー対応を宣言する。</summary>
    public static class InputSetup
    {
        public static void Run()
        {
            var o = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            o.FindProperty("activeInputHandler").intValue = 1;
            o.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log("[Vargsund] input ok");
        }

#if UNITY_IOS
        [PostProcessBuild(50)]
        static void Declare(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string file = Path.Combine(path, "Info.plist");
            var plist = new PlistDocument();
            plist.ReadFromFile(file);
            plist.root.SetBoolean("GCSupportsControllerUserInteraction", true);
            plist.root.CreateArray("GCSupportedGameControllers").AddDict().SetString("ProfileName", "ExtendedGamepad");
            plist.root.SetString("CFBundleDevelopmentRegion", "ja");
            var languages = plist.root.CreateArray("CFBundleLocalizations");
            languages.AddString("ja"); languages.AddString("en");
            plist.WriteToFile(file);
        }
#endif
    }
}
