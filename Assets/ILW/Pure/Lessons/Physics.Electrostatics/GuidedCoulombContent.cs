using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using ILW.Learning.Core.Guided;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>2点電荷の既存SI計算と倍率比較を、固定入力の授業に提供する。</summary>
    public sealed class GuidedCoulombScenario
    {
        private GuidedCoulombScenario(CoulombSetting before, CoulombSetting after, PredictionChange? change)
        {
            Before = before.Compute(); After = after.Compute(); Change = change;
            Comparison = new CoulombForceComparison(Before, After);
            Fingerprint = Form(before) + ":" + Form(after);
        }
        private static string Form(CoulombSetting s) => string.Join(",", new[] { s.Q1, s.Q2, s.R }.Select(x => x.ToString(CultureInfo.InvariantCulture)));
        public CoulombResult Before { get; }
        public CoulombResult After { get; }
        public PredictionChange? Change { get; }
        public CoulombForceComparison Comparison { get; }
        public string Fingerprint { get; }
        public bool GradeDirection(Interaction chosen) => chosen == After.Kind;
        public bool GradeRatio(double ratio) => Comparison.Ratio.HasValue && Close(ratio, Comparison.Ratio.Value);
        // 左向き -1、右向き +1、力が0なら0。大きさの比較と向きを両方答える。
        public bool GradeReaction(int leftDirection, int rightDirection, bool equalMagnitude) =>
            leftDirection == System.Math.Sign(After.ForceOn1.X) && rightDirection == System.Math.Sign(After.ForceOn2.X) &&
            equalMagnitude == Close(System.Math.Abs(After.ForceOn1.X), System.Math.Abs(After.ForceOn2.X));
        public bool GradeSi(double q1, double q2, double r, double magnitude) =>
            Close(q1, After.Q1) && Close(q2, After.Q2) && Close(r, After.Distance) &&
            Finite(magnitude) && magnitude >= 0 && (After.Magnitude == 0 ? magnitude == 0 :
                CoulombPrediction.WithinTolerance(magnitude, After.Magnitude));

        private static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        private static bool Close(double a, double b) => Finite(a) && Finite(b) &&
            (b == 0 ? a == 0 : System.Math.Abs(a - b) <= System.Math.Abs(b) * 1e-9);

        public ParameterChangeResult Apply(LessonSession session, bool after)
        {
            if (session == null || session.Id.Value != CoulombLesson.IdText) throw new ArgumentException("クーロンの法則のセッションが必要。");
            var s = (after ? After : Before).Setting;
            return session.Restore(new Dictionary<string, ParameterValue>
            { [CoulombLesson.Q1] = ParameterValue.Integer(s.Q1), [CoulombLesson.Q2] = ParameterValue.Integer(s.Q2),
              [CoulombLesson.R] = ParameterValue.Integer(s.R) });
        }
        public static GuidedCoulombScenario ForExperiment(CoulombSetting before,CoulombSetting after)
        {
            if(!before.IsValid||!after.IsValid)throw new ArgumentException("電荷または距離が範囲外。");
            return new GuidedCoulombScenario(before,after,null);
        }
        public static GuidedCoulombScenario Parse(JsonValue v)
        {
            if (v == null || v.Kind != JsonKind.Object || v.Members.Any(kv => !new[] {"adapter","setting","change","after"}.Contains(kv.Key)) ||
                v["adapter"]?.Kind != JsonKind.String || v["adapter"].AsString != "coulomb" ||
                (v["change"] != null && v["after"] != null)) throw new FormatException("クーロンのシナリオが不正。");
            var before = Setting(v["setting"]);
            var after = before;
            PredictionChange? changed = null;
            if (v["change"] != null)
            {
                if (v["change"].Kind != JsonKind.String || !Enum.TryParse<PredictionChange>(v["change"].AsString, false, out var c) ||
                    !Enum.IsDefined(typeof(PredictionChange), c) || c.ToString() != v["change"].AsString ||
                    !CoulombPrediction.TryApply(before, c, out after)) throw new FormatException("設定の変更が範囲外。");
                changed = c;
            }
            else if (v["after"] != null) after = Setting(v["after"]);
            return new GuidedCoulombScenario(before, after, changed);
        }
        private static CoulombSetting Setting(JsonValue s)
        {
            if (s == null || s.Kind != JsonKind.Object || s.Members.Count != 3) throw new FormatException("q1・q2・rが必要。");
            int Int(string key)
            {
                var n = s[key];
                if (n == null || n.Kind != JsonKind.Number || n.AsNumber < int.MinValue || n.AsNumber > int.MaxValue ||
                    n.AsNumber != System.Math.Truncate(n.AsNumber)) throw new FormatException("整数設定が必要。");
                return (int)n.AsNumber;
            }
            var value = new CoulombSetting(Int("q1"), Int("q2"), Int("r"));
            if (!value.IsValid) throw new FormatException("電荷または距離が範囲外。");
            return value;
        }
    }

    public static class GuidedCoulombContent
    {
        private static readonly IReadOnlyDictionary<string, string> Formats = new Dictionary<string, string>
        { ["coulomb.direction"]="direction", ["coulomb.ratio"]="ratio", ["coulomb.reaction"]="force-relation", ["coulomb.si"]="si-values" };

        private static bool IsDistanceChange(PredictionChange? c) => c == PredictionChange.DistanceDouble ||
            c == PredictionChange.DistanceTriple || c == PredictionChange.DistanceHalf;

        public static GuidedScenarioCatalog<GuidedCoulombScenario> Parse(LessonDefinition lesson)
        {
            if (lesson == null || lesson.Id.Value != CoulombLesson.IdText || lesson.GuidedLearning == null)
                throw new ArgumentException("クーロンの法則のガイド教材が必要。");
            var result = GuidedScenarioCatalog<GuidedCoulombScenario>.Parse(lesson.GuidedLearning, GuidedCoulombScenario.Parse,
                s => s.Fingerprint, Formats, (eval,a,b) => eval != "coulomb.ratio" ||
                    (IsDistanceChange(a.Change) && IsDistanceChange(b.Change) && a.Comparison.Ratio.HasValue && b.Comparison.Ratio.HasValue));
            foreach (var step in result.Definition.Steps)
                foreach (var phase in step.Phases)
                {
                    if ((phase.WaitFor & LearningCondition.AcceptedOperation) != 0 &&
                        (phase.Operation == null || phase.Operation["type"]?.Kind != JsonKind.String ||
                         phase.Operation["type"].AsString != "apply-setting"))
                        throw new FormatException("受理可能な設定適用が必要。");
                    if (phase.AssessmentRef == null) continue;
                    var a = result.Definition.Assessments[phase.AssessmentRef];
                    if (a.EvaluatorId == "coulomb.ratio" && a.EquivalentPoolRef == null &&
                        !result.Scenarios[a.ScenarioRef ?? step.ScenarioRef].Comparison.Ratio.HasValue)
                        throw new FormatException("基準力0の倍率問題は出題しない。");
                }
            return result;
        }
    }
}
