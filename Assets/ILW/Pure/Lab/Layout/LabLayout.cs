using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Campus;

namespace ILW.Lab.Layout
{
    /// <summary>
    /// 中央ロビーの壁ぞいの、研究室を置ける場所。入口（南の壁の中央）から見て左手前から時計回りの順。
    /// </summary>
    public enum LabSlot
    {
        SouthWest, West1, West2, West3, North1, North2, North3, East1, East2, East3, SouthEast,
    }

    /// <summary>研究室1つの、配置に必要な情報（教材データから作る）。</summary>
    public readonly struct LabRoomSpec
    {
        public LabRoomSpec(string id, string name, LabSlot? preferredSlot = null)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("研究室の ID が空。", nameof(id));
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("研究室の名前が空：" + id, nameof(name));
            Id = id;
            Name = name;
            PreferredSlot = preferredSlot;
        }

        public string Id { get; }
        public string Name { get; }
        /// <summary>置きたい場所（無ければ空いている場所に時計回りの順で置く）。</summary>
        public LabSlot? PreferredSlot { get; }
    }

    /// <summary>研究室の配置。</summary>
    public sealed class LabRoomPlan
    {
        internal LabRoomPlan(string id, string name, LabSlot slot, Box2 area, Vec2 door, Direction into)
        {
            Id = id; Name = name; Slot = slot; Area = area; Door = door; Into = into;
        }

        public string Id { get; }
        public string Name { get; }
        public LabSlot Slot { get; }
        /// <summary>研究室の内側（壁の中心線で囲んだ範囲）。</summary>
        public Box2 Area { get; }
        /// <summary>ドアの中心（ロビーと研究室の境の壁の上）。</summary>
        public Vec2 Door { get; }
        /// <summary>ロビーからドアを通って研究室へ入る向き。</summary>
        public Direction Into { get; }
        /// <summary>実験装置（今は案内の端末）の位置。ドアからまっすぐ奥。</summary>
        public Vec2 Device => Door + Directions.Unit(Into) * LabLayout.DeviceDepth;
        /// <summary>装置の前に立つ位置。</summary>
        public Vec2 StandPoint => Door + Directions.Unit(Into) * (LabLayout.DeviceDepth - 1.7f);
        /// <summary>装置を見る向き（研究室の奥）。</summary>
        public float StageYaw => Directions.Yaw(Into);
        public override string ToString() => Name;
    }

    /// <summary>ALGORITHM LAB 全体の配置。</summary>
    public sealed class LabPlan
    {
        internal LabPlan(IReadOnlyList<LabRoomPlan> rooms) => Rooms = rooms;

        public Box2 Lobby => LabLayout.Lobby;
        /// <summary>キャンパスから来たときに立つ位置（入口の少し内側、北を向く）。</summary>
        public Vec2 Spawn => new Vec2(0f, Lobby.MinZ + 3.5f);
        public float SpawnYaw => 0f;
        /// <summary>入口（キャンパスへの連絡通路。南の壁の中央）。</summary>
        public Vec2 Entrance => new Vec2(0f, Lobby.MinZ);
        /// <summary>ここに入ると「キャンパスに戻りますか？」を出す。</summary>
        public Box2 ExitTrigger => new Box2(-LabLayout.EntranceWidth / 2f, Lobby.MinZ, LabLayout.EntranceWidth / 2f, Lobby.MinZ + 1.4f);
        public IReadOnlyList<LabRoomPlan> Rooms { get; }
        /// <summary>研究室を置いていない場所（壁のまま）。</summary>
        public IEnumerable<LabSlot> FreeSlots => LabLayout.Order.Where(s => Rooms.All(r => r.Slot != s));

        public LabRoomPlan Room(string id) =>
            Rooms.FirstOrDefault(r => r.Id == id) ?? throw new KeyNotFoundException("研究室 " + id + " が無い。");

        public IEnumerable<Box2> Areas => new[] { Lobby }.Concat(Rooms.Select(r => r.Area));

        /// <summary>行き来できるところ（研究室のドア）。</summary>
        public IEnumerable<Box2> Openings => Rooms.Select(r =>
        {
            var into = Directions.Unit(r.Into);
            var side = new Vec2(into.Z, -into.X);
            var d = LabLayout.DoorWidth / 2f;
            return Box2.Span(r.Door - into * 0.6f + side * d, r.Door + into * 0.6f - side * d);
        });

        public Box2 Bounds => Areas.Aggregate((a, b) => a.Union(b));
    }

    /// <summary>
    /// ALGORITHM LAB の配置（設計：docs/ALGORITHM_LAB_DESIGN.md §2）。
    /// 正方形の中央ロビーの壁ぞいに研究室を並べる（西・北・東の壁に3つずつ、南の壁に入口の左右で2つ：全部で11か所）。
    /// 置きたい場所の決まった研究室を先に置き、残りは入口の左手前から時計回りの順に空いている場所へ置く。
    /// 12 部屋以上は今は置けない（外側に2重目の輪を作るのは未実装）：黙って重ねず、例外で知らせる。
    /// </summary>
    public static class LabLayout
    {
        public const float LobbyHalf = 13f;
        public static readonly Box2 Lobby = new Box2(-LobbyHalf, -LobbyHalf, LobbyHalf, LobbyHalf);
        public const float LobbyHeight = 8f;
        public const float RoomWidth = 8f;
        public const float RoomDepth = 10f;
        public const float RoomHeight = 6f;
        public const float DoorWidth = 1.6f;
        public const float EntranceWidth = 3.2f;
        public const float DeviceDepth = 6.5f;

        /// <summary>入口の左手前から時計回り。</summary>
        public static IReadOnlyList<LabSlot> Order { get; } = (LabSlot[])Enum.GetValues(typeof(LabSlot));

        public static int Capacity => Order.Count;

        /// <summary>場所の名前（教材データに書く名前）から場所へ。</summary>
        public static bool TryParseSlot(string text, out LabSlot slot) => Enum.TryParse(text, false, out slot) && Enum.IsDefined(typeof(LabSlot), slot);

        /// <summary>場所の、壁の外向きの向きと、ドアの中心。</summary>
        public static (Direction outward, Vec2 door) SlotGeometry(LabSlot slot)
        {
            var h = LobbyHalf;
            switch (slot)
            {
                case LabSlot.SouthWest: return (Direction.South, new Vec2(-8f, -h));
                case LabSlot.West1: return (Direction.West, new Vec2(-h, -8f));
                case LabSlot.West2: return (Direction.West, new Vec2(-h, 0f));
                case LabSlot.West3: return (Direction.West, new Vec2(-h, 8f));
                case LabSlot.North1: return (Direction.North, new Vec2(-8f, h));
                case LabSlot.North2: return (Direction.North, new Vec2(0f, h));
                case LabSlot.North3: return (Direction.North, new Vec2(8f, h));
                case LabSlot.East1: return (Direction.East, new Vec2(h, 8f));
                case LabSlot.East2: return (Direction.East, new Vec2(h, 0f));
                case LabSlot.East3: return (Direction.East, new Vec2(h, -8f));
                case LabSlot.SouthEast: return (Direction.South, new Vec2(8f, -h));
                default: throw new ArgumentOutOfRangeException(nameof(slot), slot, null);
            }
        }

        public static LabPlan Plan(IEnumerable<LabRoomSpec> specs)
        {
            if (specs == null) throw new ArgumentNullException(nameof(specs));
            var list = specs.ToList();
            var dupId = list.GroupBy(s => s.Id).FirstOrDefault(g => g.Count() > 1);
            if (dupId != null) throw new ArgumentException("研究室 " + dupId.Key + " が2回ある。");
            if (list.Count > Capacity)
                throw new InvalidOperationException("研究室が " + list.Count + " 個あり、ロビーの周りに置ききれない（最大 " + Capacity
                                                    + "）。外側に2重目の輪を作る配置は未実装。");
            var dupSlot = list.Where(s => s.PreferredSlot.HasValue).GroupBy(s => s.PreferredSlot.Value).FirstOrDefault(g => g.Count() > 1);
            if (dupSlot != null) throw new ArgumentException("場所 " + dupSlot.Key + " を置きたい研究室が2つある：" + string.Join("・", dupSlot.Select(s => s.Id)));

            var taken = new Dictionary<LabSlot, LabRoomSpec>();
            foreach (var s in list.Where(s => s.PreferredSlot.HasValue)) taken[s.PreferredSlot.Value] = s;
            var free = new Queue<LabSlot>(Order.Where(s => !taken.ContainsKey(s)));
            foreach (var s in list.Where(s => !s.PreferredSlot.HasValue)) taken[free.Dequeue()] = s;

            var rooms = new List<LabRoomPlan>();
            foreach (var slot in Order)
            {
                if (!taken.TryGetValue(slot, out var spec)) continue;
                var (outward, door) = SlotGeometry(slot);
                var into = Directions.Unit(outward);
                var side = Directions.Unit(Directions.Left(outward));
                var a = door + side * (RoomWidth / 2f);
                var b = door - side * (RoomWidth / 2f) + into * RoomDepth;
                rooms.Add(new LabRoomPlan(spec.Id, spec.Name, slot, Box2.Span(a, b), door, outward));
            }
            return new LabPlan(rooms);
        }
    }
}
