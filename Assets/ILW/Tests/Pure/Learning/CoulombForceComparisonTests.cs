using ILW.Lessons.Physics.Electrostatics;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    public sealed class CoulombForceComparisonTests
    {
        private static CoulombResult R(int q1, int q2, int cm) => new CoulombSetting(q1, q2, cm).Compute();

        [TestCase(2, -3, 20, 0.25, "1/4倍")]
        [TestCase(2, -3, 30, 1.0 / 9, "1/9倍")]
        [TestCase(2, -3, 5, 4, "4倍")]
        [TestCase(4, -3, 10, 2, "2倍")]
        [TestCase(4, -6, 10, 4, "4倍")]
        [TestCase(-2, -3, 10, 1, "1倍")]
        [TestCase(0, -3, 10, 0, "0倍")]
        public void 計算結果の比を正確な選択肢で表示する(int q1, int q2, int cm, double ratio, string label)
        {
            var comparison = new CoulombForceComparison(R(2,-3,10), R(q1,q2,cm));
            Assert.AreEqual(ratio, comparison.Ratio.Value, 1e-10);
            Assert.AreEqual(label, comparison.RatioText);
        }

        [Test]
        public void 基準がゼロなら倍率を定義せず現在値は保持する()
        {
            var current = R(1,2,10);
            var c = new CoulombForceComparison(R(0,2,10), current);
            Assert.IsNull(c.Ratio);
            StringAssert.Contains("定義できません", c.RatioText);
            Assert.AreSame(current, c.Current);
            Assert.IsNull(new CoulombForceComparison(R(0,2,10), R(1,0,10)).Ratio);
        }

        [Test]
        public void 不規則な比は近似表示であることを明示する()
        {
            var c = new CoulombForceComparison(R(2,-3,10), R(5,-3,7));
            Assert.AreEqual(c.Current.Magnitude / c.Reference.Magnitude, c.Ratio.Value);
            StringAssert.StartsWith("約", c.RatioText);
        }

        [Test]
        public void 符号が変わっても大きさの倍率と力の方向は区別する()
        {
            var c = new CoulombForceComparison(R(2,-3,10), R(-2,-3,10));
            Assert.AreEqual(Interaction.Attract,c.Reference.Kind);
            Assert.AreEqual(Interaction.Repel,c.Current.Kind);
            Assert.AreEqual(1,c.Ratio.Value,1e-10);
            Assert.Greater(c.Reference.ForceOn1.X,0);
            Assert.Less(c.Current.ForceOn1.X,0);
        }
    }
}
