using System;
using System.Linq;
using ILW.Campus;
using ILW.EMBuilding.Layout;
using ILW.Lab.Layout;
using ILW.Learning.Core;
using ILW.WorldMap;
using NUnit.Framework;

namespace ILW.Tests.Pure.Campus
{
    /// <summary>マップの行き先（docs/PLATFORM_DESIGN.md §9）：全部の場所があり、立つ位置は安全で、歩いても行ける所にある。</summary>
    public class WorldMapTests
    {
        private static readonly CampusPlan CampusP = CampusLayout.Plan(new[]
        {
            new CampusLesson(LessonId.Parse("math.sets.binary-relation"), "集合と二項関係"),
            new CampusLesson(LessonId.Parse("math.calculus.limit"), "微分積分"),
            new CampusLesson(LessonId.Parse("info.graph.shortest-path"), "グラフ"),
            new CampusLesson(LessonId.Parse("eng.circuit.dc"), "直流回路"),
        });
        // 11 か所すべてを使う
        private static readonly LabPlan LabP = LabLayout.Plan(Enumerable.Range(1, LabLayout.Capacity).Select(i => new LabRoomSpec("r" + i, "研究室" + i)));
        private static readonly EMBuildingPlan EMP = EMBuildingLayout.Plan();
        private static readonly WorldMapData Map = WorldMapData.Build(CampusP, LabP, id => id == "r3", EMP);

        [Test]
        public void 三つの施設の全部の部屋と階が地図にある()
        {
            CollectionAssert.AreEqual(new[] { MapFacility.Campus, MapFacility.AlgorithmLab, MapFacility.EMBuilding }, Map.Facilities.Select(f => f.Facility));
            var campus = Map.Facility(MapFacility.Campus).Floors.Single();
            CollectionAssert.AreEquivalent(CampusP.Areas.Select(a => a.ToString()), campus.Places.Select(p => p.Area.ToString()));
            var lab = Map.Facility(MapFacility.AlgorithmLab).Floors.Single();
            CollectionAssert.AreEquivalent(LabP.Areas.Select(a => a.ToString()), lab.Places.Select(p => p.Area.ToString()));
            var em = Map.Facility(MapFacility.EMBuilding);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, em.Floors.Select(f => f.Number));
            foreach (var f in em.Floors)
            {
                Assert.AreEqual(EMBuildingLayout.FloorY(f.Number), f.Y);
                CollectionAssert.AreEquivalent(EMP.Areas.Select(a => a.ToString()), f.Places.Select(p => p.Area.ToString()));
            }
        }

        [Test]
        public void 準備中の印は_作っていない場所だけに付く()
        {
            CollectionAssert.AreEquivalent(new[] { "lab.r3", "em.2.room", "em.3.room", "em.4.room", "em.5.room" },
                Map.Destinations.Where(d => d.Place.Preparing).Select(d => d.Place.Id));
        }

        [Test]
        public void 部屋の行き先は_部屋の外のドアの正面で_ドアの方を向く()
        {
            foreach (var p in Map.Destinations.Select(d => d.Place).Where(p => p.Kind == MapPlaceKind.Room))
            {
                Assert.IsTrue(p.ArrivesAtDoor);
                Assert.IsFalse(p.Area.Contains(p.Stand), p.Id + " は部屋の中に出ない（閉じたドアの内側に閉じ込めない）");
                var to = p.Door.Value - p.Stand;
                Assert.AreEqual(WorldMapData.DoorDistance, to.Length, 1e-3f, p.Id);
                var yaw = System.Math.Atan2(to.X, to.Z) * 180.0 / System.Math.PI;
                Assert.AreEqual(0.0, System.Math.Abs(System.Math.IEEERemainder(yaw - p.Yaw, 360.0)), 1e-2, p.Id + " はドアの方を向く");
            }
        }

        [Test]
        public void 立つ位置は_どこかの場所の中で_壁から離れていて_出口の確認が出ない()
        {
            foreach (var f in Map.Facilities)
            {
                var exit = f.Facility == MapFacility.Campus ? CampusP.ExitTrigger : f.Facility == MapFacility.AlgorithmLab ? LabP.ExitTrigger : EMP.ExitTrigger;
                foreach (var l in f.Floors)
                foreach (var p in l.Places)
                {
                    var on = l.PlaceAt(p.Stand);
                    Assert.IsNotNull(on, p.Id + " の立つ位置が建物の外");
                    var a = on.Area;
                    var margin = System.Math.Min(System.Math.Min(p.Stand.X - a.MinX, a.MaxX - p.Stand.X), System.Math.Min(p.Stand.Z - a.MinZ, a.MaxZ - p.Stand.Z));
                    Assert.GreaterOrEqual(margin, 0.6f, p.Id + " の立つ位置が壁に近い");
                    Assert.IsFalse(exit.Contains(p.Stand), p.Id + " に着くと出口の確認が出てしまう");
                }
            }
        }

        [Test]
        public void 立つ位置は_入口から歩いても行ける所にある()
        {
            foreach (var p in Map.Facility(MapFacility.Campus).Floors[0].Places)
                Assert.IsTrue(CampusReachability.CanReach(CampusP, CampusP.Spawn, p.Stand), p.Id);
            foreach (var p in Map.Facility(MapFacility.AlgorithmLab).Floors[0].Places)
                Assert.IsTrue(CampusReachability.CanReach(LabP.Areas, LabP.Openings, LabP.Spawn, p.Stand), p.Id);
        }

        [Test]
        public void 地図の点から場所がわかり_外は無し()
        {
            foreach (var d in Map.Destinations) Assert.AreSame(d.Place, d.Floor.PlaceAt(d.Place.Area.Center), d.Place.Id);
            var b = Map.Facility(MapFacility.AlgorithmLab).Floors[0].Bounds;
            Assert.IsNull(Map.Facility(MapFacility.AlgorithmLab).Floors[0].PlaceAt(new Vec2(b.MaxX + 1f, b.MaxZ + 1f)));
        }

        [Test]
        public void 名前で行き先を探せる_無い名前は見つからない_階が1つの施設は階を書かない()
        {
            Assert.IsTrue(Map.TryFind("em.3.room", out var d));
            Assert.AreEqual("電磁気学研究棟　3階　磁場実験室", d.Title);
            Assert.IsTrue(Map.TryFind("lab.r1", out var r));
            Assert.AreEqual("ALGORITHM LAB　研究室1", r.Title);
            Assert.IsFalse(Map.TryFind("em.9.room", out _));
            Assert.IsFalse(Map.TryFind(null, out _));
        }

        [Test]
        public void LABのデータが読めないときは_LABだけを地図から外す()
        {
            var m = WorldMapData.Build(CampusP, null, null, EMP);
            CollectionAssert.AreEqual(new[] { MapFacility.Campus, MapFacility.EMBuilding }, m.Facilities.Select(f => f.Facility));
            Assert.IsNull(m.Facility(MapFacility.AlgorithmLab));
        }
    }
}
