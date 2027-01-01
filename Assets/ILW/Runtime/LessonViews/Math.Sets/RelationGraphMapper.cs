using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using ILW.Visualization.Graph;
using ILW.Visualization.LowPoly;
using UnityEngine;

namespace ILW.LessonViews.Math.Sets
{
    /// <summary>3D 表示で何を見るか。</summary>
    public enum RelationViewMode
    {
        /// <summary>関係そのもの（矢印の図）。性質を選ぶとその反例を強調する。</summary>
        Relation,
        /// <summary>閉包（加わる対を緑で）。推移閉包は Warshall 法を1ステップずつ見られる。</summary>
        Closure,
        /// <summary>同値類ごとに島のように集める。</summary>
        Equivalence,
        /// <summary>ハッセ図（下から上へ）。</summary>
        Hasse,
    }

    public enum ClosureKind { Reflexive, Symmetric, Transitive, Equivalence }

    /// <summary>見方の状態（画面で選んでいるもの）。計算結果ではない。</summary>
    public sealed class RelationViewState
    {
        public RelationViewMode Mode = RelationViewMode.Relation;
        /// <summary>反例を強調する性質（無ければ null）。</summary>
        public RelationProperty? Focus;
        /// <summary>ガイド表示では成立する性質の確認対象も黄色で示す。既存モードは従来どおり。</summary>
        public bool ShowSatisfiedWitnesses;
        public ClosureKind Closure = ClosureKind.Transitive;
        /// <summary>推移閉包で見ているステップ（0 始まり）。null なら最後まで（＝推移閉包）。</summary>
        public int? Step;
        /// <summary>ハッセ図で調べる部分集合 S。null なら部分集合を使わない（ガイド授業・練習問題）。</summary>
        public FiniteSet Subset;
        /// <summary>S について強調するもの（上限など。無ければ null）。</summary>
        public OrderFeature? Feature;

        public RelationViewState Clone() => (RelationViewState)MemberwiseClone();
    }

    /// <summary>関係行列のマスが、ハッセ図の何に当たるか。</summary>
    public enum OrderCell
    {
        /// <summary>ハッセ図の線（被覆関係）。</summary>
        Cover,
        /// <summary>反射か推移で決まるので、線を省いている対。</summary>
        Implied,
        /// <summary>いま強調しているもの（上限など）の根拠。</summary>
        Evidence,
    }

    /// <summary>図と、図についての一言（図が描けない理由など）。</summary>
    public sealed class RelationGraph
    {
        private static readonly IReadOnlyDictionary<OrderedPair, OrderCell> NoCells = new Dictionary<OrderedPair, OrderCell>();

        public RelationGraph(GraphModel model, string caption, IReadOnlyDictionary<OrderedPair, OrderCell> orderCells = null)
        {
            Model = model;
            Caption = caption;
            OrderCells = orderCells ?? NoCells;
        }

        /// <summary>ハッセ図と同じ意味で塗る、関係行列のマス（部分集合を使うハッセ図だけ。ほかは空）。</summary>
        public IReadOnlyDictionary<OrderedPair, OrderCell> OrderCells { get; }

        public GraphModel Model { get; }
        public string Caption { get; }
    }

    /// <summary>
    /// 計算結果（<see cref="BinaryRelationResult"/>）と見方から、描くグラフを作る。
    /// どの対が反例か・閉包で何が加わるか・同値類・ハッセ図の辺は、すべて計算結果をそのまま使う（ここで判定し直さない）。
    /// </summary>
    public static class RelationGraphMapper
    {
        public const float CircleRadius = 1.5f;
        public static readonly Color NodeColor = Palette.Mathematics;

        /// <summary>同値類の色（類の番号順）。</summary>
        public static readonly Color[] ClassColors =
        {
            new Color(0.25f, 0.55f, 0.95f), new Color(0.95f, 0.55f, 0.25f), new Color(0.35f, 0.80f, 0.45f),
            new Color(0.80f, 0.40f, 0.85f), new Color(0.95f, 0.80f, 0.25f), new Color(0.30f, 0.80f, 0.85f),
            new Color(0.90f, 0.40f, 0.50f), new Color(0.65f, 0.65f, 0.70f),
        };

        public static RelationGraph Map(BinaryRelationResult r, RelationViewState state)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            if (state == null) throw new ArgumentNullException(nameof(state));
            switch (state.Mode)
            {
                case RelationViewMode.Relation: return MapRelation(r, state.Focus, state.ShowSatisfiedWitnesses);
                case RelationViewMode.Closure: return MapClosure(r, state);
                case RelationViewMode.Equivalence: return MapEquivalence(r);
                case RelationViewMode.Hasse: return MapHasse(r, state);
                default: throw new ArgumentOutOfRangeException(nameof(state));
            }
        }

        private static RelationGraph MapRelation(BinaryRelationResult r, RelationProperty? focus, bool showSatisfied = false)
        {
            var check = focus.HasValue ? r.Properties.Single(p => p.Property == focus.Value) : null;
            var ce = check?.Counterexample;
            var present = new HashSet<OrderedPair>(ce?.Present ?? Array.Empty<OrderedPair>());
            var missing = ce?.Missing ?? Array.Empty<OrderedPair>();
            var involved = new HashSet<int>(present.Concat(missing).SelectMany(p => new[] { p.First, p.Second }));

            var model = Nodes(r, GraphLayouts.Circle(r.Set.Size, CircleRadius), i => NodeColor, involved);
            foreach (var p in r.Relation.Pairs)
                model.AddEdge(new GraphEdge(p.First, p.Second, present.Contains(p) ? EdgeStyle.Violation :
                    showSatisfied && check?.Holds == true && (focus != RelationProperty.Reflexive || p.First == p.Second)
                    ? EdgeStyle.Checked : EdgeStyle.Normal));
            foreach (var p in missing)
                model.AddEdge(new GraphEdge(p.First, p.Second, EdgeStyle.Missing));

            string caption = null;
            if (check != null)
                caption = check.Holds ? (showSatisfied ? "成立（反例なし）。黄＝確認対象の対" : "この性質は成り立つ（反例は無い）") : "赤：反例になっている対／赤い点線：足りない対";
            return new RelationGraph(model, caption);
        }

        private static RelationGraph MapClosure(BinaryRelationResult r, RelationViewState state)
        {
            BinaryRelation shown;
            HashSet<OrderedPair> fresh = new HashSet<OrderedPair>();
            var highlight = new HashSet<int>();
            string caption;
            if (state.Closure == ClosureKind.Transitive && state.Step.HasValue && r.TransitiveSteps.Count > 0)
            {
                var k = Mathf.Clamp(state.Step.Value, 0, r.TransitiveSteps.Count - 1);
                var step = r.TransitiveSteps[k];
                shown = step.After;
                fresh = new HashSet<OrderedPair>(step.Added);
                highlight.Add(step.Via);
                caption = "中継点は" + r.Set.LabelOf(step.Via) + "。黄＝このステップで加わった対／緑＝それまでに加わった対";
            }
            else
            {
                shown = ClosureOf(r, state.Closure);
                caption = "緑：閉包で加わった対";
            }

            var model = Nodes(r, GraphLayouts.Circle(r.Set.Size, CircleRadius), i => NodeColor, highlight);
            foreach (var p in shown.Pairs)
            {
                var style = r.Relation.Contains(p) ? EdgeStyle.Normal : fresh.Contains(p) ? EdgeStyle.NewlyAdded : EdgeStyle.Added;
                model.AddEdge(new GraphEdge(p.First, p.Second, style));
            }
            return new RelationGraph(model, caption);
        }

        public static BinaryRelation ClosureOf(BinaryRelationResult r, ClosureKind kind)
        {
            switch (kind)
            {
                case ClosureKind.Reflexive: return r.ReflexiveClosure;
                case ClosureKind.Symmetric: return r.SymmetricClosure;
                case ClosureKind.Transitive: return r.TransitiveClosure;
                case ClosureKind.Equivalence: return r.EquivalenceClosure;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        private static RelationGraph MapEquivalence(BinaryRelationResult r)
        {
            var eq = r.Equivalence;
            if (!eq.IsEquivalence)
            {
                // 同値関係でなければ、足りない性質の反例を見せる
                var failed = eq.FailedProperties[0];
                var g = MapRelation(r, failed.Property);
                return new RelationGraph(g.Model, "同値関係ではないので同値類は無い（" + Names.Of(failed.Property) + "が成り立たない）");
            }
            var groups = eq.Classes.Select(c => (IReadOnlyList<int>)c.Elements.ToList()).ToList();
            var classOf = new int[r.Set.Size];
            for (var c = 0; c < groups.Count; c++) foreach (var i in groups[c]) classOf[i] = c;
            // 島どうしの中心の円。背景の板（高さ 4.4 m）からはみ出さない大きさにする
            var radius = groups.Count == 1 ? 0f : 1.25f;
            var positions = GraphLayouts.Clusters(r.Set.Size, groups, radius, 0.75f);
            var model = Nodes(r, positions, i => ClassColors[classOf[i] % ClassColors.Length], null);
            foreach (var p in r.Relation.Pairs) model.AddEdge(new GraphEdge(p.First, p.Second, EdgeStyle.Normal));
            return new RelationGraph(model, "同値類 " + groups.Count + " 個（同じ色の島が1つの類）");
        }

        private static RelationGraph MapHasse(BinaryRelationResult r, RelationViewState state)
        {
            var po = r.PartialOrder;
            if (!po.IsPartialOrder)
            {
                var failed = po.FailedProperties[0];
                var g = MapRelation(r, failed.Property);
                return new RelationGraph(g.Model, "半順序ではないのでハッセ図は描けない（" + Names.Of(failed.Property) + "が成り立たない）");
            }
            return state.Subset == null ? Hasse(po, r.Set) : HasseWithSubset(r.Subset(state.Subset), state.Feature);
        }

        public static readonly Color InSubsetColor = new Color(0.95f, 0.55f, 0.25f);
        public static readonly Color OutsideColor = new Color(0.42f, 0.48f, 0.56f);

        /// <summary>ハッセ図に、部分集合 S と、強調するもの（上限など）を重ねる。どの元かは計算結果のまま。</summary>
        private static RelationGraph HasseWithSubset(SubsetOrderResult s, OrderFeature? feature)
        {
            var po = s.Order;
            var u = s.Subset.Universe;
            var found = feature.HasValue ? s.Of(feature.Value) : Array.Empty<int>();
            var positions = GraphLayouts.Layered(po.Heights, 0.9f, 0.9f);
            var model = new GraphModel();
            for (var i = 0; i < u.Size; i++)
            {
                var hit = found.Contains(i);
                model.AddNode(new GraphNode(u.LabelOf(i), positions[i], s.Subset.Contains(i) ? InSubsetColor : OutsideColor,
                    hit ? NodeStyle.Highlight : NodeStyle.Normal, hit ? Names.Of(feature.Value) : null));
            }
            foreach (var p in po.CoverRelation.Pairs) model.AddEdge(new GraphEdge(p.First, p.Second, EdgeStyle.Normal, directed: false));

            var cells = new Dictionary<OrderedPair, OrderCell>();
            foreach (var p in po.Relation.Pairs) cells[p] = po.CoverRelation.Contains(p) ? OrderCell.Cover : OrderCell.Implied;
            if (feature.HasValue) foreach (var p in s.Evidence(feature.Value)) cells[p] = OrderCell.Evidence;
            var caption = "橙：S の元／灰：S の外。行列の明るい青＝図の線";
            if (feature.HasValue) caption += found.Count == 0 ? "。この S に" + Names.Of(feature.Value) + "は無い" : "／黄＝" + Names.Of(feature.Value) + "の根拠";
            return new RelationGraph(model, caption, cells);
        }

        /// <summary>半順序の分析結果からハッセ図を描く（線は被覆関係だけ、下から上へ）。</summary>
        public static RelationGraph Hasse(PartialOrderResult po, Universe u)
        {
            if (po == null) throw new ArgumentNullException(nameof(po));
            if (!po.IsPartialOrder) throw new ArgumentException("半順序でなければハッセ図は描けない。", nameof(po));
            var positions = GraphLayouts.Layered(po.Heights, 0.9f, 0.9f);
            var model = Nodes(u, positions, i => NodeColor, null);
            foreach (var p in po.CoverRelation.Pairs) model.AddEdge(new GraphEdge(p.First, p.Second, EdgeStyle.Normal, directed: false));
            return new RelationGraph(model, "下の要素 ≤ 上の要素。反射の輪と推移で決まる線は省いている");
        }

        /// <summary>
        /// 練習問題の解答の図。もとの関係の対は白、加えた対は緑、もとの関係から消した対は赤い点線。
        /// </summary>
        public static RelationGraph Answer(BinaryRelation shown, BinaryRelation original)
        {
            if (shown == null) throw new ArgumentNullException(nameof(shown));
            if (original == null) throw new ArgumentNullException(nameof(original));
            var u = shown.Carrier;
            var model = Nodes(u, GraphLayouts.Circle(u.Size, CircleRadius), i => NodeColor, null);
            foreach (var p in shown.Pairs)
                model.AddEdge(new GraphEdge(p.First, p.Second, original.Contains(p) ? EdgeStyle.Normal : EdgeStyle.Added));
            foreach (var p in original.Pairs.Where(p => !shown.Contains(p)))
                model.AddEdge(new GraphEdge(p.First, p.Second, EdgeStyle.Missing));
            return new RelationGraph(model, null);
        }

        private static GraphModel Nodes(BinaryRelationResult r, Vector3[] positions, Func<int, Color> color, ICollection<int> highlighted) =>
            Nodes(r.Set, positions, color, highlighted);

        private static GraphModel Nodes(Universe u, Vector3[] positions, Func<int, Color> color, ICollection<int> highlighted)
        {
            var model = new GraphModel();
            for (var i = 0; i < u.Size; i++)
            {
                var style = highlighted != null && highlighted.Contains(i) ? NodeStyle.Highlight : NodeStyle.Normal;
                model.AddNode(new GraphNode(u.LabelOf(i), positions[i], color(i), style));
            }
            return model;
        }
    }

    /// <summary>性質の名前（教材データの用語名と同じ文字列）。</summary>
    public static class Names
    {
        public static string Of(OrderFeature f)
        {
            switch (f)
            {
                case OrderFeature.Greatest: return "最大元";
                case OrderFeature.Least: return "最小元";
                case OrderFeature.Maximal: return "極大元";
                case OrderFeature.Minimal: return "極小元";
                case OrderFeature.UpperBounds: return "上界";
                case OrderFeature.LowerBounds: return "下界";
                case OrderFeature.Supremum: return "上限";
                case OrderFeature.Infimum: return "下限";
                default: throw new ArgumentOutOfRangeException(nameof(f));
            }
        }

        public static string Of(RelationProperty p)
        {
            switch (p)
            {
                case RelationProperty.Reflexive: return "反射律";
                case RelationProperty.Irreflexive: return "非反射律";
                case RelationProperty.Symmetric: return "対称律";
                case RelationProperty.Antisymmetric: return "反対称律";
                case RelationProperty.Asymmetric: return "非対称律";
                case RelationProperty.Transitive: return "推移律";
                default: throw new ArgumentOutOfRangeException(nameof(p));
            }
        }
    }
}
