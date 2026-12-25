using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Campus;

namespace ILW.EMBuilding.Layout
{
    /// <summary>研究棟の 1 つの階（エレベーターホール・エレベーター・実験室）。座標はどの階も同じで、高さは <see cref="EMBuildingLayout.FloorY"/>。</summary>
    public sealed class EMFloor
    {
        internal EMFloor(int number, string roomName, string topics, int phase, IReadOnlyList<string> lessons)
        {
            Number = number; RoomName = roomName; Topics = topics; Phase = phase; Lessons = lessons;
        }

        /// <summary>階（1〜5）。</summary>
        public int Number { get; }
        /// <summary>実験室の名前（例：静電気・電場実験室）。</summary>
        public string RoomName { get; }
        /// <summary>扱う内容（案内板に出す）。</summary>
        public string Topics { get; }
        /// <summary>作る段階（docs/EM_BUILDING_DESIGN.md §2）。</summary>
        public int Phase { get; }
        /// <summary>この階の実験装置で選べる教材（メニューの順）。</summary>
        public IReadOnlyList<string> Lessons { get; }
        /// <summary>実験室に入れるか：教材がある階だけ。無い階は「準備中」の札を出して扉を閉じる。</summary>
        public bool Open => Lessons.Count > 0;

        public string Label => Number + "階";
        public override string ToString() => Label + " " + RoomName;
    }

    /// <summary>研究棟の配置（どの階も同じ間取り）。</summary>
    public sealed class EMBuildingPlan
    {
        internal EMBuildingPlan(IReadOnlyList<EMFloor> floors) { Floors = floors; }

        public IReadOnlyList<EMFloor> Floors { get; }
        public EMFloor Floor(int number) => Floors.Single(f => f.Number == number);

        /// <summary>教材を置いた階（どの階にも無ければ null）。</summary>
        public EMFloor FloorOf(string lessonId) => Floors.FirstOrDefault(f => f.Lessons.Contains(lessonId));

        /// <summary>
        /// 階の割り当てと、ゲームにある教材の食い違い。どの階にも無い研究棟の教材と、教材データの無い割り当てを返す（無ければ空）。
        /// </summary>
        public IReadOnlyList<string> FindLessonProblems(IEnumerable<string> existingLessonIds)
        {
            var existing = new HashSet<string>(existingLessonIds, StringComparer.Ordinal);
            return existing.Where(id => EMBuildingLayout.IsBuildingLesson(id) && FloorOf(id) == null).OrderBy(id => id, StringComparer.Ordinal)
                .Select(id => "研究棟の教材 " + id + " を置く階が決まっていないので、出していない。")
                .Concat(Floors.SelectMany(f => f.Lessons.Where(id => !existing.Contains(id)).Select(id => f.Label + "に割り当てた教材 " + id + " が無い。")))
                .ToList();
        }

        public Box2 Hall => EMBuildingLayout.Hall;
        public Box2 Elevator => EMBuildingLayout.Elevator;
        public Box2 Room => EMBuildingLayout.Room;
        public Vec2 ElevatorDoor => EMBuildingLayout.ElevatorDoor;
        public Vec2 RoomDoor => EMBuildingLayout.RoomDoor;
        public Vec2 Bench => EMBuildingLayout.Bench;
        public Vec2 Spawn => EMBuildingLayout.Spawn;
        public float SpawnYaw => 0f;
        /// <summary>1 階の出口（キャンパスへ）。</summary>
        public Vec2 Exit => new Vec2(0f, Hall.MinZ);
        /// <summary>出口の確認を出す範囲（1 階だけ）。</summary>
        public Box2 ExitTrigger => new Box2(-EMBuildingLayout.ExitWidth / 2f, Hall.MinZ, EMBuildingLayout.ExitWidth / 2f, Hall.MinZ + 1.4f);
        /// <summary>エレベーターに乗ったときに立つ位置（かごの中）。</summary>
        public Vec2 ElevatorStand => new Vec2(0f, (Elevator.MinZ + Elevator.MaxZ) / 2f);
        public Box2 Bounds => Hall.Union(Elevator).Union(Room);
        public IEnumerable<Box2> Areas => new[] { Hall, Elevator, Room };
    }

    /// <summary>
    /// 電磁気学研究棟の配置（設計：docs/EM_BUILDING_DESIGN.md §2）。形を作る処理（Unity 側）から分けてあり、テストできる。
    /// 5 階建て。どの階も、南にエレベーターホール（1 階は出口つき）、北の中央にエレベーター、東に実験室。
    /// 階の移動はエレベーター（設計 Q2）。入れるのは教材を置いた階（<see cref="FloorLessons"/>）の実験室だけで、ほかの階は「準備中」の札を出す（隠さない）。
    /// </summary>
    public static class EMBuildingLayout
    {
        public const int FloorCount = 5;
        /// <summary>階の高さ（床から上の階の床まで）。</summary>
        public const float FloorHeight = 4.5f;
        /// <summary>壁・天井の高さ（床から）。上の階の床の厚みはこの上に入る。</summary>
        public const float CeilingHeight = 3.6f;
        public const float DoorWidth = 1.6f;
        public const float ElevatorDoorWidth = 2.0f;
        public const float ExitWidth = 3.2f;

        public static readonly Box2 Hall = new Box2(-9f, -7f, 9f, 5f);
        public static readonly Box2 Elevator = new Box2(-1.6f, 5f, 1.6f, 8.2f);
        public static readonly Box2 Room = new Box2(9f, -7f, 21f, 5f);
        /// <summary>エレベーターの扉（ホールの北の壁の上）。</summary>
        public static readonly Vec2 ElevatorDoor = new Vec2(0f, 5f);
        /// <summary>実験室の扉（ホールの東の壁の上）。</summary>
        public static readonly Vec2 RoomDoor = new Vec2(9f, -1f);
        /// <summary>実験台の中心（実験室の中）。</summary>
        public static readonly Vec2 Bench = new Vec2(15.5f, -1f);
        /// <summary>実験台の大きさ（x：奥行き、z：幅）。</summary>
        public const float BenchDepth = 2.0f, BenchWidth = 3.2f;
        public static readonly Vec2 Spawn = new Vec2(0f, -4.5f);

        /// <summary>階 n の床の高さ。</summary>
        public static float FloorY(int number)
        {
            if (number < 1 || number > FloorCount) throw new ArgumentOutOfRangeException(nameof(number), number, "階は 1〜" + FloorCount + "。");
            return (number - 1) * FloorHeight;
        }

        /// <summary>高さ y にいる人が何階にいるか（床の高さで決める。範囲外は一番近い階）。</summary>
        public static int FloorAt(float y)
        {
            var n = (int)System.Math.Floor(y / FloorHeight + 0.5f) + 1;
            return System.Math.Max(1, System.Math.Min(FloorCount, n));
        }

        /// <summary>
        /// 研究棟の教材の ID の始まり（単元ごと）。この始まりの教材は、キャンパスの棟には出さず、研究棟の実験装置に出す。
        /// 新しい単元（磁場など）の教材を足すときは、ここと <see cref="FloorLessons"/> に足す。
        /// </summary>
        public static readonly IReadOnlyList<string> LessonUnits = new[] { "physics.electrostatics.", "physics.magnetism.", "physics.emwave." };

        public static bool IsBuildingLesson(string lessonId) =>
            lessonId != null && LessonUnits.Any(u => lessonId.StartsWith(u, StringComparison.Ordinal));

        /// <summary>階ごとの教材（実験装置のメニューの順）。階に教材を足すと、その階の実験室が開く。</summary>
        public static readonly IReadOnlyDictionary<int, IReadOnlyList<string>> FloorLessons = new Dictionary<int, IReadOnlyList<string>>
        {
            { 1, new[] { "physics.electrostatics.coulomb", "physics.electrostatics.field", "physics.electrostatics.superposition" } },
            { 2, new[] { "physics.electrostatics.potential", "physics.electrostatics.gauss", "physics.electrostatics.capacitor" } },
            { 3, new[] { "physics.magnetism.field", "physics.magnetism.force" } },
            { 4, new[] { "physics.magnetism.induction" } },
            { 5, new[] { "physics.emwave.maxwell" } },
        };

        public static EMBuildingPlan Plan() => Plan(FloorLessons);

        /// <summary>教材の割り当てを指定して作る（割り当てに無い階は準備中）。</summary>
        public static EMBuildingPlan Plan(IReadOnlyDictionary<int, IReadOnlyList<string>> lessons)
        {
            if (lessons == null) throw new ArgumentNullException(nameof(lessons));
            foreach (var n in lessons.Keys) FloorY(n); // 階の範囲の確認
            var twice = lessons.Values.SelectMany(l => l).GroupBy(id => id).FirstOrDefault(g => g.Count() > 1);
            if (twice != null) throw new ArgumentException("教材 " + twice.Key + " が 2 か所に割り当てられている。", nameof(lessons));
            IReadOnlyList<string> Of(int n) => lessons.TryGetValue(n, out var l) ? l.ToList().AsReadOnly() : (IReadOnlyList<string>)new string[0];
            return new EMBuildingPlan(new[]
            {
                new EMFloor(1, "静電気・電場実験室", "クーロン力・電場・重ね合わせ・電気力線", 1, Of(1)),
                new EMFloor(2, "電位・コンデンサ・電気回路実験室", "電位・平行板コンデンサ・誘電体・回路の電圧と電流", 2, Of(2)),
                new EMFloor(3, "磁場実験室", "磁石と電流・右ねじの法則・ビオ＝サバールの法則・アンペールの法則", 2, Of(3)),
                new EMFloor(4, "電磁誘導実験室", "コイルと磁石・巻数・磁束の変化・誘導起電力", 2, Of(4)),
                new EMFloor(5, "総合実験室", "いくつかの要素を組み合わせた実験", 3, Of(5)),
            });
        }
    }
}
