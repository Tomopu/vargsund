using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Vargsund.Core;
using Vargsund.Game;
using Vargsund.World;

namespace Vargsund.App
{
    /// <summary>
    /// 近くの感染者だけを動かす。同時に最大12体。遠ざかった個体は片づけ、倒した個体は同じ人生の間は戻さない。
    /// 目の前に急に現れないよう、近すぎる所や見えている所には出さない。
    /// </summary>
    public sealed class Population
    {
        public const int Most = 12;
        const float Appear = 95, Vanish = 135, TooClose = 28, SafeStart = 60, SafeSeconds = 90;

        public Func<string, GameObject> MakeLook;            // 種類ごとの見た目。無ければ当たり判定だけ
        readonly GameSession game;
        readonly List<WorldMarker> homes = new List<WorldMarker>();
        readonly Dictionary<int, InfectedActor> alive = new Dictionary<int, InfectedActor>();
        /// <summary>倒した持ち場。ゲーム内で2日近くたつと、別の個体が流れてくる。</summary>
        bool Killed(int home)
        {
            var l = game.Life; if (l == null) return false; int k = l.KilledHomes.IndexOf(home); if (k < 0) return false;
            if (k < l.KilledAt.Count && game.HoursAlive - l.KilledAt[k] < Pressure.InfectedBack) return true;
            l.KilledHomes.RemoveAt(k); if (k < l.KilledAt.Count) l.KilledAt.RemoveAt(k); return false;
        }
        readonly HashSet<int> counted = new HashSet<int>();
        readonly List<(float d, int i)> near = new List<(float, int)>();
        float checkIn;

        public int Count => alive.Count;
        public IReadOnlyList<WorldMarker> Homes => homes;
        public Population(GameSession game)
        {
            this.game = game;
            foreach (var m in WorldMarker.All) if (m.type == MarkerType.Infected) homes.Add(m);
        }

        // 出来事などで、持ち場と関係なく現れる個体。数の上限には一緒に数える
        readonly List<InfectedActor> guests = new List<InfectedActor>();
        public int Standing { get { int n = 0; foreach (var a in game.Infected) if (a.Mind.State != InfectedState.Dead) n++; return n; } }
        /// <summary>そこに1体呼ぶ。上限いっぱい、近すぎる、見えている所には出さず、null を返す。</summary>
        public InfectedActor Call(string kind, Vector3 at)
        {
            float d = Vector3.Distance(game.Player.transform.position, at); if (Standing >= Most || d < TooClose || d < 60 && !Hidden(at)) return null;
            var a = Make(kind, at, Quaternion.Euler(0, UnityEngine.Random.value * 360, 0)); if (a != null) guests.Add(a); return a;
        }

        public void Reset() { foreach (var a in guests) if (a != null) Drop(a); guests.Clear(); foreach (var a in alive.Values) Drop(a); alive.Clear(); counted.Clear(); checkIn = 0; }

        public void Tick(float dt, bool first = false)
        {
            checkIn -= dt;
            if (checkIn > 0) return;
            checkIn = 0.5f;
            Vector3 p = game.Player.transform.position;
            bool newcomer = game.Life != null && game.Life.Body.SecondsAlive < SafeSeconds;   // 漂着した直後は、近くに出さない
            near.Clear();
            for (int i = 0; i < homes.Count; i++)
            {
                float d = Vector3.Distance(p, homes[i].transform.position);
                if (alive.TryGetValue(i, out var a))
                {
                    if (a.Mind.State == InfectedState.Dead && counted.Add(i)) { game.Life.KilledHomes.Add(i); game.Life.KilledAt.Add(game.HoursAlive); }
                    if (Vector3.Distance(p, a.transform.position) > Vanish) { Drop(a); alive.Remove(i); counted.Remove(i); }
                }
                else if (d < Appear && !Killed(i) && (d > TooClose && (d > 60 || Hidden(homes[i].transform.position)) || first && d > SafeStart) && !(newcomer && d < SafeStart)) near.Add((d, i));
            }
            for (int k = guests.Count - 1; k >= 0; k--) if (Vector3.Distance(p, guests[k].transform.position) > Vanish) { Drop(guests[k]); guests.RemoveAt(k); }
            near.Sort();
            int limit = Pressure.Crowd(game.HoursAlive, game.Night, Most), standing = Standing;
            if (alive.Count >= Most + 6) Clean(p);
            foreach (var (_, i) in near)
            {
                if (standing >= limit) break; standing++;
                var a = Make(homes[i].kind, homes[i].transform.position, homes[i].transform.rotation);
                if (a != null) alive.Add(i, a);
            }
        }

        /// <summary>倒れた体が増えすぎたら、遠くて見えていないものから片づける。</summary>
        void Clean(Vector3 p)
        {
            int far = -1; float best = 25;
            foreach (var kv in alive) { if (kv.Value.Mind.State != InfectedState.Dead) continue; float d = Vector3.Distance(p, kv.Value.transform.position); if (d > best) { best = d; far = kv.Key; } }
            if (far >= 0) { Drop(alive[far]); alive.Remove(far); counted.Remove(far); }
        }

        bool Hidden(Vector3 at) => Physics.Linecast(game.Player.View.position, at + Vector3.up * 1.5f, WorldLink.Walls, QueryTriggerInteraction.Ignore);

        InfectedActor Make(string kind, Vector3 at, Quaternion facing)
        {
            if (!NavMesh.SamplePosition(at, out var hit, 2.5f, NavMesh.AllAreas)) return null;
            var o = new GameObject("Infected " + kind) { layer = WorldLink.InfectedLayer };
            o.SetActive(false);      // 場所を決めてから動かし始める
            o.transform.SetPositionAndRotation(hit.position, facing);
            var agent = o.AddComponent<NavMeshAgent>(); agent.radius = 0.3f; agent.height = 1.8f;
            var actor = o.AddComponent<InfectedActor>(); actor.Walls = WorldLink.Walls; actor.Kind = kind;
            var build = InfectedBuild.Of(kind, UnityEngine.Random.value); actor.Mind.Health = build.Health; actor.Run = build.Run; actor.Power = build.Power;
            actor.Eyes = new GameObject("Eyes").transform; actor.Eyes.SetParent(o.transform, false); actor.Eyes.localPosition = Vector3.up * 1.62f;
            Zone(actor, BodyPart.Head, 1.66f, 0.13f, 0.28f); Zone(actor, BodyPart.Torso, 1.2f, 0.22f, 0.7f); Zone(actor, BodyPart.Leg, 0.45f, 0.2f, 0.9f);
            var look = MakeLook?.Invoke(kind);
            if (look != null) { look.transform.SetParent(o.transform, false); actor.Female = look.name.Contains("InfectedTowns"); }      // 女性の姿には女性の声
            o.SetActive(true);
            game.Add(actor);
            return actor;
        }

        static void Zone(InfectedActor a, BodyPart part, float y, float radius, float height)
        {
            var o = new GameObject(part.ToString()) { layer = WorldLink.InfectedLayer };
            o.transform.SetParent(a.transform, false); o.transform.localPosition = Vector3.up * y;
            var c = o.AddComponent<CapsuleCollider>(); c.radius = radius; c.height = height; c.isTrigger = true;
            var z = o.AddComponent<HitZone>(); z.Owner = a; z.Part = part;
        }

        void Drop(InfectedActor a) { game.Remove(a); UnityEngine.Object.Destroy(a.gameObject); }
    }

    /// <summary>手の届く所にある物1つ。Spot は世界の物資の番号、Dropped は自分や誰かが置いた物。</summary>
    public struct NearbyItem { public ItemStack Item; public int Spot; public DroppedItem Dropped; public float Distance; }

    /// <summary>落ちている物。中身は種で決まり、取った場所の番号だけを人生の記録に残す。</summary>
    public sealed class LootField
    {
        readonly GameSession game;
        readonly List<(WorldMarker m, int index)> spots = new List<(WorldMarker, int)>();
        readonly Dictionary<int, ItemStack> found = new Dictionary<int, ItemStack>();

        public LootField(GameSession game)
        {
            this.game = game;
            var all = new List<WorldMarker>();
            foreach (var m in WorldMarker.All) if (m.type == MarkerType.Loot) all.Add(m);
            // 読み込みの順番に左右されないよう、位置で並べて番号を付ける
            all.Sort((a, b) => { var p = a.transform.position; var q = b.transform.position; int c = p.x.CompareTo(q.x); return c != 0 ? c : (c = p.z.CompareTo(q.z)) != 0 ? c : p.y.CompareTo(q.y); });
            for (int i = 0; i < all.Count; i++) spots.Add((all[i], i));
            Spread(all);
        }

        /// <summary>屋内の置き場には、同じ棚や床の少し離れた所にも品物を置く。番号は後ろに足すので、前の記録とずれない。</summary>
        void Spread(List<WorldMarker> all)
        {
            var dice = new System.Random(4021);
            foreach (var m in all)
            {
                if (!m.indoor || m.kind == "starter") continue; Vector3 p = m.transform.position; int put = 0; float first = (float)dice.NextDouble() * 360;
                for (int k = 0; k < 8 && put < 1; k++)
                {
                    var q = p + Quaternion.Euler(0, first + k * 45, 0) * Vector3.forward * 0.42f;
                    if (Physics.Linecast(p + Vector3.up * 0.12f, q + Vector3.up * 0.12f, WorldLink.Walls, QueryTriggerInteraction.Ignore)) continue;
                    if (!Physics.Raycast(q + Vector3.up * 0.25f, Vector3.down, out var h, 0.4f, WorldLink.Walls, QueryTriggerInteraction.Ignore) || Mathf.Abs(h.point.y - p.y) > 0.08f || h.normal.y < 0.9f) continue;
                    more.Add(spots.Count, h.point); spots.Add((m, spots.Count)); put++;
                }
            }
        }
        readonly Dictionary<int, Vector3> more = new Dictionary<int, Vector3>();

        public int Spots => spots.Count;
        public event System.Action Changed;                 // 見えている物が変わった
        public event System.Action<ItemStack> Picked;      // 鞄に入れた
        public event System.Action<ItemStack> Worn;        // 落ちていた物をそのまま身に着けた
        static readonly List<string> names = new List<string>();
        static string Key(int i) { while (names.Count <= i) names.Add("loot" + names.Count); return names[i]; }      // 毎フレーム呼ばれるので作り置く

        public ItemStack At(int i)
        {
            if (game.Life == null || game.Life.SearchedPlaces.Contains(Key(i)) && !Refill(i)) return null;
            if (!found.TryGetValue(i, out var s)) { int again = 0; foreach (int r in game.Life.Refills) if (r == i) again++; found[i] = s = WorldLink.Roll(spots[i].m, i, unchecked(game.Life.Seed + again * 104729)); }
            return s;
        }

        /// <summary>漁ってから数日たち、離れている場所には、別の物が見つかる。</summary>
        bool Refill(int i)
        {
            var l = game.Life; int k = l.SearchedPlaces.IndexOf(Key(i)); if (k < 0 || k >= l.SearchedAt.Count || game.HoursAlive - l.SearchedAt[k] < Pressure.LootBack) return false;
            if ((Position(i) - game.Player.transform.position).sqrMagnitude < 60 * 60) return false;
            l.SearchedPlaces.RemoveAt(k); l.SearchedAt.RemoveAt(k); l.Refills.Add(i); found.Remove(i); return true;
        }

        /// <summary>手が届き、間に壁が無く、いちばん正面にある物。</summary>
        public bool Reachable(Ray look, out NearbyItem best, float reach = 2.2f)
        {
            best = default; float score = 0.55f; Vector3 eye = game.Player.View.position;
            if (game.Life == null) return false;
            bool Better(Vector3 at, out float s, out float d)
            {
                Vector3 to = at - eye; d = to.magnitude; s = Vector3.Dot(look.direction, to / Mathf.Max(d, 0.01f));
                return d <= reach && s > score && !Physics.Raycast(eye, to / d, d - 0.25f, WorldLink.Walls, QueryTriggerInteraction.Ignore);
            }
            for (int i = 0; i < spots.Count; i++)
                if ((Position(i) - eye).sqrMagnitude <= reach * reach && At(i) != null && Better(Position(i), out float s, out float d))
                { score = s; best = new NearbyItem { Item = At(i), Spot = i, Distance = d }; }
            foreach (var x in game.Life.Dropped)
                if (Better(new Vector3(x.X, x.Y + 0.08f, x.Z), out float s, out float d)) { score = s; best = new NearbyItem { Item = x.Item, Spot = -1, Dropped = x, Distance = d }; }
            return best.Item != null;
        }

        /// <summary>その品物を、どれだけまっすぐ見ているか（1 = 真正面）。</summary>
        public float Facing(NearbyItem n, Vector3 look)
        { Vector3 at = n.Spot >= 0 ? Position(n.Spot) : n.Dropped != null ? new Vector3(n.Dropped.X, n.Dropped.Y + 0.08f, n.Dropped.Z) : game.Player.View.position + look; return Vector3.Dot(look, (at - game.Player.View.position).normalized); }

        /// <summary>拾う。入りきらない分はその場に残る。</summary>
        public bool PickUp(int i)
        {
            var s = At(i);
            if (s == null) return false;
            int before = s.Count;
            game.Life.Pack.Add(s);
            After(new NearbyItem { Item = s, Spot = i }, before);
            if (s.Count < before) Picked?.Invoke(s);
            return s.Count < before;
        }

        /// <summary>周囲の一覧。壁の向こうの物は出さない。近い順。</summary>
        public void Nearby(List<NearbyItem> output, float radius = 2.4f)
        {
            output.Clear();
            if (game.Life == null) return;
            Vector3 feet = game.Player.transform.position;
            for (int i = 0; i < spots.Count; i++)
            {
                float d = Vector3.Distance(feet, Position(i));
                if (d > radius || At(i) == null || Blocked(Position(i))) continue;
                output.Add(new NearbyItem { Item = At(i), Spot = i, Distance = d });
            }
            foreach (var x in game.Life.Dropped)
            {
                var p = new Vector3(x.X, x.Y, x.Z); float d = Vector3.Distance(feet, p);
                if (d <= radius && !Blocked(p)) output.Add(new NearbyItem { Item = x.Item, Spot = -1, Dropped = x, Distance = d });
            }
            output.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        }

        bool Blocked(Vector3 p)
        {
            Vector3 eye = game.Player.View.position, to = p + Vector3.up * 0.12f - eye;
            return Physics.Raycast(eye, to.normalized, Mathf.Max(0, to.magnitude - 0.25f), WorldLink.Walls, QueryTriggerInteraction.Ignore);
        }

        /// <summary>目の前の物を取る。空いている所に着けられる服・袋・武器は、そのまま身に着ける。流れ着いた時のすり切れた服は、拾った服に着替えて足もとへ置く。</summary>
        public bool Collect(NearbyItem n)
        {
            var pack = game.Life.Pack; var t = n.Item.Type; Slot at = t.Wears;
            if (at == Slot.None && (t.Kind == ItemKind.Gun || t.Kind == ItemKind.Melee))
                foreach (var s in new[] { Slot.Hand, Slot.Back, Slot.Hip }) if (pack[s] == null && Inventory.Suits(t, s)) { at = s; break; }
            if (at != Slot.None)
            {
                var old = pack[at]; if (old == null) { if (Wear(n, at)) return true; }
                else if (t.Wears != Slot.None && old.Id.StartsWith("worn_") && !n.Item.Id.StartsWith("worn_") && Wear(n, at)) { Drop(old); return true; }
            }
            return Take(n);
        }

        /// <summary>空いている所へ拾う。</summary>
        public bool Take(NearbyItem n) { int before = n.Item.Count; game.Life.Pack.Add(n.Item); After(n, before); if (n.Item.Count < before) Picked?.Invoke(n.Item); return n.Item.Count < before; }

        /// <summary>選んだマスへ拾う。</summary>
        public bool Take(NearbyItem n, Container c, int x, int y, bool turned)
        { int before = n.Item.Count; int put = game.Life.Pack.Insert(n.Item, c, x, y, turned); After(n, before); if (put > 0) Picked?.Invoke(n.Item); return put > 0; }

        /// <summary>落ちている服や武器を、そのまま身に着ける。</summary>
        public bool Wear(NearbyItem n, Slot at)
        {
            int before = n.Item.Count;
            if (!game.Life.Pack.Equip(n.Item, at)) return false;
            Forget(n); Worn?.Invoke(n.Item);
            return before > 0;
        }

        /// <summary>足もとに置く。脱げない時は false。</summary>
        public bool Drop(ItemStack s)
        {
            if (!game.Life.Pack.Release(s)) return false;
            Put(s, game.Player.transform.position + game.Player.transform.forward * 0.5f);
            return true;
        }

        /// <summary>品物を地面に置く。持ち物から外す処理はしない。</summary>
        public void Lay(ItemStack s, Vector3 p) => Put(s, p);

        void Put(ItemStack s, Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up, Vector3.down, out var h, 3, WorldLink.Walls, QueryTriggerInteraction.Ignore)) p = h.point;
            else p = game.Player.transform.position;
            game.Life.Dropped.Add(new DroppedItem { Item = s, X = p.x, Y = p.y, Z = p.z }); Changed?.Invoke();
        }

        /// <summary>一部だけ拾った物資は「置いた物」に移す。読み直した時に元の数へ戻って増えるのを防ぐ。</summary>
        void After(NearbyItem n, int before)
        {
            if (n.Item.Count == before) return;
            if (n.Item.Count == 0) { Forget(n); return; }
            if (n.Spot >= 0) { Forget(n); Put(n.Item, Position(n.Spot)); }
        }

        void Forget(NearbyItem n)
        {
            if (n.Dropped != null) game.Life.Dropped.Remove(n.Dropped);
            else { while (game.Life.SearchedAt.Count < game.Life.SearchedPlaces.Count) game.Life.SearchedAt.Add(game.HoursAlive); game.Life.SearchedPlaces.Add(Key(n.Spot)); game.Life.SearchedAt.Add(game.HoursAlive); found.Remove(n.Spot); }
            Changed?.Invoke();
        }

        public Vector3 Position(int i) => more.TryGetValue(i, out var p) ? p : spots[i].m.transform.position;
        public IReadOnlyList<DroppedItem> Dropped => game.Life != null ? game.Life.Dropped : (IReadOnlyList<DroppedItem>)Array.Empty<DroppedItem>();
        public void Reset() { found.Clear(); Changed?.Invoke(); }

        /// <summary>倒した感染者が持っていた物を、体のそばに落とす。3人に1人ほど。</summary>
        public void Fall(string kind, Vector3 at)
        {
            if (game.Life == null) return;
            var dice = new System.Random(unchecked(game.Life.Seed * 31 ^ game.Life.InfectedKilled * 7919 ^ (int)(at.x * 10)));
            if (dice.NextDouble() > 0.35) return;
            var place = kind switch { "medic" or "patient" => LootPlace.Clinic, "fisher" or "keeper" or "passenger" => LootPlace.Shore, "logger" or "ranger" => LootPlace.Sawmill, _ => LootPlace.House };
            var s = Catalog.Roll(place, dice); if (s == null) return;
            float a = (float)dice.NextDouble() * Mathf.PI * 2;
            Put(s, at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 0.55f);
        }
    }
}
