using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.Save;
using ILW.Study;
using NUnit.Framework;

namespace ILW.Tests.Pure.Study
{
    /// <summary>学習の履歴・判定・復習の予定・質問文（docs/PLATFORM_DESIGN.md §7.2・§8）。</summary>
    public class StudyTests
    {
        private const string L = "physics.electrostatics.gauss";
        private static readonly StudyKey Flux = new StudyKey(L, StudyKind.Exercise, "flux");
        private static readonly StudyKey Ball = new StudyKey(L, StudyKind.Exercise, "ball");
        private static readonly StudyKey Predict = new StudyKey(L, StudyKind.Prediction, "");
        private static readonly DateTimeOffset T0 = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.FromHours(9));

        private static StudyEvent E(double days, bool ok, int hints = 0, string mistake = null, StudyKey? key = null) => new StudyEvent(T0.AddDays(days), key ?? Flux, ok, mistake, hints);

        private static StudyLog Log(params StudyEvent[] events)
        {
            var log = new StudyLog();
            foreach (var e in events) log.Add(e);
            return log;
        }

        private static ItemReport Item(StudyLog log, double day = 0) => StudyReport.Build(log, T0.AddDays(day).Date).Lessons.Single().Items.Single();

        // ---------------- 保存 ----------------

        [Test]
        public void 書いて読むと同じ履歴になる()
        {
            var log = Log(E(0, false, 2, "選んだ値は \"r²\" で\n割っていない"), E(0.1, true), E(1, true, 0, null, Predict));
            log.AddExperiment(L, T0.Date);
            log.AddExperiment(L, T0.Date);
            for (var i = 0; i < 10; i++) log.Add(E(-60 + i * 0.01, i % 2 == 0, 1, "まちがい", Ball));
            log.Compact(T0.Date);
            var json = StudySerializer.ToJson(log);
            var back = StudySerializer.FromJson(json);
            Assert.AreEqual(json, StudySerializer.ToJson(back));
            Assert.AreEqual(log.Events.Count, back.Events.Count);
            for (var i = 0; i < log.Events.Count; i++) Assert.IsTrue(log.Events[i].SameAs(back.Events[i]), "記録 " + i);
            Assert.AreEqual(2, back.Days.Single(d => d.Key.Kind == StudyKind.Experiment).Attempts);
            Assert.AreEqual(2, back.Days.Single(d => d.Key.Equals(Ball)).Mistakes["まちがい"], "まとめた 5 問のうち間違いは 2 問");
        }

        [Test]
        public void 空の履歴も書いて読める()
        {
            Assert.IsTrue(StudySerializer.FromJson(StudySerializer.ToJson(new StudyLog())).IsEmpty);
        }

        [Test]
        public void 壊れた履歴は_理由をすべて集めて断る()
        {
            void Bad(string json, params string[] parts)
            {
                var e = Assert.Throws<SaveDataException>(() => StudySerializer.FromJson(json), json);
                foreach (var p in parts) StringAssert.Contains(p, e.Message);
            }
            const string head = "{\"format\": 1, \"app\": \"ILW study log\", ";
            Bad("{", "JSON");
            Bad("[]", "オブジェクト");
            Bad("{\"format\": 1, \"lessons\": {}}", "学習の履歴のファイルではない");
            Bad("{\"format\": 2, \"app\": \"ILW study log\", \"events\": [], \"days\": []}", "形式 2");
            Bad(head + "\"events\": [{\"at\": \"きのう\", \"lesson\": \"a\", \"kind\": \"exercise\", \"correct\": 1}, {\"lesson\": \"a\", \"kind\": \"dream\"}], \"days\": []}", "events[0]", "at は", "correct", "events[1]");
            Bad(head + "\"events\": [], \"days\": [{\"date\": \"2026-12-01\", \"lesson\": \"a\", \"kind\": \"exercise\", \"item\": \"x\", \"attempts\": 1, \"correct\": 2, \"clean\": 0, \"hints\": 0}]}", "days[0]", "0/2/1");
            Bad(head + "\"events\": [{\"at\": \"2026-12-01T00:00:00+09:00\", \"lesson\": \"a\", \"kind\": \"experiment\", \"correct\": true}], \"days\": []}", "実験は days");
        }

        private static string TempPath() => Path.Combine(Path.GetTempPath(), "ilw-study-" + Guid.NewGuid().ToString("N"), "study-log.json");

        [Test]
        public void ファイルに保存し_壊れていたら元を残して空から始め_読み込む前の控えを残す()
        {
            var path = TempPath();
            try
            {
                var store = new FileStudyStore(path);
                Assert.IsTrue(store.Load(out var none).IsEmpty);
                CollectionAssert.IsEmpty(none);
                store.Backup(); // まだ無くても困らない
                store.Save(Log(E(0, true)));
                store.Save(Log(E(0, true), E(1, false)));
                Assert.AreEqual(2, store.Load(out _).Events.Count);
                store.Backup();
                Assert.AreEqual(File.ReadAllText(path), File.ReadAllText(path + FileStudyStore.BackupSuffix));
                File.WriteAllText(path, "こわれた");
                Assert.IsTrue(store.Load(out var problems).IsEmpty);
                StringAssert.Contains("壊れていた", problems[0]);
                Assert.AreEqual("こわれた", File.ReadAllText(Directory.GetFiles(Path.GetDirectoryName(path), "*.broken-*").Single()));
            }
            finally { Directory.Delete(Path.GetDirectoryName(path), true); }
        }

        // ---------------- まとめる・足す ----------------

        [Test]
        public void 古い答えは日ごとにまとめ_合計と新しい5問は変わらない()
        {
            var log = new StudyLog();
            for (var i = 0; i < 40; i++) log.Add(E(-80 + i, i % 3 != 0, i % 2));
            for (var i = 0; i < 3; i++) log.Add(E(-70, false, 0, null, Ball));
            string Sum(StudyLog x) => string.Join("\n", x.Totals().Select(d => d.Date + " " + d.Key + " " + d.Attempts + d.Correct + d.Clean + d.Hints));
            var before = Sum(log);
            var last = log.Events.Where(e => e.Key.Equals(Flux)).Skip(35).ToList();
            log.Compact(T0.Date);
            Assert.AreEqual(before, Sum(log));
            CollectionAssert.AreEqual(last, log.Events.Where(e => e.Key.Equals(Flux)).ToList());
            Assert.AreEqual(3, log.Events.Count(e => e.Key.Equals(Ball)), "5 問以下はまとめない");
            log.Compact(T0.Date);
            Assert.AreEqual(before, Sum(log), "2 回まとめても同じ");
        }

        [Test]
        public void たくさん解いても_1回ずつの記録は上限までにおさまる()
        {
            var log = new StudyLog();
            for (var i = 0; i < StudyLog.MaxEvents + 700; i++) log.Add(E(i * 0.001, true));
            log.Compact(T0.AddDays(3).Date);
            Assert.AreEqual(StudyLog.MaxEvents, log.Events.Count);
            Assert.AreEqual(StudyLog.MaxEvents + 700, log.Totals().Sum(d => d.Attempts));
        }

        [Test]
        public void 読み込みは_同じ答えを2回数えず_ない答えだけ足す()
        {
            var a = Log(E(0, true), E(0, true), E(1, false));
            var b = StudySerializer.FromJson(StudySerializer.ToJson(a));
            b.Add(E(2, true));
            a.Merge(b);
            Assert.AreEqual(4, a.Events.Count);
            a.Merge(b);
            Assert.AreEqual(4, a.Events.Count);
            Assert.AreEqual(new[] { 0, 0, 1, 2 }, a.Events.Select(e => (e.At - T0).Days).ToArray());
        }

        [Test]
        public void まとめる前に書き出したものを_まとめた後に読み込んでも増えない()
        {
            var log = new StudyLog();
            for (var i = 0; i < 12; i++) log.Add(E(-50 + (i / 4) * 0.5, i % 2 == 0));
            log.AddExperiment(L, T0.Date);
            var old = StudySerializer.FromJson(StudySerializer.ToJson(log));
            log.Compact(T0.Date);
            log.Merge(old);
            Assert.AreEqual(12, log.Totals().Where(d => d.Key.Kind == StudyKind.Exercise).Sum(d => d.Attempts));
            Assert.AreEqual(1, log.Totals().Single(d => d.Key.Kind == StudyKind.Experiment).Attempts);
        }

        // ---------------- 判定 ----------------

        [Test]
        public void 判定には必ず根拠と復習の日が付く()
        {
            foreach (var log in new[] { Log(E(0, true)), Log(E(0, false)), Log(E(0, true, 3)), Log(E(0, false), E(0, false)), Log(E(0, true), E(4, true)) })
            {
                var i = Item(log);
                Assert.GreaterOrEqual(i.Reasons.Count, 2);
                StringAssert.Contains("直近", i.Reasons[0]);
                Assert.IsNotEmpty(i.DueReason);
                Assert.Greater(i.Due, T0.Date);
            }
            Assert.AreEqual(4, Enum.GetValues(typeof(Understanding)).Length);
            foreach (Understanding u in Enum.GetValues(typeof(Understanding)))
                Assert.IsTrue(StudyReport.Rules.Any(r => r.StartsWith(StudyReport.LevelName(u) + "：")), StudyReport.LevelName(u) + " の決め方が画面の文にある");
        }

        [Test]
        public void 正解率だけでなく_ヒントと間隔で理解を見る()
        {
            Assert.AreEqual(Understanding.Learning, Item(Log(E(0, true))).Level, "1 問だけ");
            Assert.AreEqual(Understanding.Learning, Item(Log(E(0, true, 1), E(0.1, true, 2), E(0.2, true, 1))).Level, "全部正解でも、ヒントが要る");
            Assert.AreEqual(Understanding.Solved, Item(Log(E(0, true), E(0.1, true))).Level);
            Assert.AreEqual(Understanding.Solved, Item(Log(E(0, true), E(2, true))).Level, "2 日あけただけ");
            Assert.AreEqual(Understanding.Retained, Item(Log(E(0, true), E(3, true))).Level, "3 日あけて解けた");
            Assert.AreEqual(Understanding.Learning, Item(Log(E(0, true), E(3, true), E(5, false))).Level, "定着のあと 1 回間違えた");
            Assert.AreEqual(Understanding.Weak, Item(Log(E(0, true), E(3, true), E(5, false), E(5.1, false))).Level, "続けて 2 問間違えた");
            Assert.AreEqual(Understanding.Learning, Item(Log(E(0, true), E(0.1, false))).Level, "ちょうど半分");
            Assert.AreEqual(Understanding.Weak, Item(Log(E(0, false), E(0.1, true), E(0.2, false))).Level);
            Assert.AreEqual(Understanding.Solved, Item(Log(E(0, false), E(0, false), E(1, true), E(1, true), E(1, true), E(1, true), E(1, true))).Level, "古い間違いは直近 5 問から外れる");
        }

        [Test]
        public void 根拠に_間違い方とヒントの数と間隔が出る()
        {
            var i = Item(Log(E(0, true), E(1, false, 2, "2 乗を忘れた"), E(2, false, 0, "単位"), E(3, false, 0, "2 乗を忘れた"), E(4, true)));
            var text = string.Join("\n", i.Reasons);
            StringAssert.Contains("直近 5 問で正解 2 問（全部で 5 問中 2 問）", text);
            StringAssert.Contains("よくある間違い（2 回）：2 乗を忘れた", text);
            StringAssert.Contains("見たヒント 2 つ", text);
            StringAssert.Contains("12/1 と 12/5：4 日あけて解けた", text);
        }

        [Test]
        public void 復習の間隔は_続けて解けると延び_間違えると1日後に戻る()
        {
            int Days(params StudyEvent[] e) => (Item(Log(e)).Due - T0.Date).Days;
            Assert.AreEqual(1, Days(E(0, false)));
            Assert.AreEqual(1, Days(E(0, true, 1)), "ヒントを使った");
            Assert.AreEqual(1, Days(E(0, true), E(0.1, false)), "その日に間違えた");
            Assert.AreEqual(3, Days(E(0, true)));
            Assert.AreEqual(3, Days(E(0, true), E(1, true), E(2, true)), "予定より前に解いても延びない");
            Assert.AreEqual(3 + 7, Days(E(0, true), E(3, true)));
            Assert.AreEqual(3 + 7 + 14, Days(E(0, true), E(3, true), E(10, true)));
            Assert.AreEqual(24 + 30, Days(E(0, true), E(3, true), E(10, true), E(24, true)));
            Assert.AreEqual(54 + 30, Days(E(0, true), E(3, true), E(10, true), E(24, true), E(54, true)), "30 日より延びない");
            Assert.AreEqual(4 + 1, Days(E(0, true), E(3, true), E(4, false)));
        }

        [Test]
        public void 今日までの復習と_苦手と_予測の外れを集める()
        {
            var log = Log(E(0, false), E(0, false), E(0, true, 0, null, Ball), E(0, false, 0, null, Predict), E(0, false, 0, null, Predict));
            Assert.IsFalse(StudyReport.Build(log, T0.Date).Lessons[0].PredictionWeak, "2 回だけでは決めない");
            log.Add(E(0.1, true, 0, null, Predict));
            var r = StudyReport.Build(log, T0.AddDays(1).Date);
            Assert.AreEqual(new[] { "flux" }, r.Weak.Select(i => i.Key.Item).ToArray());
            Assert.AreEqual(new[] { "flux" }, r.DueNow.Select(i => i.Key.Item).ToArray());
            Assert.AreEqual(1, r.WeakPredictions.Count);
            Assert.AreEqual((3, 1), (r.Answers, r.Correct), "予測は問題の数に入れない");
            Assert.AreEqual(0, r.TodayAnswers);
            Assert.AreEqual(0, StudyReport.Build(new StudyLog(), T0.Date).Lessons.Count);
        }

        // ---------------- 質問文 ----------------

        private static LessonDefinition Def() => new LessonDefinition(LessonId.Parse(L), "静電気", "ガウスの法則", "概要", new[] { "目標" }, new[] { new LessonTerm("電束", "説明") },
            new[] { new LessonFormula("ガウスの法則", "Φ = Q/ε0", "意味") }, new LessonSection[0], new ParameterText[0], new Dictionary<string, string>());

        private sealed class Fake : IExercise
        {
            public string KindId => "flux";
            public int Seed => 1;
            public string Prompt => "電束は？";
            public AnswerFormat Format => AnswerFormat.SingleChoice;
            public IReadOnlyList<ExerciseChoice> Choices => new[] { new ExerciseChoice("a", "113"), new ExerciseChoice("b", "226") };
            public int MatrixSize => 0;
            public bool[,] InitialMatrix => null;
            public object Data => null;
            public GradeResult Grade(Answer a) => new GradeResult(false, "不正解。正解は 113", new[] { "詳しい理由" });
        }

        [Test]
        public void まだ答えていない問題の質問文には_答えを入れず_ヒントを頼む()
        {
            var e = new Fake();
            var text = QuestionText.ForLesson(Def(), null, null, QuestionTopic.Exercise, new ExerciseState(e, Answer.Single("b"), null, new[] { "電気量を足す" }));
            StringAssert.Contains("答えは言わずに", text);
            StringAssert.Contains("電気量を足す", text);
            StringAssert.Contains("- 113\n- 226", text);
            StringAssert.Contains("【今、考えている答え】\n226", text);
            StringAssert.DoesNotContain("正解は", text);
            var graded = QuestionText.ForLesson(Def(), null, null, QuestionTopic.Exercise, new ExerciseState(e, Answer.Single("b"), e.Grade(null), new string[0]));
            StringAssert.Contains("間違えました", graded);
            StringAssert.Contains("不正解。正解は 113\n- 詳しい理由", graded);
            StringAssert.DoesNotContain("もう見たヒント", graded);
        }

        [Test]
        public void 教材の質問文には_設定と計算の結果と式が入る()
        {
            var snapshot = new LessonSnapshot(1, new Dictionary<string, ParameterValue>(), new object(), new[] { new CalculationStep("1. 電束", "Φ = 113") }, new Diagnostic[0]);
            var settings = new[] { new KeyValuePair<string, string>("電気量", "+1 nC") };
            var why = QuestionText.ForLesson(Def(), snapshot, settings, QuestionTopic.Why);
            foreach (var part in new[] { "静電気", "ガウスの法則", "電気量：+1 nC", "1. 電束：Φ = 113", "Φ = Q/ε0", "確かでない" }) StringAssert.Contains(part, why);
            StringAssert.Contains("使える条件", QuestionText.ForLesson(Def(), snapshot, settings, QuestionTopic.Formula));
            StringAssert.Contains("身近な例", QuestionText.ForLesson(Def(), snapshot, settings, QuestionTopic.Example));
            Assert.Throws<ArgumentNullException>(() => QuestionText.ForLesson(Def(), snapshot, settings, QuestionTopic.Exercise));
        }

        [Test]
        public void 復習の相談の文には_苦手の根拠と予定が入る()
        {
            var r = StudyReport.Build(Log(E(0, false, 0, "2 乗を忘れた"), E(0, false)), T0.Date);
            var text = QuestionText.ForPlan(r, k => "［" + k.Item + "］");
            StringAssert.Contains("- ［flux］：直近 2 問で正解 0 問", text);
            StringAssert.Contains("2 乗を忘れた", text);
            StringAssert.Contains("- 12/2　［flux］（苦手）", text);
            StringAssert.Contains("今は無い", QuestionText.ForPlan(StudyReport.Build(new StudyLog(), T0.Date), k => k.Item));
        }
    }
}
