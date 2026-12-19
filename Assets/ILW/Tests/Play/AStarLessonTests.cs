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
    /// 第 6 段階③：グラフ理論研究室の「A*探索」を端末から開き、地図（表の装置）がエンジンの表（View）どおりに動き、
    /// A* と h = 0 で調べるマスの数が変わり、操作実験でマスを押して壁・スタート・ゴールを置け（置けない所は知らせて変えない）、問題に正解できること。
    /// </summary>
    [Timeout(900000)]
    public class AStarLessonTests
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

        private void Open()
        {
            game.UseTerminal(game.Lab.TerminalOf("graphs"));
            Press("Pick_" + AStar.Id);
            Assert.AreEqual(GameState.InLesson, game.States.State);
            Assert.AreEqual(AStar.Id, P.Algorithm.Id);
        }

        /// <summary>表の装置が、エンジンの View（状態は位置 k、今の処理は k に来るときの処理）どおりか。</summary>
        private void CheckGrid(Trace t, int k, string where)
        {
            var d = P.GridBoard;
            Assert.IsTrue(P.GridBoardShown, where);
            Assert.IsFalse(P.Device.gameObject.activeSelf || P.GraphShown || P.CallBoardShown || P.StringBoardShown, where + "：ほかの装置は隠す");
            var view = P.GridAlgorithm.View(t.StateAt(k), t.EventAt(k), P.Variant);
            Assert.AreEqual(AStar.H, d.LastView.Rows, where);
            Assert.AreEqual(AStar.W, d.LastView.Cols, where);
            for (var r = 0; r < view.Rows; r++)
                for (var c = 0; c < view.Cols; c++)
                {
                    Assert.AreEqual(view.Roles[r, c], d.RoleOf(r, c), where + " マス " + r + "," + c);
                    Assert.AreEqual(view.Cells[r, c], d.TextOf(r, c), where + " マス " + r + "," + c);
                }
            CollectionAssert.AreEqual(view.Lines, d.LastView.Lines, where);
            Assert.LessOrEqual(Mathf.Abs(d.PositionOf(0, view.Cols - 1).x) + d.CellSize / 2f, GridDevice.Width / 2f + 1e-3f, where + "：板からはみ出さない");
        }

        private IEnumerator PlayAll(string where, int stride)
        {
            var t = P.Player.Trace;
            Assert.AreEqual(AlgoLessonPanel.RunStart(t), P.Player.Position, where + "：地図を作り終えた所（search の始まり）から");
            for (var k = P.Player.Position; k <= t.Length; k++)
            {
                if (k > P.Player.Position) Press("Play_Step");
                if ((k - P.Player.Position) % stride == 0 || k == t.Length)
                {
                    CheckGrid(t, k, where + " 処理 " + k);
                    StringAssert.Contains(Narration.Describe(P.Content, t, k), P.NarrationText);
                }
                if (k % 60 == 0) yield return null;
            }
        }

        private int LastReturn() => P.Player.Trace.Events.Last(x => x.Kind == EventKind.Return).Result;
        private int Purple() => Enumerable.Range(0, AStar.H).Sum(r => Enumerable.Range(0, AStar.W).Count(c => P.GridBoard.RoleOf(r, c) == GridRole.Pointed));

        [UnityTest]
        public IEnumerator 例を最後まで進めると_地図と説明が記録どおりで_A星とh0で調べるマスの数が変わり_問題に正解できる()
        {
            Open();
            yield return null;
            Press("Tab_Animation");
            Assert.AreEqual("astar", P.Variant);
            for (var ex = 0; ex < P.ExampleCount; ex++)
            {
                Press("Ex_" + ex);
                Assert.AreEqual("astar", P.Variant, "例を選んでも書き方は変えない（同じ地図で比べる）");
                yield return PlayAll("例 " + ex, 4);
            }
            // 例 1（壁なし、(1, 1) → (6, 4)）：最短 8 歩、A* は 9 マス、h = 0 は 44 マス
            Press("Ex_0");
            P.Player.JumpTo(P.Player.Trace.Length);
            Assert.AreEqual(8, LastReturn());
            Assert.AreEqual(9, Purple(), "紫の経路はスタートを含めて 9 マス");
            StringAssert.Contains("調べたマス 9 個", string.Join("\n", P.GridBoard.LastView.Lines));
            Press("Var_zero");
            Assert.AreEqual("zero", P.Variant);
            Assert.AreEqual(P.Variant, P.SelectedVariantButton);
            P.Player.JumpTo(P.Player.Trace.Length);
            Assert.AreEqual(8, LastReturn(), "返す歩数は同じ");
            StringAssert.Contains("調べたマス 44 個", string.Join("\n", P.GridBoard.LastView.Lines));
            CheckGrid(P.Player.Trace, P.Player.Position, "h = 0 の終わり");
            // 例 2 を h = 0 で（40 マス）
            Press("Ex_1");
            Assert.AreEqual("zero", P.Variant);
            P.Player.JumpTo(P.Player.Trace.Length);
            Assert.AreEqual(13, LastReturn());
            StringAssert.Contains("調べたマス 40 個", string.Join("\n", P.GridBoard.LastView.Lines));
            Assert.AreEqual("壁", P.GridBoard.TextOf(0, 4));
            Press("Tab_Quiz");
            for (var round = 0; round < 2; round++)
                foreach (var kind in QuizKinds.All)
                {
                    Press("QuizKind_" + kind);
                    Press("Choice_" + P.Question.CorrectChoice.Id);
                    Assert.IsTrue(P.LastGrade.Correct, kind);
                    if (kind == QuizKinds.Predict)
                    {
                        Assert.IsTrue(P.GridBoardShown, "予測の問題は地図を装置に出す");
                        StringAssert.Contains("（" + P.Content.Variant(P.Variant).Label + "）", P.Question.Prompt, "問題の書き方で出す");
                        Assert.AreEqual(AlgoLessonPanel.RunStart(P.Player.Trace), P.Player.Position, "答えを先に見せない（search の始まり）");
                    }
                    Press("Quiz_Next");
                    yield return null;
                }
        }

        [UnityTest]
        public IEnumerator 操作実験_マスを押して壁とスタートとゴールを置くと解き直し_置けない所は知らせて変えない()
        {
            Open();
            yield return null;
            Press("Tab_Experiment");
            Press("Grid_Ex1"); // (0, 2) → (7, 2)、x = 4 の y = 0〜4 に壁
            Assert.AreEqual(5, P.GridMap.WallCount);
            Assert.AreEqual("壁", P.FindButton("Map_4_0").GetComponentInChildren<UnityEngine.UI.Text>().text);
            Assert.AreEqual("S", P.FindButton("Map_0_2").GetComponentInChildren<UnityEngine.UI.Text>().text);
            P.Player.JumpTo(P.Player.Trace.Length);
            Assert.AreEqual(13, LastReturn());

            // 置けない所
            Press("MapMode_start");
            Assert.AreEqual("start", P.MapMode);
            Press("Map_4_0");
            StringAssert.Contains("壁なので", P.OpMessage);
            Assert.AreEqual((0, 2), (P.GridMap.Sx, P.GridMap.Sy), "変えない");
            Press("Map_7_2");
            StringAssert.Contains("別のマス", P.OpMessage);
            Press("MapMode_wall");
            Press("Map_0_2");
            StringAssert.Contains("壁を置けない", P.OpMessage);
            Assert.AreEqual(5, P.GridMap.WallCount);

            // 壁を 1 つ消すと近道ができる：(4, 4) が通れて 11 歩
            Press("Map_4_4");
            Assert.AreEqual(4, P.GridMap.WallCount);
            Assert.AreEqual("", P.OpMessage);
            Assert.AreEqual(AlgoLessonPanel.RunStart(P.Player.Trace), P.Player.Position, "search の始まりから見せる");
            P.Player.JumpTo(P.Player.Trace.Length);
            Assert.AreEqual(11, LastReturn());
            CheckGrid(P.Player.Trace, P.Player.Position, "壁を消した後");
            Assert.AreEqual(12, Purple());

            // ゴールを右下へ動かし、壁で囲むと道が無い
            Press("MapMode_goal");
            Press("Map_7_5");
            Assert.AreEqual((7, 5), (P.GridMap.Gx, P.GridMap.Gy));
            Press("MapMode_wall");
            Press("Map_6_5");
            Press("Map_7_4");
            P.Player.JumpTo(P.Player.Trace.Length);
            Assert.AreEqual(-1, LastReturn());
            StringAssert.Contains("道は無い", string.Join("\n", P.GridBoard.LastView.Lines));
            CheckGrid(P.Player.Trace, P.Player.Position, "道が無い");

            // 書き方を変えても地図はそのまま
            Press("Var_zero");
            Assert.AreEqual(6, P.GridMap.WallCount);
            Press("Map_Clear");
            Assert.AreEqual(0, P.GridMap.WallCount);
            P.Player.JumpTo(P.Player.Trace.Length);
            Assert.AreEqual(10, LastReturn(), "壁が無ければ (0, 2) → (7, 5) は 7 + 3 = 10 歩");
            Press("Grid_Random");
            Assert.Greater(P.GridMap.WallCount, 0);
            CheckGrid(P.Player.Trace, P.Player.Position, "乱数の地図");
        }
    }
}
