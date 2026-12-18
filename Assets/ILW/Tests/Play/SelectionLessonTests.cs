using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Algo.Sorting;
using ILW.Game;
using ILW.Lab.Quiz;
using ILW.Lab.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>
    /// 2 つ目の教材「選択ソート」（Phase 4 共通化の終わりの条件）：共通の教材画面と装置だけで、5 段階が動くこと。
    /// </summary>
    [Timeout(120000)]
    public class SelectionLessonTests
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
            game.UseTerminal(game.Lab.TerminalOf("sorting"));
            var pick = game.Menus.FindButton("Pick_" + SelectionSort.Id);
            Assert.IsNotNull(pick, "ソート研究室の端末で選択ソートを選べる");
            pick.onClick.Invoke();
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

        [Test]
        public void 共通の教材画面で開き_書き方は1つなので切り替えのボタンは無い()
        {
            Assert.AreEqual(GameState.InLesson, game.States.State);
            Assert.AreEqual("選択ソート", P.Title);
            Assert.AreSame(SelectionSort.Instance, P.Algorithm);
            Assert.AreEqual("basic", P.Variant);
            Press("Tab_Animation");
            Assert.IsNull(P.FindButton("Var_basic"), "変種が 1 つなら切り替えない");
        }

        [UnityTest]
        public IEnumerator 一歩ずつ進めると_棒と最小の候補の表示が記録どおり()
        {
            Press("Tab_Animation");
            var t = P.Player.Trace;
            CollectionAssert.AreEqual(new[] { 5, 1, 4, 2, 8 }, t.Initial.Values.ToArray());
            var sawPointer = false;
            for (var k = 1; k <= t.Length; k++)
            {
                Press("Play_Step");
                P.Device.Animate(1f);
                var s = t.StateAt(k);
                for (var i = 0; i < s.Count; i++)
                {
                    Assert.AreEqual(s[i], P.Device.ValueAt(i), "位置 " + i);
                    Assert.AreEqual(P.Device.SlotX(i), P.Device.BarLocalPosition(i).x, 1e-4f);
                }
                if (s.Pointers.TryGetValue(SelectionSort.PointerMin, out var min))
                {
                    var (slot, label) = P.Device.PointerShown(SelectionSort.PointerMin);
                    Assert.AreEqual(min, slot, "最小の候補の名前は記録の位置の棒の上");
                    Assert.AreEqual("min", label, "装置の上は短い名前（意味は装置の見方に書く）");
                    sawPointer = true;
                }
                StringAssert.Contains(Narration.Describe(P.Content, t, k), P.NarrationText);
            }
            Assert.IsTrue(sawPointer);
            Assert.AreEqual(-1, P.Device.PointerShown(SelectionSort.PointerMin).slot, "終わったら名前は消える");
            yield return null;
        }

        [UnityTest]
        public IEnumerator プログラミング_比較では_if_の行が光り_最小の候補の更新では_min_j_の行が光る()
        {
            Press("Tab_Code");
            var code = P.CurrentCode;
            var t = P.Player.Trace;
            var cmp = t.Events.ToList().FindIndex(e => e.Kind == EventKind.Compare) + 1;
            P.Player.JumpTo(cmp);
            Assert.AreEqual(code.Mark("cmp").Line, P.HighlightedLine);
            StringAssert.Contains("min = ", P.VariablesText);
            var newMin = t.Events.ToList().FindIndex(e => e.Kind == EventKind.Point && e.LineId == "newmin") + 1;
            Assert.Greater(newMin, 0);
            P.Player.JumpTo(newMin);
            Assert.AreEqual(code.Mark("newmin").Line, P.HighlightedLine);
            StringAssert.Contains("データの更新", P.LineNoteText);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 理解度テストは6種類とも選択ソートの問題が出る()
        {
            Press("Tab_Quiz");
            foreach (var kind in QuizKinds.All)
            {
                Press("QuizKind_" + kind);
                Assert.AreEqual(kind, P.Question.Kind);
                if (kind == QuizKinds.Predict) StringAssert.Contains("選択ソート", P.Question.Prompt);
                if (kind == QuizKinds.Next) StringAssert.Contains("最小の候補", string.Join(" ", P.Question.Choices.Select(c => c.Text)));
            }
            Press("Choice_" + P.Question.CorrectChoice.Id);
            Assert.IsTrue(P.LastGrade.Correct);
            yield return null;
        }
    }
}
