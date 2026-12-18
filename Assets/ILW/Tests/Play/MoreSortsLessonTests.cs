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
    /// <summary>挿入・マージ・クイックソート（Phase 5）：ソート研究室の端末から開き、共通の画面と装置で最後まで動くこと。</summary>
    [Timeout(180000)]
    public class MoreSortsLessonTests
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

        [UnityTest]
        public IEnumerator 三つのソートを開いて最後まで進めると_棒と説明と名前の付いた位置が記録どおり(
            [Values("info.sort.insertion", "info.sort.merge", "info.sort.quick")] string id)
        {
            game.UseTerminal(game.Lab.TerminalOf("sorting"));
            Press("Pick_" + id);
            yield return null;
            Assert.AreEqual(GameState.InLesson, game.States.State);
            Assert.AreEqual(id, P.Algorithm.Id);
            Press("Tab_Experiment");
            var t = P.Player.Trace;
            for (var k = 1; k <= t.Length; k++)
            {
                Press("Play_Step");
                P.Device.Animate(1f);
                var s = t.StateAt(k);
                for (var i = 0; i < s.Count; i++)
                {
                    Assert.AreEqual(s[i], P.Device.ValueAt(i), id + " 処理 " + k + " 位置 " + i);
                    Assert.AreEqual(s.IsFixed(i), P.Device.RoleAt(i) == BarRole.Fixed);
                }
                foreach (var kv in s.Pointers)
                    Assert.AreEqual(kv.Value, P.Device.PointerShown(kv.Key).slot, id + " の " + kv.Key);
                StringAssert.Contains(Narration.Describe(P.Content, t, k), P.NarrationText);
                if (t.EventAt(k).Kind == EventKind.Write)
                    Assert.AreEqual(BarRole.Swapped, P.Device.RoleAt(t.EventAt(k).A), "書き込んだ位置は橙色");
            }
            CollectionAssert.IsOrdered(t.Final.Values.ToArray());
            if (t.Totals.Writes > 0) StringAssert.Contains("書き込み " + t.Totals.Writes + " 回", P.CountersText);

            // プログラミングと理解度テストのタブも開ける
            Press("Tab_Code");
            Assert.IsNotNull(P.CurrentCode);
            Press("Tab_Quiz");
            foreach (var kind in QuizKinds.All)
            {
                Press("QuizKind_" + kind);
                Press("Choice_" + P.Question.CorrectChoice.Id);
                Assert.IsTrue(P.LastGrade.Correct, id + " " + kind);
            }
            yield return null;
        }
    }
}
