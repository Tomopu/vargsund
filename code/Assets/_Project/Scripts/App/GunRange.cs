using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using Vargsund.Core;

namespace Vargsund.App
{
    /// <summary>
    /// 銃の試し撃ち用。使える銃を全部と、照準器・弾を持って村から始まり、弾は減っても足される。
    /// Resources に gun_range がある版だけで働く。ふだんの記録とは別の場所に残す。
    /// </summary>
    public sealed class GunRange : MonoBehaviour
    {
        public static bool On => Resources.Load<TextAsset>("gun_range") != null;
        static readonly (string gun, Slot at)[] worn = { ("pistol", Slot.Hand), ("assault_ak", Slot.Back), ("revolver", Slot.Hip) };
        static readonly string[] packed = { "rifle", "pistol_45" }, sights = { "scope_4x", "dot_sight", "scope_8x" };
        public WorldRun Run; float wait;

        public void Begin(WorldRun run) { Run = run; run.Game.Began += OnBegan; OnBegan(run.Game.Life); }
        void OnDestroy() { if (Run != null && Run.Game != null) Run.Game.Began -= OnBegan; }

        void OnBegan(Life life)
        {
            if (life == null) return; var pack = life.Pack; if (life.Body.SecondsAlive < 200) life.Body.SecondsAlive = 200;      // 始めの、感染者が近くに出ない時間を飛ばす
            if (pack.Bag == null) pack.Equip(new ItemStack { Id = "canvas_bag", Condition = 1 }); if (pack.Vest == null) pack.Equip(new ItemStack { Id = "work_vest", Condition = 1 }); if (pack.Coat == null) pack.Equip(new ItemStack { Id = "wool_coat", Condition = 1 });
            foreach (var (id, at) in worn) if (!Has(pack, id)) { if (pack[at] == null) pack.Equip(Fresh(id), at); else pack.Add(Fresh(id)); }
            foreach (var id in packed) if (!Has(pack, id)) pack.Add(Fresh(id)); foreach (var id in sights) if (pack.CountOf(id) == 0) pack.Add(new ItemStack { Id = id, Condition = 1 }); if (pack.CountOf("bandage") < 2) pack.Add(new ItemStack { Id = "bandage", Count = 2 });
            Ammo(pack); if (life.MetresWalked > 5) return;
            life.ClockHours = 11; if (NavMesh.SamplePosition(new Vector3(2, 8, -45), out var h, 30, NavMesh.AllAreas)) Run.Game.Player.Place(h.position + Vector3.up * 0.1f, 0);
        }

        static ItemStack Fresh(string id) => new ItemStack { Id = id, Condition = 1, Loaded = Catalog.Get(id).Magazine };
        static bool Has(Inventory pack, string id) => pack.Items.Any(i => i.Id == id) || pack.Held?.Id == id || pack.Back?.Id == id || pack.Hip?.Id == id;

        /// <summary>どの銃の弾も、弾倉1つ分は残るように足す。</summary>
        static void Ammo(Inventory pack)
        {
            foreach (var id in worn.Select(w => w.gun).Concat(packed)) { var t = Catalog.Get(id); int need = t.Magazine - pack.CountOf(t.AmmoId); if (need > 0) pack.Add(new ItemStack { Id = t.AmmoId, Count = need }); }
        }

        void Update() { if ((wait -= Time.deltaTime) > 0 || Run?.Game?.Life == null) return; wait = 1; Ammo(Run.Game.Life.Pack); }
    }
}
