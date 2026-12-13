using System;
using System.Linq;
using ILW.Learning.Core;
using ILW.World;
using NUnit.Framework;
using UnityEngine;

namespace ILW.Tests.Play
{
    public class FacilityLayoutTests
    {
        private static LessonId Id(string s) => LessonId.Parse(s);

        [Test]
        public void ブースは自分の分野の区画の中に置かれる()
        {
            var ids = new[] { "math.sets.a", "math.sets.b", "physics.mech.c", "info.alg.d", "eng.circ.e" }.Select(Id).ToList();
            var pos = FacilityLayout.BoothPositions(ids);
            Assert.AreEqual(5, pos.Count);
            foreach (var id in ids)
            {
                var c = FacilityLayout.ZoneCenter(id.Subject);
                var p = pos[id];
                Assert.LessOrEqual(Mathf.Abs(p.x - c.x), FacilityLayout.ZoneSize / 2f - 1f, id.Value);
                Assert.LessOrEqual(Mathf.Abs(p.z - c.z), FacilityLayout.ZoneSize / 2f - 1f, id.Value);
            }
        }

        [Test]
        public void 区画は大広間の中にあり互いに重ならない()
        {
            var subjects = FacilityLayout.Subjects;
            foreach (var s in subjects)
            {
                var c = FacilityLayout.ZoneCenter(s);
                Assert.LessOrEqual(Mathf.Abs(c.x) + FacilityLayout.ZoneSize / 2f, FacilityLayout.HallHalfSize, s.ToString());
                Assert.LessOrEqual(Mathf.Abs(c.z) + FacilityLayout.ZoneSize / 2f, FacilityLayout.HallHalfSize, s.ToString());
                foreach (var t in subjects.Where(t => t != s))
                {
                    var d = FacilityLayout.ZoneCenter(t) - c;
                    Assert.IsTrue(Mathf.Abs(d.x) >= FacilityLayout.ZoneSize || Mathf.Abs(d.z) >= FacilityLayout.ZoneSize, s + " と " + t);
                }
            }
            var spawn = FacilityLayout.SpawnPosition;
            Assert.IsFalse(subjects.Any(s =>
            {
                var c = FacilityLayout.ZoneCenter(s);
                return Mathf.Abs(spawn.x - c.x) < FacilityLayout.ZoneSize / 2f && Mathf.Abs(spawn.z - c.z) < FacilityLayout.ZoneSize / 2f;
            }), "スタート地点はどの区画にも入らない");
        }

        [Test]
        public void ブースどうしは間隔をあけて並び順はID順()
        {
            var ids = Enumerable.Range(0, 6).Select(i => Id("math.sets.l" + (5 - i))).ToList();
            var pos = FacilityLayout.BoothPositions(ids);
            var all = pos.Values.ToList();
            for (var i = 0; i < all.Count; i++)
                for (var j = i + 1; j < all.Count; j++)
                    Assert.GreaterOrEqual(Vector3.Distance(all[i], all[j]), FacilityLayout.BoothSpacing - 1e-4f);
            // ID が小さいものほど手前の列・左から
            var ordered = ids.OrderBy(i => i).ToList();
            Assert.Less(pos[ordered[0]].x, pos[ordered[1]].x);
            Assert.Greater(pos[ordered[0]].z, pos[ordered[3]].z);
        }

        [Test]
        public void 区画に入りきらない数は例外で知らせる()
        {
            var ids = Enumerable.Range(0, FacilityLayout.MaxBoothsPerZone + 1).Select(i => Id("math.sets.l" + i));
            Assert.Throws<InvalidOperationException>(() => FacilityLayout.BoothPositions(ids));
        }

        [Test]
        public void 同じ入力なら同じ配置()
        {
            var a = FacilityLayout.BoothPositions(new[] { Id("math.sets.b"), Id("math.sets.a") });
            var b = FacilityLayout.BoothPositions(new[] { Id("math.sets.a"), Id("math.sets.b") });
            CollectionAssert.AreEquivalent(a, b);
        }
    }
}
