using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Vargsund.Core;
using Vargsund.Game;
using Vargsund.World;

namespace Vargsund.App
{
    /// <summary>世界の場面に主人公・カメラ・感染者・物資を入れて動かす。画面と音は Game の event と、ここの値を読む。</summary>
    public sealed class WorldRun : MonoBehaviour
    {
        public GameSession Game { get; private set; }
        public Population Infected { get; private set; }
        public LootField Loot { get; private set; }
        public Camera Eye { get; private set; }
        public int LootInReach { get; private set; } = -1;
        /// <summary>今、拾える物。世界の物資も、置いた物も入る。無ければ Item が null。</summary>
        public NearbyItem InReach { get; private set; }
        /// <summary>今、開け閉めできる扉。拾える物がある時は null。</summary>
        public Door DoorInReach { get; private set; }
        public Doors Entries { get; private set; }
        public Camp Camp { get; private set; }
        public Siege Siege { get; private set; }
        public Rest Rest { get; private set; }
        public Workshop Workshop { get; private set; }
        public Events Events { get; private set; }
        public Sights Sights { get; private set; }
        public Lamp Lamp { get; private set; }
        public Feel Feel { get; private set; }
        /// <summary>「調べる」で今できること。拾う・扉・水・火のどれか1つ。</summary>
        public Offer Offer { get; private set; }
        public LongAct Doing => Camp.Doing;
        public System.Collections.Generic.List<ItemAction> Actions(ItemStack s) => Camp.Actions(s);
        void OnDestroy() => Entries?.Release();
        /// <summary>このフレームの操作。移動の傾きは MoveX と MoveY。</summary>
        public ControlFrame Frame { get; private set; }
        public Device ActiveDevice => mixer.Active;
        /// <summary>画面を開いている間 true にする。世界は進むが、主人公は操作を受けない。画面側の操作は Raw を見る。</summary>
        public bool Blocked { get => blocked; set { if (blocked == value) return; blocked = value; touch.Clear(); } }
        bool blocked;
        public ControlFrame Raw { get; private set; }
        public ControlSettings Controls => controls;
        /// <summary>設定画面で操作を変えた後に呼ぶ。保存し、次のフレームから効く。</summary>
        public void ApplyControls(ControlSettings s) { controls = s; pad.Settings = s; ControlSettingsStore.Save(s); touch.Clear(); screen = default; }
        public SoundBank Sounds;
        public WorldSound Sound { get; private set; }
        public GameObject[] InfectedLooks;               // 何種類か。場所ごとに決まった姿になる
        public bool Aiming { get; private set; }
        public GameObject PlayerLook;      // 見た目。動きが届いたら差し替える
        public ControlFrame? Override;            // 試験用。入れると実際の入力の代わりに使う

        readonly TouchReader touch = new TouchReader();
        readonly GamepadReader pad = new GamepadReader();
        readonly ControlMixer mixer = new ControlMixer();
        readonly List<WorldMarker> starts = new List<WorldMarker>();
        ControlSettings controls;
        Vector2Int screen;
        float boom = 2.7f; float room;       // 0 = 屋外、1 = 家の中
        public LootView LootSeen { get; private set; }

        public void Begin(string saveDirectory, int seed)
        {
            foreach (var m in WorldMarker.All) if (m.type == MarkerType.PlayerStart) starts.Add(m);
            starts.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));

            var body = new GameObject("Player") { layer = WorldLink.PlayerLayer };
            var cc = body.AddComponent<CharacterController>(); cc.radius = 0.25f; /* 戸口と家具の間で引っかからない太さ */ cc.slopeLimit = 46; cc.stepOffset = 0.32f; cc.skinWidth = 0.03f;
            var view = new GameObject("View").transform; view.SetParent(body.transform, false); view.localPosition = Vector3.up * 1.66f;
            var motor = body.AddComponent<PlayerMotor>(); motor.View = view; motor.Solid = WorldLink.Walls;

            var look = PlayerLook != null ? Dress(PlayerLook, body.transform, WorldLink.PlayerLayer) : null;

            Eye = Camera.main;
            if (Eye == null) { var o = new GameObject("Camera") { tag = "MainCamera" }; Eye = o.AddComponent<Camera>(); o.AddComponent<AudioListener>(); }
            Eye.nearClipPlane = 0.08f; Eye.fieldOfView = 58;
            Eye.allowHDR = true; Eye.allowMSAA = true; Eye.farClipPlane = 1600;
            var urp = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(Eye); urp.renderPostProcessing = true;      // 明るさ・色・にじみの仕上げ。無いと全体が暗く、色が浅い
            urp.dithering = true;

            Game = gameObject.AddComponent<GameSession>();
            Game.Player = motor; Game.Climate = p => { var s = WorldLink.Climate(p); s.NearFire = Camp != null && Camp.NearFire(p); return s; }; Game.Shootable = WorldLink.Shootable; Game.ShoreStart = StartPoint; Game.AimRay = AimRay;
            Infected = new Population(Game);
            if (InfectedLooks != null && InfectedLooks.Length > 0) Infected.MakeLook = kind =>
            {
                var o = Dress(InfectedLooks[PickLook(kind)], null, WorldLink.InfectedLayer);
                o.AddComponent<InfectedMotion>();
                return o;
            };
            Loot = new LootField(Game); Entries = new Doors(Game); Camp = new Camp(this); Workshop = new Workshop(this); Events = new Events(this); Siege = new Siege(Game, Entries); Game.Joined += Siege.Joined; Rest = new Rest(this); Rest.Told += Camp.Tell; Lamp = new GameObject("Lamp").AddComponent<Lamp>(); Lamp.transform.SetParent(transform, false); Lamp.Bind(this);
            Game.Joined += a => a.StateChanged += s => { if (s == InfectedState.Dead) Loot.Fall(a.Kind, a.transform.position); };
            var shapes = Resources.Load<LootShapes>("LootShapes");
            if (shapes != null) { LootSeen = new GameObject("Loot").AddComponent<LootView>(); LootSeen.transform.SetParent(transform, false); LootSeen.Bind(Loot, shapes, body.transform); }
            if (look != null) look.AddComponent<SurvivorMotion>().Bind(this);
            Game.Began += _ => { Infected.Reset(); Loot.Reset(); Entries.Restore(); Camp.Reset(); Siege.Reset(); Events.Reset(); Rest.Close(); SyncClock(); };
            controls = ControlSettingsStore.Load(); pad.Settings = controls;
            if (Sounds != null) { Sound = gameObject.AddComponent<WorldSound>(); Sound.Bind(this, Sounds); }
            if (look != null) { Sights = new GameObject("Sights").AddComponent<Sights>(); Sights.transform.SetParent(transform, false); Sights.Bind(this); }
            Feel = new GameObject("Feel").AddComponent<Feel>(); Feel.transform.SetParent(transform, false); Feel.Bind(this);
            Game.Open(saveDirectory, seed);
            Infected.Tick(1, true);
            Follow(1);
        }

        /// <summary>仕事に合う姿を名前で選び、無ければ順番に使う。</summary>
        int PickLook(string kind)
        {
            string want = kind switch { "medic" or "patient" => "Medic", "fisher" or "keeper" or "passenger" => "Fisher", "logger" or "ranger" => "Woods", "resident" => "Towns", _ => "Drifter" };
            for (int i = 0; i < InfectedLooks.Length; i++) if (InfectedLooks[i].name.Contains(want)) return i;
            return turn++ % InfectedLooks.Length;
        }
        int turn;

        /// <summary>見た目だけを付ける。当たり判定は仕組みの側が持つので外す。</summary>
        static GameObject Dress(GameObject prefab, Transform parent, int layer)
        {
            var o = Instantiate(prefab, parent, false);
            foreach (var c in o.GetComponentsInChildren<Collider>()) c.enabled = false;
            foreach (var t in o.GetComponentsInChildren<Transform>()) t.gameObject.layer = layer;
            return o;
        }

        (Vector3, float) StartPoint(int seed)
        {
            var far = Coast.Pick(starts, Infected != null ? Infected.Homes : null, seed); if (far is (Vector3 at, float turn)) return (at, turn);
            if (starts.Count == 0) return (Vector3.up, 0);
            var m = starts[(seed & int.MaxValue) % starts.Count];
            Vector3 p = NavMesh.SamplePosition(m.transform.position, out var hit, 3, NavMesh.AllAreas) ? hit.position : m.transform.position;
            return (p + Vector3.up * 0.05f, m.transform.eulerAngles.y);
        }

        void SyncClock()
        {
            var w = WorldEnvironment.Instance;
            if (w == null) return;
            w.run = false;                      // 時刻は人生の記録が持つ
            w.Snap(Game.Life.ClockHours, (Weather)(int)Sky);
        }

        /// <summary>今の天気。生存者の種と時間で決まる。</summary>
        public Sky Sky => ForcedSky ?? Skies.At(Game.Life.Seed, StartHour(Game.Life.Seed), Game.HoursAlive);
        public Sky? ForcedSky;                    // 撮影と試験用
        static float StartHour(int seed) => 7 + 4 * (float)new System.Random(seed).NextDouble();
        float skyIn;

        /// <summary>カメラの中央から出し、主人公より手前の物には当てない。</summary>
        Ray AimRay()
        {
            Vector3 o = Eye.transform.position, d = Eye.transform.forward;
            return new Ray(o + d * Mathf.Max(0, Vector3.Dot(Game.Player.View.position - o, d)), d);
        }

        void Update() { if (Game != null) Step(Mathf.Min(Time.deltaTime, 0.05f)); }

        void Step(float dt)
        {
            var read = Override ?? ReadInput(dt); Raw = read;            // 止めている間も読み続け、閉じた瞬間に押しっぱなしのボタンが効かないようにする
            var frame = Blocked ? default : read; if (Sights != null) { frame.LookX *= Sights.LookScale; frame.LookY *= Sights.LookScale; } Frame = frame;
            Aiming = frame.Has(Act.Aim) && !Game.Player.Sprinting;
            Game.Tick(frame, dt);
            if (Game.Life == null) return;
            var w = WorldEnvironment.Instance; if (w != null) { w.hour = Game.Life.ClockHours; if ((skyIn -= dt) <= 0) { skyIn = 2; w.weather = (Weather)(int)Sky; } }
            if (!Game.Paused) { Infected.Tick(dt); Camp.Tick(dt); if (Game.Life == null) return; Siege.Tick(dt); Rest.Tick(dt); Events.Tick(dt); }
            if (frame.Hit(Act.Torch)) Lamp.Toggle();
            Follow(dt, frame.Has(Act.Aim));
            bool any = Loot.Reachable(new Ray(Eye.transform.position, Eye.transform.forward), out var near);
            InReach = near; LootInReach = any ? near.Spot : -1;
            DoorInReach = any ? null : Entries.Reachable(new Ray(Eye.transform.position, Eye.transform.forward));      // 物を拾うのを先にする
            System.Action camp = null, note = null; var paper = Rest.Paper(new Ray(Eye.transform.position, Eye.transform.forward), out note, any ? Mathf.Min(0.975f, Loot.Facing(near, Eye.transform.forward) - 0.02f) : 0.55f);      // 品物よりまっすぐ見ている紙は、先に読む
            if (paper.Any) Offer = paper;
            else if (any) Offer = new Offer { Key = "offer.take", Icon = "search", Name = near.Item.Count > 1 ? near.Item.Type.Name + "  " + near.Item.Count : near.Item.Type.Name, Enabled = true };
            else if (DoorInReach != null) { bool can = DoorInReach.Open || DoorInReach.CanOpen(Game.Player.transform.position); bool broken = DoorInReach.Open && Entries.IsBroken(DoorInReach); Offer = broken ? new Offer { Key = "offer.door_broken", Icon = "door" } : new Offer { Key = !can ? "offer.door_locked" : DoorInReach.Open ? "offer.door_close" : "offer.door_open", Icon = "door", Enabled = can }; }
            else { Offer = Rest.Paper(new Ray(Eye.transform.position, Eye.transform.forward), out camp); if (!Offer.Any) Offer = Events.Look(out camp); if (!Offer.Any) Offer = Camp.Look(out camp); if (!Offer.Any) Offer = Workshop.Look(out camp); if (!Offer.Any) Offer = Rest.Bed(out camp); }
            if (frame.Hit(Act.Interact)) { if (paper.Any) note(); else if (any) Loot.Collect(near); else if (DoorInReach != null) Entries.Use(DoorInReach); else if (camp != null && Offer.Enabled) camp(); }
            Lamp.Tick(dt);
        }

        ControlFrame ReadInput(float dt)
        {
            if (screen.x != Screen.width || screen.y != Screen.height)
            {
                screen = new Vector2Int(Screen.width, Screen.height);
                float ppp = DisplayScale.PixelsPerPoint;
                touch.Apply(controls, Mathf.Min(screen.x, screen.y) / ppp > 600, Screen.safeArea, ppp);
            }
            touch.PollScreen(); touch.Settle(dt, Game.Life != null && Game.Life.Body.CanSprint);
            return mixer.Mix(touch.Take(), touch.Touching, pad.Read(dt), pad.Connected);
        }

        /// <summary>肩越しのカメラ。壁があれば手前へ寄せ、戻る時はゆっくり。</summary>
        void Follow(float dt, bool aiming = false)
        {
            var view = Game.Player.View;
            var air = Vargsund.World.WorldEnvironment.Instance; room = Mathf.MoveTowards(room, air != null && air.Sample(view.position - Vector3.up * 1.5f).indoor ? 1 : 0, dt * 2.2f); float close = Mathf.SmoothStep(0, 1, room);
            float side = aiming ? 0.52f : Mathf.Lerp(0.72f, 0.46f, close), wanted = aiming ? 1.35f : Mathf.Lerp(3.5f, 1.75f, close);   // ふだんは足もとまで見え、主人公は左寄り。家の中では背中のすぐ後ろへ寄る
            float tight = 1 - Mathf.InverseLerp(0.7f, 1.7f, boom);      // 壁が迫った時は、頭ごしに見下ろして前をふさがない
            Vector3 pivot = view.position + Vector3.up * ((aiming ? 0.04f : -0.12f) + 0.19f * tight);
            if (Physics.SphereCast(pivot, 0.14f, view.right, out var s, side, WorldLink.Walls, QueryTriggerInteraction.Ignore)) side = Mathf.Max(0, s.distance - 0.02f);
            pivot += view.right * side;
            float free = Physics.SphereCast(pivot, 0.16f, -view.forward, out var h, wanted, WorldLink.Walls, QueryTriggerInteraction.Ignore) ? h.distance : wanted;
            boom = free < boom ? free : Mathf.Lerp(boom, free, 1 - Mathf.Exp(-6 * dt));
            Eye.fieldOfView = Mathf.Lerp(Eye.fieldOfView, aiming ? 58 : Mathf.Max(Mathf.Lerp(72, 58, Mathf.InverseLerp(0.5f, 1.9f, boom)), Mathf.Lerp(58, 67, close)), dt >= 1 ? 1 : 1 - Mathf.Exp(-5 * dt));       // 狭い室内では視野を広げ、頭と壁で画面がふさがらないようにする
            Eye.transform.SetPositionAndRotation(pivot - view.forward * boom, view.rotation * Quaternion.Euler(aiming ? 0 : 11 * tight, 0, 0));      // 狭い所では少し見下ろし、目の前に来た相手を画面に残す
            if (Feel != null) Feel.Shake(Eye.transform, dt);
        }

        void OnApplicationPause(bool paused) { if (paused) touch.Clear(); }
        void OnApplicationFocus(bool focused) { if (!focused) touch.Clear(); }
    }
}
