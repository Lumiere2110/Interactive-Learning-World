using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>予測の問題で変える所（設定のどこを何倍にするか）。</summary>
    public enum PredictionChange
    {
        DistanceDouble,
        DistanceTriple,
        DistanceHalf,
        Charge1Double,
        Charge1Triple,
        BothDouble,
        Charge1Flip,
    }

    /// <summary>
    /// 予測 → 実験 → 比較（設計 §4.4）。いまの設定から「ここを変えたら力は何倍？向きは？」を出し、
    /// 実際に変えた設定を Model Engine で計算した値と比べる。正解の倍率も手書きせず、計算した力の比から選ぶ。
    /// </summary>
    public static class CoulombPrediction
    {
        /// <summary>倍率の選択肢（小さい順）。</summary>
        public static readonly IReadOnlyList<string> RatioChoices = Array.AsReadOnly(new[] { "1/9", "1/4", "1/3", "1/2", "1", "2", "3", "4", "9" });
        /// <summary>数値で予測するときの許容（設計 Q6：有効数字 2 桁で ±5%）。</summary>
        public const double Tolerance = 0.05;

        public static double RatioValue(string choice)
        {
            if (choice == null) throw new ArgumentNullException(nameof(choice));
            var parts = choice.Split('/');
            if (parts.Length == 1) return int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
            if (parts.Length == 2) return int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture) / (double)int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture);
            throw new FormatException("倍率 \"" + choice + "\" は読めない。");
        }

        /// <summary>計算した比に一致する選択肢（相対誤差 1e-9 以内）。無ければ null。</summary>
        public static string MatchRatio(double ratio) =>
            RatioChoices.FirstOrDefault(c => System.Math.Abs(RatioValue(c) - ratio) <= 1e-9 * System.Math.Max(1.0, ratio));

        /// <summary>この設定から出せる変え方（変えた後も範囲内で、力が 0 でないもの）。</summary>
        public static IReadOnlyList<PredictionChange> Feasible(CoulombSetting s)
        {
            if (!s.IsValid || s.Q1 == 0 || s.Q2 == 0) return new PredictionChange[0];
            return ((PredictionChange[])Enum.GetValues(typeof(PredictionChange))).Where(c => TryApply(s, c, out _)).ToList();
        }

        public static bool TryApply(CoulombSetting s, PredictionChange change, out CoulombSetting after)
        {
            switch (change)
            {
                case PredictionChange.DistanceDouble: after = new CoulombSetting(s.Q1, s.Q2, s.R * 2); break;
                case PredictionChange.DistanceTriple: after = new CoulombSetting(s.Q1, s.Q2, s.R * 3); break;
                case PredictionChange.DistanceHalf:
                    if (s.R % 2 != 0) { after = default; return false; }
                    after = new CoulombSetting(s.Q1, s.Q2, s.R / 2); break;
                case PredictionChange.Charge1Double: after = new CoulombSetting(s.Q1 * 2, s.Q2, s.R); break;
                case PredictionChange.Charge1Triple: after = new CoulombSetting(s.Q1 * 3, s.Q2, s.R); break;
                case PredictionChange.BothDouble: after = new CoulombSetting(s.Q1 * 2, s.Q2 * 2, s.R); break;
                case PredictionChange.Charge1Flip: after = new CoulombSetting(-s.Q1, s.Q2, s.R); break;
                default: throw new ArgumentOutOfRangeException(nameof(change), change, null);
            }
            return after.IsValid;
        }

        /// <summary>予測の問題を作る（種から変え方を選ぶ）。出せる変え方が無ければ null。</summary>
        public static PredictionTask Create(CoulombSetting s, int seed)
        {
            var options = Feasible(s);
            if (options.Count == 0) return null;
            var change = options[new SeededRandom(seed).Next(0, options.Count)];
            TryApply(s, change, out var after);
            return new PredictionTask(s, change, after);
        }

        /// <summary>数値の予測：仮数（10〜99 を 1.0〜9.9 と読む）× 10^指数（N）。</summary>
        public static double NumericValue(int mantissaTenths, int exponent)
        {
            if (mantissaTenths < 10 || mantissaTenths > 99) throw new ArgumentOutOfRangeException(nameof(mantissaTenths), mantissaTenths, "仮数は 1.0〜9.9（10〜99）。");
            return mantissaTenths / 10.0 * System.Math.Pow(10, exponent);
        }

        /// <summary>予測した値が計算した値の ±5% 以内か。計算した値を有効数字 2 桁に丸めた数は必ず入る。</summary>
        public static bool WithinTolerance(double predicted, double actual)
        {
            if (!(actual > 0)) throw new ArgumentOutOfRangeException(nameof(actual), actual, "比べる力は正。");
            return System.Math.Abs(predicted - actual) <= Tolerance * actual * (1 + 1e-12);
        }
    }

    /// <summary>予測の問題 1 つ（変える前と後の設定）。</summary>
    public sealed class PredictionTask
    {
        internal PredictionTask(CoulombSetting before, PredictionChange change, CoulombSetting after)
        {
            Before = before; Change = change; After = after;
            BeforeResult = before.Compute();
            AfterResult = after.Compute();
            MeasuredRatio = AfterResult.Magnitude / BeforeResult.Magnitude;
            CorrectRatio = CoulombPrediction.MatchRatio(MeasuredRatio)
                           ?? throw new InvalidOperationException("力の比 " + MeasuredRatio + " が選択肢に無い（" + change + "）。");
        }

        public CoulombSetting Before { get; }
        public PredictionChange Change { get; }
        public CoulombSetting After { get; }
        public CoulombResult BeforeResult { get; }
        public CoulombResult AfterResult { get; }
        /// <summary>計算した力の比（後 ÷ 前）。</summary>
        public double MeasuredRatio { get; }
        /// <summary>計算した比に一致する選択肢。</summary>
        public string CorrectRatio { get; }
        public Interaction CorrectKind => AfterResult.Kind;

        /// <summary>予測と計算を比べる（numeric は数値の予測、しなければ null）。</summary>
        public PredictionComparison Compare(string ratio, Interaction? kind, double? numeric)
        {
            return new PredictionComparison(this, ratio, kind, numeric);
        }
    }

    /// <summary>予測と計算の比較の結果。</summary>
    public sealed class PredictionComparison
    {
        internal PredictionComparison(PredictionTask task, string ratio, Interaction? kind, double? numeric)
        {
            Task = task;
            PredictedRatio = ratio;
            PredictedKind = kind;
            PredictedForce = numeric;
            RatioCorrect = ratio != null && ratio == task.CorrectRatio;
            KindCorrect = kind.HasValue && kind.Value == task.CorrectKind;
            if (numeric.HasValue)
            {
                NumericCorrect = CoulombPrediction.WithinTolerance(numeric.Value, task.AfterResult.Magnitude);
                RelativeError = (numeric.Value - task.AfterResult.Magnitude) / task.AfterResult.Magnitude;
            }
        }

        public PredictionTask Task { get; }
        public string PredictedRatio { get; }
        public Interaction? PredictedKind { get; }
        public double? PredictedForce { get; }
        public bool RatioCorrect { get; }
        public bool KindCorrect { get; }
        /// <summary>数値の予測が ±5% 以内か（数値で予測しなければ null）。</summary>
        public bool? NumericCorrect { get; }
        /// <summary>数値の予測の相対誤差（予測 − 計算）÷ 計算。</summary>
        public double? RelativeError { get; }
    }
}
