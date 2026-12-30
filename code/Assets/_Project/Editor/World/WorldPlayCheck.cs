using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Vargsund.World.EditorTools
{
    /// <summary>再生中の画面更新で草木が出るか、Camera.Render() と同じ絵かを調べ、実際の描画命令と三角形も数える。-quit は付けない。</summary>
    [InitializeOnLoad]
    public static class WorldPlayCheck
    {
        const string Key = "VargsundPlayCheck"; static Camera cam; static RenderTexture rt; static int frame, view; static ProfilerRecorder dc, tr, sp; static readonly StringBuilder log = new();
        static readonly (string n, Vector3 p, float yaw)[] V = { ("village", new(14, 0, -112), -13), ("beach", new(-72, 0, -376), 250), ("forest", new(130, 0, -160), 35), ("camp", new(60, 0, 384), 90), ("yard", new(6, 0, -44), 296), ("bridge", new(12, 0, 24), 347), ("clinic", new(8, 0, 190), 295), ("sawmill", new(88, 0, 14), 47), ("light", new(-326, 0, 184), 295), ("river", new(40, 0, 66), 45) };
        static WorldPlayCheck() { if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick; }
        public static void Run() { EditorSceneManager.OpenScene(WorldBuilder.Scene); SessionState.SetBool(Key, true); EditorApplication.update -= Tick; EditorApplication.update += Tick; EditorApplication.EnterPlaymode(); }
        static void Tick()
        {
            if (!EditorApplication.isPlaying) return; var sc = Object.FindFirstObjectByType<WorldScatter>(); if (!sc) return; if (Time.frameCount == frame) return; int step = Time.frameCount - frame; 
            if (!cam) { cam = WorldShots.Cam(); cam.tag = "MainCamera"; rt = new RenderTexture(1600, 740, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; cam.targetTexture = rt; dc = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"); tr = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"); sp = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count"); view = 0; frame = Time.frameCount; Place(sc); return; }
            if (step < 45) return; string n = V[view].n; Save("play/" + n + "_loop"); log.AppendLine($"{n}: 画面更新で描いた草木 {sc.Triangles} 三角形 / 実測 描画命令 {dc.LastValue} 三角形 {tr.LastValue} 素材の切替 {sp.LastValue}"); cam.transform.Rotate(0, 1, 0, Space.World); cam.Render(); Save("play/" + n + "_render"); view++; frame = Time.frameCount;
            if (view < V.Length) { Place(sc); return; } SessionState.SetBool(Key, false); EditorApplication.update -= Tick; Directory.CreateDirectory("Preview/world/checks"); File.WriteAllText("Preview/world/checks/play.txt", log.ToString()); Debug.Log("[play]\n" + log); EditorApplication.Exit(0);
        }
        static void Place(WorldScatter s) { var v = V[view]; cam.transform.SetPositionAndRotation(new Vector3(v.p.x, s.data.Height(v.p.x, v.p.z) + 1.65f, v.p.z), Quaternion.Euler(2, v.yaw, 0)); }
        static void Save(string n) { var o = RenderTexture.active; RenderTexture.active = rt; var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply(); RenderTexture.active = o; Directory.CreateDirectory("Preview/world/play"); File.WriteAllBytes("Preview/world/" + n + ".png", t.EncodeToPNG()); Object.DestroyImmediate(t); }
    }
}
