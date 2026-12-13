using System;
using System.Collections.Generic;

namespace ILW.Models.Math.Sets
{
    /// <summary>
    /// 半順序（反射律・反対称律・推移律をすべて満たす関係、a ≼ b と書く）の分析結果。
    /// ここでの「半順序」は反射的なもの（≤ 型）。狭義の順序（&lt; 型）は対象外。
    /// </summary>
    public sealed class PartialOrderResult
    {
        internal PartialOrderResult(IReadOnlyList<PropertyCheck> failed, BinaryRelation cover,
            FiniteSet minimal, FiniteSet maximal, int? least, int? greatest, IReadOnlyList<int> heights)
        {
            FailedProperties = failed;
            CoverRelation = cover;
            Minimal = minimal;
            Maximal = maximal;
            Least = least;
            Greatest = greatest;
            Heights = heights;
        }

        public bool IsPartialOrder => FailedProperties.Count == 0;

        /// <summary>満たしていない性質（反射・反対称・推移のうち）。半順序なら空。</summary>
        public IReadOnlyList<PropertyCheck> FailedProperties { get; }

        /// <summary>
        /// 被覆関係（ハッセ図の辺）：a ≠ b, a ≼ b で、a ≺ c ≺ b となる c が無い対 (a,b)。
        /// 半順序でなければ null。
        /// </summary>
        public BinaryRelation CoverRelation { get; }

        /// <summary>極小元：それより真に小さい元が無い元。半順序でなければ null。</summary>
        public FiniteSet Minimal { get; }
        /// <summary>極大元：それより真に大きい元が無い元。半順序でなければ null。</summary>
        public FiniteSet Maximal { get; }
        /// <summary>最小元：すべての元以下の元（あれば1つだけ）。無ければ null。</summary>
        public int? Least { get; }
        /// <summary>最大元：すべての元以上の元（あれば1つだけ）。無ければ null。</summary>
        public int? Greatest { get; }

        /// <summary>
        /// 各元の高さ：極小元から a までの最長の鎖の辺の数（極小元は 0）。
        /// ハッセ図で「下から何段目か」に当たる。半順序でなければ空。
        /// </summary>
        public IReadOnlyList<int> Heights { get; }
    }

    public static class PartialOrderAnalysis
    {
        private static readonly RelationProperty[] Required =
            { RelationProperty.Reflexive, RelationProperty.Antisymmetric, RelationProperty.Transitive };

        public static PartialOrderResult Analyze(BinaryRelation r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            var failed = new List<PropertyCheck>();
            foreach (var p in Required)
            {
                var c = RelationProperties.Check(r, p);
                if (!c.Holds) failed.Add(c);
            }
            if (failed.Count > 0)
                return new PartialOrderResult(failed.AsReadOnly(), null, null, null, null, null, new int[0]);

            var n = r.Size;
            var u = r.Carrier;

            // 真に小さい：a ≺ b ⇔ a ≼ b かつ a ≠ b
            bool Less(int a, int b) => a != b && r.Contains(a, b);

            var cover = BinaryRelation.FromPredicate(u, (a, b) =>
            {
                if (!Less(a, b)) return false;
                for (var c = 0; c < n; c++)
                    if (Less(a, c) && Less(c, b)) return false;
                return true;
            });

            var minimal = new List<int>();
            var maximal = new List<int>();
            int? least = null, greatest = null;
            for (var a = 0; a < n; a++)
            {
                bool hasLower = false, hasUpper = false, belowAll = true, aboveAll = true;
                for (var x = 0; x < n; x++)
                {
                    if (Less(x, a)) hasLower = true;
                    if (Less(a, x)) hasUpper = true;
                    if (!r.Contains(a, x)) belowAll = false;
                    if (!r.Contains(x, a)) aboveAll = false;
                }
                if (!hasLower) minimal.Add(a);
                if (!hasUpper) maximal.Add(a);
                if (belowAll) least = a;     // 反対称律より高々1つ
                if (aboveAll) greatest = a;
            }

            // 高さ：被覆関係の辺をたどる最長路。半順序は循環を持たないので、
            // 「高さが確定した元の上にある元」を繰り返し更新すれば n 回以内に収束する。
            var heights = new int[n];
            for (var round = 0; round < n; round++)
            {
                var changed = false;
                foreach (var e in cover.Pairs)
                    if (heights[e.Second] < heights[e.First] + 1)
                    {
                        heights[e.Second] = heights[e.First] + 1;
                        changed = true;
                    }
                if (!changed) break;
            }

            return new PartialOrderResult(new PropertyCheck[0], cover,
                FiniteSet.Of(u, minimal.ToArray()), FiniteSet.Of(u, maximal.ToArray()),
                least, greatest, Array.AsReadOnly(heights));
        }
    }
}
