using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Vargsund.App;
using Vargsund.Core;
using Vargsund.Game;

namespace Vargsund.UI
{
    /// <summary>
    /// 探索中の画面。値は WorldRun から読むだけで、遊びの決まりは持たない。
    /// ボタンの位置は TouchLayout から取り、TouchReader と同じ手順で直すので、絵と押せる範囲が一致する。
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        public sealed class Knob
        {
            public TouchPiece Piece; public RectTransform Root; public Image Face, Line, Icon, Ring; public CanvasGroup Group;
            public float Shown = -1; public bool Lit;
        }

        public WorldRun Run { get; private set; }
        public PackScreen Pack { get; private set; }
        public BodyScreen Body { get; private set; }
        public CraftScreen Craft { get; private set; }
        /// <summary>作る仕組み。入れると、持ち物の画面に「作る」が出る。</summary>
        public IWorkbench Bench;
        public RecordScreen Records { get; private set; }
        public MenuScreen Menu { get; private set; }
        public SettingsScreen Settings { get; private set; }
        public LayoutScreen Layout { get; private set; }
        public BindScreen Bind { get; private set; }
        public LetterScreen Letter { get; private set; }
        public SleepScreen Sleep { get; private set; }
        public GuideScreen Guide { get; private set; }
        public MapScreen Map { get; private set; }
        public ExamineScreen Examine { get; private set; }
        public CreditsScreen Credits { get; private set; }
        public Hints Hints { get; private set; }
        /// <summary>初回の案内を出すか。起動から遊ぶ時だけ true。</summary>
        public bool Teaching;
        float fallen = -1;
        public Canvas Canvas { get; private set; }
        public readonly List<Knob> Knobs = new List<Knob>();
        public RectTransform StickRoot { get; private set; }
        public UiScreen Screen { get; private set; }
        /// <summary>試験用。入れると、最後に使った機器を調べずにこれを使う。</summary>
        public Device? ForcedDevice;
        public UiScreen? ForcedScreen;

        ControlSettings settings;
        float findSide;
        RectTransform busy; Image busyItem, busyArc; ItemStack busyShown; int busyStep = -1; string busyKey; Text busyWord; RectTransform busyPlate; Vector2 busyHome;
        RectTransform safe, touchSide, padSide, plate, find, knob;
        VitalGauge vital; SignRow signs;
        Image stamina, dot, weaponPicture, findGlyph, padReloadGlyph, padTreatGlyph;
        RectTransform padPlate, staminaChip; CanvasGroup staminaFade; Image padWeapon, padPrevious, padNext, padRule; Vector2 findHome; bool padCanReload;
        Text rounds, spare, padRounds, padSpare, findName, padReload, padTreat; RectTransform padTreatRoot;
        Device device; bool built; readonly string[] shownOther = { "?", "?" };
        int shownCount = -1, shownRounds = -2, shownSpare = -1, shownStamina = -1; string shownWeapon = "?"; Vector2 shownStick = Vector2.one * 9;

        public static Hud Attach(WorldRun run)
        {
            var h = new GameObject("Hud", typeof(RectTransform)) { layer = 5 }.AddComponent<Hud>();
            h.Run = run; h.Canvas = h.gameObject.AddComponent<Canvas>(); h.Canvas.renderMode = RenderMode.ScreenSpaceOverlay; h.Canvas.pixelPerfect = false; h.Canvas.sortingOrder = 10;
            h.settings = run.Controls ?? ControlSettingsStore.Load(); h.Pack = PackScreen.Attach(h); h.Body = UiPanel.Attach<BodyScreen>(h); h.Craft = UiPanel.Attach<CraftScreen>(h); h.Records = UiPanel.Attach<RecordScreen>(h); h.Menu = UiPanel.Attach<MenuScreen>(h); h.Settings = UiPanel.Attach<SettingsScreen>(h); h.Layout = UiPanel.Attach<LayoutScreen>(h); h.Bind = UiPanel.Attach<BindScreen>(h); h.Letter = UiPanel.Attach<LetterScreen>(h); h.Sleep = UiPanel.Attach<SleepScreen>(h); h.Guide = UiPanel.Attach<GuideScreen>(h); h.Map = UiPanel.Attach<MapScreen>(h); h.Examine = UiPanel.Attach<ExamineScreen>(h); h.Credits = UiPanel.Attach<CreditsScreen>(h); run.Rest.MapOpened += h.Map.Open; h.Hints = new Hints(h); h.Sleep.Canvas.sortingOrder = 15; run.Rest.Opened += h.Letter.Show; run.Rest.Closed += h.Letter.Close; run.Camp.Told += h.Tell; if (run.Sound != null) run.Sound.Heard += h.OnHeard; run.Game.Died += h.OnDied; run.Game.Began += h.OnBegan;
            LanguageChoice.Changed += h.Rebuild;
            return h;
        }

        /// <summary>
        /// 世界の用意ができた直後に、黒い覆いの下で各画面を1度ずつ実際に描く。文字の生成・絵の転送・人物の描き方の準備が
        /// ここで済むので、最初に開く時も待たせない。1フレームに1画面ずつ進め、終わったら覆いを薄くして消す。
        /// </summary>
        public void Warm() => StartCoroutine(Warming());
        /// <summary>アプリの起動。すぐに世界を止めて開始画面を重ね、その裏で準備を済ませる。</summary>
        public void Boot() { UserSettings.Apply(); Teaching = true; warming = true; Menu.ShowStart(); Warm(); }

        System.Collections.IEnumerator Warming()
        {
            warming = true; Hold();
            var top = UiStart.Curtain != null ? UiStart.Curtain : UiStart.Make(); UiStart.Curtain = null; curtain = top; var cover = top.GetComponent<CanvasGroup>();
            var steps = new (string name, System.Action show, System.Action hide)[] { ("持ち物", Pack.Prepare, Pack.Rest), ("体の状態", Body.Prepare, Body.Rest), ("作る", Craft.Prepare, Craft.Rest), ("記録", Records.Prepare, Records.Rest), ("設定", Settings.Prepare, Settings.Rest), ("配置", Layout.Prepare, Layout.Rest), ("割り当て", Bind.Prepare, Bind.Rest), ("手紙", Letter.Prepare, Letter.Rest), ("説明", Guide.Prepare, Guide.Rest), ("地図", Map.Prepare, Map.Rest), ("眠り", Sleep.Prepare, Sleep.Rest), ("一時停止", Menu.Prepare, Menu.Rest), ("探索中", () => { rehearse = true; Refresh(0); }, () => rehearse = false) }; var note = new System.Text.StringBuilder("[UI] 準備"); yield return null;
            if (Run.Sound != null && Run.Sound.Board.Bank != null) foreach (var id in new[] { "zip_bag_open_slow", "zip_bag_open_fast", "zip_bag_close_slow", "zip_bag_close_fast" }) if (Run.Sound.Board.Bank.Get(id) is SoundBank.Sound z) foreach (var clip in z.clips) clip.LoadAudioData();
            foreach (var s in steps)
            {
                float t = Time.realtimeSinceStartup;
                try { s.show(); } catch (System.Exception e) { Debug.LogException(e); }      // 準備に失敗しても、遊べなくはしない
                yield return null; s.hide(); note.Append($" {s.name} {(Time.realtimeSinceStartup - t) * 1000:F0}ms");
            }
            Debug.Log(note.ToString()); warming = false; Hold();
            for (float a = 1; a > 0; a -= Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.9f) { cover.alpha = a * a * (3 - 2 * a); yield return null; }
            Destroy(top); curtain = null;
        }
        GameObject curtain;
        public bool Warmed => !warming && curtain == null;

        void OnDestroy() { if (curtain != null) Destroy(curtain); if (passage != null) Destroy(passage); if (duskPicture != null) Destroy(duskPicture.transform.parent.gameObject); LanguageChoice.Changed -= Rebuild; if (Run != null && Run.Game != null) { Run.Rest.Opened -= Letter.Show; Run.Rest.MapOpened -= Map.Open; Run.Rest.Closed -= Letter.Close; Run.Camp.Told -= Tell; if (Run.Sound != null) Run.Sound.Heard -= OnHeard; Run.Game.Died -= OnDied; Run.Game.Began -= OnBegan; Run.Blocked = false; Run.Game.Paused = false; } foreach (var o in new MonoBehaviour[] { Pack, Body, Records, Menu, Settings, Layout, Bind, Letter, Sleep, Guide, Map, Examine, Credits }) if (o != null) Destroy(o.gameObject); }

        public bool Covered => Pack.IsOpen || Body.IsOpen || Craft.IsOpen || Records.IsOpen || Letter.IsOpen || Map.IsOpen || InMenu;
        /// <summary>開始画面・一時停止と、そこから開いた画面。この間だけ、体・時計・感染者を止める。</summary>
        public bool InMenu => Menu.IsOpen || Settings.IsOpen || Layout.IsOpen || Bind.IsOpen || Guide.IsOpen || Credits.IsOpen || Records.IsOpen && Records.Then != null || Letter.IsOpen && Letter.Then != null;
        /// <summary>画面が1つでも開いている間は、歩く・撃つを世界へ渡さない。</summary>
        public void Hold() { Run.Blocked = Covered || warming || passing || Sleep.IsOpen && Run.Rest.Asleep; Run.Game.Paused = InMenu || warming || passing; }
        bool warming, rehearse, slept;
        /// <summary>画面の中のコントローラーの操作。開いた瞬間の押しと、指で触れた分は渡さない。</summary>
        public ControlFrame PadFrame(int openedAt) => Time.frameCount > openedAt && Run.ActiveDevice == Device.Gamepad ? Run.Raw : default;
        // ---- 倒れてから、次の人まで

        const float Vanish = 0.8f, DarkFrom = 1.5f, DarkTime = 1.9f, Reveal = 3.9f;
        CanvasGroup whole; Image duskPicture; float dusk, shade; GameObject passage; bool passing;
        /// <summary>次の生存者へ移る暗転の途中か。</summary>
        public bool Passing => passing;
        public float Dusk => shade;

        /// <summary>倒れる動きを見せ、ボタンを静かに消し、ゆっくり暗くし、少し間を置いてから記録を出す。記録の後ろには、倒れた場所がうっすら戻る。</summary>
        void Fall(float dt)
        {
            if (fallen >= 0) { fallen += dt; float t = Mathf.Clamp01((fallen - DarkFrom) / DarkTime); dusk = shade = t * t * (3 - 2 * t); if (fallen >= Reveal) { fallen = -1; dusk = 0.45f; Records.Show(Run.Game.LastRecord, true); } }
            else if (shade != dusk) shade = Mathf.MoveTowards(shade, dusk, dt * 0.22f);
            Shade();
        }
        void Shade()
        {
            if (duskPicture == null)
            {
                if (shade <= 0) return; var o = new GameObject("Dusk", typeof(RectTransform)) { layer = 5 }; o.transform.SetParent(transform.parent, false); var c = o.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 12;
                duskPicture = UiKit.Box("Dark", o.transform).gameObject.AddComponent<Image>(); duskPicture.raycastTarget = false; duskPicture.Stretch();
            }
            var g = duskPicture.transform.parent.gameObject; if (g.activeSelf != shade > 0) g.SetActive(shade > 0); if (duskPicture.color.a != shade) duskPicture.color = new Color(0, 0, 0, shade);
        }

        /// <summary>暗転して次の人を始める。何人目かだけを静かに出し、見え始めた時には、もう動ける。</summary>
        public void Pass(System.Action begin) { if (!passing) StartCoroutine(Passage(begin)); }
        System.Collections.IEnumerator Passage(System.Action begin)
        {
            passing = true; Hold(); passage = new GameObject("Passage", typeof(RectTransform)) { layer = 5 }; passage.transform.SetParent(transform.parent, false); var c = passage.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 90; c.scaleFactor = (ForcedScreen ?? UiScreen.Now).PixelsPerPoint;
            var all = passage.AddComponent<CanvasGroup>(); all.alpha = 0; var black = UiKit.Box("Black", passage.transform).gameObject.AddComponent<Image>(); black.raycastTarget = false; black.color = Color.black; black.Stretch(); var who = UiKit.Label("Who", passage.transform, 17, false, Color.white, TextAnchor.MiddleCenter); who.Stretch(); var word = who.Group(); word.alpha = 0;
            float Step() => Mathf.Min(Time.unscaledDeltaTime, 0.05f); static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3 - 2 * t); }
            for (float t = 0; t < 0.8f; t += Step()) { all.alpha = Ease(t / 0.8f); yield return null; } all.alpha = 1; yield return null;
            try { begin(); } catch (System.Exception e) { Debug.LogException(e); } dusk = shade = 0; Shade(); Hold(); if (Run.Game.Life != null) who.text = string.Format(UiWords.Get("rec.survivor"), Run.Game.Life.Number);
            for (float t = 0; t < 2.3f; t += Step()) { word.alpha = Ease(Mathf.Min((t - 0.2f) / 0.5f, (2.3f - t) / 0.6f)) * 0.9f; yield return null; }
            word.alpha = 0; passing = false; Hold(); for (float t = 0; t < 1.5f; t += Step()) { all.alpha = 1 - Ease(t / 1.5f); yield return null; } Destroy(passage); passage = null;
        }

        int clicked = -1;
        /// <summary>画面を開け閉めする小さな音。画面から画面へ移る時は、先に鳴った1つだけにする。</summary>
        public void Click(bool open)
        {
            if (Run.Sound == null || Run.Game.Player == null || warming || passing || Time.frameCount == clicked) return; clicked = Time.frameCount;
            Run.Sound.Board.Play(open ? "ui_open" : "ui_close", Run.Game.Player.transform.position, 4, 0.55f);
        }

        /// <summary>音の向き。設定で入れた時だけ聞く。</summary>
        void OnHeard(string kind, Vector3 at, float power) { if (UserSettings.Hearing && !Covered && Run.Game.Life != null) Ring.Hear(kind, at, power, Run.Game.Player.transform); }
        public readonly SoundRing Ring = new SoundRing();
        /// <summary>文字の大きさを変えた後に、全部の画面を組み直す。</summary>
        public void RebuildAll() { Rebuild(); Pack.Rebuild(); foreach (var p in new UiPanel[] { Body, Craft, Records, Menu, Settings, Layout, Bind, Letter, Sleep, Guide, Map, Examine, Credits }) p.Rebuild(); }

        /// <summary>このフレームで押されたボタン。画面の中の操作は、割り当てを変えても同じボタンで効くよう、実物を直接読む。</summary>
        public PadButton? PadPressed(int openedAt)
        {
            var g = UnityEngine.InputSystem.Gamepad.current; if (g == null || Time.frameCount <= openedAt) return null;
            for (var b = PadButton.South; b <= PadButton.Options; b++) if (Key(g, b).wasPressedThisFrame) return b; return null;
        }
        static UnityEngine.InputSystem.Controls.ButtonControl Key(UnityEngine.InputSystem.Gamepad g, PadButton b) => b switch
        {
            PadButton.South => g.buttonSouth, PadButton.East => g.buttonEast, PadButton.West => g.buttonWest, PadButton.North => g.buttonNorth, PadButton.LeftShoulder => g.leftShoulder, PadButton.RightShoulder => g.rightShoulder,
            PadButton.LeftTrigger => g.leftTrigger, PadButton.RightTrigger => g.rightTrigger, PadButton.LeftStick => g.leftStickButton, PadButton.RightStick => g.rightStickButton,
            PadButton.DpadUp => g.dpad.up, PadButton.DpadDown => g.dpad.down, PadButton.DpadLeft => g.dpad.left, PadButton.DpadRight => g.dpad.right, PadButton.Menu => g.startButton, _ => g.selectButton
        };
        static readonly PadMap plain = new PadMap();
        /// <summary>試験用。操作の名前から、最初の割り当てのボタンを引く。</summary>
        public static PadButton? ButtonOf(Act a) { for (var b = PadButton.South; b <= PadButton.Options; b++) if (plain[b] != Act.None && (plain[b] & a) != 0) return b; return null; }
        public static string Glyph(PadButton b) => "pad/" + pads[(int)b];
        public static string IconOf(Act a) => a == Act.Attack ? "icon/fire" : "icon/" + icons[a];

        /// <summary>倒れる動きを見せてから記録を出す。</summary>
        void OnDied(LifeRecord r) { Examine.Close(); Pack.Close(); Body.Close(); Craft.Close(); Letter.Close(); Map.Close(); Sleep.Close(); fallen = 0; dusk = 0; shade = 0; }
        void OnBegan(Life _) { fallen = -1; dusk = shade = 0; Shade(); if (Records.IsOpen) Records.Close(); }

        /// <summary>配置や割り当てを変えた後に呼ぶ。遊んでいる間に自分から動くことは無い。</summary>
        public void Use(ControlSettings s) { settings = s; Pinned = true; Rebuild(); }
        public bool Pinned { get; private set; }

        public void Rebuild() { built = false; }

        void Build(UiScreen s)
        {
            Screen = s; built = true; Canvas.scaleFactor = s.PixelsPerPoint;
            if (safe != null) { if (Application.isPlaying) Destroy(safe.gameObject); safe.gameObject.SetActive(false); }
            Knobs.Clear(); offered = false; shownCount = shownSpare = shownStamina = -1; shownRounds = -2; shownWeapon = "?"; shownStick = Vector2.one * 9;
            Vector2 size = s.SafePoints;
            safe = UiKit.Box("Safe", transform).Pivot(0, 0).At(s.Safe.x / s.PixelsPerPoint, s.Safe.y / s.PixelsPerPoint, size.x, size.y);
            whole = safe.Group(); touchSide = UiKit.Box("Touch", safe).Pivot(0, 0).At(0, 0, size.x, size.y); padSide = UiKit.Box("Pad", safe).Pivot(0, 0).At(0, 0, size.x, size.y);

            // 絵と押せる範囲がずれないよう、直した配置は操作を読む側にも渡す
            if (TouchPlan.Prepare(settings, s.Tablet, size) && settings == Run.Controls) Run.ApplyControls(settings);
            var layout = s.Tablet ? settings.Tablet : settings.Phone; float edge = s.Edge; bool leftHanded = false; TouchPiece look = null;
            foreach (var p in layout.Pieces)
            {
                if (p.Act == Act.None) { leftHanded = p.X > 0.5f; BuildStick(p, size); continue; }
                Knobs.Add(BuildKnob(p, size));
                if (p.Act == Act.Interact) look = p;
            }

            // 上の角のうち、ボタンの無い側に体の状態を出す
            bool right = TouchPlan.AtRight(layout); var heart = TouchPlan.Heart(layout, s.Tablet, size); shownOther[0] = shownOther[1] = "?";
            vital = new VitalGauge(safe); vital.Root.At(heart.x, heart.y, 72, 72);
            signs = new SignRow(safe); signs.Root.Pivot(right ? 1 : 0, 0.5f).At(heart.x + (right ? -44 : 44), heart.y, 256, 60); signs.Flow(right);

            // 食べる・飲む・手当ての途中：品物の絵と細い弧だけ
            busyHome = new Vector2(size.x / 2, edge + TouchPlan.HeldSize(s.Tablet).y + 16 + 22); busy = UiKit.Box("Using", safe).At(busyHome.x, busyHome.y, 44, 44); busy.Split(); UiKit.Picture("face", busy, "frame/circle", Tone.Glass(0.54f)).At(22, 22, 44, 44);
            busyItem = UiKit.Picture("item", busy, "icon/bag", Color.white).At(22, 22, 30, 30); busyArc = UiKit.Picture("arc", busy, "frame/circle_line2", Tone.White).At(22, 22, 44, 44).Round(Image.Origin360.Top, true);
            busyPlate = UiKit.Picture("plate", busy, "frame/round_12", Tone.Glass(0.7f)).rectTransform; busyPlate.Pivot(0, 0.5f).At(50, 22, 100, 32); busyWord = UiKit.Label("word", busy, 13, true, Tone.White); busyWord.rectTransform.Pivot(0, 0.5f).At(62, 22, 220, 20);
            busyShown = null; busyKey = null; busyStep = -1; busy.gameObject.SetActive(false);

            // 手の武器の札：下の中央。絵と、込めた数・予備だけ。種類が増えても桁が増えても、大きさは変えない
            var hz = TouchPlan.HeldAt(s.Tablet, size); plate = UiKit.Box("Weapon", safe).At(hz.center.x, hz.center.y, hz.width, hz.height); plate.Split(); plateFade = plate.Group(); UiKit.Picture("face", plate, "frame/round_12", Tone.Glass(0.6f)).Stretch();
            weaponPicture = UiKit.Picture("weapon", plate, "icon/punch", Tone.White); rounds = UiKit.Label("rounds", plate, s.Tablet ? 24 : 20, true, Tone.White, TextAnchor.MiddleRight); spare = UiKit.Label("spare", plate, s.Tablet ? 13 : 11, false, Tone.Soft, TextAnchor.MiddleRight);

            // 調べる物の名前
            find = UiKit.Box("Find", safe); find.Split(); find.Pivot(leftHanded ? 0 : 1, 0.5f).At(look.X * size.x + (leftHanded ? 1 : -1) * (look.Size / 2 + 6), look.Y * size.y, 120, 36); findHome = find.anchoredPosition;
            UiKit.Picture("face", find, "frame/round_12", Tone.Glass(0.7f)).Stretch(); findName = UiKit.Label("name", find, 13, true, Tone.White);
            findGlyph = UiKit.Picture("glyph", find, "pad/bl", Color.white);

            note = UiKit.Box("Note", safe).Pivot(0.5f, 0.5f).At(size.x * 0.5f, size.y - edge - (s.Tablet ? 132 : 122), 100, 36); note.Split(); noteFade = note.Group(); UiKit.Picture("face", note, "frame/round_12", Tone.Glass(0.7f)).Stretch(); noteText = UiKit.Label("text", note, 13, true, Tone.White, TextAnchor.MiddleCenter); if (noteLeft > 0) LayNote(); else note.gameObject.SetActive(false);
            BuildHeading(size, edge); Ring.Build(safe, s.Tablet ? 150 : 104);
            StickOnRight = leftHanded; Hints.Build(safe, touchSide, size);
            findSide = leftHanded ? 0 : 1;
            BuildPad(size);
            dot = UiKit.Picture("Aim", transform, "frame/leader_dot", Tone.Light(0.9f)); dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = Vector2.one * 0.5f; dot.rectTransform.sizeDelta = Vector2.one * 5; dot.enabled = false;
            dot.transform.SetParent(safe, true); plate.SetAsLastSibling();
            Switch(ForcedDevice ?? device);
        }

        static void Shade(Text t) { var s = t.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, 0.75f); s.effectDistance = new Vector2(0, -1); }

        const float StaminaFrom = 45, StaminaSpan = 0.75f;
        void BuildStick(TouchPiece p, Vector2 size)
        {
            StickRoot = UiKit.Box("Stick", touchSide).At(p.X * size.x, p.Y * size.y, p.Size, p.Size); StickRoot.Split(); StickRoot.Group().alpha = p.Opacity;
            float k = p.Size / 128, c = p.Size / 2;
            UiKit.Picture("base", StickRoot, "frame/circle", Tone.Glass(0.34f)).At(c, c, 124 * k, 124 * k); 
            // 外枠が残りのスタミナ。左下から右下へ 270 度。色は変えず、長さだけで見せる
            var ring = UiKit.Box("Stamina", StickRoot).At(c, c, 128 * k, 128 * k); staminaFade = ring.Group(); ring.localRotation = Quaternion.Euler(0, 0, -StaminaFrom);
            var track = UiKit.Picture("track", ring, "stick/stamina", Tone.Light(0.2f)).At(c, c, 128 * k, 128 * k).Round(Image.Origin360.Bottom, true); track.fillAmount = StaminaSpan;
            stamina = UiKit.Picture("stamina", ring, "stick/stamina", Tone.Stamina).At(c, c, 128 * k, 128 * k).Round(Image.Origin360.Bottom, true);
            float a = (270 - StaminaFrom) * Mathf.Deg2Rad, far = 53 * k; staminaChip = UiKit.Box("Stamina mark", StickRoot).At(c + Mathf.Cos(a) * far, c + Mathf.Sin(a) * far, 22, 22); staminaChip.Group();
            UiKit.Picture("face", staminaChip, "frame/circle", new Color(0.07f, 0.09f, 0.1f, 1)).At(11, 11, 22, 22); UiKit.Picture("icon", staminaChip, "icon/stamina", Tone.Stamina).At(11, 11, 16, 16);
            knob = UiKit.Box("knob", StickRoot).At(c, c, 52 * k, 52 * k); float n = 26 * k; UiKit.Picture("face", knob, "frame/circle", Tone.Light(0.22f)).At(n, n, 52 * k, 52 * k); UiKit.Picture("line", knob, "frame/circle_line2", Tone.Light(0.9f)).At(n, n, 52 * k, 52 * k);
        }

        static readonly Dictionary<Act, string> icons = new Dictionary<Act, string>
        {
            [Act.Sprint] = "run", [Act.Crouch] = "crouch", [Act.Interact] = "search", [Act.Aim] = "aim", [Act.Attack] = "punch", [Act.Reload] = "reload", [Act.Vault] = "jump",
            [Act.Pack] = "bag", [Act.Treat] = "treat", [Act.NextWeapon] = "sl_back", [Act.PreviousWeapon] = "sl_hip", [Act.Torch] = "torch", [Act.Pause] = "pause"
        };

        Knob BuildKnob(TouchPiece p, Vector2 size)
        {
            var k = new Knob { Piece = p, Root = UiKit.Box(p.Act.ToString(), touchSide).At(p.X * size.x, p.Y * size.y, p.Size, p.Size) };
            bool main = p.Act == Act.Attack; float c = p.Size / 2, z = p.Size * (main ? 0.45f : 0.48f);
            k.Root.Split(); k.Group = k.Root.Group(); k.Group.alpha = p.Opacity;
            k.Face = UiKit.Picture("face", k.Root, "frame/circle", Tone.Glass(main ? 0.5f : 0.54f)).At(c, c, p.Size, p.Size);
            k.Line = UiKit.Picture("line", k.Root, main ? "frame/circle_line2" : "frame/circle_line", Tone.Light(main ? 0.92f : 0.34f)).At(c, c, p.Size, p.Size);
            k.Icon = UiKit.Picture("icon", k.Root, "icon/" + icons[p.Act], Tone.White).At(c, c, z, z);
            if (p.Act == Act.Reload) { k.Ring = UiKit.Picture("progress", k.Root, "frame/circle_line2", Color.white).At(c, c, p.Size, p.Size).Round(Image.Origin360.Top, true); k.Ring.enabled = false; }
            return k;
        }

        void BuildPad(Vector2 size)
        {
            // 武器の札：前へ、絵、弾、次へ、再装填を1枚に並べる
            float edge = Screen.Edge; padPlate = UiKit.Box("Held", padSide).Pivot(0.5f, 0).At(size.x / 2, edge, 100, 60); padPlate.Split(); padFade = padPlate.Group(); UiKit.Picture("face", padPlate, "frame/round_12", Tone.Glass(0.7f)).Stretch();
            padPrevious = UiKit.Picture("previous", padPlate, Glyph(settings.Pad, Act.PreviousWeapon), Color.white); padNext = UiKit.Picture("next", padPlate, Glyph(settings.Pad, Act.NextWeapon), Color.white);
            padWeapon = UiKit.Picture("weapon", padPlate, "icon/punch", Color.white); padRule = UiKit.Picture("rule", padPlate, "frame/circle", Tone.Light(0.2f)); padRule.sprite = null;
            padReloadGlyph = UiKit.Picture("glyph", padPlate, Glyph(settings.Pad, Act.Reload), Color.white); padReload = UiKit.Label("word", padPlate, 13, false, Tone.White); padReload.text = UiWords.Get("hud.reload"); padRounds = UiKit.Label("rounds", padPlate, 20, true, Tone.White); padSpare = UiKit.Label("spare", padPlate, 11, false, Tone.Soft);
            RectTransform Hint(string name, Act act, out Image glyph, out Text word)
            {
                var r = UiKit.Box(name, padSide); r.Split(); UiKit.Picture("face", r, "frame/round_12", Tone.Glass(0.7f)).Stretch();
                glyph = UiKit.Picture("glyph", r, Glyph(settings.Pad, act), Color.white); word = UiKit.Label("word", r, 13, false, Tone.White); return r;
            }
            padTreatRoot = Hint("Treat", Act.Treat, out padTreatGlyph, out padTreat);
            Place(padTreatRoot, padTreatGlyph, padTreat, UiWords.Get("hud.treat"), 0, edge, size.y - edge - 84, 0, 1);
        }

        /// <summary>絵と言葉の札を、言葉の長さに合わせて置く。</summary>
        static void Place(RectTransform r, Image glyph, Text word, string text, float gap, float x, float y, float px, float py)
        {
            word.text = text; float w = Mathf.Ceil(word.preferredWidth), lead = glyph.enabled ? 48 : 12;
            r.Pivot(px, py).At(x, y, lead + w + 12, 36); glyph.At(26, 18, 28, 28); word.Pivot(0, 0.5f).At(lead, 18, w, 20);
        }

        static readonly string[] pads = { "bd", "br", "bl", "bu", "lb", "rb", "lt", "rt", "pl", "pr", "du", "dd", "dl", "dr", "mr", "ml" };
        public static string Glyph(PadMap map, Act act) { for (int i = 0; i < pads.Length; i++) if (map[(PadButton)i] == act) return "pad/" + pads[i]; return "pad/dx"; }

        void Switch(Device d)
        {
            device = d; bool pad = d == Device.Gamepad;
            touchSide.gameObject.SetActive(!pad); padSide.gameObject.SetActive(pad);
            // コントローラーでは、ボタンに合わせる必要が無いので、武器は右下、調べる物は主人公の近くへ寄せる
            var area = Screen.SafePoints; plate.gameObject.SetActive(!pad);
            if (pad) find.Pivot(0.5f, 0.5f).anchoredPosition = new Vector2(area.x * 0.62f, area.y * 0.4f); else find.Pivot(findSide, 0.5f).anchoredPosition = findHome;
            findGlyph.enabled = pad; findGlyph.sprite = UiArt.Get(Glyph(settings.Pad, Act.Interact)); offered = false; shownWeapon = "?";
        }

        void LateUpdate() => Refresh(Time.deltaTime);

        public void Refresh(float dt)
        {
            if (Run == null || Run.Game == null) return;
            // 操作の設定が替わったら、同じ設定で並べ直す
            if (Run.Controls != null && Run.Controls != settings && !Pinned) { settings = Run.Controls; built = false; }
            Fall(dt);
            if (!Covered && !warming && !passing && Run.Game.Life != null)
            {
                if (Run.Frame.Hit(Act.Pause)) Menu.ShowPause();
                else if (Run.Frame.Hit(Act.Pack)) Pack.Open();
                // 手当てのボタン：体の画面を開くだけ。何を使うかは、体を見てから自分で選ぶ
                else if (Run.Frame.Hit(Act.Treat) && !Run.Game.Using.Busy) Body.Open();
            }
            bool asleep = Run.Rest.Asleep; if (asleep && !Sleep.IsOpen) Sleep.Open(); if (asleep != slept) { slept = asleep; Hold(); }      // 目が覚めたら、暗さが引く前に操作を戻す
            bool cover = Covered && !rehearse; if (Canvas.enabled == cover) Canvas.enabled = !cover; if (cover) return;
            var s = ForcedScreen ?? UiScreen.Now;
            if (!built || !s.Same(Screen)) Build(s);
            var life = Run.Game.Life; bool here = life != null || fallen >= 0 && fallen < Vanish; if (safe.gameObject.activeSelf != here) safe.gameObject.SetActive(here); float seen = life != null ? 1 : Mathf.Clamp01(1 - fallen / Vanish); if (whole.alpha != seen) whole.alpha = seen; if (life == null) return;
            var d = ForcedDevice ?? Run.ActiveDevice; if (d != device) Switch(d);
            var body = life.Body; var pack = life.Pack; bool pad = device == Device.Gamepad;

            vital.Set(body.Health, body.Water, body.Food); signs.Tick(body, dt);
            DrawWeapon(pack, pad); DrawHeading(pack); DrawOffer(); DrawNote(dt); if (UserSettings.Hearing) Ring.Tick(dt, Run.Game.Player.transform); else Ring.Quiet(); if (Teaching && !warming) Hints.Tick(dt);
            DrawUsing();
            float look = Looking; bool aim = Run.Aiming && look <= 0.001f; if (dot.enabled != aim) dot.enabled = aim;      // 覗き始めたら、照準の印は消す
            float calm = 1 - 0.72f * Mathf.Round(look * 20) / 20; if (plateFade.alpha != calm) plateFade.alpha = calm; if (padFade.alpha != calm) padFade.alpha = calm; if (look > 0.98f) Ring.Quiet();
            if (pad)
            {
                bool gun = pack.Held != null && pack.Held.Type.Kind == ItemKind.Gun; bool can = gun && pack.Held.Loaded < pack.Held.Type.Magazine && shownSpare > 0;
                if (can != padCanReload) { padCanReload = can; LayPad(gun); }
                Show(padTreatRoot, body.OpenWounds > 0 && !Run.Game.Using.Busy); return;
            }
            DrawStick(body); DrawOthers(pack); DrawKnobs(pack);
        }

        public Device Device => device;
        public bool StickOnRight { get; private set; }
        public string GlyphOf(Act a) => Glyph(settings.Pad, a);
        /// <summary>画面の上の、その操作のボタン。None は移動スティック。</summary>
        public RectTransform PieceOf(Act a) => a == Act.None ? StickRoot : Knobs.Find(k => k.Piece.Act == a)?.Root;

        static void Show(RectTransform r, bool on) { if (r.gameObject.activeSelf != on) r.gameObject.SetActive(on); }

        void DrawUsing()
        {
            // 食べる・手当ては品物の絵、釣る・焼くなどの行動は印と言葉。眠りは専用の画面が出す
            var u = Run.Game.Using; var d = Run.Doing; bool act = !u.Busy && d.Busy && !Run.Rest.Asleep, on = u.Busy || act; Show(busy, on); if (!on) { busyShown = null; busyKey = null; return; }
            if (act && busyKey != d.Key) { busyKey = d.Key; busyShown = null; busyStep = -1; busyItem.sprite = UiArt.Get(ActIcon(d.Icon)); busyItem.color = Tone.White; busyItem.rectTransform.sizeDelta = Vector2.one * 24; busyWord.text = UiWords.Get("doing." + d.Key.Substring(d.Key.IndexOf('.') + 1)); busyWord.enabled = true; float pw = Mathf.Ceil(busyWord.preferredWidth) + 24; busyPlate.sizeDelta = new Vector2(pw, 32); Show(busyPlate, true); busy.anchoredPosition = busyHome - new Vector2((pw + 6) / 2, 0); }
            if (!act && u.Item != busyShown) { busyShown = u.Item; busyKey = null; busyStep = -1; busyItem.sprite = UiArt.Item(u.Item.Id); busyItem.preserveAspect = true; busyItem.color = Color.white; busyItem.rectTransform.sizeDelta = Vector2.one * 30; busyWord.enabled = false; Show(busyPlate, false); busy.anchoredPosition = busyHome; }
            int q = Mathf.RoundToInt((act ? d.Progress : u.Progress) * 120); if (q == busyStep) return; busyStep = q; busyArc.fillAmount = q / 120f;
        }

        void DrawWeapon(Inventory pack, bool pad)
        {
            var h = pack.Held; string id = h?.Id ?? "";
            bool gun = h != null && h.Type.Kind == ItemKind.Gun; int n = gun ? h.Loaded : -1, more = gun ? pack.CountOf(h.Type.AmmoId) : 0;
            if (id != shownWeapon)
            {
                shownWeapon = id; shownRounds = -2; var art = h != null ? UiArt.Item(id) : UiArt.Get("icon/punch"); var tone = h != null ? Color.white : Tone.White;
                padWeapon.sprite = weaponPicture.sprite = art; padWeapon.preserveAspect = weaponPicture.preserveAspect = true; padWeapon.color = weaponPicture.color = tone; var z = plate.sizeDelta; float p = h == null ? z.y * 0.6f : z.y + 6;      // 札より少し大きく。下の余白には掛けない
                weaponPicture.At(gun ? 10 + p / 2 : z.x / 2, h == null ? z.y / 2 : p / 2, p, p); rounds.enabled = spare.enabled = padRounds.enabled = padSpare.enabled = gun;
                foreach (var k in Knobs) if (k.Piece.Act == Act.Attack) k.Icon.sprite = UiArt.Get("icon/" + (gun ? "fire" : h != null && h.Type.Kind == ItemKind.Melee ? "swing" : "punch"));
                if (pad) LayPad(gun);
            }
            if (!gun || n == shownRounds && more == shownSpare) { if (!gun) shownSpare = 0; return; }
            shownRounds = n; shownSpare = more; string left = n.ToString(), rest = "/ " + more; var color = n == 0 ? Tone.Red : Tone.White; var soft = more == 0 ? Tone.Amber : Tone.Soft;
            rounds.text = padRounds.text = left; rounds.color = padRounds.color = color; spare.text = padSpare.text = rest; spare.color = padSpare.color = soft;
            float right = plate.sizeDelta.x - 12, mid = plate.sizeDelta.y / 2, w = plate.sizeDelta.x - plate.sizeDelta.y - 24; rounds.Pivot(1, 0.5f).At(right, mid + (Screen.Tablet ? 10 : 8), w, 26); spare.Pivot(1, 0.5f).At(right, mid - (Screen.Tablet ? 15 : 12), w, 16);
            if (pad) LayPad(true);
        }

        /// <summary>背中と腰の武器。押すと、手の武器と入れ替わる。無い時は、その場所の印を薄く出す。</summary>
        void DrawOthers(Inventory pack)
        {
            foreach (var k in Knobs)
            {
                int i = k.Piece.Act == Act.NextWeapon ? 0 : k.Piece.Act == Act.PreviousWeapon ? 1 : -1; if (i < 0) continue; var s = i == 0 ? pack.Back : pack.Hip; string id = s?.Id ?? ""; if (shownOther[i] == id) continue; shownOther[i] = id;
                k.Icon.sprite = s == null ? UiArt.Get(i == 0 ? "icon/sl_back" : "icon/sl_hip") : UiArt.Item(id); k.Icon.preserveAspect = true; k.Icon.color = s == null ? Tone.White : Color.white; k.Icon.rectTransform.sizeDelta = Vector2.one * k.Piece.Size * (s == null ? 0.5f : 0.84f);
            }
        }
        static bool Swaps(Inventory pack, Slot s) => pack[s] != null || pack.Held != null && Inventory.Suits(pack.Held.Type, s);

        void LayPad(bool gun)
        {
            float x = 12; padPrevious.At(x + 14, 30, 28, 28); x += 36; float z = shownWeapon == "" ? 32 : 60; padWeapon.At(x + 30, 30, z, z); x += 68;
            if (gun) { float w = Mathf.Max(Mathf.Ceil(padRounds.preferredWidth), Mathf.Ceil(padSpare.preferredWidth)); padRounds.Pivot(0, 0.5f).At(x, 38, w, 26); padSpare.Pivot(0, 0.5f).At(x, 18, w, 16); x += w + 12; }
            padNext.At(x + 14, 30, 28, 28); x += 28;
            padRule.enabled = padReloadGlyph.enabled = padReload.enabled = padCanReload;
            if (padCanReload) { x += 12; padRule.At(x, 30, 1, 28); x += 12; padReloadGlyph.At(x + 14, 30, 28, 28); x += 36; float w = Mathf.Ceil(padReload.preferredWidth); padReload.Pivot(0, 0.5f).At(x, 30, w, 20); x += w; }
            x += 12; padPlate.sizeDelta = new Vector2(x, 60);
        }

        Offer shownOffer; bool offered; string shownTake;
        /// <summary>「調べる」で今できること。拾う・扉・水・火・釣り・眠る・読む が、すべて同じ札に出る。</summary>
        void DrawOffer()
        {
            var o = Run.Doing.Busy ? default : Run.Offer; var near = Run.InReach.Item; string take = o.Key == "offer.take" && Run.Game.Life != null && near != null && o.Name != null && o.Name.StartsWith(near.Type.Name) ? TakeWord(Run.Game.Life.Pack, near) : null; if (offered && take == shownTake && o.Key == shownOffer.Key && o.Name == shownOffer.Name && o.Enabled == shownOffer.Enabled) return;
            offered = true; shownOffer = o; shownTake = take; Show(find, o.Any); if (!o.Any) return;
            findName.color = o.Enabled ? Tone.White : Tone.Soft; var p = find.anchoredPosition; Place(find, findGlyph, findName, take != null ? string.Format(UiWords.Get(take), o.Name) : o.Text, 0, p.x, p.y, find.pivot.x, 0.5f);
        }
        /// <summary>拾うとそのまま身に着く物は、何が起きるかを先に書く。決まりは LootField.Collect と同じ。かばんへ入る物は null。</summary>
        public static string TakeWord(Inventory pack, ItemStack item)
        {
            if (item == null) return null; var t = item.Type;
            if (t.Wears != Slot.None)
            {
                var old = pack[t.Wears]; if (old != null) return old.Id.StartsWith("worn_") && !item.Id.StartsWith("worn_") ? "take.change" : null;
                return t.Wears switch { Slot.Head => "take.head", Slot.Gloves => "take.gloves", Slot.Trousers or Slot.Shoes => "take.legs", Slot.Bag => "take.bag", _ => "take.wear" };
            }
            if (t.Kind != ItemKind.Gun && t.Kind != ItemKind.Melee) return null;
            if (pack[Slot.Hand] == null) return "take.hold"; if (pack[Slot.Back] == null && Inventory.Suits(t, Slot.Back)) return "take.back"; return pack[Slot.Hip] == null && Inventory.Suits(t, Slot.Hip) ? "take.hip" : null;
        }
        string TakeIcon(string take) => take switch { null => null, "take.hold" => "hold", "take.back" => "sl_back", "take.hip" => "sl_hip", _ => Run.InReach.Item == null ? null : Run.InReach.Item.Type.Wears == Slot.Bag ? "bag" : "sl_" + Run.InReach.Item.Type.Wears.ToString().ToLowerInvariant() };
        /// <summary>行動の絵。icon/fire は「撃つ」の弾なので、火は別の名前に読み替える。</summary>
        public static string ActIcon(string icon, string key = null) => "icon/" + (key == "offer.door_locked" ? "lock" : icon == "fire" ? "flame" : icon == null || !UiArt.Has("icon/" + icon) ? "search" : icon);

        // ---- 短い知らせ。3秒で消える

        RectTransform note; Text noteText; float noteLeft; string noteKey;
        public string Note => noteLeft > 0 ? noteKey : null;
        void Tell(string key) { noteKey = key == "offer.fire_add" ? "tell.no_wood" : key; noteLeft = 3.2f; if (note != null) LayNote(); }
        void LayNote() { noteText.text = UiWords.Get(noteKey); float w = Mathf.Ceil(noteText.preferredWidth); note.sizeDelta = new Vector2(w + 32, 36); noteText.rectTransform.Pivot(0.5f, 0.5f).At(w / 2 + 16, 18, w + 2, 20); Show(note, true); }
        void DrawNote(float dt)
        {
            if (noteLeft <= 0) { if (note.gameObject.activeSelf) Show(note, false); return; } noteLeft -= dt; float a = Mathf.Clamp01(noteLeft / 0.4f); if (noteFade.alpha != a) noteFade.alpha = a;
        }
        CanvasGroup noteFade;

        // ---- 方角。方位磁石を持って構えている間だけ、向いている方を度で出す

        RectTransform heading; CanvasGroup headingFade; Text headingText; Image headingTick; int shownHeading = -1; static readonly string[] winds = { "n", "ne", "e", "se", "s", "sw", "w", "nw" };
        /// <summary>今出している方角（度）。出していなければ -1。</summary>
        public int Heading => heading != null && heading.gameObject.activeSelf ? shownHeading : -1;
        void BuildHeading(Vector2 size, float edge)
        {
            heading = UiKit.Box("Heading", safe).At(size.x / 2, size.y - edge - (Screen.Tablet ? 80 : 74), 128, 36); heading.Split(); headingFade = heading.Group(); UiKit.Picture("face", heading, "frame/round_12", Tone.Glass(0.7f)).Stretch();
            headingTick = UiKit.Picture("icon", heading, "icon/compass", Tone.White).At(23, 18, 22, 22); headingText = UiKit.Label("text", heading, 15, true, Tone.White); headingText.rectTransform.Pivot(0, 0.5f).At(42, 18, 80, 22); shownHeading = -1; heading.gameObject.SetActive(false);
        }
        void DrawHeading(Inventory pack)
        {
            bool on = Run.Aiming && pack.CountOf("compass") > 0; if (heading.gameObject.activeSelf != on) { heading.gameObject.SetActive(on); Hints.Quiet = on; } if (!on) return;
            int d = Mathf.RoundToInt(Mathf.Repeat(Run.Eye.transform.eulerAngles.y, 360)) % 360; if (d == shownHeading) return; shownHeading = d; headingText.text = d.ToString("000") + "°  " + UiWords.Get("head." + winds[Mathf.RoundToInt(d / 45f) % 8]);
            float w = Mathf.Ceil(headingText.preferredWidth); heading.sizeDelta = new Vector2(42 + w + 14, 36); headingText.rectTransform.sizeDelta = new Vector2(w + 2, 22);
        }

        void DrawStick(Survivor body)
        {
            float r = StickRoot.sizeDelta.x / 2; var v = new Vector2(Run.Frame.MoveX, Run.Frame.MoveY);
            if ((v - shownStick).sqrMagnitude > 0.00002f) { shownStick = v; knob.anchoredPosition = Vector2.one * r + v * (r - knob.sizeDelta.x / 2); }      // 倒しきると、つまみの縁が枠の縁まで届く
            // 満タンで走っていない時は薄く。減っている間は、はっきり
            int q = Mathf.RoundToInt(body.Stamina); float a = q >= 99 && !Run.Game.Player.Sprinting ? 0.42f : 1; if (staminaFade.alpha != a) { staminaFade.alpha = a; staminaChip.GetComponent<CanvasGroup>().alpha = a; }
            if (q == shownStamina) return; shownStamina = q; stamina.fillAmount = StaminaSpan * q / 100f;
        }

        /// <summary>照準を覗き込んだ深さ 0〜1。試験では ForcedLook で決める。</summary>
        public float Looking => ForcedLook ?? (Run.Sights != null ? Run.Sights.Blend : 0);
        public float? ForcedLook; CanvasGroup plateFade, padFade;
        /// <summary>覗いている間は要らないボタン。撃つ・構える・しゃがむなどは、そのまま残す。</summary>
        static bool Aside(Act a) => a is Act.Pause or Act.Treat or Act.Torch or Act.NextWeapon or Act.PreviousWeapon or Act.Pack;

        /// <summary>目の前に越えられる物があるか。つないであれば、ある間だけ跳ぶボタンが越える絵に替わる。</summary>
        public System.Func<bool> Hurdle; bool over; float overAt;

        void DrawKnobs(Inventory pack)
        {
            var player = Run.Game.Player; var h = pack.Held; bool gun = h != null && h.Type.Kind == ItemKind.Gun;
            if (Time.unscaledTime >= overAt) { overAt = Time.unscaledTime + 0.15f; over = Hurdle != null ? Hurdle() : Run.Game.Player != null && Run.Game.Life != null && Run.Game.Player.CanVault(); }
            foreach (var k in Knobs)
            {
                var a = k.Piece.Act;
                bool lit = a == Act.Sprint ? player.Sprinting || (Run.Frame.Held & Act.Sprint) != 0 : a == Act.Crouch ? player.Crouching : a == Act.Aim && Run.Aiming || (Run.Frame.Held & a) != 0;
                // 使えない時も押せる範囲は残るので、消さずに薄くする
                if (a == Act.Interact) { var s = UiArt.Get(shownOffer.Any ? ActIcon(TakeIcon(shownTake) ?? shownOffer.Icon, shownOffer.Key) : "icon/search"); if (k.Icon.sprite != s) k.Icon.sprite = s; }
                if (a == Act.Vault) { var s = UiArt.Get(over ? "icon/vault" : "icon/jump"); if (k.Icon.sprite != s) k.Icon.sprite = s; }
                bool ready = a == Act.Interact ? shownOffer.Enabled : a == Act.Reload ? gun && h.Loaded < h.Type.Magazine && shownSpare > 0 : a == Act.NextWeapon ? Swaps(pack, Slot.Back) : a != Act.PreviousWeapon || Swaps(pack, Slot.Hip);
                float alpha = k.Piece.Opacity * (ready || lit ? 1 : 0.42f) * (Aside(a) ? plateFade.alpha : 1);
                if (k.Shown != alpha) { k.Shown = alpha; k.Group.alpha = alpha; }
                if (k.Lit != lit)
                {
                    k.Lit = lit; k.Face.color = lit ? Tone.Light(0.92f) : Tone.Glass(a == Act.Attack ? 0.5f : 0.54f);
                    if (a != Act.NextWeapon && a != Act.PreviousWeapon) k.Icon.color = lit ? Tone.Ink : Tone.White;
                }
                if (k.Ring == null) continue;
                float left = Run.Game.Weapon.Reloading; bool busy = left > 0; if (k.Ring.enabled != busy) k.Ring.enabled = busy;
                if (busy) k.Ring.fillAmount = 1 - left / Mathf.Max(0.1f, WeaponUse.ReloadSeconds(h));
            }
        }

    }
}
