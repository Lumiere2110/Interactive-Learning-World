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

        // ---- コード実験室で書いたコード（場所の名前 → コード）----

        private readonly Dictionary<string, string> codes = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>コードを保存できる場所の名前（コード実験室の「保存 1〜3」）。</summary>
        public static readonly IReadOnlyList<string> CodeSlots = new[] { "free1", "free2", "free3" };

        /// <summary>保存できるコードの長さ（文字。コード実験室の上限と同じ）。</summary>
        public const int MaxCodeLength = 20000;

        public IReadOnlyDictionary<string, string> Codes => codes;

        /// <summary>保存したコード（無ければ null）。</summary>
        public string Code(string slot) => codes.TryGetValue(slot, out var c) ? c : null;

        /// <summary>教材の C のコードを書き換えたものの保存の場所（教材の変種ごとに 1 つ：6e）。</summary>
        public static string LessonCodeSlot(LessonId lesson, string variant)
        {
            var slot = LessonSlotPrefix + lesson.Value + "/" + variant;
            if (!IsCodeSlot(slot)) throw new ArgumentException("教材の変種の名前 " + variant + " は保存の場所にできない。");
            return slot;
        }

        public const string LessonSlotPrefix = "lesson:";

        /// <summary>コードを保存できる場所か（保存 1〜3 と、教材の変種ごとの場所「lesson:教材/変種」）。</summary>
        public static bool IsCodeSlot(string slot)
        {
            if (slot == null) return false;
            if (CodeSlots.Contains(slot)) return true;
            if (!slot.StartsWith(LessonSlotPrefix, StringComparison.Ordinal)) return false;
            var rest = slot.Substring(LessonSlotPrefix.Length);
            var slash = rest.IndexOf('/');
            if (slash <= 0 || slash != rest.LastIndexOf('/') || slash == rest.Length - 1) return false;
            if (!LessonId.TryParse(rest.Substring(0, slash), out _, out _)) return false;
            return rest.Substring(slash + 1).All(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '.' || c == '-' || c == '_');
        }

        public void SetCode(string slot, string code)
        {
            if (!IsCodeSlot(slot)) throw new ArgumentException("コードを保存する場所 " + slot + " は無い。");
            if (code == null) { codes.Remove(slot); return; }
            if (code.Length > MaxCodeLength) throw new ArgumentException("コードが長すぎる（" + MaxCodeLength + " 文字まで）。");
            codes[slot] = code;
        }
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

        /// <summary>kinds のうち、1 回以上正解した種類の数（LAB の「済み」：理解度テストの全種類で正解、監査 X2）。</summary>
        public int CorrectKinds(IEnumerable<string> kinds) => kinds.Distinct().Count(k => Score(k).Correct > 0);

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
