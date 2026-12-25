using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Lessons.Physics.Magnetism;
using ILW.Models.Physics;
using ILW.Models.Physics.Magnetism;
using ILW.Tests.Pure.Learning;
using NUnit.Framework;

namespace ILW.Tests.Pure.Physics
{
    /// <summary>磁場・力・電磁誘導・電磁波（docs/CURRICULUM.md §1-7〜1-9 の手計算の例と、式とは別の計算での確かめ）。</summary>
    public class MagnetismTests
    {
        private const double Mu0 = PhysicalConstants.VacuumPermeability;

        private static void Near(double expected, double actual, double relative, string what = "") =>
            Assert.AreEqual(expected, actual, System.Math.Abs(expected) * relative, what);

        private static MagneticFieldResult Field(IReadOnlyDictionary<string, int> v) => new MagneticFieldResult(v);
        private static MagneticForceResult Force(IReadOnlyDictionary<string, int> v) => new MagneticForceResult(v);

        // ---------------- 磁場 ----------------

        [Test]
        public void 平行な2本の電流_手計算の例と一致()
        {
            var r = Field(MagneticFieldLesson.Wires(4, 2, 0, 0));
            Assert.AreEqual(0, r.B.X);
            Near(4.00e-6, r.B.Y, 1e-6, "奥向き 4.00 μT");
            Near(10 / System.Math.PI, r.H, 1e-9, "H = (4 − 2)/(2π × 0.1)");
            Assert.AreEqual(0, Field(MagneticFieldLesson.Wires(3, 3, 0, 0)).Magnitude, "同じ電流の真ん中はちょうど 0");
        }

        [Test]
        public void ソレノイドとコイルの中心_手計算の例と一致()
        {
            Near(2.513e-3, Field(MagneticFieldLesson.Coil(2, 10)).B.X, 2e-4);
            Near(4e-7 * System.Math.PI * 10 * 2 / (2 * 0.1), Field(MagneticFieldLesson.Loop(2, 10, 10, 0)).B.X, 1e-8);
            Assert.Less(Field(MagneticFieldLesson.Coil(-2, 10)).B.X, 0);
        }

        [Test]
        public void コイルの式は_ビオサバールの足し算と一致し_ソレノイドはコイルを並べた和と一致()
        {
            foreach (var z in new[] { -0.2, 0.0, 0.03, 0.25 })
                Near(Magnetostatics.LoopOnAxis(3, 0.08, 5, z), Magnetostatics.LoopAt(3, 0.08, 5, new Vec3(z, 0, 0)).X, 1e-9, "z = " + z);
            // 半径 2 cm、1 m あたり 1000 巻きを、長さ 4 m だけ並べる
            var sum = Enumerable.Range(-2000, 4001).Sum(k => Magnetostatics.LoopOnAxis(2, 0.02, 1, k * 1e-3));
            Near(sum, Magnetostatics.Solenoid(2, 1000), 1e-3);
        }

        [Test]
        public void アンペールの法則_囲んだ電流だけで決まり_磁場の湧き出しは無い()
        {
            var wires = new[] { new LongWire(-0.1, 0, 4), new LongWire(0.1, 0, 2) };
            (double around, double outward) Circle(double x, double r)
            {
                const int n = 2000;
                double a = 0, o = 0;
                for (var i = 0; i < n; i++)
                {
                    var t = 2 * System.Math.PI * (i + 0.5) / n;
                    double c = System.Math.Cos(t), s = System.Math.Sin(t);
                    Assert.IsTrue(Magnetostatics.TryWires(wires, x + r * c, r * s, out var b));
                    a += (-s * b.X + c * b.Y) * r * 2 * System.Math.PI / n;
                    o += (c * b.X + s * b.Y) * r * 2 * System.Math.PI / n;
                }
                return (a, o);
            }
            foreach (var (x, r, i) in new[] { (-0.1, 0.05, 4.0), (0.1, 0.05, 2.0), (0.0, 0.3, 6.0), (0.0, 0.05, 0.0) })
            {
                var (around, outward) = Circle(x, r);
                Assert.AreEqual(Mu0 * i, around, Mu0 * 1e-9, "囲んだ電流 " + i);
                Assert.AreEqual(0, outward, Mu0 * 1e-9);
            }
        }

        [Test]
        public void 計算できない値は断る()
        {
            Assert.IsFalse(Magnetostatics.TryWires(new[] { new LongWire(0, 0, 1) }, 0, 0, out _));
            foreach (var bad in new[] { 0, -1, double.NaN, double.PositiveInfinity })
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => Magnetostatics.WireMagnitude(1, bad));
                Assert.Throws<ArgumentOutOfRangeException>(() => Magnetostatics.LoopOnAxis(1, bad, 1, 0));
                Assert.Throws<ArgumentOutOfRangeException>(() => Magnetostatics.ParallelForce(1, 1, bad));
                Assert.Throws<ArgumentOutOfRangeException>(() => Induction.Emf(1, 0, 1, bad));
                Assert.Throws<ArgumentOutOfRangeException>(() => Induction.SelfEmf(1, 1, bad));
                Assert.Throws<ArgumentOutOfRangeException>(() => new SlidingRod(1, 1, 1, bad));
                Assert.Throws<ArgumentOutOfRangeException>(() => Waves.Speed(bad));
            }
            Assert.IsFalse(LabLessonTests.Load<MagneticFieldLesson>().TrySetAll(MagneticFieldLesson.Wires(5, 0, -10, 0)).Accepted, "導線の上");
            Assert.IsTrue(LabLessonTests.Load<MagneticFieldLesson>().TrySetAll(MagneticFieldLesson.Wires(5, 0, 10, 0)).Accepted, "電流 0 の導線は無いのと同じ");
        }

        // ---------------- 力 ----------------

        [Test]
        public void 陽子の円運動_手計算の例と一致()
        {
            var r = Force(MagneticForceLesson.Particle(0, 2, 6, 20, 0));
            Near(-6.4087e-16, r.Force, 1e-4, "手前向き");
            Near(0.10440, r.Radius, 1e-4);
            Near(3.2797e-6, r.Period, 1e-4);
            Assert.Greater(Force(MagneticForceLesson.Particle(1, 2, 6, 20, 0)).Force, 0, "電子は奥向き");
        }

        [Test]
        public void 軌道の数値計算は_式の半径と周期に合い_磁場だけでは速さが変わらない()
        {
            foreach (var kind in new[] { 0, 1, 2 })
                foreach (var th in new[] { 2, 4, 6 })
                {
                    var r = Force(MagneticForceLesson.Particle(kind, 3, th, -25, 0));
                    var pts = ChargedParticle.Trace(r.Charge, r.Mass, r.Velocity, Vec3.Zero, new Vec3(0, 0, r.B), r.Period, 2000, out var v);
                    Near(r.Speed, v.Length, 1e-10);
                    var end = pts[pts.Count - 1];
                    Assert.AreEqual(0, new Vec3(end.X, end.Y, 0).Length, r.Radius * 1e-4, "1 周で戻る");
                    Assert.AreEqual(r.Pitch, end.Z, r.Radius * 1e-4 + r.Pitch * 1e-9);
                    Near(2 * r.Radius, pts.Max(p => p.Y) - pts.Min(p => p.Y), 1e-4, "直径");
                }
        }

        [Test]
        public void 速度選択器_つり合う速さだけまっすぐ進む()
        {
            var r = Force(MagneticForceLesson.Particle(0, 2, 6, 20, 4));
            Assert.AreEqual(0, r.Force);
            Assert.IsTrue(r.Trace().All(p => System.Math.Abs(p.Y) < 1e-9));
            Assert.Less(Force(MagneticForceLesson.Particle(0, 4, 6, 20, 4)).Force, 0, "速いと磁場の力が勝つ");
            Assert.Greater(Force(MagneticForceLesson.Particle(0, 1, 6, 20, 4)).Force, 0, "遅いと電場の力が勝つ");
        }

        [Test]
        public void 光の速さに近づく組み合わせは断り_受けた組み合わせの軌道は遅いまま()
        {
            var l = LabLessonTests.Load<MagneticForceLesson>();
            StringAssert.Contains("1/10", l.TrySetAll(MagneticForceLesson.Particle(1, 1, 6, 1, 20)).Reason);
            foreach (var kind in new[] { 0, 1, 2 })
                foreach (var b in new[] { -50, -3, 0, 2, 10, 50 })
                    foreach (var e in new[] { 0, 1, 20 })
                        foreach (var th in new[] { 0, 3, 6 })
                        {
                            var v = MagneticForceLesson.Particle(kind, 10, th, b, e);
                            if (!l.TrySetAll(v).Accepted) continue;
                            var pts = Force(v).Trace();
                            var time = b != 0 ? 1.5 * Force(v).Period : 0;
                            Assert.IsTrue(pts.All(p => p.IsFinite));
                            if (time > 0) for (var i = 1; i < pts.Count; i++) Assert.Less(Vec3.Distance(pts[i], pts[i - 1]) / (time / (pts.Count - 1)), MagneticForceLesson.MaxSpeed * 1.001);
                        }
        }

        [Test]
        public void 導線の力と平行な電流_手計算の例と一致()
        {
            Near(0.100, Force(MagneticForceLesson.Wire(5, 20, 20, 2)).WireForce, 1e-12);
            Assert.AreEqual(0, Force(MagneticForceLesson.Wire(5, 20, 20, 12)).WireForce, "180° では 0");
            Near(5.0e-5, Force(MagneticForceLesson.Pair(5, 5, 10)).PairForce, 1e-6, "2×10^-7 × 25 ÷ 0.1");
            // 一方の磁場の中の導線 1 m の力として計算しても同じで、向きは相手の方
            Magnetostatics.TryWires(new[] { new LongWire(0, 0, 5) }, 0.1, 0, out var b);
            var f = Magnetostatics.WireForce(5, new Vec3(0, 0, 1), b);
            Near(-5.0e-5, f.X, 1e-6);
        }

        // ---------------- 電磁誘導 ----------------

        [Test]
        public void コイルと棒_手計算の例と一致し_仕事率と電力が等しい()
        {
            var coil = new InductionResult(InductionLesson.Coil(20, 5, 0, 10, 30, 10));
            Near(-2.00, coil.Emf, 1e-9);
            Assert.AreEqual("cw", coil.Turn, "上向きの磁束が増えると、下向きの磁場をつくる時計回り");
            Assert.AreEqual("ccw", new InductionResult(InductionLesson.Coil(20, 5, 0, 30, 10, 10)).Turn);
            Assert.AreEqual("none", new InductionResult(InductionLesson.Coil(20, 5, 0, 30, 30, 10)).Turn);
            Assert.AreEqual("none", new InductionResult(InductionLesson.Coil(20, 5, 6, 10, 30, 10)).Turn, "面が磁場に平行なら磁束は 0");

            var rod = new InductionResult(InductionLesson.Rod(4, 40, 50, 2)).Rod;
            Near(0.40, rod.Emf, 1e-9); Near(0.20, rod.Current, 1e-9); Near(0.020, rod.Force, 1e-9); Near(0.080, rod.MechanicalPower, 1e-9);
            var rng = new Random(3);
            for (var i = 0; i < 200; i++)
            {
                var r = new InductionResult(InductionLesson.Rod(rng.Next(2, 11), rng.Next(1, 51), rng.Next(1, 51), rng.Next(1, 101))).Rod;
                Near(r.ElectricPower, r.MechanicalPower, 1e-12);
            }
        }

        [Test]
        public void 棒の起電力は_回路を貫く磁束の変化と一致し_力は動きと逆向き()
        {
            var rod = new SlidingRod(0.2, 4, 0.5, 2);
            // 1 ms で広がる面積 × B
            Near(System.Math.Abs(Induction.Emf(1, 0, 0.5 * 0.2 * 4 * 1e-3, 1e-3)), rod.Emf, 1e-9);
            // 電流は手前（−y）へ流れ、棒の力は左（−x）
            var f = Magnetostatics.WireForce(rod.Current, new Vec3(0, -0.2, 0), new Vec3(0, 0, 0.5));
            Near(-rod.Force, f.X, 1e-9);
            // 正の電荷が棒の中で押される向きも手前
            Assert.Less(ChargedParticle.Force(1, new Vec3(4, 0, 0), Vec3.Zero, new Vec3(0, 0, 0.5)).Y, 0);
        }

        [Test]
        public void 自己誘導()
        {
            var r = new InductionResult(InductionLesson.Self(10, 5, 10));
            Near(-0.5, r.Emf, 1e-12);
            Near(0.125, r.StoredEnergy, 1e-12);
            // 電源がした仕事 ∫ L (dI/dt) I dt と一致
            Near(Enumerable.Range(0, 1000).Sum(k => 0.01 * 50 * (5 * (k + 0.5) / 1000) * 1e-4), r.StoredEnergy, 1e-9);
        }

        // ---------------- 電磁波 ----------------

        [Test]
        public void 光の速さは_電気と磁気の定数から決まる()
        {
            Near(PhysicalConstants.SpeedOfLight, Waves.Speed(1), 1e-9);
            var r = new WaveResult(WaveLesson.Wave(10, 4, 10, 0));
            Near(PhysicalConstants.SpeedOfLight / 2, r.Speed, 1e-9);
            Near(0.149896, r.Wavelength, 1e-5);
            Near(10 / PhysicalConstants.SpeedOfLight * 2, r.B0, 1e-9);
            // エネルギーの流れ E×B/μ0 の平均（sin² の平均は 1/2）
            Near(r.E0 * r.B0 / Mu0 / 2, r.Intensity, 1e-9);
            var air = new WaveResult(WaveLesson.Wave(10, 1, 10, 0));
            Near(0.1327, air.Intensity, 1e-3, "10 V/m の平面波は約 0.133 W/m²");
        }

        [Test]
        public void 波はファラデーの法則と_進む向きを満たす()
        {
            var r = new WaveResult(WaveLesson.Wave(12, 3, 20, 0));
            // 電場が z、磁場が y 成分 By = −E/v のとき、ファラデーの法則は ∂By/∂t = ∂Ez/∂x、
            // アンペール・マクスウェルの法則は ∂By/∂x = ε0 εr μ0 ∂Ez/∂t。時間と場所で別々に微分して比べる
            const double h = 1e-5;
            double At(int t, double x) => new WaveResult(WaveLesson.Wave(12, 3, 20, t)).FieldAt(x);
            double InTime(double x) => (r.FieldAt(x, h) - r.FieldAt(x, -h)) / (2 * h) * r.Frequency;
            double InSpace(double x) => (r.FieldAt(x + h) - r.FieldAt(x - h)) / (2 * h);
            var steep = r.E0 * 2 * System.Math.PI / r.Wavelength;
            for (var x = 0.0; x < 0.3; x += 0.017)
            {
                Assert.AreEqual(InSpace(x), -InTime(x) / r.Speed, steep * 1e-5);
                Assert.AreEqual(-InSpace(x) / r.Speed, PhysicalConstants.VacuumPermittivity * r.Er * Mu0 * InTime(x), steep * 1e-5 / r.Speed);
                Assert.AreEqual(r.FieldAt(x), At(2, x + r.Wavelength / 4), 1e-9, "1/4 周期で 1/4 波長だけ右へ進む");
                Assert.AreEqual(r.FieldAt(x), At(WaveLesson.PhaseSteps, x), 1e-9, "1 周期で元に戻る");
            }
            Assert.AreEqual("right", MagnetismTexts.DirectionOf(Vec3.Cross(MagnetismTexts.Directions["up"], MagnetismTexts.Directions["near"])));
        }

        [Test]
        public void 変位電流は_極板の外で充電の電流と等しく_縁で磁場がつながる()
        {
            var inside = new WaveResult(WaveLesson.Displacement(10, 10, 5));
            Near(0.25, inside.Displacement, 1e-9);
            Near(1.0e-6, inside.B, 1e-6, "2×10^-7 × 0.25 ÷ 0.05");
            var outside = new WaveResult(WaveLesson.Displacement(10, 5, 10));
            Near(1.0, outside.Displacement, 1e-9);
            Near(outside.WireB, outside.B, 1e-9);
            Near(Waves.FieldBetweenPlates(1, 0.05, 0.05 * (1 - 1e-9)), Waves.FieldBetweenPlates(1, 0.05, 0.05 * (1 + 1e-9)), 1e-6);
        }

        // ---------------- 問題の正解を別の方法で確かめる ----------------

        [Test]
        public void 向きの問題の正解は_左手の法則と右ねじの表に合う()
        {
            var name = new Dictionary<string, string> { { "右", "right" }, { "左", "left" }, { "奥", "far" }, { "手前", "near" }, { "上", "up" }, { "下", "down" } };
            // 右 × 奥 = 上 から、順に回した組（逆順は符号が逆）
            string Cross(string a, string b)
            {
                string[] plus = { "right", "far", "up" }, minus = { "left", "near", "down" };
                int A(string x) => System.Math.Max(Array.IndexOf(plus, x), Array.IndexOf(minus, x));
                var sign = (plus.Contains(a) ? 1 : -1) * (plus.Contains(b) ? 1 : -1) * ((A(b) - A(a) + 3) % 3 == 1 ? 1 : -1);
                var c = 3 - A(a) - A(b);
                return sign > 0 ? plus[c] : minus[c];
            }
            string Correct(SingleChoice e) => e.Correct;
            var force = LabLessonTests.Load<MagneticForceLesson>();
            var wave = LabLessonTests.Load<WaveLesson>();
            for (var seed = 0; seed < 200; seed++)
            {
                var f = (SingleChoice)force.CreateExercise("direction", seed);
                var m = System.Text.RegularExpressions.Regex.Match(f.Prompt, "が(右|左|奥|手前|上|下)向きに動いている。磁場は(右|左|奥|手前|上|下)向き");
                string v = name[m.Groups[1].Value], b = name[m.Groups[2].Value];
                Assert.AreEqual(f.Prompt.StartsWith("正") ? Cross(v, b) : Cross(b, v), Correct(f), f.Prompt);
                var w = (SingleChoice)wave.CreateExercise("direction", seed);
                m = System.Text.RegularExpressions.Regex.Match(w.Prompt, "電場が(右|左|奥|手前|上|下)向き、磁場が(右|左|奥|手前|上|下)向き");
                Assert.AreEqual(Cross(name[m.Groups[1].Value], name[m.Groups[2].Value]), Correct(w), w.Prompt);
            }
        }

        [Test]
        public void 誘導電流の向きの問題は_レンツの法則の表に合う()
        {
            var l = LabLessonTests.Load<InductionLesson>();
            var seen = new HashSet<string>();
            for (var seed = 0; seed < 200; seed++)
            {
                var e = (SingleChoice)l.CreateExercise("direction", seed);
                var up = e.Prompt.Contains("上向きの磁場");
                var expected = e.Prompt.Contains("変わらない") ? "none" : e.Prompt.Contains("強くなって") == up ? "cw" : "ccw";
                Assert.AreEqual(expected, e.Correct, e.Prompt);
                seen.Add(expected + up);
            }
            Assert.AreEqual(6, seen.Count);
        }
    }
}
