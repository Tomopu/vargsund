using System.Linq;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>人物のシェーダーを iOS（Metal）向けに、使う組み合わせ全部でコンパイルして調べる。</summary>
    public static class ShaderCheck
    {
        public static void Run()
        {
            const string path = CharacterPostprocessor.Root + "Shared/Character.shader"; AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); var sh = AssetDatabase.LoadAssetAtPath<Shader>(path); int n = 0, bad = 0, warn = 0;
            string[][] groups = { new[] { "", "_CUTOUT" }, new[] { "", "_HEAD" }, new[] { "", "_MAIN_LIGHT_SHADOWS", "_MAIN_LIGHT_SHADOWS_CASCADE" }, new[] { "", "_ADDITIONAL_LIGHTS_VERTEX", "_ADDITIONAL_LIGHTS" }, new[] { "", "_ADDITIONAL_LIGHT_SHADOWS" }, new[] { "", "_SHADOWS_SOFT", "_SHADOWS_SOFT_LOW", "_SHADOWS_SOFT_MEDIUM" }, new[] { "", "_SCREEN_SPACE_OCCLUSION" }, new[] { "", "_CLUSTER_LIGHT_LOOP" }, new[] { "", "FOG_LINEAR", "FOG_EXP", "FOG_EXP2" }, new[] { "", "INSTANCING_ON" } };
            var sub = ShaderUtil.GetShaderData(sh).GetSubshader(0);
            for (int p = 0; p < sub.PassCount; p++)
            {
                var pass = sub.GetPass(p); var use = pass.Name == "Forward" ? groups : new[] { groups[0], groups[9] };
                foreach (var stage in new[] { ShaderType.Vertex, ShaderType.Fragment })
                {
                    // 体・頭 × 影の段 × 追加の光 × 霧 は総当たり。残りは、基準の設定から1つずつ変える
                    var sets = new System.Collections.Generic.HashSet<string>(); string J(System.Collections.Generic.IEnumerable<string> x) => string.Join(" ", x.Where(y => y != ""));
                    if (pass.Name == "Forward")
                    {
                        string[] looks = { "", "_CUTOUT", "_CUTOUT _HEAD" }, common = { "_MAIN_LIGHT_SHADOWS_CASCADE", "_ADDITIONAL_LIGHTS", "_SHADOWS_SOFT", "FOG_EXP2" };
                        foreach (var look in looks) { foreach (var a in groups[2]) foreach (var b in groups[3]) foreach (var c in groups[8]) sets.Add(J(new[] { look, a, b, c, a == "" ? "" : "_SHADOWS_SOFT" })); foreach (int g in new[] { 4, 5, 6, 7, 9 }) foreach (var x in groups[g]) sets.Add(J(new[] { look }.Concat(common.Where(y => g != 5 || y != "_SHADOWS_SOFT")).Append(x))); }
                    }
                    else foreach (var a in groups[0]) foreach (var b in groups[9]) sets.Add(J(new[] { a, b }));
                    foreach (var set in sets)
                    {
                        var kw = set.Split(' ').Where(x => x != "").ToArray();
                        var r = pass.CompileVariant(stage, kw, ShaderCompilerPlatform.Metal, BuildTarget.iOS); n++;
                        foreach (var m in r.Messages) { if (m.severity == ShaderCompilerMessageSeverity.Error) bad++; else warn++; if (bad + warn < 12) Debug.Log($"[シェーダー] {pass.Name} {stage} [{string.Join(" ", kw)}] {m.severity} {m.message} 行{m.line}"); }
                        if (!r.Success && r.Messages.Length == 0) bad++;
                    }
                }
            }
            Debug.Log($"[シェーダー] iOS Metal 組み合わせ {n}、エラー {bad}、警告 {warn}");
            foreach (var f in new[] { "SurvivorM/SurvivorM", "Animations/Walk" }) { var g = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPostprocessor.Root + f + ".fbx"); var imp = (ModelImporter)AssetImporter.GetAtPath(CharacterPostprocessor.Root + f + ".fbx"); foreach (var t in g.GetComponentsInChildren<Transform>(true).Take(4)) Debug.Log($"[縮尺] {f} fileScale={imp.fileScale} global={imp.globalScale} {t.name} pos={t.localPosition:F3} scale={t.localScale:F2}"); }
            EditorApplication.Exit(bad > 0 ? 1 : 0);
        }
    }
}
