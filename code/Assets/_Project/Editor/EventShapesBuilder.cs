using System;
using UnityEditor;
using UnityEngine;
using Vargsund.App;

namespace Vargsund.EditorTools
{
    /// <summary>大きな出来事の仮の形と煙の材質を用意する。-executeMethod Vargsund.EditorTools.EventShapesBuilder.Run</summary>
    public static class EventShapesBuilder
    {
        const string Gen = "Assets/_Project/Art/World/Generated/", Asset = "Assets/_Project/Resources/EventShapes.asset", Plume = "Assets/_Project/Resources/Plume.mat";
        static T Need<T>(string p) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(p) ?? throw new Exception("無い: " + p);

        public static void Run()
        {
            AssetDatabase.Refresh();
            var m = AssetDatabase.LoadAssetAtPath<Material>(Plume); if (m == null) { m = new Material(Shader.Find("Vargsund/Plume")); AssetDatabase.CreateAsset(m, Plume); }
            var s = AssetDatabase.LoadAssetAtPath<EventShapes>(Asset); if (s == null) { s = ScriptableObject.CreateInstance<EventShapes>(); AssetDatabase.CreateAsset(s, Asset); }
            s.vehicle = Need<Mesh>(Gen + "Mesh/b_van_LOD0_arch.asset"); s.vehicleMat = Need<Material>(Gen + "Arch.mat"); s.crate = Need<Mesh>(Gen + "Mesh/p_milcrate_LOD0_prop.asset"); s.crateMat = Need<Material>(Gen + "Prop.mat"); s.plume = m;
            EditorUtility.SetDirty(s); AssetDatabase.SaveAssets(); Debug.Log("[Vargsund] event shapes ok");
        }
    }
}
