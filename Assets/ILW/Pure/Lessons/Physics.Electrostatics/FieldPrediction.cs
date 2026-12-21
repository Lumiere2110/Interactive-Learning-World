using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Models.Physics;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>実験 2 の予測で変える所。</summary>
    public enum FieldChange
    {
        /// <summary>試験電荷 q を 2 倍（E は変わらない、F は 2 倍）。</summary>
        TestDouble,
        /// <summary>試験電荷 q の符号を反対に（E は変わらない、F は逆向き）。</summary>
        TestFlip,
        /// <summary>源の電荷 Q を 2 倍。</summary>
        SourceDouble,
        /// <summary>源の電荷 Q の符号を反対に。</summary>
        SourceFlip,
        /// <summary>P を Q から 2 倍の距離へ（同じ向きのまま）。</summary>
        DistanceDouble,
        /// <summary>P を Q から半分の距離へ。</summary>
        DistanceHalf,
    }

    /// <summary>
    /// 実験 2 の予測 → 実験 → 比較。「ここを変えたら、P の電場 E は何倍？向きは？」。
    /// 正解の倍率と向きは、変える前と後を Model Engine で計算して決める（手書きしない）。
    /// </summary>
    public static class FieldPrediction
    {
        public static IReadOnlyList<FieldChange> Feasible(FieldSetting s)
        {
            if (!s.IsValid || s.Source == 0) return new FieldChange[0];
            return ((FieldChange[])Enum.GetValues(typeof(FieldChange))).Where(c => TryApply(s, c, out _)).ToList();
        }

        public static bool TryApply(FieldSetting s, FieldChange change, out FieldSetting after)
        {
            switch (change)
            {
                case FieldChange.TestDouble:
                    after = new FieldSetting(s.Source, s.Test * 2, s.X, s.Y);
                    return s.Test != 0 && after.IsValid;
                case FieldChange.TestFlip:
                    after = new FieldSetting(s.Source, -s.Test, s.X, s.Y);
                    return s.Test != 0 && after.IsValid;
                case FieldChange.SourceDouble: after = new FieldSetting(s.Source * 2, s.Test, s.X, s.Y); break;
                case FieldChange.SourceFlip: after = new FieldSetting(-s.Source, s.Test, s.X, s.Y); break;
                case FieldChange.DistanceDouble: after = new FieldSetting(s.Source, s.Test, s.X * 2, s.Y * 2); break;
                case FieldChange.DistanceHalf:
                    if (s.X % 2 != 0 || s.Y % 2 != 0) { after = default; return false; }
                    after = new FieldSetting(s.Source, s.Test, s.X / 2, s.Y / 2); break;
                default: throw new ArgumentOutOfRangeException(nameof(change), change, null);
            }
            return after.IsValid && after.Source != 0;
        }

        /// <summary>予測の問題を作る。出せる変え方が無ければ null（Q が 0 のときなど）。</summary>
        public static FieldPredictionTask Create(FieldSetting s, int seed)
        {
            var options = Feasible(s);
            if (options.Count == 0) return null;
            var change = options[new SeededRandom(seed).Next(0, options.Count)];
            TryApply(s, change, out var after);
            return new FieldPredictionTask(s, change, after);
        }
    }

    /// <summary>実験 2 の予測の問題 1 つ（変える前と後の計算結果、正解）。</summary>
    public sealed class FieldPredictionTask
    {
        public FieldPredictionTask(FieldSetting before, FieldChange change, FieldSetting after)
        {
            if (before.Source == 0 || after.Source == 0) throw new ArgumentException("源の電荷が 0 では電場の比が決まらない。");
            Before = before; Change = change; After = after;
            BeforeResult = before.Compute();
            AfterResult = after.Compute();
            MeasuredRatio = AfterResult.Field.Length / BeforeResult.Field.Length;
            CorrectRatio = CoulombPrediction.MatchRatio(MeasuredRatio)
                           ?? throw new InvalidOperationException("電場の比 " + MeasuredRatio + " が選択肢に無い（" + change + "）。");
            CorrectSame = Vec3.Dot(BeforeResult.Field, AfterResult.Field) > 0;
        }

        public FieldSetting Before { get; }
        public FieldChange Change { get; }
        public FieldSetting After { get; }
        public FieldResult BeforeResult { get; }
        public FieldResult AfterResult { get; }
        /// <summary>計算した |E| の比（後 / 前）。</summary>
        public double MeasuredRatio { get; }
        /// <summary>正解の倍率（<see cref="CoulombPrediction.RatioChoices"/> の 1 つ）。</summary>
        public string CorrectRatio { get; }
        /// <summary>E の向きが変わらないか（true）、逆向きになるか（false）。</summary>
        public bool CorrectSame { get; }

        public FieldComparison Compare(string predictedRatio, bool? predictedSame) => new FieldComparison(this, predictedRatio, predictedSame);
    }

    public sealed class FieldComparison
    {
        internal FieldComparison(FieldPredictionTask task, string ratio, bool? same)
        {
            Task = task; PredictedRatio = ratio; PredictedSame = same;
        }

        public FieldPredictionTask Task { get; }
        public string PredictedRatio { get; }
        public bool? PredictedSame { get; }
        public bool RatioCorrect => PredictedRatio == Task.CorrectRatio;
        public bool DirectionCorrect => PredictedSame == Task.CorrectSame;
    }
}
