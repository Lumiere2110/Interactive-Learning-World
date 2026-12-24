using System;
using System.Linq;
using ILW.Campus;
using ILW.EMBuilding.Layout;
using ILW.Learning.Core;
using NUnit.Framework;

namespace ILW.Tests.Pure.Campus
{
    public class EMBuildingLayoutTests
    {
        private static readonly EMBuildingPlan Plan = EMBuildingLayout.Plan();

        [Test]
        public void 階は1から5まで_実験室は各階にちょうど1つ_Phase1で入れるのは1階だけ()
        {
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, Plan.Floors.Select(f => f.Number).ToArray());
            CollectionAssert.AreEqual(new[] { "静電気・電場実験室", "電位・コンデンサ・電気回路実験室", "磁場実験室", "電磁誘導実験室", "総合実験室" },
                Plan.Floors.Select(f => f.RoomName).ToArray());
            CollectionAssert.AreEqual(new[] { 1, 2, 2, 2, 3 }, Plan.Floors.Select(f => f.Phase).ToArray());
            CollectionAssert.AreEqual(new[] { true, false, false, false, false }, Plan.Floors.Select(f => f.Open).ToArray());
        }

        [Test]
        public void ゲームの研究棟の教材は_どれもちょうど1つの階に置いてある()
        {
            var ids = System.IO.Directory.GetFiles(ILW.Tests.Pure.Learning.LessonTestData.LessonsDirectory, "*.json").Select(System.IO.Path.GetFileNameWithoutExtension).ToList();
            CollectionAssert.IsEmpty(Plan.FindLessonProblems(ids));
        }

        [Test]
        public void 階に教材を割り当てると_その階だけが開く()
        {
            var p = EMBuildingLayout.Plan(new System.Collections.Generic.Dictionary<int, System.Collections.Generic.IReadOnlyList<string>>
            {
                { 1, new[] { "physics.electrostatics.a" } }, { 3, new[] { "physics.electrostatics.c", "physics.electrostatics.b" } }, { 4, new string[0] },
            });
            CollectionAssert.AreEqual(new[] { true, false, true, false, false }, p.Floors.Select(f => f.Open).ToArray());
            Assert.AreEqual(3, p.FloorOf("physics.electrostatics.b").Number);
            CollectionAssert.AreEqual(new[] { "physics.electrostatics.c", "physics.electrostatics.b" }, p.Floor(3).Lessons, "並べた順のまま");
            Assert.IsNull(p.FloorOf("physics.electrostatics.x"));
            var problems = p.FindLessonProblems(new[] { "physics.electrostatics.a", "physics.electrostatics.b", "physics.electrostatics.x", "eng.circuit.dc" });
            Assert.AreEqual(2, problems.Count, string.Join("\n", problems));
            StringAssert.Contains("electrostatics.x", problems[0]);
            StringAssert.Contains("3階に割り当てた教材 physics.electrostatics.c", problems[1]);
        }

        [Test]
        public void 割り当ての間違いは例外()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => EMBuildingLayout.Plan(new System.Collections.Generic.Dictionary<int, System.Collections.Generic.IReadOnlyList<string>> { { 6, new[] { "a" } } }));
            Assert.Throws<ArgumentException>(() => EMBuildingLayout.Plan(new System.Collections.Generic.Dictionary<int, System.Collections.Generic.IReadOnlyList<string>> { { 1, new[] { "a" } }, { 2, new[] { "a" } } }));
        }

        [Test]
        public void 床の高さは階ごとに同じ間隔_高さから階がわかる()
        {
            for (var n = 1; n <= 5; n++)
            {
                Assert.AreEqual((n - 1) * EMBuildingLayout.FloorHeight, EMBuildingLayout.FloorY(n));
                Assert.AreEqual(n, EMBuildingLayout.FloorAt(EMBuildingLayout.FloorY(n)));
                Assert.AreEqual(n, EMBuildingLayout.FloorAt(EMBuildingLayout.FloorY(n) + 1.8f), "立っている人の頭の高さでも同じ階");
            }
            Assert.AreEqual(1, EMBuildingLayout.FloorAt(-3f));
            Assert.AreEqual(5, EMBuildingLayout.FloorAt(100f));
            Assert.Throws<ArgumentOutOfRangeException>(() => EMBuildingLayout.FloorY(0));
            Assert.Throws<ArgumentOutOfRangeException>(() => EMBuildingLayout.FloorY(6));
            Assert.Less(EMBuildingLayout.CeilingHeight, EMBuildingLayout.FloorHeight, "天井は上の階の床より下");
        }

        [Test]
        public void ホール_エレベーター_実験室は重ならない()
        {
            var areas = Plan.Areas.ToList();
            for (var i = 0; i < areas.Count; i++)
                for (var j = i + 1; j < areas.Count; j++)
                    Assert.IsFalse(areas[i].Overlaps(areas[j]), areas[i] + " と " + areas[j]);
        }

        /// <summary>扉は 2 つの区画が接する壁の上にあり、扉の幅が丸ごとその壁に入る。</summary>
        private static void AssertDoorBetween(Box2 a, Box2 b, Vec2 door, float width)
        {
            var onX = System.Math.Abs(a.MaxX - b.MinX) < 1e-4f && System.Math.Abs(door.X - a.MaxX) < 1e-4f;
            var onZ = System.Math.Abs(a.MaxZ - b.MinZ) < 1e-4f && System.Math.Abs(door.Z - a.MaxZ) < 1e-4f;
            Assert.IsTrue(onX || onZ, "扉 " + door + " が " + a + " と " + b + " の境の壁の上に無い");
            if (onX)
            {
                Assert.GreaterOrEqual(door.Z - width / 2f, System.Math.Max(a.MinZ, b.MinZ));
                Assert.LessOrEqual(door.Z + width / 2f, System.Math.Min(a.MaxZ, b.MaxZ));
            }
            else
            {
                Assert.GreaterOrEqual(door.X - width / 2f, System.Math.Max(a.MinX, b.MinX));
                Assert.LessOrEqual(door.X + width / 2f, System.Math.Min(a.MaxX, b.MaxX));
            }
        }

        [Test]
        public void ホールからエレベーターと実験室へ扉を通って行ける()
        {
            AssertDoorBetween(Plan.Hall, Plan.Elevator, Plan.ElevatorDoor, EMBuildingLayout.ElevatorDoorWidth);
            AssertDoorBetween(Plan.Hall, Plan.Room, Plan.RoomDoor, EMBuildingLayout.DoorWidth);
            Assert.IsTrue(Plan.Elevator.Contains(Plan.ElevatorStand));
            Assert.IsTrue(Plan.Hall.Contains(Plan.Spawn));
        }

        [Test]
        public void 実験台は実験室の中で_まわりを歩ける()
        {
            var b = Plan.Bench;
            var half = new Vec2(EMBuildingLayout.BenchDepth / 2f, EMBuildingLayout.BenchWidth / 2f);
            var room = Plan.Room;
            Assert.GreaterOrEqual(b.X - half.X - room.MinX, 1.5f, "扉の側に立つ場所がある");
            Assert.GreaterOrEqual(room.MaxX - (b.X + half.X), 1.5f);
            Assert.GreaterOrEqual(b.Z - half.Z - room.MinZ, 1.5f);
            Assert.GreaterOrEqual(room.MaxZ - (b.Z + half.Z), 1.5f);
        }

        [Test]
        public void 出口は1階のホールの南の壁にあり_確認の範囲はホールの中()
        {
            Assert.AreEqual(Plan.Hall.MinZ, Plan.Exit.Z);
            var t = Plan.ExitTrigger;
            Assert.IsTrue(Plan.Hall.Contains(new Vec2(t.MinX, t.MinZ)) && Plan.Hall.Contains(new Vec2(t.MaxX, t.MaxZ)));
            Assert.IsFalse(t.Contains(Plan.Spawn), "スタート地点で出口の確認が出ない");
        }

        [Test]
        public void キャンパスの連絡通路_物理棟が無ければロビーの北の壁_あれば物理棟の突き当たり()
        {
            var none = CampusLayout.Plan(new[] { new CampusLesson(LessonId.Parse("math.sets.binary-relation"), "集合と関係") });
            Assert.IsTrue(none.EMGateOnLobby);
            Assert.AreEqual(new Vec2(12f, CampusLayout.Lobby.MaxZ), none.EMGate);
            Assert.AreEqual(Direction.North, none.EMGateOutward);
            Assert.IsTrue(none.Lobby.Contains(none.EMGateArrival), "戻ったときはロビーの中に立つ");
            // ロビーの北の壁で、ほかの棟の入口と重ならない
            foreach (var w in none.Wings.Where(w => w.Outward == Direction.North))
                Assert.Greater(System.Math.Abs(w.Entrance.X - none.EMGate.X), CampusLayout.CorridorWidth);

            var with = CampusLayout.Plan(new[] { new CampusLesson(LessonId.Parse("physics.motion.projectile"), "運動") });
            Assert.IsFalse(with.EMGateOnLobby);
            Assert.AreEqual(CampusPlan.CorridorEnd(with.EMGateWing), with.EMGate);
            Assert.IsTrue(with.EMGateWing.Corridor.Contains(with.EMGateArrival));
        }
    }
}
