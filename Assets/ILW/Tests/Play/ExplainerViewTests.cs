using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Explainer;
using ILW.Game;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.LearningUI.Explainers;
using ILW.Lessons.Math.Sets;
using ILW.LessonViews.Math.Sets;
using ILW.Save;
using ILW.Visualization.Graph;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>モデル解説を本物の教材から開き、字幕・図・操作・独立を確かめる。</summary>
    [Timeout(60000)]
    public class ExplainerViewTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;
        private bool oldSmall;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            oldSmall = UiKit.SmallScreen;
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            yield return null;
        }

        private IEnumerator OpenLesson(bool small = false)
        {
            UiKit.SmallScreen = small;
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.StartGame();
            game.ReadDeviceInput = false;
            yield return null;
            game.OpenLesson(LessonId.Parse("math.sets.binary-relation"));
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            ExplainerHost.ViewFactory = null;
            UiKit.SmallScreen = oldSmall;
            Time.captureDeltaTime = 0f;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        private ExplainerHost Host => game.LessonPanel.Explainer;
        private DefaultExplainerView View => (DefaultExplainerView)Host.View;
        private GraphView Graph => ((RelationExplainerStage)Host.Stage).Graph;

        private static void Press(Button b, string name)
        {
            Assert.IsNotNull(b, "ボタン " + name);
            Assert.IsTrue(b.interactable, name);
            b.onClick.Invoke();
        }
        private void Press(string name) => Press(Host.FindButton(name), name);
        private void Open() => Press(game.LessonPanel.FindButton("ExplainerOpen"), "ExplainerOpen");

        [UnityTest]
        public IEnumerator 操作のボタンで再生を動かせ_字幕と図が同じ時刻を示す()
        {
            yield return OpenLesson();
            Open();
            Assert.AreEqual(ExplainerStatus.Playing, Host.Snapshot.Status, "開くと始まる");
            yield return null;
            Assert.Greater(Host.Snapshot.Position, 0);
            Press("ExplainerPlay");
            var stopped = Host.Snapshot.Position;
            yield return null;
            yield return null;
            Assert.AreEqual(stopped, Host.Snapshot.Position, "一時停止");

            Press("ExplainerScene_2");
            Press("ExplainerNext");
            Press("ExplainerNext"); // 中継点 2
            var step = Host.Snapshot.Step;
            StringAssert.StartsWith("中継点 2", View.CaptionText);
            Assert.AreEqual(step.Caption, View.CaptionText);
            StringAssert.Contains("3/4", View.SceneTitleText);
            var model = (RelationExplainerModel)step.Frame.Model;
            var added = model.Result.TransitiveSteps[1].Added.Single();
            Assert.IsFalse(Graph.Model.HasEdge(added.First, added.Second), "現れる時刻の前は描かない");
            Assert.AreEqual(NodeStyle.Highlight, Graph.Model.Nodes[1].Style);

            View.TimeSlider.value = (float)step.Start + 2.5f;
            Assert.IsTrue(Graph.Model.HasEdge(added.First, added.Second), "時刻の帯で移っても、同じ演出になる");
            Assert.AreEqual(1, Graph.Model.Count(EdgeStyle.NewlyAdded));
            View.TimeSlider.value = (float)step.Start + 0.5f;
            Assert.IsFalse(Graph.Model.HasEdge(added.First, added.Second), "戻れば、また隠れる");

            Press("ExplainerPrevious");
            StringAssert.StartsWith("中継点 1", View.CaptionText);
            Press("ExplainerRepeat");
            Assert.AreEqual(ExplainerRepeat.Scene, Host.Snapshot.Repeat);
            Press("ExplainerSpeed");
            Assert.AreEqual(1.25, Host.Snapshot.Speed);
            Host.Controls.Seek(Host.Snapshot.Duration);
            StringAssert.Contains("最初から", Host.FindButton("ExplainerPlay").GetComponentInChildren<Text>().text);
            Assert.IsFalse(Host.FindButton("ExplainerNext").interactable);
        }

        [UnityTest]
        public IEnumerator 全部再生しても成績も履歴も教材の状態も変わらない()
        {
            yield return OpenLesson();
            Press(game.LessonPanel.FindButton("Preset_mod2"), "Preset_mod2");
            Press(game.LessonPanel.FindButton("Mode_Equivalence"), "Mode_Equivalence");
            var lesson = (BinaryRelationView)game.LessonPanel.View;
            string Record() => ProgressSerializer.ToJson(game.Progress);
            var progress = Record();
            string Study() => string.Join("\n", game.StudyLog.Totals().Select(d => d.Key + ":" + d.Attempts + "," + d.Correct + "," + d.Hints));
            var study = Study();
            var snapshot = game.Session.Snapshot;
            var graph = lesson.Graph.Model;
            var fieldOfView = UnityEngine.Camera.main.fieldOfView;

            Open();
            Assert.IsFalse(lesson.Graph.gameObject.activeInHierarchy, "教材の図は隠す");
            Host.Controls.SetSpeed(2);
            Time.captureDeltaTime = 0.5f;
            for (var i = 0; i < 400 && Host.Snapshot.Status != ExplainerStatus.Finished; i++) yield return null;
            Time.captureDeltaTime = 1f / 60f;
            Assert.AreEqual(ExplainerStatus.Finished, Host.Snapshot.Status, "最後まで再生した");

            Assert.IsTrue(game.LessonPanel.Back(), "Esc は解説だけを閉じる");
            yield return null;
            Assert.IsNull(Host);
            Assert.IsTrue(game.LessonPanel.IsOpen);
            Assert.IsTrue(lesson.Graph.gameObject.activeInHierarchy);
            Assert.AreSame(snapshot, game.Session.Snapshot, "教材の状態は触っていない");
            Assert.AreSame(graph, lesson.Graph.Model);
            Assert.AreEqual(progress, Record(), "成績と保存の記録は同じ");
            Assert.AreEqual(study, Study(), "学習の履歴も同じ");
            Assert.AreEqual(new Rect(0, 0, 1, 1), UnityEngine.Camera.main.rect);
            Assert.AreEqual(fieldOfView, UnityEngine.Camera.main.fieldOfView, "カメラも元どおり");
            Assert.IsFalse(game.LessonPanel.Back());
        }

        [UnityTest]
        public IEnumerator 解説の途中で教材を閉じても残らない()
        {
            yield return OpenLesson();
            Open();
            yield return null;
            game.CloseLesson();
            yield return null;
            yield return null;
            Assert.IsNull(Host);
            Assert.IsFalse(game.LessonPanel.IsOpen);
            Assert.IsEmpty(Object.FindObjectsByType<ExplainerHost>(FindObjectsInactive.Include));
            Assert.AreEqual(new Rect(0, 0, 1, 1), UnityEngine.Camera.main.rect);
        }

        [UnityTest]
        public IEnumerator PCでもスマホでも字幕が枠に収まる([Values(false, true)] bool small)
        {
            yield return OpenLesson(small);
            Open();
            Host.Controls.Pause();
            var caption = Host.GetComponentsInChildren<Text>().Single(t => t.name == "Caption");
            for (;;)
            {
                yield return null;
                Assert.LessOrEqual(caption.preferredHeight, caption.rectTransform.rect.height + 0.5f, caption.text);
                if (!Host.Snapshot.CanNext) break;
                Host.Controls.Next();
            }
            Assert.Greater(UnityEngine.Camera.main.rect.height, 0.4f, "図の場所が残る");
        }

        private sealed class RecordingView : IExplainerView
        {
            public ExplainerViewContext Context;
            public ExplainerSnapshot Last;
            public bool Disposed;
            public RectTransform StageArea => null;
            public void Build(ExplainerViewContext context) => Context = context;
            public void Render(ExplainerSnapshot snapshot) => Last = snapshot;
            public void Dispose() => Disposed = true;
        }

        [UnityTest]
        public IEnumerator 画面は差し替えられる()
        {
            var view = new RecordingView();
            ExplainerHost.ViewFactory = () => view;
            yield return OpenLesson();
            Open();
            Assert.AreSame(view, Host.View);
            view.Context.Controls.GoToScene(3);
            Assert.AreEqual(3, view.Last.Scene);
            Assert.AreEqual(4, view.Context.Initial.SceneTitles.Count);
            view.Context.Close();
            Assert.IsTrue(view.Disposed);
            Assert.IsNull(Host);
        }
    }
}
