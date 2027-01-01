using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core.Data;
using ILW.Models.Math.Sets;

namespace ILW.Lessons.Math.Sets
{
    public enum GuidedRelationQuestionKind { Properties, TransitiveAdditions, Partition }

    /// <summary>
    /// 教材作者が指定した候補から、未出題の入力を決定的に選ぶ。
    /// 難度の教育的同等性は別途レビューが必要。機械的には要素数・対数・評価形式と、
    /// 閉包の追加対数または同値類の分割構造を固定する。候補が尽きたら同一問題での採点は行わない。
    /// </summary>
    public sealed class GuidedRelationQuestionPool
    {
        private GuidedRelationQuestionPool(GuidedRelationQuestionKind kind, IReadOnlyList<GuidedRelationScenario> candidates)
        { Kind = kind; Candidates = candidates; }

        public GuidedRelationQuestionKind Kind { get; }
        public IReadOnlyList<GuidedRelationScenario> Candidates { get; }

        public static GuidedRelationQuestionPool Parse(JsonValue value, IReadOnlyDictionary<string, GuidedRelationScenario> scenarios)
        {
            if (scenarios == null) throw new ArgumentNullException(nameof(scenarios));
            if (value == null || value.Kind != JsonKind.Object || value.Members.Count != 2 ||
                value["generatorId"]?.Kind != JsonKind.String || value["scenarioRefs"]?.Kind != JsonKind.Array)
                throw new FormatException("関係の同等問題プールには generatorId と scenarioRefs が必要。");
            GuidedRelationQuestionKind kind;
            switch (value["generatorId"].AsString)
            {
                case "relation.properties": kind = GuidedRelationQuestionKind.Properties; break;
                case "relation.transitive-additions": kind = GuidedRelationQuestionKind.TransitiveAdditions; break;
                case "relation.partition": kind = GuidedRelationQuestionKind.Partition; break;
                default: throw new FormatException("未対応の関係問題生成器。");
            }
            var candidates = new List<GuidedRelationScenario>();
            var fingerprints = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in value["scenarioRefs"].Items)
            {
                if (item.Kind != JsonKind.String || !scenarios.TryGetValue(item.AsString, out var scenario) || scenario == null)
                    throw new FormatException("同等問題プールに未知のシナリオ参照。");
                if (!fingerprints.Add(GuidedRelationScenario.Fingerprint(scenario.Result.Relation)))
                    throw new FormatException("同等問題プールが同じ入力を含んでいる。");
                if (candidates.Any(c => !Comparable(kind, c.Result, scenario.Result)))
                    throw new FormatException("同等問題プールの機械的な難度条件が一致しない。");
                candidates.Add(scenario);
            }
            // 判定を含む最終問題は真偽が混ざることを認めるが、各種別内で別問を確保する。
            if (kind == GuidedRelationQuestionKind.Partition && candidates.Select(c => c.Result.Equivalence.IsEquivalence).Distinct().Count() == 2 &&
                candidates.GroupBy(c => c.Result.Equivalence.IsEquivalence).Any(group => group.Count() < 2))
                throw new FormatException("同値・非同値それぞれに別問題候補が必要。");
            if (candidates.Count < 2) throw new FormatException("別問題での再挑戦には2種類以上の候補が必要。");
            return new GuidedRelationQuestionPool(kind, candidates.AsReadOnly());
        }

        private static bool Comparable(GuidedRelationQuestionKind kind, BinaryRelationResult a, BinaryRelationResult b)
        {
            if (a.Set.Size != b.Set.Size || a.Relation.Count != b.Relation.Count) return false;
            switch (kind)
            {
                case GuidedRelationQuestionKind.Properties:
                    return true;
                case GuidedRelationQuestionKind.TransitiveAdditions:
                    return GuidedRelationAssessment.TransitiveAdditions(a).Count == GuidedRelationAssessment.TransitiveAdditions(b).Count;
                case GuidedRelationQuestionKind.Partition:
                    // 両者とも同一要素数・対数。まず同値判定を必ず行う問題として扱う。
                    if (a.Equivalence.IsEquivalence != b.Equivalence.IsEquivalence) return true;
                    return a.Equivalence.IsEquivalence
                        ? a.Equivalence.Classes.Select(c => c.Count).OrderBy(n => n).SequenceEqual(
                          b.Equivalence.Classes.Select(c => c.Count).OrderBy(n => n))
                        : a.Equivalence.FailedProperties.Select(p => p.Property).SequenceEqual(
                          b.Equivalence.FailedProperties.Select(p => p.Property));
                default: return false;
            }
        }

        /// <summary>同じseed・既出指紋集合なら同じ候補。全候補既出なら false。</summary>
        public bool TrySelect(int seed, IEnumerable<string> usedFingerprints, out GuidedRelationScenario scenario)
        {
            if (usedFingerprints == null) throw new ArgumentNullException(nameof(usedFingerprints));
            var used = new HashSet<string>(usedFingerprints, StringComparer.Ordinal);
            var available = Candidates.Where(c => !used.Contains(GuidedRelationScenario.Fingerprint(c.Result.Relation))).ToList();
            if (available.Count == 0) { scenario = null; return false; }
            scenario = available[(int)(unchecked((uint)seed) % (uint)available.Count)];
            return true;
        }
    }
}
