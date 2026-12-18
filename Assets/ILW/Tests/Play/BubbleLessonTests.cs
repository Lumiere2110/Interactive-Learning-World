using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Algo.Sorting;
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
    /// ALGORITHM LAB の最初の教材「バブルソート」（Phase 3）：ソート研究室の端末から開き、5 段階を操作する。
    /// 表示（3D の棒・2D の表・コードの行）が、エンジンの記録した状態とイベントどおりであることを確かめる。
    /// </summary>
    [Timeout(120000)]
    public class BubbleLessonTests
    {
        private const float Dt = 1f / 60f;
        private GameBootstrap game;
        private HashSet<GameObject> before;
        private AlgoLessonPanel P => game.AlgoPanel;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = Dt;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            GameBootstrap.FacilityOverride = GameBootstrap.Facility.AlgorithmLab;
            GameBootstrap.SceneLoader = _ => { };
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.ReadDeviceInput = false;
            yield return null;
            // ソート研究室の端末から選んで開く
            game.UseTerminal(game.Lab.TerminalOf("sorting"));
            game.Menus.FindButton("Pick_" + BubbleSort.Id).onClick.Invoke();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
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

        /// <summary>3D の棒が、記録の位置 k の状態どおりか（動きが終わった後）。</summary>
        private void AssertDeviceMatches(Trace t, int k)
        {
            var s = t.StateAt(k);
            var d = P.Device;
            Assert.AreEqual(s.Count, d.Count);
            for (var i = 0; i < s.Count; i++)
            {
                Assert.AreEqual(s[i], d.ValueAt(i), "位置 " + i + " の値");
                Assert.AreEqual(s[i].ToString(), d.LabelAt(i));
                Assert.AreEqual(s[i] / (float)t.Initial.Values.Max() * ArrayDevice.MaxBarHeight, d.BarHeightAt(i), 1e-4f, "棒の高さは値に比例（最初のデータの最大値が最大の高さ）");
                Assert.AreEqual(d.SlotX(i), d.BarLocalPosition(i).x, 1e-4f, "棒は自分の位置にある");
                Assert.AreEqual(s.IsFixed(i), d.RoleAt(i) == BarRole.Fixed, "確定の表示");
            }
        }

        [Test]
        public void ソート研究室の端末からバブルソートを開くと_理論のタブから始まり5段階のタブがある()
        {
            Assert.AreEqual(GameState.InLesson, game.States.State);
            Assert.IsTrue(P.IsOpen);
            Assert.AreEqual("バブルソート", P.Title);
            Assert.AreEqual(AlgoLessonPanel.Tab.Theory, P.CurrentTab);
            foreach (var tab in new[] { "Theory", "Animation", "Experiment", "Code", "Quiz" }) Assert.IsNotNull(P.FindButton("Tab_" + tab), tab);
            Assert.IsNull(P.FindButton("Play_Toggle"), "理論のタブには再生の操作は無い");
            var texts = string.Join("\n", P.GetComponentsInChildren<UnityEngine.UI.Text>().Select(t => UI.Plain(t)));
            foreach (var heading in new[] { "定義", "使用目的", "基本原理", "処理の流れ", "前提条件", "適用範囲", "メリット", "デメリット", "計算量", "具体例" })
                StringAssert.Contains(heading, texts, heading);
            // 具体例の回数はエンジンの結果（5, 1, 4, 2, 8：基本形は比較 10 回、途中で終わる形は 9 回、交換はどちらも 4 回）
            StringAssert.Contains("比較 10 回・交換 4 回（パス 4 回）", texts);
            StringAssert.Contains("比較 9 回・交換 4 回（パス 3 回）", texts);
            Assert.AreSame(game.Lab.TerminalOf("sorting"), game.PresentingTerminal);
        }

        [UnityTest]
        public IEnumerator アニメーション_1歩ずつ進めると3Dの棒と2Dの表と説明が記録どおり_戻すと前の状態()
        {
            Press("Tab_Animation");
            var t = P.Player.Trace;
            CollectionAssert.AreEqual(new[] { 5, 1, 4, 2, 8 }, t.Initial.Values.ToArray());
            AssertDeviceMatches(t, 0);
            for (var k = 1; k <= t.Length; k++)
            {
                Press("Play_Step");
                Assert.AreEqual(k, P.Player.Position);
                P.Device.Animate(1f); // 入れ替えの動きを終わらせる
                AssertDeviceMatches(t, k);
                var e = t.EventAt(k);
                if (e.Kind == EventKind.Compare)
                {
                    Assert.AreEqual(BarRole.Compared, P.Device.RoleAt(e.A));
                    Assert.IsTrue(P.Device.MarkerShown(e.B), "比べている棒の上に▼");
                }
                StringAssert.Contains(Narration.Describe(P.Content, t, k), P.NarrationText);
                StringAssert.Contains("比較 " + t.CountersAt(k).Comparisons + " 回・交換 " + t.CountersAt(k).Swaps + " 回", P.CountersText);
            }
            yield return null;
            Press("Play_Back");
            AssertDeviceMatches(t, t.Length - 1);
            Press("Play_Reset");
            Assert.AreEqual(0, P.Player.Position);
            AssertDeviceMatches(t, 0);
        }

        [UnityTest]
        public IEnumerator 入れ替えは弧を描いて動き_動き終わるとちょうど記録の位置に来る()
        {
            Press("Tab_Animation");
            var t = P.Player.Trace;
            var swapAt = t.Events.ToList().FindIndex(e => e.Kind == EventKind.Swap) + 1;
            P.Player.JumpTo(swapAt - 1);
            Press("Play_Step");
            Assert.IsTrue(P.Device.IsAnimating, "1 歩進んだ入れ替えには動きを付ける");
            P.Device.Animate(P.Device.SwapSeconds * 0.5f);
            var e = t.EventAt(swapAt);
            var lift = Mathf.Max(P.Device.BarLocalPosition(e.A).y, P.Device.BarLocalPosition(e.B).y);
            Assert.Greater(lift, ArrayDevice.BaseY + 0.3f, "途中では持ち上がっている（弧）");
            P.Device.Animate(1f);
            Assert.IsFalse(P.Device.IsAnimating);
            AssertDeviceMatches(t, swapAt);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 再生すると時間とともに進み_速さを上げると速く進む()
        {
            Press("Tab_Animation");
            Press("Play_Toggle");
            Assert.IsTrue(P.Player.IsPlaying);
            for (var i = 0; i < 60; i++) yield return null; // 1 秒
            var slow = P.Player.Position;
            Assert.Greater(slow, 0);
            Press("Play_Reset");
            Press("Play_Faster");
            Press("Play_Faster");
            Assert.AreEqual(4f, P.Player.Speed);
            Press("Play_Toggle");
            for (var i = 0; i < 60; i++) yield return null;
            Assert.Greater(P.Player.Position, slow, "4 倍なら同じ時間で多く進む");
        }

        [UnityTest]
        public IEnumerator 操作実験_データの数と初期状態と値を変えられ_途中で終わる形は整列済みをn減1回で終える()
        {
            Press("Tab_Experiment");
            Assert.AreEqual(P.Content.DefaultSize, P.ExperimentInput.Length);
            Press("Size_Plus");
            Assert.AreEqual(P.Content.DefaultSize + 1, P.ExperimentInput.Length);
            for (var i = 0; i < 30; i++) Press("Size_Plus");
            Assert.AreEqual(P.Content.MaxSize, P.ExperimentInput.Length, "上限で止まる");
            Press("Init_Sorted");
            CollectionAssert.IsOrdered(P.ExperimentInput);
            Press("Var_early");
            Assert.AreEqual("early", P.Variant);
            P.Player.JumpTo(P.Player.Trace.Length);
            Assert.AreEqual(P.Content.MaxSize - 1, P.Player.Trace.Totals.Comparisons);
            Press("Var_basic");
            P.Player.JumpTo(P.Player.Trace.Length);
            var n = P.Content.MaxSize;
            Assert.AreEqual(n * (n - 1) / 2, P.Player.Trace.Totals.Comparisons);

            // 位置 2 の値を変える
            Press("Cell_2");
            var old = P.ExperimentInput[2];
            Press(old < 90 ? "Val_Plus10" : "Val_Minus10");
            Assert.AreEqual(old < 90 ? old + 10 : old - 10, P.ExperimentInput[2]);
            Assert.AreEqual(0, P.Player.Position, "変えたら最初から");
            Assert.AreEqual(P.ExperimentInput[2], P.Device.ValueAt(2));
            yield return null;
        }

        [UnityTest]
        public IEnumerator プログラミング_今の処理の行が光り_行の説明と変数の値が出る()
        {
            Press("Tab_Code");
            var code = P.CurrentCode;
            var t = P.Player.Trace;
            var cmpAt = t.Events.ToList().FindIndex(e => e.Kind == EventKind.Compare) + 1;
            P.Player.JumpTo(cmpAt);
            Assert.AreEqual(code.Mark("cmp").Line, P.HighlightedLine, "比較の処理では if の行が光る");
            StringAssert.Contains("条件分岐", P.LineNoteText);
            var e = t.EventAt(cmpAt);
            StringAssert.Contains("i = " + e.Vars["i"], P.VariablesText);
            StringAssert.Contains("j = " + e.Vars["j"], P.VariablesText);
            var fixAt = t.Events.ToList().FindIndex(x => x.Kind == EventKind.Fix) + 1;
            P.Player.JumpTo(fixAt);
            Assert.AreEqual(-1, P.HighlightedLine, "確定はコードの行に対応しない");
            Press("Line_" + code.Lines.ToList().FindIndex(l => l.Contains("tmp = a[j];")));
            StringAssert.Contains("データの更新", P.LineNoteText);
            Press("Var_early");
            Assert.IsNotNull(P.CurrentCode.Mark("stop"), "途中で終わる形のコードに切り替わる");
            yield return null;
        }

        [UnityTest]
        public IEnumerator 理解度テスト_6種類を出せて_答えると記録され_間違えると両方の理由が出る()
        {
            Press("Tab_Quiz");
            foreach (var kind in QuizKinds.All)
            {
                Press("QuizKind_" + kind);
                Assert.AreEqual(kind, P.Question.Kind);
                Assert.IsNotNull(P.FindButton("Choice_" + P.Question.Choices[0].Id));
            }
            Press("QuizKind_" + QuizKinds.Predict);
            var wrong = P.Question.Choices.First(c => !c.Correct);
            Press("Choice_" + wrong.Id);
            Assert.IsFalse(P.LastGrade.Correct);
            StringAssert.Contains(wrong.Reason, P.QuizResultText);
            StringAssert.Contains(P.Question.CorrectChoice.Reason, P.QuizResultText);
            Press("Choice_" + P.Question.CorrectChoice.Id);
            var score = game.Progress.Lesson(LessonId.Parse(BubbleSort.Id)).Score(QuizKinds.Predict);
            Assert.AreEqual(1, score.Attempts, "1 問につき最初の答えだけを記録");
            Assert.AreEqual(0, score.Correct);
            Press("Quiz_Next");
            Press("Choice_" + P.Question.CorrectChoice.Id);
            score = game.Progress.Lesson(LessonId.Parse(BubbleSort.Id)).Score(QuizKinds.Predict);
            Assert.AreEqual(2, score.Attempts);
            Assert.AreEqual(1, score.Correct);
            yield return null;
        }

        [UnityTest]
        public IEnumerator メニューの教材を閉じるで閉じると_研究室に立って探索に戻る()
        {
            game.Pause();
            game.Menus.FindButton("Pause_CloseLesson").onClick.Invoke();
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.IsFalse(P.IsOpen);
            Assert.IsNull(game.Stage);
            var room = game.LabPlan.Room("sorting");
            var p = game.Motor.transform.position;
            Assert.IsTrue(room.Area.Contains(new ILW.Campus.Vec2(p.x, p.z)), "ソート研究室の中");
            yield return null;
        }
    }

    internal static class UI
    {
        public static string Plain(UnityEngine.UI.Text t) => ILW.LearningUI.UiKit.Plain(t);
    }
}
