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

    public class FacilityPropsTests
    {
        private static readonly Subject[] OnlyMath = { Subject.Mathematics };

        private static Rect Area(PropSpot s)
        {
            var h = s.HalfExtents;
            return new Rect(s.Position.x - h.x, s.Position.z - h.y, h.x * 2f, h.y * 2f);
        }

        [Test]
        public void 家具は大広間の中で_柱にも互いにも重ならない()
        {
            var spots = FacilityProps.Spots(OnlyMath);
            var floor = spots.Where(s => s.OnFloor).ToList();
            var hall = FacilityLayout.HallHalfSize;
            foreach (var s in spots)
            {
                var a = Area(s);
                Assert.That(a.xMin, Is.GreaterThanOrEqualTo(-hall - 1e-3f), s.Kind.ToString());
                Assert.That(a.xMax, Is.LessThanOrEqualTo(hall + 1e-3f), s.Kind.ToString());
                Assert.That(a.yMin, Is.GreaterThanOrEqualTo(-hall - 1e-3f), s.Kind.ToString());
                Assert.That(a.yMax, Is.LessThanOrEqualTo(hall + 1e-3f), s.Kind.ToString());
            }
            for (var i = 0; i < floor.Count; i++)
            {
                for (var j = i + 1; j < floor.Count; j++)
                    Assert.IsFalse(Area(floor[i]).Overlaps(Area(floor[j])), floor[i].Kind + " と " + floor[j].Kind + " が重なる");
                foreach (var p in FacilityProps.PillarCenters())
                {
                    var a = Area(floor[i]);
                    var nearest = new Vector2(Mathf.Clamp(p.x, a.xMin, a.xMax), Mathf.Clamp(p.z, a.yMin, a.yMax));
                    Assert.Greater(Vector2.Distance(nearest, new Vector2(p.x, p.z)), FacilityProps.PillarRadius, floor[i].Kind + " が柱に重なる");
                }
            }
            // ホワイトボードどうし・柱とも重ならない（壁に掛ける幅で調べる）
            var boards = spots.Where(s => s.Kind == PropKind.Whiteboard).ToList();
            Assert.AreEqual(4, boards.Count, "分野ごとに1枚");
            foreach (var b in boards)
                foreach (var p in FacilityProps.PillarCenters())
                {
                    var a = Area(b);
                    var nearest = new Vector2(Mathf.Clamp(p.x, a.xMin, a.xMax), Mathf.Clamp(p.z, a.yMin, a.yMax));
                    Assert.Greater(Vector2.Distance(nearest, new Vector2(p.x, p.z)), FacilityProps.PillarRadius, "ホワイトボードが柱に重なる");
                }
        }

        [Test]
        public void 家具はブースの場所_スタート地点_中央の通路をふさがない()
        {
            // どの区画にも6個までブースが置かれうるので、すべての候補の場所を調べる
            var allSlots = new List<Vector3>();
            foreach (var subject in FacilityLayout.Subjects)
            {
                var ids = Enumerable.Range(0, FacilityLayout.MaxBoothsPerZone)
                    .Select(i => LessonId.Parse(SubjectPrefix(subject) + ".unit.l" + i));
                allSlots.AddRange(FacilityLayout.BoothPositions(ids).Values);
            }
            foreach (var s in FacilityProps.Spots(new Subject[0]).Where(s => s.OnFloor))
            {
                // 教材が無い区画の木箱・コーンは、ブースがまだ無いので候補の場所に置いてよい（教材が入れば消える）
                if (s.Kind == PropKind.Crate || s.Kind == PropKind.Cone) continue;
                foreach (var slot in allSlots)
                    Assert.Greater(Vector2.Distance(new Vector2(s.Position.x, s.Position.z), new Vector2(slot.x, slot.z)), 2.5f, s.Kind + " がブースの場所に近い");
                var spawn = FacilityLayout.SpawnPosition;
                Assert.Greater(Vector2.Distance(new Vector2(s.Position.x, s.Position.z), new Vector2(spawn.x, spawn.z)), 3f, s.Kind + " がスタート地点に近い");
                Assert.Greater(Mathf.Abs(s.Position.x), 1.6f, s.Kind + " が中央の通路にある");
            }
        }

        private static string SubjectPrefix(Subject s) =>
            s == Subject.Mathematics ? "math" : s == Subject.Physics ? "physics" : s == Subject.Information ? "info" : "eng";

        [Test]
        public void 準備中の木箱は教材の無い区画にだけ置く()
        {
            var spots = FacilityProps.Spots(OnlyMath);
            var crateZones = spots.Where(s => s.Kind == PropKind.Crate).Select(s => s.Subject.Value).Distinct().ToList();
            CollectionAssert.AreEquivalent(new[] { Subject.Physics, Subject.Information, Subject.Engineering }, crateZones);
            Assert.IsFalse(FacilityProps.Spots(FacilityLayout.Subjects.ToList()).Any(s => s.Kind == PropKind.Crate || s.Kind == PropKind.Cone),
                "全分野に教材があれば準備中の物は無い");
        }

        [Test]
        public void ホワイトボードの式は分野ごとにある()
        {
            foreach (var s in FacilityLayout.Subjects) Assert.IsNotEmpty(FacilityProps.WhiteboardText(s));
            StringAssert.Contains("aRb ∧ bRc ⇒ aRc", FacilityProps.WhiteboardText(Subject.Mathematics));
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
            game.OpenLesson(game.Booths.Single(b => b.LessonId.Value == "math.sets.binary-relation").LessonId);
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
            game.OpenLesson(game.Booths.Single(b => b.LessonId.Value == "math.sets.binary-relation").LessonId);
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
            game.OpenLesson(game.Booths.Single(b => b.LessonId.Value == "math.sets.binary-relation").LessonId);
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
        public IEnumerator 施設に家具があり_床の家具は通り抜けられない()
        {
            yield return null;
            var props = GameObject.Find("Props");
            Assert.IsNotNull(props);
            var expected = FacilityProps.Spots(game.Catalog.Lessons.Select(l => l.Subject).Distinct().ToList());
            Assert.AreEqual(expected.Count, props.transform.childCount);
            Assert.AreEqual(expected.Count(s => s.OnFloor), props.GetComponentsInChildren<BoxCollider>().Length);
        }
    }
}
