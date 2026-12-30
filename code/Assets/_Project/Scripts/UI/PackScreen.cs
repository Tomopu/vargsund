using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Vargsund.App;
using Vargsund.Core;

namespace Vargsund.UI
{
    /// <summary>
    /// 持ち物。左に今の格好、中央に持ち物、右に周囲を同時に出す。中央と右は別々に送る。
    /// 動かす・着る・拾うは Inventory と LootField に任せ、断られたら何も変えずに理由だけを出す。世界は止めない。
    /// このファイルは組み立てと指の動き。見た目は PackScreen.Draw.cs。
    /// </summary>
    public sealed partial class PackScreen : MonoBehaviour
    {
        public enum Kind { Slot, Item, Near, Far, Header, Button, Close }
        /// <summary>選べる所。位置はページの左上から下向きの pt。列の中の物は、送る前の位置を持つ。</summary>
        public sealed class Spot { public Kind Kind; public int Col; public Rect R; public Slot Slot; public ItemStack Item; public NearbyItem Near; public string Fold; public Action Do; public bool On = true; }

        sealed class Column
        {
            public int Index; public Rect View; public RectTransform Port, Content; public UiPool Pool; public Image Bar; public float Scroll, Speed, Total;
            public float Most => Mathf.Max(0, Total - View.height);
            public void To(float v) => Scroll = Mathf.Clamp(v, 0, Most);
        }
        struct Grid { public int Col; public bool Far; public Container? Box; public bool Holds => Far || Box != null; public Rect R; public int W, H; }

        public bool IsOpen { get; private set; }
        /// <summary>今見ている物入れ。無ければ null で、右の列は周囲になる。</summary>
        public Stash Stash { get; private set; }
        string stashName; bool narrow; float farW;
        public Canvas Canvas { get; private set; }
        public readonly List<Spot> Spots = new List<Spot>();
        public readonly UiPointer Pointer = new UiPointer();
        public Spot Chosen { get; private set; }
        public UiScreen Screen { get; private set; }
        public Vector2 PageOrigin { get; private set; }     // ページの左上（画面の pt、左下が原点）
        public float ScrollOf(int col) => cols[col].Scroll;
        public string Message { get; private set; }
        public bool Dragging => held != null;

        static readonly HashSet<string> folded = new HashSet<string>();
        Hud hud; WorldRun run; PackFigure figure; RawImage person; RectTransform page; int openedAt; UiPool frame, wear, foot, air;
        readonly Column[] cols = { null, new Column { Index = 1 }, new Column { Index = 2 } };
        readonly List<Grid> grids = new List<Grid>(); readonly List<ItemStack> spill = new List<ItemStack>();
        readonly List<NearbyItem> near = new List<NearbyItem>(), nearBefore = new List<NearbyItem>(); readonly List<PackModel.Laid> laid = new List<PackModel.Laid>();
        bool built, posing, dirty, padMode, small, tablet; float lookAgain, messageLeft, repeat, target = -1; int seenNumbers;
        float c, gap, leftW, colW, W, H, headH, footH, footY, listY, listH;

        int finger = -1; Vector2 from, at, last; float heldFor, edgeFor; Column scrolling; bool turning, tapped; Spot under, held; bool heldTurned;
        Grid? goal; int goalX, goalY; bool goalOk, goalDrop; Slot goalSlot;

        public static PackScreen Attach(Hud hud)
        {
            var o = new GameObject("Pack", typeof(RectTransform)) { layer = 5 }; var s = o.AddComponent<PackScreen>(); s.hud = hud; s.run = hud.Run;
            s.Canvas = o.AddComponent<Canvas>(); s.Canvas.renderMode = RenderMode.ScreenSpaceOverlay; s.Canvas.sortingOrder = 20; s.Canvas.enabled = false;
            return s;
        }

        /// <summary>物入れを開く。「今の格好」の列を狭め、右の列を物入れの中身にする。閉じた時に保存する。</summary>
        public void OpenStash(Stash s, string name = null) { if (IsOpen || s == null || run.Game.Life == null) return; Stash = s; stashName = name; built = false; Open(); }

        void OnDestroy() => figure?.Destroy();
        Inventory Pack => run.Game.Life.Pack;
        static string T(string key) => UiWords.Get(key);

        public void Open()
        {
            if (IsOpen || run.Game.Life == null) return; hud.Click(true);
            IsOpen = true; Canvas.enabled = true; dirty = true; Chosen = null; Clear(); padMode = (hud.ForcedDevice ?? run.ActiveDevice) == Device.Gamepad;
            openedAt = Time.frameCount; hud.Hold(); for (int k = 1; k <= 2; k++) cols[k].Scroll = cols[k].Speed = 0; target = -1; near.Clear(); run.Loot.Nearby(near); Forget(); Sound(true);
            var s = hud.ForcedScreen ?? UiScreen.Now; if (!built || !s.Same(Screen)) Build(s); Pose(); Draw(); Air(); figure.Tick(0);      // 前に開いた時の中身を1フレームも見せない
        }

        /// <summary>開く前に1度組み立てて描いておく。音は鳴らさず、操作も止めない。描き終えたら Rest で隠す。</summary>
        public void Prepare()
        {
            if (IsOpen || run.Game.Life == null) return; Canvas.enabled = true; var s = hud.ForcedScreen ?? UiScreen.Now; if (!built || !s.Same(Screen)) Build(s);
            Pose(); near.Clear(); run.Loot.Nearby(near); Draw(); Air(); figure.Tick(0); Spots.Clear(); dirty = true;
        }
        public void Rest() { if (IsOpen) return; Canvas.enabled = false; posing = false; figure?.Close(); }

        public void Close()
        {
            if (!IsOpen) return;
            hud.Click(false); IsOpen = false; posing = false; Canvas.enabled = false; hud.Hold(); Forget(); figure?.Close(); Sound(false);
            if (Stash != null) { Stash = null; stashName = null; built = false; if (run.Game.Life != null) run.Game.Save(); }
        }

        /// <summary>鞄を持っている時だけ、開け閉めの音がする。追われている時は急いで開ける。</summary>
        void Sound(bool open)
        {
            if (run.Sound == null || run.Game.Life?.Pack.Bag == null) return;
            bool hurry = false; foreach (var i in run.Game.Infected) if (i.Mind.State == InfectedState.Chase || i.Mind.State == InfectedState.Attack) hurry = true;
            run.Sound.Board.Play("zip_bag_" + (open ? "open_" : "close_") + (hurry ? "fast" : "slow"), run.Game.Player.transform.position + Vector3.up * 1.2f, 5);
        }

        /// <summary>文字の大きさが変わった時に、組み直させる。</summary>
        public void Rebuild() => built = false;
        void Forget() { carry = false; finger = -1; held = under = null; scrolling = null; turning = false; goal = null; goalSlot = Slot.None; goalDrop = goalOk = false; edgeFor = 0; }
        void LateUpdate() => Refresh(Mathf.Min(Time.unscaledDeltaTime, 0.05f));

        public void Refresh(float dt)
        {
            if (!IsOpen) return;
            if (run.Game.Life == null) { Close(); return; } if (hud.Examine.Busy) { finger = -1; return; }      // 手に取って見ている間は、下の持ち物は動かさない
            var s = hud.ForcedScreen ?? UiScreen.Now; if (!built || !s.Same(Screen)) Build(s); if (!posing) Pose();
            if (messageLeft > 0 && (messageLeft -= dt) <= 0) { Clear(); dirty = true; }
            lookAgain -= dt; if (lookAgain <= 0) { lookAgain = 0.4f; Look(); }
            if (dirty) Draw();
            Fingers(dt); if (!IsOpen) return;
            PadInput(dt); if (!IsOpen) return;
            Glide(dt); if (dirty) Draw(); Air();
            bool posed = figure.Posed; figure.Tick(dt); if (figure.Posed != posed) dirty = true;
        }

        /// <summary>周囲や体の値が、見た目に出る分だけ変わった時に並べ直す。</summary>
        void Look()
        {
            nearBefore.Clear(); nearBefore.AddRange(near); run.Loot.Nearby(near);
            bool same = near.Count == nearBefore.Count; for (int i = 0; same && i < near.Count; i++) same = near[i].Item == nearBefore[i].Item;
            var b = run.Game.Life.Body; int n = 17;
            void Mix(float v) => n = unchecked(n * 101 + Mathf.RoundToInt(v));
            Mix(b.Health); Mix(b.Water); Mix(b.Food); Mix(b.Temperature * 5); Mix(b.Wetness * 50); Mix(run.Game.Using.Busy ? 1 : 0);
            foreach (var i in Pack.Items) { Mix(i.Count); Mix(i.Loaded); } if (Stash != null) foreach (var i in Stash.Items) { Mix(i.Count); Mix(i.X); Mix(i.Y); }
            if (same && n == seenNumbers) return; seenNumbers = n; dirty = true;
        }

        void Build(UiScreen s)
        {
            Screen = s; built = true; dirty = true; Canvas.scaleFactor = s.PixelsPerPoint; Forget();
            if (page != null) { page.gameObject.SetActive(false); Destroy(page.gameObject); }
            float k = s.PixelsPerPoint; Vector2 all = s.Pixels / k, safe = s.SafePoints; float sl = s.Safe.x / k, sb = s.Safe.y / k, st = all.y - sb - safe.y;
            tablet = s.Tablet; small = !tablet && safe.x < 700;
            float e = s.Edge, L = sl + e, top = st + e;      // 余白の決まりは UiScreen
            W = s.Room.width; H = s.Room.height; PageOrigin = new Vector2(L, all.y - top);
            c = tablet ? (W > 1250 ? 78 : W > 1100 ? 66 : 60) : 44; gap = tablet ? (W > 1250 ? 56 : 32) : small ? 18 : 28; colW = 4 * c; farW = Stash != null ? Stash.W * c : colW; leftW = W - colW - farW - 2 * gap - 10; narrow = leftW < 180;      // 右の 10 は送りの印の幅
            headH = tablet ? 48 : 44; footH = tablet ? 116 : 44; footY = H - footH; listY = headH; listH = footY - listY - (tablet ? 24 : 4);

            page = UiKit.Box("Page", transform).Pivot(0, 1).At(L, all.y - top, W, H);
            var veil = UiKit.Box("Veil", page).gameObject.AddComponent<Image>(); veil.raycastTarget = false; veil.color = Tone.Veil; Place(veil.rectTransform, new Rect(-L, -top, all.x, all.y));
            person = UiKit.Box("Person", page).gameObject.AddComponent<RawImage>(); person.raycastTarget = false; person.enabled = !narrow;
            frame = new UiPool(Part("Frame")); wear = new UiPool(Part("Wear"));
            for (int n = 1; n <= 2; n++)
            {
                var col = cols[n]; col.View = new Rect(leftW + gap + (n - 1) * (colW + gap), listY, n == 2 ? farW : colW, listH);
                col.Port = UiKit.Box("Column" + n, page); Place(col.Port, col.View); col.Port.Split();
                var mask = col.Port.gameObject.AddComponent<RectMask2D>(); mask.softness = new Vector2Int(0, Mathf.RoundToInt(10 * k)); mask.padding = new Vector4(-5, 0, -5, 0);
                col.Content = UiKit.Box("Content", col.Port); Place(col.Content, new Rect(0, 0, 0, 0)); col.Pool = new UiPool(col.Content);
                col.Bar = UiKit.Box("Bar", page).gameObject.AddComponent<Image>(); col.Bar.raycastTarget = false; col.Bar.color = Tone.Light(0.5f);
            }
            foot = new UiPool(Part("Foot")); air = new UiPool(Part("Air"));
            posing = false;
        }

        /// <summary>今の格好の人物を写し取る。閉じている間は持たない。</summary>
        void Pose()
        {
            posing = true; float k = Screen.PixelsPerPoint; if (figure == null) figure = new PackFigure(run);
            figure.Open(Mathf.Clamp(Mathf.RoundToInt((listH - 36) * 1.06f * k), 256, 1536)); person.texture = figure.Picture;
        }

        RectTransform Part(string n) { var r = UiKit.Box(n, page); Place(r, new Rect(0, 0, W, H)); r.Split(); return r; }
        static void Place(RectTransform r, Rect a) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(a.x, -a.y); r.sizeDelta = a.size; }

        // ---- できること。どれも、断られたら何も変えない

        void Say(string key) { Message = T(key); messageLeft = 4; dirty = true; }
        void Clear() { Message = null; messageLeft = 0; spill.Clear(); }
        void Changed() { dirty = true; near.Clear(); run.Loot.Nearby(near); figure.Stale(); }

        /// <summary>火を起こす、浄水剤を入れる など。できない時は、足りない物を言う。</summary>
        void ActOn(ItemStack i, ItemAction a)
        {
            Clear(); if (a.Enabled) { Close(); a.Do(); return; }
            Say(run.Doing.Busy ? "pack.cannot_use" : a.Key == "act.purify" ? "tell.no_tablet" : a.Key == "act.fire" ? Pack.CountOf("matches") == 0 ? "tell.no_matches" : "tell.too_wet" : "pack.cannot_use");
        }
        /// <summary>作る画面へ。選んでいた品物があれば、それを使う物から見せる。</summary>
        void ToCraft() { string id = Chosen?.Item?.Id; Close(); hud.Craft.Show(id); }
        void UseIt(ItemStack i) { Clear(); if (run.Game.Use(i)) Close(); else Say("pack.cannot_use"); }
        void DropIt(ItemStack i)
        {
            Clear(); var k = Pack.SlotOf(i);
            if (run.Loot.Drop(i)) { Chosen = null; Changed(); return; }
            PackModel.Overflow(Pack, k, null, spill); spill.Remove(i); Say("pack.stuck");
        }
        void TakeIt(NearbyItem n) { Clear(); if (!run.Loot.Take(n)) { Say("pack.full"); return; } if (n.Item.Count > 0) Say("pack.some_left"); Changed(); }
        bool TakeOffIt(Slot k)
        {
            Clear(); if (Pack[k] == null) return false;
            if (Pack.TakeOff(k)) { Changed(); return true; }
            PackModel.Overflow(Pack, k, null, spill); Say("pack.stuck"); return false;
        }
        void PutOn(Spot s) { var t = s.Item.Type; PutOn(s, t.Wears != Slot.None ? t.Wears : Slot.Hand); }
        void PutOn(Spot s, Slot k)
        {
            Clear(); bool ok = s.Kind == Kind.Near ? run.Loot.Wear(s.Near, k) : s.Kind == Kind.Far ? Stash.Wear(Pack, s.Item, k) : Pack.Equip(s.Item, k);
            if (!ok) { PackModel.Overflow(Pack, k, s.Item, spill); Say("pack.no_room"); return; }
            if (s.Kind != Kind.Near) run.Sound?.OnWorn(s.Item);      // 周囲の物を着た時は LootField が知らせる
            Chosen = new Spot { Kind = Kind.Slot, Slot = k, Item = s.Item }; Changed();
        }
        bool InStash(ItemStack i) => Stash != null && Stash.Items.Contains(i);
        bool CanTurn(ItemStack i) => InStash(i) ? Stash.Fits(i.Type, i.X, i.Y, !i.Turned, i) : Pack.Fits(i.Type, i.In, i.X, i.Y, !i.Turned, i);
        void TurnInPlace(ItemStack i) { Clear(); if (!CanTurn(i) || !(InStash(i) ? Stash.Move(i, i.X, i.Y, !i.Turned) : Pack.Move(i, i.In, i.X, i.Y, !i.Turned))) Say("pack.nofit"); dirty = true; }
        /// <summary>しまう。全部入らなければ、何も動かさない。</summary>
        void StoreIt(Spot s) { Clear(); var k = s.Kind == Kind.Slot ? s.Slot : Slot.None; if (Stash.Store(Pack, s.Item)) { Chosen = null; Sounds(s.Item); Changed(); return; } if (k != Slot.None) { PackModel.Overflow(Pack, k, null, spill); spill.Remove(s.Item); } Say(spill.Count > 0 ? "pack.stuck" : "stash.full"); }
        void FetchIt(ItemStack i) { Clear(); if (Stash.Take(Pack, i)) { Chosen = null; Sounds(i); Changed(); } else Say("pack.full"); }
        void Sounds(ItemStack i) => run.Sound?.Board.Play(i.Id.EndsWith("_can") ? "obj_can_pick" : "obj_pickup", run.Game.Player.transform.position + Vector3.up * 1.2f, 5);
        void TurnHeld() { heldTurned = !heldTurned; Aim(); dirty = true; }

        public void Choose(Spot s)
        {
            if (s == null) { Chosen = null; Clear(); dirty = true; return; }
            if (s.Do != null) { if (s.On) s.Do(); return; }
            Clear(); Chosen = s; dirty = true;
            if (s.Kind != Kind.Slot) return;
            figure.Face(s.Slot == Slot.Bag || s.Slot == Slot.Back);
            if (s.Item == null || s.Item.Type.RoomW == 0) return;
            // 中央の列を、その服の中身まで動かす
            string box = s.Slot.ToString(); folded.Remove(box); Draw();
            var h = Spots.Find(k => k.Kind == Kind.Header && k.Fold == box); if (h != null) target = Mathf.Clamp(h.R.y - 8, 0, cols[1].Most);
        }

        // ---- 指

        Vector2 Page(Vector2 pixel) { Vector2 p = pixel / Screen.PixelsPerPoint; return new Vector2(p.x - PageOrigin.x, PageOrigin.y - p.y); }
        Column Over(Vector2 p) { for (int k = 1; k <= 2; k++) if (p.x >= cols[k].View.x - gap / 2 && p.x <= cols[k].View.xMax + gap / 2 && p.y >= listY && p.y <= listY + listH) return cols[k]; return null; }
        static bool Listed(Spot s) => s.Kind == Kind.Item || s.Kind == Kind.Near || s.Kind == Kind.Far || s.Kind == Kind.Header;
        /// <summary>選べる所の、今見えている位置（ページの pt）。</summary>
        public Rect Seen(Spot s) { if (!Listed(s)) return s.R; var k = cols[s.Col]; return new Rect(s.R.x + k.View.x, s.R.y + k.View.y - k.Scroll, s.R.width, s.R.height); }

        Spot Find(Vector2 p)
        {
            foreach (var s in Spots) if (Seen(s).Contains(p) && (!Listed(s) || p.y >= listY && p.y <= listY + listH)) return s;
            return null;
        }

        void Fingers(float dt)
        {
            var all = Pointer.Read(); bool alive = false;
            foreach (var f in all)
            {
                if (padMode && f.Began) { padMode = false; if (carry) Forget(); Draw(); }
                if (finger < 0 && f.Began)
                {
                    finger = f.Id; from = at = last = Page(f.At); heldFor = 0; tapped = true; alive = true; under = Find(from); turning = under == null && from.x < leftW && from.y > listY && from.y < listY + listH;
                    var k = Over(from); if (k != null) { k.Speed = 0; if (k.Index == 1) target = -1; }
                    continue;
                }
                if (f.Id != finger) { if (f.Began && held != null && Find(Page(f.At))?.Kind == Kind.Button) TurnHeld(); continue; }
                alive = true; at = Page(f.At); if (f.Ended) { if (held != null) Aim(); Lift(); return; }      // 離した位置で決め直す
            }
            if (finger < 0) return; if (!alive) { Lift(); return; }
            heldFor += dt; Vector2 d = at - from, step = at - last; last = at;
            if (held != null) { EdgeScroll(dt); Aim(); return; }
            if (scrolling != null) { scrolling.To(scrolling.Scroll - step.y); scrolling.Speed = Mathf.Lerp(scrolling.Speed, -step.y / Mathf.Max(dt, 0.001f), 0.5f); Slide(scrolling); return; }
            if (turning) { if (Mathf.Abs(d.x) > 4) tapped = false; if (!tapped && step.x != 0) { figure.Turn(-step.x * 0.5f); dirty = true; } return; }
            // 0.2秒の長押しか横への動きで持ち上げ、縦への動きなら列を送る
            bool thing = under?.Item != null, slot = under?.Kind == Kind.Slot, side = Mathf.Abs(d.x) >= Mathf.Abs(d.y);
            if (thing && (heldFor > 0.2f && d.magnitude < 8 || d.magnitude > 8 && (side || slot))) { Pick(); return; }
            if (d.magnitude <= 8) return;
            tapped = false; var over = Over(from); if (over != null && !side) { scrolling = over; over.To(over.Scroll - d.y); Slide(over); }
        }

        void Pick()
        {
            held = under; Clear(); Chosen = held; edgeFor = 0; dirty = true;
            heldTurned = held.Kind is Kind.Item or Kind.Far ? held.Item.Turned : held.Kind == Kind.Near && held.Item.Type.W > 4;
            Aim();
        }

        void Lift()
        {
            var h = held; bool tap = tapped && h == null && scrolling == null && (at - from).magnitude < 12, ok = goalOk, down = goalDrop, turned = heldTurned; var u = under; var g = goal; int gx = goalX, gy = goalY; var slot = goalSlot;
            Forget(); dirty = true;
            if (h != null) { if (ok) Land(h, g, gx, gy, turned, slot, down); return; }
            if (tap) Choose(u);
        }

        void Land(Spot h, Grid? g, int x, int y, bool turned, Slot slot, bool down)
        {
            if (slot != Slot.None) { if (Pack[slot] != h.Item) PutOn(h, slot); return; }
            if (down) { DropIt(h.Item); return; }
            if (g is Grid f && f.Far)
            {
                if (h.Kind == Kind.Far) Stash.Move(h.Item, x, y, turned); else { var from = h.Kind == Kind.Slot ? h.Slot : Slot.None; if (Stash.Store(Pack, h.Item, x, y, turned)) { Sounds(h.Item); Changed(); } else { if (from != Slot.None) { PackModel.Overflow(Pack, from, null, spill); spill.Remove(h.Item); } Say("pack.stuck"); } }
                return;
            }
            if (g?.Box == null) return; var box = g.Value.Box.Value; if (h.Kind == Kind.Far) { if (Stash.Take(Pack, h.Item, box, x, y, turned)) { Sounds(h.Item); Changed(); } else Say("pack.nofit"); return; }
            if (h.Kind == Kind.Item) Pack.Move(h.Item, box, x, y, turned);
            else if (h.Kind == Kind.Near) { if (run.Loot.Take(h.Near, box, x, y, turned)) Changed(); else Say("pack.nofit"); }
            else if (TakeOffIt(h.Slot)) Pack.Move(h.Item, box, x, y, turned);      // 着けている物：脱いでから、できれば選んだマスへ寄せる
        }

        /// <summary>指の下の置き先を決める。落とす場所は、絵ではなく指の位置で決める。</summary>
        void Aim()
        {
            var before = (goalSlot, goalOk, goalDrop, goalX, goalY, goal?.Box); goal = null; goalSlot = Slot.None; goalDrop = goalOk = false; var i = held.Item; var t = i.Type;
            foreach (var s in Spots) if (s.Kind == Kind.Slot && s.R.Contains(at) && Inventory.Suits(t, s.Slot)) { goalSlot = s.Slot; goalOk = true; }
            var k = goalSlot == Slot.None ? Over(at) : null;
            if (k?.Index == 2 && Stash == null) goalDrop = goalOk = held.Kind != Kind.Near;
            else if (k != null)
            {
                var p = new Vector2(at.x - k.View.x, at.y - k.View.y + k.Scroll);
                foreach (var g in grids)
                {
                    if (g.Col != k.Index || !g.Holds || !g.R.Contains(p)) continue; int w = heldTurned ? t.H : t.W, h = heldTurned ? t.W : t.H;
                    goal = g; goalX = Mathf.Clamp(Mathf.FloorToInt(p.x / c - w / 2f + 0.5f), 0, Mathf.Max(0, g.W - w)); goalY = Mathf.Clamp(Mathf.FloorToInt((p.y - g.R.y) / c - h / 2f + 0.5f), 0, Mathf.Max(0, g.H - h));
                    if (g.Far || held.Kind == Kind.Far) { goalOk = !g.Far ? Stash.Takes(Pack, i, g.Box.Value, goalX, goalY, heldTurned) : Stash.Takes(i, goalX, goalY, heldTurned) || held.Kind == Kind.Far && Stash.At(goalX, goalY) is ItemStack pile && pile != i && Stash.Same(pile, i) && pile.Count < t.Stack; break; }
                    var box = g.Box.Value; var there = Pack.At(box, goalX, goalY); bool stack = there != null && there != i && there.Id == i.Id && there.Spoiled == i.Spoiled && there.Untreated == i.Untreated && there.Count < t.Stack;
                    goalOk = stack || Pack.Fits(t, box, goalX, goalY, heldTurned, held.Kind == Kind.Item ? i : null); break;
                }
            }
            if (before != (goalSlot, goalOk, goalDrop, goalX, goalY, goal?.Box)) dirty = true;
        }

        void EdgeScroll(float dt)
        {
            var k = Over(at); int way = k == null ? 0 : at.y - listY < 56 ? -1 : listY + listH - at.y < 56 ? 1 : 0;
            if (way == 0 || way < 0 && k.Scroll <= 0 || way > 0 && k.Scroll >= k.Most) { edgeFor = 0; return; }
            edgeFor += dt; if (edgeFor < 0.25f) return;
            k.To(k.Scroll + way * Mathf.Lerp(200, 520, (edgeFor - 0.25f) / 0.8f) * dt); Slide(k);
        }

        void Glide(float dt)
        {
            if (target >= 0) { var k = cols[1]; k.Scroll = Mathf.Lerp(k.Scroll, target, 1 - Mathf.Exp(-14 * dt)); if (Mathf.Abs(k.Scroll - target) < 0.5f) { k.Scroll = target; target = -1; } Slide(k); }
            for (int n = 1; n <= 2; n++)
            {
                var k = cols[n]; if (k == scrolling) continue; if (Mathf.Abs(k.Speed) < 5) { k.Speed = 0; continue; }
                k.To(k.Scroll + k.Speed * dt); k.Speed *= Mathf.Exp(-4.5f * dt); Slide(k);
            }
        }

        // ---- コントローラー

        ControlFrame? forcedPad;
        /// <summary>試験用。コントローラーの1フレーム分を渡す。</summary>
        public void Press(Act held, Act pressed) => forcedPad = new ControlFrame { Held = held, Pressed = pressed };
        /// <summary>左と上のボタンは位置で決まる。割り当てを変えていても同じ場所で効く。</summary>

        void PadInput(float dt)
        {
            var button = forcedPad is ControlFrame z ? Hud.ButtonOf(z.Pressed) : hud.PadPressed(openedAt); var f = forcedPad ?? hud.PadFrame(openedAt); forcedPad = null; const Act ways = Act.Up | Act.Down | Act.Left | Act.Right;
            var move = f.Held & ways; var hit = f.Pressed; float spin = f.LookX;
            if (hit == Act.None && button == null && move == Act.None && Mathf.Abs(spin) < 0.2f) { repeat = 0; return; }
            if (!padMode) { padMode = true; Forget(); Draw(); return; }
            if (carry) { Carry(button, hit, move, dt); return; }
            if ((hit & Act.Back) != 0) { Close(); return; }
            if (Mathf.Abs(spin) > 0.1f) { figure.Turn(-spin); dirty = true; }
            if (button == PadButton.LeftTrigger && Stash == null) { Close(); hud.Body.Open(); return; }
            if (button == PadButton.LeftStick && Stash == null && hud.Bench != null) { ToCraft(); return; }
            if (button is PadButton.LeftShoulder or PadButton.RightShoulder) { Focus(Nearest(Mathf.Clamp((Chosen?.Col ?? 1) + (button == PadButton.RightShoulder ? 1 : -1), 0, 2))); return; }
            if (move != Act.None)
            {
                bool now = (hit & move) != 0; if (now) repeat = 0.35f; else if ((repeat -= dt) <= 0) { now = true; repeat = 0.11f; }
                if (now) Focus(Toward((move & Act.Up) != 0 ? Vector2.down : (move & Act.Down) != 0 ? Vector2.up : (move & Act.Left) != 0 ? Vector2.left : Vector2.right));
                return;
            }
            var s = Chosen; if (s == null) return; var t = s.Item?.Type;
            if ((hit & Act.Confirm) != 0)
            {
                if (s.Do != null) { Choose(s); return; } if (t == null) return;
                if (s.Kind == Kind.Near) TakeIt(s.Near); else if (s.Kind == Kind.Far) FetchIt(s.Item); else if (Stash != null && s.Kind == Kind.Item) StoreIt(s); else if (s.Kind == Kind.Slot) TakeOffIt(s.Slot); else if (Wearable(t)) PutOn(s); else if (UseWord(t) == null && run.Actions(s.Item) is { Count: > 0 } own) ActOn(s.Item, own[0]); else UseIt(s.Item);
            }
            else if (t == null) return;
            else if (button == PadButton.RightStick) hud.Examine.Show(t.Id);
            else if (button == PadButton.West) Lift(s);
            else if (button == PadButton.RightTrigger) { if (s.Kind is Kind.Near or Kind.Far && Wearable(t)) PutOn(s); else if (Stash != null) { if (s.Kind == Kind.Slot) StoreIt(s); } else if (s.Kind == Kind.Item && UseWord(t) != null && run.Actions(s.Item) is { Count: > 0 } more) ActOn(s.Item, more[0]); }
            else if (button == PadButton.North && s.Kind != Kind.Near && Stash == null) DropIt(s.Item);
        }

        void Focus(Spot s)
        {
            if (s == null) return; Clear(); Chosen = s; dirty = true;
            if (s.Kind == Kind.Slot) figure.Face(s.Slot == Slot.Bag || s.Slot == Slot.Back); Reveal(s);
        }

        /// <summary>隠れている所なら、見える所まで列を送る。</summary>
        public void Reveal(Spot s)
        {
            if (!Listed(s)) return; var k = cols[s.Col]; if (k.Index == 1) target = -1; float a = s.R.y - 8, b = s.R.yMax + 8 - k.View.height; if (k.Scroll > a) k.To(a); else if (k.Scroll < b) k.To(b); Slide(k);
        }

        Spot Nearest(int col)
        {
            Spot best = null; float d = 1e9f; var here = Chosen != null ? Seen(Chosen).center : new Vector2(W, 0);
            foreach (var s in Spots) { if (s.Col != col || s.Kind == Kind.Close || s.Kind == Kind.Header) continue; float n = (Seen(s).center - here).sqrMagnitude; if (n < d) { d = n; best = s; } }
            return best ?? Spots.Find(s => s.Col == col && s.Kind == Kind.Header);
        }

        Spot Toward(Vector2 way)
        {
            if (Chosen == null) return Nearest(1); var a = Seen(Chosen); Spot best = null; float least = 1e9f;
            foreach (var s in Spots)
            {
                if (s == Chosen || s.Kind == Kind.Close || s.Kind == Kind.Button || way.x == 0 && s.Col != Chosen.Col) continue;
                Vector2 d = Seen(s).center - a.center; float along = Vector2.Dot(d, way), off = way.x == 0 ? Mathf.Abs(d.x) : Mathf.Abs(d.y); if (along < 6) continue;
                float n = along + off * 2.2f; if (n < least) { least = n; best = s; }
            }
            return best;
        }
    }
}
