using System;

namespace Vargsund.Core
{
    public enum BodyPart { Head, Torso, Arm, Leg }
    public enum TriggerResult { Nothing, Swing, Shot, DryFire }

    /// <summary>武器の間隔、弾、傷み、手ぶれ。命中の補助はしない。</summary>
    [Serializable]
    public sealed class WeaponUse
    {
        public float Cooldown, Reloading, Recoil;
        /// <summary>込めている段。0 なし、1 開ける、2 込める、3 閉じる。弾倉の銃は 2 だけ。</summary>
        public int Stage { get; private set; }
        public float StageTotal { get; private set; }
        /// <summary>段が変わった時。動きと音はこれに合わせる。2 は1発ごとに来る。</summary>
        public event Action<int> Staged;
        /// <summary>撃った後、手で次の弾を送り始めた時。</summary>
        public event Action Cycled;
        float cycleIn = -1; bool stop;

        /// <summary>開ける・1発（弾倉なら全部）・閉じるの秒数。</summary>
        public static (float open, float each, float close) Times(ItemType t) => t.Action switch
        {
            GunAction.Revolver => (0.5f, 0.45f, 0.4f), GunAction.Pump => (0.15f, 0.55f, 0.4f), GunAction.Bolt => (0.4f, 0.5f, 0.4f),
            GunAction.Break => (0, 2.6f, 0), GunAction.Auto or GunAction.BoltMagazine => (0, 2.6f, 0), _ => (0, 2.1f, 0),
        };

        /// <summary>込め終わるまでの全体の秒数。</summary>
        public static float ReloadSeconds(ItemStack gun, int spare = 99)
        {
            if (gun == null || gun.Type.Kind != ItemKind.Gun) return 2.1f;
            var (o, e, c) = Times(gun.Type); return gun.Type.OneByOne ? o + e * Math.Max(1, Math.Min(spare, gun.Type.Magazine - gun.Loaded)) + c : e;
        }

        public void Tick(float dt, Inventory pack)
        {
            Cooldown = Math.Max(0, Cooldown - dt);
            Recoil *= (float)Math.Exp(-dt * 7);
            if (cycleIn >= 0 && (cycleIn -= dt) < 0) Cycled?.Invoke();
            if (Reloading <= 0) return;
            Reloading -= dt;
            if (Reloading > 0) return;
            float over = -Reloading; Reloading = 0; var h = pack.Held;
            if (h == null || h.Type.Kind != ItemKind.Gun) { Stage = 0; return; }
            var (_, each, close) = Times(h.Type);
            if (!h.Type.OneByOne) { pack.Reload(); Stage = 0; return; }
            if (Stage == 2) pack.LoadOne();
            if (Stage == 3) { Stage = 0; stop = false; return; }
            bool more = !stop && h.Loaded < h.Type.Magazine && pack.CountOf(h.Type.AmmoId) > 0;
            Enter(more ? 2 : 3, more ? each : close); if (over > 0 && over < Reloading) Reloading -= over;
        }

        void Enter(int stage, float seconds) { Stage = stage; Reloading = StageTotal = seconds; Staged?.Invoke(stage); }

        public bool StartReload(Inventory pack)
        {
            var h = pack.Held;
            if (h == null || h.Type.Kind != ItemKind.Gun || Reloading > 0) return false;
            if (h.Loaded >= h.Type.Magazine || pack.CountOf(h.Type.AmmoId) == 0) return false;
            var (open, each, _) = Times(h.Type); stop = false; cycleIn = -1;
            if (h.Type.OneByOne) Enter(1, open); else Enter(2, each);
            return true;
        }

        /// <summary>持ち替えた時など。込めた分だけ残る。</summary>
        public void Cancel() { Reloading = 0; Stage = 0; stop = false; cycleIn = -1; }

        /// <summary>pressed は押した瞬間、held は押している間。連射できる銃だけ held で続けて撃つ。</summary>
        public TriggerResult Pull(Inventory pack, Survivor body, bool pressed, bool held = false)
        {
            var h = pack.Held; bool auto = held && h != null && h.Type.Action == GunAction.Auto && h.Loaded > 0;
            if (body.Dead || !pressed && !auto) return TriggerResult.Nothing;
            if (Reloading > 0) { if (pressed && h != null && h.Type.OneByOne && h.Loaded > 0) stop = true; return TriggerResult.Nothing; }      // 1発ずつの銃は、引き金で切り上げられる
            if (Cooldown > 0) return TriggerResult.Nothing;
            if (h == null) { Cooldown = 0.7f; return TriggerResult.Swing; }
            if (h.Type.Kind == ItemKind.Melee)
            {
                if (body.Stamina < 4) return TriggerResult.Nothing;
                body.Stamina -= 9; Cooldown = h.Type.Interval;
                return TriggerResult.Swing;
            }
            if (h.Type.Kind != ItemKind.Gun) return TriggerResult.Nothing;
            Cooldown = h.Type.Interval;
            if (h.Loaded == 0) { Cooldown = 0.35f; return TriggerResult.DryFire; }
            h.Loaded--;
            h.Condition = Math.Max(0.05f, h.Condition - 0.004f / Math.Max(1, h.Type.Magazine / 8f));
            Recoil = Math.Min(9, Recoil + h.Type.Kick);
            if (h.Type.ByHand && h.Loaded > 0) cycleIn = 0.28f;
            return TriggerResult.Shot;
        }

        public static float Damage(Inventory pack, BodyPart part, float distance)
        {
            var h = pack.Held;
            float d = h == null ? 9 : h.Type.Damage * (0.6f + 0.4f * h.Condition);
            if (h != null && h.Type.Kind == ItemKind.Gun) d *= Math.Max(0.45f, 1 - 0.55f * distance / h.Type.Reach);
            return d * (part == BodyPart.Head ? 2.6f : part == BodyPart.Torso ? 1 : 0.55f);
        }

        /// <summary>弾の散り（度）。寒さの震え、疲れ、移動で広がる。</summary>
        public float Spread(Survivor body, bool aiming, bool moving, ItemStack gun = null)
        {
            float s = 2.6f; if (aiming) s = gun != null ? gun.Type.Scatter : 0.25f; else if (gun != null && gun.Type.Pellets > 1) s = 3.4f;
            if (moving) s += aiming ? 0.7f : 1.8f;
            if ((body.Symptoms & Symptom.Shivering) != 0) s += 1.1f;
            s += (1 - body.Stamina / 100) * 0.8f;
            s += body.ArmTrouble * 1.6f;
            return s + Recoil;
        }
    }
}
