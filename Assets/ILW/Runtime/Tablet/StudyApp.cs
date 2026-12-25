using System;
using System.Collections.Generic;
using System.Linq;
using ILW.LearningUI;
using ILW.Save;
using ILW.Study;
using UnityEngine;
using UnityEngine.UI;

namespace ILW.Tablet
{
    /// <summary>教材の名前・問題の種類の名前・部屋を調べる（Game Core が答える）。</summary>
    public interface IStudyInfo
    {
        string LessonTitle(string lesson);
        string ItemTitle(string lesson, string item);
        /// <summary>教材の問題の種類（分からなければ空）。</summary>
        IReadOnlyList<string> Items(string lesson);
        /// <summary>進み具合に残っている成績（履歴を付け始める前の分も入っている）。</summary>
        ExerciseScore Score(string lesson, string item);
        IReadOnlyList<string> SavedLessons { get; }
        /// <summary>教材のある部屋へ行けるか。</summary>
        bool CanGo(string lesson);
    }

    /// <summary>履歴の書き出し・読み込みの相手（Windows 版はフォルダ、Web 版はブラウザ）。</summary>
    public interface IStudyFiles
    {
        /// <summary>どこに書き出すかの説明。</summary>
        string Where { get; }
        /// <summary>読み込めるファイル（新しい順）。null なら、ファイルを選ぶ画面を出す（Web 版）。</summary>
        IReadOnlyList<string> Files();
        /// <summary>フォルダを開けるか。</summary>
        bool HasFolder { get; }
        void OpenFolder();
        void Export(string text, Action<string> notice);
        /// <summary>読む。file は <see cref="Files"/> の名前（選ぶ画面を出すときは null）。</summary>
        void Import(string file, Action<string> read, Action<string> notice);
    }

    /// <summary>
    /// 学習の記録のアプリ：まとめ・苦手・復習・データ。判定は <see cref="StudyReport"/>（純 C#）が行い、ここは根拠と一緒に見せるだけ。
    /// ボタンの名前：Study_tab_名前・Study_lesson_教材・Study_back・Study_go_番号・Study_ask・Study_export・Study_folder・Study_import(_番号)。
    /// </summary>
    public sealed class StudyApp : ITabletApp
    {
        public enum Page { Summary, Weak, Review, Data }

        private static readonly (Page page, string label)[] Pages = { (Page.Summary, "まとめ"), (Page.Weak, "苦手"), (Page.Review, "復習"), (Page.Data, "データ") };

        private readonly Func<StudyLog> log;
        private readonly Func<DateTime> today;
        private readonly IStudyInfo info;
        private readonly IStudyFiles files;
        private readonly Func<string, string> import;
        private readonly Dictionary<Page, Button> tabs = new Dictionary<Page, Button>();
        private RectTransform column;
        private ScrollRect scroll;
        private Text status;
        private string notice;
        private int goCount;

        /// <param name="import">書き出した文を履歴に足して、結果の文を返す。</param>
        public StudyApp(Func<StudyLog> log, Func<DateTime> today, IStudyInfo info, IStudyFiles files, Func<string, string> import)
        {
            this.log = log; this.today = today; this.info = info; this.files = files; this.import = import;
        }

        public const string AppId = "study";
        public string Id => AppId;
        public string Title => "学習の記録";
        public string Description => "理解の目安・苦手・復習の予定";

        /// <summary>「この教材の部屋へ行く」が押された（教材の ID）。</summary>
        public event Action<string> GoRequested;

        public Page Current { get; private set; }
        /// <summary>くわしく見ている教材（一覧なら null）。</summary>
        public string Lesson { get; private set; }
        public StudyReport Report { get; private set; }
        public QuestionDialog Question { get; private set; }
        public string PageText => string.Join("\n", column.GetComponentsInChildren<Text>().Select(UiKit.Plain));
        public string StatusText => UiKit.Plain(status);

        public void DrawIcon(RectTransform icon)
        {
            void Part(float x0, float y0, float x1, float y1, Color c) =>
                UiKit.CreatePanel("Part", icon, new Vector2(x0, y0), new Vector2(x1, y1), Vector2.zero, Vector2.zero, c);
            var paper = new Color(0.90f, 0.93f, 0.96f);
            Part(0.16f, 0.12f, 0.84f, 0.88f, paper);
            var bar = new Color(0.22f, 0.53f, 0.90f);
            Part(0.26f, 0.22f, 0.38f, 0.44f, bar);
            Part(0.44f, 0.22f, 0.56f, 0.58f, bar);
            Part(0.62f, 0.22f, 0.74f, 0.76f, bar);
        }

        public void Build(RectTransform content)
        {
            var w = UiKit.Pick(220f, 130f);
            var pad = UiKit.Pick(16f, 8f);
            var side = UiKit.CreateRect("Side", content, Vector2.zero, new Vector2(0, 1), new Vector2(pad, pad), new Vector2(pad + w, -pad));
            UiKit.MakeColumn(side, UiKit.Pick(8f, 5f));
            foreach (var (page, label) in Pages)
            {
                var p = page;
                tabs[p] = UiKit.Height(UiKit.Button(side, "Study_tab_" + p, label, () => Show(p), UiKit.Pick(24, 20)), UiKit.Pick(56f, 42f));
            }
            var foot = UiKit.Pick(44f, 34f);
            var area = UiKit.CreateRect("Area", content, Vector2.zero, Vector2.one, new Vector2(w + 2 * pad, foot + pad), new Vector2(-pad, -pad));
            UiKit.MakeColumn(area);
            column = UiKit.ScrollColumn(area, "StudyScroll", UiKit.Pick(12f, 8f));
            scroll = column.GetComponentInParent<ScrollRect>(true);
            status = UiKit.CreateText("Status", content, "", UiKit.Pick(20, 18), UiKit.WarningColor, TextAnchor.MiddleLeft,
                Vector2.zero, new Vector2(1, 0), new Vector2(w + 2 * pad, 4), new Vector2(-pad, foot));
            Question = new QuestionDialog(content);
        }

        public void Opened()
        {
            notice = null;
            Lesson = null;
            Show(Page.Summary);
        }

        public void Closed() => Question.Close();

        public bool Back()
        {
            if (Question.IsOpen) { Question.Close(); return true; }
            if (Lesson == null) return false;
            ShowLesson(null);
            return true;
        }

        public void Show(Page page)
        {
            Current = page;
            Lesson = null;
            notice = null;
            Rebuild();
        }

        /// <summary>教材 1 つをくわしく見る（null なら一覧）。</summary>
        public void ShowLesson(string lesson)
        {
            Current = Page.Summary;
            Lesson = lesson;
            Rebuild();
        }

        private void Rebuild()
        {
            for (var i = column.childCount - 1; i >= 0; i--)
            {
                var o = column.GetChild(i).gameObject;
                o.SetActive(false);
                UnityEngine.Object.Destroy(o);
            }
            goCount = 0;
            foreach (var kv in tabs) UiKit.SetSelected(kv.Value, kv.Key == Current);
            Report = StudyReport.Build(log(), today());
            if (Current == Page.Weak) WeakPage();
            else if (Current == Page.Review) ReviewPage();
            else if (Current == Page.Data) DataPage();
            else if (Lesson != null) LessonPage(Lesson);
            else SummaryPage();
            UiKit.SetWrapped(status, notice ?? "");
            scroll.verticalNormalizedPosition = 1f;
        }

        // ---------------- ページ ----------------

        private void SummaryPage()
        {
            var r = Report;
            Heading("これまで");
            if (log().IsEmpty) Line("まだ記録が無い。教材の練習問題を解くか、予測を実験で確かめると、ここに出る。");
            else
            {
                Line("今日 " + r.TodayAnswers + " 問　　これまで " + r.Answers + " 問（正解 " + r.Correct + "、そのうちヒントなし " + r.Clean + "）　　学んだ日 " + r.StudiedDays + " 日");
                Line("苦手 " + (r.Weak.Count + r.WeakPredictions.Count) + " つ　　今日までに復習したい問題 " + r.DueNow.Count + " つ");
            }
            if (r.Lessons.Count > 0) Heading("教材ごと（押すと、判定の根拠が出る）");
            foreach (var l in r.Lessons)
            {
                var id = l.Lesson;
                var levels = l.Items.Count == 0 ? "練習問題はまだ" : string.Join("・", l.Items.GroupBy(i => i.Level).OrderBy(g => g.Key).Select(g => StudyReport.LevelName(g.Key) + " " + g.Count()));
                UiKit.Height(UiKit.Button(column, "Study_lesson_" + id, info.LessonTitle(id) + "　—　" + levels, () => ShowLesson(id), UiKit.Pick(21, 18)), UiKit.Pick(46f, 40f));
            }
            var old = info.SavedLessons.Where(x => r.Lessons.All(l => l.Lesson != x)).ToList();
            if (old.Count == 0) return;
            Heading("記録を付け始める前に解いた教材");
            Line("日時が残っていないので、判定には使わない。もう一度解くと、上に出る。成績は消えていない。");
            Line(string.Join("\n", old.Select(x => "・" + info.LessonTitle(x) + "：" + ScoreText(info.Items(x).Select(i => info.Score(x, i))))));
        }

        private static string ScoreText(IEnumerable<ExerciseScore> scores)
        {
            var s = scores.ToList();
            return s.Sum(x => x.Attempts) + " 問中 " + s.Sum(x => x.Correct) + " 問正解";
        }

        private void LessonPage(string id)
        {
            var l = Report.Lessons.First(x => x.Lesson == id);
            var top = UiKit.Row(column, "LessonTop", UiKit.Pick(44f, 40f), 10f);
            UiKit.Button(top, "Study_back", "◀ 一覧へ", () => ShowLesson(null), 20);
            Go(top, id);
            Heading(info.LessonTitle(id));
            Line((l.Predictions == 0 ? "確かめた予測はまだ無い" : "確かめた予測 " + l.Predictions + " 回、当たり " + l.PredictionHits + " 回" + (l.PredictionWeak ? "（直近 " + l.RecentPredictions + " 回では " + l.RecentHits + " 回：外れやすい）" : ""))
                 + "　　実験で値を変えた回数 " + l.Experiments);
            foreach (var i in l.Items)
            {
                Card(info.ItemTitle(id, i.Key.Item) + "　" + Level(i.Level), i.Reasons.Concat(Before(i)).Concat(new[] { "次の復習の目安：" + Date(i.Due) + "（" + i.DueReason + "）" }));
            }
            var rest = info.Items(id).Where(x => l.Items.All(i => i.Key.Item != x)).ToList();
            if (rest.Count > 0) Line("まだ解いていない種類：" + string.Join("、", rest.Select(x => info.ItemTitle(id, x))));
        }

        /// <summary>履歴を付け始める前の成績（日時が無いので判定に使わない）。</summary>
        private IEnumerable<string> Before(ItemReport i)
        {
            var s = info.Score(i.Key.Lesson, i.Key.Item);
            int n = s.Attempts - i.Attempts, c = s.Correct - i.Correct;
            if (n > 0 && c >= 0 && c <= n) yield return "記録を付け始める前：" + n + " 問中 " + c + " 問正解（日時が無いので、判定には使わない）";
        }

        private void WeakPage()
        {
            Heading("苦手");
            var r = Report;
            if (r.Weak.Count + r.WeakPredictions.Count == 0) Line(r.Answers == 0 ? "まだ解いた問題が無い。" : "今の記録では、苦手と判定した問題は無い。");
            foreach (var i in r.Weak) Card(Name(i.Key) + "　" + Level(i.Level), i.Reasons, i.Key.Lesson);
            foreach (var l in r.WeakPredictions)
                Card(info.LessonTitle(l.Lesson) + "　予測が外れやすい", new[] { "直近 " + l.RecentPredictions + " 回の予測で当たり " + l.RecentHits + " 回（全部で " + l.Predictions + " 回中 " + l.PredictionHits + " 回）", "「4 比較」の理由を読んでから、値を 1 つだけ変えて予測し直すとよい。" }, l.Lesson);
            if (r.Answers == 0) return;
            UiKit.Height(UiKit.Button(column, "Study_ask", "この記録から、AI に相談する文を作る", Ask, 20), UiKit.Pick(46f, 40f));
        }

        private void ReviewPage()
        {
            var due = Report.DueNow;
            var later = Report.Reviews.Where(i => i.Due > Report.Today).Take(20).ToList();
            Heading("今日までに復習したい問題");
            if (due.Count == 0) Line(Report.Answers == 0 ? "まだ解いた問題が無い。" : "今日までの分は無い。");
            foreach (var i in due.Take(20))
                Card(Name(i.Key) + "　" + Level(i.Level), new[] { Date(i.Due) + (i.Due < Report.Today ? "（" + (Report.Today - i.Due).Days + " 日過ぎた）" : "（今日）"), i.DueReason }, i.Key.Lesson);
            if (due.Count > 20) Line("ほかに " + (due.Count - 20) + " つ");
            if (later.Count == 0) return;
            Heading("このあとの予定");
            Line(string.Join("\n", later.Select(i => "・" + Date(i.Due) + "　" + Name(i.Key) + "（" + i.DueReason + "）")));
        }

        private void DataPage()
        {
            Heading("判定の決め方");
            Line(string.Join("\n", StudyReport.Rules.Select(x => "・" + x)));
            Heading("記録の置き場所");
            Line("記録はこの端末の中だけにあり、どこにも送らない。" + files.Where);
            Line("書き出すのは学習の記録だけ（教材の続きの場所や、コード実験室のコードは入らない）。読み込むと、今の記録に足す。同じ答えは 2 回数えない。読み込む前の記録は控えを残す。");
            var row = UiKit.Row(column, "DataActions", UiKit.Pick(46f, 40f), 10f);
            UiKit.Button(row, "Study_export", "書き出す", () => files.Export(StudySerializer.ToJson(log()), Notice), 20);
            if (files.HasFolder) UiKit.Button(row, "Study_folder", "フォルダを開く", files.OpenFolder, 20);
            var list = files.Files();
            if (list == null) { UiKit.Button(row, "Study_import", "ファイルを選んで読み込む", () => Import(null), 20); return; }
            Line(list.Count == 0 ? "読み込めるファイルはまだ無い。ほかの端末で書き出したファイルは、上のフォルダに入れると、ここに出る。" : "読み込むファイル（新しい順）：");
            for (var i = 0; i < Math.Min(5, list.Count); i++)
            {
                var name = list[i];
                UiKit.Height(UiKit.Button(column, "Study_import_" + i, name, () => Import(name), 18), UiKit.Pick(40f, 38f));
            }
        }

        private void Import(string file) => files.Import(file, text => Notice(import(text)), Notice);

        /// <summary>お知らせを出して、画面を作り直す（件数や一覧が変わるため）。</summary>
        private void Notice(string text)
        {
            if (column == null) return;
            notice = text;
            Rebuild();
        }

        public void Ask() => Question.Open(new[] { ("plan", "復習の計画") }, "plan", _ => QuestionText.ForPlan(StudyReport.Build(log(), today()), Name));

        // ---------------- 部品 ----------------

        private string Name(StudyKey k) => info.LessonTitle(k.Lesson) + (k.Item == "" ? "の予測" : "：" + info.ItemTitle(k.Lesson, k.Item));
        private static string Date(DateTime d) => d.Month + "/" + d.Day;

        private static string Level(Understanding u) =>
            "<color=" + (u == Understanding.Weak ? "#FF8A7A" : u == Understanding.Learning ? "#FFC759" : u == Understanding.Solved ? "#7CC4FF" : "#7CE38C") + ">［" + StudyReport.LevelName(u) + "］</color>";

        private void Heading(string text) => UiKit.Label(column, "Heading", text, UiKit.Pick(26, 22), UiKit.SectionColor);
        private void Line(string text) => UiKit.SetWrapped(UiKit.Label(column, "Line", "", UiKit.Pick(20, 18), UiKit.TextColor), text);

        private void Card(string title, IEnumerable<string> lines, string goTo = null)
        {
            var card = UiKit.CreatePanel("Card", column, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.13f, 0.18f, 0.26f, 1f)).rectTransform;
            UiKit.MakeColumn(card, 6f, UiKit.Pick(14, 10));
            UiKit.SetWrapped(UiKit.Label(card, "CardTitle", "", UiKit.Pick(22, 19), UiKit.TextColor), title);
            UiKit.SetWrapped(UiKit.Label(card, "CardText", "", UiKit.Pick(18, 18), UiKit.SubTextColor), string.Join("\n", lines.Select(l => "・" + l)));
            if (goTo != null && info.CanGo(goTo)) Go(UiKit.Row(card, "CardActions", UiKit.Pick(40f, 38f)), goTo);
        }

        private void Go(Transform parent, string lesson)
        {
            if (!info.CanGo(lesson)) return;
            UiKit.Button(parent, "Study_go_" + goCount++, "この教材の部屋へ行く", () => GoRequested?.Invoke(lesson), 18);
        }
    }
}
