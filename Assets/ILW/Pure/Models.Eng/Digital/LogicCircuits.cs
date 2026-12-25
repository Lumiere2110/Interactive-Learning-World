using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Eng.Digital
{
    /// <summary>積の項：Care の桁の変数だけを使い、その桁が Value と同じなら 1。</summary>
    public readonly struct ProductTerm : IEquatable<ProductTerm>
    {
        public ProductTerm(int care, int value) { Care = care; Value = value & care; }
        public int Care { get; }
        public int Value { get; }
        public bool Covers(int row) => (row & Care) == Value;
        public int Literals => SumOfProducts.Ones(Care);
        public bool Equals(ProductTerm o) => Care == o.Care && Value == o.Value;
        public override bool Equals(object o) => o is ProductTerm t && Equals(t);
        public override int GetHashCode() => Care * 64 + Value;
    }

    /// <summary>3 変数の真理値表から、最も簡単な積和形（項の数、次に文字の数が最小）を総当たりで求める。行の番号は A B C の 2 進数。</summary>
    public static class SumOfProducts
    {
        public const int Variables = 3, Rows = 8;
        public static int Ones(int x) { var n = 0; for (; x != 0; x &= x - 1) n++; return n; }

        /// <param name="table">行 i の値が i 桁目。</param>
        public static IReadOnlyList<ProductTerm> Minimal(int table)
        {
            if (table == 0) return new ProductTerm[0];
            var all = new List<ProductTerm>();
            for (var care = 0; care < Rows; care++)
                for (var value = 0; value < Rows; value++)
                {
                    if ((value & ~care) != 0) continue;
                    var t = new ProductTerm(care, value);
                    if (Enumerable.Range(0, Rows).All(r => !t.Covers(r) || (table >> r & 1) == 1)) all.Add(t);
                }
            // これ以上大きくできない項（主項）だけを使う
            var prime = all.Where(t => !all.Any(o => !o.Equals(t) && (o.Care & t.Care) == o.Care && (t.Value & o.Care) == o.Value)).ToList();
            List<ProductTerm> best = null;
            for (var pick = 1; pick < 1 << prime.Count; pick++)
            {
                var set = prime.Where((_, i) => (pick >> i & 1) == 1).ToList();
                if (Enumerable.Range(0, Rows).Any(r => (table >> r & 1) == 1 && !set.Any(t => t.Covers(r)))) continue;
                if (best == null || set.Count < best.Count || set.Count == best.Count && set.Sum(t => t.Literals) < best.Sum(t => t.Literals)) best = set;
            }
            return best;
        }

        /// <summary>まとめない積和形（1 の行ごとに 1 項）。</summary>
        public static IReadOnlyList<ProductTerm> Canonical(int table) => Enumerable.Range(0, Rows).Where(r => (table >> r & 1) == 1).Select(r => new ProductTerm(Rows - 1, r)).ToList();

        public static string Text(IReadOnlyList<ProductTerm> terms)
        {
            if (terms.Count == 0) return "0";
            return string.Join(" + ", terms.Select(t => t.Care == 0 ? "1" : string.Join("·", Enumerable.Range(0, Variables).Where(i => (t.Care >> (Variables - 1 - i) & 1) == 1)
                .Select(i => ((t.Value >> (Variables - 1 - i) & 1) == 1 ? "" : "¬") + "ABC"[i]))));
        }

        public static int Evaluate(IReadOnlyList<ProductTerm> terms, int row) => terms.Any(t => t.Covers(row)) ? 1 : 0;
    }

    /// <summary>全加算器を桁の数だけつないだ加算器（桁上げが下の桁から順に伝わる）。</summary>
    public sealed class RippleAdder
    {
        public RippleAdder(int bits, int a, int b, int carryIn)
        {
            Bits = bits; A = a; B = b;
            var c = new int[bits + 1];
            c[0] = carryIn;
            for (var i = 0; i < bits; i++)
            {
                int x = a >> i & 1, y = b >> i & 1;
                Sum |= (x ^ y ^ c[i]) << i;
                c[i + 1] = x & y | c[i] & (x ^ y);
            }
            Carries = c;
        }

        public int Bits { get; }
        public int A { get; }
        public int B { get; }
        public int Sum { get; }
        /// <summary>Carries[i] は i 桁目に入る桁上げ。最後が全体の桁上げ出力。</summary>
        public IReadOnlyList<int> Carries { get; }
        public int CarryOut => Carries[Bits];
        /// <summary>2 の補数のあふれ：一番上の桁に入る桁上げと、出る桁上げが違う。</summary>
        public bool Overflow => Carries[Bits] != Carries[Bits - 1];
        public static int Signed(int x, int bits) => (x >> (bits - 1) & 1) == 1 ? x - (1 << bits) : x;
        /// <summary>桁上げが続けて伝わった最大の段数（遅れの目安）。</summary>
        public int LongestCarry { get { int best = 0, run = 0; for (var i = 1; i <= Bits; i++) { run = Carries[i] == 1 ? run + 1 : 0; best = System.Math.Max(best, run); } return best; } }
    }

    /// <summary>1 ビットを覚える回路。</summary>
    public static class FlipFlops
    {
        /// <summary>SR ラッチ（NOR 2 個）の Q。S = R = 1 の間は両方の出力が 0 になる（禁止）。はじめは Q = 0。</summary>
        public static IReadOnlyList<(int q, int notQ)> SrLatch(IReadOnlyList<int> s, IReadOnlyList<int> r)
        {
            var list = new List<(int, int)>();
            var q = 0;
            for (var i = 0; i < s.Count; i++)
            {
                if (s[i] == 1 && r[i] == 1) { list.Add((0, 0)); q = -1; continue; }
                if (s[i] == 1) q = 1; else if (r[i] == 1) q = 0;
                // 禁止の直後に両方を 0 に戻すと、どちらに落ち着くか決まらない（−1 = 不定）
                list.Add((q, q < 0 ? -1 : 1 - q));
            }
            return list;
        }

        /// <summary>
        /// 立ち上がりで取りこむ D フリップフロップ。d は半周期ごとの値（偶数番目＝クロック 0 の間、奇数番目＝クロック 1 の間）。
        /// 立ち上がりの直前（クロック 0 の半周期）の値を取りこむ。返す値も半周期ごと。はじめは Q = 0。
        /// </summary>
        public static IReadOnlyList<int> D(IReadOnlyList<int> d)
        {
            var q = 0;
            var list = new List<int>();
            for (var i = 0; i < d.Count; i++) { if (i % 2 == 1) q = d[i - 1]; list.Add(q); }
            return list;
        }

        /// <summary>同じ入力の D ラッチ（クロックが 1 の間は素通し）。立ち上がりで取りこむ回路と比べるため。</summary>
        public static IReadOnlyList<int> DLatch(IReadOnlyList<int> d)
        {
            var q = 0;
            var list = new List<int>();
            for (var i = 0; i < d.Count; i++) { if (i % 2 == 1) q = d[i]; list.Add(q); }
            return list;
        }

        /// <summary>同期式 2 進カウンタ：それより下の桁がすべて 1 のとき反転する。</summary>
        public static int Count(int bits, int clocks)
        {
            var q = 0;
            for (var t = 0; t < clocks; t++)
            {
                var next = q;
                for (var i = 0; i < bits; i++) if ((q & ((1 << i) - 1)) == (1 << i) - 1) next ^= 1 << i;
                q = next;
            }
            return q;
        }
    }
}
