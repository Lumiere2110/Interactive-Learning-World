using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ILW.Algo.Core;
using ILW.Algo.Sorting;
using ILW.Lab.Content;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;

namespace ILW.Lab.Quiz
{
    /// <summary>既存のバブルソート記録、表示位置と元IDを授業・採点に提供する。並べ替えを再計算しない。</summary>
    public sealed class GuidedBubbleScenario
    {
        private GuidedBubbleScenario(string variant, int[] input, EventKind target, int occurrence)
        {
            Variant = variant; Input = Array.AsReadOnly(input);
            Trace = BubbleSort.Run(input, BubbleSort.VariantOf(variant));
            Origins = new BubbleOriginTrace(Trace);
            var positions = Enumerable.Range(1, Trace.Length).Where(k => Trace.EventAt(k).Kind == target).ToList();
            if (occurrence < 1 || occurrence > positions.Count) throw new FormatException("対象イベントが記録にない。");
            FocusPosition = positions[occurrence - 1];
            Fingerprint = variant + ":" + string.Join(",", Input.Select(x => x.ToString(CultureInfo.InvariantCulture))) +
                ":" + target + ":" + occurrence.ToString(CultureInfo.InvariantCulture);
        }
        public string Variant { get; }
        public IReadOnlyList<int> Input { get; }
        public Trace Trace { get; }
        public BubbleOriginTrace Origins { get; }
        public int FocusPosition { get; }
        public string Fingerprint { get; }
        public AlgoEvent FocusEvent => Trace.EventAt(FocusPosition);
        public ArrayState Before => Trace.StateAt(FocusPosition - 1);
        public ArrayState After => Trace.StateAt(FocusPosition);
        public bool GradeSwap(bool chosen)
        {
            if (FocusEvent.Kind != EventKind.Compare) throw new InvalidOperationException("比較の問題ではない。");
            return chosen == (Trace.EventAt(FocusPosition + 1)?.Kind == EventKind.Swap);
        }
        public bool GradeState(IEnumerable<int> values) => values != null && After.Values.SequenceEqual(values);
        public bool GradeFixedIndex(int index) => FocusEvent.Kind == EventKind.Fix && index == FocusEvent.A;
        public bool GradeCounts(int comparisons, int swaps) => comparisons == Trace.Totals.Comparisons && swaps == Trace.Totals.Swaps;
        public bool GradeOrders(IEnumerable<int> origins) => origins != null && Origins.OriginsAt(Trace.Length).SequenceEqual(origins);
        public static GuidedBubbleScenario ForExperiment(string variant,IEnumerable<int> input,int minSize,int maxSize)
        {
            if(variant!="basic"&&variant!="early")throw new ArgumentException("未知の変種。");
            var items=input?.ToArray()??throw new ArgumentNullException(nameof(input));
            if(items.Length<minSize||items.Length>maxSize)throw new ArgumentException("配列長が範囲外。");
            return new GuidedBubbleScenario(variant,items,EventKind.Done,1);
        }
        public Counters CompareVariant(string variant)
        {
            if(variant!="basic"&&variant!="early")throw new ArgumentException("未知の変種。");
            return BubbleSort.Run(Input,BubbleSort.VariantOf(variant)).Totals;
        }
        public static GuidedBubbleScenario Parse(JsonValue v, int minSize, int maxSize)
        {
            if (v == null || v.Kind != JsonKind.Object || v.Members.Count != 5 || v["adapter"]?.Kind != JsonKind.String ||
                v["adapter"].AsString != "bubble" || v["variant"]?.Kind != JsonKind.String || v["input"]?.Kind != JsonKind.Array ||
                v["eventKind"]?.Kind != JsonKind.String || v["occurrence"]?.Kind != JsonKind.Number)
                throw new FormatException("バブルソートのシナリオが不正。");
            string variant = v["variant"].AsString;
            if (variant != "basic" && variant != "early") throw new FormatException("未知の変種。");
            var input = v["input"].Items.Select(Integer).ToArray();
            if (input.Length < minSize || input.Length > maxSize) throw new FormatException("配列長が教材範囲外。");
            if (!Enum.TryParse<EventKind>(v["eventKind"].AsString, false, out var target) || target.ToString() != v["eventKind"].AsString ||
                !(new[] { EventKind.Compare, EventKind.Swap, EventKind.Fix, EventKind.CheckSwapped, EventKind.Done }).Contains(target))
                throw new FormatException("対象イベントが不正。");
            return new GuidedBubbleScenario(variant, input, target, Integer(v["occurrence"]));
        }
        private static int Integer(JsonValue value)
        {
            if (value.Kind != JsonKind.Number || value.AsNumber != System.Math.Truncate(value.AsNumber) ||
                value.AsNumber < int.MinValue || value.AsNumber > int.MaxValue) throw new FormatException("整数が必要。");
            return (int)value.AsNumber;
        }
    }

    public static class GuidedBubbleContent
    {
        private static readonly IReadOnlyDictionary<string, string> Formats = new Dictionary<string, string>
        { ["bubble.next"]="boolean", ["bubble.state"]="integer-sequence", ["bubble.fixed-index"]="integer",
          ["bubble.counts"]="integer-pair", ["bubble.origin-order"]="origin-sequence" };

        public static GuidedScenarioCatalog<GuidedBubbleScenario> Parse(AlgorithmContent content)
        {
            if (content == null || content.Id != BubbleSort.Id || content.GuidedLearning == null)
                throw new ArgumentException("バブルソートのガイド教材が必要。");
            var result = GuidedScenarioCatalog<GuidedBubbleScenario>.Parse(content.GuidedLearning,
                v => GuidedBubbleScenario.Parse(v, content.MinSize, content.MaxSize), s => s.Fingerprint, Formats, Comparable);
            foreach (var step in result.Definition.Steps)
            {
                var scenario = result.Scenarios[step.ScenarioRef];
                foreach (var phase in step.Phases)
                {
                    if ((phase.WaitFor & LearningCondition.AcceptedOperation) != 0 &&
                        (phase.Operation == null || phase.Operation["type"]?.Kind != JsonKind.String ||
                         phase.Operation["type"].AsString != "advance-to-target"))
                        throw new FormatException("既存記録を対象イベントまで進める操作が必要。");
                    if (phase.AssessmentRef == null) continue;
                    var a = result.Definition.Assessments[phase.AssessmentRef];
                    foreach (var candidate in a.EquivalentPoolRef == null ?
                        new[] { a.ScenarioRef == null ? scenario : result.Scenarios[a.ScenarioRef] }.AsEnumerable() :
                        result.Candidates(a.EquivalentPoolRef))
                        if (!ValidEvaluator(a.EvaluatorId, candidate)) throw new FormatException("評価と対象イベントが一致しない：" + a.Id);
                }
            }
            return result;
        }

        private static bool ValidEvaluator(string id, GuidedBubbleScenario s) =>
            id == "bubble.next" ? s.FocusEvent.Kind == EventKind.Compare :
            id == "bubble.fixed-index" ? s.FocusEvent.Kind == EventKind.Fix : true;
        private static bool Comparable(string evaluator, GuidedBubbleScenario a, GuidedBubbleScenario b) =>
            a.Variant == b.Variant && a.Input.Count == b.Input.Count && a.FocusEvent.Kind == b.FocusEvent.Kind &&
            a.Input.Distinct().Count() == b.Input.Distinct().Count() &&
            a.Input.SequenceEqual(a.Trace.Final.Values) == b.Input.SequenceEqual(b.Trace.Final.Values) &&
            ValidEvaluator(evaluator, a) && ValidEvaluator(evaluator, b);
    }
}
