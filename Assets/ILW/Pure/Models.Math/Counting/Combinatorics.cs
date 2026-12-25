using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Math.Counting
{
    /// <summary>数え上げの公式と、公式を確かめるための全部の書き出し。</summary>
    public static class Combinatorics
    {
        private static void Require(int n, int r)
        {
            if (n < 0) throw new ArgumentOutOfRangeException(nameof(n));
            if (r < 0) throw new ArgumentOutOfRangeException(nameof(r));
        }

        /// <summary>順列 P(n, r)：n 個から r 個を選んで並べる（r ＞ n なら 0）。</summary>
        public static long Permutations(int n, int r)
        {
            Require(n, r);
            long p = 1;
            checked { for (var i = 0; i < r; i++) p *= System.Math.Max(0, n - i); }
            return p;
        }

        /// <summary>重複順列 n^r。</summary>
        public static long Sequences(int n, int r)
        {
            Require(n, r);
            long p = 1;
            checked { for (var i = 0; i < r; i++) p *= n; }
            return p;
        }

        /// <summary>組合せ C(n, r)（r ＞ n なら 0）。</summary>
        public static long Combinations(int n, int r)
        {
            Require(n, r);
            if (r > n) return 0;
            long c = 1;
            checked { for (var i = 1; i <= r; i++) c = c * (n - r + i) / i; }
            return c;
        }

        /// <summary>重複組合せ H(n, r) = C(n + r − 1, r)。</summary>
        public static long Multisets(int n, int r)
        {
            Require(n, r);
            return n == 0 ? (r == 0 ? 1 : 0) : Combinations(n + r - 1, r);
        }

        public static long Count(int n, int r, bool ordered, bool repeat) =>
            ordered ? (repeat ? Sequences(n, r) : Permutations(n, r)) : repeat ? Multisets(n, r) : Combinations(n, r);

        /// <summary>条件に合う選び方を全部書き出す（要素は 0 から。順番を区別しないものは小さい順に並べた 1 通りだけ）。公式は使わない。</summary>
        public static IEnumerable<int[]> Enumerate(int n, int r, bool ordered, bool repeat)
        {
            Require(n, r);
            return Extend(new int[0], n, r, ordered, repeat);
        }

        private static IEnumerable<int[]> Extend(int[] head, int n, int r, bool ordered, bool repeat)
        {
            if (head.Length == r) { yield return head; yield break; }
            // 残りの要素が足りない枝は、その先に答えが無い（打ち切らないと、0 通りの設定で何千万もの途中を調べて固まる）
            var left = repeat ? int.MaxValue : ordered || head.Length == 0 ? n - head.Length : n - 1 - head[head.Length - 1];
            if (left < r - head.Length) yield break;
            foreach (var x in Next(head, n, ordered, repeat))
                foreach (var full in Extend(head.Concat(new[] { x }).ToArray(), n, r, ordered, repeat)) yield return full;
        }

        /// <summary>head の次に選べる要素（樹形図の枝）。</summary>
        public static IEnumerable<int> Next(IReadOnlyList<int> head, int n, bool ordered, bool repeat)
        {
            for (var x = 0; x < n; x++)
            {
                if (!repeat && head.Contains(x)) continue;
                if (!ordered && head.Count > 0 && x < head[head.Count - 1]) continue;
                yield return x;
            }
        }

        /// <summary>鳩の巣原理：items 個を boxes 個の箱に入れると、どれかの箱には必ずこの数以上入る。</summary>
        public static int Pigeonhole(int items, int boxes)
        {
            if (boxes < 1) throw new ArgumentOutOfRangeException(nameof(boxes));
            return (items + boxes - 1) / boxes;
        }

        /// <summary>どれかの箱に必ず want 個以上入る、いちばん少ない個数。</summary>
        public static int PigeonholeItems(int want, int boxes) => boxes * (want - 1) + 1;
    }

    /// <summary>1〜N のうち a・b・c の倍数の個数（包除原理）。</summary>
    public sealed class MultiplesUnion
    {
        public MultiplesUnion(int max, int a, int b, int c)
        {
            if (max < 1) throw new ArgumentOutOfRangeException(nameof(max));
            if (a < 1 || b < 1 || c < 1) throw new ArgumentOutOfRangeException(nameof(a));
            Max = max; Of = new[] { a, b, c };
        }

        public int Max { get; }
        public IReadOnlyList<int> Of { get; }
        public int A => Max / Of[0];
        public int B => Max / Of[1];
        public int C => Max / Of[2];
        public int Ab => Max / Lcm(Of[0], Of[1]);
        public int Bc => Max / Lcm(Of[1], Of[2]);
        public int Ca => Max / Lcm(Of[2], Of[0]);
        public int Abc => Max / Lcm(Lcm(Of[0], Of[1]), Of[2]);
        public int Union => A + B + C - Ab - Bc - Ca + Abc;

        /// <summary>ベン図の 8 つの部分の個数を 1 つずつ数える（番号の 1・2・4 の桁が、a・b・c の倍数か）。公式は使わない。</summary>
        public IReadOnlyList<int> Regions()
        {
            var n = new int[8];
            for (var x = 1; x <= Max; x++) n[(x % Of[0] == 0 ? 1 : 0) + (x % Of[1] == 0 ? 2 : 0) + (x % Of[2] == 0 ? 4 : 0)]++;
            return n;
        }

        public static int Lcm(int a, int b) => a / Numbers.Integers.Gcd(a, b) * b;
    }
}
