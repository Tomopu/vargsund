using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Vargsund.App
{
    /// <summary>手前の層（覗いている間の体・銃・照準器）だけを、景色とは別の画角で描く。</summary>
    public sealed class NearView : RenderObjects
    {
        public float Degrees { set { settings.cameraSettings.overrideCamera = true; settings.cameraSettings.cameraFieldOfView = value; } }

        public static NearView Make(bool glass)
        {
            var v = CreateInstance<NearView>(); v.name = glass ? "NearGlass" : "NearSolid"; v.settings.passTag = v.name; v.settings.Event = glass ? RenderPassEvent.AfterRenderingTransparents : RenderPassEvent.AfterRenderingOpaques;
            v.settings.filterSettings.RenderQueueType = glass ? RenderQueueType.Transparent : RenderQueueType.Opaque; v.settings.filterSettings.LayerMask = 1 << WorldLink.NearLayer; v.settings.overrideMode = RenderObjectsSettings.OverrideMaterialMode.None; v.settings.cameraSettings.overrideCamera = false; v.settings.cameraSettings.restoreCamera = true; return v;
        }

        /// <summary>覗くまでは何も描かない。</summary>
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data) { if (settings.cameraSettings.overrideCamera && data.cameraData.cameraType == CameraType.Game && data.cameraData.renderType == CameraRenderType.Base) base.AddRenderPasses(renderer, ref data); }
    }
}
