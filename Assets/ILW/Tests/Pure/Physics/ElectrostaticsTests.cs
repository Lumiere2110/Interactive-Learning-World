using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Models.Physics;
using ILW.Models.Physics.Electrostatics;
using NUnit.Framework;

namespace ILW.Tests.Pure.Physics
{
    public class ElectrostaticsTests
    {
        private const double NC = PhysicalConstants.NanoCoulomb;
        private const double CM = PhysicalConstants.Centimeter;

        private static PointCharge Q(double nc, double xCm, double yCm, double zCm = 0) => new PointCharge(new Vec3(xCm * CM, yCm * CM, zCm * CM), nc * NC);

        private static void Near(double expected, double actual, double relative = 1e-12, string what = "")
        {
            Assert.That(actual, Is.EqualTo(expected).Within(System.Math.Abs(expected) * relative + 1e-300), what);
        }

        private static void Near(Vec3 expected, Vec3 actual, double relative = 1e-12, string what = "")
        {
            var scale = System.Math.Max(expected.Length, actual.Length);
            Assert.That((expected - actual).Length, Is.LessThanOrEqualTo(scale * relative + 1e-300), what + "：期待 " + expected + "、実際 " + actual);
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void 有限でない値は計算せずに断る(double bad)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ILW.Models.Physics.Electrostatics.Electrostatics.ForceMagnitude(bad, 1e-9, 0.1));
            Assert.Throws<ArgumentOutOfRangeException>(() => ILW.Models.Physics.Electrostatics.Electrostatics.ForceMagnitude(1e-9, bad, 0.1));
            Assert.Throws<ArgumentOutOfRangeException>(() => ILW.Models.Physics.Electrostatics.Electrostatics.ForceMagnitude(1e-9, 1e-9, bad));
            var p = new ILW.Models.Physics.Vec3(bad, 0, 0);
            var none = new ILW.Models.Physics.Electrostatics.PointCharge[0];
            Assert.Throws<ArgumentException>(() => ILW.Models.Physics.Electrostatics.Electrostatics.TryField(none, p, out _));
            Assert.Throws<ArgumentException>(() => ILW.Models.Physics.Electrostatics.Electrostatics.TryPotential(none, p, out _));
        }

        [Test]
        public void 定数_k_は_ε0_から求めCODATA2022の値に合う()
        {
            Assert.AreEqual(8.8541878188e-12, PhysicalConstants.VacuumPermittivity);
            // 1 / (4π × 8.8541878188e-12) = 8.98755178...×10^9（別に手で計算した値）
            Near(8.9875517862e9, PhysicalConstants.Coulomb, 1e-9);
        }

        [Test]
        public void 手計算の値_1nCと1nCが10cm離れると約8_99e_minus7_N()
        {
            // F = k q1 q2 / r² = 8.9875517862e9 × 1e-9 × 1e-9 / 0.1² = 8.9875517862e-7
            Near(8.9875517862e-7, Electrostatics.ForceMagnitude(1 * NC, 1 * NC, 10 * CM), 1e-9);
            // 3 nC と −2 nC、5 cm：k × 6e-18 / 0.0025 = 2.15701e-5
            Near(PhysicalConstants.Coulomb * 6e-18 / 0.0025, Electrostatics.ForceMagnitude(3 * NC, -2 * NC, 5 * CM));
            Near(2.1570124287e-5, Electrostatics.ForceMagnitude(3 * NC, -2 * NC, 5 * CM), 1e-9);
        }

        [Test]
        public void 距離を2倍にすると力は4分の1_3倍なら9分の1()
        {
            foreach (var r in new[] { 1.0, 2.5, 7.0, 33.0 })
            {
                var f = Electrostatics.ForceMagnitude(4 * NC, 7 * NC, r * CM);
                Near(f / 4, Electrostatics.ForceMagnitude(4 * NC, 7 * NC, 2 * r * CM), 1e-12, "r = " + r);
                Near(f / 9, Electrostatics.ForceMagnitude(4 * NC, 7 * NC, 3 * r * CM), 1e-12, "r = " + r);
            }
        }

        [Test]
        public void 電気量を2倍にすると力は2倍_両方なら4倍()
        {
            var f = Electrostatics.ForceMagnitude(3 * NC, 5 * NC, 12 * CM);
            Near(2 * f, Electrostatics.ForceMagnitude(6 * NC, 5 * NC, 12 * CM));
            Near(4 * f, Electrostatics.ForceMagnitude(6 * NC, 10 * NC, 12 * CM));
        }

        [Test]
        public void 同符号は反発_異符号は引力_符号を反転すると向きが反転()
        {
            var a = Q(2, 0, 0);
            var b = Q(3, 10, 0);
            var f = Electrostatics.Force(b, a);
            Assert.Greater(f.X, 0, "同符号：b は a から遠ざかる向き（+x）");
            Near(Electrostatics.ForceMagnitude(2 * NC, 3 * NC, 10 * CM), f.Length);
            var g = Electrostatics.Force(Q(-3, 10, 0), a);
            Assert.Less(g.X, 0, "異符号：b は a に引き寄せられる（−x）");
            Near(-f, g, 1e-12, "片方の符号を反転すると向きだけが反転");
            Near(f, Electrostatics.Force(Q(-3, 10, 0), Q(-2, 0, 0)), 1e-12, "両方の符号を反転すると同じ");
        }

        [Test]
        public void 作用反作用_2つの力は大きさが同じで向きが反対()
        {
            var rnd = new Random(7);
            for (var i = 0; i < 200; i++)
            {
                var a = Q(rnd.Next(-10, 11), rnd.Next(-30, 31), rnd.Next(-20, 21), rnd.Next(-5, 6));
                var b = Q(rnd.Next(-10, 11), rnd.Next(-30, 31), rnd.Next(-20, 21), rnd.Next(-5, 6));
                if (Vec3.Distance(a.Position, b.Position) == 0) continue;
                var sum = Electrostatics.Force(a, b) + Electrostatics.Force(b, a);
                Assert.That(sum.Length, Is.LessThanOrEqualTo(Electrostatics.Force(a, b).Length * 1e-12 + 1e-300));
                // 力の向きは 2 つを結ぶ線にそう
                var along = Vec3.Cross(Electrostatics.Force(a, b), a.Position - b.Position);
                Assert.That(along.Length, Is.LessThanOrEqualTo(Electrostatics.Force(a, b).Length * Vec3.Distance(a.Position, b.Position) * 1e-12 + 1e-300));
            }
        }

        [Test]
        public void 重ね合わせ_合力は1つずつの力の和で_定義どおりの計算と一致()
        {
            var rnd = new Random(11);
            for (var t = 0; t < 100; t++)
            {
                var cs = Enumerable.Range(0, 3).Select(_ => Q(rnd.Next(-10, 11), rnd.Next(-30, 31), rnd.Next(-20, 21))).ToList();
                if (cs.Select(c => c.Position).Distinct().Count() < 3) continue;
                for (var i = 0; i < 3; i++)
                {
                    // 定義どおり：F = Σ k q_i q_j (r_i − r_j) / |r_i − r_j|³ を成分ごとに書いた素朴な計算
                    double fx = 0, fy = 0, fz = 0;
                    for (var j = 0; j < 3; j++)
                    {
                        if (j == i) continue;
                        double dx = cs[i].Position.X - cs[j].Position.X, dy = cs[i].Position.Y - cs[j].Position.Y, dz = cs[i].Position.Z - cs[j].Position.Z;
                        var r = System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
                        var k = 8.9875517862e9 * cs[i].Charge * cs[j].Charge / (r * r * r);
                        fx += k * dx; fy += k * dy; fz += k * dz;
                    }
                    Near(new Vec3(fx, fy, fz), Electrostatics.NetForce(cs, i), 1e-9, "t=" + t + " i=" + i);
                }
            }
        }

        [Test]
        public void 電場は試験電荷の大きさによらない_E_は_F_割る_q()
        {
            var sources = new[] { Q(5, 0, 0), Q(-3, 8, 6) };
            var point = new Vec3(4 * CM, -3 * CM, 0);
            Assert.IsTrue(Electrostatics.TryField(sources, point, out var e));
            foreach (var qt in new[] { 1.0, -2.0, 7.0, 0.5 })
            {
                var test = new PointCharge(point, qt * NC);
                var f = Electrostatics.Force(test, sources[0]) + Electrostatics.Force(test, sources[1]);
                Near(e, f / test.Charge, 1e-12, "qt = " + qt);
            }
        }

        [Test]
        public void 点電荷の電場は外向き_負なら内向き_大きさは_kq_割る_r2()
        {
            var p = new Vec3(0, 20 * CM, 0);
            Assert.IsTrue(Electrostatics.TryFieldOf(Q(4, 0, 0), p, out var e));
            Near(new Vec3(0, PhysicalConstants.Coulomb * 4 * NC / (0.2 * 0.2), 0), e);
            Assert.IsTrue(Electrostatics.TryFieldOf(Q(-4, 0, 0), p, out var e2));
            Near(-e, e2);
        }

        [Test]
        public void 双極子の中点の電場は正から負へ向き_同符号の中点は0()
        {
            var dipole = new[] { Q(3, -5, 0), Q(-3, 5, 0) };
            Assert.IsTrue(Electrostatics.TryField(dipole, Vec3.Zero, out var e));
            Assert.Greater(e.X, 0);
            Near(2 * PhysicalConstants.Coulomb * 3 * NC / (0.05 * 0.05), e.X, 1e-12);
            Assert.AreEqual(0, e.Y);
            Assert.IsTrue(Electrostatics.TryField(new[] { Q(3, -5, 0), Q(3, 5, 0) }, Vec3.Zero, out var zero));
            Assert.That(zero.Length, Is.LessThan(1e-9));
        }

        [Test]
        public void 特異点_重なった電荷の力は例外_電荷の位置の電場と電位は定義されない()
        {
            Assert.Throws<ArgumentException>(() => Electrostatics.Force(Q(1, 3, 4), Q(2, 3, 4)));
            Assert.Throws<ArgumentOutOfRangeException>(() => Electrostatics.ForceMagnitude(1 * NC, 1 * NC, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => Electrostatics.ForceMagnitude(1 * NC, 1 * NC, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Electrostatics.ForceMagnitude(1 * NC, 1 * NC, double.NaN));
            Assert.IsFalse(Electrostatics.TryField(new[] { Q(1, 3, 4) }, new Vec3(3 * CM, 4 * CM, 0), out _));
            Assert.IsFalse(Electrostatics.TryPotential(new[] { Q(1, 3, 4) }, new Vec3(3 * CM, 4 * CM, 0), out _));
            Assert.Throws<ArgumentException>(() => new PointCharge(new Vec3(double.NaN, 0, 0), 1));
            Assert.Throws<ArgumentException>(() => new PointCharge(Vec3.Zero, double.PositiveInfinity));
        }

        [Test]
        public void 電荷が無ければ電場は0_0Cの電荷は力を受けない()
        {
            Assert.IsTrue(Electrostatics.TryField(new PointCharge[0], new Vec3(1, 2, 3), out var e));
            Assert.AreEqual(Vec3.Zero, e);
            Assert.AreEqual(0, Electrostatics.Force(Q(0, 0, 0), Q(5, 3, 0)).Length);
        }

        [Test]
        public void 極端な値でもNaNや無限大にならない()
        {
            // 最も近い置き方（0.1 mm）と最も遠い置き方、大きい電気量・小さい電気量
            foreach (var (q, r) in new[] { (10.0, 0.01), (10.0, 1000.0), (1e-6, 0.01), (1e6, 0.001) })
            {
                var f = Electrostatics.Force(Q(q, 0, 0), Q(q, r, 0));
                Assert.IsTrue(f.IsFinite, q + " nC, " + r + " cm");
                Assert.IsFalse(double.IsNaN(f.Length));
            }
            Assert.IsTrue(new Vec3(1e300, 1e300, 0).Length < double.PositiveInfinity, "長さの計算があふれない");
        }

        [Test]
        public void 電位は無限遠を0とし_電場は電位の坂の向き()
        {
            var cs = new[] { Q(4, -6, 2), Q(-7, 9, -3) };
            var p = new Vec3(1 * CM, 5 * CM, 0);
            Assert.IsTrue(Electrostatics.TryPotential(cs, p, out var v));
            Assert.IsTrue(Electrostatics.TryField(cs, p, out var e));
            // E = −∇V を中心差分で確かめる
            const double h = 1e-6;
            Electrostatics.TryPotential(cs, p + new Vec3(h, 0, 0), out var vx1);
            Electrostatics.TryPotential(cs, p - new Vec3(h, 0, 0), out var vx0);
            Electrostatics.TryPotential(cs, p + new Vec3(0, h, 0), out var vy1);
            Electrostatics.TryPotential(cs, p - new Vec3(0, h, 0), out var vy0);
            Near(e.X, -(vx1 - vx0) / (2 * h), 1e-5);
            Near(e.Y, -(vy1 - vy0) / (2 * h), 1e-5);
            Assert.AreNotEqual(0, v);
        }
    }

    public class FieldLineTests
    {
        private const double NC = PhysicalConstants.NanoCoulomb;
        private const double CM = PhysicalConstants.Centimeter;
        private static PointCharge Q(double nc, double xCm, double yCm) => new PointCharge(new Vec3(xCm * CM, yCm * CM, 0), nc * NC);

        [Test]
        public void 本数は電気量に比例_0でない電荷は最低1本()
        {
            var s = new FieldLineSettings { ChargePerLine = 0.5 * NC };
            Assert.AreEqual(0, FieldLines.LineCount(0, s));
            Assert.AreEqual(2, FieldLines.LineCount(1 * NC, s));
            Assert.AreEqual(8, FieldLines.LineCount(-4 * NC, s));
            Assert.AreEqual(1, FieldLines.LineCount(0.1 * NC, s));
        }

        [Test]
        public void 正の電荷1つ_線はまっすぐ外へ伸び盤の外で終わる()
        {
            var lines = FieldLines.Trace(new[] { Q(4, 0, 0) }, new FieldLineSettings());
            Assert.AreEqual(4, lines.Count);
            foreach (var l in lines)
            {
                Assert.AreEqual(FieldLineEnd.LeftBounds, l.End);
                var dir = (l.Points[1] - l.Points[0]).Normalized;
                foreach (var p in l.Points.Skip(1))
                    Assert.That(Vec3.Cross(dir, p).Length, Is.LessThan(1e-12), "まっすぐ（向きが変わらない）");
            }
        }

        [Test]
        public void 同じ大きさの双極子_軸の外向きの線だけ無限へ_ほかは負に入り_負からは足りない1本だけ出る()
        {
            // 正の電荷から負と反対向きに軸にそって出る線は、戻らずに無限へ伸びる（対称性から、軸の上の電場はいつも軸にそう）。
            // ほかの 3 本は負に入る。負の電荷には 3 本しか入らないので、足りない 1 本を、入ってきた線から遠い向き（軸の外向き）に出す
            var cs = new[] { Q(4, -6, 0), Q(-4, 6, 0) };
            var s = new FieldLineSettings { MinX = -1, MaxX = 1, MinY = -1, MaxY = 1, MaxLength = 20, MaxStep = 0.01 };
            var lines = FieldLines.Trace(cs, s);
            var fromPositive = lines.Where(l => l.StartCharge == 0).ToList();
            Assert.AreEqual(4, fromPositive.Count);
            Assert.AreEqual(3, fromPositive.Count(l => l.End == FieldLineEnd.OnCharge && l.EndCharge == 1), string.Join(",", fromPositive.Select(l => l.End)));
            var outward = fromPositive.Single(l => l.End != FieldLineEnd.OnCharge);
            Assert.AreEqual(FieldLineEnd.LeftBounds, outward.End);
            Assert.Less(outward.Points.Last().X, -0.9, "左（−x）へ軸にそって出る");
            var fromNegative = lines.Where(l => l.StartCharge == 1).ToList();
            Assert.AreEqual(1, fromNegative.Count);
            Assert.AreEqual(FieldLineEnd.LeftBounds, fromNegative[0].End);
            Assert.Greater(fromNegative[0].Points.Last().X, 0.9, "右（+x）へ軸にそって出る");
        }

        [Test]
        public void 負が大きいと_足りない本数だけ負から出し_無限へ伸びる()
        {
            var cs = new[] { Q(2, -6, 0), Q(-6, 6, 0) };
            var lines = FieldLines.Trace(cs, new FieldLineSettings());
            var fromPositive = lines.Where(l => l.StartCharge == 0).ToList();
            var fromNegative = lines.Where(l => l.StartCharge == 1).ToList();
            Assert.AreEqual(2, fromPositive.Count);
            var arrived = fromPositive.Count(l => l.End == FieldLineEnd.OnCharge && l.EndCharge == 1);
            Assert.AreEqual(6 - arrived, fromNegative.Count);
            Assert.IsTrue(fromNegative.All(l => l.End != FieldLineEnd.OnCharge || l.EndCharge == 0));
        }

        [Test]
        public void 線の上ではどこでも電場の向きにそう()
        {
            var cs = new[] { Q(5, -8, 3), Q(-3, 7, -4), Q(2, 1, 9) };
            foreach (var l in FieldLines.Trace(cs, new FieldLineSettings()))
            {
                var sign = cs[l.StartCharge].Charge > 0 ? 1 : -1;
                for (var i = 2; i < l.Points.Count - 2; i += 5)
                {
                    var tangent = (l.Points[i + 1] - l.Points[i - 1]).Normalized;
                    Assert.IsTrue(Electrostatics.TryField(cs, l.Points[i], out var e));
                    Assert.Greater(Vec3.Dot(tangent, e.Normalized) * sign, 0.995, "線の向きが電場とずれている：" + l.Points[i]);
                }
            }
        }

        [Test]
        public void 刻みを半分にしても線はほとんど変わらない()
        {
            var cs = new[] { Q(5, -8, 3), Q(-3, 7, -4) };
            var coarse = new FieldLineSettings();
            var fine = coarse.Copy();
            fine.StepFactor /= 2; fine.MinStep /= 2; fine.MaxStep /= 2;
            var a = FieldLines.Trace(cs, coarse);
            var b = FieldLines.Trace(cs, fine);
            Assert.AreEqual(a.Count, b.Count);
            for (var i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].End, b[i].End, "終わり方が同じ：線 " + i);
                // 細かい線の各点から、粗い線（折れ線）までの距離が 0.5 mm 未満
                foreach (var p in b[i].Points.Where((_, k) => k % 10 == 0))
                    Assert.Less(DistanceToPolyline(p, a[i].Points), 0.0005, "線 " + i);
            }
        }

        private static double DistanceToPolyline(Vec3 p, IReadOnlyList<Vec3> line)
        {
            var best = double.MaxValue;
            for (var k = 0; k + 1 < line.Count; k++)
            {
                var a = line[k]; var d = line[k + 1] - a;
                var t = d.SqrLength == 0 ? 0 : System.Math.Max(0, System.Math.Min(1, Vec3.Dot(p - a, d) / d.SqrLength));
                best = System.Math.Min(best, Vec3.Distance(p, a + d * t));
            }
            return best;
        }

        [Test]
        public void 同符号の2つの間_まっすぐ向かう線は電場0の点で止まる()
        {
            var cs = new[] { Q(3, -5, 0), Q(3, 5, 0) };
            var lines = FieldLines.Trace(cs, new FieldLineSettings());
            var toward = lines.Where(l => l.StartCharge == 0 && System.Math.Abs((l.Points[1] - l.Points[0]).Normalized.X - 1) < 1e-9).ToList();
            Assert.AreEqual(1, toward.Count);
            Assert.AreEqual(FieldLineEnd.Stagnation, toward[0].End);
            Assert.Less(System.Math.Abs(toward[0].Points.Last().X), 0.003, "真ん中の近くで止まる");
            Assert.IsTrue(lines.All(l => l.End != FieldLineEnd.OnCharge), "同符号の電荷には入らない");
        }

        [Test]
        public void 平面の外の電荷と_おかしな設定は断る()
        {
            Assert.Throws<ArgumentException>(() => FieldLines.Trace(new[] { new PointCharge(new Vec3(0, 0, 0.01), NC) }, new FieldLineSettings()));
            Assert.Throws<ArgumentException>(() => FieldLines.Trace(new[] { Q(1, 0, 0) }, new FieldLineSettings { ChargePerLine = 0 }));
            Assert.Throws<ArgumentException>(() => FieldLines.Trace(new[] { Q(1, 0, 0) }, new FieldLineSettings { MaxX = -1 }));
        }
    }
}
