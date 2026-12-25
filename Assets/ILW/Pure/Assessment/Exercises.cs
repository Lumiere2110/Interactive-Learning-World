using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Assessment
{
    /// <summary>
    /// 練習問題を出せる教材（設計書 §2.2 IAssessable）。
    /// 問題は乱数の種から作り、同じ種なら同じ問題になる。正解は教材が Model Engine で計算する（手書きの正解を持たない）。
    /// </summary>
    public interface IAssessable
    {
        IReadOnlyList<ExerciseKind> ExerciseKinds { get; }

        /// <summary>問題を作る。知らない種類なら ArgumentException。</summary>
        IExercise CreateExercise(string kindId, int seed);
    }

    /// <summary>問題の種類。</summary>
    public sealed class ExerciseKind
    {
        public ExerciseKind(string id, string title, string description)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Description = description ?? "";
        }

        public string Id { get; }
        public string Title { get; }
        public string Description { get; }
    }

    public enum AnswerFormat
    {
        /// <summary>選択肢から当てはまるものをすべて選ぶ（0個も答えになりうる）。</summary>
        MultipleChoice,
        /// <summary>n×n の 0/1 の表（関係行列など）で答える。</summary>
        Matrix,
        /// <summary>選択肢から1つだけ選ぶ。</summary>
        SingleChoice,
        /// <summary>整数で答える（「無い・到達できない」のように数で答えられない答えも選べる：null）。</summary>
        Integer,
    }

    /// <summary>問題1つ。採点は <see cref="Grade"/> だけが行う（表示側で正誤を判断しない）。</summary>
    public interface IExercise
    {
        string KindId { get; }
        int Seed { get; }
        string Prompt { get; }
        AnswerFormat Format { get; }
        /// <summary>選択肢（MultipleChoice のとき）。</summary>
        IReadOnlyList<ExerciseChoice> Choices { get; }
        /// <summary>解答の表の大きさ（Matrix のとき）。</summary>
        int MatrixSize { get; }
        /// <summary>解答欄の最初の中身（Matrix のとき。例：もとの関係）。</summary>
        bool[,] InitialMatrix { get; }
        /// <summary>表示のための教材固有のデータ（例：出題した関係）。</summary>
        object Data { get; }
        GradeResult Grade(Answer answer);
    }

    /// <summary>段階的なヒントを持つ問題（任意）。答えの前に 1 つずつ見せる。</summary>
    public interface IHintedExercise
    {
        IReadOnlyList<string> Hints { get; }
    }

    public sealed class ExerciseChoice
    {
        public ExerciseChoice(string id, string label)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Label = label ?? throw new ArgumentNullException(nameof(label));
        }

        public string Id { get; }
        public string Label { get; }
    }

    /// <summary>解答（不変）。</summary>
    public sealed class Answer
    {
        private readonly bool[,] matrix;

        private Answer(AnswerFormat format, IEnumerable<string> choices, bool[,] matrix, int? number = null)
        {
            Format = format;
            Number = number;
            ChoiceIds = choices == null ? new string[0] : choices.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            this.matrix = matrix;
        }

        public AnswerFormat Format { get; }
        public IReadOnlyList<string> ChoiceIds { get; }

        public static Answer Choices(IEnumerable<string> ids)
        {
            if (ids == null) throw new ArgumentNullException(nameof(ids));
            return new Answer(AnswerFormat.MultipleChoice, ids, null);
        }

        /// <summary>1つだけ選んだ答え。</summary>
        public static Answer Single(string id)
        {
            if (id == null) throw new ArgumentNullException(nameof(id));
            return new Answer(AnswerFormat.SingleChoice, new[] { id }, null);
        }

        /// <summary>整数の答え。null は「数で答えられない（例：到達できない）」。</summary>
        public static Answer Integer(int? value) => new Answer(AnswerFormat.Integer, null, null, value);

        /// <summary>整数の答え（Integer のとき）。</summary>
        public int? Number { get; }

        public static Answer Matrix(bool[,] cells)
        {
            if (cells == null) throw new ArgumentNullException(nameof(cells));
            if (cells.GetLength(0) != cells.GetLength(1)) throw new ArgumentException("正方行列であること。", nameof(cells));
            return new Answer(AnswerFormat.Matrix, null, (bool[,])cells.Clone());
        }

        public int MatrixSize => Format == AnswerFormat.Matrix ? matrix.GetLength(0) : throw new InvalidOperationException("表の解答ではない。");
        public bool[,] ToMatrix() => Format == AnswerFormat.Matrix ? (bool[,])matrix.Clone() : throw new InvalidOperationException("表の解答ではない。");
    }

    /// <summary>採点結果。Details は「どこがなぜ違うか」の文（正解でも補足があれば入る）。</summary>
    public sealed class GradeResult
    {
        public GradeResult(bool correct, string summary, IEnumerable<string> details, string mistake = null)
        {
            Correct = correct;
            Mistake = mistake;
            Summary = summary ?? throw new ArgumentNullException(nameof(summary));
            Details = (details ?? Enumerable.Empty<string>()).ToList().AsReadOnly();
        }

        public bool Correct { get; }
        public string Summary { get; }
        public IReadOnlyList<string> Details { get; }
        /// <summary>どのよくある間違いか（分かるときだけ。学習の記録に残す）。</summary>
        public string Mistake { get; }
        public override string ToString() => (Correct ? "正解：" : "不正解：") + Summary;
    }
}
