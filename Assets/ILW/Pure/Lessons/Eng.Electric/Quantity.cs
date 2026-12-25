using System.Globalization;
using ILW.Models.Eng.Circuits;
using ILW.Models.Physics.Display;

namespace ILW.Lessons.Eng.Electric
{
    /// <summary>電気・電子の教材での、量の書き方（丸めるのは表示の直前だけ）。</summary>
    public static class Quantity
    {
        /// <summary>有効数字 3 桁と SI 接頭語（6.32 V、12.5 mA）。計算の誤差の大きさしか無い値は 0 と書く。</summary>
        public static string Si(double x, string unit, int sig = 3) => SiFormat.Format(System.Math.Abs(x) < 1e-12 ? 0 : x, unit, sig).Replace('-', '−');

        /// <summary>分数の値。小数第 3 位までで割り切れればそのまま、割り切れなければ「約」を付ける。</summary>
        public static string Of(Rational x, string unit)
        {
            if ((x * 1000).IsInteger) return x.ToDecimalString(3).Replace('-', '−') + " " + unit;
            return "約 " + (x.Abs() < new Rational(1, 10) ? Si(x.ToDouble(), unit) : x.ToDecimalString(3).Replace('-', '−') + " " + unit);
        }

        public static string Plain(double x, string format = "0.###") => x.ToString(format, CultureInfo.InvariantCulture).Replace('-', '−');
        public static string Percent(double x) => Plain(x * 100, "0.0") + "%";

        /// <summary>角度（度）。0 に丸まる値に負の記号を付けない。</summary>
        public static string Degrees(double radians)
        {
            var s = Plain(radians * 180 / System.Math.PI, "0.0");
            return (s == "−0.0" ? "0.0" : s) + "°";
        }

        /// <summary>グラフの軸の単位（最大の値が 1 以上 1000 未満になる接頭語と、掛ける数）。</summary>
        public static (double scale, string unit) Axis(double max, string unit)
        {
            foreach (var (limit, scale, prefix) in new[] { (1.0, 1.0, ""), (1e-3, 1e3, "m"), (1e-6, 1e6, "μ") })
                if (System.Math.Abs(max) >= limit) return (scale, prefix + unit);
            return (1e9, "n" + unit);
        }
    }
}
