using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Math.Sets
{
    /// <summary>
    /// 半順序上の部分集合 S に対する上界・下界・上限(sup)・下限(inf)・最大元・最小元・極大元・極小元、
    /// および比較不能な元の組を保持する不変結果。UI 側では再計算せずこれを表示するだけにする。
    /// </summary>
    public sealed class HasseSubsetResult
    {
        internal HasseSubsetResult(
            Universe carrier,
            FiniteSet subset,
            FiniteSet upperBounds,
            FiniteSet lowerBounds,
            int? supremum,
            int? infimum,
            int? maximum,
            int? minimum,
            FiniteSet maximalInSubset,
            FiniteSet minimalInSubset,
            FiniteSet incomparableToAllInSubset,
            IReadOnlyList<OrderedPair> incomparablePairsInSubset,
            IReadOnlyList<OrderedPair> allIncomparablePairs)
        {
            Carrier = carrier;
            Subset = subset;
            UpperBounds = upperBounds;
            LowerBounds = lowerBounds;
            Supremum = supremum;
            Infimum = infimum;
            Maximum = maximum;
            Minimum = minimum;
            MaximalInSubset = maximalInSubset;
            MinimalInSubset = minimalInSubset;
            IncomparableToAllInSubset = incomparableToAllInSubset;
            IncomparablePairsInSubset = incomparablePairsInSubset;
            AllIncomparablePairs = allIncomparablePairs;
        }

        public Universe Carrier { get; }
        public FiniteSet Subset { get; }
        public FiniteSet UpperBounds { get; }
        public FiniteSet LowerBounds { get; }
        public int? Supremum { get; }
        public int? Infimum { get; }
        public int? Maximum { get; }
        public int? Minimum { get; }
        public FiniteSet MaximalInSubset { get; }
        public FiniteSet MinimalInSubset { get; }
        /// <summary>S のどの元とも比較不能な A\S の元（S が空なら空）。</summary>
        public FiniteSet IncomparableToAllInSubset { get; }
        /// <summary>S 内の比較不能なペア (a, b) (a &lt; b)。</summary>
        public IReadOnlyList<OrderedPair> IncomparablePairsInSubset { get; }
        /// <summary>集合 A 全体における比較不能なペア (a, b) (a &lt; b)。</summary>
        public IReadOnlyList<OrderedPair> AllIncomparablePairs { get; }
    }

    /// <summary>半順序（反射・反対称・推移）における部分集合 S の界・極値・比較不能性を計算する純C#解析器。</summary>
    public static class HasseSubsetAnalysis
    {
        public static HasseSubsetResult Analyze(BinaryRelation partialOrder, IEnumerable<int> subsetIndices)
        {
            if (partialOrder == null) throw new ArgumentNullException(nameof(partialOrder));
            var po = PartialOrderAnalysis.Analyze(partialOrder);
            if (!po.IsPartialOrder)
                throw new ArgumentException("半順序でなければ部分集合の上界・下界は定義できない。", nameof(partialOrder));

            var u = partialOrder.Carrier;
            var n = partialOrder.Size;
            var sel = (subsetIndices ?? Array.Empty<int>())
                .Where(i => i >= 0 && i < n)
                .Distinct()
                .OrderBy(i => i)
                .ToArray();
            var subset = FiniteSet.Of(u, sel);

            bool LessEq(int a, int b) => partialOrder.Contains(a, b);
            bool Less(int a, int b) => a != b && LessEq(a, b);
            bool Comparable(int a, int b) => LessEq(a, b) || LessEq(b, a);

            var upper = new List<int>();
            var lower = new List<int>();
            for (int x = 0; x < n; x++)
            {
                bool isUpper = true, isLower = true;
                for (int i = 0; i < sel.Length; i++)
                {
                    if (!LessEq(sel[i], x)) isUpper = false;
                    if (!LessEq(x, sel[i])) isLower = false;
                }
                if (isUpper) upper.Add(x);
                if (isLower) lower.Add(x);
            }

            // 上限 = 上界の最小元、下限 = 下界の最大元
            int? sup = FindLeast(upper, LessEq);
            int? inf = FindGreatest(lower, LessEq);

            // S 内の最大元・最小元・極大元・極小元
            int? maxInS = sel.Length == 0 ? (int?)null : FindGreatest(sel, LessEq);
            int? minInS = sel.Length == 0 ? (int?)null : FindLeast(sel, LessEq);
            var maximal = new List<int>();
            var minimal = new List<int>();
            for (int i = 0; i < sel.Length; i++)
            {
                int a = sel[i];
                bool hasGreater = false, hasSmaller = false;
                for (int j = 0; j < sel.Length; j++)
                {
                    if (Less(a, sel[j])) hasGreater = true;
                    if (Less(sel[j], a)) hasSmaller = true;
                }
                if (!hasGreater) maximal.Add(a);
                if (!hasSmaller) minimal.Add(a);
            }

            // S のどの元とも比較不能な元（S が非空のときのみ）
            var incompToS = new List<int>();
            if (sel.Length > 0)
            {
                for (int x = 0; x < n; x++)
                {
                    if (subset.Contains(x)) continue;
                    bool comparableToAny = false;
                    for (int i = 0; i < sel.Length; i++)
                        if (Comparable(x, sel[i])) { comparableToAny = true; break; }
                    if (!comparableToAny) incompToS.Add(x);
                }
            }

            var incompInS = new List<OrderedPair>();
            for (int i = 0; i < sel.Length; i++)
                for (int j = i + 1; j < sel.Length; j++)
                    if (!Comparable(sel[i], sel[j]))
                        incompInS.Add(new OrderedPair(sel[i], sel[j]));

            var allIncomp = new List<OrderedPair>();
            for (int a = 0; a < n; a++)
                for (int b = a + 1; b < n; b++)
                    if (!Comparable(a, b))
                        allIncomp.Add(new OrderedPair(a, b));

            return new HasseSubsetResult(
                u,
                subset,
                FiniteSet.Of(u, upper.ToArray()),
                FiniteSet.Of(u, lower.ToArray()),
                sup,
                inf,
                maxInS,
                minInS,
                FiniteSet.Of(u, maximal.ToArray()),
                FiniteSet.Of(u, minimal.ToArray()),
                FiniteSet.Of(u, incompToS.ToArray()),
                incompInS.AsReadOnly(),
                allIncomp.AsReadOnly());
        }

        private static int? FindLeast(IReadOnlyList<int> items, Func<int, int, bool> lessEq)
        {
            for (int i = 0; i < items.Count; i++)
            {
                int cand = items[i];
                bool ok = true;
                for (int j = 0; j < items.Count; j++)
                    if (!lessEq(cand, items[j])) { ok = false; break; }
                if (ok) return cand;
            }
            return null;
        }

        private static int? FindGreatest(IReadOnlyList<int> items, Func<int, int, bool> lessEq)
        {
            for (int i = 0; i < items.Count; i++)
            {
                int cand = items[i];
                bool ok = true;
                for (int j = 0; j < items.Count; j++)
                    if (!lessEq(items[j], cand)) { ok = false; break; }
                if (ok) return cand;
            }
            return null;
        }
    }
}
