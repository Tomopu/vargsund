using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Vargsund.World.EditorTools
{
    /// <summary>Tools/world が書いた形と画像を、Unity の Mesh・素材・部品にする。</summary>
    public static class WorldAssets
    {
        public const string Art = "Assets/_Project/Art/World/", Gen = Art + "Generated/";
        [Serializable] public class Box { public float[] c, s, q; public string k; }
        [Serializable] public class DoorDef { public float[] p, q, col; public float w, h; public bool ext, open, glass, rev; }
        [Serializable] public class Mark { public string t, k; public float[] p; public float yaw; }
        [Serializable] public class Meta { public string name; public float[] lo, hi; public Box[] boxes; public DoorDef[] doors; public Mark[] marks; public float k; public float[] anchors;
            /// <summary>広げる前の棟の中の位置を、広げた後の位置にする。家具の上の物は家具からのずれを保つ（arch.py の fixed と同じ）。</summary>
            public Vector3 Moved(Vector3 p) { if (k <= 1.001f) return p; for (int i = (anchors?.Length ?? 0) - 7; i >= 0; i -= 7) { float dx = p.x - anchors[i], dy = p.z - anchors[i + 1], c = Mathf.Cos(anchors[i + 4]), s = Mathf.Sin(anchors[i + 4]); if (Mathf.Abs(dx * c + dy * s) <= anchors[i + 2] && Mathf.Abs(-dx * s + dy * c) <= anchors[i + 3]) return new Vector3(anchors[i + 5] + dx, p.y, anchors[i + 6] + dy); } return new Vector3(p.x * k, p.y, p.z * k); } }
        public static Vector3 P(float[] a) => new(a[0], a[2], a[1]);
        public static Quaternion Q(float[] a) => new(-a[0], -a[2], -a[1], a[3]); // y と z の入れ替え（鏡映）に合わせる

        public static Material Arch, Prop, Rock, Pebble, Kelp, Contact, Leaf, Bark, GrassM, FernM, ShrubM, PineM, BirchM, Imp, Glass, Wire, Ground, Sea, River, Lake, Sky, Rain, Cable, Splash;

        public static void Textures()
        {
            Array("arch_albedo", 4, 5, 8192, true); Array("arch_normal", 4, 5, 8192, false); Array("prop_albedo", 8, 4, 4096, true); Array("prop_normal", 8, 4, 4096, false); Array("ground_albedo", 4, 2, 4096, true); Array("ground_normal", 4, 2, 4096, false); Array("bark_albedo", 2, 2, 2048, true); Array("bark_normal", 2, 2, 2048, false);
            Tex("veg_albedo", 4096, true, TextureImporterFormat.ASTC_6x6); Tex("veg_normal", 2048, false, TextureImporterFormat.ASTC_6x6); Tex("impostor_albedo", 2048, true, TextureImporterFormat.ASTC_5x5, 0, true); Tex("impostor_normal", 2048, false, TextureImporterFormat.ASTC_8x8, 0, true); Tex("detail", 512, false, TextureImporterFormat.ASTC_4x4); Tex("noise", 512, false, TextureImporterFormat.ASTC_4x4); Tex("clouds", 512, false, TextureImporterFormat.ASTC_4x4); Tex("waves", 512, false, TextureImporterFormat.ASTC_4x4); Tex("wire", 512, true, TextureImporterFormat.ASTC_4x4, .4f);
        }
        /// <summary>影: 近い段を 11m までに絞って細かくし、縁をぼかす。解像度と距離（2048・70m）は変えない。</summary>
        public static void Shadows()
        {
            var o = new SerializedObject(Load<UnityEngine.Object>("Assets/_Project/Settings/Mobile_RP.asset")); o.FindProperty("m_SoftShadowsSupported").boolValue = true; o.FindProperty("m_SoftShadowQuality").intValue = 2; o.FindProperty("m_Cascade2Split").floatValue = .16f; o.FindProperty("m_ShadowDepthBias").floatValue = .6f; o.FindProperty("m_ShadowNormalBias").floatValue = .45f; o.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets();
        }
        static void Array(string n, int cols, int rows, int max, bool srgb) => Import(n, t => { t.textureShape = TextureImporterShape.Texture2DArray; var s = new TextureImporterSettings(); t.ReadTextureSettings(s); s.flipbookColumns = cols; s.flipbookRows = rows; t.SetTextureSettings(s); }, max, srgb, TextureImporterFormat.ASTC_6x6, 0, false);
        static void Tex(string n, int max, bool srgb, TextureImporterFormat f, float cover = 0, bool clamp = false) => Import(n, null, max, srgb, f, cover, clamp);
        static void Import(string n, Action<TextureImporter> more, int max, bool srgb, TextureImporterFormat f, float cover, bool clamp)
        {
            string p = Art + "Textures/" + n + ".png"; var t = (TextureImporter)AssetImporter.GetAtPath(p); if (!t) { Debug.LogError("画像が無い " + p); return; }
            string key = $"v3 {max} {srgb} {f} {cover} {clamp}"; if (t.userData == key) return;
            t.textureType = TextureImporterType.Default; more?.Invoke(t); t.sRGBTexture = srgb; t.maxTextureSize = max; t.mipmapEnabled = true; t.anisoLevel = more != null ? 4 : 1; t.filterMode = FilterMode.Trilinear; t.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; t.alphaSource = TextureImporterAlphaSource.FromInput; t.alphaIsTransparency = false; t.mipMapsPreserveCoverage = cover > 0; t.alphaTestReferenceValue = cover;
            foreach (var pl in new[] { "iPhone", "Standalone" }) { var s = t.GetPlatformTextureSettings(pl); s.overridden = true; s.maxTextureSize = max; s.format = f; s.compressionQuality = 50; t.SetPlatformTextureSettings(s); }
            t.userData = key; t.SaveAndReimport();
        }
        static T Load<T>(string p) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>(p);
        public static Texture2D T2(string n) => Load<Texture2D>(Art + "Textures/" + n + ".png");
        static Material Mat(string name, string shader, Action<Material> set)
        {
            Directory.CreateDirectory(Gen); string p = Gen + name + ".mat"; var m = Load<Material>(p); var s = Shader.Find("Vargsund/" + shader); if (!s) throw new Exception("描画の部品が無い " + shader); if (!m) { m = new Material(s); AssetDatabase.CreateAsset(m, p); }
            m.shader = s; m.enableInstancing = true; set(m); EditorUtility.SetDirty(m); return m;
        }
        public static void Materials()
        {
            Texture A(string n) => Load<Texture>(Art + "Textures/" + n + ".png"); void Tx(Material m, string a, string b) { m.SetTexture("_Albedo", A(a)); m.SetTexture("_Normal", A(b)); }
            Arch = Mat("Arch", "Arch", m => { Tx(m, "arch_albedo", "arch_normal"); m.SetTexture("_Detail", A("detail")); m.SetFloat("_Weather", 1); }); Prop = Mat("Prop", "Arch", m => { Tx(m, "prop_albedo", "prop_normal"); m.SetTexture("_Detail", A("detail")); }); Pebble = Mat("Pebble", "Arch", m => { Tx(m, "prop_albedo", "prop_normal"); m.SetTexture("_Detail", A("detail")); m.SetFloat("_Wetness", .15f); m.SetFloat("_Shore", 1); }); Rock = Mat("Rock", "Arch", m => { Tx(m, "prop_albedo", "prop_normal"); m.SetFloat("_Moss", .75f); m.SetTexture("_Detail", A("detail")); }); Bark = Mat("Bark", "Arch", m => { Tx(m, "bark_albedo", "bark_normal"); m.SetFloat("_See", 1); m.SetFloat("_Bump", 1.1f); });
            Material Fol(string n, Color a, Color b, float tr, float sway, bool grass, string tex = "veg") => Mat(n, "Foliage", m => { if (tex == "veg") Tx(m, "veg_albedo", "veg_normal"); else m.SetTexture("_Albedo", A(tex)); m.SetColor("_Tint", a); m.SetColor("_Dry", b); m.SetFloat("_Trans", tr); m.SetFloat("_Sway", sway); m.SetFloat("_Grass", grass ? 1 : 0); m.SetFloat("_Cut", n == "Fern" ? .32f : .4f); m.SetTexture("_Detail", A("detail")); m.SetFloat("_Needle", n == "Spruce" ? 34 : n == "PineLeaf" ? 20 : 0); });
            Leaf = Fol("Spruce", new Color(.62f, .68f, .60f), new Color(.78f, .74f, .54f), .35f, .55f, false); PineM = Fol("PineLeaf", new Color(.66f, .68f, .54f), new Color(.80f, .72f, .48f), .35f, .5f, false); BirchM = Fol("BirchTwig", Color.white, new Color(1.1f, 1f, .94f), .15f, .7f, false);
            GrassM = Fol("Grass", new Color(.80f, .80f, .84f), new Color(.98f, .90f, .84f), .55f, .24f, true); FernM = Fol("Fern", new Color(1.05f, 1.02f, .95f), new Color(.78f, .84f, .70f), .5f, .16f, true); ShrubM = Fol("Shrub", new Color(.80f, .76f, .66f), new Color(.72f, .56f, .46f), .4f, .14f, true); Kelp = Mat("Kelp", "Arch", m => { Tx(m, "prop_albedo", "prop_normal"); m.SetTexture("_Detail", A("detail")); m.SetFloat("_Bump", .25f); m.SetFloat("_Wetness", .4f); m.SetFloat("_Slick", .28f); }); Wire = Fol("Wire", Color.white, Color.white, 0, 0, false, "wire");
            Imp = Mat("Impostor", "Impostor", m => Tx(m, "impostor_albedo", "impostor_normal")); Glass = Mat("Glass", "Glass", _ => { }); Ground = Mat("Ground", "Terrain", m => Tx(m, "ground_albedo", "ground_normal")); Sky = Mat("Sky", "Sky", m => m.SetTexture("_Clouds", T2("clouds"))); Rain = Mat("Rain", "Rain", _ => { }); Contact = Mat("Contact", "Contact", _ => { }); Splash = Mat("Splash", "Splash", _ => { });
            Sea = Mat("Sea", "Water", m => { m.SetTexture("_Wave", T2("waves")); m.SetFloat("_Rough", .62f); }); River = Mat("River", "Water", m => { m.SetTexture("_Wave", T2("waves")); m.SetFloat("_Flow", 1); m.SetFloat("_Clear", .9f); m.SetColor("_Deep", new Color(.05f, .06f, .045f)); m.SetColor("_Shallow", new Color(.13f, .12f, .08f)); }); Lake = Mat("Lake", "Water", m => { m.SetTexture("_Wave", T2("waves")); m.SetFloat("_Rough", .16f); m.SetFloat("_Clear", .8f); m.SetFloat("_Scale", .09f); m.SetColor("_Deep", new Color(.022f, .030f, .026f)); });
        }

        /// <summary>鳥の素材。hip = 脚の付け根の (高さ, 前後)。</summary>
        public static Material BirdMat(string n, string tex, bool fly, Vector2 hip, float neck, float root, float elbow, float rough) { Tex(tex + "_albedo", 1024, true, TextureImporterFormat.ASTC_6x6, 0, true); return Mat(n, "Bird", m => { m.SetTexture("_Albedo", T2(tex + "_albedo")); m.SetFloat("_Fly", fly ? 1 : 0); m.SetVector("_Hip", hip); m.SetFloat("_Neck", neck); m.SetFloat("_Root", root); m.SetFloat("_Elbow", elbow); m.SetFloat("_Rough", rough); m.enableInstancing = true; }); }
        static Material prop2;
        /// <summary>建物用の画像を使い、汚れの計算を省いた素材（電線・遠景）。</summary>
        public static Material Prop2() => prop2 ? prop2 : prop2 = Mat("ArchPlain", "Arch", m => { m.SetTexture("_Albedo", Load<Texture>(Art + "Textures/arch_albedo.png")); m.SetTexture("_Normal", Load<Texture>(Art + "Textures/arch_normal.png")); m.SetFloat("_Weather", 0); });
        public static MeshRenderer RainMesh(Transform p)
        {
            var rng = new System.Random(5); float R() => (float)rng.NextDouble(); int n = 5200; var raw = new float[n * 24]; var ix = new int[n * 6]; for (int i = 0; i < n; i++) { float x = R(), y = R(), z = R(); int sheet = i - (n - 42); if (i >= n * .97f && sheet < 0) { x = 5; } if (sheet >= 0) { x = (sheet % 14 + .5f) / 14; y = (sheet / 14 + .5f) / 3; } for (int k = 0; k < 4; k++) { int o = (i * 4 + k) * 6; raw[o] = x; raw[o + 1] = y; raw[o + 2] = z; raw[o + 3] = i / (float)n; raw[o + 4] = k is 1 or 2 ? 1 : 0; raw[o + 5] = k > 1 ? 1 : 0; } int q = i * 4, e = i * 6; ix[e] = q; ix[e + 1] = q + 1; ix[e + 2] = q + 2; ix[e + 3] = q; ix[e + 4] = q + 2; ix[e + 5] = q + 3; }
            var big = new Bounds(Vector3.zero, Vector3.one * 4000); var m = new Mesh(); m.SetVertexBufferParams(n * 4, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2)); m.SetVertexBufferData(raw, 0, 0, raw.Length); m.SetTriangles(ix, 0, false); m.bounds = big; m = Save(m, "rain"); m.bounds = big; var g = new GameObject("Rain"); g.transform.SetParent(p); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = Rain; r.shadowCastingMode = ShadowCastingMode.Off; r.enabled = false; return r;
        }
        // ---- 形
        static readonly Dictionary<string, Mesh> cache = new();
        public static Mesh[] Read(string file, out string[] names, Func<Color, Color> tint = null)
        {
            using var r = new BinaryReader(File.OpenRead(Art + "Meshes/" + file + ".bytes")); r.ReadBytes(4); int c = r.ReadInt32(); var ms = new Mesh[c]; names = new string[c];
            for (int q = 0; q < c; q++)
            {
                names[q] = System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32())); int n = r.ReadInt32(), k = r.ReadInt32(); Vector3 V3() { float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(); return new Vector3(x, z, y); }
                var p = new Vector3[n]; for (int i = 0; i < n; i++) p[i] = V3(); var nr = new Vector3[n]; for (int i = 0; i < n; i++) nr[i] = V3(); var u = new Vector2[n]; for (int i = 0; i < n; i++) u[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); var u2 = new Vector2[n]; for (int i = 0; i < n; i++) u2[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); var col = new Color[n]; for (int i = 0; i < n; i++) { var cc = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); col[i] = tint != null ? tint(cc) : cc; } var ix = new int[k]; for (int i = 0; i < k; i++) ix[i] = r.ReadInt32();
                // y と z を入れ替えて鏡映にし、書き出し側の並びをそのまま使うと Unity の表になる
                ms[q] = Pack(file + "_" + names[q], p, nr, u, u2, col, ix);
            }
            return ms;
        }
        struct Vtx { public Vector3 p; public uint n, t, c; public ushort u, v, s, g; }
        static uint Sn(Vector3 a, float w) { uint b(float x) => (uint)(byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(x, -1, 1) * 127); return b(a.x) | b(a.y) << 8 | b(a.z) << 16 | b(w) << 24; }
        /// <summary>1頂点 32 バイトに詰める。</summary>
        public static Mesh Pack(string name, Vector3[] p, Vector3[] n, Vector2[] u, Vector2[] u2, Color[] c, int[] ix)
        {
            var tmp = new Mesh { indexFormat = IndexFormat.UInt32, vertices = p, normals = n, uv = u }; tmp.SetTriangles(ix, 0); tmp.RecalculateTangents(); var t = tmp.tangents; UnityEngine.Object.DestroyImmediate(tmp); var v = new Vtx[p.Length];
            for (int i = 0; i < v.Length; i++) { Color32 q = c != null ? (Color32)c[i] : new Color32(255, 255, 255, 255); v[i] = new Vtx { p = p[i], n = Sn(n[i].normalized, 0), t = Sn(t.Length > 0 ? (Vector3)t[i] : Vector3.right, t.Length > 0 ? t[i].w : 1), c = (uint)(q.r | q.g << 8 | q.b << 16 | q.a << 24), u = Mathf.FloatToHalf(u[i].x), v = Mathf.FloatToHalf(u[i].y), s = Mathf.FloatToHalf(u2 != null ? u2[i].x : 0), g = Mathf.FloatToHalf(u2 != null ? u2[i].y : 0) }; }
            var m = new Mesh { name = name, indexFormat = p.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertexBufferParams(v.Length, new VertexAttributeDescriptor(VertexAttribute.Position), new(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new(VertexAttribute.Tangent, VertexAttributeFormat.SNorm8, 4), new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2), new(VertexAttribute.TexCoord1, VertexAttributeFormat.Float16, 2)); m.SetVertexBufferData(v, 0, 0, v.Length); m.SetTriangles(ix, 0); m.RecalculateBounds(); m.Optimize(); m.UploadMeshData(false); return m;
        }
        public static Mesh Save(Mesh m, string name)
        {
            Directory.CreateDirectory(Gen + "Mesh"); string p = Gen + "Mesh/" + name + ".asset"; var old = Load<Mesh>(p); m.name = name; if (old) { Overwrite(m, old); UnityEngine.Object.DestroyImmediate(m); EditorUtility.SetDirty(old); return old; } AssetDatabase.CreateAsset(m, p); return m;
        }
        /// <summary>参照を保ったまま中身を入れ替える。CopySerialized だと描画側に古い形が残る。</summary>
        static void Overwrite(Mesh m, Mesh old)
        {
            old.Clear(); old.indexFormat = m.indexFormat; using var a = Mesh.AcquireReadOnlyMeshData(m); var d = a[0]; old.SetVertexBufferParams(m.vertexCount, m.GetVertexAttributes());
            for (int s = 0; s < m.vertexBufferCount; s++) { var v = d.GetVertexData<byte>(s); old.SetVertexBufferData(v, 0, 0, v.Length, s, MeshUpdateFlags.DontValidateIndices); }
            old.subMeshCount = m.subMeshCount; for (int s = 0; s < m.subMeshCount; s++) old.SetTriangles(m.GetTriangles(s), s); old.bounds = m.bounds; old.name = m.name; old.UploadMeshData(false);
        }
        public static void ClearCache() => cache.Clear();
        public static Dictionary<string, Mesh> Get(string file, string variant = "", Func<Color, Color> tint = null)
        {
            var d = new Dictionary<string, Mesh>(); if (!File.Exists(Art + "Meshes/" + file + ".bytes")) return d; string key = file + variant; if (cache.Keys.Any(k => k.StartsWith(key + "|"))) { foreach (var kv in cache) if (kv.Key.StartsWith(key + "|")) d[kv.Key[(key.Length + 1)..]] = kv.Value; return d; }
            var ms = Read(file, out var ns, tint); for (int i = 0; i < ms.Length; i++) { d[ns[i]] = Save(ms[i], key + "_" + ns[i]); cache[key + "|" + ns[i]] = d[ns[i]]; } return d;
        }
        public static Meta MetaOf(string n) => JsonUtility.FromJson<Meta>(File.ReadAllText(Art + "Meshes/b_" + n + ".json"));

        // ---- 部品（建物 1 棟）
        static MeshRenderer Part(Transform t, string n, Mesh m, Material mat, bool shadow, bool occl)
        {
            var g = new GameObject(n); g.transform.SetParent(t, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.OccludeeStatic | (occl ? StaticEditorFlags.OccluderStatic : 0)); return r;
        }
        static float H(float size, float dist) => Mathf.Clamp(size / (2 * dist * Mathf.Tan(30 * Mathf.Deg2Rad)), .001f, .99f);
        public static GameObject Building(string n, Transform parent, Vector3 pos, float yaw, string site, int tier, float propDist = 30, float nearDist = 60, string variant = "", Func<Color, Color> tint = null)
        {
            var meta = MetaOf(n); var root = new GameObject(n); var T = root.transform; T.SetParent(parent, false); T.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0)); var a = Get("b_" + n + "_LOD0", variant, tint); var b = Get("b_" + n + "_LOD1", variant, tint); var arch = Part(T, "shell", a["arch"], Arch, false, true); var l0 = new List<Renderer> { arch }; var l1 = new List<Renderer> { arch };
            // 影: 近くだけ本物の形で落とす（窓の光が床に出る）。離れたら軽い形で代用する
            void Shadow(List<Renderer> l, Mesh m, string nm) { var r = Part(T, nm, m, Arch, true, false); r.shadowCastingMode = ShadowCastingMode.ShadowsOnly; l.Add(r); } Shadow(l0, a["arch"], "shadow_near"); Shadow(l1, b.ContainsKey("arch") ? b["arch"] : a["arch"], "shadow_mid"); if (a.ContainsKey("clutter")) l0.Add(Part(T, "clutter", a["clutter"], Arch, false, false)); if (a.ContainsKey("props")) l0.Add(Part(T, "furniture", a["props"], Prop, false, false)); if (a.ContainsKey("glass")) { var g = Part(T, "glass", a["glass"], Glass, false, false); l0.Add(g); l1.Add(g); }
            foreach (var m in meta.marks.Where(m => m.k == "wire" && m.t == "wire")) { var q = GameObject.CreatePrimitive(PrimitiveType.Quad); UnityEngine.Object.DestroyImmediate(q.GetComponent<Collider>()); q.name = "mesh"; q.transform.SetParent(T, false); q.transform.localPosition = new Vector3(0, 1.1f, 0); q.transform.localScale = new Vector3(3, 2.05f, 1); q.GetComponent<MeshFilter>().sharedMesh = WireQuad(); var r = q.GetComponent<MeshRenderer>(); r.sharedMaterial = Wire; r.shadowCastingMode = ShadowCastingMode.Off; l0.Add(r); l1.Add(r); }
            float size = Mathf.Max(arch.bounds.size.x, arch.bounds.size.y, arch.bounds.size.z); var lg = root.AddComponent<LODGroup>(); bool two = b.ContainsKey("arch"); var lods = new List<LOD>(); float hp = H(size, propDist + size * .5f), hn = H(size, nearDist + size * .5f); if (hp > hn) lods.Add(new LOD(hp, l0.ToArray())); lods.Add(new LOD(two ? hn : H(size, 90), l1.ToArray())); if (two) lods.Add(new LOD(H(size, size > 9 ? 700 : 260), new Renderer[] { Part(T, "far", b["arch"], Arch, false, false) })); lg.SetLODs(lods.ToArray()); lg.RecalculateBounds();
            var kinds = new Dictionary<string, Transform>(); Transform Kind(string k) { if (!kinds.TryGetValue(k, out var t)) { t = new GameObject("col_" + k).transform; t.SetParent(T, false); kinds[k] = t; } return t; }
            foreach (var x in meta.boxes) { var t = Kind(x.k); var q = Q(x.q); GameObject g = t.gameObject; if (Quaternion.Angle(q, Quaternion.identity) > .05f) { g = new GameObject("b"); g.transform.SetParent(t, false); g.transform.localPosition = P(x.c); g.transform.localRotation = q; g.AddComponent<BoxCollider>().size = P(x.s); } else { var bc = g.AddComponent<BoxCollider>(); bc.center = P(x.c); bc.size = P(x.s); } }
            foreach (var d in meta.doors) MakeDoor(T, d); foreach (var m in meta.marks) if (m.k != "wire") Marker(T, m.t, m.k, P(m.p), m.yaw, site, tier, true); return root;
        }
        static Mesh wq; static Mesh WireQuad() { if (wq) return wq; var m = new Mesh { vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(.5f, .5f), new Vector3(-.5f, .5f) }, uv = new[] { new Vector2(0, 0), new Vector2(3, 0), new Vector2(3, 2), new Vector2(0, 2) }, normals = Enumerable.Repeat(Vector3.back, 4).ToArray(), tangents = Enumerable.Repeat(new Vector4(1, 0, 0, 1), 4).ToArray(), colors = Enumerable.Repeat(new Color(1, 0, 0, 0), 4).ToArray(), triangles = new[] { 0, 2, 1, 0, 3, 2 } }; return wq = Save(m, "wire_quad"); }
        static void MakeDoor(Transform T, DoorDef d)
        {
            var g = new GameObject(d.ext ? "door_ext" : "door"); g.transform.SetParent(T, false); g.transform.localPosition = P(d.p); g.transform.localRotation = Q(d.q); var leaf = new GameObject("leaf"); leaf.transform.SetParent(g.transform, false); string type = d.glass ? "door_glazed" : d.ext ? "door_plank" : "door_panel"; var col = new Color(d.col[0], d.col[1], d.col[2]);
            string v = "_" + ColorUtility.ToHtmlStringRGB(col); var ms = Get("b_" + type + "_LOD0", v, c => c.r > .99f && c.g > .99f ? new Color(col.r, col.g, col.b, d.ext ? .8f : .45f) : new Color(c.r, c.g, c.b, d.ext ? .8f : .45f)); leaf.transform.localScale = new Vector3(d.w / .962f, d.h / 2.037f, 1); var rs = new List<Renderer> { Part(leaf.transform, "mesh", ms["arch"], Arch, true, false) }; if (ms.ContainsKey("glass")) rs.Add(Part(leaf.transform, "glass", ms["glass"], Glass, false, false)); foreach (var r in rs) GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
            var bc = leaf.AddComponent<BoxCollider>(); bc.center = new Vector3(.481f, 1.018f, 0); bc.size = new Vector3(.962f, 2.037f, .05f); var lg = g.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(H(2.1f, d.ext ? 48 : 18), rs.ToArray()) }); lg.RecalculateBounds();
            var ob = new GameObject("block"); ob.transform.SetParent(g.transform, false); var no = ob.AddComponent<NavMeshObstacle>(); no.shape = NavMeshObstacleShape.Box; no.center = new Vector3(d.w / 2, 1, 0); no.size = new Vector3(d.w + .1f, 2, .3f); no.carving = true; no.carveOnlyStationary = false; var nm = g.AddComponent<Unity.AI.Navigation.NavMeshModifier>(); nm.ignoreFromBuild = true; var door = g.AddComponent<Door>(); door.Setup(leaf.transform, no, bc, d.open);
            // 破られた姿: 戸板に残る板と、床に散る板。使うまで描かない
            Func<Color, Color> paint = c => c.r > .99f && c.g > .99f ? new Color(col.r, col.g, col.b, d.ext ? .8f : .45f) : new Color(c.r, c.g, c.b, d.ext ? .8f : .45f); var hang = Part(leaf.transform, "broken", Get("b_door_broken_LOD0", v, paint)["arch"], Arch, true, false); var bits = Part(g.transform, "debris", Get("b_door_debris_LOD0", v, paint)["arch"], Arch, false, false); foreach (var r in new[] { hang, bits }) { GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0); r.enabled = false; } lg.SetLODs(new[] { new LOD(H(2.1f, d.ext ? 48 : 18), rs.Append(hang).Append(bits).ToArray()) }); lg.RecalculateBounds(); door.SetupBroken(rs.ToArray(), hang, bits);
        }
        public static WorldMarker Marker(Transform t, string type, string kind, Vector3 local, float yaw, string site, int tier, bool indoor)
        {
            var g = new GameObject(type + "_" + kind); g.transform.SetParent(t, false); g.transform.localPosition = local; g.transform.localRotation = Quaternion.Euler(0, yaw, 0); var m = g.AddComponent<WorldMarker>(); m.type = type switch { "loot" => MarkerType.Loot, "infected" => MarkerType.Infected, "shelter" => MarkerType.Shelter, "note" => MarkerType.Note, "start" => MarkerType.PlayerStart, "water" => MarkerType.Water, "site" => MarkerType.Site, "lamp" => MarkerType.Lamp, _ => MarkerType.Sign }; m.kind = kind; m.site = site; m.tier = tier; m.indoor = indoor; return m;
        }
    }
}
