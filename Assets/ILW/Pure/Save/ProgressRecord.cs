using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core;

namespace ILW.Save
{
    /// <summary>
    /// 保存する進捗（設計書 §1.2 ProgressRecord）。教材ごとに「最後の状態」と「練習問題の成績」を持つ。
    /// ゲームの状態（どこにいるか等）は持たない。
    /// </summary>
    public sealed class ProgressRecord
    {
        private readonly Dictionary<string, LessonProgress> lessons = new Dictionary<string, LessonProgress>(StringComparer.Ordinal);

        public IReadOnlyCollection<string> LessonIds => lessons.Keys;

        /// <summary>教材の進捗（無ければ作る）。</summary>
        public LessonProgress Lesson(LessonId id) => Lesson(id.Value);

        internal LessonProgress Lesson(string id)
        {
            if (!lessons.TryGetValue(id, out var p)) lessons[id] = p = new LessonProgress();
            return p;
        }

        /// <summary>教材の進捗があるか。</summary>
        public bool Has(LessonId id) => lessons.ContainsKey(id.Value);
    }

    public sealed class LessonProgress
    {
        private readonly Dictionary<string, ExerciseScore> exercises = new Dictionary<string, ExerciseScore>(StringComparer.Ordinal);
        private Dictionary<string, ParameterValue> state;

        /// <summary>最後の状態（スナップショットのパラメータ）。保存されていなければ null。</summary>
        public IReadOnlyDictionary<string, ParameterValue> State => state;

        public void SetState(IReadOnlyDictionary<string, ParameterValue> parameters)
        {
            state = parameters == null ? null : parameters.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
        }

        public void ClearState() => state = null;

        public IReadOnlyDictionary<string, ExerciseScore> Exercises => exercises;

        public ExerciseScore Score(string kindId) => exercises.TryGetValue(kindId, out var s) ? s : ExerciseScore.Zero;

        /// <summary>1問の結果を記録する。</summary>
        public void Record(string kindId, bool correct)
        {
            if (kindId == null) throw new ArgumentNullException(nameof(kindId));
            exercises[kindId] = Score(kindId).Add(correct);
        }

        internal void SetScore(string kindId, ExerciseScore score) => exercises[kindId] = score;
    }

    /// <summary>練習問題の成績（解いた数・1回目で正解した数）。</summary>
    public readonly struct ExerciseScore : IEquatable<ExerciseScore>
    {
        public ExerciseScore(int attempts, int correct)
        {
            if (attempts < 0 || correct < 0 || correct > attempts)
                throw new ArgumentOutOfRangeException(nameof(correct), "0 ≤ 正解数 ≤ 解いた数 であること（" + correct + "/" + attempts + "）。");
            Attempts = attempts;
            Correct = correct;
        }

        public static ExerciseScore Zero => new ExerciseScore(0, 0);
        public int Attempts { get; }
        public int Correct { get; }
        public ExerciseScore Add(bool correct) => new ExerciseScore(Attempts + 1, Correct + (correct ? 1 : 0));

        public bool Equals(ExerciseScore other) => Attempts == other.Attempts && Correct == other.Correct;
        public override bool Equals(object obj) => obj is ExerciseScore s && Equals(s);
        public override int GetHashCode() => Attempts * 397 ^ Correct;
        public override string ToString() => Correct + "/" + Attempts;
    }
}
