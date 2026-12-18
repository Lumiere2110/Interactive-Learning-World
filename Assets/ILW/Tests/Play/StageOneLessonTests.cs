using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Game;
using ILW.Lab.Quiz;
using ILW.Lab.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>第 1 段階（Phase 5）：基礎アルゴリズム研究室・探索研究室の端末から開き、共通の画面と装置で最後まで動くこと。</summary>
    [Timeout(180000)]
    public class StageOneLessonTests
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

        private void Open(string room, string id)
        {
            game.UseTerminal(game.Lab.TerminalOf(room));
            Press("Pick_" + id);
            Assert.AreEqual(GameState.InLesson, game.States.State);
            Assert.AreEqual(id, P.Algorithm.Id);
        }

        [UnityTest]
        public IEnumerator 研究室の端末から開いて最後まで進めると_棒と説明と範囲と名前の付いた位置が記録どおり(
            [Values("basics/info.basics.branch", "basics/info.basics.loop", "searching/info.search.linear", "searching/info.search.binary")] string where)
        {
            var parts = where.Split('/');
            Open(parts[0], parts[1]);
            yield return null;
            Press("Tab_Animation");
            var t = P.Player.Trace;
            for (var k = 1; k <= t.Length; k++)
            {
                Press("Play_Step");
                P.Device.Animate(1f);
                var s = t.StateAt(k);
                for (var i = 0; i < s.Count; i++) Assert.AreEqual(s[i], P.Device.ValueAt(i), where + " 処理 " + k);
                foreach (var kv in s.Pointers.Where(p => p.Value >= 0 && p.Value < s.Count))
                    Assert.AreEqual(kv.Value, P.Device.PointerShown(kv.Key).slot, where + " の " + kv.Key);
                if (s.Range.HasValue && s.Range.Value.lo <= s.Range.Value.hi)
                    StringAssert.Contains("a[" + s.Range.Value.lo + "]〜a[" + s.Range.Value.hi + "]", P.Device.RangeText);
                StringAssert.Contains(Narration.Describe(P.Content, t, k), P.NarrationText);
            }
            Press("Tab_Quiz");
            foreach (var kind in QuizKinds.All)
            {
                Press("QuizKind_" + kind);
                Press("Choice_" + P.Question.CorrectChoice.Id);
                Assert.IsTrue(P.LastGrade.Correct, where + " " + kind);
            }
        }

        [UnityTest]
        public IEnumerator 二分探索の操作実験_並びを崩す変更は理由を出して受け付けず_探す値を変えると最初から()
        {
            Open("searching", "info.search.binary");
            yield return null;
            Press("Tab_Experiment");
            CollectionAssert.IsOrdered(P.ExperimentInput, "整列済みで始まる");
            Assert.IsNull(P.FindButton("Init_Reversed"), "前提を満たさない「逆順」は出さない");
            var last = P.ExperimentInput.Length - 1;
            Press("Cell_0");
            var before0 = P.ExperimentInput[0];
            P.Edit(99); // 先頭を大きくすると小さい順でなくなる
            Assert.AreEqual(before0, P.ExperimentInput[0], "前提を崩す変更はしない");
            var texts = string.Join("\n", P.GetComponentsInChildren<UnityEngine.UI.Text>().Select(x => x.text));
            StringAssert.Contains("小さい順に並んだ配列が前提", texts);

            Press("Cell_" + last);
            Press("Target_Pick");
            Assert.AreEqual(P.ExperimentInput[last], P.Target);
            Assert.AreEqual(0, P.Player.Position, "探す値を変えたら最初から");
            P.Player.JumpTo(P.Player.Trace.Length);
            var r = P.Player.Trace.ReturnValue().Value;
            Assert.AreEqual(P.Target, P.ExperimentInput[r], "見つけた位置の値は探す値");
            Press("Target_Plus");
            Assert.AreEqual(P.ExperimentInput[last] + 1, P.Target);
        }
    }
}
