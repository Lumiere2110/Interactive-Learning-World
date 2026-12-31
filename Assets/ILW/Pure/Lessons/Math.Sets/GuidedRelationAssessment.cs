using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Models.Math.Sets;

namespace ILW.Lessons.Math.Sets
{
    /// <summary>4性質・追加対・同値類のガイド専用採点。既存6性質演習の仕様は変更しない。</summary>
    public static class GuidedRelationAssessment
    {
        public static IReadOnlyList<RelationProperty> Properties { get; } = Array.AsReadOnly(new[]
        {
            RelationProperty.Reflexive, RelationProperty.Symmetric, RelationProperty.Antisymmetric, RelationProperty.Transitive
        });

        public static IReadOnlyList<PropertyCheck> CheckProperties(BinaryRelationResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            return result.Properties.Where(p => Properties.Contains(p.Property)).ToList().AsReadOnly();
        }

        public static bool GradeProperties(BinaryRelationResult result, IEnumerable<RelationProperty> chosen)
        {
            if (chosen == null) return false;
            var expected = CheckProperties(result).Where(p => p.Holds).Select(p => p.Property);
            return new HashSet<RelationProperty>(expected).SetEquals(chosen);
        }

        /// <summary>Warshall法が実際に追加した対だけ。新規対の推測・再計算を行わない。</summary>
        public static IReadOnlyList<OrderedPair> TransitiveAdditions(BinaryRelationResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            return result.TransitiveSteps.SelectMany(step => step.Added).OrderBy(p => p).ToList().AsReadOnly();
        }

        public static bool GradeTransitiveAdditions(BinaryRelationResult result, IEnumerable<OrderedPair> added)
        {
            if (added == null) return false;
            return new HashSet<OrderedPair>(TransitiveAdditions(result)).SetEquals(added);
        }

        /// <summary>
        /// 非同値なら類は回答させない。同値なら、重複・欠落のない分割を既存の FromPartition で検証し
        /// その関係と元の関係の一致で採点する。類・要素の順序は不問。
        /// </summary>
        public static bool GradePartition(BinaryRelationResult result, bool isEquivalence, IEnumerable<FiniteSet> groups)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (isEquivalence != result.Equivalence.IsEquivalence) return false;
            if (!isEquivalence) return groups == null || !groups.Any();
            if (groups == null) return false;
            try { return EquivalenceAnalysis.FromPartition(result.Set, groups).Equals(result.Relation); }
            catch (ArgumentException) { return false; }
        }

        public static bool GradeElementCount(BinaryRelationResult result, int count) =>
            result != null && result.Set.Size == count;

        public static bool GradeSymmetryPair(BinaryRelationResult result, IEnumerable<RelationProperty> chosen)
        {
            if (chosen == null) return false;
            var expected = CheckProperties(result).Where(p => p.Holds &&
                (p.Property == RelationProperty.Symmetric || p.Property == RelationProperty.Antisymmetric)).Select(p => p.Property);
            return new HashSet<RelationProperty>(expected).SetEquals(chosen);
        }

        public static bool GradeBoolean(BinaryRelationResult result, string evaluatorId, bool chosen)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            bool expected;
            switch (evaluatorId)
            {
                case "relation.contains-reverse": expected = result.Relation.Contains(1, 0); break;
                case "relation.reflexive": expected = Property(result, RelationProperty.Reflexive).Holds; break;
                case "relation.symmetric": expected = Property(result, RelationProperty.Symmetric).Holds; break;
                case "relation.antisymmetric": expected = Property(result, RelationProperty.Antisymmetric).Holds; break;
                case "relation.transitive": expected = Property(result, RelationProperty.Transitive).Holds; break;
                case "relation.is-equivalence": expected = result.Equivalence.IsEquivalence; break;
                default: throw new ArgumentException("未知の真偽評価器。", nameof(evaluatorId));
            }
            return expected == chosen;
        }

        /// <summary>採点結果から意図や心理を推測しない。具体的な反例は既存PropertyCheckから提示する。</summary>
        public static PropertyCheck Property(BinaryRelationResult result, RelationProperty property)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            return result.Properties.Single(p => p.Property == property);
        }
    }
}
