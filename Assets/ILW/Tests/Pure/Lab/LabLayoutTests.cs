using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Campus;
using ILW.Lab.Content;
using ILW.Lab.Layout;
using ILW.Tests.Pure.Architecture;
using NUnit.Framework;

namespace ILW.Tests.Pure.Lab
{
    public class LabLayoutTests
    {
        private static LabRoomSpec S(string id, LabSlot? slot = null) => new LabRoomSpec(id, id + "研究室", slot);

        private static IEnumerable<LabPlan> Plans()
        {
            for (var n = 0; n <= LabLayout.Capacity; n++)
                yield return LabLayout.Plan(Enumerable.Range(0, n).Select(i => S("r" + i)));
            yield return LabLayout.Plan(new[] { S("a"), S("lib", LabSlot.North2), S("b"), S("free", LabSlot.SouthEast) });
        }

        [Test]
        public void 研究室もロビーも重ならない()
        {
            foreach (var plan in Plans())
            {
                var areas = plan.Areas.ToList();
                for (var i = 0; i < areas.Count; i++)
                    for (var j = i + 1; j < areas.Count; j++)
                        Assert.IsFalse(areas[i].Overlaps(areas[j]), areas[i] + " と " + areas[j]);
            }
        }

        [Test]
        public void スタート地点から入口と全研究室の装置の前へ歩いて行ける()
        {
            foreach (var plan in Plans())
            {
                Assert.IsTrue(CampusReachability.CanReach(plan.Areas, plan.Openings, plan.Spawn, plan.ExitTrigger.Center), "入口");
                foreach (var r in plan.Rooms)
                {
                    Assert.IsTrue(CampusReachability.CanReach(plan.Areas, plan.Openings, plan.Spawn, r.StandPoint), r.Id);
                    Assert.IsTrue(r.Area.Contains(r.Device) && r.Area.Contains(r.StandPoint), r.Id + " の装置は部屋の中");
                }
            }
        }

        [Test]
        public void ドアが無ければ研究室に入れない_検査そのものの確認()
        {
            var plan = LabLayout.Plan(new[] { S("a") });
            Assert.IsFalse(CampusReachability.CanReach(plan.Areas, new Box2[0], plan.Spawn, plan.Rooms[0].StandPoint));
        }

        [Test]
        public void 置きたい場所が先で_残りは入口の左手前から時計回り()
        {
            var plan = LabLayout.Plan(new[] { S("a"), S("lib", LabSlot.North2), S("b"), S("free", LabSlot.SouthEast) });
            Assert.AreEqual(LabSlot.SouthWest, plan.Room("a").Slot);
            Assert.AreEqual(LabSlot.West1, plan.Room("b").Slot);
            Assert.AreEqual(LabSlot.North2, plan.Room("lib").Slot);
            Assert.AreEqual(LabSlot.SouthEast, plan.Room("free").Slot);
            CollectionAssert.DoesNotContain(plan.FreeSlots, LabSlot.North2);
        }

        [Test]
        public void ドアはロビーと研究室の境にあり_研究室は外向き()
        {
            foreach (var r in LabLayout.Plan(Enumerable.Range(0, LabLayout.Capacity).Select(i => S("r" + i))).Rooms)
            {
                var into = Directions.Unit(r.Into);
                Assert.IsTrue(LabLayout.Lobby.Contains(r.Door - into * 0.5f), r.Id + "：ドアの手前はロビー");
                Assert.IsTrue(r.Area.Contains(r.Door + into * 0.5f), r.Id + "：ドアの奥は研究室");
                Assert.AreEqual(Directions.Yaw(r.Into), r.StageYaw);
            }
        }

        [Test]
        public void 入口は南の壁の中央で_スタート地点は確認の範囲の外()
        {
            var plan = LabLayout.Plan(new LabRoomSpec[0]);
            Assert.AreEqual(0f, plan.Entrance.X);
            Assert.AreEqual(LabLayout.Lobby.MinZ, plan.Entrance.Z);
            Assert.IsFalse(plan.ExitTrigger.Contains(plan.Spawn));
            Assert.IsTrue(LabLayout.Lobby.Contains(plan.Spawn));
            // 入口の左右の研究室（南の壁）のドアは入口と重ならない
            foreach (var slot in new[] { LabSlot.SouthWest, LabSlot.SouthEast })
                Assert.Greater(System.Math.Abs(LabLayout.SlotGeometry(slot).door.X), LabLayout.EntranceWidth / 2f + LabLayout.RoomWidth / 2f - 1e-3f);
        }

        [Test]
        public void 置ききれない数や重複は例外で知らせる()
        {
            Assert.Throws<InvalidOperationException>(() => LabLayout.Plan(Enumerable.Range(0, LabLayout.Capacity + 1).Select(i => S("r" + i))));
            Assert.Throws<ArgumentException>(() => LabLayout.Plan(new[] { S("a"), S("a") }));
            Assert.Throws<ArgumentException>(() => LabLayout.Plan(new[] { S("a", LabSlot.West1), S("b", LabSlot.West1) }));
            Assert.Throws<KeyNotFoundException>(() => LabLayout.Plan(new[] { S("a") }).Room("x"));
        }
    }

    public class LabRoomDataTests
    {
        private const string Valid = "{\"format\": 1, \"id\": \"sorting\", \"name\": \"ソート研究室\", \"order\": 2, \"summary\": \"並べ替え\", "
                                     + "\"topics\": [{\"title\": \"バブルソート\", \"stage\": 2, \"status\": \"planned\"}]}";

        private static IEnumerable<(string, string)> ShippedFiles()
        {
            var dir = Path.Combine(AsmdefCatalog.FindProjectRoot(), "Assets", "ILW", "Resources", "Lab", "Rooms");
            return Directory.GetFiles(dir, "*.json").Select(f => (Path.GetFileNameWithoutExtension(f), File.ReadAllText(f)));
        }

        [Test]
        public void 正しいデータを読める()
        {
            var r = LabRoomParser.Parse(Valid, "sorting.json");
            Assert.AreEqual("sorting", r.Id);
            Assert.AreEqual("ソート研究室", r.Name);
            Assert.AreEqual(2, r.Order);
            Assert.IsNull(r.Slot);
            Assert.AreEqual("バブルソート", r.Topics[0].Title);
            Assert.AreEqual(TopicStatus.Planned, r.Topics[0].Status);
            Assert.IsTrue(r.IsPreparing, "検証済みの題材が無いので準備中");
        }

        [Test]
        public void 不備はすべて並べて知らせる()
        {
            var bad = "{\"format\": 1, \"id\": \"Bad_Id\", \"order\": 1.5, \"slot\": \"3\", \"summary\": \"\", \"color\": 1, "
                      + "\"topics\": [{\"title\": \"x\", \"stage\": 9, \"status\": \"done\"}, {\"title\": \"y\", \"stage\": 1, \"status\": \"verified\"}]}";
            var e = Assert.Throws<LabContentException>(() => LabRoomParser.Parse(bad, "bad.json"));
            var text = string.Join("\n", e.Problems);
            foreach (var expected in new[] { "color", "id は英小文字", "name", "summary", "order", "slot", "stage", "status", "algorithm" })
                StringAssert.Contains(expected, text);
            Assert.GreaterOrEqual(e.Problems.Count, 9, text);
        }

        [Test]
        public void 道具の題材は決めた名前だけ_教材のIDと一緒には書けない()
        {
            const string head = "{\"format\": 1, \"id\": \"p\", \"name\": \"n\", \"summary\": \"s\", \"order\": 1, \"topics\": [";
            var ok = LabRoomParser.Parse(head + "{\"title\": \"t\", \"stage\": 0, \"status\": \"verified\", \"tool\": \"code-lab\"}]}", "ok.json");
            Assert.AreEqual("code-lab", ok.Topics[0].Tool);
            Assert.IsNull(ok.Topics[0].AlgorithmId);
            Assert.IsFalse(ok.IsPreparing);
            var e = Assert.Throws<LabContentException>(() => LabRoomParser.Parse(head
                + "{\"title\": \"a\", \"stage\": 0, \"status\": \"planned\", \"tool\": \"shell\"},"
                + "{\"title\": \"b\", \"stage\": 0, \"status\": \"verified\", \"tool\": \"code-lab\", \"algorithm\": \"info.sort.bubble\"}]}", "bad.json"));
            Assert.AreEqual(2, e.Problems.Count, string.Join("\n", e.Problems));
        }

        [Test]
        public void 同梱の研究室データ10件はすべて正しく_置ききれる()
        {
            var rooms = LabRoomParser.ParseAll(ShippedFiles());
            CollectionAssert.AreEqual(
                new[] { "basics", "sorting", "searching", "data-structures", "trees", "graphs", "optimization", "programming", "library", "free-lab" },
                rooms.Select(r => r.Id));
            var plan = LabLayout.Plan(rooms.Select(r => r.ToSpec()));
            Assert.AreEqual(10, plan.Rooms.Count);
            Assert.AreEqual(LabSlot.North2, plan.Room("library").Slot, "図書館は奥（入口の正面）");
            Assert.AreEqual(LabSlot.SouthEast, plan.Room("free-lab").Slot, "自由実験室は右手前");
            // 第 6 段階③：基礎（3）・ソート（5）・探索（3）・データ構造（5）・木構造（4）・グラフ（5、A* を含む）・最適化（3）が検証済み
            // 第 6 段階 6c：プログラミング研究室にコード実験室（道具）
            CollectionAssert.AreEqual(new[] { "basics", "sorting", "searching", "data-structures", "trees", "graphs", "optimization", "programming" }, rooms.Where(r => !r.IsPreparing).Select(r => r.Id));
            CollectionAssert.AreEqual(new[] { "code-lab", "lesson-code" }, rooms.SelectMany(r => r.Topics).Where(t => t.Tool != null).Select(t => t.Tool));
            Assert.AreEqual(TopicStatus.Verified, rooms.Single(r => r.Id == "programming").Topics.Single(t => t.Tool == "lesson-code").Status);
            Assert.AreEqual(TopicStatus.Verified, rooms.Single(r => r.Id == "programming").Topics.Single(t => t.Tool == "code-lab").Status);
            var verified = rooms.SelectMany(r => r.Topics).Where(t => t.Status == TopicStatus.Verified && t.Tool == null).Select(t => t.AlgorithmId).ToList();
            CollectionAssert.AreEqual(new[] { "info.basics.branch", "info.basics.loop", "info.basics.recursion", "info.sort.bubble", "info.sort.selection", "info.sort.insertion", "info.sort.merge", "info.sort.quick", "info.search.linear", "info.search.binary", "info.search.kmp", "info.ds.array", "info.ds.stack", "info.ds.queue", "info.ds.list", "info.ds.hash", "info.tree.binary", "info.tree.bst", "info.tree.heap", "info.tree.traverse", "info.graph.bfs", "info.graph.dfs", "info.graph.dijkstra", "info.graph.mst", "info.graph.astar", "info.opt.greedy", "info.opt.dp", "info.opt.queens" }, verified);
            // 検証済みの題材は、どれもエンジンの一覧にある
            CollectionAssert.IsSubsetOf(verified, ILW.Lab.Quiz.AlgorithmCatalog.All.Select(x => x.Id).ToList());
        }

        [Test]
        public void 指示書の28の題材がどこかの研究室に1回ずつある()
        {
            var all = LabRoomParser.ParseAll(ShippedFiles()).SelectMany(r => r.Topics.Where(t => t.Stage > 0).Select(t => t.Title)).ToList();
            var expected = new[]
            {
                "条件分岐", "繰り返し", "線形探索", "二分探索",
                "バブルソート", "選択ソート", "挿入ソート", "マージソート", "クイックソート",
                "配列", "スタック", "キュー", "連結リスト", "ハッシュテーブル",
                "二分木", "二分探索木", "ヒープ", "木の探索",
                "幅優先探索", "深さ優先探索", "ダイクストラ法", "最小全域木",
                "貪欲法", "動的計画法", "再帰", "バックトラッキング", "KMP法", "A*探索",
            };
            CollectionAssert.AreEquivalent(expected, all);
        }

        [Test]
        public void IDの重複や並び順の重複も知らせる()
        {
            var e = Assert.Throws<LabContentException>(() => LabRoomParser.ParseAll(new[] { ("sorting", Valid), ("sorting2", Valid) }));
            StringAssert.Contains("ファイル名と id", string.Join("\n", e.Problems));
            StringAssert.Contains("2つある", string.Join("\n", e.Problems));
        }
    }
}
