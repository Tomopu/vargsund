using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Vargsund.App;

namespace Vargsund.EditorTools
{
    /// <summary>catalog.json から SoundBank を作り、音の読み込み方も決める。-executeMethod Vargsund.EditorTools.SoundBankBuilder.Run</summary>
    public static class SoundBankBuilder
    {
        const string Catalog = "Assets/_Project/Audio/catalog.json"; public const string Asset = "Assets/_Project/Resources/SoundBank.asset";
        [Serializable] class Row { public string id, category; public string[] files; public float volume, pitchMin, pitchMax, minDistance, maxDistance; public int maxVoices; public bool pitchPerActor, spatial, loop; }
        [Serializable] class All { public Row[] sounds; }

        public static void Run()
        {
            var all = JsonUtility.FromJson<All>(File.ReadAllText(Catalog));
            AssetDatabase.StartAssetEditing();
            try { foreach (var r in all.sounds) foreach (var f in r.files) Import(r, f); } finally { AssetDatabase.StopAssetEditing(); }
            var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(Asset);
            if (bank == null) { bank = ScriptableObject.CreateInstance<SoundBank>(); AssetDatabase.CreateAsset(bank, Asset); }
            bank.sounds = all.sounds.Select(r => new SoundBank.Sound
            {
                id = r.id, clips = r.files.Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray(), volume = r.volume, pitchMin = r.pitchMin, pitchMax = r.pitchMax,
                minDistance = Mathf.Max(0.1f, r.minDistance), maxDistance = Mathf.Max(1, r.maxDistance), maxVoices = Mathf.Max(1, r.maxVoices), pitchPerActor = r.pitchPerActor, spatial = r.spatial, loop = r.loop
            }).ToArray();
            int missing = bank.sounds.Sum(s => s.clips.Count(c => c == null));
            EditorUtility.SetDirty(bank); AssetDatabase.SaveAssets();
            Debug.Log($"[Vargsund] sounds={bank.sounds.Length} clips={bank.sounds.Sum(s => s.clips.Length)} missing={missing}");
            if (missing > 0) throw new Exception("読めない音がある");
        }

        static bool Wide(string id) => id.Contains("_shot") || id.StartsWith("wpn_") && (id.EndsWith("_auto") || id.EndsWith("_tail")) || id.StartsWith("wpn_far_") || id.StartsWith("wpn_indoor_") || id == "wpn_pump";

        static void Import(Row r, string file)
        {
            if (!(AssetImporter.GetAtPath(file) is AudioImporter a)) return;
            bool bed = r.id.StartsWith("bed_") || r.id.StartsWith("amb_"), gun = Wide(r.id), mono = !bed && file.EndsWith(".ogg") && !gun;      // 銃声は、左右の広がりも反響の一部
            var s = a.defaultSampleSettings; var before = (a.forceToMono, s.loadType, s.compressionFormat, s.quality);
            a.forceToMono = mono;
            s.loadType = bed ? AudioClipLoadType.Streaming : mono || gun ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;      // 銃声は長く数も多い。広げずに置いてメモリを抑える（ADPCM は読むのが軽い）
            s.compressionFormat = bed || mono ? AudioCompressionFormat.Vorbis : r.loop ? AudioCompressionFormat.PCM : AudioCompressionFormat.ADPCM; s.quality = 0.7f;
            if (before == (a.forceToMono, s.loadType, s.compressionFormat, s.quality)) return;
            a.defaultSampleSettings = s;
            var o = new SerializedObject(a); var n = o.FindProperty("m_Normalize"); if (n != null) { n.boolValue = false; o.ApplyModifiedPropertiesWithoutUndo(); }
            a.SaveAndReimport();
        }
    }
}
