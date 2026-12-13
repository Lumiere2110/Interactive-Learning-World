using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Learning.Core;
using ILW.Learning.Core.Data;
using ILW.LessonViews.Math.Sets;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using ILW.Visualization.Graph;
using NUnit.Framework;
using UnityEngine;

namespace ILW.Tests.Play
{
    /// <summary>
    /// 表示の整合（設計書 §5）：描くグラフが計算結果と一致するか。
    /// 期待値は Model Engine の結果（BinaryRelationResult）から取り、ここで判定し直さない。
    /// </summary>
    public class RelationGraphMapperTests
    {
        private static LessonDefinition definition;

        internal static LessonDefinition Definition
        {
            get
            {
                if (definition != null) return definition;
                var path = Path.Combine(Application.streamingAssetsPath, "Lessons", BinaryRelationLesson.IdText + ".json");
                definition = LessonDefinitionParser.Parse(File.ReadAllText(path), path);
                return definition;
            }
        }

        private static BinaryRelationResult Result(string preset, int n)
        {
            var registry = new LessonRegistry();
            registry.RegisterFromAssembly(typeof(BinaryRelationLesson).Assembly);
            var s = LessonSession.Start(registry, Definition, new LessonContext());
            Assert.IsTrue(s.SetParameter(BinaryRelationLesson.SizeParameter, ParameterValue.Integer(n)).Accepted);
            Assert.IsTrue(s.SetParameter(BinaryRelationLesson.PresetParameter, ParameterValue.Choice(preset)).Accepted);
            var r = s.Snapshot.ResultAs<BinaryRelationResult>();
            s.End();
            return r;
        }

        private static BinaryRelationResult Custom(int n, params (int, int)[] pairs)
        {
            var registry = new LessonRegistry();
            registry.RegisterFromAssembly(typeof(BinaryRelationLesson).Assembly);
            var s = LessonSession.Start(registry, Definition, new LessonContext());
            s.SetParameter(BinaryRelationLesson.SizeParameter, ParameterValue.Integer(n));
            var m = new bool[n, n];
            foreach (var (a, b) in pairs) m[a, b] = true;
            Assert.IsTrue(s.SetParameter(BinaryRelationLesson.RelationParameter, ParameterValue.Matrix(m)).Accepted);
            var r = s.Snapshot.ResultAs<BinaryRelationResult>();
            s.End();
            return r;
        }

        private static IEnumerable<(string preset, int n)> AllCases()
        {
            foreach (var p in RelationPresets.AllChoices.Where(c => c != RelationPresets.Custom))
                for (var n = 1; n <= BinaryRelationLesson.MaxSize; n++)
                    yield return (p, n);
        }

        private static HashSet<(int, int)> EdgeSet(GraphModel m, params EdgeStyle[] styles) =>
            new HashSet<(int, int)>(m.Edges.Where(e => styles.Length == 0 || styles.Contains(e.Style)).Select(e => (e.From, e.To)));

        private static HashSet<(int, int)> PairSet(IEnumerable<OrderedPair> pairs) =>
            new HashSet<(int, int)>(pairs.Select(p => (p.First, p.Second)));

        [Test]
        public void 矢印の図は関係の対と1対1に対応する()
        {
            foreach (var (preset, n) in AllCases())
            {
                var r = Result(preset, n);
                var g = RelationGraphMapper.Map(r, new RelationViewState()).Model;
                Assert.AreEqual(n, g.Nodes.Count, preset + " n=" + n);
                CollectionAssert.AreEquivalent(PairSet(r.Relation.Pairs), EdgeSet(g), preset + " n=" + n);
                Assert.IsTrue(g.Edges.All(e => e.Style == EdgeStyle.Normal && e.Directed), preset + " n=" + n);
                for (var i = 0; i < n; i++) Assert.AreEqual(r.Set.LabelOf(i), g.Nodes[i].Label);
            }
        }

        [Test]
        public void 性質を選ぶと反例の対だけが強調される()
        {
            foreach (var (preset, n) in AllCases())
            {
                var r = Result(preset, n);
                foreach (var check in r.Properties)
                {
                    var state = new RelationViewState { Focus = check.Property };
                    var g = RelationGraphMapper.Map(r, state).Model;
                    var label = preset + " n=" + n + " " + check.Property;
                    var present = check.Holds ? new HashSet<(int, int)>() : PairSet(check.Counterexample.Present);
                    var missing = check.Holds ? new HashSet<(int, int)>() : PairSet(check.Counterexample.Missing);
                    CollectionAssert.AreEquivalent(present, EdgeSet(g, EdgeStyle.Violation), label);
                    CollectionAssert.AreEquivalent(missing, EdgeSet(g, EdgeStyle.Missing), label);
                    // 関係の対はすべて（強調されていても）描かれ、足りない対は関係に入っていない
                    CollectionAssert.AreEquivalent(PairSet(r.Relation.Pairs), EdgeSet(g, EdgeStyle.Normal, EdgeStyle.Violation), label);
                    Assert.IsTrue(missing.All(p => !r.Relation.Contains(p.Item1, p.Item2)), label);
                }
            }
        }

        [Test]
        public void 推移律の反例は2本の矢印と1本の点線で示される()
        {
            var r = Custom(3, (0, 1), (1, 2));
            var g = RelationGraphMapper.Map(r, new RelationViewState { Focus = RelationProperty.Transitive }).Model;
            CollectionAssert.AreEquivalent(new[] { (0, 1), (1, 2) }, EdgeSet(g, EdgeStyle.Violation));
            CollectionAssert.AreEquivalent(new[] { (0, 2) }, EdgeSet(g, EdgeStyle.Missing));
            Assert.AreEqual(NodeStyle.Highlight, g.Nodes[0].Style);
        }

        [Test]
        public void 閉包の図は閉包の対と一致し加わった対だけが緑()
        {
            foreach (var (preset, n) in AllCases())
            {
                var r = Result(preset, n);
                foreach (ClosureKind kind in Enum.GetValues(typeof(ClosureKind)))
                {
                    var closure = RelationGraphMapper.ClosureOf(r, kind);
                    var g = RelationGraphMapper.Map(r, new RelationViewState { Mode = RelationViewMode.Closure, Closure = kind }).Model;
                    var label = preset + " n=" + n + " " + kind;
                    CollectionAssert.AreEquivalent(PairSet(closure.Pairs), EdgeSet(g), label);
                    CollectionAssert.AreEquivalent(PairSet(r.Relation.Pairs), EdgeSet(g, EdgeStyle.Normal), label);
                    Assert.AreEqual(closure.Count - r.Relation.Count, g.Count(EdgeStyle.Added), label);
                }
            }
        }

        [Test]
        public void 推移閉包の各ステップはそのステップの結果を描く()
        {
            var r = Custom(5, (0, 1), (1, 2), (2, 3), (3, 4)); // 一本道：ステップごとに対が増える
            for (var k = 0; k < r.TransitiveSteps.Count; k++)
            {
                var step = r.TransitiveSteps[k];
                var g = RelationGraphMapper.Map(r, new RelationViewState { Mode = RelationViewMode.Closure, Closure = ClosureKind.Transitive, Step = k }).Model;
                CollectionAssert.AreEquivalent(PairSet(step.After.Pairs), EdgeSet(g), "step " + k);
                CollectionAssert.AreEquivalent(PairSet(step.Added), EdgeSet(g, EdgeStyle.NewlyAdded), "step " + k);
                Assert.AreEqual(NodeStyle.Highlight, g.Nodes[step.Via].Style, "中継点を強調");
            }
        }

        [Test]
        public void 同値類は同じ色の島にまとまる()
        {
            var r = Result(RelationPresets.Mod3, 8);
            Assert.IsTrue(r.Equivalence.IsEquivalence);
            var g = RelationGraphMapper.Map(r, new RelationViewState { Mode = RelationViewMode.Equivalence }).Model;
            var classes = r.Equivalence.Classes.Select(c => c.Elements.ToList()).ToList();
            Assert.AreEqual(3, classes.Count);
            foreach (var c in classes)
                foreach (var a in c)
                {
                    Assert.AreEqual(g.Nodes[c[0]].Color, g.Nodes[a].Color, "同じ類は同じ色");
                    var within = c.Max(b => Vector3.Distance(g.Nodes[a].Position, g.Nodes[b].Position));
                    var others = Enumerable.Range(0, 8).Where(x => !c.Contains(x))
                        .Min(b => Vector3.Distance(g.Nodes[a].Position, g.Nodes[b].Position));
                    Assert.Less(within, others, "類の中の距離 < ほかの類までの距離（頂点 " + a + "）");
                }
            Assert.AreNotEqual(g.Nodes[classes[0][0]].Color, g.Nodes[classes[1][0]].Color, "別の類は別の色");
            CollectionAssert.AreEquivalent(PairSet(r.Relation.Pairs), EdgeSet(g));
        }

        [Test]
        public void 同値関係でなければ同値類を描かず理由を示す()
        {
            var r = Result(RelationPresets.LessOrEqual, 4);
            var g = RelationGraphMapper.Map(r, new RelationViewState { Mode = RelationViewMode.Equivalence });
            StringAssert.Contains("同値関係ではない", g.Caption);
            StringAssert.Contains(Names.Of(r.Equivalence.FailedProperties[0].Property), g.Caption);
            Assert.Greater(g.Model.Count(EdgeStyle.Violation) + g.Model.Count(EdgeStyle.Missing), 0, "反例を見せる");
        }

        [Test]
        public void ハッセ図は被覆関係の線だけを下から上へ描く()
        {
            foreach (var (preset, n) in AllCases())
            {
                var r = Result(preset, n);
                var g = RelationGraphMapper.Map(r, new RelationViewState { Mode = RelationViewMode.Hasse });
                var label = preset + " n=" + n;
                if (!r.PartialOrder.IsPartialOrder)
                {
                    StringAssert.Contains("半順序ではない", g.Caption, label);
                    continue;
                }
                CollectionAssert.AreEquivalent(PairSet(r.PartialOrder.CoverRelation.Pairs), EdgeSet(g.Model), label);
                Assert.IsTrue(g.Model.Edges.All(e => !e.Directed), label);
                foreach (var e in g.Model.Edges)
                    Assert.Less(g.Model.Nodes[e.From].Position.y, g.Model.Nodes[e.To].Position.y, label + " " + e);
                for (var i = 0; i < n; i++)
                    for (var j = 0; j < n; j++)
                        if (r.PartialOrder.Heights[i] < r.PartialOrder.Heights[j])
                            Assert.Less(g.Model.Nodes[i].Position.y, g.Model.Nodes[j].Position.y, label);
            }
        }

        [Test]
        public void 整除のハッセ図は手計算と一致する()
        {
            // {1..6} の整除：被覆は 1→2, 1→3, 1→5, 2→4, 2→6, 3→6
            var r = Result(RelationPresets.Divides, 6);
            var g = RelationGraphMapper.Map(r, new RelationViewState { Mode = RelationViewMode.Hasse }).Model;
            CollectionAssert.AreEquivalent(new[] { (0, 1), (0, 2), (0, 4), (1, 3), (1, 5), (2, 5) }, EdgeSet(g));
        }

        [Test]
        public void 性質の名前は教材データの用語と一致する()
        {
            var terms = Definition.Terms.Select(t => t.Term).ToList();
            foreach (RelationProperty p in Enum.GetValues(typeof(RelationProperty)))
                CollectionAssert.Contains(terms, Names.Of(p), "教材データに用語「" + Names.Of(p) + "」が要る");
            foreach (var t in new[] { "閉包", "同値類", "ハッセ図" }) CollectionAssert.Contains(terms, t);
        }

        [Test]
        public void 反例の文は計算結果の対を書く()
        {
            var r = Custom(3, (0, 1), (1, 2));
            var check = r.Properties.Single(p => p.Property == RelationProperty.Transitive);
            Assert.AreEqual("成り立たない。反例：(1,2)、(2,3) はあるのに (1,3) が無い。", BinaryRelationView.Counterexample(check, r.Set));
            var refl = r.Properties.Single(p => p.Property == RelationProperty.Reflexive);
            Assert.AreEqual("成り立たない。反例：(1,1) が R に無い。", BinaryRelationView.Counterexample(refl, r.Set));
            var irr = r.Properties.Single(p => p.Property == RelationProperty.Irreflexive);
            Assert.AreEqual("成り立つ。", BinaryRelationView.Counterexample(irr, r.Set));
        }
    }

    public class GraphLayoutTests
    {
        [Test]
        public void 円周上の点は等間隔で重ならない()
        {
            for (var n = 2; n <= 8; n++)
            {
                var p = GraphLayouts.Circle(n, 1.5f);
                foreach (var v in p) Assert.AreEqual(1.5f, v.magnitude, 1e-4f);
                var d = Vector3.Distance(p[0], p[1]);
                for (var i = 0; i < n; i++) Assert.AreEqual(d, Vector3.Distance(p[i], p[(i + 1) % n]), 1e-4f);
            }
            Assert.AreEqual(Vector3.zero, GraphLayouts.Circle(1, 1.5f)[0]);
            Assert.AreEqual(0, GraphLayouts.Circle(0, 1.5f).Length);
        }

        [Test]
        public void 段ごとの配置は段が上ほど高く同じ段では重ならない()
        {
            var heights = new[] { 0, 1, 1, 2, 0 };
            var p = GraphLayouts.Layered(heights, 1f, 1f);
            Assert.AreEqual(p[0].y, p[4].y);
            Assert.Less(p[0].y, p[1].y);
            Assert.Less(p[1].y, p[3].y);
            Assert.AreNotEqual(p[1].x, p[2].x);
            Assert.AreEqual(0f, (p[0].y + p[3].y) / 2f, 1e-4f, "上下の中心が原点");
        }

        [Test]
        public void まとまりの配置はすべての頂点をちょうど1回ずつ求める()
        {
            Assert.Throws<ArgumentException>(() => GraphLayouts.Clusters(3, new[] { new[] { 0, 1 } }, 1f, 0.5f), "入っていない頂点");
            Assert.Throws<ArgumentException>(() => GraphLayouts.Clusters(2, new[] { new[] { 0, 1 }, new[] { 1 } }, 1f, 0.5f), "重複");
            Assert.Throws<ArgumentOutOfRangeException>(() => GraphLayouts.Clusters(2, new[] { new[] { 0, 5 } }, 1f, 0.5f));
        }

        [Test]
        public void グラフに同じ辺を2回入れられない()
        {
            var m = new GraphModel().AddNode(new GraphNode("1", Vector3.zero, Color.white)).AddNode(new GraphNode("2", Vector3.one, Color.white));
            m.AddEdge(new GraphEdge(0, 1, EdgeStyle.Normal));
            Assert.Throws<InvalidOperationException>(() => m.AddEdge(new GraphEdge(0, 1, EdgeStyle.Missing)));
            Assert.Throws<ArgumentOutOfRangeException>(() => m.AddEdge(new GraphEdge(0, 2, EdgeStyle.Normal)));
        }
    }
}
