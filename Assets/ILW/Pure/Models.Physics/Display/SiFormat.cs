using System;
using System.Globalization;

namespace ILW.Models.Physics.Display
{
    /// <summary>
    /// 量を画面に出す書き方（設計 Q7：SI 接頭語を基本に、指数が要る所は「×10^-7」と書く）。
    /// フォントに上付きの 0・5〜9・− が無いので、指数は ^ で書く。丸めは表示の直前だけ（計算には使わない）。
    /// </summary>
    public static class SiFormat
    {
        private static readonly string[] Prefixes = { "f", "p", "n", "μ", "m", "", "k", "M", "G" };
        private const int LowestExponent = -15;

        /// <summary>
        /// SI 接頭語つきで、有効数字 sig 桁。仮数は 1 以上 1000 未満（例：8.99e-7 N → "899 nN"、2.157e-5 N → "21.6 μN"）。
        /// 0 は "0 N"。接頭語の範囲（f〜G）を超えるときは指数で書く。
        /// </summary>
        public static string Format(double value, string unit, int sig = 3)
        {
            Check(value, sig);
            if (unit == null) throw new ArgumentNullException(nameof(unit));
            if (value == 0) return "0 " + unit;
            var e3 = (int)System.Math.Floor(System.Math.Floor(System.Math.Log10(System.Math.Abs(value))) / 3.0) * 3;
            var mantissa = value / System.Math.Pow(10, e3);
            var rounded = RoundSig(mantissa, sig);
            if (System.Math.Abs(rounded) >= 1000) { e3 += 3; mantissa = value / System.Math.Pow(10, e3); rounded = RoundSig(mantissa, sig); }
            var index = (e3 - LowestExponent) / 3;
            if (index < 0 || index >= Prefixes.Length) return Scientific(value, sig) + " " + unit;
            return Digits(rounded, sig) + " " + Prefixes[index] + unit;
        }

        /// <summary>指数で書く（例：8.9875e9 → "8.99×10^9"、8.854e-12 → "8.854×10^-12"（sig = 4）、1.5 → "1.50"）。</summary>
        public static string Scientific(double value, int sig = 3)
        {
            Check(value, sig);
            if (value == 0) return Digits(0, sig);
            var e = (int)System.Math.Floor(System.Math.Log10(System.Math.Abs(value)));
            var mantissa = RoundSig(value / System.Math.Pow(10, e), sig);
            if (System.Math.Abs(mantissa) >= 10) { e += 1; mantissa = RoundSig(value / System.Math.Pow(10, e), sig); }
            var m = Digits(mantissa, sig);
            return e == 0 ? m : m + "×10^" + e.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>有効数字 sig 桁に丸める（四捨五入、0 から遠い方へ）。</summary>
        public static double RoundSig(double value, int sig)
        {
            Check(value, sig);
            if (value == 0) return 0;
            var e = (int)System.Math.Floor(System.Math.Log10(System.Math.Abs(value)));
            var scale = System.Math.Pow(10, sig - 1 - e);
            return System.Math.Round(value * scale, MidpointRounding.AwayFromZero) / scale;
        }

        /// <summary>丸めた値を、有効数字 sig 桁が見える小数で書く（1.5 を 3 桁 → "1.50"）。</summary>
        private static string Digits(double rounded, int sig)
        {
            var e = rounded == 0 ? 0 : (int)System.Math.Floor(System.Math.Log10(System.Math.Abs(rounded)) + 1e-12);
            var decimals = System.Math.Max(0, sig - 1 - e);
            return rounded.ToString("F" + decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        private static void Check(double value, int sig)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value), value, "有限の数だけ書ける。");
            if (sig < 1 || sig > 15) throw new ArgumentOutOfRangeException(nameof(sig), sig, "有効数字は 1〜15 桁。");
        }
    }

    /// <summary>
    /// 矢印の長さ（設計 Q5：対数＋数値の併記）。大きさが 10 倍になるごとに同じ長さだけ伸びる。
    /// reference の大きさで最大の長さ、reference の 10^-decades 倍以下で最小の長さ。0 は長さ 0（矢印を出さない）。
    /// 比は長さでなく、横に書く数値で読む（画面にそう書く）。
    /// </summary>
    public sealed class LogArrowScale
    {
        public LogArrowScale(double reference, double decades, double minLength, double maxLength)
        {
            if (!(reference > 0) || double.IsInfinity(reference)) throw new ArgumentOutOfRangeException(nameof(reference), reference, "基準の大きさは正の有限の数。");
            if (!(decades > 0)) throw new ArgumentOutOfRangeException(nameof(decades), decades, "桁の数は正。");
            if (!(minLength > 0) || !(maxLength > minLength)) throw new ArgumentOutOfRangeException(nameof(maxLength), maxLength, "0 < 最小 < 最大。");
            Reference = reference; Decades = decades; MinLength = minLength; MaxLength = maxLength;
        }

        public double Reference { get; }
        public double Decades { get; }
        public double MinLength { get; }
        public double MaxLength { get; }
        /// <summary>大きさが 10 倍になると伸びる長さ。</summary>
        public double LengthPerDecade => (MaxLength - MinLength) / Decades;

        public double Length(double magnitude)
        {
            if (double.IsNaN(magnitude) || magnitude < 0) throw new ArgumentOutOfRangeException(nameof(magnitude), magnitude, "大きさは 0 以上。");
            if (magnitude == 0) return 0;
            var t = (System.Math.Log10(magnitude / Reference) + Decades) / Decades;
            if (double.IsPositiveInfinity(magnitude) || t >= 1) return MaxLength;
            if (t <= 0) return MinLength;
            return MinLength + (MaxLength - MinLength) * t;
        }

        /// <summary>最小・最大の長さで切ったか（切ったら画面に「範囲外」と書く）。</summary>
        public bool Clipped(double magnitude)
        {
            if (magnitude <= 0) return false;
            var t = (System.Math.Log10(magnitude / Reference) + Decades) / Decades;
            return t > 1 || t < 0;
        }
    }
}
