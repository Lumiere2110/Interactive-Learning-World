using System;
using System.Collections.Generic;

namespace ILW.Models.Math.Sets
{
    /// <summary>
    /// 同値関係の分析結果。
    /// 同値関係（反射律・対称律・推移律をすべて満たす）なら同値類を持ち、
    /// そうでなければ満たしていない性質の判定結果（反例付き）を持つ。
    /// </summary>
    public sealed class EquivalenceResult
    {
        internal EquivalenceResult(IReadOnlyList<FiniteSet> classes, IReadOnlyList<PropertyCheck> failed)
        {
            Classes = classes;
            FailedProperties = failed;
        }

        public bool IsEquivalence => FailedProperties.Count == 0;

        /// <summary>
        /// 同値類 [a] = {x | aRx} の一覧（各類の最小要素の昇順）。同値関係でなければ空。
        /// 同値類どうしは交わらず、すべて合わせると A になる（A の分割）。
        /// </summary>
        public IReadOnlyList<FiniteSet> Classes { get; }

        /// <summary>満たしていない性質（反射・対称・推移のうち）。同値関係なら空。</summary>
        public IReadOnlyList<PropertyCheck> FailedProperties { get; }
    }

    public static class EquivalenceAnalysis
    {
        private static readonly RelationProperty[] Required =
            { RelationProperty.Reflexive, RelationProperty.Symmetric, RelationProperty.Transitive };

        public static EquivalenceResult Analyze(BinaryRelation r)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            var failed = new List<PropertyCheck>();
            foreach (var p in Required)
            {
                var c = RelationProperties.Check(r, p);
                if (!c.Holds) failed.Add(c);
            }
            if (failed.Count > 0)
                return new EquivalenceResult(new FiniteSet[0], failed.AsReadOnly());

            var classes = new List<FiniteSet>();
            ulong covered = 0;
            for (var a = 0; a < r.Size; a++)
            {
                if (Bits.Has(covered, a)) continue;
                var cls = r.Successors(a); // [a] = {x | aRx}
                classes.Add(cls);
                foreach (var x in cls.Elements) covered |= Bits.Bit(x);
            }
            return new EquivalenceResult(classes.AsReadOnly(), new PropertyCheck[0]);
        }

        /// <summary>
        /// 分割（互いに交わらず、合わせると A になる空でない集合の族）から同値関係を作る：
        /// 同じブロックに入る要素どうしを関係させる。分割になっていなければ例外。
        /// </summary>
        public static BinaryRelation FromPartition(Universe carrier, IEnumerable<FiniteSet> blocks)
        {
            if (carrier == null) throw new ArgumentNullException(nameof(carrier));
            if (blocks == null) throw new ArgumentNullException(nameof(blocks));
            var blockOf = new int[carrier.Size];
            for (var i = 0; i < blockOf.Length; i++) blockOf[i] = -1;
            var index = 0;
            foreach (var b in blocks)
            {
                if (b == null) throw new ArgumentException("ブロックに null がある。", nameof(blocks));
                carrier.RequireSame(b.Universe, nameof(blocks));
                if (b.IsEmpty) throw new ArgumentException("分割のブロックは空であってはならない。", nameof(blocks));
                foreach (var e in b.Elements)
                {
                    if (blockOf[e] >= 0)
                        throw new ArgumentException("要素 " + carrier.LabelOf(e) + " が2つのブロックに入っている（分割は互いに交わらない）。", nameof(blocks));
                    blockOf[e] = index;
                }
                index++;
            }
            for (var e = 0; e < blockOf.Length; e++)
                if (blockOf[e] < 0)
                    throw new ArgumentException("要素 " + carrier.LabelOf(e) + " がどのブロックにも入っていない（分割は A 全体を覆う）。", nameof(blocks));
            return BinaryRelation.FromPredicate(carrier, (a, b) => blockOf[a] == blockOf[b]);
        }
    }
}
