using System.Collections.Generic;
using System.Linq;
using ILW.Explainer;
using ILW.LearningUI.Explainers;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using ILW.Visualization.Graph;
using UnityEngine;

namespace ILW.LessonViews.Math.Sets
{
    /// <summary>「集合と二項関係」の解説の舞台。図は教材と同じ <see cref="RelationGraphMapper"/> で作り、演出だけを重ねる。</summary>
    public sealed class RelationExplainerStage : IExplainerStage
    {
        private string drawn;

        public RelationExplainerStage(Transform root)
        {
            Graph = GraphView.Create(root);
            // いちばん下の元が手前の台に隠れないよう、少し小さくして上げる
            Graph.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            Graph.transform.localScale = Vector3.one * 0.92f;
        }

        public GraphView Graph { get; }

        public void Render(ExplainerSnapshot s)
        {
            var key = s.Step.Index + "|" + string.Join(",", s.ActiveEffects.Select(e => e.Kind + e.Target)) + "|" + string.Join(",", s.PendingReveals.Select(e => e.Target));
            if (key == drawn) return;
            drawn = key;
            Graph.Show(Map((RelationExplainerModel)s.Step.Frame.Model,
                s.ActiveEffects.Where(e => e.Kind == ExplainerEffectKind.Highlight).Select(e => e.Target).ToList(),
                s.PendingReveals.Select(e => e.Target).ToList()));
        }

        /// <summary>計算結果と演出から、描く図を作る。</summary>
        public static GraphModel Map(RelationExplainerModel m, IReadOnlyCollection<string> highlighted, IReadOnlyCollection<string> hidden)
        {
            var state = new RelationViewState { Closure = ClosureKind.Transitive, Step = m.Step };
            switch (m.Mode)
            {
                case RelationExplainerMode.Closure: state.Mode = RelationViewMode.Closure; break;
                case RelationExplainerMode.Hasse: state.Mode = RelationViewMode.Hasse; break;
                default:
                    state.Mode = RelationViewMode.Relation;
                    // 反例の赤は、強調の演出が始まってから
                    if (highlighted.Contains("counterexample")) state.Focus = m.Property;
                    break;
            }
            var source = RelationGraphMapper.Map(m.Result, state).Model;
            var elements = new HashSet<int>(highlighted.SelectMany(t => m.Targets[t].Elements));
            var pairs = new HashSet<OrderedPair>(highlighted.SelectMany(t => m.Targets[t].Pairs));
            var hiddenPairs = new HashSet<OrderedPair>(hidden.SelectMany(t => m.Targets[t].Pairs));
            var model = new GraphModel();
            for (var i = 0; i < source.Nodes.Count; i++)
            {
                var n = source.Nodes[i];
                model.AddNode(new GraphNode(n.Label, n.Position, n.Color, elements.Contains(i) ? NodeStyle.Highlight : NodeStyle.Normal, n.Caption));
            }
            foreach (var e in source.Edges)
            {
                var pair = new OrderedPair(e.From, e.To);
                if (hiddenPairs.Contains(pair)) continue;
                model.AddEdge(new GraphEdge(e.From, e.To, e.Style == EdgeStyle.Normal && pairs.Contains(pair) ? EdgeStyle.Checked : e.Style, e.Directed, e.Label));
            }
            return model;
        }

        public void Dispose() { } // 描いた物は root ごと消える
    }
}
