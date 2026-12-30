using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>人物の画像と動きの読み込み設定。</summary>
    public class CharacterPostprocessor : AssetPostprocessor
    {
        public const string Root = "Assets/_Project/Art/Characters/";
        bool Mine => assetPath.StartsWith(Root);

        void OnPreprocessTexture()
        {
            if (!Mine) return;
            var t = (TextureImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath);
            bool normal = n.EndsWith("_Normal"), albedo = n.Contains("Albedo"), detail = n.EndsWith("_Detail");
            t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            t.sRGBTexture = albedo;
            t.alphaSource = TextureImporterAlphaSource.FromInput;
            t.alphaIsTransparency = false;
            t.mipmapEnabled = true;
            t.streamingMipmaps = true;
            t.anisoLevel = detail ? 2 : 4;
            t.filterMode = FilterMode.Trilinear;
            t.wrapMode = detail ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            t.maxTextureSize = detail ? 512 : 1024;
            // 毛先が遠くで消えないよう、縮小しても切り抜きの面積を保つ
            t.mipMapsPreserveCoverage = albedo && !n.Contains("_Far_");
            t.alphaTestReferenceValue = 0.4f;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "iPhone", overridden = true, maxTextureSize = t.maxTextureSize,
                format = detail || n.Contains("_Far_") ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_5x5,
                compressionQuality = 100
            });
        }

        void OnPreprocessModel()
        {
            if (!Mine) return;
            var m = (ModelImporter)assetImporter;
            m.materialImportMode = ModelImporterMaterialImportMode.None;
            m.importCameras = m.importLights = m.importBlendShapes = false;
            m.importNormals = ModelImporterNormals.Import;
            m.importTangents = ModelImporterTangents.CalculateMikk;
            m.maxBonesPerVertex = 4;
            m.isReadable = false;
            m.optimizeGameObjects = false;
            m.meshCompression = ModelImporterMeshCompression.Low;
            m.importAnimation = assetPath.Contains("/Animations/");
        }
    }

    /// <summary>Humanoid の設定、材質、LOD 付きプレハブを作る。</summary>
    public static class CharacterBuilder
    {
        const string Root = CharacterPostprocessor.Root;
        [Serializable] class Info { public float bodyMetersPerUv, headMetersPerUv; public int[] triangles; public bool cutBody, infected, outfit; public string[] variants, parts, sheets, sheetOf; public float wearMetersPerUv; }

        static readonly (string human, string bone)[] Map = BuildMap().ToArray();
        static IEnumerable<(string, string)> BuildMap()
        {
            yield return ("Hips", "Pelvis"); yield return ("Spine", "Spine"); yield return ("Chest", "Spine1"); yield return ("UpperChest", "Spine2");
            yield return ("Neck", "Neck"); yield return ("Head", "Head"); yield return ("Jaw", "MJaw"); yield return ("LeftEye", "LEye"); yield return ("RightEye", "REye");
            foreach (var (h, s) in new[] { ("Left", "L"), ("Right", "R") })
            {
                yield return (h + "Shoulder", s + " Clavicle"); yield return (h + "UpperArm", s + " UpperArm"); yield return (h + "LowerArm", s + " Forearm"); yield return (h + "Hand", s + " Hand");
                yield return (h + "UpperLeg", s + " Thigh"); yield return (h + "LowerLeg", s + " Calf"); yield return (h + "Foot", s + " Foot"); yield return (h + "Toes", s + " Toe0");
                string[] f = { "Thumb", "Index", "Middle", "Ring", "Little" };
                for (int i = 0; i < 5; i++)
                {
                    yield return ($"{h} {f[i]} Proximal", $"{s} Finger{i}"); yield return ($"{h} {f[i]} Intermediate", $"{s} Finger{i}1"); yield return ($"{h} {f[i]} Distal", $"{s} Finger{i}2");
                }
            }
        }

        public static void BuildAll()
        {
            foreach (var dir in Directory.GetDirectories(Root))
            {
                string n = Path.GetFileName(dir);
                if (File.Exists($"{dir}/{n}.fbx") && File.Exists($"{dir}/{n}.json")) Build(n);
            }
            AssetDatabase.SaveAssets();
        }

        public static Dictionary<string, Transform> Bones(GameObject g)
        {
            var d = new Dictionary<string, Transform>();
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) d[t.name.Replace("Bip01 ", "").Replace("Bip01_", "").Replace('_', ' ')] = t;
            return d;
        }

        /// <summary>腕を水平、脚を垂直にそろえた T 字の姿勢を作り、Humanoid の基準にする。</summary>
        static void TPose(GameObject g)
        {
            var b = Bones(g);
            void Aim(string bone, string child, Vector3 dir) { var t = b[bone]; t.rotation = Quaternion.FromToRotation(b[child].position - t.position, dir) * t.rotation; }
            foreach (var (s, x) in new[] { ("L", -1f), ("R", 1f) })
            {
                var dir = new Vector3(x * Mathf.Sign(b["R Thigh"].position.x - b["L Thigh"].position.x), 0, 0);
                Aim($"{s} UpperArm", $"{s} Forearm", dir); Aim($"{s} Forearm", $"{s} Hand", dir); Aim($"{s} Hand", $"{s} Finger2", dir);
                // 手のひらを下へ
                var h = b[$"{s} Hand"]; Vector3 across = b[$"{s} Finger1"].position - b[$"{s} Finger4"].position; across -= dir * Vector3.Dot(across, dir);
                h.rotation = Quaternion.AngleAxis(Vector3.SignedAngle(across, Vector3.forward, dir), dir) * h.rotation;
                for (int i = 1; i < 5; i++) { Aim($"{s} Finger{i}", $"{s} Finger{i}1", dir); Aim($"{s} Finger{i}1", $"{s} Finger{i}2", dir); }
                Quaternion foot = b[$"{s} Foot"].rotation; Aim($"{s} Thigh", $"{s} Calf", Vector3.down); Aim($"{s} Calf", $"{s} Foot", Vector3.down); b[$"{s} Foot"].rotation = foot;
            }
        }

        public static HumanDescription Describe(GameObject model)
        {
            var g = UnityEngine.Object.Instantiate(model); g.name = model.name; TPose(g); var b = Bones(g);
            var human = new List<HumanBone>();
            foreach (var (h, n) in Map)
                if (b.TryGetValue(n, out var t)) human.Add(new HumanBone { humanName = h, boneName = t.name, limit = new HumanLimit { useDefaultValues = true } });
            var sk = g.GetComponentsInChildren<Transform>(true).Where(t => !t.GetComponent<Renderer>()).Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray();
            UnityEngine.Object.DestroyImmediate(g);
            return new HumanDescription { human = human.ToArray(), skeleton = sk, upperArmTwist = .5f, lowerArmTwist = .5f, upperLegTwist = .5f, lowerLegTwist = .5f, armStretch = .02f, legStretch = .02f, feetSpacing = 0, hasTranslationDoF = false };
        }

        static Material Mat(string path, Shader sh) { var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); } m.shader = sh; return m; }
        static Texture2D Tex(string p) => AssetDatabase.LoadAssetAtPath<Texture2D>(p);

        /// <summary>Assets の外（Tools/characters/work/stage）に出来上がりがあれば、まとめて置き換える。途中の形を他の担当に拾わせないため。</summary>
        public static void Publish(string n)
        {
            string from = Path.GetFullPath($"Tools/characters/work/stage/{n}/"), to = $"{Root}{n}/"; if (!File.Exists(from + "ready")) return;
            foreach (var p in Directory.GetFiles(from)) if (Path.GetFileName(p) != "ready") File.Copy(p, to + Path.GetFileName(p), true);
            Directory.Delete(from, true); AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport); Debug.Log($"[人物] {n} を置き換えた");
        }

        public static void Build(string n)
        {
            Publish(n);
            string d = $"{Root}{n}/", fbx = $"{d}{n}.fbx"; var info = JsonUtility.FromJson<Info>(File.ReadAllText($"{d}{n}.json"));
            var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
            imp.animationType = ModelImporterAnimationType.Generic; imp.avatarSetup = ModelImporterAvatarSetup.NoAvatar; imp.SaveAndReimport();
            var desc = Describe(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
            imp.animationType = ModelImporterAnimationType.Human; imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel; imp.SaveAndReimport();
            // 新しく作った設定をそのまま渡すと内部の大きさが 0 になり、動きの高さが 100 倍になる。Unity が持つ設定へ骨の対応だけを移す
            var own = imp.humanDescription; own.human = desc.human; own.skeleton = desc.skeleton; own.upperArmTwist = desc.upperArmTwist; own.lowerArmTwist = desc.lowerArmTwist; own.upperLegTwist = desc.upperLegTwist; own.lowerLegTwist = desc.lowerLegTwist; own.armStretch = desc.armStretch; own.legStretch = desc.legStretch; own.feetSpacing = 0; own.hasTranslationDoF = false; imp.humanDescription = own; imp.SaveAndReimport();
            if (new SerializedObject(imp).FindProperty("m_HumanDescription.m_GlobalScale") is { } gs && gs.floatValue == 0) Debug.LogError($"[人物] {n} 人型の大きさが 0");
            var avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();
            Debug.Log($"[人物] {n} Humanoid={(avatar && avatar.isHuman && avatar.isValid)} 三角形={string.Join("/", info.triangles)}");

            var sh = Shader.Find("Vargsund/Character"); var detail = Tex(Root + "Shared/Character_Detail.png");
            foreach (var v in new[] { "" }.Concat(info.variants ?? Array.Empty<string>()))
            {
                string sfx = v == "" ? "" : "_" + v;
                float Sheet(string part) { foreach (var x in info.sheets ?? Array.Empty<string>()) if (x.StartsWith(part + ":")) return float.Parse(x[(part.Length + 1)..], System.Globalization.CultureInfo.InvariantCulture); return info.wearMetersPerUv; }
                Material Near(string part)
                {
                    var m = Mat($"{d}{n}_{part}{sfx}.mat", sh); bool head = part == "Head", wear = part != "Head" && part != "Body", cut = head || wear || info.cutBody; float mpu = head ? info.headMetersPerUv : wear ? Sheet(part) : info.bodyMetersPerUv;
                    m.SetTexture("_BaseMap", Tex(File.Exists($"{d}{n}_{part}_Albedo{sfx}.png") ? $"{d}{n}_{part}_Albedo{sfx}.png" : $"{d}{n}_{part}_Albedo.png")); m.SetTexture("_BumpMap", Tex($"{d}{n}_{part}_Normal.png")); m.SetTexture("_MaskMap", Tex($"{d}{n}_{part}_Mask.png")); m.SetTexture("_DetailMap", detail);
                    m.SetFloat("_SkinTiling", Mathf.Round(mpu / .034f)); m.SetFloat("_ClothTiling", Mathf.Round(mpu / .055f)); m.SetFloat("_SkinDetail", info.infected ? .75f : .55f); m.SetFloat("_Scatter", info.infected ? .45f : .65f);
                    m.SetColor("_ScatterColor", info.infected ? new Color(.50f, .27f, .25f) : new Color(.85f, .22f, .12f));
                    m.SetFloat("_Cutout", cut ? 1 : 0); m.SetFloat("_Head", head ? 1 : 0); m.SetFloat("_Cull", cut ? 0 : 2); m.SetFloat("_AlphaToMask", cut ? 1 : 0);
                    if (cut) m.EnableKeyword("_CUTOUT"); else m.DisableKeyword("_CUTOUT"); if (head) m.EnableKeyword("_HEAD"); else m.DisableKeyword("_HEAD");
                    m.renderQueue = cut ? 2450 : 2000; m.enableInstancing = true; EditorUtility.SetDirty(m); return m;
                }
                var body = Near("Body"); var headM = Near("Head");
                if (info.outfit)
                {
                    // 主人公は服ごとの部品。肩越しのカメラで常に近いので、LOD は1段だけ
                    var o = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx)); o.name = n + sfx; var wearM = Near("Wear"); var ownSheet = (info.sheets ?? Array.Empty<string>()).Select(x => x[..x.IndexOf(':')]).ToDictionary(x => x, Near); foreach (var x in info.sheetOf ?? Array.Empty<string>()) { var kv = x.Split(':'); if (ownSheet.TryGetValue(kv[1], out var of)) ownSheet[kv[0]] = of; } string Item(string part) { var id = part.Split(new[] { "_Wear_" }, StringSplitOptions.None)[1]; foreach (var k in new[] { "_n", "_h" }) { int h = id.LastIndexOf(k, StringComparison.Ordinal); if (h > 0 && int.TryParse(id[(h + 2)..], out _)) id = id[..h]; } return id; } var rs = o.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    foreach (var r in rs) { r.sharedMaterials = new[] { r.name.Contains("_Head_") ? headM : r.name.Contains("_Wear_") ? ownSheet.TryGetValue(Item(r.name), out var mine) ? mine : wearM : body }; r.updateWhenOffscreen = false; var lb = r.localBounds; lb.Expand(1); r.localBounds = lb; r.quality = SkinQuality.Bone4; r.skinnedMotionVectors = false; }
                    if (!o.TryGetComponent<LODGroup>(out var og)) og = o.AddComponent<LODGroup>(); og.SetLODs(new[] { new LOD(.01f, rs) }); og.RecalculateBounds();
                    Finish(o, sfx); continue;
                }
                var far = Mat($"{d}{n}_Far{sfx}.mat", Shader.Find("Universal Render Pipeline/Simple Lit")); far.SetTexture("_BaseMap", Tex($"{d}{n}_Far_Albedo{sfx}.png")); far.SetColor("_SpecColor", new Color(.04f, .04f, .04f)); far.enableInstancing = true; EditorUtility.SetDirty(far);

                var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx)); g.name = n + sfx; if (!g.TryGetComponent<LODGroup>(out var lg)) lg = g.AddComponent<LODGroup>();   // 名前に LOD が付くと自動で付いている
                var lods = new LOD[3]; // 画角 58 度・lodBias 2 の時：感染者は約 3.2m より先で中、約 7.7m より先で遠。主人公は肩越しのカメラで常に近い形
                float[] hgt = info.infected ? new[] { .99f, .42f, .027f } : new[] { .60f, .30f, .027f };
                for (int i = 0; i < 3; i++)
                {
                    var r = g.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(x => x.name.EndsWith("LOD" + i)); r.sharedMaterials = i == 2 ? new[] { far } : new[] { body, headM };
                    r.updateWhenOffscreen = false; var lb = r.localBounds; lb.Expand(lb.size * .5f); r.localBounds = lb; r.quality = i == 0 ? SkinQuality.Bone4 : SkinQuality.Bone2; r.skinnedMotionVectors = false; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    lods[i] = new LOD(hgt[i], new Renderer[] { r });
                }
                lg.SetLODs(lods); lg.RecalculateBounds(); Finish(g, sfx);
            }
            void Finish(GameObject g, string sfx)
            {
                if (!g.TryGetComponent<Animator>(out var an)) an = g.AddComponent<Animator>(); an.avatar = avatar; if (n.StartsWith("Infected")) { if (!g.TryGetComponent<Vargsund.Characters.InfectedMoves>(out var mv)) mv = g.AddComponent<Vargsund.Characters.InfectedMoves>(); mv.size = AnimationSetup.Size(an); } an.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(AnimationSetup.ControllerOf(n, info.infected)); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                WeaponSetup.Attach(g, info.infected); if (info.infected) GunSetup.Shoulders(g, Bones(g)); var gc = g.AddComponent<Vargsund.World.GroundContact>(); var so = new SerializedObject(gc); so.FindProperty("material").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/World/Generated/Contact.mat"); so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(g, $"{d}{n}{sfx}.prefab"); UnityEngine.Object.DestroyImmediate(g); if (!info.infected) BagSetup.Fit($"{d}{n}{sfx}.prefab"); if (!info.infected) GunSetup.Calibrate($"{d}{n}{sfx}.prefab");
            }
            long kb = 0; foreach (var p in Directory.GetFiles(d, "*.png")) kb += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(Tex(p)) / 1024;
            Debug.Log($"[人物] {n} 画像の容量 {kb} KB（{EditorUserBuildSettings.activeBuildTarget}、全色違いを含む）"); foreach (var p in Directory.GetFiles(d, "*.png")) { var t = Tex(p); Debug.Log($"[人物]   {t.name} {t.width}x{t.height} {t.format} {UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t) / 1024} KB"); }
        }
    }
}
