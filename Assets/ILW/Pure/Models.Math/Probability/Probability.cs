using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Models.Math.Counting;
using ILW.Models.Math.Numbers;

namespace ILW.Models.Math.Probability
{
    /// <summary>
    /// 2 つの事象の同時確率の表（面積図の 4 つの長方形）。
    /// 起きない事象を条件にした確率は決まらないので null。
    /// </summary>
    public sealed class JointTable
    {
        public JointTable(Ratio both, Ratio onlyA, Ratio onlyB, Ratio neither)
        {
            foreach (var x in new[] { both, onlyA, onlyB, neither }) if (x < Ratio.Zero) throw new ArgumentException("確率は 0 以上。");
            if (both + onlyA + onlyB + neither != Ratio.One) throw new ArgumentException("確率の合計は 1。");
            Both = both; OnlyA = onlyA; OnlyB = onlyB; Neither = neither;
        }

        /// <summary>全体 total 個のうち、両方・A だけ・B だけの個数から作る。</summary>
        public static JointTable OfCounts(int both, int onlyA, int onlyB, int neither)
        {
            var total = both + onlyA + onlyB + neither;
            if (total < 1) throw new ArgumentException("全体は 1 個以上。");
            return new JointTable(new Ratio(both, total), new Ratio(onlyA, total), new Ratio(onlyB, total), new Ratio(neither, total));
        }

        /// <summary>P(A)・P(B | A)・P(B | A でない) から作る。</summary>
        public static JointTable OfConditional(Ratio a, Ratio bGivenA, Ratio bGivenNotA)
        {
            foreach (var x in new[] { a, bGivenA, bGivenNotA }) if (x < Ratio.Zero || x > Ratio.One) throw new ArgumentOutOfRangeException(nameof(a), "確率は 0 以上 1 以下。");
            var notA = Ratio.One - a;
            return new JointTable(a * bGivenA, a * (Ratio.One - bGivenA), notA * bGivenNotA, notA * (Ratio.One - bGivenNotA));
        }

        public Ratio Both { get; }
        public Ratio OnlyA { get; }
        public Ratio OnlyB { get; }
        public Ratio Neither { get; }
        public Ratio A => Both + OnlyA;
        public Ratio B => Both + OnlyB;
        public Ratio Either => Both + OnlyA + OnlyB;
        public Ratio? AGivenB => Divide(Both, B);
        public Ratio? BGivenA => Divide(Both, A);
        public Ratio? AGivenNotB => Divide(OnlyA, Ratio.One - B);
        public Ratio? BGivenNotA => Divide(OnlyB, Ratio.One - A);

        /// <summary>独立：P(A ∩ B) = P(A) P(B)。</summary>
        public bool Independent => Both == A * B;

        /// <summary>排反：同時に起きない。</summary>
        public bool Exclusive => Both.IsZero;

        private static Ratio? Divide(Ratio top, Ratio bottom) => bottom.IsZero ? (Ratio?)null : top / bottom;
    }

    /// <summary>検査とベイズの定理。感度＝陽性のものを陽性と出す割合、特異度＝陰性のものを陰性と出す割合。</summary>
    public sealed class BayesTest
    {
        public BayesTest(Ratio prior, Ratio sensitivity, Ratio specificity)
        {
            Prior = prior; Sensitivity = sensitivity; Specificity = specificity;
            Table = JointTable.OfConditional(prior, sensitivity, Ratio.One - specificity);
        }

        public Ratio Prior { get; }
        public Ratio Sensitivity { get; }
        public Ratio Specificity { get; }

        /// <summary>A＝当てはまる、B＝検査が陽性。</summary>
        public JointTable Table { get; }

        /// <summary>陽性と出たとき、本当に当てはまる確率。</summary>
        public Ratio? AfterPositive => Table.AGivenB;

        /// <summary>陰性と出たのに、本当は当てはまる確率。</summary>
        public Ratio? AfterNegative => Table.AGivenNotB;

        /// <summary>
        /// 同じ検査を続けたときの確率の移り変わり（先頭は事前確率）。
        /// 当てはまるかどうかが決まっていれば各回の結果は独立、という条件での値。起きない結果が来たらそこで終わる。
        /// </summary>
        public IReadOnlyList<Ratio> Update(IEnumerable<bool> positives)
        {
            var list = new List<Ratio> { Prior };
            foreach (var positive in positives)
            {
                var t = new BayesTest(list[list.Count - 1], Sensitivity, Specificity);
                var next = positive ? t.AfterPositive : t.AfterNegative;
                if (next == null) break;
                list.Add(next.Value);
            }
            return list;
        }
    }

    /// <summary>整数の値をとる確率分布。</summary>
    public sealed class Distribution
    {
        private readonly SortedDictionary<int, Ratio> p = new SortedDictionary<int, Ratio>();

        public Distribution(IEnumerable<KeyValuePair<int, Ratio>> values)
        {
            foreach (var v in values)
            {
                if (v.Value < Ratio.Zero) throw new ArgumentException("確率は 0 以上。");
                p[v.Key] = Of(v.Key) + v.Value;
            }
            if (p.Values.Aggregate(Ratio.Zero, (a, b) => a + b) != Ratio.One) throw new ArgumentException("確率の合計は 1。");
        }

        public IEnumerable<int> Values => p.Keys;
        public Ratio Of(int value) => p.TryGetValue(value, out var x) ? x : Ratio.Zero;
        public Ratio Mean => p.Aggregate(Ratio.Zero, (a, v) => a + v.Key * v.Value);

        /// <summary>分散（平均からの差の 2 乗の平均。定義どおりに計算する）。</summary>
        public Ratio Variance
        {
            get { var m = Mean; return p.Aggregate(Ratio.Zero, (a, v) => a + (v.Key - m).Pow(2) * v.Value); }
        }

        public Ratio Between(int from, int to) => p.Where(v => v.Key >= from && v.Key <= to).Aggregate(Ratio.Zero, (a, v) => a + v.Value);

        /// <summary>独立な 2 つの値の和の分布。</summary>
        public Distribution Plus(Distribution other) =>
            new Distribution(from a in p from b in other.p select new KeyValuePair<int, Ratio>(a.Key + b.Key, a.Value * b.Value));

        /// <summary>1〜faces が同じ確率で出るさいころ。</summary>
        public static Distribution Die(int faces)
        {
            if (faces < 1) throw new ArgumentOutOfRangeException(nameof(faces));
            return new Distribution(Enumerable.Range(1, faces).Select(x => new KeyValuePair<int, Ratio>(x, new Ratio(1, faces))));
        }

        /// <summary>二項分布：成功確率 success の独立な試行を n 回したときの成功の回数。P(k) = C(n, k) p^k (1 − p)^(n − k)。</summary>
        public static Distribution Binomial(int n, Ratio success)
        {
            if (n < 0) throw new ArgumentOutOfRangeException(nameof(n));
            if (success < Ratio.Zero || success > Ratio.One) throw new ArgumentOutOfRangeException(nameof(success));
            return new Distribution(Enumerable.Range(0, n + 1).Select(k => new KeyValuePair<int, Ratio>(k,
                new Ratio(Combinatorics.Combinations(n, k), 1) * success.Pow(k) * (Ratio.One - success).Pow(n - k))));
        }
    }
}
