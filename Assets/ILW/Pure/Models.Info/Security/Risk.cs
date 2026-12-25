using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Info.Security
{
    /// <summary>リスク対応の 4 つの分け方。</summary>
    public enum RiskResponse { Reduce, Avoid, Transfer, Accept }

    /// <summary>1 つの資産の発生確率と影響度（どちらも 1〜5 の段階）。</summary>
    public readonly struct RiskScore
    {
        public RiskScore(int likelihood, int impact) { Likelihood = likelihood; Impact = impact; }
        public int Likelihood { get; }
        public int Impact { get; }
        public int Value => Likelihood * Impact;
        /// <summary>この教材の目安：15 以上は高い、5 以上は中くらい。</summary>
        public const int High = 15, Middle = 5;
        public int Level => Value >= High ? 2 : Value >= Middle ? 1 : 0;
    }

    /// <summary>対策：対象の資産の発生確率か影響度を、決まった値まで下げる。</summary>
    public sealed class Countermeasure
    {
        public Countermeasure(int asset, int cost, int likelihood, int impact) { Asset = asset; Cost = cost; Likelihood = likelihood; Impact = impact; }
        public int Asset { get; }
        /// <summary>費用（万円）。</summary>
        public int Cost { get; }
        /// <summary>対策後の値（0 なら変わらない）。</summary>
        public int Likelihood { get; }
        public int Impact { get; }
        public RiskScore Apply(RiskScore s) => new RiskScore(Likelihood > 0 ? System.Math.Min(s.Likelihood, Likelihood) : s.Likelihood, Impact > 0 ? System.Math.Min(s.Impact, Impact) : s.Impact);

        /// <summary>予算の中で、残るリスクの合計が一番小さくなる選び方（総当たり。同じなら費用の小さい方）。</summary>
        public static int Best(IReadOnlyList<RiskScore> before, IReadOnlyList<Countermeasure> all, int budget) =>
            Enumerable.Range(0, 1 << all.Count).Where(p => CostOf(all, p) <= budget).OrderBy(p => After(before, all, p).Sum(s => s.Value)).ThenBy(p => CostOf(all, p)).First();
        public static int CostOf(IReadOnlyList<Countermeasure> all, int pick) => all.Where((_, i) => (pick >> i & 1) == 1).Sum(c => c.Cost);
        public static IReadOnlyList<RiskScore> After(IReadOnlyList<RiskScore> before, IReadOnlyList<Countermeasure> all, int pick)
        {
            var s = before.ToArray();
            for (var i = 0; i < all.Count; i++) if ((pick >> i & 1) == 1) s[all[i].Asset] = all[i].Apply(s[all[i].Asset]);
            return s;
        }
    }

    /// <summary>年間の予想損失 ALE = 資産の価値 × 1 回で失う割合 × 1 年に起こる回数。</summary>
    public readonly struct ExpectedLoss
    {
        public ExpectedLoss(double value, double exposure, double perYear) { Value = value; Exposure = exposure; PerYear = perYear; }
        public double Value { get; }
        public double Exposure { get; }
        public double PerYear { get; }
        public double Single => Value * Exposure;
        public double Annual => Single * PerYear;
    }
}
