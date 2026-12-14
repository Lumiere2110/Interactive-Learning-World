using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Game;
using ILW.Learning.Core;
using ILW.LessonViews.Math.Sets;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using ILW.Save;
using ILW.Visualization.Graph;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>練習問題の画面（S7）。ボタンを押して答え、採点と成績が画面に出ることを確かめる。</summary>
    [Timeout(60000)]
    public class ExerciseViewTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.ReadDeviceInput = false;
            yield return null;
            game.OpenLesson(game.Booths.Single(b => b.LessonId.Value == "math.sets.binary-relation").LessonId);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.captureDeltaTime = 0f;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        private BinaryRelationView View => (BinaryRelationView)game.LessonPanel.View;
        private RelationExerciseData Data => (RelationExerciseData)View.CurrentExercise.Data;

        private void Click(string name)
        {
            var b = game.LessonPanel.FindButton(name);
            Assert.IsNotNull(b, "ボタン " + name + " が画面にある");
            b.onClick.Invoke();
        }

        /// <summary>解答の表を target と同じになるようマスを押す。</summary>
        private void FillMatrix(BinaryRelation target)
        {
            var current = View.AnswerMatrix;
            for (var a = 0; a < target.Size; a++)
                for (var b = 0; b < target.Size; b++)
                    if (current[a, b] != target.Contains(a, b)) Click("ExCell_" + a + "_" + b);
        }

        [UnityTest]
        public IEnumerator タブで練習問題に切り替えると観察の部品が隠れて問題が出る()
        {
            Click("ViewTab_Exercise");
            yield return null;
            Assert.IsTrue(View.ExerciseMode);
            Assert.IsNull(game.LessonPanel.FindButton("Preset_leq"), "観察の部品は隠れる");
            Assert.IsNull(game.LessonPanel.FindButton("Prop_Symmetric"));
            Assert.IsNotNull(game.LessonPanel.FindButton("ExCheck"));
            Assert.IsNotNull(View.CurrentExercise);
            Assert.IsNotEmpty(View.PromptText);
            Assert.AreEqual(Data.Set.Size, View.Graph.NodeCount, "3D は問題の図");
            StringAssert.Contains("0 / 0", View.ScoreText);

            Click("ViewTab_Observe");
            yield return null;
            Assert.IsFalse(View.ExerciseMode);
            Assert.IsNotNull(game.LessonPanel.FindButton("Preset_leq"));
            Assert.IsNull(game.LessonPanel.FindButton("ExCheck"));
            Assert.AreEqual(Result().Set.Size, View.Graph.NodeCount, "3D は観察中の関係に戻る");
        }

        private BinaryRelationResult Result() => game.Session.Snapshot.ResultAs<BinaryRelationResult>();

        [UnityTest]
        public IEnumerator 性質の問題_正しく選ぶと正解で成績が増え_答え直しは数えない()
        {
            Click("ViewTab_Exercise");
            View.StartExercise(RelationExercises.Properties, 5);
            yield return null;
            var truth = RelationProperties.CheckAll(Data.Relation).Where(c => c.Holds).Select(c => c.Property.ToString()).ToList();
            foreach (var id in truth) Click("ExChoice_" + id);
            CollectionAssert.AreEquivalent(truth, View.SelectedChoices);
            Click("ExCheck");
            yield return null;
            Assert.IsTrue(View.LastGrade.Correct, View.FeedbackText);
            StringAssert.Contains("正解", View.FeedbackText);
            StringAssert.Contains("正解 1 / 1", View.ScoreText);

            Click("ExCheck");
            StringAssert.Contains("正解 1 / 1", View.ScoreText, "同じ問題の答え直しは数えない");

            // 次の問題で、わざと1つ多く選ぶ
            Click("ExNext");
            yield return null;
            var checks = RelationProperties.CheckAll(Data.Relation);
            foreach (var c in checks.Where(c => c.Holds)) Click("ExChoice_" + c.Property);
            var notHolding = checks.First(c => !c.Holds); // 6つ全部が成り立つ関係は無い（反射と非反射は n≥1 で両立しない）
            Click("ExChoice_" + notHolding.Property);
            Click("ExCheck");
            yield return null;
            Assert.IsFalse(View.LastGrade.Correct);
            StringAssert.Contains("不正解", View.FeedbackText);
            StringAssert.Contains(game.Session.Definition.Text("name." + notHolding.Property) + "は成り立たない", View.FeedbackText, "理由を出す");
            StringAssert.Contains("正解 1 / 2", View.ScoreText);
        }

        [UnityTest]
        public IEnumerator 同値関係の問題_マスを押して答え_加えた対は緑で描かれる()
        {
            Click("ViewTab_Exercise");
            View.StartExercise(RelationExercises.Equivalence, 3);
            yield return null;
            var r = Data.Relation;
            var target = RelationClosures.Equivalence(r);
            var added = target.Count - r.Count;
            FillMatrix(target);
            yield return null;
            Assert.AreEqual(added, View.CurrentGraph.Model.Count(EdgeStyle.Added), "加えた対は緑");
            Assert.AreEqual(0, View.CurrentGraph.Model.Count(EdgeStyle.Missing));
            Click("ExCheck");
            Assert.IsTrue(View.LastGrade.Correct, View.FeedbackText);

            // もとの対を1つ消すと赤い点線で出て、不正解の理由が出る
            var p = r.Pairs[0];
            Click("ExCell_" + p.First + "_" + p.Second);
            yield return null;
            Assert.AreEqual(1, View.CurrentGraph.Model.Count(EdgeStyle.Missing));
            Assert.IsNull(View.LastGrade, "解答を変えたら前の答え合わせは消える");
            Click("ExCheck");
            Assert.IsFalse(View.LastGrade.Correct);
            StringAssert.Contains("消している", View.FeedbackText);
        }

        [UnityTest]
        public IEnumerator ハッセ図の問題_図は被覆関係で_線をたどった組を答えると正解()
        {
            Click("ViewTab_Exercise");
            View.StartExercise(RelationExercises.Hasse, 2);
            yield return null;
            var d = Data;
            var edges = View.CurrentGraph.Model.Edges;
            Assert.AreEqual(d.Order.CoverRelation.Count, edges.Count);
            Assert.IsTrue(edges.All(e => !e.Directed));
            Assert.IsFalse(View.AnswerMatrix.Cast<bool>().Any(x => x), "解答欄は空");
            FillMatrix(d.Relation);
            Click("ExCheck");
            Assert.IsTrue(View.LastGrade.Correct, View.FeedbackText);
            Click("ExRetry");
            Assert.IsFalse(View.AnswerMatrix.Cast<bool>().Any(x => x), "解答を戻すと空に戻る");
        }

        [UnityTest]
        public IEnumerator 観察の説明は教材の解説と用語の定義を出す()
        {
            View.FocusProperty(RelationProperty.Symmetric);
            yield return null;
            var body = game.Session.Explanations.Single(e => e.Key == "property.Symmetric").Body;
            StringAssert.Contains(body, View.InfoText);
            StringAssert.Contains("(1,2) は R に入っているのに", View.InfoText, "初期状態 ≤ の対称律の反例");
            StringAssert.Contains(game.Session.Definition.Terms.Single(t => t.Term == "対称律").Definition, View.InfoText);
        }
    }

    /// <summary>進捗の保存と復元（S7 の完了条件：進捗が保存・復元される）。</summary>
    [Timeout(60000)]
    public class SaveFlowTests
    {
        private HashSet<GameObject> before;
        private MemorySaveStore store;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            store = new MemorySaveStore();
            GameBootstrap.SaveStoreFactory = () => store; // 2つのゲームで同じ置き場所を使う＝再起動の代わり
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            GameBootstrap.SaveStoreFactory = () => new MemorySaveStore();
            Time.captureDeltaTime = 0f;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;
        }

        private static IEnumerator StartGame(System.Action<GameBootstrap> got)
        {
            var g = new GameObject("Game").AddComponent<GameBootstrap>();
            g.ReadDeviceInput = false;
            yield return null;
            got(g);
        }

        private static BinaryRelationView ViewOf(GameBootstrap g) => (BinaryRelationView)g.LessonPanel.View;

        [UnityTest]
        public IEnumerator 教材の状態と練習問題の成績は保存され_次に開くと戻る()
        {
            GameBootstrap game = null;
            yield return StartGame(g => game = g);
            var id = game.Booths.Single(b => b.LessonId.Value == "math.sets.binary-relation").LessonId;
            game.OpenLesson(id);
            game.LessonPanel.FindButton("Preset_mod2").onClick.Invoke();
            game.LessonPanel.FindButton("Cell_0_1").onClick.Invoke(); // 手で1マス変える → custom
            var saved = game.Session.Snapshot.Parameters.ToDictionary(kv => kv.Key, kv => kv.Value);
            var view = ViewOf(game);
            view.SetExerciseMode(true);
            view.StartExercise(RelationExercises.Hasse, 4);
            var order = ((RelationExerciseData)view.CurrentExercise.Data).Relation;
            for (var a = 0; a < order.Size; a++)
                for (var b = 0; b < order.Size; b++)
                    if (order.Contains(a, b)) game.LessonPanel.FindButton("ExCell_" + a + "_" + b).onClick.Invoke();
            view.CheckAnswer();
            Assert.IsTrue(view.LastGrade.Correct, view.FeedbackText);
            Assert.GreaterOrEqual(store.SaveCount, 1, "答え合わせのたびに保存する");
            game.CloseLesson();
            StringAssert.Contains("\"hasse\": {\"attempts\": 1, \"correct\": 1}", store.Json);

            // 再起動の代わりに、ゲームを作り直して同じ置き場所から読む
            Object.Destroy(game.gameObject);
            yield return null;
            foreach (var go in SceneManager.GetActiveScene().GetRootGameObjects())
                if (!before.Contains(go)) Object.Destroy(go);
            yield return null;

            GameBootstrap again = null;
            yield return StartGame(g => again = g);
            CollectionAssert.IsEmpty(again.SaveProblems);
            again.OpenLesson(id);
            foreach (var kv in saved)
                Assert.AreEqual(kv.Value, again.Session.Snapshot.Parameters[kv.Key], kv.Key + " が戻る");
            Assert.AreEqual(RelationPresets.Custom, again.Session.Snapshot.Parameters[BinaryRelationLesson.PresetParameter].AsChoice);
            var v2 = ViewOf(again);
            v2.SetExerciseMode(true);
            v2.StartExercise(RelationExercises.Hasse, 9);
            StringAssert.Contains("正解 1 / 1", v2.ScoreText, "成績も戻る");
            StringAssert.DoesNotContain("戻せなかった", again.LessonPanel.NoticeText);
        }

        [UnityTest]
        public IEnumerator 教材を開いたままゲームを終えても続きが残る()
        {
            GameBootstrap game = null;
            yield return StartGame(g => game = g);
            game.OpenLesson(game.Booths.Single(b => b.LessonId.Value == "math.sets.binary-relation").LessonId);
            game.LessonPanel.FindButton("Preset_divides").onClick.Invoke();
            Object.Destroy(game.gameObject);
            yield return null;
            Assert.IsNotNull(store.Json);
            StringAssert.Contains("\"choice\": \"divides\"", store.Json);
        }

        [UnityTest]
        public IEnumerator 壊れた保存データは理由を出して最初から始める()
        {
            store.Json = "{ 壊れている";
            GameBootstrap game = null;
            yield return StartGame(g => game = g);
            Assert.IsNotEmpty(game.SaveProblems, "黙って捨てない");
            game.OpenLesson(game.Booths.Single(b => b.LessonId.Value == "math.sets.binary-relation").LessonId);
            Assert.AreEqual(BinaryRelationLesson.InitialPreset, game.Session.Snapshot.Parameters[BinaryRelationLesson.PresetParameter].AsChoice);
        }

        [UnityTest]
        public IEnumerator 戻せない状態は理由を出して最初から始め_その状態は消す()
        {
            var record = new ProgressRecord();
            var id = LessonId.Parse(BinaryRelationLesson.IdText);
            record.Lesson(id).SetState(new Dictionary<string, ParameterValue>
            {
                { BinaryRelationLesson.SizeParameter, ParameterValue.Integer(99) },
                { BinaryRelationLesson.PresetParameter, ParameterValue.Choice(RelationPresets.Full) },
                { BinaryRelationLesson.RelationParameter, ParameterValue.Matrix(new bool[2, 2]) },
            });
            store.Json = ProgressSerializer.ToJson(record);
            GameBootstrap game = null;
            yield return StartGame(g => game = g);
            game.OpenLesson(id);
            StringAssert.Contains("戻せなかった", game.LessonPanel.NoticeText);
            Assert.AreEqual(BinaryRelationLesson.InitialSize, game.Session.Snapshot.Parameters[BinaryRelationLesson.SizeParameter].AsInteger);
            game.CloseLesson();
            StringAssert.DoesNotContain("99", store.Json, "戻せなかった状態は残さず、閉じたときの状態で上書きする");
        }
    }
}
