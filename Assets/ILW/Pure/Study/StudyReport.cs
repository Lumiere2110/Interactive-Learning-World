using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Study
{
    /// <summary>理解の目安。</summary>
    public enum Understanding { Weak, Learning, Solved, Retained }

    /// <summary>問題の種類 1 つの判定。根拠（<see cref="Reasons"/>）を必ず持つ。</summary>
    public sealed class ItemReport
    {
        internal ItemReport(StudyKey key, Understanding level, IReadOnlyList<string> reasons, DateTime due, string dueReason, int attempts, int correct, int recent, int recentCorrect)
        {
            Key = key; Level = level; Reasons = reasons; Due = due; DueReason = dueReason; Attempts = attempts; Correct = correct; Recent = recent; RecentCorrect = recentCorrect;
        }

        public StudyKey Key { get; }
        public Understanding Level { get; }
        public IReadOnlyList<string> Reasons { get; }
        /// <summary>次に復習する日の目安。</summary>
        public DateTime Due { get; }
        public string DueReason { get; }
        public int Attempts { get; }
        public int Correct { get; }
        public int Recent { get; }
        public int RecentCorrect { get; }
    }

    /// <summary>教材 1 つのまとめ。</summary>
    public sealed class LessonReport
    {
        internal LessonReport(string lesson, IReadOnlyList<ItemReport> items, int predictions, int hits, int recentPredictions, int recentHits, int experiments, DateTime last)
        {
            Lesson = lesson; Items = items; Predictions = predictions; PredictionHits = hits; RecentPredictions = recentPredictions; RecentHits = recentHits; Experiments = experiments; LastDate = last;
        }

        public string Lesson { get; }
        public IReadOnlyList<ItemReport> Items { get; }
        public int Predictions { get; }
        public int PredictionHits { get; }
        public int RecentPredictions { get; }
        public int RecentHits { get; }
        /// <summary>実験で値を変えた回数。</summary>
        public int Experiments { get; }
        public DateTime LastDate { get; }
        /// <summary>予測が外れやすい（直近 5 回のうち 3 回以上確かめて、半分より多く外れた）。</summary>
        public bool PredictionWeak => RecentPredictions >= 3 && RecentHits * 2 < RecentPredictions;
    }

    /// <summary>
    /// 履歴から、理解の目安・苦手・復習の予定を出す（AI は使わない）。決め方は <see cref="Rules"/> のとおりで、画面にも同じ文を出す。
    /// </summary>
    public sealed class StudyReport
    {
        /// <summary>続けてヒントなしで解けた回数ごとの、次の復習までの日数。</summary>
        public static readonly IReadOnlyList<int> Intervals = new[] { 1, 3, 7, 14, 30 };
        /// <summary>「定着」に要る、ヒントなしで解けた日の間隔。</summary>
        public const int RetainedGap = 3;

        public static readonly IReadOnlyList<string> Rules = new[]
        {
            "苦手：2 問以上解いて、直近 5 問の正解が半分より少ない。または、最後の 2 問を続けて間違えた。",
            "定着：最後の答えが正解で、ヒントなしで解けた日が " + RetainedGap + " 日以上あいて 2 日ある。",
            "できた：最後の答えが正解で、ヒントなしの正解が 2 問以上ある。",
            "練習中：上のどれでもない（ヒントを使えば解ける、まだ 1 問だけ、など）。",
            "予測が外れやすい：直近 5 回の予測のうち 3 回以上を確かめて、半分より多く外れた。",
            "復習の日：間違えた日・ヒントを使った日の次は 1 日後。全部ヒントなしで解けた日が続くと 3・7・14・30 日後に延びる（予定の日より前に解いても延びない）。",
            "数えるのは、1 問につき最初の答え合わせだけ。日数や問題数の区切りは、このゲームで決めた目安で、理解を保証するものではない。",
        };

        private StudyReport(DateTime today, IReadOnlyList<LessonReport> lessons, IReadOnlyList<StudyDay> totals)
        {
            Today = today; Lessons = lessons;
            var answers = totals.Where(d => d.Key.Kind == StudyKind.Exercise).ToList();
            TodayAnswers = answers.Where(d => d.Date == today).Sum(d => d.Attempts);
            Answers = answers.Sum(d => d.Attempts);
            Correct = answers.Sum(d => d.Correct);
            Clean = answers.Sum(d => d.Clean);
            StudiedDays = totals.Select(d => d.Date).Distinct().Count();
        }

        public DateTime Today { get; }
        /// <summary>教材ごと（最近使った順）。</summary>
        public IReadOnlyList<LessonReport> Lessons { get; }
        public int TodayAnswers { get; }
        public int Answers { get; }
        public int Correct { get; }
        public int Clean { get; }
        public int StudiedDays { get; }

        /// <summary>苦手な問題の種類（正解の割合が低い順）。</summary>
        public IReadOnlyList<ItemReport> Weak => Lessons.SelectMany(l => l.Items).Where(i => i.Level == Understanding.Weak)
            .OrderBy(i => (double)i.RecentCorrect / i.Recent).ThenByDescending(i => i.Attempts).ToList();
        public IReadOnlyList<LessonReport> WeakPredictions => Lessons.Where(l => l.PredictionWeak).ToList();
        /// <summary>復習の予定（日付の早い順。過ぎた分も残る）。</summary>
        public IReadOnlyList<ItemReport> Reviews => Lessons.SelectMany(l => l.Items).OrderBy(i => i.Due).ThenBy(i => i.Level).ToList();
        public IReadOnlyList<ItemReport> DueNow => Reviews.Where(i => i.Due <= Today).ToList();

        public static string LevelName(Understanding u) => u == Understanding.Weak ? "苦手" : u == Understanding.Learning ? "練習中" : u == Understanding.Solved ? "できた" : "定着";
        private static string D(DateTime d) => d.Month + "/" + d.Day;

        public static StudyReport Build(StudyLog log, DateTime today)
        {
            if (log == null) throw new ArgumentNullException(nameof(log));
            today = today.Date;
            var totals = log.Totals();
            var lessons = totals.GroupBy(d => d.Key.Lesson).Select(g =>
            {
                var items = g.Where(d => d.Key.Kind == StudyKind.Exercise).GroupBy(d => d.Key).OrderBy(x => x.Key.Item, StringComparer.Ordinal)
                    .Select(x => Judge(x.Key, x.ToList(), log.Events.Where(e => e.Key.Equals(x.Key)).ToList(), today)).ToList();
                var p = g.Where(d => d.Key.Kind == StudyKind.Prediction).ToList();
                var recent = Last(log.Events.Where(e => e.Key.Lesson == g.Key && e.Key.Kind == StudyKind.Prediction).ToList());
                return new LessonReport(g.Key, items, p.Sum(d => d.Attempts), p.Sum(d => d.Correct), recent.Count, recent.Count(e => e.Correct),
                    g.Where(d => d.Key.Kind == StudyKind.Experiment).Sum(d => d.Attempts), g.Max(d => d.Date));
            }).OrderByDescending(l => l.LastDate).ThenBy(l => l.Lesson, StringComparer.Ordinal).ToList();
            return new StudyReport(today, lessons, totals);
        }

        private static List<StudyEvent> Last(List<StudyEvent> e) => e.Skip(Math.Max(0, e.Count - StudyLog.KeepLast)).ToList();

        private static ItemReport Judge(StudyKey key, List<StudyDay> days, List<StudyEvent> events, DateTime today)
        {
            // 新しい 5 問は必ず 1 回ずつ残してある（StudyLog.Compact）。読み込んだまとめだけの分は、日ごとの数で補う
            var last = Last(events);
            int recent = last.Count, recentCorrect = last.Count(e => e.Correct);
            var lastDay = days[days.Count - 1];
            var lastCorrect = recent > 0 && last[recent - 1].Date >= lastDay.Date ? last[recent - 1].Correct : lastDay.Correct == lastDay.Attempts;
            if (recent == 0) { recent = lastDay.Attempts; recentCorrect = lastDay.Correct; }
            int attempts = days.Sum(d => d.Attempts), correct = days.Sum(d => d.Correct), clean = days.Sum(d => d.Clean), hints = days.Sum(d => d.Hints);
            var cleanDays = days.Where(d => d.Clean > 0).Select(d => d.Date).ToList();
            var gap = cleanDays.Count < 2 ? 0 : (cleanDays[cleanDays.Count - 1] - cleanDays[0]).Days;
            var lastTwoWrong = last.Count >= 2 && !last[last.Count - 1].Correct && !last[last.Count - 2].Correct;

            var level = recent >= 2 && recentCorrect * 2 < recent || lastTwoWrong ? Understanding.Weak
                : lastCorrect && gap >= RetainedGap ? Understanding.Retained
                : lastCorrect && clean >= 2 ? Understanding.Solved : Understanding.Learning;

            var why = new List<string> { "直近 " + recent + " 問で正解 " + recentCorrect + " 問（全部で " + attempts + " 問中 " + correct + " 問）" };
            if (lastTwoWrong) why.Add("最後の 2 問を続けて間違えた");
            else if (!lastCorrect) why.Add("最後の答えが間違いだった");
            why.Add(clean == 0 ? "ヒントなしの正解はまだ無い" : "ヒントなしの正解 " + clean + " 問" + (gap > 0 ? "（" + D(cleanDays[0]) + " と " + D(cleanDays[cleanDays.Count - 1]) + "：" + gap + " 日あけて解けた）" : ""));
            if (hints > 0) why.Add("見たヒント " + hints + " つ");
            var mistake = days.SelectMany(d => d.Mistakes).GroupBy(m => m.Key).Select(m => (m.Key, n: m.Sum(x => x.Value))).OrderByDescending(m => m.n).ThenBy(m => m.Key, StringComparer.Ordinal).FirstOrDefault();
            if (mistake.Key != null) why.Add("よくある間違い（" + mistake.n + " 回）：" + mistake.Key);

            var (due, dueWhy) = Schedule(days);
            return new ItemReport(key, level, why, due, dueWhy, attempts, correct, recent, recentCorrect);
        }

        private static (DateTime due, string why) Schedule(List<StudyDay> days)
        {
            var streak = 0;
            DateTime due = default, basis = default;
            foreach (var d in days)
            {
                if (d.Clean < d.Attempts) { streak = 0; basis = d.Date; due = d.Date.AddDays(Intervals[0]); continue; }
                if (streak > 0 && d.Date < due) continue; // 予定より前の復習では、間隔を延ばさない
                streak = Math.Min(streak + 1, Intervals.Count - 1);
                basis = d.Date;
                due = d.Date.AddDays(Intervals[streak]);
            }
            return (due, D(basis) + " に" + (streak == 0 ? "間違えたか、ヒントを使った" : "全部ヒントなしで解けた") + " → " + (due - basis).Days + " 日後");
        }
    }
}
