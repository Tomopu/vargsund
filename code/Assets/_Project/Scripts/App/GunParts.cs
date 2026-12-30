using System.Collections.Generic;
using UnityEngine;
using Vargsund.Characters;
using Vargsund.Core;
using Vargsund.Game;

namespace Vargsund.App
{
    /// <summary>
    /// 持っている銃の部品を動かす。込める・手で送る動きは GunHands の量に、撃った時は自動で下がって戻る。
    /// 弾が切れた拳銃は、遊底が下がったまま止まる。手が決まった後、覗く処理の前に働く。
    /// </summary>
    [DefaultExecutionOrder(210)]
    public sealed class GunParts : MonoBehaviour
    {
        sealed class Piece { public string name; public Transform bone; public Vector3 at; public Quaternion turn; }
        /// <summary>撃った時に下がりきる秒と、戻りきる秒。</summary>
        const float Back = 0.025f, Home = 0.075f;
        static readonly string[] Names = { "slide", "bolt", "pump", "magazine", "cylinder", "barrels", "crane", "rounds", "ejector" };
        /// <summary>回転式の弾倉が1発で回る角度と秒、空の薬きょうを押し出す棒の深さ（m）と秒。</summary>
        const float Step = 60, StepTime = 0.12f, Push = 0.022f, PushTime = 0.22f;
        float opened = -1; int atOpen;
        readonly List<Piece> pieces = new List<Piece>(); Transform gun; GunHands hands; GameSession game; float since = 9;
        /// <summary>今の部品の量（試験用）。</summary>
        public readonly Dictionary<string, float> Now = new Dictionary<string, float>();

        public void Bind(GameSession g, GunHands h) { if (game != null) game.Fired -= OnFired; game = g; hands = h; game.Fired += OnFired; }
        void OnDestroy() { if (game != null) game.Fired -= OnFired; }
        void OnFired(TriggerResult r) { if (r == TriggerResult.Shot) since = 0; }

        void Take(Transform next)
        {
            foreach (var p in pieces) if (p.bone != null) { p.bone.localPosition = p.at; p.bone.localRotation = p.turn; p.bone.gameObject.SetActive(true); }      // 使い回すので、元の位置へ戻しておく
            pieces.Clear(); Now.Clear(); gun = next; since = 9; opened = -1; if (gun == null) return;
            foreach (var t in gun.GetComponentsInChildren<Transform>(true)) if (t != gun && System.Array.IndexOf(Names, t.name) >= 0) pieces.Add(new Piece { name = t.name, bone = t, at = t.localPosition, turn = t.localRotation });
        }

        void LateUpdate()
        {
            if (hands == null || game == null) return; if (hands.Gun != gun) Take(hands.Gun); if (gun == null || pieces.Count == 0) return;
            since += Time.deltaTime; var held = game.Life?.Pack.Held; if (held == null || held.Type.Kind != ItemKind.Gun) return; var act = held.Type.Action;
            bool self = act is GunAction.Semi or GunAction.Auto; float blow = !self ? 0 : since < Back ? since / Back : since < Home ? 1 - (since - Back) / (Home - Back) : 0;
            bool open = act == GunAction.Semi && held.Loaded == 0 && !hands.Loading && since >= Back;
            if (act == GunAction.Revolver) { Wheel(held); return; }
            foreach (var p in pieces)
            {
                float a = hands.Part(p.name); if (p.name is "slide" or "bolt") a = Mathf.Max(a, open ? 1 : blow); Now[p.name] = a;
                if (p.name == "magazine") p.bone.gameObject.SetActive(a < 0.98f);      // 抜けた弾倉は、次を差すまで見せない
                p.bone.localPosition = p.at; p.bone.localRotation = p.turn; if (p.name == "bolt") Lift(p.bone); if (a <= 0) continue;
                if (p.name == "barrels") p.bone.rotation = Quaternion.AngleAxis(GunMoves.BarrelDrop * a, gun.right) * p.bone.rotation;
                else if (GunMoves.Travel.TryGetValue(p.name, out var way)) p.bone.position += gun.rotation * (way * a);
            }
        }

        /// <summary>猟銃の取っ手を、引く前に銃の前後の軸で起こす。</summary>
        void Lift(Transform bolt)
        {
            float lift = hands.Part("bolt_lift"); if (lift <= 0) return; var grip = gun.Find("grip"); var axis = (grip != null ? grip.position : gun.position) + gun.rotation * GunMoves.BoltAxis;
            var turn = Quaternion.AngleAxis(GunMoves.BoltLift * lift, gun.forward); bolt.SetPositionAndRotation(axis + turn * (bolt.position - axis), turn * bolt.rotation);
        }

        /// <summary>回転式。撃つと弾倉が1発ぶん回る。込める時は、腕の軸で弾倉・弾・棒がいっしょに左へ開き、棒が空の薬きょうを押し出す。</summary>
        void Wheel(ItemStack held)
        {
            float a = hands.Part("cylinder"); Piece arm = null; foreach (var p in pieces) { p.bone.localPosition = p.at; p.bone.localRotation = p.turn; Now[p.name] = a; if (p.name == "crane") arm = p; }
            if (a <= 0) opened = -1; else if (a >= 0.99f && opened < 0) { opened = 0; atOpen = held.Loaded; } else if (opened >= 0) opened += Time.deltaTime;
            float push = opened < 0 ? 0 : Mathf.Sin(Mathf.PI * Mathf.Clamp01(opened / PushTime)), spin = a > 0 ? 0 : -Step * (1 - Mathf.SmoothStep(0, 1, since / StepTime));
            bool full = held.Loaded > 0 && (opened < PushTime * 0.5f || held.Loaded > atOpen); var swing = Quaternion.AngleAxis(GunMoves.CylinderSwing * a, gun.forward);
            foreach (var p in pieces)
            {
                if (p.name == "rounds") p.bone.gameObject.SetActive(full); if (p.name is "cylinder" or "rounds") p.bone.rotation = Quaternion.AngleAxis(spin, gun.forward) * p.bone.rotation;
                if (p.name == "ejector") p.bone.position -= gun.forward * (Push * push);
                if (arm != null && a > 0 && (p.name is "crane" or "cylinder" or "rounds" or "ejector")) { var pivot = arm.bone.position; p.bone.SetPositionAndRotation(pivot + swing * (p.bone.position - pivot), swing * p.bone.rotation); }
            }
        }
    }
}
