using UnityEngine;
using Vargsund.Core;
using Vargsund.Game;

namespace Vargsund.App
{
    /// <summary>懐中電灯。持っている時だけ点く。暗い所で遠くが見える代わりに、感染者からも見つかりやすくなる。</summary>
    public sealed class Lamp : MonoBehaviour
    {
        const float Minutes = 45;                // 電池が切れるまで（つけている実時間）
        WorldRun run; Light spot, spill; ItemStack item; float flicker, near = 1;
        public bool On { get; private set; }
        public event System.Action<bool> Switched;

        public void Bind(WorldRun r)
        {
            run = r;
            spot = Make("Lamp", LightType.Spot, 48, 44); spot.innerSpotAngle = 12; spot.color = new Color(1, 0.93f, 0.8f);
            spill = Make("Spill", LightType.Point, 3.2f, 0); spill.color = spot.color;
            r.Game.Began += _ => Set(false); r.Game.Died += _ => Set(false);
        }

        Light Make(string n, LightType t, float range, float angle)
        {
            var l = new GameObject(n).AddComponent<Light>(); l.transform.SetParent(transform, false); l.type = t; l.range = range; if (t == LightType.Spot) l.spotAngle = angle;
            l.shadows = LightShadows.None; l.enabled = false; return l;
        }

        ItemStack Find() { foreach (var i in run.Game.Life.Pack.Items) if (i.Id == "torch" && i.Condition > 0.02f) return i; return null; }

        public void Toggle() { if (!On && Find() == null) return; Set(!On); Switched?.Invoke(On); }
        void Set(bool on) { On = on; item = on ? Find() : null; spot.enabled = spill.enabled = on; run.Game.Lit = on; }

        public void Tick(float dt)
        {
            if (!On) return;
            if (item == null || item.Condition <= 0.02f || !run.Game.Life.Pack.Items.Contains(item)) { Set(false); Switched?.Invoke(false); return; }
            item.Condition = Mathf.Max(0, item.Condition - dt / (Minutes * 60));
            var view = run.Game.Player.View; bool aiming = run.Aiming;
            // 主人公の肩の上から、手前の草を越えて、画面の中央が見ている先へ向ける
            Vector3 from = view.position + Vector3.up * 0.08f + view.right * 0.2f + view.forward * 0.3f, to = run.Eye.transform.position + run.Eye.transform.forward * (aiming ? 36 : 24);
            transform.SetPositionAndRotation(from, Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to - from), 1 - Mathf.Exp(-14 * dt)));
            float weak = Mathf.Clamp01(item.Condition / 0.15f); flicker = weak < 1 ? Mathf.PerlinNoise(Time.time * 9, 3) : 1;
            // 目が明るさに慣れる分。近い物を照らす時は弱め、白く飛ばさない（12m より先はそのまま）
            float far = Physics.Raycast(run.Eye.transform.position + run.Eye.transform.forward * 0.6f, run.Eye.transform.forward, out var hit, 12, ~(1 << WorldLink.NearLayer | 1 << WorldLink.PlayerLayer), QueryTriggerInteraction.Ignore) ? Vector3.Distance(from, hit.point) : 12;
            near = Mathf.Lerp(near, Mathf.Clamp(far / 12, 0.12f, 1), 1 - Mathf.Exp(-6 * dt));
            spot.intensity = 300 * near * Mathf.Lerp(0.25f, 1, weak) * Mathf.Lerp(0.6f, 1, flicker); spill.intensity = 0.22f * Mathf.Lerp(0.3f, 1, weak);
        }
    }
}
