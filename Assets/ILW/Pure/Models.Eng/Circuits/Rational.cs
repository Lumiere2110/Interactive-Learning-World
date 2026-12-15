using System;
using System.Globalization;
using System.Numerics;

namespace ILW.Models.Eng.Circuits
{
    /// <summary>
    /// 分数（不変）。分子・分母は BigInteger で、いつも約分し分母を正にしておく。
    /// 回路の電流・電圧を丸め誤差なしで求め、「法則がぴったり成り立つ」ことを確かめるために使う。
    /// </summary>
    public readonly struct Rational : IEquatable<Rational>, IComparable<Rational>
    {
        private readonly BigInteger num;
        private readonly BigInteger den; // 0 は「既定値（= 0/1）」を表す

        public Rational(BigInteger numerator, BigInteger denominator)
        {
            if (denominator.IsZero) throw new DivideByZeroException("分母が 0。");
            if (denominator.Sign < 0) { numerator = -numerator; denominator = -denominator; }
            var g = BigInteger.GreatestCommonDivisor(BigInteger.Abs(numerator), denominator);
            if (!g.IsZero && !g.IsOne) { numerator /= g; denominator /= g; }
            num = numerator;
            den = denominator;
        }

        public static implicit operator Rational(int value) => new Rational(value, 1);
        public static implicit operator Rational(long value) => new Rational(value, 1);

        public BigInteger Numerator => num;
        public BigInteger Denominator => den.IsZero ? BigInteger.One : den;

        public static Rational Zero => new Rational(0, 1);
        public static Rational One => new Rational(1, 1);

        public bool IsZero => num.IsZero;
        public bool IsInteger => Denominator.IsOne;
        public int Sign => num.Sign;

        public static Rational operator +(Rational a, Rational b) => new Rational(a.Numerator * b.Denominator + b.Numerator * a.Denominator, a.Denominator * b.Denominator);
        public static Rational operator -(Rational a, Rational b) => new Rational(a.Numerator * b.Denominator - b.Numerator * a.Denominator, a.Denominator * b.Denominator);
        public static Rational operator -(Rational a) => new Rational(-a.Numerator, a.Denominator);
        public static Rational operator *(Rational a, Rational b) => new Rational(a.Numerator * b.Numerator, a.Denominator * b.Denominator);
        public static Rational operator /(Rational a, Rational b)
        {
            if (b.IsZero) throw new DivideByZeroException("0 で割った。");
            return new Rational(a.Numerator * b.Denominator, a.Denominator * b.Numerator);
        }

        public Rational Abs() => Sign < 0 ? -this : this;
        public Rational Inverse() => One / this;

        public static bool operator ==(Rational a, Rational b) => a.Equals(b);
        public static bool operator !=(Rational a, Rational b) => !a.Equals(b);
        public static bool operator <(Rational a, Rational b) => a.CompareTo(b) < 0;
        public static bool operator >(Rational a, Rational b) => a.CompareTo(b) > 0;
        public static bool operator <=(Rational a, Rational b) => a.CompareTo(b) <= 0;
        public static bool operator >=(Rational a, Rational b) => a.CompareTo(b) >= 0;

        public bool Equals(Rational other) => Numerator == other.Numerator && Denominator == other.Denominator;
        public override bool Equals(object obj) => obj is Rational r && Equals(r);
        public override int GetHashCode() => Numerator.GetHashCode() * 397 ^ Denominator.GetHashCode();
        public int CompareTo(Rational other) => (Numerator * other.Denominator).CompareTo(other.Numerator * Denominator);

        public double ToDouble() => (double)Numerator / (double)Denominator;

        /// <summary>整数ならその値。整数でなければ例外。</summary>
        public int ToInt()
        {
            if (!IsInteger) throw new InvalidOperationException(this + " は整数ではない。");
            return (int)Numerator;
        }

        /// <summary>「3」「-4/3」の形。</summary>
        public override string ToString() => IsInteger ? Numerator.ToString(CultureInfo.InvariantCulture)
            : Numerator.ToString(CultureInfo.InvariantCulture) + "/" + Denominator.ToString(CultureInfo.InvariantCulture);

        /// <summary>小数（四捨五入、末尾の 0 は消す）。表示用。</summary>
        public string ToDecimalString(int digits = 2) =>
            System.Math.Round(ToDouble(), digits, MidpointRounding.AwayFromZero).ToString("0." + new string('#', digits), CultureInfo.InvariantCulture);
    }
}
