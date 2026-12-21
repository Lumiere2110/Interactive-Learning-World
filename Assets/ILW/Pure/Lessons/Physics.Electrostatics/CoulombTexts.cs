using System;
using System.Collections.Generic;
using ILW.Learning.Core;
using ILW.Models.Physics;
using ILW.Models.Physics.Display;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>
    /// 「クーロンの法則」の文章を、教材データ（texts）のテンプレートと計算結果から組み立てる。
    /// 数はすべて計算結果から取り、表示の直前に SI 接頭語つき・有効数字 3 桁にする（設計 Q7）。
    /// </summary>
    public sealed class CoulombTexts
    {
        private readonly LessonDefinition definition;

        public CoulombTexts(LessonDefinition definition)
        {
            this.definition = definition ?? throw new ArgumentNullException(nameof(definition));
        }

        public static IEnumerable<TextRequirement> Requirements()
        {
            yield return new TextRequirement("kind.repel");
            yield return new TextRequirement("kind.attract");
            yield return new TextRequirement("kind.none");
            yield return new TextRequirement("kind.short.repel");
            yield return new TextRequirement("kind.short.attract");
            yield return new TextRequirement("kind.short.none");
            yield return new TextRequirement("result.force", "f", "kind");
            yield return new TextRequirement("result.zero", "name");
            yield return new TextRequirement("step.units.title");
            yield return new TextRequirement("step.units", "q1", "q2", "r");
            yield return new TextRequirement("step.formula.title");
            yield return new TextRequirement("step.formula", "k", "q1", "q2", "r", "f");
            yield return new TextRequirement("step.reaction.title");
            yield return new TextRequirement("step.reaction", "f");
            yield return new TextRequirement("explain.result.title");
            yield return new TextRequirement("explain.ideal.title");
            yield return new TextRequirement("explain.ideal", "air");
            yield return new TextRequirement("explain.near", "r");
            yield return new TextRequirement("arrow.legend", "per");
            yield return new TextRequirement("arrow.clipped");
            yield return new TextRequirement("predict.change.distance", "from", "to");
            yield return new TextRequirement("predict.change.charge1", "from", "to");
            yield return new TextRequirement("predict.change.both", "q1from", "q1to", "q2from", "q2to");
            yield return new TextRequirement("predict.change.flip", "from", "to");
            yield return new TextRequirement("predict.prompt", "state", "change");
            yield return new TextRequirement("predict.unavailable");
            yield return new TextRequirement("predict.numeric");
            yield return new TextRequirement("compare.ratio", "predicted", "correct", "measured");
            yield return new TextRequirement("compare.kind", "predicted", "correct");
            yield return new TextRequirement("compare.numeric", "predicted", "measured", "error");
            yield return new TextRequirement("compare.numeric.none");
            yield return new TextRequirement("compare.why.distance");
            yield return new TextRequirement("compare.why.charge");
            yield return new TextRequirement("compare.why.flip");
            yield return new TextRequirement("state", "q1", "q2", "r");
            foreach (var r in CoulombExercises.Requirements()) yield return r;
        }

        public string T(string key) => definition.Text(key);
        public string Fill(string key, params string[] nv) => TextTemplate.Fill(definition.Text(key), nv);

        public static string NanoCoulomb(int q) => (q > 0 ? "+" : "") + q + " nC";
        public static string Centimeter(int r) => r + " cm";
        public static string Force(double newtons) => SiFormat.Format(newtons, "N");
        public static string Coulomb(double c) => SiFormat.Scientific(c, 3);

        public string Kind(Interaction kind) =>
            kind == Interaction.Repel ? T("kind.repel") : kind == Interaction.Attract ? T("kind.attract") : T("kind.none");

        /// <summary>向きの短い言葉（予測の比較で使う）。</summary>
        public string KindShort(Interaction kind) =>
            kind == Interaction.Repel ? T("kind.short.repel") : kind == Interaction.Attract ? T("kind.short.attract") : T("kind.short.none");

        public string State(CoulombSetting s) => Fill("state", "q1", NanoCoulomb(s.Q1), "q2", NanoCoulomb(s.Q2), "r", Centimeter(s.R));

        /// <summary>結果の一文。</summary>
        public string Result(CoulombResult r)
        {
            if (r.Setting.Q1 == 0) return Fill("result.zero", "name", "q1");
            if (r.Setting.Q2 == 0) return Fill("result.zero", "name", "q2");
            return Fill("result.force", "f", Force(r.Magnitude), "kind", Kind(r.Kind));
        }

        /// <summary>計算の手順（単位をそろえる → 式に入れる → 作用・反作用）。</summary>
        public IReadOnlyList<CalculationStep> Steps(CoulombResult r)
        {
            return new[]
            {
                new CalculationStep(T("step.units.title"), Fill("step.units", "q1", Coulomb(r.Q1), "q2", Coulomb(r.Q2), "r", SiFormat.Scientific(r.Distance, 3))),
                new CalculationStep(T("step.formula.title"), Fill("step.formula", "k", SiFormat.Scientific(PhysicalConstants.Coulomb, 3),
                    "q1", Coulomb(r.Q1), "q2", Coulomb(r.Q2), "r", SiFormat.Scientific(r.Distance, 3), "f", Force(r.Magnitude))),
                new CalculationStep(T("step.reaction.title"), Fill("step.reaction", "f", Force(r.Magnitude))),
            };
        }

        public IReadOnlyList<Explanation> Explain(CoulombResult r)
        {
            var list = new List<Explanation>
            {
                new Explanation("result", T("explain.result.title"), Result(r)),
                new Explanation("ideal", T("explain.ideal.title"), Fill("explain.ideal", "air", AirDifference())),
            };
            if (r.Setting.R <= 2) list.Add(new Explanation("near", T("explain.ideal.title"), Fill("explain.near", "r", Centimeter(r.Setting.R))));
            return list;
        }

        /// <summary>空気中では真空より力が小さくなる割合（比誘電率 1.0006 から計算、％）。</summary>
        public static string AirDifference()
        {
            var percent = (1 - 1 / PhysicalConstants.AirRelativePermittivity) * 100;
            return percent.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "%";
        }

        public string ChangeText(PredictionTask t)
        {
            var b = t.Before; var a = t.After;
            switch (t.Change)
            {
                case PredictionChange.DistanceDouble:
                case PredictionChange.DistanceTriple:
                case PredictionChange.DistanceHalf:
                    return Fill("predict.change.distance", "from", Centimeter(b.R), "to", Centimeter(a.R));
                case PredictionChange.BothDouble:
                    return Fill("predict.change.both", "q1from", NanoCoulomb(b.Q1), "q1to", NanoCoulomb(a.Q1), "q2from", NanoCoulomb(b.Q2), "q2to", NanoCoulomb(a.Q2));
                case PredictionChange.Charge1Flip:
                    return Fill("predict.change.flip", "from", NanoCoulomb(b.Q1), "to", NanoCoulomb(a.Q1));
                default:
                    return Fill("predict.change.charge1", "from", NanoCoulomb(b.Q1), "to", NanoCoulomb(a.Q1));
            }
        }

        public string Prompt(PredictionTask t) => Fill("predict.prompt", "state", State(t.Before), "change", ChangeText(t));

        /// <summary>比較の文（倍率・向き・数値、そして理由）。</summary>
        public IReadOnlyList<string> Comparison(PredictionComparison c)
        {
            var t = c.Task;
            var lines = new List<string>
            {
                Fill("compare.ratio", "predicted", c.PredictedRatio ?? "－", "correct", t.CorrectRatio,
                    "measured", Force(t.BeforeResult.Magnitude) + " → " + Force(t.AfterResult.Magnitude)),
                Fill("compare.kind", "predicted", c.PredictedKind.HasValue ? KindShort(c.PredictedKind.Value) : "－", "correct", KindShort(t.CorrectKind)),
                c.PredictedForce.HasValue
                    ? Fill("compare.numeric", "predicted", Force(c.PredictedForce.Value), "measured", Force(t.AfterResult.Magnitude),
                        "error", (c.RelativeError.Value * 100).ToString("+0.0;-0.0;0.0", System.Globalization.CultureInfo.InvariantCulture) + "%")
                    : T("compare.numeric.none"),
            };
            switch (t.Change)
            {
                case PredictionChange.DistanceDouble:
                case PredictionChange.DistanceTriple:
                case PredictionChange.DistanceHalf: lines.Add(T("compare.why.distance")); break;
                case PredictionChange.Charge1Flip: lines.Add(T("compare.why.flip")); break;
                default: lines.Add(T("compare.why.charge")); break;
            }
            return lines;
        }
    }
}
