using ILW.Lessons.Physics.Electrostatics;
using ILW.Models.Physics.Electrostatics;
using NUnit.Framework;

namespace ILW.Tests.Pure.Physics
{
    /// <summary>2 階の教材原稿（Gemini が書いて検算した値、有効数字 6 桁）と、ゲームの計算が合うか。</summary>
    public class ManuscriptExampleTests
    {
        private static void Near(double expected, double actual, string what) => Assert.AreEqual(expected, actual, System.Math.Abs(expected) * 6e-6, what);

        // 直線の閉じた面は、原稿では長さ 20 cm、ゲームでは 10 cm。電気量と電束は半分、電場は同じになる
        [TestCase(ChargeShape.Shell, 6, 10, 5, 0, 0, 0)]
        [TestCase(ChargeShape.Shell, 6, 10, 20, 6e-9, 677.645, 1348.13)]
        [TestCase(ChargeShape.Ball, 8, 10, 5, 1e-9, 112.941, 3595.02)]
        [TestCase(ChargeShape.Ball, 8, 10, 20, 8e-9, 903.527, 1797.51)]
        [TestCase(ChargeShape.Line, 5, 10, 10, 1e-9 / 2, 112.941 / 2, 898.755)]
        [TestCase(ChargeShape.Plane, -4, 10, 15, -4e-11, -4.51764, -225.882)]
        [TestCase(ChargeShape.Ball, 10, 2, 2, 1e-8, 1129.41, 224689)]
        public void ガウスの法則(ChargeShape shape, int amount, int radius, int r, double charge, double flux, double field)
        {
            var g = new GaussResult(GaussLesson.Case(shape, amount, radius, r));
            Near(charge, g.Enclosed, "中の電気量");
            Near(flux, g.Flux, "電束");
            Near(field, g.Field, "電場");
        }

        [Test]
        public void コンデンサ()
        {
            void Check(ParallelPlate p, double c, double q, double v, double e, double u)
            {
                Near(c, p.Capacitance, "C"); Near(q, p.Charge, "Q"); Near(v, p.Voltage, "V"); Near(e, p.Field, "E"); Near(u, p.Energy, "U");
            }
            var first = ParallelPlate.AtVoltage(1e-2, 2e-3, 1, 10);
            Check(first, 4.42709e-11, 4.42709e-10, 10, 5000, 2.21355e-9);
            Check(ParallelPlate.WithCharge(1e-2, 4e-3, 1, first.Charge), 2.21355e-11, 4.42709e-10, 20, 5000, 4.42709e-9);
            Check(ParallelPlate.AtVoltage(5e-3, 2e-3, 2, 20), 4.42709e-11, 8.85419e-10, 20, 10000, 8.85419e-9);
            Check(ParallelPlate.AtVoltage(5e-3, 4e-3, 2, 20), 2.21355e-11, 4.42709e-10, 20, 5000, 4.42709e-9);
            Check(ParallelPlate.AtVoltage(2e-2, 1e-3, 10, 100), 1.77084e-9, 1.77084e-7, 100, 1e5, 8.85419e-6);
            double c1 = first.Capacitance, c2 = ParallelPlate.CapacitanceOf(1e-2, 2e-3, 3);
            Near(1.77084e-10, ParallelPlate.Parallel(c1, c2), "並列");
            Near(3.32032e-11, ParallelPlate.Series(c1, c2), "直列");
        }
    }
}
