using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ILW.Game;
using ILW.LessonViews.Math.Sets;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using ILW.Visualization.Graph;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ILW.Tests.Play
{
    /// <summary>
    /// 教材画面を実際に開き、ボタンを押して「操作 → 計算 → 表示」が一致することを確かめる（S6 の完了条件）。
    /// 「描画されたもの」は GraphView が作った GameObject を数える。
    /// </summary>
    [Timeout(60000)]
    public class BinaryRelationViewTests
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
            game.OpenLesson(ILW.Learning.Core.LessonId.Parse("math.sets.binary-relation"));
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
        private BinaryRelationResult Result => game.Session.Snapshot.ResultAs<BinaryRelationResult>();

        private void Click(string name)
        {
            var b = game.LessonPanel.FindButton(name);
            Assert.IsNotNull(b, "ボタン " + name + " が画面にある");
            b.onClick.Invoke();
        }

        /// <summary>描画された辺（GameObject）を見た目ごとに数える。</summary>
        private Dictionary<EdgeStyle, int> RenderedEdges()
        {
            var objects = View.Graph.EdgeObjects;
            Assert.AreEqual(View.Graph.Model.Edges.Count, objects.Count, "モデルの辺の数だけ描かれている");
            return View.Graph.Model.Edges.GroupBy(e => e.Style).ToDictionary(g => g.Key, g => g.Count());
        }

        // ---- ハッセ図の部分集合 ----

        private Color CellColor(int a, int b) => View.Cell(a, b).image.color;

        [UnityTest]
        public IEnumerator 部分集合を選ぶと_図と関係行列と説明が同じ結果を示す()
        {
            Click("Preset_divides");
            Click("SizePlus"); Click("SizePlus"); // n = 6
            Assert.IsNull(game.LessonPanel.FindButton("Subset_0"), "ハッセ図のときだけ出す");
            Click("Mode_Hasse");
            Click("Subset_None");
            StringAssert.Contains("S = ∅", View.InfoText);
            Click("Subset_1"); Click("Subset_2"); // S = {2, 3}
            Click("Feature_Supremum");
            yield return null;

            var s = Result.Subset(View.State.Subset);
            CollectionAssert.AreEqual(new[] { 1, 2 }, s.Subset.Elements);
            StringAssert.Contains("上限は 6", View.InfoText);
            var nodes = View.Graph.Model.Nodes;
            for (var i = 0; i < 6; i++)
            {
                Assert.AreEqual(s.Supremum == i, nodes[i].Style == NodeStyle.Highlight, "強調は計算した元だけ");
                Assert.AreEqual(s.Subset.Contains(i) ? RelationGraphMapper.InSubsetColor : RelationGraphMapper.OutsideColor, nodes[i].Color);
            }
            // 図の線と行列：線になっている対と、根拠の対と、省いた対が、別の色
            CollectionAssert.AreEquivalent(Result.PartialOrder.CoverRelation.Pairs, View.Graph.Model.Edges.Select(e => new OrderedPair(e.From, e.To)));
            Assert.AreEqual(CellColor(1, 5), CellColor(2, 5), "(2,6) と (3,6) は上限の根拠");
            Assert.AreNotEqual(CellColor(1, 5), CellColor(0, 1), "(1,2) は図の線");
            Assert.AreNotEqual(CellColor(0, 1), CellColor(0, 3), "(1,4) は推移で決まるので線が無い");

            // 行列のマスを押すと、図も結果も変わる：(2,6) を外す → 6 は上界でなくなる
            Click("Cell_1_5");
            yield return null;
            Assert.IsTrue(Result.PartialOrder.IsPartialOrder);
            Assert.IsFalse(View.Graph.Model.HasEdge(1, 5));
            StringAssert.Contains("上界が無い", View.InfoText);
            StringAssert.Contains("上限は無い", View.CaptionText);
        }

        [UnityTest]
        public IEnumerator 上限が無い例と_半順序でない関係を正しく示す()
        {
            Click("SizeMinus"); Click("SizeMinus"); // n = 2 からでも、例は 4 つの元で出る
            Click("Mode_Hasse");
            Click("Subset_Example");
            yield return null;
            Assert.AreEqual(4, Result.Set.Size);
            StringAssert.Contains("{3, 4} が互いに比べられず", View.InfoText);
            Click("Feature_UpperBounds");
            Assert.AreEqual(2, View.Graph.Model.Nodes.Count(x => x.Style == NodeStyle.Highlight));

            Click("Preset_lt");
            yield return null;
            StringAssert.Contains("ハッセ図は描けない", View.CaptionText);
            StringAssert.Contains("反射律", View.InfoText);
            Assert.IsFalse(game.LessonPanel.FindButton("Feature_Supremum").interactable, "定義できないので選べない");
            CollectionAssert.IsEmpty(game.Progress.LessonIds, "見るだけで記録を足さない");

            Click("Preset_leq");
            yield return null;
            Assert.IsTrue(game.LessonPanel.FindButton("Feature_Supremum").interactable);
        }

        private int Rendered(EdgeStyle style) => RenderedEdges().TryGetValue(style, out var c) ? c : 0;

        [Test]
        public void 開いた直後は初期状態の関係が描かれる()
        {
            Assert.AreEqual(4, View.MatrixSize);
            Assert.AreEqual(4, View.Graph.NodeCount);
            Assert.AreEqual(Result.Relation.Count, Rendered(EdgeStyle.Normal), "≤ の対の数＝矢印の数");
            Assert.AreEqual(10, Result.Relation.Count);
            var loops = View.Graph.Model.Edges.Count(e => e.IsLoop);
            Assert.AreEqual(4, loops, "(a,a) は輪で描く");
            Assert.AreEqual(View.Graph.Model.Edges.Count, View.Graph.transform.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Edge_")));
        }

        [UnityTest]
        public IEnumerator 関係の例を選ぶと行列と図が変わる()
        {
            foreach (var preset in RelationPresets.AllChoices.Where(p => p != RelationPresets.Custom))
            {
                Click("Preset_" + preset);
                yield return null;
                var r = Result;
                Assert.AreEqual(preset, game.Session.Snapshot.Parameters[BinaryRelationLesson.PresetParameter].AsChoice);
                Assert.AreEqual(r.Relation.Count, Rendered(EdgeStyle.Normal), preset);
                for (var a = 0; a < 4; a++)
                    for (var b = 0; b < 4; b++)
                        Assert.AreEqual(r.Relation.Contains(a, b) ? "1" : "0", View.Cell(a, b).GetComponentInChildren<Text>().text, preset + " (" + a + "," + b + ")");
            }
        }

        [UnityTest]
        public IEnumerator 行列のマスを押すと対が出入りし図も変わる()
        {
            Assert.IsTrue(Result.Relation.Contains(0, 3));
            var count = Result.Relation.Count;
            Click("Cell_0_3");
            yield return null;
            Assert.IsFalse(Result.Relation.Contains(0, 3));
            Assert.AreEqual(count - 1, Rendered(EdgeStyle.Normal));
            Assert.AreEqual(RelationPresets.Custom, game.Session.Snapshot.Parameters[BinaryRelationLesson.PresetParameter].AsChoice, "手で変えると自由に編集");
            Assert.AreEqual("0", View.Cell(0, 3).GetComponentInChildren<Text>().text);
            Assert.IsFalse(View.Graph.Model.HasEdge(0, 3));

            Click("Cell_3_0");
            yield return null;
            Assert.IsTrue(Result.Relation.Contains(3, 0));
            Assert.IsTrue(View.Graph.Model.HasEdge(3, 0));
        }

        [UnityTest]
        public IEnumerator 要素数を変えると行列と頂点の数が変わり範囲外は理由を出す()
        {
            Click("SizePlus");
            yield return null;
            Assert.AreEqual(5, View.MatrixSize);
            Assert.AreEqual(5, View.Graph.NodeCount);
            Assert.AreEqual(Result.Relation.Count, Rendered(EdgeStyle.Normal));
            for (var i = 0; i < 3; i++) Click("SizePlus");
            yield return null;
            Assert.AreEqual(8, View.MatrixSize);
            Click("SizePlus");
            yield return null;
            Assert.AreEqual(8, View.MatrixSize, "8 より大きくはならない");
            StringAssert.Contains("範囲外", game.LessonPanel.NoticeText, "拒否の理由を画面に出す");

            for (var i = 0; i < 7; i++) Click("SizeMinus");
            yield return null;
            Assert.AreEqual(1, View.MatrixSize);
            Click("SizeMinus");
            Assert.AreEqual(1, View.MatrixSize);
            StringAssert.Contains("範囲外", game.LessonPanel.NoticeText);
        }

        [UnityTest]
        public IEnumerator 性質を押すと反例が図と行列で強調される()
        {
            // ≤ は対称律が成り立たない：反例 (1,2) はあるのに (2,1) が無い
            Click("Prop_Symmetric");
            yield return null;
            var check = Result.Properties.Single(p => p.Property == RelationProperty.Symmetric);
            Assert.IsFalse(check.Holds);
            Assert.AreEqual(check.Counterexample.Present.Count, Rendered(EdgeStyle.Violation));
            Assert.AreEqual(check.Counterexample.Missing.Count, Rendered(EdgeStyle.Missing));
            var miss = check.Counterexample.Missing[0];
            Assert.IsTrue(View.Graph.Model.HasEdge(miss.First, miss.Second), "足りない対を点線で描く");
            StringAssert.Contains("対称律", View.InfoText);
            StringAssert.Contains("(1,2) は R に入っているのに、逆向きの (2,1) が入っていない", View.InfoText);
            StringAssert.Contains("aRb ⇒ bRa", View.InfoText, "教材データの数式を出す");
            var missingCell = View.Cell(miss.First, miss.Second);
            Assert.AreNotEqual(View.Cell(0, 0).GetComponent<Image>().color, missingCell.GetComponent<Image>().color, "行列でも足りない対の色が違う");

            Click("Prop_Symmetric"); // もう一度押すと解除
            yield return null;
            Assert.AreEqual(0, Rendered(EdgeStyle.Violation) + Rendered(EdgeStyle.Missing));
        }

        [UnityTest]
        public IEnumerator ハッセ図に切り替えると被覆関係が下から上へ描かれる()
        {
            Click("Preset_divides");
            for (var i = 0; i < 4; i++) Click("SizePlus");
            Click("Mode_Hasse");
            yield return null;
            View.Graph.SnapToTargets();
            var po = Result.PartialOrder;
            Assert.IsTrue(po.IsPartialOrder);
            Assert.AreEqual(po.CoverRelation.Count, Rendered(EdgeStyle.Normal));
            foreach (var e in View.Graph.Model.Edges)
                Assert.Less(View.Graph.NodePosition(e.From).y, View.Graph.NodePosition(e.To).y, "描かれた位置でも下→上");
            StringAssert.Contains("極小元 {1}", View.InfoText);
            StringAssert.Contains("最小元 1", View.InfoText);
        }

        [UnityTest]
        public IEnumerator 同値類に切り替えると頂点が島へ動いていく()
        {
            Click("Preset_mod3");
            for (var i = 0; i < 4; i++) Click("SizePlus");
            yield return null;
            View.Graph.SnapToTargets();
            var start = View.Graph.NodePosition(3);
            Click("Mode_Equivalence");
            yield return null;
            var target = View.Graph.Model.Nodes[3].Position;
            Assert.Greater(Vector3.Distance(start, target), 0.1f, "位置が変わる並べ方");
            var d0 = Vector3.Distance(View.Graph.NodePosition(3), target);
            for (var i = 0; i < 60; i++) yield return null;
            var d1 = Vector3.Distance(View.Graph.NodePosition(3), target);
            Assert.Less(d1, d0, "なめらかに近づく");
            Assert.Less(d1, 0.05f, "1 秒でほぼ着く");
            StringAssert.Contains("[1] = {1, 4, 7}", View.InfoText);
        }

        [UnityTest]
        public IEnumerator 推移閉包を1ステップずつ見られる()
        {
            // 一本道 1→2→3→4（推移閉包でステップごとに対が加わる）
            var m = new bool[4, 4];
            m[0, 1] = m[1, 2] = m[2, 3] = true;
            game.Session.SetParameter(BinaryRelationLesson.RelationParameter, ILW.Learning.Core.ParameterValue.Matrix(m));
            Click("Mode_Closure");
            Click("Closure_Transitive");
            yield return null;
            var r = Result;
            Assert.AreEqual(r.TransitiveClosure.Count - r.Relation.Count, Rendered(EdgeStyle.Added), "最後まで：加わった対は緑");
            Click("StepPrev"); // 最後のステップ
            yield return null;
            Assert.AreEqual(r.TransitiveSteps.Count - 1, View.State.Step);
            Click("StepPrev");
            Click("StepPrev");
            Click("StepPrev");
            yield return null;
            Assert.AreEqual(0, View.State.Step, "最初より前へは行かない");
            for (var k = 0; k < r.TransitiveSteps.Count; k++)
            {
                Assert.AreEqual(k, View.State.Step);
                var step = r.TransitiveSteps[k];
                Assert.AreEqual(step.After.Count, View.Graph.Model.Edges.Count, "ステップ " + k);
                Assert.AreEqual(step.Added.Count, Rendered(EdgeStyle.NewlyAdded), "ステップ " + k);
                StringAssert.Contains(game.Session.Snapshot.Steps[k].Title, View.InfoText, "教材が作った計算過程の文を出す");
                Click("StepNext");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator 最初に戻すと初期状態になり閉じるボタンで探索に戻る()
        {
            Click("Preset_full");
            Click("SizePlus");
            yield return null;
            Click("ResetButton");
            yield return null;
            Assert.AreEqual(4, View.MatrixSize);
            Assert.AreEqual(RelationPresets.LessOrEqual, game.Session.Snapshot.Parameters[BinaryRelationLesson.PresetParameter].AsChoice);
            var graph = View.Graph;
            Click("CloseButton");
            yield return null;
            Assert.AreEqual(GameState.Exploring, game.States.State);
            Assert.IsTrue(graph == null, "3D 表示は片付く");
        }
    }
}
