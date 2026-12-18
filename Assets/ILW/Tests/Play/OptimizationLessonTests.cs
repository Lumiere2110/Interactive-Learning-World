using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Applied;
using ILW.Algo.Core;
using ILW.Game;
using ILW.Learning.Core;
using ILW.Lab.Quiz;
using ILW.Lab.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>
    /// 第 6 段階②：最適化研究室の「貪欲法」「動的計画法」「バックトラッキング」を端末から開き、表の装置がエンジンの表（View）どおりに動き、
    /// 操作実験で値を変えられ（作れない値は知らせて変えない）、問題に正解できること。
    /// </summary>
    [Timeout(900000)]
    public class OptimizationLessonTests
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

        private void Open(string id)
        {
            game.UseTerminal(game.Lab.TerminalOf("optimization"));
            Press("Pick_" + id);
            Assert.AreEqual(GameState.InLesson, game.States.State);
            Assert.AreEqual(id, P.Algorithm.Id);
        }

        /// <summary>表の装置が、エンジンの View（状態は位置 k、今の処理は k に来るときの処理）どおりか。</summary>
        private void CheckGrid(Trace t, int k, string where)
        {
            var d = P.GridBoard;
            Assert.IsTrue(P.GridBoardShown, where);
            Assert.IsFalse(P.Device.gameObject.activeSelf || P.GraphShown || P.CallBoardShown || P.StringBoardShown, where + "：ほかの装置は隠す");
            var view = P.GridAlgorithm.View(t.StateAt(k), t.EventAt(k), P.Variant);
            Assert.AreEqual(view.Rows, d.LastView.Rows, where);
            Assert.AreEqual(view.Cols, d.LastView.Cols, where);
            for (var r = 0; r < view.Rows; r++)
                for (var c = 0; c < view.Cols; c++)
                {
                    Assert.IsTrue(d.HasCell(r, c), where);
                    Assert.AreEqual(view.Roles[r, c], d.RoleOf(r, c), where + " マス " + r + "," + c);
                    Assert.AreEqual(view.Cells[r, c], d.TextOf(r, c), where + " マス " + r + "," + c);
                }
            CollectionAssert.AreEqual(view.Lines, d.LastView.Lines, where);
            // 表は装置の板（幅 5.2）からはみ出さない
            Assert.LessOrEqual(Mathf.Abs(d.PositionOf(0, view.Cols - 1).x) + d.CellSize / 2f, GridDevice.Width / 2f + 1e-3f, where);
            Assert.Less(d.PositionOf(0, 0).x, d.PositionOf(0, view.Cols - 1).x + 1e-4f, where);
        }

        private IEnumerator PlayAll(string where, int stride = 1)
        {
            var t = P.Player.Trace;
            Assert.AreEqual(AlgoLessonPanel.RunStart(t), P.Player.Position, where + "：問題を作り終えた所（最後の操作の始まり）から");
            for (var k = P.Player.Position; k <= t.Length; k++)
            {
                if (k > P.Player.Position) Press("Play_Step");
                if ((k - P.Player.Position) % stride == 0 || k == t.Length)
                {
                    CheckGrid(t, k, where + " 処理 " + k);
                    StringAssert.Contains(Narration.Describe(P.Content, t, k), P.NarrationText);
                }
                if (k % 60 == 0) yield return null; // 作り直した装置の古い物を消す
            }
        }

        private IEnumerator AnswerQuiz(System.Func<bool> deviceShown)
        {
            Press("Tab_Quiz");
            for (var round = 0; round < 2; round++)
                foreach (var kind in QuizKinds.All)
                {
                    Press("QuizKind_" + kind);
                    Press("Choice_" + P.Question.CorrectChoice.Id);
                    Assert.IsTrue(P.LastGrade.Correct, kind);
                    if (kind == QuizKinds.Predict) Assert.IsTrue(deviceShown(), "予測の問題は装置に出す");
                    Press("Quiz_Next");
                    yield return null;
                }
        }

        private int LastReturn() => P.Player.Trace.Events.Last(x => x.Kind == EventKind.Return).Result;

        [UnityTest]
        public IEnumerator 貪欲法_例を最後まで進めると_表と説明が記録どおりで_問題に正解できる()
        {
            Open(Greedy.Id);
            yield return null;
            Press("Tab_Animation");
            for (var ex = 0; ex < P.ExampleCount; ex++)
            {
                Press("Ex_" + ex);
                Assert.AreEqual(ex == 0 ? "coin" : "interval", P.Variant, "例の書き方に切り替える");
                Assert.AreEqual(P.Variant, P.SelectedVariantButton, "書き方のボタンの印も切り替わる");
                yield return PlayAll("例 " + ex);
            }
            // 例 1（硬貨 1・3・4 で 6）：最後は 4・1・1 を使い、3 を返す
            Press("Ex_0");
            P.Player.JumpTo(P.Player.Trace.Length);
            Assert.AreEqual(3, LastReturn());
            CollectionAssert.AreEqual(new[] { "4", "1", "1" }, Enumerable.Range(0, 3).Select(c => P.GridBoard.TextOf(1, c)));
            Assert.IsTrue(P.GridBoard.LastView.Lines.Any(l => l.Contains("最少の枚数は 2 枚")), "最少の枚数とくらべる");
            // 書き方を変えると、その書き方の例にする
            Press("Var_interval");
            Assert.AreEqual(4, Greedy.Tasks(P.Player.Trace.Final).Count);
            yield return AnswerQuiz(() => P.GridBoardShown);
        }

        [UnityTest]
        public IEnumerator 動的計画法_例を最後まで進めると_表が埋まり_問題に正解できる()
        {
            Open(DynamicProgramming.Id);
            yield return null;
            Press("Tab_Animation");
            for (var ex = 0; ex < P.ExampleCount; ex++)
            {
                Press("Ex_" + ex);
                yield return PlayAll("例 " + ex, ex == 1 ? 3 : 1);
            }
            Press("Ex_0");
            P.Player.JumpTo(P.Player.Trace.Length);
            CollectionAssert.AreEqual(new[] { "0", "1", "2", "1", "1", "2", "2" }, Enumerable.Range(0, 7).Select(c => P.GridBoard.TextOf(0, c)), "dp[0..6]");
            Press("Ex_1");
            Assert.AreEqual("knap", P.Variant);
            P.Player.JumpTo(P.Player.Trace.Length);
            Assert.AreEqual(7, LastReturn());
            Assert.AreEqual("7", P.GridBoard.TextOf(4, 5), "dp[4][5]");
            Assert.IsTrue(P.GridBoard.LastView.Lines.Any(l => l.Contains("品物 1、品物 2")), "表をさかのぼって選ぶ品物");
            yield return AnswerQuiz(() => P.GridBoardShown);
        }

        [UnityTest]
        public IEnumerator Nクイーン_例を進めると_盤と呼び出しが記録どおりで_問題に正解できる()
        {
            Open(Queens.Id);
            yield return null;
            Press("Tab_Animation");
            Press("Ex_0");
            yield return PlayAll("n = 4");
            StringAssert.Contains("(1, 3, 0, 2)、(2, 0, 3, 1)", P.GridBoard.LastView.Lines[0]);
            Press("Ex_1");
            var t = P.Player.Trace;
            P.Player.JumpTo(t.Length);
            CheckGrid(t, t.Length, "n = 5 の終わり");
            Assert.AreEqual(10, LastReturn());
            // 途中：クイーンを置いた直後は、その行まで Q が並ぶ
            var put = t.Events.Select((e, k) => (e, k)).First(x => x.e.LineId == "put" && x.e.Vars["row"] == 2);
            P.Player.JumpTo(put.k + 1);
            CheckGrid(t, put.k + 1, "row 2 に置いた直後");
            Assert.AreEqual(3, Enumerable.Range(0, 5).Sum(r => Enumerable.Range(0, 5).Count(c => P.GridBoard.TextOf(r, c) == "Q")));
            yield return AnswerQuiz(() => P.GridBoardShown);
        }

        [UnityTest]
        public IEnumerator 最適化研究室の操作実験_値を変えると解き直し_作れない値は知らせて変えない()
        {
            Open(Greedy.Id);
            yield return null;
            Press("Tab_Experiment");
            Press("Grid_Ex0");
            Assert.AreEqual("coin", P.Variant);
            CollectionAssert.AreEqual(new[] { 3, 1, 3, 4 }, P.GridValues.Take(4));
            Press("Grid_Plus_2"); // 硬貨 2 を 3 → 4（1・4・4 は小さい順でない）
            StringAssert.Contains("小さい順", P.OpMessage);
            Assert.AreEqual(3, P.GridValues[2], "作れない値には変えない");
            Press("Grid_Plus_5"); // 払う金額 6 → 7
            P.Player.JumpTo(P.Player.Trace.Length);
            CheckGrid(P.Player.Trace, P.Player.Position, "7 を払う");
            Assert.AreEqual(2, LastReturn(), "4 + 3");
            Press("Var_interval");
            while (P.GridValues[0] > 1) Press("Grid_Minus_0");
            Press("Grid_Minus_0");
            StringAssert.Contains("1〜6", P.OpMessage);
            Assert.IsNull(P.FindButton("Grid_Plus_3"), "予定の数より後ろの欄は出さない");
            game.CloseLesson();
            yield return null;

            Open(DynamicProgramming.Id);
            yield return null;
            Press("Tab_Experiment");
            Press("Var_knap");
            Press("Grid_Plus_11"); // 容量 5 → 6
            P.Player.JumpTo(P.Player.Trace.Length);
            CheckGrid(P.Player.Trace, P.Player.Position, "容量 6");
            var items = DynamicProgramming.Items(P.Player.Trace.Final);
            Assert.AreEqual(DynamicProgramming.Knapsack(items, 6), LastReturn());
            Assert.AreEqual(8, LastReturn(), "重さ 2 + 4（価値 3 + 5）");
            game.CloseLesson();
            yield return null;

            Open(Queens.Id);
            yield return null;
            Press("Tab_Experiment");
            while (P.GridValues[0] < 6) Press("Grid_Plus_0");
            Press("Grid_Plus_0");
            StringAssert.Contains("1〜6", P.OpMessage);
            P.Player.JumpTo(P.Player.Trace.Length);
            Assert.AreEqual(4, LastReturn());
            CheckGrid(P.Player.Trace, P.Player.Position, "n = 6");
        }
    }
}
