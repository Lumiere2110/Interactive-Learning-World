using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Math.Numbers
{
    /// <summary>互除法の 1 段：A = Quotient × B + Remainder。</summary>
    public readonly struct DivisionStep
    {
        public DivisionStep(int a, int b) { A = a; B = b; Quotient = a / b; Remainder = a % b; }
        public int A { get; }
        public int B { get; }
        public int Quotient { get; }
        public int Remainder { get; }
    }

    /// <summary>繰り返し二乗法の 1 段：a の 2^Bit 乗の余り Square と、指数のその桁を使うか、使ったあとの積。</summary>
    public readonly struct SquareStep
    {
        public SquareStep(int bit, int square, bool used, int product) { Bit = bit; Square = square; Used = used; Product = product; }
        public int Bit { get; }
        public int Square { get; }
        public bool Used { get; }
        public int Product { get; }
    }

    /// <summary>初等整数論の計算（余りは 0 以上 m 未満にそろえる）。</summary>
    public static class Integers
    {
        private static void RequireModulus(int m)
        {
            if (m < 1) throw new ArgumentOutOfRangeException(nameof(m), m, "法は 1 以上。");
        }

        /// <summary>a を m で割った余り（a が負でも 0 以上 m 未満）。</summary>
        public static int Mod(long a, int m)
        {
            RequireModulus(m);
            var r = (int)(a % m);
            return r < 0 ? r + m : r;
        }

        /// <summary>a = q m + r（0 ≤ r ＜ m）の q。</summary>
        public static int Quotient(int a, int m) => (a - Mod(a, m)) / m;

        /// <summary>互除法の途中（大きさ |a|, |b| で行う。b = 0 なら 0 段）。</summary>
        public static IReadOnlyList<DivisionStep> Euclid(int a, int b)
        {
            a = System.Math.Abs(a); b = System.Math.Abs(b);
            if (a == 0 && b == 0) throw new ArgumentException("0 と 0 の最大公約数は決まらない。");
            var list = new List<DivisionStep>();
            while (b != 0)
            {
                var s = new DivisionStep(a, b);
                list.Add(s);
                a = b; b = s.Remainder;
            }
            return list;
        }

        public static int Gcd(int a, int b)
        {
            var steps = Euclid(a, b);
            return steps.Count == 0 ? System.Math.Abs(a) : steps[steps.Count - 1].B;
        }

        /// <summary>拡張互除法：a x + b y = gcd(a, b) となる x, y。</summary>
        public static (int gcd, int x, int y) Extended(int a, int b)
        {
            int r0 = System.Math.Abs(a), r1 = System.Math.Abs(b), x0 = 1, x1 = 0, y0 = 0, y1 = 1;
            if (r0 == 0 && r1 == 0) throw new ArgumentException("0 と 0 の最大公約数は決まらない。");
            while (r1 != 0)
            {
                var q = r0 / r1;
                (r0, r1) = (r1, r0 - q * r1);
                (x0, x1) = (x1, x0 - q * x1);
                (y0, y1) = (y1, y0 - q * y1);
            }
            return (r0, a < 0 ? -x0 : x0, b < 0 ? -y0 : y0);
        }

        /// <summary>m を法とする a の逆元（a x ≡ 1）。無ければ null。</summary>
        public static int? Inverse(int a, int m)
        {
            RequireModulus(m);
            var (g, x, _) = Extended(Mod(a, m), m);
            return g == 1 ? Mod(x, m) : (int?)null;
        }

        /// <summary>a x ≡ b (mod m) の解を、0 以上 m 未満で全部（無ければ空）。解の数は、あれば gcd(a, m) 個。</summary>
        public static IReadOnlyList<int> SolveLinear(int a, int b, int m)
        {
            RequireModulus(m);
            int am = Mod(a, m), bm = Mod(b, m);
            var (g, x, _) = Extended(am, m);
            if (bm % g != 0) return new int[0];
            var step = m / g;
            var first = Mod((long)x * (bm / g), step);
            return Enumerable.Range(0, g).Select(i => first + i * step).ToList();
        }

        /// <summary>オイラーの関数 φ(m)：1〜m のうち m と互いに素な数の個数。</summary>
        public static int Totient(int m)
        {
            RequireModulus(m);
            return Enumerable.Range(1, m).Count(k => Gcd(k, m) == 1);
        }

        /// <summary>繰り返し二乗法で a^e mod m を求める途中（e の 2 進数の桁を下から）。e = 0 なら空。</summary>
        public static IReadOnlyList<SquareStep> PowerSteps(int a, int e, int m)
        {
            RequireModulus(m);
            if (e < 0) throw new ArgumentOutOfRangeException(nameof(e));
            var list = new List<SquareStep>();
            long square = Mod(a, m), product = Mod(1, m);
            for (var bit = 0; e >> bit > 0; bit++)
            {
                if (bit > 0) square = square * square % m;
                var used = (e >> bit & 1) == 1;
                if (used) product = product * square % m;
                list.Add(new SquareStep(bit, (int)square, used, (int)product));
            }
            return list;
        }

        public static int Power(int a, int e, int m)
        {
            var s = PowerSteps(a, e, m);
            return s.Count == 0 ? Mod(1, m) : s[s.Count - 1].Product;
        }

        /// <summary>a^0, a^1, a^2, … の余り（はじめから count 個）。</summary>
        public static IReadOnlyList<int> Powers(int a, int m, int count)
        {
            var list = new List<int>();
            long p = Mod(1, m);
            for (var i = 0; i < count; i++) { list.Add((int)p); p = p * Mod(a, m) % m; }
            return list;
        }
    }
}
