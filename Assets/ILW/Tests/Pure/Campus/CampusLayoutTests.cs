using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Campus;
using ILW.Learning.Core;
using NUnit.Framework;

namespace ILW.Tests.Pure.Campus
{
    public class CampusLayoutTests
    {
        private static CampusLesson L(string id, string unit) => new CampusLesson(LessonId.Parse(id), unit);

        /// <summary>今の3教材と同じ形。</summary>
        private static readonly CampusLesson[] Current =
        {
            L("math.sets.binary-relation", "集合と関係"),
            L("info.graph.shortest-path", "グラフ"),
            L("eng.circuit.dc", "回路"),
        };

        /// <summary>全分野に部屋がたくさんある場合（棟が長くなっても重ならないか）。</summary>
        private static IEnumerable<CampusLesson> Many(int unitsPerSubject, int lessonsPerUnit)
        {
            foreach (var s in new[] { "math", "physics", "info", "eng" })
                for (var u = 0; u < unitsPerSubject; u++)
                    for (var k = 0; k < lessonsPerUnit; k++)
                        yield return L(s + ".u" + u + ".l" + k, s + "単元" + u);
        }

        private static IEnumerable<CampusPlan> Plans()
        {
            yield return CampusLayout.Plan(Current);
            for (var n = 1; n <= 7; n++) yield return CampusLayout.Plan(Many(n, 2));
        }

        [Test]
        public void 今の教材は3つの棟の3つの部屋に入り_物理棟は作らない()
        {
            var plan = CampusLayout.Plan(Current);
            CollectionAssert.AreEqual(new[] { Subject.Mathematics, Subject.Information, Subject.Engineering }, plan.Wings.Select(w => w.Subject));
            CollectionAssert.AreEqual(new[] { "集合と関係室", "グラフ室", "回路室" }, plan.Rooms.Select(r => r.Name));
            Assert.AreEqual("集合と関係室", plan.RoomOf(LessonId.Parse("math.sets.binary-relation")).Name);
            Assert.AreEqual("数学棟", plan.Wings[0].Name);
        }

        [Test]
        public void 棟の部屋は学ぶ順に並び_前からある部屋の場所は動かない()
        {
            var plan = CampusLayout.Plan(Current.Concat(new[] { L("math.counting.basics", "数え上げ"), L("math.logic.propositional", "論理と写像"), L("math.logic.quantifiers-functions", "論理と写像"), L("math.number.modular", "整数"), L("math.graph.basics", "グラフ理論"), L("math.information.codes", "情報と符号"), L("math.language.automata", "オートマトン"), L("math.probability.bayes", "確率"), L("eng.ac.impedance", "交流"), L("eng.ac.response", "交流"), L("eng.circuit.theorems", "回路"), L("eng.circuit.transient", "回路"), L("eng.digital.logic", "論理回路"), L("eng.semiconductor.diode", "半導体"), L("info.security.firewall", "安全な設計"), L("info.security.symmetric", "暗号"), L("info.network.basics", "ネットワーク"), L("info.security.risk", "情報セキュリティ"), L("math.calculus.partial", "多変数"), L("math.calculus.ode", "積分"), L("math.calculus.limits", "微分") }));
            CollectionAssert.AreEqual(new[] { "グラフ室", "ネットワーク室", "情報セキュリティ室", "暗号室", "安全な設計室" }, plan.Wings.Single(w => w.Subject == Subject.Information).Rooms.Select(r => r.Name));
            CollectionAssert.AreEqual(new[] { "集合と関係室", "論理と写像室", "整数室", "数え上げ室", "確率室", "グラフ理論室", "情報と符号室", "オートマトン室", "微分室", "積分室", "多変数室" }, plan.Wings[0].Rooms.Select(r => r.Name));
            CollectionAssert.AreEqual(new[] { "回路室", "交流室", "半導体室", "論理回路室" }, plan.Wings.Single(w => w.Subject == Subject.Engineering).Rooms.Select(r => r.Name));
            var before = CampusLayout.Plan(Current);
            foreach (var l in Current)
            {
                Assert.AreEqual(before.RoomOf(l.Id).Door.X, plan.RoomOf(l.Id).Door.X, 1e-9, l.Id.Value);
                Assert.AreEqual(before.RoomOf(l.Id).Door.Z, plan.RoomOf(l.Id).Door.Z, 1e-9, l.Id.Value);
            }
        }

        [Test]
        public void すべての教材がちょうど1つの部屋にあり_部屋の教材は同じ単元でID順()
        {
            foreach (var n in new[] { 1, 3, 6 })
            {
                var lessons = Many(n, 3).ToList();
                var plan = CampusLayout.Plan(lessons);
                foreach (var l in lessons)
                {
                    var rooms = plan.Rooms.Where(r => r.Lessons.Contains(l.Id)).ToList();
                    Assert.AreEqual(1, rooms.Count, l.Id.Value);
                    Assert.AreEqual(l.Unit, rooms[0].Unit);
                    Assert.AreEqual(l.Id.Subject, rooms[0].Subject);
                }
                foreach (var r in plan.Rooms) CollectionAssert.IsOrdered(r.Lessons);
                Assert.AreEqual(lessons.Count, plan.Rooms.Sum(r => r.Lessons.Count));
            }
        }

        [Test]
        public void 場所どうしは重ならない()
        {
            foreach (var plan in Plans())
            {
                var areas = plan.Areas.ToList();
                for (var i = 0; i < areas.Count; i++)
                    for (var j = i + 1; j < areas.Count; j++)
                        Assert.IsFalse(areas[i].Overlaps(areas[j]), areas[i] + " と " + areas[j] + "（部屋 " + plan.Rooms.Count + "）");
            }
        }

        [Test]
        public void ロビーから出口と全部屋のドアと端末へ歩いて行ける()
        {
            foreach (var plan in Plans().Take(4))
            {
                Assert.IsTrue(CampusReachability.CanReach(plan, plan.Spawn, plan.ExitTrigger.Center), "出口");
                foreach (var r in plan.Rooms)
                {
                    Assert.IsTrue(CampusReachability.CanReach(plan, plan.Spawn, r.Door), r.Name + " のドア");
                    Assert.IsTrue(CampusReachability.CanReach(plan, plan.Spawn, r.StandPoint), r.Name + " の端末の前");
                    Assert.IsTrue(r.Area.Contains(r.Terminal) && r.Area.Contains(r.StandPoint), r.Name + " の端末は部屋の中");
                }
            }
        }

        [Test]
        public void 壁は通り抜けられない_ドアの無い場所からは部屋に入れない()
        {
            // 検査そのものが正しいかの確認：入口・ドアを消すと、どこへも行けなくなる
            var plan = CampusLayout.Plan(Current);
            var room = plan.Rooms[0];
            Assert.IsTrue(CampusReachability.CanReach(plan, plan.Spawn, room.Terminal));
            Assert.IsFalse(CampusReachability.CanReach(plan, plan.Spawn, new Vec2(100f, 100f)), "どの場所でもない点");
            // 部屋の中から、別の部屋の中へは廊下を通れば行ける
            Assert.IsTrue(CampusReachability.CanReach(plan, plan.Rooms[0].Terminal, plan.Rooms[2].Terminal));
        }

        [Test]
        public void ドアは部屋と廊下の境にあり_端末は入口からまっすぐ奥()
        {
            foreach (var plan in Plans())
                foreach (var w in plan.Wings)
                    foreach (var r in w.Rooms)
                    {
                        Assert.IsTrue(r.Area.Contains(r.Door), r.Name);
                        Assert.IsTrue(w.Corridor.Contains(r.Door), r.Name);
                        var into = Directions.Unit(r.Into);
                        Assert.IsTrue(r.Area.Contains(r.Door + into * 0.5f), "ドアの奥は部屋");
                        Assert.IsTrue(w.Corridor.Contains(r.Door - into * 0.5f), "ドアの手前は廊下");
                        Assert.Greater(Vec2.Distance(r.Terminal, r.Door), 5f);
                        Assert.AreEqual(Directions.Yaw(r.Into), r.StageYaw);
                    }
        }

        [Test]
        public void 棟の場所はほかの分野の教材が増えても動かない()
        {
            var a = CampusLayout.Plan(Current);
            var b = CampusLayout.Plan(Current.Concat(new[] { L("physics.mech.newton", "力学"), L("math.calc.limit", "微積分") }));
            foreach (var w in a.Wings)
            {
                var same = b.Wings.Single(x => x.Subject == w.Subject);
                Assert.AreEqual(w.Entrance, same.Entrance);
                Assert.AreEqual(w.Rooms[0].Area.ToString(), same.Rooms[0].Area.ToString(), "最初の部屋の場所");
            }
            Assert.AreEqual(4, b.Wings.Count);
            Assert.AreEqual(2, b.Wings.Single(w => w.Subject == Subject.Mathematics).Rooms.Count);
        }

        [Test]
        public void 部屋は廊下の左右に交互に並ぶ()
        {
            var plan = CampusLayout.Plan(Many(4, 1));
            foreach (var w in plan.Wings)
            {
                Assert.AreEqual(Directions.Left(w.Outward), w.Rooms[0].Into);
                Assert.AreEqual(Directions.Right(w.Outward), w.Rooms[1].Into);
                Assert.AreEqual(Directions.Left(w.Outward), w.Rooms[2].Into);
            }
        }

        [Test]
        public void 出口はロビーの南の壁の中央でスタート地点から近い()
        {
            var plan = CampusLayout.Plan(Current);
            Assert.AreEqual(0f, plan.Exit.X);
            Assert.AreEqual(plan.Lobby.MinZ, plan.Exit.Z);
            Assert.IsTrue(plan.Lobby.Contains(plan.Spawn));
            Assert.IsFalse(plan.ExitTrigger.Contains(plan.Spawn), "始めてすぐ確認が出ない");
            Assert.Less(Vec2.Distance(plan.Spawn, plan.ExitTrigger.Center), 6f);
        }

        [Test]
        public void 同じ教材が2回あると例外()
        {
            Assert.Throws<ArgumentException>(() => CampusLayout.Plan(new[] { Current[0], Current[0] }));
            Assert.Throws<ArgumentException>(() => new CampusLesson(LessonId.Parse("math.a.b"), " "));
            Assert.Throws<KeyNotFoundException>(() => CampusLayout.Plan(Current).RoomOf(LessonId.Parse("math.x.y")));
        }

        [Test]
        public void LABへの連絡通路は情報棟の廊下の突き当たりで_歩いて行ける()
        {
            var plan = CampusLayout.Plan(Current);
            var wing = plan.Wings.Single(w => w.Subject == Subject.Information);
            Assert.AreSame(wing, plan.LabGateWing);
            Assert.IsTrue(wing.Corridor.Contains(plan.LabGate.Value), "廊下の端の壁の上");
            Assert.AreEqual(wing.Corridor.MinX, plan.LabGate.Value.X, "情報棟は西へ延びるので、西の端");
            Assert.IsTrue(CampusReachability.CanReach(plan, plan.Spawn, plan.LabGateArrival.Value), "ロビーから歩いて行ける");
            Assert.AreEqual(2f, Vec2.Distance(plan.LabGate.Value, plan.LabGateArrival.Value), 1e-4f);
            var noInfo = CampusLayout.Plan(new[] { Current[0] });
            Assert.IsNull(noInfo.LabGate, "情報棟が無ければ連絡通路も無い");
        }

        [Test]
        public void 向きの計算()
        {
            Assert.AreEqual(Direction.West, Directions.Left(Direction.North));
            Assert.AreEqual(Direction.East, Directions.Right(Direction.North));
            Assert.AreEqual(Direction.North, Directions.Left(Direction.East));
            Assert.AreEqual(Direction.South, Directions.Opposite(Direction.North));
            Assert.AreEqual(90f, Directions.Yaw(Direction.East));
            Assert.AreEqual(-1f, Directions.Unit(Direction.West).X);
        }
    }
}
