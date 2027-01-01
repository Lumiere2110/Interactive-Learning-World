using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using ILW.Learning.Core.Data;

namespace ILW.Learning.Core.Guided
{
    /// <summary>教材固有の計算から得た候補を、安定指紋と評価形式に基づいて選ぶ。
    /// 候補の意味と同等難度の条件は教材側に委ねる。候補が尽きた場合は再出題をしない。</summary>
    public sealed class GuidedScenarioCatalog<T> where T : class
    {
        private readonly Func<T, string> fingerprint;
        private readonly Dictionary<string, (string evaluator, IReadOnlyList<T> cases)> pools;
        private GuidedScenarioCatalog(GuidedLessonDefinition definition, IDictionary<string, T> scenarios,
            Dictionary<string, (string evaluator, IReadOnlyList<T> cases)> pools, Func<T, string> fingerprint)
        {
            Definition = definition;
            Scenarios = new ReadOnlyDictionary<string, T>(scenarios);
            this.pools = pools; this.fingerprint = fingerprint;
        }
        public GuidedLessonDefinition Definition { get; }
        public IReadOnlyDictionary<string, T> Scenarios { get; }
        public IReadOnlyList<T> Candidates(string pool) => pools[pool].cases;

        public static GuidedScenarioCatalog<T> Parse(GuidedLessonDefinition definition, Func<JsonValue, T> parse,
            Func<T, string> fingerprint, IReadOnlyDictionary<string, string> formats, Func<string, T, T, bool> comparable)
        {
            if (definition == null || parse == null || fingerprint == null || formats == null || comparable == null)
                throw new ArgumentNullException("ガイドの定義・検証器が必要。");
            var scenarios = definition.Scenarios.ToDictionary(x => x.Key, x => parse(x.Value), StringComparer.Ordinal);
            var pools = new Dictionary<string, (string, IReadOnlyList<T>)>(StringComparer.Ordinal);
            foreach (var kv in definition.EquivalentPools)
            {
                var v = kv.Value;
                if (v.Kind != JsonKind.Object || v.Members.Count != 2 || v["generatorId"]?.Kind != JsonKind.String ||
                    v["scenarioRefs"]?.Kind != JsonKind.Array || !formats.ContainsKey(v["generatorId"].AsString))
                    throw new FormatException("問題プールの定義が不正：" + kv.Key);
                string evaluator = v["generatorId"].AsString;
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var list = new List<T>();
                foreach (var item in v["scenarioRefs"].Items)
                {
                    if (item.Kind != JsonKind.String || !scenarios.TryGetValue(item.AsString, out var scenario) ||
                        !seen.Add(fingerprint(scenario)) || list.Any(x => !comparable(evaluator, x, scenario)))
                        throw new FormatException("問題候補の参照・重複・難度条件が不正：" + kv.Key);
                    list.Add(scenario);
                }
                if (list.Count < 2) throw new FormatException("別問題の候補は2件以上必要：" + kv.Key);
                pools.Add(kv.Key, (evaluator, list.AsReadOnly()));
            }
            foreach (var a in definition.Assessments.Values)
            {
                if (!formats.TryGetValue(a.EvaluatorId, out var format) || a.InputFormat != format)
                    throw new FormatException("評価器と入力形式が一致しない：" + a.Id);
                if (a.Visibility == LearningAssessmentVisibility.Final &&
                    (a.SeedPolicy != "distinct-equivalent" || a.EquivalentPoolRef == null ||
                     !pools.TryGetValue(a.EquivalentPoolRef, out var pool) || pool.Item1 != a.EvaluatorId))
                    throw new FormatException("最終評価器と問題プールが一致しない：" + a.Id);
            }
            return new GuidedScenarioCatalog<T>(definition, scenarios, pools, fingerprint);
        }

        public bool TrySelect(string pool, int seed, IEnumerable<string> usedFingerprints, out T result)
        {
            if (usedFingerprints == null) throw new ArgumentNullException(nameof(usedFingerprints));
            var used = new HashSet<string>(usedFingerprints, StringComparer.Ordinal);
            var list = Candidates(pool).Where(x => !used.Contains(fingerprint(x))).ToList();
            if (list.Count == 0) { result = null; return false; }
            result = list[(int)(unchecked((uint)seed) % (uint)list.Count)];
            return true;
        }
    }
}
