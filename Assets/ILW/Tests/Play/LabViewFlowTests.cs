using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.EMBuilding.Layout;
using ILW.ExperimentUI;
using ILW.Experiments;
using ILW.Game;
using ILW.LearningUI;
using ILW.PhysicsBoard;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>研究棟 2 階から上の「実験の教材」（共通の画面）すべての流れ。階に教材を足すと自動で対象になる。</summary>
    [Timeout(120000)]
    public class LabViewFlowTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;

        private static IEnumerable<string> Ids() => EMBuildingLayout.FloorLessons.Where(f => f.Key > 1).SelectMany(f => f.Value);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            GameBootstrap.SceneLoader = _ => { };
            GameBootstrap.FacilityOverride = GameBootstrap.Facility.EMBuilding;
            GameBootstrap.NextArrival = GameBootstrap.Arrival.Default;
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
            var b = game.Menus.FindButton(name) ?? game.LessonPanel.FindButton(name);
            Assert.IsNotNull(b, "ボタン " + name + " が画面にある");
            Assert.IsTrue(b.interactable, name + " を押せる");
            b.onClick.Invoke();
        }

        private LabView Open(string id)
        {
            var floor = game.EMPlan.FloorOf(id).Number;
            game.GoToFloor(floor);
            game.UseTerminal(game.EM.TerminalOf(floor));
            Press("Pick_" + id);
            Assert.AreEqual(GameState.InLesson, game.States.State);
            return (LabView)game.LessonPanel.View;
        }

        private BoardStage Board => game.Stage.GetComponentInChildren<BoardStage>();

        [UnityTest]
        public IEnumerator 予測_実験_比較_確認問題が通しでできる([ValueSource(nameof(Ids))] string id)
        {
            var view = Open(id);
            yield return null;
            StringAssert.Contains("更新日", view.TheoryText);
            Press("Step_experiment");
            yield return null;
            Assert.IsTrue(view.AnswersShown);
            Assert.IsNotEmpty(view.PlotViews);
            Assert.Greater(view.PlotViews[0].Graphic.LineCount, 5);
            Assert.Greater(Board.transform.childCount, 2, "3D の図がある");

            Press("Step_predict");
            Assert.IsFalse(view.AnswersShown, "予測を考えている間は答えを出さない");
            Assert.IsFalse(view.PlotViews[0].gameObject.activeInHierarchy, "グラフも隠す");
            Assert.IsNotNull(view.Task);
            view.Choose(view.Task.Correct);
            Press("Pred_commit");
            Assert.IsFalse(view.AnswersShown, "決めてから確かめる前も出さない");
            Press("Exp_apply");
            Assert.IsTrue(view.Applied);
            Assert.IsTrue(view.AnswersShown);
            Press("Exp_compare");
            StringAssert.Contains("一致", view.CompareText);
            Press("Cmp_again");
            Assert.IsNull(view.Predicted);
            var wrong = view.Task.Choices.First(c => !view.Task.IsCorrect(c.Id)).Id;
            view.Choose(wrong);
            Press("Pred_commit"); Press("Exp_apply"); Press("Exp_compare");
            StringAssert.Contains("外れ", view.CompareText);

            Press("ViewTab_Exercise");
            foreach (var b in game.LessonPanel.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("ExKind_")).Select(b => b.name).ToList())
            {
                Press(b);
                var e = (SingleChoice)view.Exercises.Current;
                for (var h = 1; h <= 3; h++) { Press("ExHint"); Assert.AreEqual(h, view.Exercises.HintsShown); }
                StringAssert.Contains(e.Hints[2], view.Exercises.HintText);
                Assert.IsFalse(game.LessonPanel.FindButton("ExHint").interactable, "全部見たら押せない");
                Press("ExChoice_" + e.Correct);
                Press("ExCheck");
                Assert.IsTrue(view.Exercises.LastGrade.Correct, b);
                yield return null;
            }
            Assert.AreEqual(1, game.Progress.Lesson(ILW.Learning.Core.LessonId.Parse(id)).Score(view.Exercises.Current.KindId).Correct);
        }

        [UnityTest]
        public IEnumerator よく使う設定とすべての値のボタンが動き_画面からはみ出さず_選ぶ値も変えられる([ValueSource(nameof(Ids))] string id)
        {
            var view = Open(id);
            yield return null;
            Press("Step_experiment");
            var presets = game.LessonPanel.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Preset_")).Select(b => b.name).ToList();
            Assert.GreaterOrEqual(presets.Count, 2);
            foreach (var p in presets)
            {
                Press(p);
                Assert.IsNotEmpty(view.ResultText);
                foreach (var g in game.LessonPanel.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Group_")).Select(b => b.name).DefaultIfEmpty(null).ToList())
                {
                    if (g != null) Press(g);
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    foreach (var b in game.LessonPanel.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Val_") && b.name.EndsWith("_plus")).ToList())
                    {
                        b.onClick.Invoke();
                        game.LessonPanel.FindButton(b.name.Replace("_plus", "_minus")).onClick.Invoke();
                    }
                    foreach (var o in game.LessonPanel.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Opt_")).Select(b => b.name).ToList()) game.LessonPanel.FindButton(o)?.onClick.Invoke();
                    // 左の列の部品は、見えている範囲（列の中）に収まる
                    var column = (RectTransform)game.LessonPanel.FindButton("Step_theory").transform.parent.parent;
                    foreach (var t in column.GetComponentsInChildren<Button>())
                    {
                        Vector3[] a = new Vector3[4], c = new Vector3[4];
                        ((RectTransform)t.transform).GetWorldCorners(a); column.GetWorldCorners(c);
                        Assert.GreaterOrEqual(a[0].y, c[0].y - 1f, id + " " + p + " " + g + " " + t.name + " が下にはみ出す");
                    }
                }
            }
            foreach (var pv in view.PlotViews.Where(x => x.gameObject.activeInHierarchy))
            {
                pv.ReadAt(0.5f);
                StringAssert.Contains("の所", pv.ReadoutText);
            }
        }

        [UnityTest]
        public IEnumerator 閉じると図を片づけ_開き直すと前の設定から続けられる([ValueSource(nameof(Ids))] string id)
        {
            var view = Open(id);
            yield return null;
            Press("Step_experiment");
            Press(game.LessonPanel.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("Preset_")).Select(b => b.name).Last());
            var result = view.ResultText;
            game.CloseLesson();
            yield return null;
            Assert.IsEmpty(Object.FindObjectsByType<BoardStage>(FindObjectsSortMode.None));
            view = Open(id);
            yield return null;
            Assert.AreEqual(result, view.ResultText);
        }
    }
}
