using System.Collections.Generic;
using ILW.Models.Math.Sets;

namespace ILW.Lessons.Math.Sets
{
    /// <summary>
    /// 「集合と二項関係」教材の計算結果（不変）。すべて Model Engine で計算した値をそのまま持つ。
    /// 表示（S6）・解説（S7）はここから読むだけで、判定や閉包を自分で計算し直さない。
    /// </summary>
    public sealed class BinaryRelationResult
    {
        internal BinaryRelationResult(BinaryRelation relation)
        {
            Relation = relation;
            Properties = RelationProperties.CheckAll(relation);
            Equivalence = EquivalenceAnalysis.Analyze(relation);
            PartialOrder = PartialOrderAnalysis.Analyze(relation);
            ReflexiveClosure = RelationClosures.Reflexive(relation);
            SymmetricClosure = RelationClosures.Symmetric(relation);
            TransitiveSteps = RelationClosures.TransitiveSteps(relation);
            TransitiveClosure = TransitiveSteps.Count == 0 ? relation : TransitiveSteps[TransitiveSteps.Count - 1].After;
            EquivalenceClosure = RelationClosures.Equivalence(relation);
        }

        /// <summary>集合 A = {1, …, n}。</summary>
        public Universe Set => Relation.Carrier;
        public BinaryRelation Relation { get; }
        /// <summary>6つの性質（反射・非反射・対称・反対称・非対称・推移）の判定と反例。</summary>
        public IReadOnlyList<PropertyCheck> Properties { get; }
        public EquivalenceResult Equivalence { get; }
        public PartialOrderResult PartialOrder { get; }
        public BinaryRelation ReflexiveClosure { get; }
        public BinaryRelation SymmetricClosure { get; }
        public BinaryRelation TransitiveClosure { get; }
        public BinaryRelation EquivalenceClosure { get; }
        /// <summary>推移閉包の Warshall 法の各ステップ。</summary>
        public IReadOnlyList<WarshallStep> TransitiveSteps { get; }

        /// <summary>半順序とみた A の部分集合 S の、最大元・上界・上限など（画面で選んだ S で調べる）。</summary>
        public SubsetOrderResult Subset(FiniteSet subset) => PartialOrderAnalysis.AnalyzeSubset(PartialOrder, subset);
    }
}
