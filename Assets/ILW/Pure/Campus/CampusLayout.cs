using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core;

namespace ILW.Campus
{
    /// <summary>床の上の点（x：東、z：北。単位 m）。</summary>
    public readonly struct Vec2 : IEquatable<Vec2>
    {
        public Vec2(float x, float z) { X = x; Z = z; }
        public float X { get; }
        public float Z { get; }
        public float Length => (float)Math.Sqrt(X * X + Z * Z);
        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Z + b.Z);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Z - b.Z);
        public static Vec2 operator *(Vec2 a, float k) => new Vec2(a.X * k, a.Z * k);
        public static float Distance(Vec2 a, Vec2 b) => (a - b).Length;
        public bool Equals(Vec2 o) => X == o.X && Z == o.Z;
        public override bool Equals(object obj) => obj is Vec2 o && Equals(o);
        public override int GetHashCode() => X.GetHashCode() * 397 ^ Z.GetHashCode();
        public override string ToString() => "(" + X + ", " + Z + ")";
    }

    /// <summary>床の上の、軸に沿った長方形。</summary>
    public readonly struct Box2
    {
        public Box2(float minX, float minZ, float maxX, float maxZ)
        {
            if (maxX < minX || maxZ < minZ) throw new ArgumentException("長方形の向きが逆。");
            MinX = minX; MinZ = minZ; MaxX = maxX; MaxZ = maxZ;
        }

        /// <summary>2点を対角とする長方形（順番は問わない）。</summary>
        public static Box2 Span(Vec2 a, Vec2 b) =>
            new Box2(Math.Min(a.X, b.X), Math.Min(a.Z, b.Z), Math.Max(a.X, b.X), Math.Max(a.Z, b.Z));

        public float MinX { get; }
        public float MinZ { get; }
        public float MaxX { get; }
        public float MaxZ { get; }
        public float Width => MaxX - MinX;
        public float Depth => MaxZ - MinZ;
        public Vec2 Center => new Vec2((MinX + MaxX) / 2f, (MinZ + MaxZ) / 2f);

        /// <summary>内側にある（境界を含む）。</summary>
        public bool Contains(Vec2 p) => p.X >= MinX && p.X <= MaxX && p.Z >= MinZ && p.Z <= MaxZ;

        /// <summary>内側どうしが重なる（辺が接するだけなら重ならない）。</summary>
        public bool Overlaps(Box2 o, float tolerance = 1e-3f) =>
            MinX < o.MaxX - tolerance && o.MinX < MaxX - tolerance && MinZ < o.MaxZ - tolerance && o.MinZ < MaxZ - tolerance;

        public Box2 Union(Box2 o) => new Box2(Math.Min(MinX, o.MinX), Math.Min(MinZ, o.MinZ), Math.Max(MaxX, o.MaxX), Math.Max(MaxZ, o.MaxZ));

        public override string ToString() => "[" + MinX + "," + MaxX + "]×[" + MinZ + "," + MaxZ + "]";
    }

    /// <summary>東西南北。</summary>
    public enum Direction { North, East, South, West }

    public static class Directions
    {
        public static Vec2 Unit(Direction d)
        {
            switch (d)
            {
                case Direction.North: return new Vec2(0f, 1f);
                case Direction.East: return new Vec2(1f, 0f);
                case Direction.South: return new Vec2(0f, -1f);
                default: return new Vec2(-1f, 0f);
            }
        }

        /// <summary>その向きを見たときの左（上から見て反時計回りに 90°）。</summary>
        public static Direction Left(Direction d) => (Direction)(((int)d + 3) % 4);
        public static Direction Right(Direction d) => (Direction)(((int)d + 1) % 4);
        public static Direction Opposite(Direction d) => (Direction)(((int)d + 2) % 4);

        /// <summary>y 軸まわりの角度（度）。北 = 0、東 = 90（Unity と同じ向き）。</summary>
        public static float Yaw(Direction d) => (int)d * 90f;
    }

    /// <summary>教材1つの、配置に必要な情報。</summary>
    public readonly struct CampusLesson
    {
        public CampusLesson(LessonId id, string unit)
        {
            if (string.IsNullOrWhiteSpace(unit)) throw new ArgumentException("単元が空：" + id, nameof(unit));
            Id = id;
            Unit = unit;
        }

        public LessonId Id { get; }
        public string Unit { get; }
    }

    /// <summary>部屋（1つの単元）。中の端末で、この単元の教材を選ぶ。</summary>
    public sealed class CampusRoom
    {
        internal CampusRoom(Subject subject, string unit, IReadOnlyList<LessonId> lessons, Box2 area, Vec2 door, Direction into)
        {
            Subject = subject;
            Unit = unit;
            Lessons = lessons;
            Area = area;
            Door = door;
            Into = into;
        }

        public Subject Subject { get; }
        public string Unit { get; }
        /// <summary>ドアの札の名前（単元名＋室）。</summary>
        public string Name => Unit + "室";
        /// <summary>この部屋の教材（ID 順）。</summary>
        public IReadOnlyList<LessonId> Lessons { get; }
        /// <summary>部屋の内側（壁の中心線で囲んだ範囲）。</summary>
        public Box2 Area { get; }
        /// <summary>ドアの中心（廊下と部屋の境の壁の上）。</summary>
        public Vec2 Door { get; }
        /// <summary>廊下からドアを通って部屋へ入る向き。奥の壁（黒板）もこの向きにある。</summary>
        public Direction Into { get; }
        /// <summary>教材を選ぶ端末の位置（ドアからまっすぐ奥へ）。</summary>
        public Vec2 Terminal => Door + Directions.Unit(Into) * CampusLayout.TerminalDepth;
        /// <summary>端末の前に立つ位置（ドアと端末の間）。</summary>
        public Vec2 StandPoint => Door + Directions.Unit(Into) * (CampusLayout.TerminalDepth - 1.7f);
        /// <summary>教材の 3D 表示を見る向き（奥の壁の方）。</summary>
        public float StageYaw => Directions.Yaw(Into);
        public override string ToString() => Name;
    }

    /// <summary>棟（1つの分野）。ロビーから延びる廊下の両側に部屋が並ぶ。</summary>
    public sealed class CampusWing
    {
        internal CampusWing(Subject subject, Direction outward, Vec2 entrance, Box2 corridor, IReadOnlyList<CampusRoom> rooms)
        {
            Subject = subject;
            Outward = outward;
            Entrance = entrance;
            Corridor = corridor;
            Rooms = rooms;
        }

        public Subject Subject { get; }
        public string Name => CampusLayout.WingName(Subject);
        /// <summary>ロビーから廊下が延びる向き。</summary>
        public Direction Outward { get; }
        /// <summary>ロビーの壁にある、廊下への入口の中心。</summary>
        public Vec2 Entrance { get; }
        public Box2 Corridor { get; }
        public IReadOnlyList<CampusRoom> Rooms { get; }
    }

    /// <summary>キャンパス全体の配置。</summary>
    public sealed class CampusPlan
    {
        internal CampusPlan(IReadOnlyList<CampusWing> wings)
        {
            Wings = wings;
            Rooms = wings.SelectMany(w => w.Rooms).ToList();
        }

        public Box2 Lobby => CampusLayout.Lobby;
        public Vec2 Spawn => CampusLayout.Spawn;
        public float SpawnYaw => 0f;
        /// <summary>正面の出口（ロビーの南の壁の中央）。</summary>
        public Vec2 Exit => new Vec2(0f, CampusLayout.Lobby.MinZ);
        /// <summary>ここに入ると「タイトル画面に戻りますか？」を出す（出口の手前）。</summary>
        public Box2 ExitTrigger => new Box2(-CampusLayout.ExitWidth / 2f, CampusLayout.Lobby.MinZ, CampusLayout.ExitWidth / 2f, CampusLayout.Lobby.MinZ + 1.4f);
        public IReadOnlyList<CampusWing> Wings { get; }
        public IReadOnlyList<CampusRoom> Rooms { get; }

        /// <summary>教材のある部屋。無ければ例外（すべての教材はどこかの部屋にある）。</summary>
        public CampusRoom RoomOf(LessonId id) =>
            Rooms.FirstOrDefault(r => r.Lessons.Contains(id)) ?? throw new KeyNotFoundException("教材 " + id + " の部屋が無い。");

        /// <summary>歩ける場所（ロビー・廊下・部屋）。</summary>
        public IEnumerable<Box2> Areas => new[] { Lobby }.Concat(Wings.Select(w => w.Corridor)).Concat(Rooms.Select(r => r.Area));

        /// <summary>
        /// 場所どうしを行き来できるところ（廊下の入口・部屋のドア）。境の壁をまたぐ細い長方形。
        /// これ以外では壁を通り抜けられない。
        /// </summary>
        public IEnumerable<Box2> Openings
        {
            get
            {
                foreach (var w in Wings)
                {
                    var across = Directions.Unit(Directions.Left(w.Outward));
                    var along = Directions.Unit(w.Outward);
                    var half = CampusLayout.CorridorWidth / 2f;
                    yield return Box2.Span(w.Entrance - along * 0.6f + across * half, w.Entrance + along * 0.6f - across * half);
                    foreach (var r in w.Rooms)
                    {
                        var into = Directions.Unit(r.Into);
                        var side = new Vec2(into.Z, -into.X); // ドアの幅の向き（廊下に沿う）
                        var d = CampusLayout.DoorWidth / 2f;
                        yield return Box2.Span(r.Door - into * 0.6f + side * d, r.Door + into * 0.6f - side * d);
                    }
                }
            }
        }

        /// <summary>全体を囲む長方形。</summary>
        public Box2 Bounds => Areas.Aggregate((a, b) => a.Union(b));

        /// <summary>ALGORITHM LAB への連絡通路のドアがある棟（情報棟。無ければ null）。</summary>
        public CampusWing LabGateWing => Wings.FirstOrDefault(w => w.Subject == CampusLayout.LabGateSubject);

        /// <summary>連絡通路のドアの中心（その棟の廊下の突き当たりの壁の上）。棟が無ければ null。</summary>
        public Vec2? LabGate => LabGateWing == null ? (Vec2?)null : CorridorEnd(LabGateWing);

        /// <summary>LAB から戻ったときに立つ位置（連絡通路のドアの手前）。</summary>
        public Vec2? LabGateArrival => LabGate.HasValue ? LabGate.Value - Directions.Unit(LabGateWing.Outward) * 2f : (Vec2?)null;

        /// <summary>棟の廊下の突き当たりの壁の中心。</summary>
        public static Vec2 CorridorEnd(CampusWing w)
        {
            var c = w.Corridor;
            switch (w.Outward)
            {
                case Direction.North: return new Vec2(w.Entrance.X, c.MaxZ);
                case Direction.South: return new Vec2(w.Entrance.X, c.MinZ);
                case Direction.East: return new Vec2(c.MaxX, w.Entrance.Z);
                default: return new Vec2(c.MinX, w.Entrance.Z);
            }
        }

        /// <summary>
        /// 電磁気学研究棟への連絡通路のドアがある棟（物理棟。キャンパスの物理の教材が無ければ棟は無く null）。
        /// 設計：docs/EM_BUILDING_DESIGN.md §2.1。
        /// </summary>
        public CampusWing EMGateWing => Wings.FirstOrDefault(w => w.Subject == CampusLayout.EMGateSubject);
        /// <summary>電磁気学研究棟への連絡通路のドアの中心。物理棟があればその廊下の突き当たり、無ければロビーの北の壁の物理棟の予定地。</summary>
        public Vec2 EMGate => EMGateWing != null ? CorridorEnd(EMGateWing) : CampusLayout.WingAnchor(CampusLayout.EMGateSubject).entrance;
        /// <summary>ドアの外向き（研究棟の方）。</summary>
        public Direction EMGateOutward => EMGateWing != null ? EMGateWing.Outward : CampusLayout.WingAnchor(CampusLayout.EMGateSubject).outward;
        /// <summary>ドアがロビーの壁にある（物理棟が無い）。</summary>
        public bool EMGateOnLobby => EMGateWing == null;
        /// <summary>研究棟から戻ったときに立つ位置（ドアの手前）。</summary>
        public Vec2 EMGateArrival => EMGate - Directions.Unit(EMGateOutward) * 2f;
    }

    /// <summary>
    /// 大学のキャンパスの配置（設計：docs/CAMPUS_DESIGN.md）。形を作る処理（Unity 側）から分けてあり、テストできる。
    /// ロビーを中心に、分野ごとの棟（廊下）が決まった方向へ延びる：数学＝北西寄りの北、物理＝北東寄りの北、情報＝西、工学＝東。
    /// 南の壁の中央が出口。教材のある分野の棟だけを作る。部屋は単元ごとで、廊下の左右に交互に並ぶ。
    /// 教材を足すと部屋・棟は自動で増える（配置のコードを変えなくてよい）。
    /// </summary>
    public static class CampusLayout
    {
        public static readonly Box2 Lobby = new Box2(-16f, -9f, 16f, 9f);
        public static readonly Vec2 Spawn = new Vec2(0f, -4.5f);
        public const float LobbyHeight = 9f;
        public const float CorridorWidth = 4f;
        public const float CorridorHeight = 4.5f;
        /// <summary>ロビーの壁から最初の部屋までの廊下の長さ（棟の入口の看板を置く）。</summary>
        public const float WingGap = 4f;
        /// <summary>部屋の、廊下に沿った長さと奥行き。</summary>
        public const float RoomLength = 9f;
        public const float RoomDepth = 10f;
        public const float RoomHeight = 8f;
        public const float CorridorEndPad = 1.5f;
        public const float DoorWidth = 1.6f;
        public const float ExitWidth = 3.2f;
        /// <summary>
        /// 棟の中の部屋の順（学ぶ順）。ここに無い単元は、後ろに教材 ID の順で並ぶ。
        /// 教材を足しても、前からある部屋の場所が動かないようにするため。
        /// </summary>
        public static readonly IReadOnlyList<string> UnitOrder = new[] { "集合と関係", "論理と写像", "整数", "数え上げ", "確率", "グラフ理論", "情報と符号", "オートマトン", "回路", "交流", "半導体", "論理回路", "グラフ", "ネットワーク", "情報セキュリティ", "暗号", "安全な設計", "微分", "積分", "多変数" };

        /// <summary>ドアから端末までの距離。</summary>
        public const float TerminalDepth = 7f;
        /// <summary>ALGORITHM LAB への連絡通路は情報棟の廊下の突き当たり（設計：docs/ALGORITHM_LAB_DESIGN.md、2026-12-18 決定）。</summary>
        public const Subject LabGateSubject = Subject.Information;
        /// <summary>電磁気学研究棟への連絡通路は物理棟の予定地（設計：docs/EM_BUILDING_DESIGN.md、2026-12-21 決定）。</summary>
        public const Subject EMGateSubject = Subject.Physics;

        /// <summary>分野ごとの棟の入口の位置と向き（ほかの分野の教材が増えても、棟の場所は動かない）。</summary>
        public static (Vec2 entrance, Direction outward) WingAnchor(Subject subject)
        {
            switch (subject)
            {
                case Subject.Mathematics: return (new Vec2(-12f, Lobby.MaxZ), Direction.North);
                case Subject.Physics: return (new Vec2(12f, Lobby.MaxZ), Direction.North);
                case Subject.Information: return (new Vec2(Lobby.MinX, 0f), Direction.West);
                case Subject.Engineering: return (new Vec2(Lobby.MaxX, 0f), Direction.East);
                default: throw new ArgumentOutOfRangeException(nameof(subject), subject, null);
            }
        }

        public static string WingName(Subject subject)
        {
            switch (subject)
            {
                case Subject.Mathematics: return "数学棟";
                case Subject.Physics: return "物理棟";
                case Subject.Information: return "情報棟";
                case Subject.Engineering: return "工学棟";
                default: throw new ArgumentOutOfRangeException(nameof(subject), subject, null);
            }
        }

        public static CampusPlan Plan(IEnumerable<CampusLesson> lessons)
        {
            if (lessons == null) throw new ArgumentNullException(nameof(lessons));
            var list = lessons.ToList();
            var dup = list.GroupBy(l => l.Id).FirstOrDefault(g => g.Count() > 1);
            if (dup != null) throw new ArgumentException("教材 " + dup.Key + " が2回ある。");

            var wings = new List<CampusWing>();
            foreach (var subject in new[] { Subject.Mathematics, Subject.Physics, Subject.Information, Subject.Engineering })
            {
                var mine = list.Where(l => l.Id.Subject == subject).ToList();
                if (mine.Count == 0) continue;
                // 単元ごとに1部屋。並び順は、学ぶ順（UnitOrder）、その次に、単元の中で一番小さい教材 ID の順（毎回同じ）
                var units = mine.GroupBy(l => l.Unit, StringComparer.Ordinal)
                    .Select(g => (unit: g.Key, ids: g.Select(l => l.Id).OrderBy(i => i).ToList()))
                    .OrderBy(u => { var i = UnitOrder.ToList().IndexOf(u.unit); return i < 0 ? int.MaxValue : i; })
                    .ThenBy(u => u.ids[0])
                    .ToList();
                wings.Add(BuildWing(subject, units));
            }
            return new CampusPlan(wings);
        }

        private static CampusWing BuildWing(Subject subject, List<(string unit, List<LessonId> ids)> units)
        {
            var (entrance, outward) = WingAnchor(subject);
            var along = Directions.Unit(outward);
            var left = Directions.Left(outward);
            var right = Directions.Right(outward);
            var half = CorridorWidth / 2f;
            var pairs = (units.Count + 1) / 2;
            var length = WingGap + pairs * RoomLength + CorridorEndPad;
            var acrossUnit = Directions.Unit(left);
            var corridor = Box2.Span(entrance + acrossUnit * half, entrance + along * length - acrossUnit * half);

            var rooms = new List<CampusRoom>();
            for (var i = 0; i < units.Count; i++)
            {
                var side = i % 2 == 0 ? left : right;
                var sideUnit = Directions.Unit(side);
                var start = WingGap + (i / 2) * RoomLength;
                var a = entrance + along * start + sideUnit * half;
                var b = entrance + along * (start + RoomLength) + sideUnit * (half + RoomDepth);
                var door = entrance + along * (start + RoomLength / 2f) + sideUnit * half;
                rooms.Add(new CampusRoom(subject, units[i].unit, units[i].ids, Box2.Span(a, b), door, side));
            }
            return new CampusWing(subject, outward, entrance, corridor, rooms);
        }
    }

    /// <summary>
    /// 歩いて行けるかを調べる（テスト用の検査。ゲーム中の移動は物理エンジンが受け持つ）。
    /// 床を格子に区切り、同じ場所の中か、入口・ドアを通るときだけ隣へ進める。
    /// </summary>
    public static class CampusReachability
    {
        public const float Cell = 0.5f;

        /// <summary>start から行ける格子の中心のどれかが target から tolerance 以内にあれば true。</summary>
        public static bool CanReach(CampusPlan plan, Vec2 start, Vec2 target, float tolerance = 0.6f) =>
            CanReach(plan.Areas, plan.Openings, start, target, tolerance);

        /// <summary>歩ける場所（areas）と、場所どうしを行き来できるところ（openings）を直接渡す形（ほかの施設でも使う）。</summary>
        public static bool CanReach(IEnumerable<Box2> areaList, IEnumerable<Box2> openingList, Vec2 start, Vec2 target, float tolerance = 0.6f)
        {
            var areas = areaList.ToList();
            var openings = openingList.ToList();
            var bounds = areas.Aggregate((a, b) => a.Union(b));
            var nx = (int)Math.Ceiling(bounds.Width / Cell);
            var nz = (int)Math.Ceiling(bounds.Depth / Cell);
            Vec2 Center(int i, int j) => new Vec2(bounds.MinX + (i + 0.5f) * Cell, bounds.MinZ + (j + 0.5f) * Cell);
            int AreaOf(Vec2 p)
            {
                for (var k = 0; k < areas.Count; k++) if (areas[k].Contains(p)) return k;
                return -1;
            }
            bool InOpening(Vec2 p) => openings.Any(o => o.Contains(p));

            var si = (int)Math.Floor((start.X - bounds.MinX) / Cell);
            var sj = (int)Math.Floor((start.Z - bounds.MinZ) / Cell);
            if (si < 0 || sj < 0 || si >= nx || sj >= nz || AreaOf(Center(si, sj)) < 0) return false;
            var seen = new bool[nx, nz];
            var queue = new Queue<(int, int)>();
            queue.Enqueue((si, sj));
            seen[si, sj] = true;
            while (queue.Count > 0)
            {
                var (i, j) = queue.Dequeue();
                var c = Center(i, j);
                if (Vec2.Distance(c, target) <= tolerance) return true;
                var ac = AreaOf(c);
                foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int ni = i + di, nj = j + dj;
                    if (ni < 0 || nj < 0 || ni >= nx || nj >= nz || seen[ni, nj]) continue;
                    var n = Center(ni, nj);
                    var an = AreaOf(n);
                    if (an < 0) continue;
                    if (an != ac && !(InOpening(c) && InOpening(n))) continue; // 壁を通り抜けない
                    seen[ni, nj] = true;
                    queue.Enqueue((ni, nj));
                }
            }
            return false;
        }
    }
}
