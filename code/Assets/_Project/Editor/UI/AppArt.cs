using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Callbacks;
using UnityEngine;

namespace Vargsund.UI.EditorTools
{
    /// <summary>アイコンと起動画面を入れる。案を替える時は Art/UI/App の3枚を差し替えて Run。-executeMethod Vargsund.UI.EditorTools.AppArt.Run</summary>
    public static class AppArt
    {
        const string Dir = "Assets/_Project/Art/UI/App/"; static readonly Color ground = new Color32(9, 11, 13, 255);

        public static void Run()
        {
            AssetDatabase.Refresh(); foreach (var n in new[] { "icon", "icon_dark", "icon_tinted", "launch" })
            { var t = (TextureImporter)AssetImporter.GetAtPath(Dir + n + ".png"); t.textureType = TextureImporterType.Default; t.mipmapEnabled = false; t.npotScale = TextureImporterNPOTScale.None; t.maxTextureSize = 4096; t.textureCompression = TextureImporterCompression.Uncompressed; t.alphaSource = TextureImporterAlphaSource.None; t.SaveAndReimport(); }
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { Load("icon") }, IconKind.Any); var launch = Load("launch");
            PlayerSettings.iOS.SetiPhoneLaunchScreenType(iOSLaunchScreenType.ImageAndBackgroundRelative); PlayerSettings.iOS.SetiPadLaunchScreenType(iOSLaunchScreenType.ImageAndBackgroundRelative);
            foreach (iOSLaunchScreenImageType k in System.Enum.GetValues(typeof(iOSLaunchScreenImageType))) PlayerSettings.iOS.SetLaunchScreenImage(launch, k);
            PlayerSettings.SplashScreen.show = false; PlayerSettings.SplashScreen.showUnityLogo = false; PlayerSettings.SplashScreen.backgroundColor = ground;
            var all = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            foreach (var k in new[] { "iOSLaunchScreenBackgroundColor", "iOSLaunchScreeniPadBackgroundColor" }) { var p = all.FindProperty(k); if (p != null && p.propertyType == SerializedPropertyType.Color) p.colorValue = ground; else Debug.LogWarning("[UI] 起動画面の地の色を入れられない: " + k); }
            all.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets(); Debug.Log($"[UI] アイコンと起動画面を入れた splash={PlayerSettings.SplashScreen.show}");
        }
        static Texture2D Load(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + n + ".png") ?? throw new FileNotFoundException(n);

        /// <summary>iOS の「暗い」「色づけ」の絵は Unity の設定に無いので、書き出した後に Xcode の一覧へ足す。</summary>
        [PostProcessBuild(200)]
        public static void Variants(BuildTarget target, string folder)
        {
            if (target != BuildTarget.iOS) return; Board(folder, "LaunchScreen-iPhone", "LaunchScreen-iPhoneLandscape.png"); Board(folder, "LaunchScreen-iPad", "LaunchScreen-iPad.png"); string set = Path.Combine(folder, "Unity-iPhone/Images.xcassets/AppIcon.appiconset"); if (!Directory.Exists(set)) { Debug.LogWarning("[UI] アイコンの置き場所が無い: " + set); return; }
            Write(set);
        }
        /// <summary>起動画面を、絵で画面いっぱいに満たす配置に替える。Unity の物は絵を縮めて収めるので、ゲーム側の同じ絵へ移る時に大きさが跳ぶ。</summary>
        static void Board(string folder, string name, string art)
        {
            string file = Path.Combine(folder, name + ".storyboard"); if (!File.Exists(file) || !File.Exists(Path.Combine(folder, art))) { Debug.LogWarning("[UI] 起動画面が無い: " + file); return; } string C(int v) => (v / 255f).ToString("0.######", System.Globalization.CultureInfo.InvariantCulture); Color32 g = ground; string pins = "";
            foreach (var side in new[] { "top", "bottom", "leading", "trailing" }) pins += $"<constraint firstItem=\"art\" firstAttribute=\"{side}\" secondItem=\"root\" secondAttribute=\"{side}\" id=\"pin-{side}\"/>";
            File.WriteAllText(file, "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<document type=\"com.apple.InterfaceBuilder3.CocoaTouch.Storyboard.XIB\" version=\"3.0\" toolsVersion=\"15702\" targetRuntime=\"iOS.CocoaTouch\" propertyAccessControl=\"none\" useAutolayout=\"YES\" launchScreen=\"YES\" useTraitCollections=\"YES\" colorMatched=\"YES\" initialViewController=\"screen\"><dependencies><deployment identifier=\"iOS\"/><plugIn identifier=\"com.apple.InterfaceBuilder.IBCocoaTouchPlugin\" version=\"15704\"/></dependencies><scenes><scene sceneID=\"scene\"><objects><viewController id=\"screen\" sceneMemberID=\"viewController\"><view key=\"view\" contentMode=\"scaleToFill\" id=\"root\"><rect key=\"frame\" x=\"0\" y=\"0\" width=\"874\" height=\"402\"/><autoresizingMask key=\"autoresizingMask\" widthSizable=\"YES\" heightSizable=\"YES\"/><subviews><imageView userInteractionEnabled=\"NO\" contentMode=\"scaleAspectFill\" clipsSubviews=\"YES\" horizontalHuggingPriority=\"1\" verticalHuggingPriority=\"1\" horizontalCompressionResistancePriority=\"1\" verticalCompressionResistancePriority=\"1\" image=\"" + art + "\" translatesAutoresizingMaskIntoConstraints=\"NO\" id=\"art\"><rect key=\"frame\" x=\"0\" y=\"0\" width=\"874\" height=\"402\"/></imageView></subviews>"
                + $"<color key=\"backgroundColor\" red=\"{C(g.r)}\" green=\"{C(g.g)}\" blue=\"{C(g.b)}\" alpha=\"1\" colorSpace=\"custom\" customColorSpace=\"sRGB\"/><constraints>{pins}</constraints></view></viewController><placeholder placeholderIdentifier=\"IBFirstResponder\" id=\"first\" sceneMemberID=\"firstResponder\"/></objects></scene></scenes><resources><image name=\"{art}\" width=\"1366\" height=\"1024\"/></resources></document>\n");
        }
        public static void Write(string set)
        {
            foreach (var f in Directory.GetFiles(set)) File.Delete(f); foreach (var n in new[] { "icon", "icon_dark", "icon_tinted" }) File.Copy(Dir + n + ".png", Path.Combine(set, n + ".png"));
            string One(string file, string look) => "{\"filename\":\"" + file + ".png\",\"idiom\":\"universal\",\"platform\":\"ios\",\"size\":\"1024x1024\"" + (look == null ? "" : ",\"appearances\":[{\"appearance\":\"luminosity\",\"value\":\"" + look + "\"}]") + "}";
            File.WriteAllText(Path.Combine(set, "Contents.json"), "{\"images\":[" + One("icon", null) + "," + One("icon_dark", "dark") + "," + One("icon_tinted", "tinted") + "],\"info\":{\"author\":\"xcode\",\"version\":1}}");
        }
    }
}
