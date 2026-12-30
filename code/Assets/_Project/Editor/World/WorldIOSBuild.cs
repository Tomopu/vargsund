using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Vargsund.World.EditorTools
{
    /// <summary>世界の場面をビルドに登録し、iOS 向けに書き出して全シェーダーが通るか確かめる。環境変数 VS_IOS_OUT = 書き出し先。</summary>
    public static class WorldIOSBuild
    {
        public static void Register() { var l = EditorBuildSettings.scenes.ToList(); if (l.All(s => s.path != WorldBuilder.Scene)) { l.Add(new EditorBuildSettingsScene(WorldBuilder.Scene, true)); EditorBuildSettings.scenes = l.ToArray(); AssetDatabase.SaveAssets(); } Debug.Log("[ios] 登録 " + string.Join(", ", EditorBuildSettings.scenes.Select(s => s.path))); }
        /// <summary>Assets/_Project の全シェーダーを iOS (Metal) 向けに直接コンパイルする。場面から使われていない物も調べる。</summary>
        public static void Shaders()
        {
            AssetDatabase.Refresh(); var b = new StringBuilder(); int bad = 0, n = 0; var sets = new[] { new string[0], new[] { "_MAIN_LIGHT_SHADOWS_CASCADE", "_SHADOWS_SOFT", "_ADDITIONAL_LIGHTS", "FOG_EXP2" }, new[] { "INSTANCING_ON", "_MAIN_LIGHT_SHADOWS_CASCADE", "_ADDITIONAL_LIGHTS" } };
            foreach (var path in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/_Project" }).Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(q => q))
            {
                var sh = AssetDatabase.LoadAssetAtPath<Shader>(path); var d = ShaderUtil.GetShaderData(sh); int e = 0, c = 0; string first = ""; for (int i = 0; i < d.SubshaderCount; i++) { var ss = d.GetSubshader(i); for (int k = 0; k < ss.PassCount; k++) { var pass = ss.GetPass(k); foreach (var kw in sets) foreach (var t in new[] { UnityEditor.Rendering.ShaderType.Vertex, UnityEditor.Rendering.ShaderType.Fragment }) { if (!pass.HasShaderStage(t)) continue; var ok = kw.Where(q => sh.keywordSpace.FindKeyword(q).isValid).ToArray(); var r = pass.CompileVariant(t, ok, UnityEditor.Rendering.ShaderCompilerPlatform.Metal, BuildTarget.iOS); c++; if (!r.Success) { e++; if (first == "") first = pass.Name + ": " + (r.Messages.Length > 0 ? r.Messages[0].message : "?"); } } } } b.AppendLine($"{(e == 0 ? "合格" : "失敗")} {path} 組合せ {c} 失敗 {e} {first}"); n++; if (e > 0) bad++;
            }
            b.AppendLine($"合計 {n} 本中 失敗 {bad}"); Directory.CreateDirectory("Preview/world/checks"); File.WriteAllText("Preview/world/checks/shaders_ios.txt", b.ToString()); Debug.Log("[ios]\n" + b);
        }
        public static void Run()
        {
            Register(); string o = Environment.GetEnvironmentVariable("VS_IOS_OUT"); if (string.IsNullOrEmpty(o)) throw new Exception("VS_IOS_OUT が無い");
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { WorldBuilder.Scene }, locationPathName = o, target = BuildTarget.iOS, targetGroup = BuildTargetGroup.iOS, options = BuildOptions.None }); var b = new StringBuilder(); b.AppendLine($"結果 {r.summary.result} 誤り {r.summary.totalErrors} 時間 {r.summary.totalTime.TotalSeconds:0}s");
            var all = r.packedAssets.SelectMany(p => p.contents).ToArray(); b.AppendLine($"場面と素材 {all.Sum(a => (long)a.packedSize) / 1048576f:0.0}MB"); foreach (var g in all.GroupBy(a => a.type.Name).OrderByDescending(g => g.Sum(a => (long)a.packedSize)).Take(8)) b.AppendLine($"  {g.Key} {g.Sum(a => (long)a.packedSize) / 1048576f:0.0}MB");
            foreach (var a in all.Where(a => a.type == typeof(Shader)).Select(a => a.sourceAssetPath).Distinct().OrderBy(a => a)) b.AppendLine("  描画 " + a); foreach (var m in r.steps.SelectMany(s => s.messages).Where(m => m.type is LogType.Error or LogType.Exception)) b.AppendLine("  誤り " + m.content.Split('\n')[0]);
            Directory.CreateDirectory("Preview/world/checks"); File.WriteAllText("Preview/world/checks/ios.txt", b.ToString()); Debug.Log("[ios]\n" + b); EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
