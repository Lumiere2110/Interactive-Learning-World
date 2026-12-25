using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Lessons.Physics.Electrostatics;
using ILW.Models.Physics;
using ILW.Models.Physics.Electrostatics;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>電磁気学研究棟 2 階：電位・ガウスの法則・コンデンサ。手計算の値（ε0 = 8.8541878188×10^-12）と比べる。</summary>
    public class Floor2LessonTests
    {
        private const double K = 8987551786.17; // 1/(4πε0)
        private const double E0 = 8.8541878188e-12;

        private static T R<T>(LabLesson l, IReadOnlyDictionary<string, int> v) where T : class
        {
            var r = l.TrySetAll(v);
            Assert.IsTrue(r.Accepted, r.Reason);
            return l.CurrentSnapshot.ResultAs<T>();
        }

        private static void Near(double expected, double actual, double relative = 1e-5) => Assert.AreEqual(expected, actual, System.Math.Abs(expected) * relative + 1e-300);

        // ---- 電位 ----

        [Test]
        public void 電位_手計算の6つの例と一致する()
        {
            var l = LabLessonTests.Load<PotentialLesson>();
            // 例 2（はじめの設定）：A は両方から 10 cm、B は √625 = 25 cm と 15 cm
            var r = R<PotentialResult>(l, l.Presets[0].Values);
            Near(K * 2e-9 / 0.1, r.VA); Near(179.751, r.VA);
            Assert.AreEqual(0, r.VB, "5/25 − 3/15 = 0");
            Near(3.59502e-7, r.ElectricWork);
            Near(575.203, r.FieldB.X); Near(-766.938, r.FieldB.Y);
            // 例 1：+4 nC から 10 cm と 20 cm
            r = R<PotentialResult>(l, l.Presets[1].Values);
            Near(359.502, r.VA); Near(179.751, r.VB); Near(5.39253e-7, r.ElectricWork); Near(-5.39253e-7, r.ExternalWork);
            // 例 3：双極子の真ん中の線の上は 0 V だが、電場は 0 でない
            r = R<PotentialResult>(l, PotentialLesson.Case(6, -10, 0, -6, 10, 0, 0, 0, 12, 0, 0, 0, 10, 2));
            Assert.AreEqual(0, r.VA); Assert.AreEqual(0, r.VB); Assert.AreEqual(0, r.ExternalWork);
            Near(10785.1, r.FieldA.X); Near(3813.10, r.FieldB.X);
            // 例 4・5・6
            r = R<PotentialResult>(l, PotentialLesson.Case(4, -10, 0, 4, 10, 0, 0, 0, 12, 0, 0, 0, 10, -3));
            Near(719.004, r.VA); Near(508.413, r.VB); Near(-6.31774e-7, r.ElectricWork);
            Assert.AreEqual(0, r.FieldA.Length, "同符号の真ん中は E = 0、V は 0 でない");
            r = R<PotentialResult>(l, PotentialLesson.Case(-8, 0, 0, 0, 10, 0, 0, 0, 12, 5, 0, 20, 0, -2));
            Near(-1438.01, r.VA); Near(-359.502, r.VB); Near(2.15701e-6, r.ElectricWork);
        }

        [Test]
        public void 電位_道にそって電場を足した仕事は_まっすぐでも遠回りでも電位の差と合う()
        {
            var l = LabLessonTests.Load<PotentialLesson>();
            var checkedCount = 0;
            foreach (var p in l.Presets)
                foreach (var path in new[] { 0, 1 })
                {
                    var v = p.Values.ToDictionary(kv => kv.Key, kv => kv.Value);
                    v["path"] = path;
                    var r = R<PotentialResult>(l, v);
                    if (!r.PathWork.HasValue) continue;
                    checkedCount++;
                    Assert.AreEqual(r.ElectricWork, r.PathWork.Value, 1e-5 * System.Math.Abs(r.Q) * 1e-9 * 500, p.Id + path);
                    if (path == 1) Assert.AreEqual(3, r.Path.Count);
                }
            Assert.GreaterOrEqual(checkedCount, 9);
        }

        [Test]
        public void 電位_電場は電位の傾きと合い_等電位線の上の電位は合う()
        {
            var charges = new[] { new PointCharge(new Vec3(-0.1, 0, 0), 5e-9), new PointCharge(new Vec3(0.1, 0, 0), -3e-9) };
            const double h = 1e-6;
            foreach (var p in new[] { new Vec3(0.1, 0.15, 0), new Vec3(-0.02, 0.07, 0) })
            {
                ILW.Models.Physics.Electrostatics.Electrostatics.TryField(charges, p, out var e);
                double V(double dx, double dy) { ILW.Models.Physics.Electrostatics.Electrostatics.TryPotential(charges, p + new Vec3(dx, dy, 0), out var x); return x; }
                Assert.AreEqual(-(V(h, 0) - V(-h, 0)) / (2 * h), e.X, 0.01);
                Assert.AreEqual(-(V(0, h) - V(0, -h)) / (2 * h), e.Y, 0.01);
            }
            var grid = PotentialMap.Sample(charges, -0.3, 0.3, -0.2, 0.2, 241, 161);
            foreach (var level in new[] { 100.0, -100, 200 })
            {
                var lines = PotentialMap.Contour(grid, level, -0.3, 0.3, -0.2, 0.2);
                Assert.Greater(lines.Count, 50);
                foreach (var (a, _) in lines)
                {
                    ILW.Models.Physics.Electrostatics.Electrostatics.TryPotential(charges, a, out var v);
                    Assert.AreEqual(level, v, 5, "等電位線の上");
                }
            }
        }

        [Test]
        public void 電位_近すぎる電荷と点は理由付きで断る()
        {
            var l = LabLessonTests.Load<PotentialLesson>();
            var r = l.TrySetAll(PotentialLesson.Case(5, 0, 0, 3, 1, 0, 0, 0, 12, 10, 0, 20, 0, 1));
            Assert.IsFalse(r.Accepted); StringAssert.Contains("近すぎる", r.Reason);
            r = l.TrySetAll(PotentialLesson.Case(5, 0, 0, 0, 1, 0, 0, 0, 12, 1, 1, 20, 0, 1));
            Assert.IsFalse(r.Accepted); StringAssert.Contains("点 A", r.Reason);
            // 電荷なし・q = 0・A = B は、説明できる値（すべて 0）
            var z = R<PotentialResult>(l, PotentialLesson.Case(0, 0, 0, 0, 1, 0, 0, 0, 12, 1, 1, 1, 1, 0));
            Assert.AreEqual(0, z.VA); Assert.AreEqual(0, z.ExternalWork); Assert.AreEqual(0, z.PathWork);
            Assert.IsNotEmpty(l.Plots(z));
        }

        [Test]
        public void 電位_VとEの0の問題は4通りのうち3通り以上が出る()
        {
            var l = LabLessonTests.Load<PotentialLesson>();
            var seen = Enumerable.Range(0, 100).Select(s => ((SingleChoice)l.CreateExercise("zero", s)).Correct).Distinct().ToList();
            CollectionAssert.IsSubsetOf(new[] { "v0e1", "v1e0", "v1e1" }, seen);
        }

        // ---- ガウス ----

        [Test]
        public void ガウス_球の手計算の例と一致し_外では点電荷と同じ()
        {
            var l = LabLessonTests.Load<GaussLesson>();
            var r = R<GaussResult>(l, GaussLesson.Case(ChargeShape.Ball, 8, 10, 5));
            Near(1e-9, r.Enclosed, 1e-12); Near(112.94, r.Flux, 1e-4); Near(3595.02, r.Field);
            r = R<GaussResult>(l, GaussLesson.Case(ChargeShape.Ball, 8, 10, 20));
            Near(903.527, r.Flux); Near(1797.51, r.Field); Near(K * 8e-9 / 0.04, r.Field, 1e-9);
            r = R<GaussResult>(l, GaussLesson.Case(ChargeShape.Ball, 8, 10, 10));
            Near(K * 8e-9 / 0.01, r.Field, 1e-9);
        }

        [Test]
        public void ガウス_球殻_直線_平面()
        {
            var l = LabLessonTests.Load<GaussLesson>();
            Assert.AreEqual(0, R<GaussResult>(l, GaussLesson.Case(ChargeShape.Shell, 8, 10, 9)).Field);
            Near(K * 8e-9 / 0.0121, R<GaussResult>(l, GaussLesson.Case(ChargeShape.Shell, 8, 10, 11)).Field, 1e-9);
            var refused = l.TrySetAll(GaussLesson.Case(ChargeShape.Shell, 8, 10, 10));
            Assert.IsFalse(refused.Accepted); StringAssert.Contains("不連続", refused.Reason);
            // 直線 5 nC/m、10 cm：2kλ/r = 898.755
            Near(898.755, R<GaussResult>(l, GaussLesson.Case(ChargeShape.Line, 5, 10, 10)).Field);
            // 平面 5 nC/m²：σ/2ε0 = 282.35、距離によらない
            Near(5e-9 / (2 * E0), R<GaussResult>(l, GaussLesson.Case(ChargeShape.Plane, 5, 10, 10)).Field, 1e-9);
            Near(5e-9 / (2 * E0), R<GaussResult>(l, GaussLesson.Case(ChargeShape.Plane, 5, 10, 30)).Field, 1e-9);
        }

        [Test]
        public void ガウス_点電荷を細かく並べた和と一致する()
        {
            // 直線：±50 m に並べた点電荷の、10 cm の所の電場（独立の計算）
            double sum = 0; const double dz = 0.001;
            for (var i = -50000; i < 50000; i++) { var z = (i + 0.5) * dz; var r2 = z * z + 0.01; sum += K * 5e-9 * dz * 0.1 / (r2 * System.Math.Sqrt(r2)); }
            Near(sum, SymmetricCharge.Field(ChargeShape.Line, 5e-9, 1, 0.1), 1e-4);
            // 球殻：輪に分けて足す（内側 5 cm は 0、外側 15 cm）
            foreach (var at in new[] { 0.05, 0.15 })
            {
                var e = 0.0; const int n = 20000;
                for (var i = 0; i < n; i++)
                {
                    var t = (i + 0.5) * System.Math.PI / n;
                    var dq = 8e-9 * System.Math.Sin(t) / 2 * System.Math.PI / n;
                    double x = at - 0.1 * System.Math.Cos(t), y = 0.1 * System.Math.Sin(t), d2 = x * x + y * y;
                    e += K * dq * x / (d2 * System.Math.Sqrt(d2));
                }
                Assert.AreEqual(e, SymmetricCharge.Field(ChargeShape.Shell, 8e-9, 0.1, at), 0.05);
            }
        }

        [Test]
        public void ガウス_電束の問題は外の電荷によらない()
        {
            var l = LabLessonTests.Load<GaussLesson>();
            for (var s = 0; s < 50; s++)
            {
                var e = (SingleChoice)l.CreateExercise("flux", s);
                var m = System.Text.RegularExpressions.Regex.Match(e.Prompt, @"中に ([+-]\d+) nC と ([+-]\d+) nC");
                var f = (int.Parse(m.Groups[1].Value) + int.Parse(m.Groups[2].Value)) * 1e-9 / E0;
                Assert.AreEqual(GaussLesson.Flux(f), e.Choices.Single(c => c.Id == e.Correct).Label);
            }
        }

        // ---- コンデンサ ----

        [Test]
        public void コンデンサ_手計算の例と一致する()
        {
            var l = LabLessonTests.Load<CapacitorLesson>();
            var r = R<CapacitorResult>(l, CapacitorLesson.Case(10, 10, 2, 1, 1, 2, 5));
            Near(4.42709e-11, r.Before.Capacitance); Near(4.42709e-10, r.Before.Charge); Near(5000, r.Before.Field); Near(2.21355e-9, r.Before.Energy);
            Near(2.21355e-10, r.After.Capacitance); Near(4.42709e-10, r.After.Charge); Near(2, r.After.Voltage); Near(1000, r.After.Field); Near(4.42709e-10, r.After.Energy);
            Assert.AreEqual(0, r.SupplyWork);
            r = R<CapacitorResult>(l, CapacitorLesson.Case(10, 10, 2, 1, 0, 2, 5));
            Near(2.21355e-9, r.After.Charge); Near(10, r.After.Voltage); Near(5000, r.After.Field); Near(1.106774e-8, r.After.Energy);
            // 電源の仕事 VΔQ = 10 × 1.77084e-9。その半分が U の増加
            Near(1.770838e-8, r.SupplyWork); Near(r.SupplyWork / 2, r.After.Energy - r.Before.Energy, 1e-9);
        }

        [Test]
        public void コンデンサ_つなぎ方と変え方の表と一致する()
        {
            var l = LabLessonTests.Load<CapacitorLesson>();
            // (つなぎ方, 間隔 2 倍か) → C, Q, V, E, U の倍率
            foreach (var (sw, gap, expected) in new[]
                     {
                         (0, true, new[] { 0.5, 0.5, 1, 0.5, 0.5 }), (1, true, new[] { 0.5, 1, 2, 1, 2 }),
                         (0, false, new[] { 2.0, 2, 1, 1, 2 }), (1, false, new[] { 2.0, 1, 0.5, 0.5, 0.5 }),
                     })
            {
                var r = R<CapacitorResult>(l, CapacitorLesson.Case(10, 10, 2, 1, sw, gap ? 4 : 2, gap ? 1 : 2));
                double[] Of(ParallelPlate p) => new[] { p.Capacitance, p.Charge, p.Voltage, p.Field, p.Energy };
                var ratio = Of(r.After).Zip(Of(r.Before), (a, b) => a / b).ToArray();
                for (var i = 0; i < 5; i++) Assert.AreEqual(expected[i], ratio[i], 1e-9, sw + " " + gap + " " + i);
            }
            Near(24e-12, ParallelPlate.Series(40e-12, 60e-12), 1e-12);
            Near(100e-12, ParallelPlate.Parallel(40e-12, 60e-12), 1e-12);
        }
    }
}
