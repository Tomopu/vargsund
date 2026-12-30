#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Vargsund.App;
using Vargsund.Core;
using Vargsund.Game;

/// <summary>斜面で倒れた体が、宙に浮いたり地面に埋まったりしないかを測る。</summary>
public class FallenTests
{
    [TearDown] public void Down() { Time.captureDeltaTime = 0; GroundFit.Off = false; }

    [UnityTest, Timeout(180000)] public IEnumerator 斜面で倒れても浮かない()
    {
        var old = SceneManager.GetActiveScene(); var scene = SceneManager.CreateScene("Fallen"); SceneManager.SetActiveScene(scene); Time.captureDeltaTime = 1 / 30f;
        var sun = new GameObject("sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(50, 30, 0); sun.shadows = LightShadows.Soft; var cam = new GameObject("cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.55f, .6f, .65f); cam.fieldOfView = 34;
        var bad = new List<string>(); const int W = 420, H = 300; var cases = new[] { (0f, 0f), (20f, 0f), (-20f, 0f), (32f, 0f), (-32f, 0f), (0f, 25f) }; var sheet = new Texture2D(W * cases.Length, H * 4, TextureFormat.RGB24, false); int col = 0;
        foreach (var (pitch, roll) in cases)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.transform.localScale = new Vector3(14, 1, 14); floor.transform.rotation = Quaternion.Euler(pitch, 0, roll); Vector3 n = floor.transform.up; floor.transform.position = new Vector3(0, 700, 0) - n * .5f;
            var nav = floor.AddComponent<NavMeshSurface>(); nav.collectObjects = CollectObjects.Children; nav.BuildNavMesh(); yield return null;
            for (int row = 0; row < 4; row++)
            {
                bool fixedNow = row >= 2; int variant = row % 2; GroundFit.Off = !fixedNow;
                var go = new GameObject("inf") { layer = WorldLink.InfectedLayer }; go.transform.position = new Vector3(0, 700, 0); var agent = go.AddComponent<NavMeshAgent>(); var actor = go.AddComponent<InfectedActor>(); actor.Eyes = go.transform;
                var look = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Characters/InfectedMedic/InfectedMedic.prefab"), go.transform, false); foreach (var c in look.GetComponentsInChildren<Collider>()) c.enabled = false;
                look.AddComponent<InfectedMotion>(); var body = look.GetComponentInChildren<Animator>(); yield return null; body.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                yield return null; actor.TakeHit(999, Vector3.zero); body.SetInteger("Variant", variant);
                for (int i = 0; i < 120; i++) yield return null;
                float top = -9, low = 9; string at = "";
                foreach (var b in new[] { HumanBodyBones.Head, HumanBodyBones.Chest, HumanBodyBones.Hips, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
                { float d = Vector3.Dot(body.GetBoneTransform(b).position - new Vector3(0, 700, 0), n); at += $" {b}={d * 100:F0}"; top = Mathf.Max(top, d); low = Mathf.Min(low, d); }
                Debug.Log($"[Fallen] {(fixedNow ? "後" : "前")} 前後{pitch}度 左右{roll}度 種={variant} 最も高い={top * 100:F0}cm 最も低い={low * 100:F0}cm |{at}");
                if (fixedNow && (top > .33f || low < -.06f)) bad.Add($"{pitch}/{roll}/{variant} 高{top * 100:F0} 低{low * 100:F0}");
                if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
                {
                    cam.transform.position = new Vector3(5.2f, 701.6f, roll != 0 ? -3.5f : 0); cam.transform.LookAt(new Vector3(0, 700.1f, 0)); var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
                    cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; RenderTexture.active = rt; sheet.ReadPixels(new Rect(0, 0, W, H), col * W, (3 - row) * H); RenderTexture.active = null; rt.Release();
                }
                Object.Destroy(go); yield return null;
            }
            Object.Destroy(floor); col++; yield return null;
        }
        sheet.Apply(); File.WriteAllBytes("Preview/game/fallen.png", sheet.EncodeToPNG());
        SceneManager.SetActiveScene(old); yield return SceneManager.UnloadSceneAsync(scene); Assert.IsEmpty(bad, string.Join("、", bad));
    }
}
#endif
