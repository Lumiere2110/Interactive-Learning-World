using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Game;
using ILW.Learning.Core;
using ILW.LessonViews.Info.Graph;
using ILW.Lessons.Info.Graph;
using ILW.Models.Info.Graph;
using ILW.Visualization.Graph;
using ILW.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ILW.Tests.Play
{
    /// <summary>2つ目の教材「最短経路」の画面：ボタンを押して「操作 → 計算 → 表示」が一致すること。</summary>
    [Timeout(60000)]
    public class ShortestPathViewTests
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
            game.OpenLesson(LessonId.Parse(ShortestPathLesson.IdText));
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

        private ShortestPathView View => (ShortestPathView)game.LessonPanel.View;
        private ShortestPathResult Result => game.Session.Snapshot.ResultAs<ShortestPathResult>();

        private void Click(string name)
        {
            var b = game.LessonPanel.FindButton(name);
            Assert.IsNotNull(b, "ボタン " + name + " が画面にある");
            b.onClick.Invoke();
        }

        [Test]
        public void 情報の区画にブースが立ち_準備中の木箱は消える()
        {
            var booth = game.Booths.Single(b => b.LessonId.Value == ShortestPathLesson.IdText);
            var c = FacilityLayout.ZoneCenter(Subject.Information);
            Assert.Less(Mathf.Abs(booth.transform.position.x - c.x), FacilityLayout.ZoneSize / 2f);
            Assert.Less(Mathf.Abs(booth.transform.position.z - c.z), FacilityLayout.ZoneSize / 2f);
            Assert.IsFalse(FacilityProps.Spots(game.Catalog.Lessons.Select(l => l.Subject).Distinct().ToList())
                .Any(s => s.Kind == PropKind.Crate && s.Subject == Subject.Information));
            Assert.AreEqual(game.Catalog.Lessons.Count, game.Booths.Count, "教材の数だけブースがある");
        }

        [Test]
        public void 開くと路線図と最短経路が描かれ_頂点の横に最短距離が出る()
        {
            Assert.IsNotNull(View);
            var r = Result;
            var model = View.CurrentGraph;
            Assert.AreEqual(r.Graph.VertexCount, View.Graph.NodeCount);
            Assert.AreEqual(r.Graph.Edges().Count(), model.Edges.Count, "辺はグラフの辺と1対1（無向は1本）");
            Assert.AreEqual(r.Path.Count - 1, model.Count(EdgeStyle.Path), "最短経路の辺が太い緑");
            for (var v = 0; v < r.Graph.VertexCount; v++)
                Assert.AreEqual(r.Dijkstra.Distances[v].ToString(), model.Nodes[v].Caption, "頂点の横の数は最短距離");
            foreach (var e in model.Edges) Assert.AreEqual(r.Graph.Weight(e.From, e.To).ToString(), e.Label, "辺の数は重み");
            StringAssert.Contains("A → C → B → D → E → F", View.InfoText);
            StringAssert.Contains("F：距離 13", View.TableText);
        }

        [Test]
        public void 重みのマスを押すと重みが変わり_無向なら反対側も同じになる()
        {
            Click("W_0_5"); // A–F：0 → 1
            Assert.AreEqual(1, Result.Graph.Weight(0, 5));
            Assert.AreEqual(1, Result.Graph.Weight(5, 0), "無向なので F–A も");
            Assert.AreEqual(1, Result.Distance);
            Assert.AreEqual(1, View.CurrentGraph.Count(EdgeStyle.Path));
            Assert.AreEqual(GraphPresets.Custom, Result.Preset);
        }

        [Test]
        public void ステップごとに確定と更新が図に出る()
        {
            var r = Result;
            Click("StepPrev"); // 結果 → 最後のステップ
            Assert.AreEqual(r.Dijkstra.Steps.Count - 1, View.Step);
            for (var k = r.Dijkstra.Steps.Count - 1; k >= 0; k--)
            {
                var step = r.Dijkstra.Steps[k];
                var m = View.CurrentGraph;
                Assert.AreEqual(step.Relaxations.Count(x => x.Updated), m.Count(EdgeStyle.NewlyAdded), "k=" + k + " 更新した辺");
                Assert.AreEqual(step.Relaxations.Count(x => !x.Updated), m.Count(EdgeStyle.Checked), "k=" + k + " 更新しなかった辺");
                Assert.AreEqual(k + 1, m.Nodes.Count(n => n.Color == ShortestPathGraphMapper.SettledColor), "確定した頂点の数");
                Assert.AreEqual(NodeStyle.Highlight, m.Nodes[step.Settled].Style, "いま確定した頂点を強調");
                StringAssert.Contains(game.Session.Snapshot.Steps[k + 1].Title, View.InfoText, "教材が作った計算過程の文");
                Click("StepPrev");
            }
            Assert.AreEqual(-1, View.Step, "最初の状態");
            StringAssert.Contains("出発点 A だけ距離 0", View.InfoText);
            Assert.AreEqual(5, View.CurrentGraph.Nodes.Count(n => n.Caption == "∞"));
        }

        [Test]
        public void 再生すると最初の状態から順に進み_結果で止まる()
        {
            Click("StepPlay");
            Assert.IsTrue(View.IsPlaying);
            Assert.AreEqual(-1, View.Step);
            var count = Result.Dijkstra.Steps.Count;
            for (var k = 0; k < count; k++)
            {
                View.TickPlayback(ShortestPathView.PlayInterval);
                Assert.AreEqual(k, View.Step);
            }
            View.TickPlayback(ShortestPathView.PlayInterval);
            Assert.IsNull(View.Step, "最後は結果の表示");
            Assert.IsFalse(View.IsPlaying);
        }

        [Test]
        public void 一方通行の例は無向にできず理由が出る_出発点と目的地はボタンで変えられる()
        {
            Click("Preset_oneway");
            Assert.IsTrue(Result.Graph.Directed);
            Assert.AreEqual(8, Result.Distance);
            Click("Dir_undirected");
            Assert.IsTrue(Result.Graph.Directed, "拒否されたので有向のまま");
            StringAssert.Contains("無向にできない", game.LessonPanel.NoticeText);
            Click("Src_4"); // E から
            Click("Dst_0"); // A へ
            Assert.IsNull(Result.Distance);
            StringAssert.Contains("行けない", View.InfoText);
        }

        [UnityTest]
        public IEnumerator 開いてしばらくするとすべての辺が伸びきる()
        {
            for (var i = 0; i < 90; i++) yield return null;
            for (var i = 0; i < View.CurrentGraph.Edges.Count; i++)
                Assert.AreEqual(1f, View.Graph.EdgeGrowth(i), "辺 " + View.CurrentGraph.Edges[i] + " が伸びきっていない");
            for (var i = 0; i < View.Graph.NodeCount; i++) Assert.AreEqual(1f, View.Graph.NodeAppear(i));
        }

        // ---------------- 練習問題 ----------------

        [UnityTest]
        public IEnumerator 最短距離の問題_数で答えて正解すると成績が増える()
        {
            View.SetExerciseMode(true);
            View.StartExercise(ShortestPathExercises.Distance, 11);
            yield return null;
            var d = (ShortestPathExerciseData)View.CurrentExercise.Data;
            var truth = Dijkstra.Run(d.Graph, d.Source).Distances[d.Target];
            if (truth.HasValue) for (var i = 0; i < truth.Value; i++) Click("ExNumPlus");
            else Click("ExNoNumber");
            Click("ExCheck");
            Assert.IsTrue(View.LastGrade.Correct, View.FeedbackText);
            StringAssert.Contains("正解 1 / 1", View.ScoreText);
            Assert.AreEqual(d.Graph.Edges().Count(), View.CurrentGraph.Edges.Count);
            Assert.AreEqual(2, View.CurrentGraph.Nodes.Count(n => n.Style == NodeStyle.Highlight), "出発点と目的地");
        }

        [UnityTest]
        public IEnumerator 次に確定する頂点の問題_途中の状態を図に出し_選んだ頂点を採点する()
        {
            View.SetExerciseMode(true);
            View.StartExercise(ShortestPathExercises.Next, 5);
            yield return null;
            var d = (ShortestPathExerciseData)View.CurrentExercise.Data;
            var settled = d.ShownSettled;
            Assert.AreEqual(settled.Count(x => x), View.CurrentGraph.Nodes.Count(n => n.Color == ShortestPathGraphMapper.SettledColor));
            var open = Enumerable.Range(0, d.Graph.VertexCount).Where(v => !settled[v] && d.ShownDistances[v].HasValue).ToList();
            var min = open.Min(v => d.ShownDistances[v].Value);
            var right = open.First(v => d.ShownDistances[v] == min);
            var wrong = Enumerable.Range(0, d.Graph.VertexCount).First(v => !(open.Contains(v) && d.ShownDistances[v] == min));
            Click("ExChoice_" + d.Graph.LabelOf(wrong));
            Click("ExCheck");
            Assert.IsFalse(View.LastGrade.Correct);
            Assert.IsTrue(View.Graph.IsShaking);
            Click("ExChoice_" + d.Graph.LabelOf(right));
            Click("ExCheck");
            Assert.IsTrue(View.LastGrade.Correct, View.FeedbackText);
            StringAssert.Contains("正解 0 / 1", View.ScoreText, "成績は1回目の答え合わせだけ");
        }

        [UnityTest]
        public IEnumerator 最短経路の辺の問題_印を付けた辺が図で太くなり_最短なら正解()
        {
            View.SetExerciseMode(true);
            View.StartExercise(ShortestPathExercises.PathEdges, 8);
            yield return null;
            var d = (ShortestPathExerciseData)View.CurrentExercise.Data;
            var path = d.Dijkstra.PathTo(d.Target);
            for (var i = 0; i + 1 < path.Count; i++) Click("ExCell_" + path[i] + "_" + path[i + 1]);
            Assert.AreEqual(path.Count - 1, View.CurrentGraph.Count(EdgeStyle.Path));
            Click("ExCheck");
            Assert.IsTrue(View.LastGrade.Correct, View.FeedbackText);
            Assert.IsTrue(View.Graph.IsCelebrating);
        }

        [UnityTest]
        public IEnumerator 閉じて開き直すとグラフの続きから()
        {
            Click("Preset_detour");
            Click("Dst_2");
            game.CloseLesson();
            yield return null;
            game.OpenLesson(LessonId.Parse(ShortestPathLesson.IdText));
            yield return null;
            Assert.AreEqual(GraphPresets.Detour, Result.Preset);
            Assert.AreEqual(2, Result.Target);
        }
    }
}
