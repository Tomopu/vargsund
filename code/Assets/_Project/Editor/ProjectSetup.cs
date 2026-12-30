using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Vargsund.EditorTools
{
    /// <summary>iPhone / iPad 向けの基本設定。Unity -executeMethod Vargsund.EditorTools.ProjectSetup.Run で実行する。</summary>
    public static class ProjectSetup
    {
        const string Dir = "Assets/_Project/Settings/";

        public static void Run()
        {
            PlayerSettings.productName = "VARGSUND";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, "com.izumitomonari.vargsund");
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.iOS.targetOSVersionString = "17.0";
            PlayerSettings.iOS.requiresFullScreen = true;
            PlayerSettings.iOS.hideHomeButton = false;
            PlayerSettings.iOS.deferSystemGesturesMode = UnityEngine.iOS.SystemGestureDeferMode.All;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Dir + "Mobile_Renderer.asset");
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                    "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
                AssetDatabase.CreateAsset(renderer, Dir + "Mobile_Renderer.asset");
            }
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Dir + "Mobile_RP.asset");
            if (rp == null)
            {
                rp = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(rp, Dir + "Mobile_RP.asset");
            }
            rp.supportsHDR = true;
            rp.msaaSampleCount = 4;
            rp.shadowDistance = 70;
            rp.shadowCascadeCount = 2;
            EditorUtility.SetDirty(rp);
            GraphicsSettings.defaultRenderPipeline = rp;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = rp;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Vargsund] setup ok");
        }
    }
}
