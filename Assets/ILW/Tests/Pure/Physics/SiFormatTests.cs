using System;
using ILW.Models.Physics.Display;
using NUnit.Framework;

namespace ILW.Tests.Pure.Physics
{
    public class SiFormatTests
    {
        [TestCase(8.9875517862e-7, "N", "899 nN")]
        [TestCase(2.1570124287e-5, "N", "21.6 μN")]
        [TestCase(9.996e-7, "N", "1.00 μN")]      // 丸めで 1000 になったら接頭語を上げる
        [TestCase(1.5, "N", "1.50 N")]
        [TestCase(12345.0, "N", "12.3 kN")]
        [TestCase(-3e-9, "C", "-3.00 nC")]
        [TestCase(0.0, "N", "0 N")]
        [TestCase(5e-3, "N", "5.00 mN")]
        [TestCase(3.6e-8, "N", "36.0 nN")]
        public void 接頭語つき有効数字3桁(double v, string unit, string expected) => Assert.AreEqual(expected, SiFormat.Format(v, unit));

        [Test]
        public void 接頭語の範囲外は指数で書く()
        {
            Assert.AreEqual("1.60×10^-19 C", SiFormat.Format(1.602176634e-19, "C"));
            Assert.AreEqual("8.99 GN", SiFormat.Format(8.9875517862e9, "N"));
            Assert.AreEqual("8.99×10^12 N", SiFormat.Format(8.9875517862e12, "N"));
        }

        [TestCase(8.9875517862e9, 3, "8.99×10^9")]
        [TestCase(8.8541878188e-12, 4, "8.854×10^-12")]
        [TestCase(9.996e9, 3, "1.00×10^10")]
        [TestCase(1.5, 3, "1.50")]
        [TestCase(-2e-9, 3, "-2.00×10^-9")]
        [TestCase(0.05, 3, "5.00×10^-2")]
        public void 指数の書き方(double v, int sig, string expected) => Assert.AreEqual(expected, SiFormat.Scientific(v, sig));

        [Test]
        public void 有効数字の丸め_四捨五入()
        {
            Assert.AreEqual(9.0e-7, SiFormat.RoundSig(8.9875517862e-7, 2), 1e-20);
            Assert.AreEqual(1.3, SiFormat.RoundSig(1.25, 2), 1e-12);
            Assert.AreEqual(-1.3, SiFormat.RoundSig(-1.25, 2), 1e-12);
        }

        [Test]
        public void 書けない値は理由をつけて拒否()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SiFormat.Format(double.NaN, "N"));
            Assert.Throws<ArgumentOutOfRangeException>(() => SiFormat.Format(double.PositiveInfinity, "N"));
            Assert.Throws<ArgumentOutOfRangeException>(() => SiFormat.Scientific(1, 0));
            Assert.Throws<ArgumentNullException>(() => SiFormat.Format(1, null));
        }
    }

    public class LogArrowScaleTests
    {
        private static readonly LogArrowScale Scale = new LogArrowScale(1e-2, 6, 0.05, 0.65);

        [Test]
        public void 十倍ごとに同じ長さだけ伸びる()
        {
            Assert.AreEqual(0.1, Scale.LengthPerDecade, 1e-12);
            for (var e = -7; e <= -3; e++)
                Assert.AreEqual(Scale.LengthPerDecade, Scale.Length(System.Math.Pow(10, e + 1)) - Scale.Length(System.Math.Pow(10, e)), 1e-9, "10^" + e);
            // 比が同じなら長さの差も同じ（2 倍はどこでも log10(2) × 1 桁分）
            Assert.AreEqual(Scale.Length(4e-6) - Scale.Length(2e-6), Scale.Length(4e-4) - Scale.Length(2e-4), 1e-9);
        }

        [Test]
        public void 大きいほど長い_端で止める_0は出さない()
        {
            var last = 0.0;
            for (var m = 1e-9; m < 1; m *= 1.7)
            {
                var l = Scale.Length(m);
                Assert.GreaterOrEqual(l, last);
                last = l;
            }
            Assert.AreEqual(0.65, Scale.Length(1e-2), 1e-12);
            Assert.AreEqual(0.65, Scale.Length(5.0), 1e-12);
            Assert.AreEqual(0.05, Scale.Length(1e-8), 1e-12);
            Assert.AreEqual(0.05, Scale.Length(1e-12), 1e-12);
            Assert.AreEqual(0.0, Scale.Length(0));
            Assert.IsTrue(Scale.Clipped(5.0));
            Assert.IsTrue(Scale.Clipped(1e-12));
            Assert.IsFalse(Scale.Clipped(1e-5));
            Assert.IsFalse(Scale.Clipped(0));
        }

        [Test]
        public void 実験1の力の範囲は切らずに表せる()
        {
            // 最小：1 nC・1 nC・50 cm、最大：10 nC・10 nC・1 cm
            var min = ILW.Models.Physics.Electrostatics.Electrostatics.ForceMagnitude(1e-9, 1e-9, 0.5);
            var max = ILW.Models.Physics.Electrostatics.Electrostatics.ForceMagnitude(1e-8, 1e-8, 0.01);
            var s = ILW.Lessons.Physics.Electrostatics.CoulombDisplay.ForceScale;
            Assert.IsFalse(s.Clipped(min), "最小 " + min);
            Assert.IsFalse(s.Clipped(max), "最大 " + max);
            Assert.Greater(s.Length(min), s.MinLength);
        }

        [Test]
        public void 不正な設定と負の大きさは拒否()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new LogArrowScale(0, 6, 0.1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new LogArrowScale(1, 0, 0.1, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new LogArrowScale(1, 6, 1, 0.5));
            Assert.Throws<ArgumentOutOfRangeException>(() => Scale.Length(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => Scale.Length(double.NaN));
        }
    }
}
