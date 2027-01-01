using System;
using System.Collections.Generic;
using System.Globalization;
using ILW.Models.Physics;
using ILW.Models.Physics.Display;
using ILW.Models.Physics.Electrostatics;
using ILW.Plots;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>クーロンの法則の式 F = k |q1 q2| / r² で強調する項。</summary>
    [Flags]
    public enum CoulombFormulaTerm
    {
        None = 0,
        Force = 1,
        Constant = 2,
        Charges = 4,
        Distance = 8,
        All = Force | Constant | Charges | Distance,
    }

    /// <summary>10学習ステップごとの表示案内と強調項の定義（純C#）。</summary>
    public sealed class GuidedCoulombStepInfo
    {
        private static readonly IReadOnlyDictionary<string, GuidedCoulombStepInfo> Map =
            new Dictionary<string, GuidedCoulombStepInfo>(StringComparer.Ordinal)
            {
                ["coulomb.sign"] = new GuidedCoulombStepInfo(1, 10, "電荷の符号と力の向き", CoulombFormulaTerm.Force | CoulombFormulaTerm.Charges, false, false, false),
                ["coulomb.zero"] = new GuidedCoulombStepInfo(2, 10, "電荷が 0 のとき", CoulombFormulaTerm.Force | CoulombFormulaTerm.Charges, false, false, false),
                ["coulomb.charge"] = new GuidedCoulombStepInfo(3, 10, "電荷量と力の比例", CoulombFormulaTerm.Force | CoulombFormulaTerm.Charges, true, false, false),
                ["coulomb.distance"] = new GuidedCoulombStepInfo(4, 10, "距離と逆2乗則", CoulombFormulaTerm.Force | CoulombFormulaTerm.Distance, true, false, false),
                ["coulomb.reaction"] = new GuidedCoulombStepInfo(5, 10, "作用・反作用", CoulombFormulaTerm.Force | CoulombFormulaTerm.Charges, false, true, false),
                ["coulomb.si"] = new GuidedCoulombStepInfo(6, 10, "SI 単位への換算と計算", CoulombFormulaTerm.All, false, false, true),
                ["coulomb.final.direction"] = new GuidedCoulombStepInfo(7, 10, "最終確認 1：力の向き", CoulombFormulaTerm.Charges, false, false, false),
                ["coulomb.final.ratio"] = new GuidedCoulombStepInfo(8, 10, "最終確認 2：距離と倍率", CoulombFormulaTerm.Distance, true, false, false),
                ["coulomb.final.reaction"] = new GuidedCoulombStepInfo(9, 10, "最終確認 3：作用・反作用", CoulombFormulaTerm.Force, false, true, false),
                ["coulomb.final.si"] = new GuidedCoulombStepInfo(10, 10, "最終確認 4：SI 単位と大きさ", CoulombFormulaTerm.All, false, false, true),
            };

        private GuidedCoulombStepInfo(int number, int total, string title, CoulombFormulaTerm terms,
            bool showPlot, bool showReaction, bool showSi)
        {
            Number = number;
            Total = total;
            Title = title;
            ActiveTerms = terms;
            ShowInverseSquarePlot = showPlot;
            ShowReactionCard = showReaction;
            ShowSiCard = showSi;
        }

        public int Number { get; }
        public int Total { get; }
        public string Title { get; }
        public CoulombFormulaTerm ActiveTerms { get; }
        public bool ShowInverseSquarePlot { get; }
        public bool ShowReactionCard { get; }
        public bool ShowSiCard { get; }

        public static GuidedCoulombStepInfo For(string stepId) =>
            stepId != null && Map.TryGetValue(stepId, out var info)
                ? info
                : new GuidedCoulombStepInfo(0, 10, "クーロンの法則", CoulombFormulaTerm.All, true, true, true);
    }

    /// <summary>
    /// 誤答を数式・物理法則の明確なパターンから分類する（純C#）。
    /// 曖昧な場合は null を返し、共通の一般復習（unknown）へ委ねる。
    /// </summary>
    public static class GuidedCoulombMistake
    {
        public const string OppositeSign = "opposite-sign";
        public const string ZeroNonZero = "zero-nonzero";
        public const string InverseLinear = "inverse-linear";
        public const string InvertedRatio = "inverted-ratio";
        public const string IgnoredChange = "ignored-change";
        public const string UnequalMagnitude = "unequal-magnitude";
        public const string WrongDirection = "wrong-direction";
        public const string UnitNotConverted = "unit-not-converted";
        public const string ForgotSquare = "forgot-square";

        public static string ClassifyDirection(CoulombResult actual, Interaction chosen)
        {
            if (actual == null || actual.Kind == chosen) return null;
            if (actual.Kind == Interaction.None || chosen == Interaction.None) return ZeroNonZero;
            return OppositeSign;
        }

        public static string ClassifyRatio(GuidedCoulombScenario scenario, double chosen)
        {
            if (scenario == null || !Finite(chosen) || scenario.GradeRatio(chosen)) return null;
            var actual = scenario.Comparison.Ratio;
            if (!actual.HasValue || actual.Value <= 0) return null;
            var before = scenario.Before.Setting;
            var after = scenario.After.Setting;
            if (before.R != after.R && before.Q1 == after.Q1 && before.Q2 == after.Q2)
            {
                var scale = (double)after.R / before.R;
                if (Close(chosen, 1.0 / scale)) return InverseLinear;
                if (Close(chosen, scale * scale) || Close(chosen, scale)) return InvertedRatio;
            }
            if (Close(chosen, 1.0 / actual.Value)) return InvertedRatio;
            if (Close(chosen, 1.0)) return IgnoredChange;
            return null;
        }

        public static string ClassifyReaction(CoulombResult actual, int leftDirection, int rightDirection, bool equalMagnitude)
        {
            if (actual == null) return null;
            bool leftOk = leftDirection == System.Math.Sign(actual.ForceOn1.X);
            bool rightOk = rightDirection == System.Math.Sign(actual.ForceOn2.X);
            if (leftOk && rightOk && equalMagnitude) return null;
            if (actual.Magnitude > 0 && !equalMagnitude) return UnequalMagnitude;
            if (!leftOk || !rightOk) return WrongDirection;
            return null;
        }

        public static string ClassifySi(CoulombResult actual, double q1, double q2, double r, double magnitude)
        {
            if (actual == null) return null;
            var s = actual.Setting;
            bool q1Ok = Close(q1, actual.Q1);
            bool q2Ok = Close(q2, actual.Q2);
            bool rOk = Close(r, actual.Distance);
            if (!q1Ok || !q2Ok || !rOk)
            {
                bool rawQ1 = !q1Ok && s.Q1 != 0 && Close(q1, s.Q1);
                bool rawQ2 = !q2Ok && s.Q2 != 0 && Close(q2, s.Q2);
                bool rawR = !rOk && Close(r, s.R);
                if (rawQ1 || rawQ2 || rawR) return UnitNotConverted;
                return null;
            }
            if (actual.Magnitude > 0 && Finite(magnitude) && magnitude >= 0)
            {
                if (CoulombPrediction.WithinTolerance(magnitude, actual.Magnitude)) return null;
                var withoutSquare = actual.Magnitude * actual.Distance;
                if (CoulombPrediction.WithinTolerance(magnitude, withoutSquare)) return ForgotSquare;
            }
            return null;
        }

        private static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
        private static bool Close(double a, double b) =>
            Finite(a) && Finite(b) && (b == 0 ? a == 0 : System.Math.Abs(a - b) <= System.Math.Abs(b) * 1e-6);
    }

    /// <summary>逆2乗則 F(r) のグラフデータを既存の物理計算から生成する（純C#）。</summary>
    public static class GuidedCoulombPlot
    {
        public static PlotData BuildInverseSquare(CoulombResult before, CoulombResult after, bool showBefore)
        {
            if (after == null || after.Magnitude <= 0) return null;
            int rAfter = after.Setting.R;
            int rBefore = before != null ? before.Setting.R : rAfter;
            bool sameCharges = before != null && before.Magnitude > 0 &&
                               System.Math.Abs(before.Setting.Q1) == System.Math.Abs(after.Setting.Q1) &&
                               System.Math.Abs(before.Setting.Q2) == System.Math.Abs(after.Setting.Q2);
            bool includeBefore = showBefore && before != null && before.Magnitude > 0 && (rBefore != rAfter || !sameCharges);

            int lowR = System.Math.Min(rAfter, includeBefore ? rBefore : rAfter);
            int highR = System.Math.Max(rAfter, includeBefore ? rBefore : rAfter);
            double xMin = System.Math.Max(CoulombSetting.MinDistance, System.Math.Floor(lowR * 0.6));
            double xMax = System.Math.Min(CoulombSetting.MaxDistance, System.Math.Ceiling(System.Math.Max(highR * 1.4, lowR * 2.5)));
            if (xMax <= xMin + 2) xMax = System.Math.Min(CoulombSetting.MaxDistance, xMin + 10);
            if (xMin >= lowR) xMin = System.Math.Max(1.0, lowR - 1.0);
            if (xMax <= highR) xMax = System.Math.Min(CoulombSetting.MaxDistance, highR + 2.0);

            double Curve(double rCm) =>
                ILW.Models.Physics.Electrostatics.Electrostatics.ForceMagnitude(after.Q1, after.Q2, rCm * 1e-2);

            double yPeak = System.Math.Max(after.Magnitude, includeBefore ? before.Magnitude : 0.0);
            double yEdge = Curve(xMin);
            double yCap = System.Math.Min(yEdge, yPeak * 4.5);
            var yValues = new List<double> { 0.0, yCap, after.Magnitude };
            if (includeBefore) yValues.Add(before.Magnitude);

            var unitScale = ChooseUnit(yPeak, out var unitName);
            var xAxis = new PlotAxis("距離 r（cm）", xMin, xMax);
            var yAxis = PlotAxis.Covering("力の大きさ F（" + unitName + "）", new[] { 0.0, yCap * unitScale, after.Magnitude * unitScale, (includeBefore ? before.Magnitude : 0.0) * unitScale });

            var series = new List<PlotSeries>
            {
                PlotSeries.Of("現在（q1=" + CoulombTexts.NanoCoulomb(after.Setting.Q1) + ", q2=" + CoulombTexts.NanoCoulomb(after.Setting.Q2) + "）",
                    r => Curve(r) * unitScale, xMin, xMax, count: 120),
            };
            if (includeBefore && !sameCharges)
            {
                series.Add(PlotSeries.Of("基準（変更前）",
                    r => ILW.Models.Physics.Electrostatics.Electrostatics.ForceMagnitude(before.Q1, before.Q2, r * 1e-2) * unitScale,
                    xMin, xMax, count: 120, dashed: true));
            }

            var markers = new List<PlotMarker>();
            if (includeBefore)
                markers.Add(new PlotMarker(rBefore, before.Magnitude * unitScale, "基準 r=" + rBefore + " cm", sameCharges ? 0 : 1));
            markers.Add(new PlotMarker(rAfter, after.Magnitude * unitScale, "現在 r=" + rAfter + " cm", 0));

            return new PlotData("逆2乗則：距離 r と力の大きさ F", xAxis, yAxis, series, markers);
        }

        private static double ChooseUnit(double peakNewtons, out string unit)
        {
            if (peakNewtons >= 1e-3) { unit = "mN"; return 1e3; }
            if (peakNewtons >= 1e-6) { unit = "µN"; return 1e6; }
            unit = "nN";
            return 1e9;
        }
    }

    /// <summary>SI 換算・代入式・作用反作用の可視化用テキストを純C#の計算結果から組み立てる。</summary>
    public sealed class GuidedCoulombBreakdown
    {
        public GuidedCoulombBreakdown(CoulombResult result)
        {
            Result = result ?? throw new ArgumentNullException(nameof(result));
            var s = result.Setting;
            Q1Line = "q1：" + CoulombTexts.NanoCoulomb(s.Q1) + "  →  " + Si(result.Q1) + " C";
            Q2Line = "q2：" + CoulombTexts.NanoCoulomb(s.Q2) + "  →  " + Si(result.Q2) + " C";
            RLine = "r ：" + CoulombTexts.Centimeter(s.R) + "  →  " + result.Distance.ToString("0.##", CultureInfo.InvariantCulture) + " m（r² = " + Si(result.Distance * result.Distance) + " m²）";
            KLine = "k = 1/(4πε0) ≈ " + SiFormat.Scientific(PhysicalConstants.Coulomb, 5) + " N·m²/C²";
            SubstitutionLine = "F = k × |" + Si(result.Q1) + " × " + Si(result.Q2) + "| / (" + result.Distance.ToString("0.##", CultureInfo.InvariantCulture) + ")² = " + CoulombTexts.Force(result.Magnitude);
            InteractionLabel = result.Kind == Interaction.Attract ? "引力（引き合う）"
                : result.Kind == Interaction.Repel ? "斥力（しりぞけ合う）"
                : "力なし（0 N）";
            Force1Direction = DirText(result.ForceOn1.X);
            Force2Direction = DirText(result.ForceOn2.X);
            ActionReactionLine = result.Magnitude == 0
                ? "q1・q2 とも力は 0 N（電荷が 0 のため力ははたらかない）"
                : "q1 が受ける力：" + Force1Direction + " " + CoulombTexts.Force(result.Magnitude) +
                  "   ／   q2 が受ける力：" + Force2Direction + " " + CoulombTexts.Force(result.Magnitude);
            ActionReactionEqualNote = result.Magnitude == 0
                ? "どちらの電荷にも力ははたらきません。"
                : System.Math.Abs(s.Q1) != System.Math.Abs(s.Q2)
                    ? "電気量の大きさ（|" + s.Q1 + "| と |" + s.Q2 + "|）が違っても、|F1| = |F2| で向きは反対です。"
                    : "2つの力は大きさ |F1| = |F2| が等しく、向きが反対です。";
        }

        public CoulombResult Result { get; }
        public string Q1Line { get; }
        public string Q2Line { get; }
        public string RLine { get; }
        public string KLine { get; }
        public string SubstitutionLine { get; }
        public string InteractionLabel { get; }
        public string Force1Direction { get; }
        public string Force2Direction { get; }
        public string ActionReactionLine { get; }
        public string ActionReactionEqualNote { get; }

        private static string Si(double v) => v == 0 ? "0" : SiFormat.Scientific(v, 3);
        private static string DirText(double x) => x > 0 ? "右向き →" : x < 0 ? "← 左向き" : "なし (0)";
    }
}
