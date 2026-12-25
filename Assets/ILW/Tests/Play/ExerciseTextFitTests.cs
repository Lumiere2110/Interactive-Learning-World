using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.EMBuilding.Layout;
using ILW.Game;
using ILW.Learning.Core;
using ILW.LearningUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>練習問題のボタン（種類・選択肢）の文字が、PC でもスマホでも最後まで読めること。教材を足すと自動で対象になる。</summary>
    [Timeout(600000)]
    public class ExerciseTextFitTests
    {
        private const int Seeds = 12;
        /// <summary>種類の名前はこれより縮めない（1 行に並べるので、選択肢より小さくてよい）。</summary>
        private const int KindMinFont = 14;
        private GameBootstrap game;
        private HashSet<GameObject> before;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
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
            GameBootstrap.SceneLoader = name => SceneManager.LoadScene(name);
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator 種類と選択肢の文字が切れず_縮みすぎない(
            [Values(GameBootstrap.Facility.Campus, GameBootstrap.Facility.EMBuilding)] GameBootstrap.Facility facility,
            [Values(false, true)] bool phone)
        {
            TouchControls.ForceTouch = phone;
            TouchControls.ScreenOverride = new Vector2Int(1280, 720);
            GameBootstrap.FacilityOverride = facility;
            GameBootstrap.SceneLoader = _ => { };
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.ReadDeviceInput = false;
            yield return null;
            if (facility == GameBootstrap.Facility.Campus) game.StartGame();
            yield return null;

            var ids = facility == GameBootstrap.Facility.Campus
                ? game.Plan.Rooms.SelectMany(r => r.Lessons).Select(l => l.Value).ToList()
                : EMBuildingLayout.FloorLessons.SelectMany(f => f.Value).ToList();
            var issues = new List<string>();
            var seen = 0;
            foreach (var id in ids)
            {
                game.OpenLesson(LessonId.Parse(id));
                var panel = game.LessonPanel;
                var canvas = panel.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                ((RectTransform)canvas.transform).sizeDelta = phone ? new Vector2(1000, 560) : new Vector2(1920, 1080);
                if (panel.Small != null) panel.Small.Show(SmallLessonLayout.Pane.Right);
                var tab = panel.FindButton("ViewTab_Exercise");
                Assert.IsNotNull(tab, id + "：練習問題がある");
                tab.onClick.Invoke();
                var exercises = (ExercisePanel)panel.View.GetType().GetProperty("Exercises").GetValue(panel.View);
                var kinds = panel.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("ExKind_")).Select(b => b.name.Substring(7)).ToList();
                Assert.IsNotEmpty(kinds, id);
                foreach (var kind in kinds)
                    for (var seed = 1; seed <= Seeds; seed++)
                    {
                        exercises.Start(kind, seed);
                        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvas.transform);
                        Canvas.ForceUpdateCanvases();
                        foreach (var b in panel.GetComponentsInChildren<Button>())
                        {
                            var isKind = b.name.StartsWith("ExKind_");
                            if (!isKind && !b.name.StartsWith("ExChoice_") || isKind && seed > 1) continue;
                            var t = b.GetComponentInChildren<Text>();
                            var gen = new TextGenerator();
                            gen.Populate(t.text, t.GetGenerationSettings(t.rectTransform.rect.size));
                            seen++;
                            var what = id + " " + kind + "：" + b.name + "「" + t.text + "」（" + t.rectTransform.rect.size + "）";
                            if (gen.characterCountVisible < t.text.Length) issues.Add(what + " が " + gen.characterCountVisible + " 文字で切れる");
                            else if ((t.resizeTextForBestFit ? gen.fontSizeUsedForBestFit : t.fontSize) < (isKind ? KindMinFont : ExercisePanel.ChoiceMinFont - 1)) issues.Add(what + " が " + (t.resizeTextForBestFit ? gen.fontSizeUsedForBestFit : t.fontSize) + " に縮む");
                        }
                    }
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                game.CloseLesson();
                yield return null;
            }
            Assert.Greater(seen, 100);
            Debug.Log("調べたボタン " + seen);
            Assert.IsEmpty(issues, issues.Distinct().Count() + " 件\n" + string.Join("\n", issues.Distinct()));
        }
    }
}
