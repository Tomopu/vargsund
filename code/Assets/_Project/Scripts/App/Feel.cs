using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Vargsund.Characters;
using Vargsund.Core;
using Vargsund.Game;

namespace Vargsund.App
{
    /// <summary>撃つ・当たる・傷つくの手応え。画面の揺れ、銃口の光、しぶき、血の跡、けがをした時の見え方。遊びの結果は変えない。</summary>
    public sealed class Feel : MonoBehaviour
    {
        const int Stains = 36;
        WorldRun run; GameSession game; Haptics touch; Outfit outfit;
        ParticleSystem dust, blood, smoke, spark; Light flash; float flashLeft;
        Vector3 kick, kickSpeed; float trauma, pain, seed;
        Material stain; Mesh quad; readonly List<(Matrix4x4 at, float seed, float born)> marks = new List<(Matrix4x4, float, float)>(); MaterialPropertyBlock block; int turn;
        Volume volume; Vignette vignette; ColorAdjustments grade;
        static readonly int Seed = Shader.PropertyToID("_Seed"), Fade = Shader.PropertyToID("_Fade");

        public int StainCount => marks.Count;
        public float Pain => pain;
        public string State => $"vignette={vignette.active}/{vignette.intensity.value:F2} dull={grade.active}/{grade.saturation.value:F0} life={game.Life?.Body.Health:F0}/{game.Life?.Body.Blood:F0} volume={volume.isActiveAndEnabled}/{volume.HasInstantiatedProfile()}";

        public void Bind(WorldRun r)
        {
            run = r; game = r.Game; touch = gameObject.AddComponent<Haptics>(); touch.Run = r; seed = Random.value * 100; block = new MaterialPropertyBlock();
            outfit = game.Player.GetComponentInChildren<Outfit>();
            var soft = Resources.Load<Material>("Puff"); var glow = Resources.Load<Material>("PuffGlow"); stain = Resources.Load<Material>("Stain");
            if (soft != null)
            {
                dust = Puffs("Dust", soft, 80, 0.55f, 1.1f, 0.10f, 0.34f, 1.6f, 0.5f, true); blood = Puffs("Blood", soft, 80, 0.28f, 0.6f, 0.025f, 0.11f, 2.6f, 1.3f, false);
                smoke = Puffs("Smoke", soft, 40, 0.7f, 1.5f, 0.05f, 0.14f, 0.7f, -0.04f, true); spark = Puffs("Spark", glow != null ? glow : soft, 40, 0.08f, 0.28f, 0.012f, 0.03f, 6, 1, false);
            }
            flash = new GameObject("Flash").AddComponent<Light>(); flash.transform.SetParent(transform, false); flash.type = LightType.Point; flash.range = 11; flash.color = new Color(1, 0.84f, 0.62f); flash.shadows = LightShadows.None; flash.enabled = false;
            quad = new Mesh { name = "Stain", vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) }, uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } }; quad.RecalculateBounds();

            volume = gameObject.AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 20; volume.weight = 1; volume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
            vignette = volume.profile.Add<Vignette>(); vignette.active = false; grade = volume.profile.Add<ColorAdjustments>(); grade.active = false;

            game.Fired += OnFired; game.Impact += OnImpact; game.Hurt += OnHurt; game.Player.Landed += OnLand; game.Player.Vaulted += OnVault; game.Began += OnBegan;
        }

        void OnDestroy()
        {
            if (game == null) return;
            game.Fired -= OnFired; game.Impact -= OnImpact; game.Hurt -= OnHurt; game.Player.Landed -= OnLand; game.Player.Vaulted -= OnVault; game.Began -= OnBegan;
            if (volume != null && volume.profile != null) Destroy(volume.profile);
        }

        static ParticleSystem Puffs(string name, Material m, int most, float lifeA, float lifeB, float sizeA, float sizeB, float speed, float gravity, bool grow)
        {
            var o = new GameObject(name); var p = o.AddComponent<ParticleSystem>(); p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = p.main; main.playOnAwake = false; main.loop = false; main.maxParticles = most; main.startLifetime = new ParticleSystem.MinMaxCurve(lifeA, lifeB); main.startSize = new ParticleSystem.MinMaxCurve(sizeA, sizeB); main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.3f, speed); main.gravityModifier = gravity; main.simulationSpace = ParticleSystemSimulationSpace.World; main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var e = p.emission; e.enabled = false; var s = p.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 28; s.radius = 0.02f;
            var size = p.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1, grow ? AnimationCurve.EaseInOut(0, 0.5f, 1, 2.6f) : AnimationCurve.Linear(0, 1, 1, 0.5f));
            var color = p.colorOverLifetime; color.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.7f, 0.3f), new GradientAlphaKey(0, 1) }); color.color = g;
            if (grow) { var drag = p.limitVelocityOverLifetime; drag.enabled = true; drag.drag = 3; drag.limit = 5; }
            var r = o.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.renderMode = ParticleSystemRenderMode.Billboard; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.StableRandomX });
            return p;
        }

        void Burst(ParticleSystem p, Vector3 at, Vector3 dir, Color c, int n)
        {
            if (p == null) return;
            if (p.transform.parent != transform) p.transform.SetParent(transform, false);
            p.transform.SetPositionAndRotation(at, Quaternion.LookRotation(dir.sqrMagnitude < 0.01f ? Vector3.up : dir)); var m = p.main; m.startColor = c; p.Emit(n);
        }

        // ---- 出来事 ----
        void OnBegan(Life _) { marks.Clear(); pain = trauma = 0; kick = kickSpeed = Vector3.zero; }

        void OnFired(TriggerResult r)
        {
            var held = game.Life?.Pack.Held; bool gun = held != null && held.Type.Kind == ItemKind.Gun, rifle = gun && held.Type.Size > 2;
            if (r == TriggerResult.Shot)
            {
                Vector3 f = run.Eye.transform.forward, muzzle = Muzzle(f); if (run.Sights != null) muzzle = run.Sights.Seen(muzzle);
                Kick(new Vector3(rifle ? -3.4f : -1.7f, Random.Range(-0.8f, 0.8f) * (rifle ? 1.2f : 0.7f), 0), rifle ? 0.32f : 0.16f);
                flash.transform.position = muzzle + f * 0.55f + Vector3.up * 0.1f; flash.intensity = rifle ? 4.5f : 2.8f; flash.enabled = true; flashLeft = 0.045f;
                Burst(spark, muzzle, f, new Color(1, 0.75f, 0.35f, 1), rifle ? 9 : 5); Burst(smoke, muzzle + f * 0.05f, f + Vector3.up * 0.2f, new Color(0.62f, 0.62f, 0.62f, 0.34f), rifle ? 7 : 4);
                touch.Tap(rifle ? Haptics.Kind.Heavy : Haptics.Kind.Rigid, rifle ? 1 : 0.85f, rifle ? 0.18f : 0.1f);
            }
            else if (r == TriggerResult.Swing) { Kick(new Vector3(0.5f, 1.4f, 0.8f), 0); touch.Tap(Haptics.Kind.Light, 0.4f); }
            else if (r == TriggerResult.DryFire) touch.Tap(Haptics.Kind.Light, 0.5f);
        }

        /// <summary>手に持つ銃の先端。形の一番前の点を使う。</summary>
        Vector3 Muzzle(Vector3 f)
        {
            if (outfit == null) outfit = game.Player.GetComponentInChildren<Outfit>();
            if (outfit == null || outfit.Held == null) return game.Player.View.position + f * 0.6f - Vector3.up * 0.1f;
            foreach (var t in outfit.Held.GetComponentsInChildren<Transform>()) if (t.name == "muzzle") return t.position;
            var m = outfit.Held.GetComponentInChildren<MeshFilter>(); if (m == null) return outfit.Held.transform.position + f * 0.4f;
            var b = m.sharedMesh.bounds; Vector3 best = m.transform.position; float far = float.MinValue;
            for (int i = 0; i < 6; i++) { var e = b.center + Vector3.Scale(b.extents, i switch { 0 => Vector3.right, 1 => Vector3.left, 2 => Vector3.up, 3 => Vector3.down, 4 => Vector3.forward, _ => Vector3.back }); var w = m.transform.TransformPoint(e); float d = Vector3.Dot(w, f); if (d > far) { far = d; best = w; } }
            return best;
        }

        void OnImpact(RaycastHit h)
        {
            var held = game.Life?.Pack.Held; bool gun = held != null && held.Type.Kind == ItemKind.Gun; Vector3 back = (run.Eye.transform.position - h.point).normalized;
            if (h.collider.GetComponent<HitZone>() is { } zone)
            {
                bool head = zone.Part == BodyPart.Head; Color red = new Color(0.30f, 0.035f, 0.03f, 0.95f);
                Burst(blood, h.point, Vector3.Lerp(h.normal, back, 0.5f) + Vector3.up * 0.25f, red, gun ? (head ? 22 : 14) : 9); if (gun) Burst(dust, h.point, back, new Color(0.34f, 0.07f, 0.06f, 0.3f), 3);
                if (gun || Random.value < 0.6f) Stain(h.point - back * Random.Range(0.2f, 0.7f), gun ? Random.Range(0.35f, 0.7f) : Random.Range(0.18f, 0.35f));
                if (!gun) { Kick(new Vector3(-0.8f, -0.6f, 0), 0.12f); touch.Tap(Haptics.Kind.Heavy, 0.8f); } else touch.Tap(Haptics.Kind.Medium, 0.5f);
                return;
            }
            string n = h.collider.name; bool wood = n.Contains("Door") || n.Contains("House") || n.Contains("Tree") || n.Contains("Arch") || h.normal.y < 0.5f && !n.Contains("Rock");
            Burst(dust, h.point, h.normal + back * 0.3f, wood ? new Color(0.46f, 0.37f, 0.27f, 0.6f) : new Color(0.40f, 0.36f, 0.30f, 0.65f), gun ? 9 : 4); if (gun && !wood) Burst(spark, h.point, h.normal, new Color(1, 0.7f, 0.4f, 0.9f), 3);
            if (!gun) { Kick(new Vector3(-0.6f, 0.5f, 0), 0.08f); touch.Tap(Haptics.Kind.Medium, 0.6f); }
        }

        void Stain(Vector3 from, float size)
        {
            if (stain == null || !Physics.Raycast(from + Vector3.up * 0.3f, Vector3.down, out var h, 3, WorldLink.Walls, QueryTriggerInteraction.Ignore)) return;
            var m = (Matrix4x4.TRS(h.point + h.normal * 0.012f, Quaternion.FromToRotation(Vector3.up, h.normal) * Quaternion.Euler(0, Random.value * 360, 0), Vector3.one * size), Random.value * 50, Time.time);
            if (marks.Count < Stains) marks.Add(m); else { marks[turn] = m; turn = (turn + 1) % Stains; }
        }

        void OnHurt() { pain = 1; Kick(new Vector3(Random.Range(1.5f, 3), Random.Range(-3f, 3), Random.Range(-3f, 3)), 0.4f); touch.Tap(Haptics.Kind.Heavy, 1, 0.25f); Stain(game.Player.transform.position + Random.insideUnitSphere * 0.5f + Vector3.up, Random.Range(0.12f, 0.3f)); }
        void OnLand(float metres) { if (metres < 0.7f) return; Kick(new Vector3(Mathf.Min(5, metres * 2), 0, 0), Mathf.Min(0.3f, metres * 0.1f)); touch.Tap(metres > 2.5f ? Haptics.Kind.Heavy : Haptics.Kind.Medium, Mathf.Clamp01(metres / 3)); }
        void OnVault(bool over) { Kick(new Vector3(1.2f, 0, 1.4f), 0); touch.Tap(Haptics.Kind.Light, 0.6f); }

        void Kick(Vector3 degrees, float shake) { kickSpeed += degrees * 26; trauma = Mathf.Min(0.7f, trauma + shake); }

        /// <summary>衝撃による画面の揺れの強さ 0〜1。設定で変える。体調による狙いのずれは遊びの一部なので、ここでは減らさない。</summary>
        public static float ShakeScale = 1;

        /// <summary>カメラの位置が決まった後に、揺れを足す。</summary>
        public void Shake(Transform eye, float dt)
        {
            // ばねで戻る。強く押し返すので、画面酔いしにくい短い揺れになる
            kickSpeed += (-kick * 190 - kickSpeed * 21) * dt; kick += kickSpeed * dt; trauma = Mathf.Max(0, trauma - dt * 1.9f);
            float t = Time.time * 23, s = trauma * trauma * 5; var b = game.Life?.Body;
            Vector3 r = kick + new Vector3(Mathf.PerlinNoise(seed, t) - 0.5f, Mathf.PerlinNoise(seed + 9, t) - 0.5f, Mathf.PerlinNoise(seed + 17, t) - 0.5f) * s; r *= ShakeScale;
            if (b != null)
            {   // 震え、熱、失血で、狙いがゆっくり流れる
                float sway = ((b.Symptoms & Symptom.Shivering) != 0 ? 0.35f : 0) + ((b.Symptoms & Symptom.Fever) != 0 ? 0.5f : 0) + Mathf.InverseLerp(55, 25, b.Blood) * 0.9f + (run.Aiming ? Mathf.InverseLerp(60, 10, b.Stamina) * 0.7f + 0.12f : 0);
                r += new Vector3(Mathf.PerlinNoise(seed + 31, Time.time * 0.55f) - 0.5f, Mathf.PerlinNoise(seed + 47, Time.time * 0.5f) - 0.5f, 0) * (sway * 3.2f);
            }
            eye.rotation *= Quaternion.Euler(r);
        }

        void LateUpdate()
        {
            if (game == null) return; float dt = Time.deltaTime;
            if (flash.enabled && (flashLeft -= dt) <= 0) flash.enabled = false;
            pain = Mathf.Max(0, pain - dt * 1.4f); var b = game.Life?.Body;
            float hurt = b == null ? 0 : Mathf.InverseLerp(45, 8, b.Health), pale = b == null ? 0 : Mathf.InverseLerp(75, 28, b.Blood), blur = b != null && (b.Symptoms & Symptom.BlurredSight) != 0 ? 1 : 0, beat = hurt * (0.75f + 0.25f * Mathf.Sin(Time.time * Mathf.Lerp(4, 8, hurt)));
            float dark = Mathf.Max(pain * 0.42f, beat * 0.4f, pale * 0.3f, blur * 0.34f);
            if (vignette.active != dark > 0.01f) vignette.active = dark > 0.01f;
            if (vignette.active) { vignette.intensity.Override(0.18f + dark); vignette.smoothness.Override(0.55f); vignette.color.Override(Color.Lerp(Color.black, new Color(0.28f, 0.015f, 0.01f), Mathf.Max(pain, beat * 0.7f))); }
            bool dull = pale > 0.01f || blur > 0; if (grade.active != dull) grade.active = dull;
            if (dull) { grade.saturation.Override(-72 * pale - 14 * blur); grade.contrast.Override(-10 * pale - 14 * blur); }

            if (stain == null) return;
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                float age = Time.time - marks[i].born; if (age > 240) { marks.RemoveAt(i); turn = 0; continue; }
                block.SetFloat(Seed, marks[i].seed); block.SetFloat(Fade, Mathf.Clamp01(age * 5) * Mathf.InverseLerp(240, 180, age));
                Graphics.RenderMesh(new RenderParams(stain) { matProps = block, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }, quad, 0, marks[i].at);
            }
        }
    }
}
