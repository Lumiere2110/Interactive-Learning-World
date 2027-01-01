using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Math.Sets
{
    /// <summary>半順序集合 (A, ≼) の部分集合 S について調べるもの。</summary>
    public enum OrderFeature
    {
        /// <summary>最大元：S の元で、S のすべての元以上のもの。</summary>
        Greatest,
        /// <summary>最小元：S の元で、S のすべての元以下のもの。</summary>
        Least,
        /// <summary>極大元：S の元で、それより真に大きい元が S に無いもの。</summary>
        Maximal,
        /// <summary>極小元：S の元で、それより真に小さい元が S に無いもの。</summary>
        Minimal,
        /// <summary>上界：A の元で、S のすべての元以上のもの（S に入っていなくてよい）。</summary>
        UpperBounds,
        /// <summary>下界：A の元で、S のすべての元以下のもの（S に入っていなくてよい）。</summary>
        LowerBounds,
        /// <summary>上限：上界の中の最小元。</summary>
        Supremum,
        /// <summary>下限：下界の中の最大元。</summary>
        Infimum,
    }

    /// <summary>求めるものが無い理由。</summary>
    public enum OrderAbsence
    {
        /// <summary>ある（無いわけではない）。</summary>
        None,
        /// <summary>関係が半順序でないので、そもそも定義できない。</summary>
        NotPartialOrder,
        /// <summary>S が空なので、S の中に元が無い。</summary>
        EmptySubset,
        /// <summary>候補（極大元・極小の上界など）が 2 つ以上あり、互いに比べられない。</summary>
        SeveralCandidates,
        /// <summary>上界（下界）が 1 つも無い。</summary>
        NoBound,
    }

    /// <summary>
    /// 半順序集合の部分集合 S の分析結果（不変）。元はインデックスで表す。
    /// 半順序でなければ <see cref="IsDefined"/> が false で、集合は null、元は null（<see cref="PartialOrderResult"/> と同じ約束）。
    /// </summary>
    public sealed class SubsetOrderResult
    {
        private static readonly int[] Nothing = new int[0];

        internal SubsetOrderResult(PartialOrderResult order, FiniteSet subset)
        {
            Order = order;
            Subset = subset;
            if (!order.IsPartialOrder) return;
            var r = order.Relation;
            Minimal = PartialOrderAnalysis.MinimalOf(r, subset);
            Maximal = PartialOrderAnalysis.MaximalOf(r, subset);
            Least = PartialOrderAnalysis.LeastOf(r, subset);
            Greatest = PartialOrderAnalysis.GreatestOf(r, subset);
            UpperBounds = PartialOrderAnalysis.UpperBoundsOf(r, subset);
            LowerBounds = PartialOrderAnalysis.LowerBoundsOf(r, subset);
            MinimalUpperBounds = PartialOrderAnalysis.MinimalOf(r, UpperBounds);
            MaximalLowerBounds = PartialOrderAnalysis.MaximalOf(r, LowerBounds);
            Supremum = PartialOrderAnalysis.LeastOf(r, UpperBounds);
            Infimum = PartialOrderAnalysis.GreatestOf(r, LowerBounds);
        }

        public PartialOrderResult Order { get; }
        public FiniteSet Subset { get; }
        public bool IsDefined => Order.IsPartialOrder;

        public FiniteSet Minimal { get; }
        public FiniteSet Maximal { get; }
        public int? Least { get; }
        public int? Greatest { get; }
        /// <summary>S が空なら、どの元も条件を満たす（A 全体）。</summary>
        public FiniteSet UpperBounds { get; }
        /// <summary>S が空なら、どの元も条件を満たす（A 全体）。</summary>
        public FiniteSet LowerBounds { get; }
        /// <summary>上限。S が空なら A の最小元（あれば）。</summary>
        public int? Supremum { get; }
        /// <summary>下限。S が空なら A の最大元（あれば）。</summary>
        public int? Infimum { get; }

        /// <summary>上界のうち極小のもの。2 つ以上あれば上限は無い。</summary>
        public FiniteSet MinimalUpperBounds { get; }
        /// <summary>下界のうち極大のもの。2 つ以上あれば下限は無い。</summary>
        public FiniteSet MaximalLowerBounds { get; }

        /// <summary>当てはまる元（昇順）。無ければ空。</summary>
        public IReadOnlyList<int> Of(OrderFeature feature)
        {
            if (!IsDefined) return Nothing;
            switch (feature)
            {
                case OrderFeature.Greatest: return One(Greatest);
                case OrderFeature.Least: return One(Least);
                case OrderFeature.Maximal: return Maximal.Elements;
                case OrderFeature.Minimal: return Minimal.Elements;
                case OrderFeature.UpperBounds: return UpperBounds.Elements;
                case OrderFeature.LowerBounds: return LowerBounds.Elements;
                case OrderFeature.Supremum: return One(Supremum);
                case OrderFeature.Infimum: return One(Infimum);
                default: throw new ArgumentOutOfRangeException(nameof(feature));
            }
        }

        /// <summary>無い理由。あれば <see cref="OrderAbsence.None"/>。</summary>
        public OrderAbsence WhyAbsent(OrderFeature feature)
        {
            if (!IsDefined) return OrderAbsence.NotPartialOrder;
            if (Of(feature).Count > 0) return OrderAbsence.None;
            switch (feature)
            {
                case OrderFeature.UpperBounds:
                case OrderFeature.LowerBounds: return OrderAbsence.NoBound;
                case OrderFeature.Supremum: return UpperBounds.IsEmpty ? OrderAbsence.NoBound : OrderAbsence.SeveralCandidates;
                case OrderFeature.Infimum: return LowerBounds.IsEmpty ? OrderAbsence.NoBound : OrderAbsence.SeveralCandidates;
                // 有限の半順序では、空でない S に極大元・極小元が必ずあり、最大元が無いのは極大元が 2 つ以上のときだけ
                default: return Subset.IsEmpty ? OrderAbsence.EmptySubset : OrderAbsence.SeveralCandidates;
            }
        }

        /// <summary>互いに比べられず、1 つに決まらない候補（<see cref="OrderAbsence.SeveralCandidates"/> のときだけ。ほかは空）。</summary>
        public IReadOnlyList<int> Candidates(OrderFeature feature)
        {
            if (WhyAbsent(feature) != OrderAbsence.SeveralCandidates) return Nothing;
            switch (feature)
            {
                case OrderFeature.Greatest: return Maximal.Elements;
                case OrderFeature.Least: return Minimal.Elements;
                case OrderFeature.Supremum: return MinimalUpperBounds.Elements;
                default: return MaximalLowerBounds.Elements;
            }
        }

        /// <summary>
        /// 判定の根拠になる対（関係行列で見るマス）。極大元・極小元だけは「関係が無い」ことが根拠で、
        /// それ以外は「関係がある」ことが根拠。当てはまる元が無ければ空。
        /// </summary>
        public IReadOnlyList<OrderedPair> Evidence(OrderFeature feature)
        {
            var s = Subset.Elements;
            var pairs = new List<OrderedPair>();
            foreach (var e in Of(feature))
                switch (feature)
                {
                    case OrderFeature.Greatest:
                    case OrderFeature.UpperBounds: pairs.AddRange(s.Select(x => new OrderedPair(x, e))); break;
                    case OrderFeature.Least:
                    case OrderFeature.LowerBounds: pairs.AddRange(s.Select(x => new OrderedPair(e, x))); break;
                    case OrderFeature.Maximal: pairs.AddRange(s.Where(x => x != e).Select(x => new OrderedPair(e, x))); break;
                    case OrderFeature.Minimal: pairs.AddRange(s.Where(x => x != e).Select(x => new OrderedPair(x, e))); break;
                    case OrderFeature.Supremum:
                        pairs.AddRange(s.Select(x => new OrderedPair(x, e)));
                        pairs.AddRange(UpperBounds.Elements.Select(u => new OrderedPair(e, u)));
                        break;
                    case OrderFeature.Infimum:
                        pairs.AddRange(s.Select(x => new OrderedPair(e, x)));
                        pairs.AddRange(LowerBounds.Elements.Select(l => new OrderedPair(l, e)));
                        break;
                }
            return pairs.Distinct().ToList().AsReadOnly();
        }

        private static IReadOnlyList<int> One(int? e) => e.HasValue ? new[] { e.Value } : Nothing;
    }
}
