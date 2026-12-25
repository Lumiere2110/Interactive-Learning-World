using System;
using System.Globalization;
using System.Numerics;

namespace ILW.Models.Math.Numbers
{
    /// <summary>誤差の無い分数（いつも約分し、分母は正）。確率の計算に使う。二項分布の 100^20 のような大きな分母も扱える。</summary>
    public readonly struct Ratio : IEquatable<Ratio>, IComparable<Ratio>
    {
        private readonly BigInteger bottom; // default(Ratio) を 0 として扱うため、0 のときは 1 と読む

        public Ratio(BigInteger numerator, BigInteger denominator)
        {
            if (denominator.IsZero) throw new DivideByZeroException("分母が 0。");
            var g = BigInteger.GreatestCommonDivisor(numerator, denominator);
            if (denominator.Sign < 0) g = -g;
            Numerator = numerator / g;
            bottom = denominator / g;
        }

        public BigInteger Numerator { get; }
        public BigInteger Denominator => bottom.IsZero ? BigInteger.One : bottom;
        public static Ratio Zero => new Ratio(0, 1);
        public static Ratio One => new Ratio(1, 1);
        public bool IsZero => Numerator.IsZero;

        /// <summary>百分率（整数）から作る。</summary>
        public static Ratio Percent(int percent) => new Ratio(percent, 100);

        public static implicit operator Ratio(int x) => new Ratio(x, 1);
        public static Ratio operator +(Ratio a, Ratio b) => new Ratio(a.Numerator * b.Denominator + b.Numerator * a.Denominator, a.Denominator * b.Denominator);
        public static Ratio operator -(Ratio a, Ratio b) => new Ratio(a.Numerator * b.Denominator - b.Numerator * a.Denominator, a.Denominator * b.Denominator);
        public static Ratio operator *(Ratio a, Ratio b) => new Ratio(a.Numerator * b.Numerator, a.Denominator * b.Denominator);
        public static Ratio operator /(Ratio a, Ratio b) => new Ratio(a.Numerator * b.Denominator, a.Denominator * b.Numerator);
        public static bool operator ==(Ratio a, Ratio b) => a.Equals(b);
        public static bool operator !=(Ratio a, Ratio b) => !a.Equals(b);
        public static bool operator <(Ratio a, Ratio b) => a.CompareTo(b) < 0;
        public static bool operator >(Ratio a, Ratio b) => a.CompareTo(b) > 0;

        public Ratio Pow(int n)
        {
            if (n < 0) throw new ArgumentOutOfRangeException(nameof(n));
            return new Ratio(BigInteger.Pow(Numerator, n), BigInteger.Pow(Denominator, n));
        }

        public int CompareTo(Ratio other) => (Numerator * other.Denominator).CompareTo(other.Numerator * Denominator);
        public bool Equals(Ratio other) => Numerator == other.Numerator && Denominator == other.Denominator;
        public override bool Equals(object obj) => obj is Ratio r && Equals(r);
        public override int GetHashCode() => Numerator.GetHashCode() * 397 ^ Denominator.GetHashCode();

        public double ToDouble()
        {
            // 分子と分母がどちらも double の範囲を超えても割り算できるように、先に 2^k で割る
            var n = Numerator; var d = Denominator;
            var over = System.Math.Max(BitLength(n), BitLength(d)) - 1000;
            if (over > 0) { n >>= over; d >>= over; if (d.IsZero) return n.Sign * double.PositiveInfinity; }
            return (double)n / (double)d;
        }

        private static int BitLength(BigInteger x) => BigInteger.Abs(x).ToByteArray().Length * 8;

        /// <summary>小数で digits 桁に四捨五入した文字（分数のまま丸めるので、double の誤差が入らない）。</summary>
        public string ToFixed(int digits)
        {
            if (digits < 0) throw new ArgumentOutOfRangeException(nameof(digits));
            var scale = BigInteger.Pow(10, digits);
            var twice = 2 * BigInteger.Abs(Numerator) * scale + Denominator;
            var units = twice / (2 * Denominator);
            var text = units.ToString(CultureInfo.InvariantCulture).PadLeft(digits + 1, '0');
            if (digits > 0) text = text.Substring(0, text.Length - digits) + "." + text.Substring(text.Length - digits);
            return (Numerator.Sign < 0 && !units.IsZero ? "−" : "") + text;
        }

        public override string ToString() =>
            (Numerator.Sign < 0 ? "−" : "") + BigInteger.Abs(Numerator).ToString(CultureInfo.InvariantCulture)
            + (Denominator.IsOne ? "" : "/" + Denominator.ToString(CultureInfo.InvariantCulture));
    }
}
