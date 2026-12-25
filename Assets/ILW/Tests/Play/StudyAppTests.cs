using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Assessment;
using ILW.ExperimentUI;
using ILW.Experiments;
using ILW.Game;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.Save;
using ILW.Study;
using ILW.Tablet;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace ILW.Tests.Play
{
    /// <summary>学習の履歴・ゲームパッドの「学習の記録」・AI への質問文（docs/PLATFORM_DESIGN.md §7.2・§8）。</summary>
    [Timeout(600000)]
    public class StudyAppTests
    {
        private static readonly LessonId Gauss = LessonId.Parse("physics.electrostatics.gauss");
        private GameBootstrap game;
        private HashSet<GameObject> before;
        private MemorySaveStore save;
        private MemoryStudyStore study;
        private DateTimeOffset now;
        private Func<ISaveStore> oldSave;
        private readonly List<string> loaded = new List<string>();

        private IEnumerator Create(GameBootstrap.Facility facility, bool touch = false)
        {
            TouchControls.ForceTouch = touch;
            TouchControls.ScreenOverride = new Vector2Int(1280, 720);
            GameBootstrap.FacilityOverride = facility;
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.ReadDeviceInput = false;
            yield return null;
            if (game.States.State == GameState.Title) game.StartGame();
            yield return null;
        }

        private IEnumerator Clean()
        {
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            save = new MemorySaveStore();
            study = new MemoryStudyStore();
            oldSave = GameBootstrap.SaveStoreFactory;
            GameBootstrap.SaveStoreFactory = () => save;
            GameBootstrap.StudyStoreFactory = () => study;
            now = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.FromHours(9));
            GameBootstrap.Clock = () => now;
            loaded.Clear();
            GameBootstrap.SceneLoader = n => loaded.Add(n);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;
            TouchControls.ForceTouch = null;
            TouchControls.ScreenOverride = null;
            UiKit.SmallScreen = false;
            GameBootstrap.FacilityOverride = null;
            GameBootstrap.NextArrival = GameBootstrap.Arrival.Default;
            GameBootstrap.NextDestination = null;
            GameBootstrap.SaveStoreFactory = oldSave;
            GameBootstrap.StudyStoreFactory = null;
            GameBootstrap.Clock = () => DateTimeOffset.Now;
            GameBootstrap.SceneLoader = n => SceneManager.LoadScene(n);
            TextClipboard.Writer = null;
            yield return Clean();
        }

        private void Press(string name)
        {
            var b = game.Tablet.FindButton(name);
            Assert.IsNotNull(b, "ボタン " + name + " がゲームパッドにある");
            b.onClick.Invoke();
        }

        private void PressLesson(string name)
        {
            var b = game.LessonPanel.FindButton(name);
            Assert.IsNotNull(b, "ボタン " + name + " が教材画面にある");
            b.onClick.Invoke();
        }

        private LabView OpenGauss()
        {
            game.GoToFloor(2);
            game.UseTerminal(game.EM.Terminals.First(t => game.EM.VisibleFloor == 2 && t.gameObject.activeInHierarchy));
            game.OpenLesson(Gauss);
            return (LabView)game.LessonPanel.View;
        }

        /// <summary>今の問題に答える。</summary>
        private void Answer(ExercisePanel p, bool right, int hints = 0)
        {
            var e = (SingleChoice)p.Current;
            for (var i = 0; i < hints; i++) p.ShowHint();
            p.ToggleChoice(right ? e.Correct : e.Choices.First(c => c.Id != e.Correct).Id);
            p.Check();
        }

        [UnityTest]
        public IEnumerator 解いた問題_予測_実験が履歴に残り_進み具合の形は変わらない()
        {
            yield return Create(GameBootstrap.Facility.EMBuilding);
            var v = OpenGauss();
            v.SelectStep(ExperimentStep.Predict);
            v.Choose(v.Task.Correct);
            v.Commit();
            Assert.AreEqual(0, game.StudyLog.Events.Count, "確かめるまでは記録しない");
            v.ApplyPrediction();
            Assert.AreEqual(1, game.StudyLog.Events.Count);
            Assert.AreEqual(StudyKind.Prediction, game.StudyLog.Events[0].Key.Kind);
            Assert.IsTrue(game.StudyLog.Events[0].Correct);

            v.SetExerciseMode(true);
            Answer(v.Exercises, false, 2);
            Answer(v.Exercises, true);
            Assert.AreEqual(2, game.StudyLog.Events.Count, "数えるのは最初の答え合わせだけ");
            var e = game.StudyLog.Events[1];
            Assert.AreEqual((false, 2, v.Exercises.Current.KindId, Gauss.Value), (e.Correct, e.Hints, e.Key.Item, e.Key.Lesson));
            Assert.AreEqual(1, StudySerializer.FromJson(study.Json).Events.Count(x => x.Key.Kind == StudyKind.Exercise), "答えたらすぐ保存する");
            game.CloseLesson();
            Assert.Greater(StudySerializer.FromJson(study.Json).Days.Single(d => d.Key.Kind == StudyKind.Experiment).Attempts, 0, "実験の回数は閉じるときに保存する");
            StringAssert.DoesNotContain("hints", save.Json);
            Assert.AreEqual(1, ProgressSerializer.FromJson(save.Json).Lesson(Gauss).Exercises.Values.Sum(s => s.Attempts));
        }

        [UnityTest]
        public IEnumerator 前の版の成績だけがあるとき_消さずに見せて_判定には使わない()
        {
            var old = new ProgressRecord();
            for (var i = 0; i < 4; i++) old.Lesson(Gauss).Record("flux", i > 0);
            save.Json = ProgressSerializer.ToJson(old);
            yield return Create(GameBootstrap.Facility.EMBuilding);
            game.OpenTablet();
            Press("TabletApp_study");
            StringAssert.Contains("ガウスの法則：4 問中 3 問正解", game.StudyApp.PageText);
            StringAssert.Contains("成績は消えていない", game.StudyApp.PageText);
            game.CloseTablet();

            var v = OpenGauss();
            v.SetExerciseMode(true);
            v.Exercises.Start("flux", 5);
            Answer(v.Exercises, true);
            game.CloseLesson();
            game.OpenTablet();
            Press("TabletApp_study");
            Press("Study_lesson_" + Gauss.Value);
            StringAssert.Contains("記録を付け始める前：4 問中 3 問正解", game.StudyApp.PageText);
            StringAssert.Contains("直近 1 問で正解 1 問", game.StudyApp.PageText);
            Assert.IsTrue(game.Tablet.Back(), "Esc で一覧に戻る");
            Assert.IsNull(game.StudyApp.Lesson);
            Assert.IsFalse(game.Tablet.Back());
        }

        [UnityTest]
        public IEnumerator 苦手と復習を根拠つきで出し_部屋へ行ける()
        {
            var log = new StudyLog();
            for (var i = 0; i < 3; i++) log.Add(new StudyEvent(now.AddDays(-2).AddMinutes(i), new StudyKey(Gauss.Value, StudyKind.Exercise, "ball"), false, "面積の比をかけた", 1));
            log.Add(new StudyEvent(now.AddDays(-9), new StudyKey("info.sort.bubble", StudyKind.Exercise, "predict"), true));
            study.Json = StudySerializer.ToJson(log);
            foreach (var touch in new[] { false, true })
            {
                yield return Create(GameBootstrap.Facility.Campus, touch);
                game.OpenTablet();
                Press("TabletApp_study");
                yield return null;
                StringAssert.Contains("苦手 1 つ", game.StudyApp.PageText);
                Press("Study_tab_Weak");
                yield return null;
                var text = game.StudyApp.PageText;
                foreach (var part in new[] { "ガウスの法則", "［苦手］", "直近 3 問で正解 0 問", "よくある間違い（3 回）：面積の比をかけた" }) StringAssert.Contains(part, text);
                Press("Study_ask");
                Assert.IsTrue(game.StudyApp.Question.IsOpen);
                StringAssert.Contains("面積の比をかけた", game.StudyApp.Question.Text);
                Assert.IsTrue(game.Tablet.Back(), "Esc は質問文の画面だけを閉じる");
                Press("Study_tab_Review");
                yield return null;
                StringAssert.Contains("1 日過ぎた", game.StudyApp.PageText);
                StringAssert.Contains("処理結果の予測", game.StudyApp.PageText, "LAB の外でも、LAB の問題の種類の名前が出る");
                Press("Study_tab_Data");
                yield return null;
                foreach (var rule in StudyReport.Rules) StringAssert.Contains(rule, game.StudyApp.PageText);
                Press("Study_tab_Weak");
                Press("Study_go_0");
                Assert.AreEqual("em.2.room", GameBootstrap.NextDestination, "教材のある階の部屋へ");
                GameBootstrap.NextDestination = null;
                GameBootstrap.NextArrival = GameBootstrap.Arrival.Default;
                yield return Clean();
            }
        }

        [UnityTest]
        public IEnumerator どの教材にも行ける部屋がある()
        {
            yield return Create(GameBootstrap.Facility.Campus);
            foreach (var l in game.Catalog.Lessons)
                Assert.IsNotNull(game.PlaceOfLesson(l.Id.Value), l.Id + " の部屋");
            Assert.AreEqual("lab.sorting", game.PlaceOfLesson("info.sort.bubble"));
            Assert.IsNull(game.PlaceOfLesson("no.such.lesson"));
        }

        [UnityTest]
        public IEnumerator 書き出して_空の端末で読み込むと同じ記録になる()
        {
            var folder = Path.Combine(Path.GetTempPath(), "ilw-export-" + Guid.NewGuid().ToString("N"));
            try
            {
                yield return Create(GameBootstrap.Facility.Campus);
                var key = new StudyKey(Gauss.Value, StudyKind.Exercise, "ball");
                game.StudyLog.Add(new StudyEvent(now, key, true));
                game.StudyLog.Add(new StudyEvent(now.AddDays(1), key, false, "理由"));
                var files = new FolderStudyFiles(folder);
                string message = null;
                CollectionAssert.IsEmpty(files.Files());
                files.Export(StudySerializer.ToJson(game.StudyLog), m => message = m);
                StringAssert.Contains("書き出した", message);
                var name = files.Files().Single();
                string text = null;
                files.Import(name, t => text = t, m => Assert.Fail(m));
                StringAssert.Contains("0 件増えた", game.ImportStudy(text), "同じ記録を読んでも増えない");
                yield return Clean();

                study = new MemoryStudyStore();
                yield return Create(GameBootstrap.Facility.Campus);
                StringAssert.Contains("2 件増えた", game.ImportStudy(text));
                Assert.AreEqual(text, study.Json);
                Assert.IsNotNull(study.BackupJson, "読み込む前の控えを残す");
                StringAssert.Contains("今の記録は変えていない", game.ImportStudy("{}"));
                Assert.AreEqual(text, study.Json);
                files.Import("無いファイル.json", t => Assert.Fail("読めないはず"), m => message = m);
                StringAssert.Contains("読めなかった", message);
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        [UnityTest]
        public IEnumerator 教材画面の質問文は_今の設定と問題から作り_コピーできる()
        {
            string copied = null;
            foreach (var touch in new[] { false, true })
            {
                yield return Create(GameBootstrap.Facility.EMBuilding, touch);
                TextClipboard.Writer = (t, done) => { copied = t; done(true); };
                var v = OpenGauss();
                PressLesson("AskButton");
                var q = game.LessonPanel.Question;
                Assert.AreEqual("Why", q.Topic);
                StringAssert.Contains(game.Session.Snapshot.Steps[0].Detail, q.Text);
                StringAssert.Contains("【今の設定】", q.Text);
                Assert.IsNull(game.LessonPanel.FindButton("Ask_topic_Exercise"), "問題を出す前は、問題の質問は選べない");
                PressLesson("Ask_topic_Formula");
                StringAssert.Contains(game.Session.Definition.Formulas[0].Expression, q.Text);
                Assert.IsTrue(game.LessonPanel.Back());
                Assert.IsFalse(game.LessonPanel.Back());

                v.SetExerciseMode(true);
                PressLesson("AskButton");
                Assert.AreEqual("Exercise", q.Topic);
                StringAssert.Contains(v.Exercises.Current.Prompt, q.Text);
                StringAssert.Contains("答えは言わずに", q.Text);
                PressLesson("Ask_copy");
                Assert.AreEqual(q.Text, copied);
                StringAssert.Contains("コピーしました", q.StatusText);
                q.Close();
                Answer(v.Exercises, false);
                PressLesson("AskButton");
                StringAssert.Contains("間違えました", q.Text);
                StringAssert.Contains(v.Exercises.LastGrade.Summary, q.Text);
                q.Close();
                game.CloseLesson();
                yield return Clean();
            }
        }

        [UnityTest]
        public IEnumerator どの教材でも質問文を作れる()
        {
            yield return Create(GameBootstrap.Facility.Campus);
            foreach (var def in game.Catalog.Lessons)
            {
                var s = LessonSession.Start(game.Catalog.Registry, def, new LessonContext());
                foreach (QuestionTopic t in Enum.GetValues(typeof(QuestionTopic)))
                {
                    if (t == QuestionTopic.Exercise) continue;
                    var text = QuestionText.ForLesson(def, s.Snapshot, s.Feature<ISettingsText>()?.SettingsText(), t);
                    StringAssert.Contains(def.Title, text);
                    Assert.Less(text.Length, 6000, def.Id + " の質問文が長すぎる");
                }
                foreach (var k in s.Feature<IAssessable>().ExerciseKinds)
                    StringAssert.Contains("答えは言わずに", QuestionText.ForLesson(def, s.Snapshot, null, QuestionTopic.Exercise, new ExerciseState(s.Feature<IAssessable>().CreateExercise(k.Id, 3), null, null, null)));
                s.End();
            }
        }

        [UnityTest]
        public IEnumerator LABの教材でも_成績が履歴に残り_質問文を作れる()
        {
            yield return Create(GameBootstrap.Facility.AlgorithmLab);
            game.UseTerminal(game.Lab.TerminalOf("sorting"));
            game.OpenAlgorithm(LessonId.Parse("info.sort.bubble"));
            var p = game.AlgoPanel;
            p.FindButton("AskButton").onClick.Invoke();
            StringAssert.Contains("```c", p.AskDialog.Text);
            Assert.IsTrue(p.Back());
            p.SelectTab(ILW.Lab.Runtime.AlgoLessonPanel.Tab.Quiz);
            yield return null;
            p.FindButton("AskButton").onClick.Invoke();
            Assert.AreEqual("quiz", p.AskDialog.Topic);
            StringAssert.Contains(p.Question.Prompt, p.AskDialog.Text);
            StringAssert.Contains("答えは言わずに", p.AskDialog.Text);
            StringAssert.DoesNotContain(p.Question.CorrectChoice.Reason, p.AskDialog.Text);
            p.Back();
            p.Answer(p.Question.CorrectChoice.Id);
            var e = game.StudyLog.Events.Single();
            Assert.AreEqual(("info.sort.bubble", true), (e.Key.Lesson, e.Correct));
            p.OpenQuestion();
            StringAssert.Contains(p.Question.CorrectChoice.Reason, p.AskDialog.Text);
        }
    }
}
