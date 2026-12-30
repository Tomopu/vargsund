using UnityEngine;
using Vargsund.App;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>
    /// コントローラーで品物を持って動かす。置けるかどうかの判定と置く処理は、指で動かす時と同じ物を使う。
    /// 列は 0 身に着ける所、1 持ち物のマス、2 足もと。
    /// </summary>
    public sealed partial class PackScreen
    {
        bool carry; int carryCol, carryGrid, carryX, carryY, carrySlot;
        public bool Carrying => carry;
        public (int col, int grid, int x, int y) CarryAt => (carryCol, carryGrid, carryX, carryY);
        int HeldW => heldTurned ? held.Item.Type.H : held.Item.Type.W;
        int HeldH => heldTurned ? held.Item.Type.W : held.Item.Type.H;

        void Lift(Spot s)
        {
            if (s?.Item == null || s.Kind != Kind.Item && s.Kind != Kind.Near && s.Kind != Kind.Slot) return;
            under = s; Pick(); carry = true; carryGrid = grids.FindIndex(g => g.Holds); carryX = carryY = 0; carryCol = 1;
            if (s.Kind == Kind.Item) { for (int i = 0; i < grids.Count; i++) if (grids[i].Box == s.Item.In) carryGrid = i; carryX = s.Item.X; carryY = s.Item.Y; }
            else if (s.Kind == Kind.Far) { carryGrid = grids.FindIndex(g => g.Far); carryX = s.Item.X; carryY = s.Item.Y; }
            else for (int i = 0; i < grids.Count; i++)      // 周囲の物と着けている物は、最初に空いている所から
            {
                if (grids[i].Box is not Container box) continue; bool found = false;
                for (int y = 0; y < grids[i].H && !found; y++) for (int x = 0; x < grids[i].W && !found; x++) if (Pack.Fits(s.Item.Type, box, x, y, heldTurned)) { found = true; carryGrid = i; carryX = x; carryY = y; }
                if (found) break;
            }
            Settle();
        }

        /// <summary>今の場所を画面の位置に直し、見えなければ列を送る。</summary>
        void Settle()
        {
            if (carryCol == 0) { var slots = Fitting(); if (slots.Count == 0) { carryCol = 1; } else { carrySlot = (carrySlot % slots.Count + slots.Count) % slots.Count; at = slots[carrySlot].R.center; figure.Face(slots[carrySlot].Slot is Slot.Bag or Slot.Back); } }
            if (carryCol == 2) at = cols[2].View.center;
            if (carryCol == 1)
            {
                if (carryGrid < 0) return; var g = grids[carryGrid]; carryX = Mathf.Clamp(carryX, 0, Mathf.Max(0, g.W - HeldW)); carryY = Mathf.Clamp(carryY, 0, Mathf.Max(0, g.H - HeldH)); var k = cols[g.Col]; target = -1; k.Speed = 0;
                float a = g.R.y + carryY * c, b = a + HeldH * c; if (k.Scroll > a - 48) k.To(a - 48); else if (k.Scroll < b + 12 - k.View.height) k.To(b + 12 - k.View.height); Slide(k);
                at = new Vector2(k.View.x + (carryX + HeldW / 2f) * c, k.View.y - k.Scroll + a + HeldH * c / 2f);
            }
            Aim(); dirty = true;
        }

        System.Collections.Generic.List<Spot> Fitting() => Spots.FindAll(s => s.Kind == Kind.Slot && Inventory.Suits(held.Item.Type, s.Slot));

        void Step(Vector2 way)
        {
            if (carryCol == 0) { if (way.x > 0) carryCol = 1; else if (way.y != 0) carrySlot += (int)way.y; }
            else if (carryCol == 2) { if (way.x < 0) carryCol = 1; }
            else if (way.x != 0)
            {
                int x = carryX + (int)way.x; var now = grids[carryGrid]; int far = grids.FindIndex(g => g.Far);
                if (now.Far && x < 0) { carryGrid = grids.FindIndex(g => g.Box != null); carryX = 99; carryY = Mathf.Min(carryY, grids[carryGrid].H - 1); }
                else if (now.Far) carryX = x; else if (far >= 0 && x > now.W - HeldW) { carryGrid = far; carryX = 0; }
                else if (x < 0) { if (Fitting().Count > 0) carryCol = 0; } else if (x > grids[carryGrid].W - HeldW) { if (held.Kind != Kind.Near) carryCol = 2; } else carryX = x;
            }
            else
            {
                int y = carryY + (int)way.y; if (y >= 0 && y <= grids[carryGrid].H - HeldH) carryY = y; else Box((int)way.y, way.y < 0);
            }
            Settle();
        }

        /// <summary>隣の入れ物へ。上へ抜けた時は、その入れ物の下の端から入る。</summary>
        void Box(int way, bool bottom)
        { for (int i = carryGrid + way; i >= 0 && i < grids.Count; i += way) if (grids[i].Holds) { carryGrid = i; carryY = bottom ? 99 : 0; return; } }

        void Carry(PadButton? button, Act hit, Act move, float dt)
        {
            if ((hit & Act.Back) != 0) { Forget(); dirty = true; return; }
            if (button is PadButton.LeftShoulder or PadButton.RightShoulder) { carryCol = 1; Box(button == PadButton.RightShoulder ? 1 : -1, false); Settle(); return; }
            if (button == PadButton.West) { if (held.Item.Type.W != held.Item.Type.H) { heldTurned = !heldTurned; Settle(); } return; }
            if ((hit & Act.Confirm) != 0)
            {
                if (!goalOk) { Say("pack.nofit"); return; }
                var h = held; bool down = goalDrop, turned = heldTurned; var g = goal; int x = goalX, y = goalY; var slot = goalSlot; Forget(); dirty = true; Land(h, g, x, y, turned, slot, down); return;
            }
            if (move == Act.None) return; bool now = (hit & move) != 0; if (now) repeat = 0.3f; else if ((repeat -= dt) <= 0) { now = true; repeat = 0.09f; }
            if (now) { Clear(); Step((move & Act.Up) != 0 ? Vector2.down : (move & Act.Down) != 0 ? Vector2.up : (move & Act.Left) != 0 ? Vector2.left : Vector2.right); }
        }
    }
}
