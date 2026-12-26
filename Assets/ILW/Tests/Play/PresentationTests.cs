using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Game;
using ILW.Learning.Core;
using ILW.LearningUI;
using ILW.LessonViews.Math.Sets;
using ILW.Lessons.Math.Sets;
using ILW.Visualization.Audio;
using ILW.Visualization.Graph;
using ILW.Visualization.LowPoly;
using ILW.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>演出（S8）。見た目だけを変え、モデル・計算結果・頂点の位置を変えないことも確かめる。</summary>
    public class GraphAnimationTests
    {
        private GameObject root;

        [SetUp]
        public void Make() => root = new GameObject("GraphTestRoot");

        [TearDown]
        public void Clean() => Object.DestroyImmediate(root);

        private static GraphModel Model(int n, params (int, int)[] edges)
        {
            var m = new GraphModel();
            var pos = GraphLayouts.Circle(n, 1.5f);
            for (var i = 0; i < n; i++) m.AddNode(new GraphNode((i + 1).ToString(), pos[i], Color.white));
            foreach (var (a, b) in edges) m.AddEdge(new GraphEdge(a, b, EdgeStyle.Normal));
            return m;
        }

        [Test]
        public void 新しい頂点はふくらんで現れ_辺は頂点の後に根元から伸びる()
        {
            var g = GraphView.Create(root.transform);
            g.Show(Model(3, (0, 1), (1, 2)));
            Assert.AreEqual(0f, g.NodeAppear(0));
            Assert.AreEqual(0f, g.EdgeGrowth(0));
            g.Tick(GraphView.AppearDuration * 0.3f);
            Assert.AreEqual(0f, g.EdgeGrowth(0), "頂点が現れる前は辺は伸びない");
            for (var i = 0; i < 60; i++) g.Tick(1f / 60f);
            Assert.AreEqual(1f, g.NodeAppear(0));
            Assert.AreEqual(1f, g.EdgeGrowth(0));
            Assert.AreEqual(1f, g.EdgeGrowth(1));
        }

        [Test]
        public void 前から描いていた辺は伸ばし直さず_新しく増えた辺だけ伸びる()
        {
            var g = GraphView.Create(root.transform);
            g.Show(Model(3, (0, 1)));
            g.SnapToTargets();
            g.Show(Model(3, (0, 1), (1, 2)));
            Assert.AreEqual(1f, g.EdgeGrowth(0), "(1,2) は前からある");
            Assert.AreEqual(0f, g.EdgeGrowth(1), "(2,3) は新しい");
            Assert.AreEqual(1f, g.NodeAppear(0), "頂点は作り直さない");
            Assert.AreEqual(2, g.Model.Edges.Count, "演出はモデルを変えない");
        }

        [Test]
        public void 正解の演出は頂点の位置を変えずに終わり_不正解の揺れは元の位置に戻る()
        {
            var g = GraphView.Create(root.transform);
            g.Show(Model(4, (0, 1)));
            g.SnapToTargets();
            var before = Enumerable.Range(0, 4).Select(g.NodePosition).ToList();
            var place = g.transform.localPosition;

            g.PlayCorrect();
            Assert.IsTrue(g.IsCelebrating);
            for (var i = 0; i < 20; i++)
            {
                g.Tick(1f / 60f);
                for (var k = 0; k < 4; k++) Assert.AreEqual(before[k], g.NodePosition(k), "頂点の位置（図の意味）は変えない");
            }
            for (var i = 0; i < 60; i++) g.Tick(1f / 60f);
            Assert.IsFalse(g.IsCelebrating);

            g.PlayWrong();
            g.Tick(0.05f);
            Assert.IsTrue(g.IsShaking);
            Assert.AreNotEqual(place, g.transform.localPosition, "揺れている");
            for (var i = 0; i < 60; i++) g.Tick(1f / 60f);
            Assert.IsFalse(g.IsShaking);
            Assert.AreEqual(place, g.transform.localPosition, "元の位置に戻る");
        }

        [Test]
        public void 現れる演出は元の大きさで終わる()
        {
            var go = new GameObject("Board");
            go.transform.SetParent(root.transform, false);
            go.transform.localScale = new Vector3(2f, 3f, 1f);
            var s = ScaleIn.Attach(go, Vector3.up, 0.3f);
            Assert.Less(go.transform.localScale.y, 0.01f);
            Assert.AreEqual(2f, go.transform.localScale.x, "指定しない向きはそのまま");
            for (var i = 0; i < 30; i++) s.Advance(1f / 60f);
            Assert.AreEqual(new Vector3(2f, 3f, 1f), go.transform.localScale);
        }
    }

    public class KinsokuTests
    {
        private GameObject canvasObject;

        [TearDown]
        public void Clean() => Object.DestroyImmediate(canvasObject);

        private Text MakeLabel(float width)
        {
            var canvas = UiKit.CreateCanvas("KinsokuTestCanvas", 99);
            canvasObject = canvas.gameObject;
            var t = UiKit.CreateText("Label", canvas.transform, "", 20, Color.white, TextAnchor.UpperLeft,
                new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);
            t.rectTransform.sizeDelta = new Vector2(width, 600);
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static List<int> LineStarts(Text t)
        {
            var gen = new TextGenerator();
            gen.Populate(t.text, t.GetGenerationSettings(t.rectTransform.rect.size));
            return gen.lines.Select(l => l.startCharIdx).ToList();
        }

        [Test]
        public void 句読点やとじかっこは行の頭に来ない_元の文は変えない()
        {
            var t = MakeLabel(230f);
            var checkedLines = 0;
            for (var k = 1; k <= 24; k++)
            {
                // 長さを1文字ずつ変えて、句読点がちょうど行の頭に来る場合を必ず含める
                var source = new string('あ', k) + "。（いまの関係 R での理由）、" + new string('か', 30 - k) + "」。";
                UiKit.SetWrapped(t, source);
                Assert.AreEqual(source, UiKit.Plain(t), "元の文はそのまま取り出せる");
                Assert.AreEqual(source.Replace(' ', ' '), t.text.Replace("\n", ""), "足したのは改行だけ");
                foreach (var start in LineStarts(t))
                {
                    if (start <= 0 || start >= t.text.Length) continue;
                    checkedLines++;
                    Assert.AreEqual(-1, KinsokuText.NoLineStart.IndexOf(t.text[start]), "k=" + k + "：「" + t.text[start] + "」が行の頭にある\n" + t.text);
                    var end = t.text[start - 1] == '\n' ? start - 2 : start - 1;
                    Assert.AreEqual(-1, KinsokuText.NoLineEnd.IndexOf(t.text[end]), "k=" + k + "：「" + t.text[end] + "」が行の終わりにある\n" + t.text);
                }
            }
            Assert.Greater(checkedLines, 24, "折り返しのある文を調べた");
        }
    }

    public class BlackboardTests
    {
        [Test]
        public void 黒板の式は分野ごとにあり正しい式だけ()
        {
            foreach (Subject s in System.Enum.GetValues(typeof(Subject))) Assert.IsNotEmpty(CampusBuilder.BlackboardFormula(s));
            StringAssert.Contains("aRb ∧ bRc ⇒ aRc", CampusBuilder.BlackboardFormula(Subject.Mathematics));
            foreach (var unit in new[] { "論理と写像", "整数", "数え上げ", "確率", "グラフ理論", "情報と符号", "オートマトン" }) StringAssert.DoesNotContain("aRb", CampusBuilder.BlackboardFormula(Subject.Mathematics, unit), unit + "室には、その部屋の式を書く");
            StringAssert.Contains("V = RI", CampusBuilder.BlackboardFormula(Subject.Engineering, "回路"));
            StringAssert.Contains("Z<sup>2</sup> = R<sup>2</sup>", CampusBuilder.BlackboardFormula(Subject.Engineering, "交流"));
            StringAssert.Contains("ショックレー", CampusBuilder.BlackboardFormula(Subject.Engineering, "半導体"));
            StringAssert.Contains("経路", CampusBuilder.BlackboardFormula(Subject.Information, "ネットワーク"));
            StringAssert.Contains("機密性", CampusBuilder.BlackboardFormula(Subject.Information, "情報セキュリティ"));
            StringAssert.Contains("鍵", CampusBuilder.BlackboardFormula(Subject.Information, "暗号"));
            StringAssert.Contains("多層防御", CampusBuilder.BlackboardFormula(Subject.Information, "安全な設計"));
            StringAssert.Contains("lim", CampusBuilder.BlackboardFormula(Subject.Mathematics, "微分"));
            StringAssert.Contains("∫", CampusBuilder.BlackboardFormula(Subject.Mathematics, "積分"));
            StringAssert.Contains("∇", CampusBuilder.BlackboardFormula(Subject.Mathematics, "多変数"));
            StringAssert.Contains("ド・モルガン", CampusBuilder.BlackboardFormula(Subject.Engineering, "論理回路"));
        }
    }

    [Timeout(60000)]
    public class LessonPresentationTests
    {
        private GameBootstrap game;
        private HashSet<GameObject> before;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.captureDeltaTime = 1f / 60f;
            before = new HashSet<GameObject>(SceneManager.GetActiveScene().GetRootGameObjects());
            game = new GameObject("Game").AddComponent<GameBootstrap>();
            game.StartGame();
            game.ReadDeviceInput = false;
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

        [UnityTest]
        public IEnumerator 教材を開くと背景の板が開き_音が鳴る()
        {
            game.OpenLesson(ILW.Learning.Core.LessonId.Parse("math.sets.binary-relation"));
            Assert.AreEqual(Sfx.Kind.Open, Sfx.LastPlayed);
            var board = game.Stage.Find("Backdrop");
            Assert.Less(board.localScale.y, 0.5f, "開き始め");
            for (var i = 0; i < 40; i++) yield return null;
            Assert.AreEqual(1f, board.localScale.y, 1e-4f, "開ききる");
            Assert.IsNull(board.GetComponent<ScaleIn>(), "終わったら演出の部品は消える");
        }

        [UnityTest]
        public IEnumerator 推移閉包のステップを自動で再生し最後で止まる()
        {
            game.OpenLesson(ILW.Learning.Core.LessonId.Parse("math.sets.binary-relation"));
            yield return null;
            View.SetMode(RelationViewMode.Closure);
            game.LessonPanel.FindButton("Closure_Transitive").onClick.Invoke();
            game.LessonPanel.FindButton("StepPlay").onClick.Invoke();
            Assert.IsTrue(View.IsPlaying);
            Assert.AreEqual(0, View.State.Step);
            var count = View.Result.TransitiveSteps.Count;
            for (var k = 1; k < count; k++)
            {
                View.TickPlayback(BinaryRelationView.PlayInterval * 0.5f);
                Assert.AreEqual(k - 1, View.State.Step, "間隔の途中では進まない");
                View.TickPlayback(BinaryRelationView.PlayInterval * 0.5f);
                Assert.AreEqual(k, View.State.Step);
                StringAssert.Contains(game.Session.Snapshot.Steps[k].Title, View.InfoText, "そのステップの計算過程を出す");
            }
            Assert.IsFalse(View.IsPlaying, "最後のステップで止まる");
            View.TickPlayback(BinaryRelationView.PlayInterval * 2f);
            Assert.AreEqual(count - 1, View.State.Step);

            // 再生中に関係を変えると止まる
            game.LessonPanel.FindButton("StepPlay").onClick.Invoke();
            Assert.IsTrue(View.IsPlaying);
            game.LessonPanel.FindButton("Cell_0_3").onClick.Invoke();
            Assert.IsFalse(View.IsPlaying);
        }

        [UnityTest]
        public IEnumerator 答え合わせで正解なら頂点が跳ね_不正解なら図が揺れる()
        {
            game.OpenLesson(ILW.Learning.Core.LessonId.Parse("math.sets.binary-relation"));
            yield return null;
            View.SetExerciseMode(true);
            View.StartExercise(RelationExercises.Hasse, 6);
            View.CheckAnswer(); // 空の解答は不正解（≤ は反射的なので対角線が要る）
            Assert.IsFalse(View.LastGrade.Correct);
            Assert.IsTrue(View.Graph.IsShaking);
            Assert.AreEqual(Sfx.Kind.Wrong, Sfx.LastPlayed);

            var order = ((RelationExerciseData)View.CurrentExercise.Data).Relation;
            for (var a = 0; a < order.Size; a++)
                for (var b = 0; b < order.Size; b++)
                    if (order.Contains(a, b)) game.LessonPanel.FindButton("ExCell_" + a + "_" + b).onClick.Invoke();
            View.CheckAnswer();
            Assert.IsTrue(View.LastGrade.Correct, View.FeedbackText);
            Assert.IsTrue(View.Graph.IsCelebrating);
            Assert.AreEqual(Sfx.Kind.Correct, Sfx.LastPlayed);
        }

        [UnityTest]
        public IEnumerator ロビーの案内板は部屋が増えても読める大きさで_板に収まる()
        {
            yield return null;
            var text = GameObject.Find("GuideBoard").GetComponentInChildren<TMPro.TextMeshPro>();
            text.ForceMeshUpdate();
            foreach (var room in game.Plan.Rooms) StringAssert.Contains(room.Name, text.text);
            Assert.GreaterOrEqual(text.fontSize, 1.1f, "文字の大きさ（1.15 で読めることを画面で確かめた。折り返さないと約 0.5 まで縮む）");
            Assert.IsFalse(text.isTextOverflowing, "板からはみ出さない");
        }

        [UnityTest]
        public IEnumerator 部屋ごとに机と黒板と本棚があり_床の家具は通り抜けられない()
        {
            yield return null;
            foreach (var room in game.Plan.Rooms)
            {
                var r = GameObject.Find("Room_" + room.Name);
                Assert.IsNotNull(r, room.Name);
                var desks = r.GetComponentsInChildren<Transform>().Where(x => x.name == "Desk").ToList();
                Assert.AreEqual(4, desks.Count, room.Name + " の机");
                Assert.IsTrue(desks.All(d => d.GetComponent<BoxCollider>() != null), "机には当たり判定");
                Assert.AreEqual(2, r.GetComponentsInChildren<Transform>().Count(x => x.name == "Shelf"), room.Name + " の本棚");
                Assert.IsTrue(r.GetComponentsInChildren<Transform>().Any(x => x.name == "Blackboard"), room.Name + " の黒板");
            }
        }
    }
}
