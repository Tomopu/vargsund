using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Vargsund.App;

namespace Vargsund.EditorTools
{
    /// <summary>起動用の場面を作り、Xcode の形に書き出す。</summary>
    public static class AppBuild
    {
        const string Boot = "Assets/_Project/Scenes/Boot.unity", World = "Assets/_Project/Scenes/World.unity", Art = "Assets/_Project/Art/Characters/";

        public static void MakeBoot()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Camera").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.05f, 0.06f, 0.07f); cam.cullingMask = 0;
            var b = new GameObject("Boot").AddComponent<GameBoot>();
            b.PlayerLook = Need<GameObject>(Art + "SurvivorM/SurvivorM.prefab");
            b.InfectedLooks = new[] { "Medic", "Fisher", "Woods", "Towns", "Drifter" }.Select(n => Need<GameObject>($"{Art}Infected{n}/Infected{n}.prefab")).ToArray();
            b.Sounds = Need<SoundBank>(SoundBankBuilder.Asset);
            EditorSceneManager.SaveScene(scene, Boot);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Boot, true), new EditorBuildSettingsScene(World, true) };
        }

        static T Need<T>(string path) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new Exception("無い: " + path);

        public static void Simulator() => Build(iOSSdkVersion.SimulatorSDK, "Builds/ios-sim");
        public static void Device() => Build(iOSSdkVersion.DeviceSDK, "Builds/ios");

        static void Build(iOSSdkVersion sdk, string folder)
        {
            FeelBuilder.Run(); MakeBoot();
            var before = PlayerSettings.iOS.sdkVersion;
            PlayerSettings.iOS.sdkVersion = sdk; PlayerSettings.enableFrameTimingStats = true;      // 画質の自動調整と実機の計測に使う
            if (sdk == iOSSdkVersion.SimulatorSDK) PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
            try
            {
                var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Boot, World }, locationPathName = folder, target = BuildTarget.iOS, options = BuildOptions.Development });
                Debug.Log($"[Vargsund] build {r.summary.result} errors={r.summary.totalErrors} MB={r.summary.totalSize / 1048576f:F0} sec={r.summary.totalTime.TotalSeconds:F0}");
                if (r.summary.result != BuildResult.Succeeded) throw new Exception("書き出しに失敗");
            }
            finally { PlayerSettings.iOS.sdkVersion = before; AssetDatabase.SaveAssets(); }
        }
    }
}
