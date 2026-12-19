using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Game;
using ILW.Lab.Quiz;
using ILW.Lab.Runtime;
using ILW.Learning.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>
    /// 品質監査（docs/audit）の A の直し：回数の名前（T1）・光る行の無い処理の説明（T2）・LAB の一覧の成績（U1 は LabFlowTests）・
    /// 続きから再開（X1）・済んだ印と次の教材（X2）。
    /// </summary>
    [Timeout(600000)]
    public class LabAuditFixTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;
        private AlgoLessonPanel P => game.AlgoPanel;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            GameBootstrap.FacilityOverride = GameBootstrap.Facility.AlgorithmLab;
            GameBootstrap.SceneLoader = _ => { };
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.ReadDeviceInput = false;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;
            GameBootstrap.FacilityOverride = null;
            GameBootstrap.SceneLoader = name => SceneManager.LoadScene(name);
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        private void Press(string name)
        {
            var b = P.FindButton(name) ?? game.Menus.FindButton(name);
            Assert.IsNotNull(b, "ボタン " + name + " が画面にある");
            b.onClick.Invoke();
        }

        private void OpenFromTerminal(string room, string id)
        {
            game.UseTerminal(game.Lab.TerminalOf(room));
            Press("Pick_" + id);
            Assert.AreEqual(GameState.InLesson, game.States.State);
            Assert.AreEqual(id, P.Algorithm.Id);
        }

        [UnityTest]
        public IEnumerator 深さ優先探索の回数は辺を調べた回数で_操作の始まりの行の説明はソートの文でない()
        {
            OpenFromTerminal("graphs", "info.graph.dfs");
            P.SelectTab(AlgoLessonPanel.Tab.Code);
            yield return null;
            StringAssert.StartsWith("辺を調べた ", P.CountersText);
            StringAssert.DoesNotContain("交換", P.CountersText, "交換の無い教材に交換の回数を出さない");
            StringAssert.Contains("回目の操作の始まり", P.LineNoteText);
            StringAssert.DoesNotContain("確定", P.LineNoteText);
            game.CloseLesson();

            OpenFromTerminal("sorting", "info.sort.bubble");
            P.SelectTab(AlgoLessonPanel.Tab.Animation);
            yield return null;
            StringAssert.StartsWith("比較 0 回・交換 0 回", P.CountersText, "ソートは今までどおり");
        }

        [UnityTest]
        public IEnumerator 閉じて開き直すと_段階と書き方と例が前回の続きになる()
        {
            OpenFromTerminal("sorting", "info.sort.bubble");
            Assert.AreEqual(AlgoLessonPanel.Tab.Theory, P.CurrentTab, "初めては STEP 1 から");
            P.SelectTab(AlgoLessonPanel.Tab.Animation);
            Press("Var_early");
            Press("Ex_1");
            P.SelectTab(AlgoLessonPanel.Tab.Experiment);
            yield return null;
            game.CloseLesson();
            Assert.IsNotNull(game.Progress.Lesson(LessonId.Parse("info.sort.bubble")).State, "続きの場所を保存した");

            OpenFromTerminal("sorting", "info.sort.bubble");
            yield return null;
            Assert.AreEqual(AlgoLessonPanel.Tab.Experiment, P.CurrentTab);
            Assert.AreEqual("early", P.Variant);
            Assert.AreEqual(1, P.ExampleIndex);
            StringAssert.DoesNotContain("戻せなかった", P.SummaryText);
        }

        [UnityTest]
        public IEnumerator 戻せない保存は理由を出して最初から()
        {
            var id = LessonId.Parse("info.sort.bubble");
            game.Progress.Lesson(id).SetState(new Dictionary<string, ParameterValue>
            {
                [GameBootstrap.ResumeTabKey] = ParameterValue.Choice("Code"),
                [GameBootstrap.ResumeVariantKey] = ParameterValue.Choice("no-such-variant"),
                [GameBootstrap.ResumeExampleKey] = ParameterValue.Integer(0),
            });
            OpenFromTerminal("sorting", "info.sort.bubble");
            yield return null;
            Assert.AreEqual(AlgoLessonPanel.Tab.Theory, P.CurrentTab);
            StringAssert.Contains("前回の続きに戻せなかったので最初から始める：書き方 no-such-variant", P.SummaryText);
            Assert.IsNull(game.Progress.Lesson(id).State, "戻せない保存は消す");
        }

        [UnityTest]
        public IEnumerator すべての教材で_最後の書き方と例のSTEP4に戻れる()
        {
            var order = game.LabLessonOrder;
            Assert.AreEqual(28, order.Count, "LAB の教材は 28");
            CollectionAssert.AllItemsAreUnique(order);
            foreach (var id in order)
            {
                game.OpenAlgorithm(LessonId.Parse(id));
                var variant = P.Algorithm.VariantIds.Last();
                var example = P.ExampleCount - 1;
                Assert.IsTrue(P.Resume(AlgoLessonPanel.Tab.Code, variant, example, out var reason), id + "：" + reason);
                game.CloseLesson();
                yield return null;
                game.OpenAlgorithm(LessonId.Parse(id));
                Assert.AreEqual(AlgoLessonPanel.Tab.Code, P.CurrentTab, id);
                Assert.AreEqual(variant, P.Variant, id);
                Assert.AreEqual(example, P.ExampleIndex, id);
                StringAssert.DoesNotContain("戻せなかった", P.SummaryText, id);
                game.CloseLesson();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator テストの全種類で正解すると済みになり_一覧と案内板に出る_次の教材へ進める()
        {
            var id = LessonId.Parse("info.sort.bubble");
            StringAssert.Contains("済み 0/5", game.Lab.GuideText.text, "始めから案内板に済んだ数が出ている");
            StringAssert.DoesNotContain("済み", game.Lab.GuideText.text.Split((char)10).First(l => l.Contains("図書館")), "教材の無い研究室には出さない");
            OpenFromTerminal("sorting", "info.sort.bubble");
            P.SelectTab(AlgoLessonPanel.Tab.Quiz);
            yield return null;
            var next = game.NextLabLesson("info.sort.bubble");
            Assert.AreEqual("info.sort.selection", next, "同じ研究室の一覧の次");
            Assert.IsNotNull(P.FindButton("Quiz_NextLesson"));
            game.CloseLesson();

            foreach (var k in QuizKinds.All.Take(QuizKinds.All.Length - 1)) game.Progress.Lesson(id).Record(k, true);
            Assert.IsFalse(game.IsLabLessonDone(id), "1 種類足りない");
            StringAssert.Contains("理解度テスト：5/6 種類で正解", game.RecordText(id));
            game.Progress.Lesson(id).Record(QuizKinds.All.Last(), false);
            Assert.IsFalse(game.IsLabLessonDone(id), "不正解では済みにならない");
            game.Progress.Lesson(id).Record(QuizKinds.All.Last(), true);
            Assert.IsTrue(game.IsLabLessonDone(id));
            StringAssert.Contains("★ 済み", game.RecordText(id));
            game.RefreshLabGuide();
            StringAssert.Contains("済み 1/5", game.Lab.GuideText.text);

            // 研究室の最後の教材から、次の研究室の最初の教材へ
            var order = game.LabLessonOrder;
            var lastSort = order.Last(x => x.StartsWith("info.sort."));
            var after = game.NextLabLesson(lastSort);
            Assert.AreEqual(order[order.ToList().IndexOf(lastSort) + 1], after);
            game.OpenAlgorithm(LessonId.Parse(lastSort));
            P.SelectTab(AlgoLessonPanel.Tab.Quiz);
            Press("Quiz_NextLesson");
            yield return null;
            Assert.AreEqual(GameState.InLesson, game.States.State);
            Assert.AreEqual(after, P.Algorithm.Id, "次の研究室の教材が開いた");
            game.CloseLesson();

            // 最後の教材には「次」が無い
            game.OpenAlgorithm(LessonId.Parse(order.Last()));
            P.SelectTab(AlgoLessonPanel.Tab.Quiz);
            yield return null;
            Assert.IsNull(P.FindButton("Quiz_NextLesson"));
            Assert.IsNull(game.NextLabLesson(order.Last()));
        }
    }
}
