using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ILW.Assessment;
using ILW.Learning.Core;

namespace ILW.Study
{
    /// <summary>AI に何を聞くか。</summary>
    public enum QuestionTopic { Why, Formula, Example, Exercise }

    /// <summary>解いている練習問題のようす。</summary>
    public sealed class ExerciseState
    {
        public ExerciseState(IExercise exercise, Answer answer, GradeResult grade, IReadOnlyList<string> hints)
        {
            Exercise = exercise ?? throw new ArgumentNullException(nameof(exercise));
            Answer = answer; Grade = grade; Hints = hints ?? new string[0];
        }

        public IExercise Exercise { get; }
        public Answer Answer { get; }
        /// <summary>答え合わせの結果（まだなら null。そのときは答えを文に入れない）。</summary>
        public GradeResult Grade { get; }
        public IReadOnlyList<string> Hints { get; }
    }

    /// <summary>
    /// 「AI に質問する文」を作る（設計：docs/PLATFORM_DESIGN.md §7.2 の B）。ゲームは AI と通信しない。
    /// 使う人が自分の AI に貼る文を作るだけ。名前などの個人の情報は入れない。
    /// </summary>
    public static class QuestionText
    {
        private const int MaxPart = 1500;

        public static string TopicLabel(QuestionTopic t) => t == QuestionTopic.Why ? "なぜこうなる？" : t == QuestionTopic.Formula ? "式の意味" : t == QuestionTopic.Example ? "身近な例" : "この練習問題";

        /// <summary>教材・今の設定・計算の結果から質問文を作る。</summary>
        public static string ForLesson(LessonDefinition def, LessonSnapshot snapshot, IReadOnlyList<KeyValuePair<string, string>> settings, QuestionTopic topic, ExerciseState exercise = null)
        {
            if (def == null) throw new ArgumentNullException(nameof(def));
            if (topic == QuestionTopic.Exercise) return ForExercise(def, exercise ?? throw new ArgumentNullException(nameof(exercise)));
            var sb = Start(def.Unit, def.Title);
            Section(sb, "聞きたいこと", topic == QuestionTopic.Why ? "下の設定と計算の結果が、なぜこうなるのかを、式だけでなく言葉でも説明してください。値を変えると結果がどう変わるかも教えてください。"
                : topic == QuestionTopic.Formula ? "下の式の、それぞれの記号の意味・単位・使える条件を説明してください。"
                : "この内容が使われている身近な例を 3 つ挙げて、下の式とのつながりを説明してください。");
            if (def.Formulas.Count > 0) Section(sb, "教材の式", string.Join("\n", def.Formulas.Select(f => "- " + f.Name + "：" + f.Expression + "（" + f.Meaning + "）")));
            if (topic == QuestionTopic.Why)
            {
                if (settings != null && settings.Count > 0) Section(sb, "今の設定", string.Join("\n", settings.Select(s => "- " + s.Key + "：" + s.Value)));
                if (snapshot != null && snapshot.Steps.Count > 0)
                    Section(sb, "計算の手順と結果（学習ゲームが計算した値）", string.Join("\n", snapshot.Steps.Select(s => "- " + s.Title + "：" + s.Detail.Replace("\n", " "))));
            }
            if (def.About != null && def.About.Simplifications.Count > 0) Section(sb, "教材で簡単にしていること", string.Join("\n", def.About.Simplifications.Select(s => "- " + s)));
            Requests(sb, "上の値と違う結果になるときは、どこが違うのかを示してください。");
            return sb.ToString().TrimEnd() + "\n";
        }

        private static string ForExercise(LessonDefinition def, ExerciseState s)
        {
            var graded = s.Grade != null;
            var sb = Start(def.Unit, def.Title);
            Section(sb, "聞きたいこと", !graded ? "下の練習問題の考え方が分かりません。まだ答えを出していないので、答えは言わずに、ヒントを 1 つずつ出してください。"
                : s.Grade.Correct ? "下の練習問題に正解しました。考え方が合っているかを確かめたいので、解き方を順に説明してください。"
                : "下の練習問題を間違えました。自分の答えのどこがいけなかったのかと、次に同じ間違いをしない考え方を教えてください。");
            Problem(sb, s.Exercise.Prompt, s.Exercise.Choices.Select(c => c.Label), s.Hints);
            var mine = AnswerText(s.Exercise, s.Answer);
            if (mine != null) Section(sb, graded ? "自分の答え" : "今、考えている答え", mine);
            if (graded) Section(sb, "学習ゲームの答え合わせ", s.Grade.Summary + string.Concat(s.Grade.Details.Select(d => "\n- " + d)));
            Requests(sb, graded ? "答え合わせの値と違う結果になるときは、どこが違うのかを示してください。" : null);
            return sb.ToString().TrimEnd() + "\n";
        }

        /// <summary>LAB の理解度テストのように、教材データの形が違う問題の質問文。</summary>
        public static string ForProblem(string unit, string title, string prompt, IEnumerable<string> choices, string code, string mine, string result)
        {
            var sb = Start(unit, title);
            Section(sb, "聞きたいこと", result == null ? "下の問題の考え方が分かりません。まだ答えていないので、答えは言わずに、ヒントを 1 つずつ出してください。" : "下の問題の解き方を、順に説明してください。");
            Problem(sb, prompt, choices, new string[0]);
            if (!string.IsNullOrEmpty(code)) Section(sb, "コード（C 言語）", "```c\n" + Cut(code) + "\n```");
            if (mine != null) Section(sb, "自分の答え", mine);
            if (result != null) Section(sb, "学習ゲームの答え合わせ", result);
            Requests(sb, null);
            return sb.ToString().TrimEnd() + "\n";
        }

        /// <summary>LAB の教材の、コードの考え方を聞く質問文。</summary>
        public static string ForCode(string unit, string title, string code)
        {
            var sb = Start(unit, title);
            Section(sb, "聞きたいこと", "下のコードの考え方を、小さな例を 1 つ使って、順に説明してください。計算量がそうなる理由と、よくある間違いも教えてください。");
            Section(sb, "コード（C 言語）", "```c\n" + Cut(code) + "\n```");
            Requests(sb, null);
            return sb.ToString().TrimEnd() + "\n";
        }

        /// <summary>苦手と復習の予定から、勉強の進め方を相談する文を作る。title は教材と問題の種類の名前を返す。</summary>
        public static string ForPlan(StudyReport report, Func<StudyKey, string> title)
        {
            if (report == null) throw new ArgumentNullException(nameof(report));
            if (title == null) throw new ArgumentNullException(nameof(title));
            var sb = new StringBuilder("学習ゲームで勉強しています。\n\n");
            Section(sb, "聞きたいこと", "下の記録から、どの順で何を復習するとよいかを、1 週間分の計画にしてください。苦手な所は、もとになる考え方も短く説明してください。");
            Section(sb, "苦手（ゲームの目安）", report.Weak.Count + report.WeakPredictions.Count == 0 ? "今は無い"
                : string.Join("\n", report.Weak.Take(10).Select(i => "- " + title(i.Key) + "：" + string.Join("。", i.Reasons))
                    .Concat(report.WeakPredictions.Take(5).Select(l => "- " + title(new StudyKey(l.Lesson, StudyKind.Prediction, "")) + "：直近 " + l.RecentPredictions + " 回の予測で当たり " + l.RecentHits + " 回"))));
            Section(sb, "復習の予定", report.Reviews.Count == 0 ? "まだ無い" : string.Join("\n", report.Reviews.Take(10).Select(i => "- " + i.Due.Month + "/" + i.Due.Day + "　" + title(i.Key) + "（" + StudyReport.LevelName(i.Level) + "）")));
            Requests(sb, null);
            return sb.ToString().TrimEnd() + "\n";
        }

        private static StringBuilder Start(string unit, string title) => new StringBuilder("学習ゲームで「" + unit + "」の「" + title + "」を勉強しています。\n\n");

        private static void Problem(StringBuilder sb, string prompt, IEnumerable<string> choices, IReadOnlyList<string> hints)
        {
            var c = choices.ToList();
            Section(sb, "問題", Cut(prompt) + (c.Count == 0 ? "" : "\n選択肢：\n" + string.Join("\n", c.Select(x => "- " + x))));
            if (hints.Count > 0) Section(sb, "もう見たヒント", string.Join("\n", hints.Select(h => "- " + h)));
        }

        private static void Section(StringBuilder sb, string heading, string body) => sb.Append("【").Append(heading).Append("】\n").Append(body).Append("\n\n");

        private static void Requests(StringBuilder sb, string extra) =>
            Section(sb, "お願い", "- 短い文で、順を追って説明してください。\n- 確かでないことは「確かでない」と書いてください。" + (extra == null ? "" : "\n- " + extra));

        private static string Cut(string s) => s.Length <= MaxPart ? s : s.Substring(0, MaxPart) + "\n（長いので、ここまで）";

        private static string AnswerText(IExercise e, Answer a)
        {
            if (a == null) return null;
            switch (a.Format)
            {
                case AnswerFormat.Integer: return a.Number.HasValue ? a.Number.Value.ToString() : "数で答えられない";
                case AnswerFormat.Matrix:
                    var m = a.ToMatrix();
                    var n = m.GetLength(0);
                    return "表（1＝あり、0＝なし）\n" + string.Join("\n", Enumerable.Range(0, n).Select(r => string.Concat(Enumerable.Range(0, n).Select(c => m[r, c] ? "1" : "0"))));
                default:
                    if (a.ChoiceIds.Count == 0) return e.Format == AnswerFormat.MultipleChoice ? "どれも選んでいない" : null;
                    return string.Join("、", e.Choices.Where(c => a.ChoiceIds.Contains(c.Id)).Select(c => c.Label));
            }
        }
    }
}
