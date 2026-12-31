using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.EMBuilding.Layout;
using ILW.Experiments;
using ILW.Game;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.LearningUI.Guided;
using ILW.Learning.Core.Guided;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>教材の開け閉めで物が残らないか・答えを選ばずに答え合わせしたとき。結果の数値は [QA] の記録に出す。</summary>
    [Timeout(180000)]
    public class QualityStabilityTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;

        private static IEnumerable<string> FloorIds() => EMBuildingLayout.FloorLessons.Where(f => f.Key > 1).Select(f => f.Value.First());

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

        private void Open(string id)
        {
            var floor = game.EMPlan.FloorOf(id).Number;
            game.GoToFloor(floor);
            game.UseTerminal(game.EM.TerminalOf(floor));
            game.Menus.FindButton("Pick_" + id).onClick.Invoke();
            Assert.AreEqual(GameState.InLesson, game.States.State);
        }

        private static int Count<T>() where T : Object => Resources.FindObjectsOfTypeAll<T>().Length;

        /// <summary>階ごとに 1 教材。図の種類が違うものを一通り試す。</summary>
        [UnityTest]
        public IEnumerator 教材を何度開け閉めしても_画面の部品が増え続けない([ValueSource(nameof(FloorIds))] string id)
        {
            int objects = 0, meshes = 0, materials = 0, textures = 0;
            const int warm = 2, rounds = 10;
            for (var i = 0; i < rounds; i++)
            {
                if (i == warm) { objects = Count<GameObject>(); meshes = Count<Mesh>(); materials = Count<Material>(); textures = Count<Texture>(); }
                Open(id);
                yield return null;
                game.LessonPanel.FindButton("Step_experiment")?.onClick.Invoke();
                yield return null;
                game.CloseLesson();
                yield return null;
                yield return null;
            }
            Debug.Log("[QA] 開け閉め " + (rounds - warm) + " 回で増えた数 " + id + "：GameObject " + (Count<GameObject>() - objects) + " Mesh " + (Count<Mesh>() - meshes) +
                " Material " + (Count<Material>() - materials) + " Texture " + (Count<Texture>() - textures));
            Assert.LessOrEqual(Count<GameObject>() - objects, rounds, "開け閉めのたびに GameObject が残っている");
        }

        // ---- ガイドの共通画面 ----

        private const string Guide = @"{""format"":1,""startStepId"":""u"",""scenarios"":{},
          ""recoveries"":{""r"":{""explanationKey"":""t"",""focusIds"":[],""waitFor"":[]}},
          ""assessments"":{""a"":{""evaluatorId"":""x"",""kindId"":""x"",""questionGroupId"":""x"",""inputFormat"":""choice"",
            ""seedPolicy"":""fixed"",""visibility"":""guided"",""recoveryRefs"":{""unknown"":""r""}}},
          ""steps"":[{""id"":""u"",""phases"":[{""phase"":""act"",""explanationKey"":""t"",""focusIds"":[],""waitFor"":[""accepted-operation""]}],""next"":null}]}";

        /// <summary>実際の教材と同じく、元に戻すときも版（Revision）が進む接続役。</summary>
        private sealed class VersionedSource : ILearningSourceAdapter
        {
            public LearningSourcePosition Position { get; private set; } = new LearningSourcePosition("qa", 1, 0);
            public bool TryEnterPhase(LearningFrame frame, LearningPhaseDefinition phase, out string reason) { reason = null; return true; }
            public IDictionary<string, string> NarrationArguments(LearningFrame frame) => new Dictionary<string, string>();
            public LearningProjection Render(LearningRenderContext context) => new LearningProjection(new Dictionary<string, RectTransform>(), true);
            public void TickAnimation(float deltaTime) { }
            public void SetAnimationPaused(bool paused) { }
            public void Dispose() { }
            private void Move(int position) => Position = new LearningSourcePosition("qa", Position.Revision + 1, position);
            public void Change() => Move(Position.Position + 1);
            public bool TryRestore(LearningSourcePosition position, out string reason) { Move(position.Position); reason = null; return true; }
        }

        private static GuidedLessonCoordinator Create(VersionedSource source)
        {
            var texts = new Dictionary<string, string> { ["t"] = "説明" };
            return GuidedLessonCoordinator.Create(GuidedLessonParser.Parse(Guide, LessonId.Parse("math.test.qa"), texts, "qa"), texts, source);
        }

        [UnityTest]
        public IEnumerator ガイドの表示形式と速さを連打しても_部品が増えず進みもしない()
        {
            var c = Create(new VersionedSource());
            try
            {
                yield return null;
                c.SetPresentation(PresentationStyle.Blackboard);
                yield return null;
                yield return null;
                var first = Count<GameObject>();
                for (var i = 0; i < 60; i++)
                {
                    c.SetPresentation(i % 2 == 0 ? PresentationStyle.Simulator : PresentationStyle.Blackboard);
                    c.SetPacing(i % 3 == 0 ? PacingMode.Auto : PacingMode.Manual);
                    c.TogglePause();
                    c.Next();
                    c.Tick(5f);
                }
                yield return null;
                yield return null;
                Debug.Log("[QA] 表示形式を 60 回切り替えて増えた GameObject：" + (Count<GameObject>() - first));
                Assert.LessOrEqual(Count<GameObject>() - first, 5);
                Assert.AreEqual(LearningPhase.Act, c.State.Frame.Phase, "操作を待っている間は進まない");
                Assert.IsNull(c.Error);
            }
            finally { Object.Destroy(c.gameObject); }
            yield return null;
        }

        [UnityTest]
        [Explicit("既知の不具合：PR 2 の指摘 1（元に戻すと版が進む実教材では、授業へ復帰できない）")]
        public IEnumerator 既知の不具合_自由実験で変えた値を元に戻したら_授業へ復帰できる()
        {
            var source = new VersionedSource();
            var c = Create(source);
            try
            {
                yield return null;
                c.SetMode(LearningMode.FreeExperiment);
                source.Change();
                c.RestoreAndReturn();
                Assert.AreEqual(LearningMode.Guided, c.State.Mode, c.Error);
            }
            finally { Object.Destroy(c.gameObject); }
        }

        // ---- 答え合わせ ----

        [UnityTest]
        [Explicit("既知の不具合 QA-02：選ばずに答え合わせすると誤答 1 問として記録される（docs/CLAUDE_QUALITY_AUDIT.md）")]
        public IEnumerator 既知の不具合_選ばずに答え合わせしても成績に数えない()
        {
            Open(FloorIds().First());
            yield return null;
            game.LessonPanel.FindButton("ViewTab_Exercise").onClick.Invoke();
            var exercises = ((ILW.ExperimentUI.LabView)game.LessonPanel.View).Exercises;
            var kind = exercises.Current.KindId;
            Assert.AreEqual(AnswerFormat.SingleChoice, exercises.Current.Format);
            exercises.Check();
            var score = game.Progress.Lesson(LessonId.Parse(FloorIds().First())).Score(kind);
            Assert.AreEqual(0, score.Attempts, "選んでいないのに 1 問答えたことになった");
            exercises.ToggleChoice(((SingleChoice)exercises.Current).Correct);
            exercises.Check();
            Assert.AreEqual(1, game.Progress.Lesson(LessonId.Parse(FloorIds().First())).Score(kind).Correct);
        }
    }
}

namespace ILW.Tests.Play
{
    /// <summary>LAB の装置（棒・木・連結リスト・グラフ・呼び出しの木・地図・文字列）を開け閉めしたときに物が残らないか。</summary>
    [Timeout(180000)]
    public class QualityLabStabilityTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            GameBootstrap.SceneLoader = _ => { };
            GameBootstrap.FacilityOverride = GameBootstrap.Facility.AlgorithmLab;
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

        private static int Count<T>() where T : Object => Resources.FindObjectsOfTypeAll<T>().Length;

        [UnityTest]
        public IEnumerator LABの教材を何度開け閉めしても_画面の部品が増え続けない([Values("info.sort.bubble", "info.tree.bst", "info.ds.list",
            "info.graph.bfs", "info.basics.recursion", "info.graph.astar", "info.search.kmp")] string id)
        {
            int objects = 0, meshes = 0, materials = 0;
            const int warm = 2, rounds = 10;
            for (var i = 0; i < rounds; i++)
            {
                if (i == warm) { objects = Count<GameObject>(); meshes = Count<Mesh>(); materials = Count<Material>(); }
                game.OpenAlgorithm(LessonId.Parse(id));
                yield return null;
                yield return null;
                game.CloseLesson();
                yield return null;
                yield return null;
            }
            Debug.Log("[QA] 開け閉め " + (rounds - warm) + " 回で増えた数 " + id + "：GameObject " + (Count<GameObject>() - objects) +
                " Mesh " + (Count<Mesh>() - meshes) + " Material " + (Count<Material>() - materials));
            Assert.LessOrEqual(Count<GameObject>() - objects, rounds, "開け閉めのたびに GameObject が残っている");
        }
    }
}
