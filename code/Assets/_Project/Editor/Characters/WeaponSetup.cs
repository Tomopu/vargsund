using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Vargsund.Characters;

namespace Vargsund.EditorTools.Characters
{
    /// <summary>独自の武器の形を、手の目印に合わせたプレハブにする。元の形は、原点が握りの中心、前が +X、上が +Z（Blender）。</summary>
    public static class WeaponSetup
    {
        const string Dir = CharacterPostprocessor.Root + "Weapons/";
        static readonly (string id, bool left)[] List = { ("pistol", false), ("rifle", false), ("hatchet", false), ("bat", false) };
        /// <summary>世界担当が作る銃の置き場所。grip の目印を持つプレハブは、ファイル名を品物IDとして自動で加える。</summary>
        public const string Guns = "Assets/_Project/Resources/Guns";
        static readonly string[] Bags = { "canvas_bag" };

        /// <summary>手の中の棒の向き（小指側→人差し指側）と手のひらの向きで目印を作る。目印の +Y=棒の先、+Z=手のひらと指の間の前。</summary>
        static Transform Grip(System.Collections.Generic.Dictionary<string, Transform> b, string s)
        {
            Vector3 hand = b[s + " Hand"].position, f1 = b[s + " Finger1"].position, f4 = b[s + " Finger4"].position, ax = (f1 - f4).normalized, fwd = ((f1 + f4) / 2 - hand).normalized; fwd = (fwd - ax * Vector3.Dot(fwd, ax)).normalized;
            var o = new GameObject("Grip_" + s).transform; o.position = b[$"Socket {s}Hand"].position; o.rotation = Quaternion.LookRotation(fwd, ax); o.SetParent(b[s + " Hand"], true); return o;
        }

        public static void Attach(GameObject g, bool infected)
        {
            if (infected) return; var b = CharacterBuilder.Bones(g); var o = g.AddComponent<Outfit>(); o.rightHand = Grip(b, "R"); o.leftHand = Grip(b, "L");
            // 左手の目印は、手のひらが上（銃の上）を向く
            { Vector3 ax = o.leftHand.up, palm = Vector3.Cross(o.leftHand.forward, ax); if (Vector3.Dot(palm, b["Head"].position - b["Pelvis"].position) > 0) palm = -palm; var inward = g.transform.position.x - o.leftHand.position.x; if (palm.x * inward < 0) palm = -palm; o.leftHand.rotation = Quaternion.LookRotation(ax, palm); }
            Transform Mark(string n, string bone, Vector3 off, Quaternion r) { var t = new GameObject(n).transform; t.position = b[bone].position + off; t.rotation = r; t.SetParent(b[bone], true); return t; }
            o.back = Mark("Mount_Back", "Spine2", new Vector3(.02f, -.06f, -.165f), Quaternion.LookRotation(new Vector3(.45f, .89f, 0), Vector3.back)); o.hip = Mark("Mount_Hip", "Pelvis", new Vector3(b["R Thigh"].position.x * 2.05f + Mathf.Sign(b["R Thigh"].position.x) * (g.name.StartsWith("SurvivorM") ? .055f : .012f), -.03f, .02f), Quaternion.LookRotation(Vector3.down, Vector3.back));
            o.weapons = List.Select(w => new Outfit.Weapon { id = w.id, leftHand = w.left, prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Dir}{w.id}.prefab") }).Where(w => w.prefab).ToArray();
            if (AssetDatabase.IsValidFolder(Guns)) { var more = AssetDatabase.FindAssets("t:Prefab", new[] { Guns }).Select(x => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(x))).Where(x => x.GetComponentsInChildren<Transform>(true).Any(t => t.name.ToLowerInvariant() == "grip")).Select(x => new Outfit.Weapon { id = x.name, prefab = x }).ToArray(); o.weapons = o.weapons.Where(w => !more.Any(q => q.id == w.id)).Concat(more).ToArray(); }
            GunSetup.Attach(g, b, o); CloseSetup.Attach(g, b, o); o.torch = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "torch.prefab"); o.leftGrip = Grip(b, "L"); o.leftGrip.name = "Grip_LTorch";
            // 袋：背中のいちばん出た面に当てる。猟銃は袋の横へ逃がす
            float Back(string end) { float skin = 0; foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (r.name.EndsWith(end)) { var m = new Mesh(); r.BakeMesh(m, true); foreach (var v in m.vertices) { var w = r.transform.localToWorldMatrix.MultiplyPoint3x4(v); if (Mathf.Abs(w.x) < .14f && w.y > b["Spine2"].position.y - .22f && w.y < b["Spine2"].position.y + .12f) skin = Mathf.Min(skin, w.z); } Object.DestroyImmediate(m); } return skin; }
            float skin = Back("_Wear_work_vest"), thick = Back("_Wear_work_vest_over"); o.coatDepth = thick < 0 ? skin - thick : 0;
            var s2 = b["Spine2"].position; o.bag = Mark("Mount_Bag", "Spine2", new Vector3(-s2.x, -.085f, skin - s2.z + .004f), Quaternion.identity); o.backBeside = Mark("Mount_BackBeside", "Spine2", new Vector3(Mathf.Sign(b["R Thigh"].position.x) * .225f, -.10f, skin - s2.z - .07f), Quaternion.LookRotation(new Vector3(0, 1, -.06f), new Vector3(Mathf.Sign(b["R Thigh"].position.x), 0, 0)));
            o.bags = Bags.Select(i => new Outfit.Weapon { id = i, prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Dir}{i}.prefab") }).Where(w => w.prefab).ToArray();
            // 名前の決まり：<人物>_Body_<隠す服の印の合計>、<人物>_Wear_<品物ID>
            o.parts = Outfit.Collect(g); foreach (var p in o.parts) if (!string.IsNullOrEmpty(p.id)) p.shape.enabled = false;
            BagSetup.Ride(g, b, o);
        }

        /// <summary>袋の本体。元の形は前（ふた側）が -Y（Blender）＝ +Z（Unity）なので、背中の後ろへ向けて半回転し、背に当たる面の中央を原点にする。</summary>
        static void BuildBags()
        {
            foreach (var id in Bags)
            {
                string fbx = $"{Dir}{id}.fbx"; if (!File.Exists(fbx)) { Debug.LogWarning("[袋] 無い " + id); continue; } var m = Skin(id);
                var root = new GameObject(id); var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx)); var pivot = new GameObject("pivot").transform; pivot.SetParent(root.transform, false); g.transform.SetParent(pivot, false); pivot.localRotation = Quaternion.Euler(0, 180, 0);
                var rs = g.GetComponentsInChildren<Renderer>(); var bd = rs[0].bounds; foreach (var f in g.GetComponentsInChildren<MeshFilter>()) f.sharedMesh = BagSetup.Trim(f.sharedMesh, f.transform, $"{Dir}{id}_body.asset"); bd = rs[0].bounds; foreach (var r in rs) { r.sharedMaterial = m; bd.Encapsulate(r.bounds); } pivot.localPosition = new Vector3(-bd.center.x, -bd.center.y, -bd.max.z); Debug.Log($"[袋] {id} 大きさ {bd.size}");
                PrefabUtility.SaveAsPrefabAsset(root, $"{Dir}{id}.prefab"); Object.DestroyImmediate(root);
            }
        }

        static Material Skin(string id)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>($"{Dir}{id}.mat"); if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, $"{Dir}{id}.mat"); }
            Texture2D T(string s) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}{id}_{s}.png"); m.SetTexture("_BaseMap", T("Albedo")); m.SetTexture("_BumpMap", T("Normal")); m.EnableKeyword("_NORMALMAP"); m.SetTexture("_MetallicGlossMap", T("Mask")); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1); EditorUtility.SetDirty(m); return m;
        }

        /// <summary>懐中電灯。元の形は、原点が握りの中心、光の出る面が +Z（Blender）。手の目印の +Y（親指の側）へ向ける。</summary>
        static void BuildTorch()
        {
            string fbx = Dir + "torch.fbx"; if (!File.Exists(fbx)) return; var root = new GameObject("torch"); var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx)); g.transform.SetParent(root.transform, false); var m = Skin("torch"); var bd = new Bounds(); bool first = true;
            foreach (var r in g.GetComponentsInChildren<Renderer>()) { r.sharedMaterial = m; if (first) bd = r.bounds; else bd.Encapsulate(r.bounds); first = false; }
            g.transform.localPosition += new Vector3(0, .035f, 0); var l = new GameObject("Lens").transform; l.SetParent(root.transform, false); l.localPosition = new Vector3(0, bd.max.y + .035f, 0); l.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.back);
            PrefabUtility.SaveAsPrefabAsset(root, Dir + "torch.prefab"); Object.DestroyImmediate(root); Debug.Log($"[懐中電灯] 大きさ {bd.size}");
        }

        public static void Build()
        {
            BuildBags(); BuildTorch();
            foreach (var (id, left) in List)
            {
                string fbx = $"{Dir}{id}.fbx"; if (!File.Exists(fbx)) { Debug.LogWarning("[武器] 無い " + id); continue; }
                var m = Skin(id);
                var root = new GameObject(id); var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx)); foreach (var r in g.GetComponentsInChildren<Renderer>()) r.sharedMaterial = m;
                // Unity では Blender の +X が -X、+Z が +Y。目印の向き（棒の先・前）へ回す
                var pivot = new GameObject("pivot").transform; pivot.SetParent(root.transform, false); g.transform.SetParent(pivot, false); Vector3 front = Vector3.left, up = Vector3.up; bool stick = id is "hatchet" or "bat"; void Mark(string n, Vector3 at) { var t = new GameObject(n).transform; t.SetParent(root.transform, false); t.localPosition = at; }
                if (id == "rifle") { pivot.localRotation = Quaternion.LookRotation(Vector3.forward, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(front, up)); pivot.localPosition = new Vector3(0, .045f, .165f); Mark("grip", Vector3.zero); Mark("support", new Vector3(0, .022f, .335f)); }      // 原点は右手が握る、引き金の後ろの細い所
                else if (!stick) { Mark("grip", Vector3.zero); Mark("support", new Vector3(0, -.01f, .03f)); pivot.localRotation = Quaternion.Inverse(Quaternion.LookRotation(front, up)); }
                else { var b = g.GetComponentInChildren<MeshRenderer>().bounds;      // FBX の中の回転を含めた向きで測る
                    Vector3 e = b.size; var lng = e.x > e.y && e.x > e.z ? Vector3.right : e.y > e.z ? Vector3.up : Vector3.forward; if (Vector3.Dot(b.center, lng) < 0) lng = -lng; var side = Vector3.Cross(lng, e.x < e.y && e.x < e.z ? Vector3.right : e.y < e.z ? Vector3.up : Vector3.forward); if (Vector3.Dot(b.center, side) < 0) side = -side; pivot.localRotation = Quaternion.LookRotation(Vector3.forward, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(side, lng)); if (id == "bat") pivot.localPosition = new Vector3(0, .21f, 0); }      // バットは握りの端を両手で持つ
                PrefabUtility.SaveAsPrefabAsset(root, $"{Dir}{id}.prefab"); Object.DestroyImmediate(root); Debug.Log($"[武器] {id} 完了");
            }
        }
    }
}
