using System;
using System.Linq;
using ILW.Plots;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>共通のグラフの計算。</summary>
    public class PlotTests
    {
        [Test]
        public void 位置は端で0と1_対数の軸では10倍ごとに等間隔()
        {
            var a = new PlotAxis("x", -2, 6);
            Assert.AreEqual(0, a.Position(-2), 1e-12);
            Assert.AreEqual(0.25, a.Position(0), 1e-12);
            Assert.AreEqual(1, a.Position(6), 1e-12);
            var l = new PlotAxis("x", 1, 1000, true);
            Assert.AreEqual(1 / 3.0, l.Position(10), 1e-12);
            Assert.AreEqual(2 / 3.0, l.Position(100), 1e-12);
            Assert.IsNaN(l.Position(0));
            Assert.IsNaN(l.Position(-1));
            Assert.IsNaN(a.Position(double.NaN));
        }

        [TestCase(0, 1)]
        [TestCase(-3.7, 12.2)]
        [TestCase(5e-13, 9e-12)]
        [TestCase(-1438.01, 0)]
        [TestCase(42, 42)]
        [TestCase(0, 0)]
        public void きりのよい軸は値を含み_目盛りは3から7個(double lo, double hi)
        {
            foreach (var zero in new[] { true, false })
            {
                var a = PlotAxis.Covering("y", new[] { lo, hi, double.NaN }, false, zero);
                Assert.LessOrEqual(a.Min, lo); Assert.GreaterOrEqual(a.Max, hi);
                Assert.That(a.Ticks().Count, Is.InRange(3, 7), a.Min + "〜" + a.Max);
                if (zero) Assert.LessOrEqual(a.Min * a.Max, 0);
            }
        }

        [Test]
        public void 対数の目盛りは10の累乗で_多いときは抜く()
        {
            CollectionAssert.AreEqual(new[] { "1", "10", "100", "1000" }, PlotAxis.Covering("y", new[] { 1.0, 900 }, true).Ticks().Select(PlotAxis.TickText));
            Assert.LessOrEqual(new PlotAxis("y", 1e-20, 1e20, true).Ticks().Count, 7);
        }

        [TestCase(0, "0")]
        [TestCase(-0.25, "-0.25")]
        [TestCase(2e-6, "2×10^-6")]
        [TestCase(-1e-9, "-10^-9")]
        [TestCase(300000, "3×10^5")]
        [TestCase(1000, "1000")]
        public void 目盛りの文字(double v, string expected) => Assert.AreEqual(expected, PlotAxis.TickText(v));

        [Test]
        public void 線は枠で切れ_値の無い点で途切れる()
        {
            var s = new PlotSeries("s", new[] { (0.0, 0.0), (1, 2), (2, double.NaN), (3, 0.5), (4, 0.5) });
            var p = new PlotData("t", new PlotAxis("x", 0, 4), new PlotAxis("y", 0, 1), new[] { s });
            var g = p.Segments(s);
            Assert.AreEqual(2, g.Count);
            Assert.AreEqual((0.0, 0.0), (g[0].x0, g[0].y0));
            Assert.AreEqual(0.125, g[0].x1, 1e-12); // y = 1 になるのは x = 0.5
            Assert.AreEqual(1, g[0].y1, 1e-12);
            Assert.AreEqual((0.75, 0.5, 1.0, 0.5), g[1]);
        }

        [Test]
        public void 不正な軸と多すぎる線は作れない()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlotAxis("x", 1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PlotAxis("x", 0, 1, true));
            var a = new PlotAxis("x", 0, 1);
            var s = new PlotSeries("s", new[] { (0.0, 0.0), (1, 1) });
            Assert.Throws<ArgumentException>(() => new PlotData("t", a, a, Enumerable.Repeat(s, 4)));
            Assert.Throws<ArgumentException>(() => new PlotData("t", a, a, new[] { s }, new[] { new PlotMarker(0, 0, "", 1) }));
        }
    }
}
