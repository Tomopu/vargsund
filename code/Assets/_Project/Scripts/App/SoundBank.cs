using System;
using System.Collections.Generic;
using UnityEngine;

namespace Vargsund.App
{
    /// <summary>音の一覧。Audio/catalog.json から SoundBankBuilder が作る。手で書き換えない。</summary>
    public sealed class SoundBank : ScriptableObject
    {
        [Serializable]
        public sealed class Sound
        {
            public string id;
            public AudioClip[] clips;
            public float volume = 1, pitchMin = 1, pitchMax = 1, minDistance = 1, maxDistance = 30;
            public int maxVoices = 4;
            public bool pitchPerActor, spatial, loop;
            [NonSerialized] public int last = -1;
        }

        public Sound[] sounds;
        Dictionary<string, Sound> map;

        public Sound Get(string id)
        {
            if (map == null) { map = new Dictionary<string, Sound>(); foreach (var s in sounds) map[s.id] = s; }
            return map.TryGetValue(id, out var r) ? r : null;
        }
    }

    /// <summary>鳴らす係。同時に24まで。足りない時は、いちばん大事でない音を止めて使う。</summary>
    public sealed class SoundBoard : MonoBehaviour
    {
        public const int Voices = 24;
        sealed class Voice { public AudioSource source; public SoundBank.Sound sound; public int rank; }

        public SoundBank Bank;
        public readonly Dictionary<string, int> Played = new Dictionary<string, int>();      // 試験で、何が何回鳴ったかを見る
        readonly List<Voice> voices = new List<Voice>();

        void Awake()
        {
            for (int i = 0; i < Voices; i++)
            {
                var o = new GameObject("Voice"); o.transform.SetParent(transform, false);
                var a = o.AddComponent<AudioSource>(); a.playOnAwake = false; a.dopplerLevel = 0; a.rolloffMode = AudioRolloffMode.Logarithmic;
                voices.Add(new Voice { source = a });
            }
        }

        /// <summary>rank が大きいほど大事。actorPitch は個体ごとの声の高さ 0〜1。take は録音の番号（決めて鳴らす時だけ）。</summary>
        public AudioSource Play(string id, Vector3 at, int rank = 1, float volume = 1, float actorPitch = -1, int take = -1)
        {
            var s = Bank != null ? Bank.Get(id) : null;
            if (s == null || s.clips.Length == 0) { if (Bank != null) Debug.LogWarning("音が無い: " + id); return null; }
            if (volume <= 0.01f) return null;
            int same = 0; Voice free = null, weakest = null, oldest = null;
            foreach (var v in voices)
            {
                if (!v.source.isPlaying) { free ??= v; continue; }
                if (v.sound == s) { same++; if (oldest == null || v.source.time > oldest.source.time) oldest = v; }
                if (weakest == null || v.rank < weakest.rank) weakest = v;
            }
            // 銃声は反響まで数秒鳴る。続けて撃った時は、いちばん古い反響を止めて新しい1発を鳴らす
            if (same >= s.maxVoices && rank < 9) return null;
            var use = same >= s.maxVoices ? oldest : free ?? (weakest.rank < rank ? weakest : null);
            if (use == null) return null;

            int k = UnityEngine.Random.Range(0, s.clips.Length);
            if (k == s.last && s.clips.Length > 1) k = (k + 1) % s.clips.Length;       // 同じ録音を続けない
            if (take >= 0 && take < s.clips.Length) k = take; s.last = k;
            var a = use.source; use.sound = s; use.rank = rank;
            a.Stop();
            a.transform.position = at; a.clip = s.clips[k]; a.volume = s.volume * volume; a.loop = false;
            a.pitch = Mathf.Lerp(s.pitchMin, s.pitchMax, s.pitchPerActor && actorPitch >= 0 ? actorPitch : UnityEngine.Random.value);
            a.spatialBlend = s.spatial ? 1 : 0; a.minDistance = s.minDistance; a.maxDistance = s.maxDistance;
            a.Play();
            Played.TryGetValue(id, out int n); Played[id] = n + 1;
            return a;
        }
    }
}
