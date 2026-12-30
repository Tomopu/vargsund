using UnityEditor;
using UnityEngine;

namespace Vargsund.EditorTools
{
    /// <summary>しぶきと血の跡の材質を作る。-executeMethod Vargsund.EditorTools.FeelBuilder.Run</summary>
    public static class FeelBuilder
    {
        public static void Run()
        {
            AssetDatabase.Refresh();
            var p = Make("Puff", "Vargsund/Puff"); p.SetFloat("_Glow", 0); var g = Make("PuffGlow", "Vargsund/Puff"); g.SetFloat("_Glow", 5); g.SetFloat("_Noise", 0.1f); g.SetFloat("_Hard", 0.4f); Make("Stain", "Vargsund/Stain"); Make("Lens", "Vargsund/Lens"); AssetDatabase.SaveAssets(); Debug.Log("[Vargsund] feel materials ok");
        }
        static Material Make(string name, string shader)
        {
            string path = $"Assets/_Project/Resources/{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path); var s = Shader.Find(shader); if (s == null) throw new System.Exception("無い: " + shader);
            if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, path); } else m.shader = s; EditorUtility.SetDirty(m); return m;
        }
    }
}
