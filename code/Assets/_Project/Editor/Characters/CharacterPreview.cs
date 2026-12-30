using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>人物を Unity の実際の描画で撮る。曇りの屋外と室内、目の高さで 1m / 3m / 10m。</summary>
    public static class CharacterPreview
    {
        static readonly string Out = Path.GetFullPath("Preview/characters/unity/");

        public static void BuildAndShoot()
        {
            string only = Environment.GetEnvironmentVariable("CHARS"); var names = string.IsNullOrEmpty(only) ? Directory.GetDirectories(CharacterPostprocessor.Root).Select(Path.GetFileName).Where(n => File.Exists($"{CharacterPostprocessor.Root}{n}/{n}.json")).ToArray() : only.Split(' ');
            foreach (var n in names) CharacterBuilder.Build(n);
            AssetDatabase.SaveAssets(); Shoot(names); EditorApplication.Exit(0);
        }

        public static void Shoot(string[] names)
        {
            Directory.CreateDirectory(Out);
            foreach (bool indoor in new[] { false, true })
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); Stage(indoor); var cam = Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor;
                foreach (var n in names)
                {
                    var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab")); Relax(g); var head = CharacterBuilder.Bones(g)["Head"].position + new Vector3(0, .075f, .06f); string L = indoor ? "in" : "out";
                    foreach (float d in new[] { 1f, 3f, 10f }) { cam.fieldOfView = d < 2 ? 32 : 40; float a = 24 * Mathf.Deg2Rad; cam.transform.position = new Vector3(Mathf.Sin(a) * d, 1.65f, Mathf.Cos(a) * d + head.z); cam.transform.LookAt(d < 2 ? head + Vector3.down * .04f : new Vector3(0, d < 5 ? 1.0f : .95f, 0)); if (d < 5 && d > 2) cam.fieldOfView = 42; Save(cam, $"{Out}{n}_{L}_{d}m.png", d < 5 && d > 2 ? 800 : 1100, 1100); }
                    UnityEngine.Object.DestroyImmediate(g);
                }
            }
        }

        /// <summary>Unity の人型変換を通した後の動きを測って並べる。足滑り・両手の間隔・床との高さ。</summary>
        public static void Everything() { CharacterBuilder.BuildAll(); AnimationSetup.Run(); Clips(); }
        public static void AnimAndClips() { AnimationSetup.Run(); Clips(); }
        public static void Clips()
        {
            Directory.CreateDirectory(Out); var log = new System.Text.StringBuilder("人物,動き,足滑り最大mm,両手の間隔mm,最も低い足mm\n");
            var list = JsonUtility.FromJson<AnimList>(File.ReadAllText(CharacterPostprocessor.Root + "Animations/clips.json")).clips; string only = Environment.GetEnvironmentVariable("CLIPS"); string[] pick = string.IsNullOrEmpty(only) ? null : only.Split(' '), chars = (Environment.GetEnvironmentVariable("CHARS") ?? "SurvivorM InfectedMedic").Split(' ');
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); Stage(false); var cam = Cam(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor;
            foreach (var n in chars)
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterPostprocessor.Root}{n}/{n}.prefab")); var b = CharacterBuilder.Bones(g); var an = g.GetComponent<Animator>(); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate; an.runtimeAnimatorController = null;
                foreach (var c in list.Where(c => c.name.StartsWith("Inf_") == n.StartsWith("Infected")))
                {
                    var clip = AssetDatabase.LoadAllAssetsAtPath($"{CharacterPostprocessor.Root}Animations/{c.name}.fbx").OfType<AnimationClip>().First(x => !x.name.StartsWith("__preview")); int f = Mathf.RoundToInt(c.sec * 30); var toe = new Vector3[2][]; toe[0] = new Vector3[f + 1]; toe[1] = new Vector3[f + 1]; float lo = 99, hMin = 9, hMax = 0;
                    // ゲーム中と同じ Animator の経路で1こまずつ評価する
                    var graph = UnityEngine.Playables.PlayableGraph.Create(); graph.SetTimeUpdateMode(UnityEngine.Playables.DirectorUpdateMode.Manual); var play = UnityEngine.Animations.AnimationClipPlayable.Create(graph, clip); play.SetApplyFootIK(false); UnityEngine.Playables.PlayableOutputExtensions.SetSourcePlayable(UnityEngine.Animations.AnimationPlayableOutput.Create(graph, "o", an), play);
                    void At(float t) { UnityEngine.Playables.PlayableExtensions.SetTime(play, t); UnityEngine.Playables.PlayableExtensions.SetTime(play, t); graph.Evaluate(0); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); }
                    for (int i = 0; i <= f; i++)
                    {
                        At(i / 30f); var move = c.root != null && c.root.Length >= (i + 1) * 4 ? new Vector3(-c.root[i * 4], 0, -c.root[i * 4 + 1]) : new Vector3(0, 0, c.speed * i / 30f);
                        for (int k = 0; k < 2; k++) { var p = b[(k == 0 ? "L" : "R") + " Toe0"].position; lo = Mathf.Min(lo, p.y); toe[k][i] = p + move; }
                        float h = Vector3.Distance(b["L Hand"].position, b["R Hand"].position); hMin = Mathf.Min(hMin, h); hMax = Mathf.Max(hMax, h);
                    }
                    float slip = 0; for (int k = 0; k < 2; k++) { float m = toe[k].Min(p => p.y); for (int i = 0; i <= f;) { if (toe[k][i].y > m + .012f) { i++; continue; } int j = i; while (j < f && toe[k][j + 1].y <= m + .012f) j++; if (j - i >= 2) for (int q = i; q <= j; q++) slip = Mathf.Max(slip, new Vector2(toe[k][q].x - toe[k][i].x, toe[k][q].z - toe[k][i].z).magnitude); i = j + 1; } }
                    log.AppendLine($"{n},{c.name},{slip * 1000:F0},{hMin * 1000:F0}-{hMax * 1000:F0},{lo * 1000:F0}");
                    if (pick == null || !pick.Contains(c.name)) { graph.Destroy(); continue; }
                    for (int i = 0; i < 6; i++) { At(c.sec * i / (c.loop ? 6f : 5f)); cam.fieldOfView = 34; cam.transform.position = new Vector3(2.6f, 1.45f, 2.7f); cam.transform.LookAt(new Vector3(0, .88f, .1f)); var still = Freeze(g); Save(cam, $"{Out}clip_{n}_{c.name}_{i}.png", 420, 560); UnityEngine.Object.DestroyImmediate(still); foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.enabled = !r.name.Contains("_Wear_"); }
                    graph.Destroy();
                }
                UnityEngine.Object.DestroyImmediate(g);
            }
            File.WriteAllText(Out + "clips.csv", log.ToString()); EditorApplication.Exit(0);
        }
        /// <summary>今の姿勢を動かない形に固める。無人実行では同じこまの中で皮膚の変形が更新されないため。</summary>
        public static GameObject Freeze(GameObject g)
        {
            var o = new GameObject("still"); foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { bool on = r.enabled; r.enabled = false; if (!r.name.EndsWith("LOD0") && !(on && r.name.StartsWith("Survivor"))) continue; var m = new Mesh(); r.BakeMesh(m, true); var q = new GameObject("m"); q.transform.SetParent(o.transform); q.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); q.AddComponent<MeshFilter>().sharedMesh = m; q.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials; }
            return o;
        }
        [Serializable] class AnimList { public AnimationSetup.ClipInfo[] clips; }

        public static void Relax(GameObject g)
        {
            var b = CharacterBuilder.Bones(g);
            foreach (var s in new[] { "L", "R" }) { var u = b[s + " UpperArm"]; var v = b[s + " Forearm"].position - u.position; var to = new Vector3(Mathf.Sign(v.x) * .22f, -1, .04f); u.rotation = Quaternion.FromToRotation(v, to) * u.rotation; }
        }

        public static Camera Cam()
        {
            var c = new GameObject("cam").AddComponent<Camera>(); c.nearClipPlane = .05f; c.farClipPlane = 200; c.allowHDR = c.allowMSAA = true; var d = c.gameObject.AddComponent<UniversalAdditionalCameraData>(); d.renderPostProcessing = true; d.antialiasing = AntialiasingMode.None; return c;
        }

        static Material Lit(Color c, float s) { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", s); return m; }
        static void Box(Vector3 p, Vector3 s, Material m) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.transform.position = p; g.transform.localScale = s; g.GetComponent<Renderer>().sharedMaterial = m; }

        public static void Stage(bool indoor)
        {
            var sun = new GameObject("sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.shadows = LightShadows.Soft; sun.shadowStrength = indoor ? 1 : .75f; sun.transform.rotation = Quaternion.Euler(48, 200, 0);
            RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.reflectionIntensity = 1;
            var vol = new GameObject("vol").AddComponent<Volume>(); vol.isGlobal = true; var pr = ScriptableObject.CreateInstance<VolumeProfile>(); var tm = pr.Add<Tonemapping>(true); tm.mode.value = TonemappingMode.Neutral; vol.sharedProfile = pr;
            if (!indoor)
            {
                sun.color = new Color(.93f, .96f, 1); sun.intensity = 1.15f; RenderSettings.ambientSkyColor = new Color(.62f, .68f, .74f); RenderSettings.ambientEquatorColor = new Color(.44f, .47f, .49f); RenderSettings.ambientGroundColor = new Color(.16f, .15f, .13f); RenderSettings.fogColor = new Color(.60f, .65f, .69f); RenderSettings.fogDensity = .018f;
                Box(new Vector3(0, -.05f, 0), new Vector3(80, .1f, 80), Lit(new Color(.17f, .17f, .13f), .15f)); var bark = Lit(new Color(.10f, .085f, .07f), .1f); var r = new System.Random(2);
                for (int i = 0; i < 46; i++) Box(new Vector3((float)r.NextDouble() * 50 - 25, 4, -6 - (float)r.NextDouble() * 28), new Vector3(.3f, 8, .3f), bark);
            }
            else
            {
                sun.intensity = 0; RenderSettings.ambientSkyColor = new Color(.20f, .21f, .23f); RenderSettings.ambientEquatorColor = new Color(.17f, .165f, .155f); RenderSettings.ambientGroundColor = new Color(.09f, .078f, .068f); RenderSettings.fogColor = new Color(.05f, .05f, .05f); RenderSettings.fogDensity = .004f; RenderSettings.reflectionIntensity = .35f;
                var wall = Lit(new Color(.33f, .32f, .28f), .2f); Box(new Vector3(0, -.05f, 4), new Vector3(14, .1f, 22), Lit(new Color(.21f, .15f, .10f), .35f)); Box(new Vector3(0, 1.5f, -2.2f), new Vector3(14, 3.2f, .1f), wall); Box(new Vector3(-3.5f, 1.5f, 4), new Vector3(.1f, 3.2f, 18), wall); Box(new Vector3(5.4f, 1.5f, 4), new Vector3(.1f, 3.2f, 18), wall); Box(new Vector3(0, 3, 4), new Vector3(14, .1f, 22), wall);
                void Spot(Vector3 p, Vector3 at, Color c, float e, float ang) { var l = new GameObject("spot").AddComponent<Light>(); l.type = LightType.Spot; l.color = c; l.intensity = e; l.range = 14; l.spotAngle = ang; l.innerSpotAngle = ang * .5f; l.shadows = LightShadows.Soft; l.transform.position = p; l.transform.LookAt(at); }
                Spot(new Vector3(-3.1f, 2.1f, 1.8f), new Vector3(0, 1.2f, 0), new Color(.80f, .89f, 1), 13, 95); Spot(new Vector3(1.6f, 2.8f, -1.2f), new Vector3(0, 1, 0), new Color(1, .80f, .58f), 4.5f, 120);
            }
            var cube = new Cubemap(16, TextureFormat.RGBAHalf, true); for (int f = 0; f < 6; f++) for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++) { float up = f == 2 ? 1 : f == 3 ? -1 : 1 - y / 7.5f; var c = up > 0 ? Color.Lerp(RenderSettings.ambientEquatorColor, RenderSettings.ambientSkyColor * 1.25f, up) : Color.Lerp(RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor, -up); if (indoor && f == 1 && x > 4 && x < 11 && y > 3 && y < 9) c = new Color(2.2f, 2.6f, 3); cube.SetPixel((CubemapFace)f, x, y, c); }
            cube.Apply(true); RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = cube;
        }

        public static void Save(Camera c, string path, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; c.targetTexture = rt; c.aspect = (float)w / h; c.Render(); c.Render();
            RenderTexture.active = rt; var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply(); File.WriteAllBytes(path, t.EncodeToPNG()); RenderTexture.active = null; c.targetTexture = null; rt.Release(); UnityEngine.Object.DestroyImmediate(t);
        }
    }
}
