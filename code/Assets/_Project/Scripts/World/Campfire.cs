using UnityEngine;

namespace Vargsund.World
{
    /// <summary>たき火の見た目。燃える時間や暖かさは決めない。Fuel と Light() / Die() だけ受けて、炎・熾き・煙・光をなめらかに変える。</summary>
    public sealed class Campfire : MonoBehaviour
    {
        const float Clearing = 1.45f;
        [Range(0, 1), Tooltip("薪の残り。炎の大きさ、光の強さ、薪の長さが変わる")] public float Fuel = 1;
        [SerializeField] MeshRenderer body, flame, smoke; [SerializeField] Light glow;
        public bool Lit { get; private set; }
        float power, heat, ash, thick, seed; bool drawn; Vector3 hole; bool holed; MaterialPropertyBlock mb;
        static readonly int F = Shader.PropertyToID("_Fuel"), H = Shader.PropertyToID("_Heat"), C = Shader.PropertyToID("_Char"), P = Shader.PropertyToID("_Power"), T = Shader.PropertyToID("_Thick"), G = Shader.PropertyToID("_Glow");

        public void Setup(MeshRenderer b, MeshRenderer f, MeshRenderer s, Light l) { body = b; flame = f; smoke = s; glow = l; }

        /// <summary>火をつける。途中まで燃えた薪（続きから遊ぶ時）なら、はじめから焦げている。</summary>
        public void Light() { Lit = true; if (Fuel < .97f) { ash = Mathf.Max(ash, 1); heat = Mathf.Max(heat, .8f); power = Mathf.Max(power, .6f); } }
        /// <summary>火が消える。炭と灰は残り、熾きがゆっくり冷え、細い煙がしばらく立つ。</summary>
        public void Die() { if (Lit) thick = Mathf.Max(thick, .7f); Lit = false; }

        void OnEnable() { seed = Mathf.Abs(transform.position.x * 3.7f + transform.position.z * 1.3f) % 50; mb ??= new MaterialPropertyBlock(); drawn = false; if (Fuel < .97f) ash = 1; Show(0); }
        void OnDisable() { if (holed) WorldScatter.Restore(hole); holed = false; }
        void Update()
        {
            if (!holed || (hole - transform.position).sqrMagnitude > .01f) { if (holed) WorldScatter.Restore(hole); hole = transform.position; WorldScatter.Clear(hole, Clearing); holed = true; } // まわりの草を消す
            Show(Time.deltaTime);
        }
        void Show(float dt)
        {
            power = Mathf.MoveTowards(power, Lit ? 1 : 0, dt / (Lit ? 3.5f : 1.6f)); heat = Mathf.MoveTowards(heat, Lit ? 1 : 0, dt / (Lit ? 14 : 55)); if (Lit) ash = Mathf.MoveTowards(ash, 1, dt / 22);
            float want = Lit ? Mathf.Lerp(.50f, .34f, Fuel) : 0; thick = Mathf.MoveTowards(thick, want, dt / (Lit ? 4 : 60));
            if (drawn && !Lit && heat <= 0 && power <= 0 && thick <= 0) return; // 冷えきった後は何もしない
            drawn = true; if (!body) return;
            mb.Clear(); mb.SetFloat(F, Fuel); mb.SetFloat(H, heat); mb.SetFloat(C, ash); body.SetPropertyBlock(mb);
            Turn(flame, power > .01f); if (flame && flame.enabled) { mb.Clear(); mb.SetFloat(F, Fuel); mb.SetFloat(P, power); flame.SetPropertyBlock(mb); }
            Turn(smoke, thick > .01f); if (smoke && smoke.enabled) { mb.Clear(); mb.SetFloat(T, thick); mb.SetFloat(G, power); smoke.SetPropertyBlock(mb); }
            if (!glow) return; float k = power * Mathf.Lerp(.32f, 1, Mathf.Sqrt(Fuel)) + heat * .07f; bool on = k > .01f; if (glow.enabled != on) glow.enabled = on; if (!on) return;
            float t = Time.time; float f = .80f + .24f * Mathf.PerlinNoise(t * 5.5f, seed) + .14f * (Mathf.PerlinNoise(t * 15, seed + 9) - .5f); glow.intensity = 4.4f * k * f; glow.range = Mathf.Lerp(5, 11, k);
            glow.transform.localPosition = new Vector3((Mathf.PerlinNoise(t * 3.1f, seed + 3) - .5f) * .10f, .42f + .30f * k + (Mathf.PerlinNoise(t * 4.3f, seed + 5) - .5f) * .10f, (Mathf.PerlinNoise(t * 2.7f, seed + 7) - .5f) * .10f);
        }
        static void Turn(Renderer r, bool on) { if (r && r.enabled != on) r.enabled = on; }
    }
}
