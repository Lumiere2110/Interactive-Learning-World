using System.Linq;
using System.Numerics;
using ILW.Models.Eng.Circuits;
using ILW.Models.Eng.Networks;
using ILW.Models.Eng.Signals;
using NUnit.Framework;

namespace ILW.Tests.Pure.Eng
{
    /// <summary>電気・電子（回路網の定理・過渡現象・交流・フィルタ）の計算。答えは別の方法（数値積分・複素数・総当たり）と比べる。</summary>
    public class ElectricModelTests
    {
        private static Rational Q(int a, int b = 1) => new Rational(a, b);

        [Test]
        public void 回路網_手計算の例と合う()
        {
            // 12 V・6 Ω と 6 V・3 Ω、負荷 2 Ω：短絡電流 2 + 2 = 4 A、等価抵抗 2 Ω、等価電圧 8 V、負荷 4 V・2 A・8 W
            var n = new TwoSourceNetwork(12, 6, 6, 3, 2);
            Assert.AreEqual(Q(4), n.Norton);
            Assert.AreEqual(Q(2), n.Resistance);
            Assert.AreEqual(Q(8), n.Thevenin);
            Assert.AreEqual(Q(4), n.Voltage);
            Assert.AreEqual(Q(2), n.OnlyFirst);
            Assert.AreEqual(Q(2), n.OnlySecond);
            Assert.AreEqual(Q(8), n.Power);
            Assert.AreEqual(Q(4), n.PowerSum, "電力は片方ずつの和にならない");
            Assert.IsTrue(n.Matched);
            Assert.AreEqual(Q(8), n.MaxPower);
            Assert.AreEqual(Q(1, 2), n.Efficiency);
        }

        [Test]
        public void 回路網_重ね合わせと等価回路と電流則がいつも成り立つ()
        {
            foreach (var v1 in new[] { -12, -5, 0, 7, 12 })
                foreach (var v2 in new[] { -9, 0, 4, 12 })
                    foreach (var r1 in new[] { 1, 7, 24 })
                        foreach (var r2 in new[] { 1, 5, 24 })
                            foreach (var load in new[] { 1, 6, 48 })
                            {
                                var n = new TwoSourceNetwork(v1, r1, v2, r2, load);
                                Assert.AreEqual(n.Voltage, n.OnlyFirst + n.OnlySecond);
                                Assert.AreEqual(n.Voltage, n.Thevenin * load / (n.Resistance + load), "テブナン");
                                Assert.AreEqual(n.Current, n.Norton * n.Resistance / (n.Resistance + load), "ノートン");
                                Assert.AreEqual(n.Current, n.CurrentFirst + n.CurrentSecond, "電流則");
                                Assert.IsTrue(n.Power <= n.MaxPower);
                                Assert.AreEqual(n.Power.ToDouble(), n.PowerAt(load), 1e-9);
                            }
        }

        [Test]
        public void 回路網_負荷を総当たりすると電力の最大は等価抵抗に等しいとき()
        {
            foreach (var (r1, r2) in new[] { (6, 3), (12, 12), (24, 8), (4, 12) })
            {
                var best = Enumerable.Range(1, 48).OrderByDescending(x => new TwoSourceNetwork(12, r1, 3, r2, x).Power).First();
                Assert.AreEqual(new TwoSourceNetwork(12, r1, 3, r2, 1).Resistance, Q(best));
            }
        }

        [Test]
        public void 回路網_負荷を大きくすると開放電圧に近づき小さくすると短絡電流に近づく()
        {
            var open = new TwoSourceNetwork(10, 4, -3, 5, 100000000);
            Assert.AreEqual(open.Thevenin.ToDouble(), open.Voltage.ToDouble(), 1e-6);
            var closed = new TwoSourceNetwork(10, 4, -3, 5, Q(1, 100000000));
            Assert.AreEqual(closed.Norton.ToDouble(), closed.Current.ToDouble(), 1e-6);
        }

        [Test]
        public void 過渡現象_微分方程式を数値で解いた結果と合う()
        {
            foreach (TransientKind kind in System.Enum.GetValues(typeof(TransientKind)))
            {
                var capacitor = kind == TransientKind.Charge || kind == TransientKind.Discharge;
                var m = new FirstOrderTransient(kind, 12, capacitor ? 10000 : 20, capacitor ? 47e-6 : 0.05);
                Assert.AreEqual(capacitor ? 0.47 : 0.0025, m.Tau, 1e-12);
                double source = m.Driven ? 12 : 0, x = m.StateStart, heat = 0, supplied = 0, h = m.Tau / 2000;
                double Slope(double s) => capacitor ? (source - s) / m.Tau : (source / m.R - s) / m.Tau;
                double I(double s) => capacitor ? (source - s) / m.R : s;
                for (var n = 0; n < 6000; n++)
                {
                    if (n % 1000 == 0)
                    {
                        var t = n * h;
                        Assert.AreEqual(x, m.State(t), 1e-7, kind + " 状態");
                        Assert.AreEqual(I(x), m.Current(t), 1e-7, kind + " 電流");
                        Assert.AreEqual(heat, m.Heat(t), 1e-6, kind + " 熱");
                        Assert.AreEqual(supplied, m.Supplied(t), 1e-6, kind + " 電源");
                    }
                    double k1 = Slope(x), k2 = Slope(x + h / 2 * k1), k3 = Slope(x + h / 2 * k2), k4 = Slope(x + h * k3), next = x + h / 6 * (k1 + 2 * k2 + 2 * k3 + k4), mid = x + h / 2 * k2;
                    double a = I(x), b = I(mid), c = I(next);
                    heat += h / 6 * (a * a + 4 * b * b + c * c) * m.R;
                    supplied += h / 6 * (a + 4 * b + c) * source;
                    x = next;
                }
            }
        }

        [Test]
        public void 過渡現象_電圧則とエネルギーの収支がいつも成り立つ()
        {
            foreach (TransientKind kind in System.Enum.GetValues(typeof(TransientKind)))
                foreach (var t in new[] { 0, 1e-9, 0.3, 1, 2.5, 6 })
                {
                    var m = new FirstOrderTransient(kind, 9, 3, kind == TransientKind.Rise || kind == TransientKind.Decay ? 3 : 1 / 3.0); // τ = 1 s
                    Assert.AreEqual(1, m.Tau, 1e-12);
                    if (kind == TransientKind.Discharge) Assert.AreEqual(0, m.ResistorVoltage(t) + m.StorageVoltage(t), 1e-12);
                    else Assert.AreEqual(m.Driven ? 9 : 0, m.ResistorVoltage(t) + m.StorageVoltage(t), 1e-9);
                    Assert.AreEqual(m.Stored(0) + m.Supplied(t), m.Stored(t) + m.Heat(t), 1e-9, kind + " t=" + t);
                }
        }

        [Test]
        public void 過渡現象_時定数での割合と充電の熱()
        {
            var m = new FirstOrderTransient(TransientKind.Charge, 10, 1000, 1e-6);
            Assert.AreEqual(6.32121, m.StorageVoltage(m.Tau), 1e-5);
            Assert.AreEqual(9.50213, m.StorageVoltage(3 * m.Tau), 1e-5);
            Assert.AreEqual(9.93262, m.StorageVoltage(5 * m.Tau), 1e-5);
            foreach (var r in new[] { 1.0, 50, 1e5 })
            {
                var x = new FirstOrderTransient(TransientKind.Charge, 10, r, 1e-6);
                Assert.AreEqual(0.5e-4, x.Heat(60 * x.Tau), 1e-12, "熱は R によらず ½CE²");
                Assert.AreEqual(0.5e-4, x.Stored(60 * x.Tau), 1e-12);
            }
        }

        [Test]
        public void 交流_複素数で計算した結果と合う()
        {
            foreach (var f in new[] { 10.0, 50, 500, 1000 })
                foreach (var r in new[] { 1.0, 40, 200 })
                    foreach (var l in new[] { 0, 0.001, 0.2 })
                        foreach (var c in new double?[] { null, 1e-6, 2e-4 })
                        {
                            var m = new SeriesImpedance(100, f, r, l, c);
                            var w = 2 * System.Math.PI * f;
                            var z = new Complex(r, w * l) + (c == null ? Complex.Zero : 1 / new Complex(0, w * c.Value));
                            var i = 100 / z;
                            Assert.AreEqual(z.Magnitude, m.Impedance, 1e-9 * z.Magnitude);
                            Assert.AreEqual(-i.Phase, m.Phase, 1e-9);
                            Assert.AreEqual(i.Magnitude, m.Current, 1e-9 * i.Magnitude);
                            var s = 100 * Complex.Conjugate(i);
                            Assert.AreEqual(s.Real, m.Active, 1e-9 * s.Magnitude);
                            Assert.AreEqual(s.Imaginary, m.Reactive, 1e-9 * s.Magnitude);
                            Assert.AreEqual(m.Apparent, System.Math.Sqrt(m.Active * m.Active + m.Reactive * m.Reactive), 1e-9 * m.Apparent);
                            var x = m.InductorVoltage - m.CapacitorVoltage;
                            Assert.AreEqual(100, System.Math.Sqrt(m.ResistorVoltage * m.ResistorVoltage + x * x), 1e-9);
                        }
        }

        [Test]
        public void 交流_平均電力と実効値は波形の平均と合う()
        {
            var m = new SeriesImpedance(100, 50, 30, 0.1, 100e-6);
            const int n = 1000;
            double p = 0, v = 0, i = 0;
            for (var k = 0; k < n; k++)
            {
                var t = k / (n * 50.0);
                p += m.VoltageAt(t) * m.CurrentAt(t) / n; v += m.VoltageAt(t) * m.VoltageAt(t) / n; i += m.CurrentAt(t) * m.CurrentAt(t) / n;
            }
            Assert.AreEqual(m.Active, p, 1e-9);
            Assert.AreEqual(100, System.Math.Sqrt(v), 1e-9);
            Assert.AreEqual(m.Current, System.Math.Sqrt(i), 1e-9);
        }

        [Test]
        public void 交流_共振で電流が最大になり帯域の両端で1ルート2倍()
        {
            var m = new SeriesImpedance(10, 100, 10, 0.1, 10e-6);
            Assert.AreEqual(159.155, m.Resonance.Value, 1e-3);
            Assert.AreEqual(10, m.Quality.Value, 1e-9);
            var top = m.At(m.Resonance.Value);
            Assert.AreEqual(1, top.Current, 1e-9);
            Assert.AreEqual(0, top.Phase, 1e-9);
            Assert.AreEqual(100, top.InductorVoltage, 1e-6, "コイルの電圧は電源の Q 倍");
            foreach (var k in new[] { 0.5, 0.99, 1.01, 2 }) Assert.Less(m.At(k * m.Resonance.Value).Current, 1);
            double b = m.Bandwidth.Value / 2, f0 = m.Resonance.Value, center = System.Math.Sqrt(f0 * f0 + b * b);
            foreach (var f in new[] { center - b, center + b }) Assert.AreEqual(1 / System.Math.Sqrt(2), m.At(f).Current, 1e-9);
            Assert.IsNull(new SeriesImpedance(1, 1, 1, 1).Resonance);
        }

        [Test]
        public void フィルタ_複素数の分圧と合いカットオフと傾きが正しい()
        {
            foreach (var high in new[] { false, true })
            {
                var m = new RcFilter(high, 1600, 100e-9);
                Assert.AreEqual(994.718, m.Cutoff, 1e-3);
                foreach (var f in new[] { 1.0, 30, 994.7, 5000, 1e6 })
                {
                    var zc = 1 / new Complex(0, 2 * System.Math.PI * f * 100e-9);
                    var h = (high ? 1600 : zc) / (1600 + zc);
                    Assert.AreEqual(h.Magnitude, m.Gain(f), 1e-9 * h.Magnitude);
                    Assert.AreEqual(h.Phase, m.Phase(f), 1e-9);
                    Assert.LessOrEqual(System.Math.Abs(m.Asymptote(f) - m.Decibels(f)), 3.0103 + 1e-4);
                }
                Assert.AreEqual(-3.0103, m.Decibels(m.Cutoff), 1e-4);
                Assert.AreEqual(high ? 45 : -45, m.Phase(m.Cutoff) * 180 / System.Math.PI, 1e-9);
                var far = high ? 1e-3 : 1e3;
                Assert.AreEqual(-20, m.Decibels(m.Cutoff * far * (high ? 0.1 : 10)) - m.Decibels(m.Cutoff * far), 1e-3, "1 桁で 20 dB");
            }
        }

        [Test]
        public void 使えない値は例外になる()
        {
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new TwoSourceNetwork(1, 0, 1, 1, 1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new FirstOrderTransient(TransientKind.Charge, 1, 0, 1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new FirstOrderTransient(TransientKind.Charge, 1, 1, 1).Current(-1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new SeriesImpedance(1, 0, 1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => new RcFilter(false, 1, 1).Gain(0));
        }
    }
}
