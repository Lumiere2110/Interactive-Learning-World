using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Lessons.Info.Graph;
using ILW.Models.Info.Graph;
using ILW.Visualization.Graph;
using ILW.Visualization.LowPoly;
using UnityEngine;

namespace ILW.LessonViews.Info.Graph
{
    /// <summary>
    /// ダイクストラ法の記録から、描くグラフを作る（S-L2）。距離・確定・更新・経路はすべて記録をそのまま使い、計算し直さない。
    /// 色：確定した頂点＝緑、未確定＝青、いま確定した頂点＝強調。辺：いま更新した辺＝黄色く点滅、更新しなかった辺＝黄、
    /// 最短経路の木（前の頂点の辺）＝緑、最短経路＝太い緑。
    /// </summary>
    public static class ShortestPathGraphMapper
    {
        // 未確定は青、確定は緑（色だけで見分けられるよう、色相を大きく離す）
        public static readonly Color OpenColor = new Color(0.25f, 0.45f, 0.90f);
        public static readonly Color SettledColor = new Color(0.30f, 0.82f, 0.45f);
        public static readonly Color EndpointColor = new Color(0.95f, 0.75f, 0.25f);

        /// <summary>例のグラフは見やすい決まった位置。自由編集は円形。</summary>
        public static Vector3[] Positions(string preset, int n)
        {
            Vector3[] p = null;
            switch (preset)
            {
                case GraphPresets.Basic:
                    p = new[] { V(-2.1f, 0f), V(-0.7f, 1.2f), V(-0.7f, -1.2f), V(0.8f, 1.2f), V(0.8f, -1.2f), V(2.2f, 0f) };
                    break;
                case GraphPresets.Detour:
                    p = new[] { V(-2.0f, 0.4f), V(-0.8f, -1.2f), V(0.8f, -1.2f), V(2.0f, 0.4f) };
                    break;
                case GraphPresets.OneWay:
                    p = new[] { V(-2.1f, 0f), V(-0.6f, 1.3f), V(1.1f, 1.3f), V(1.8f, -0.6f), V(-0.2f, -1.4f) };
                    break;
                case GraphPresets.Unreachable:
                    p = new[] { V(-2.0f, 0.4f), V(-0.6f, 1.3f), V(-0.6f, -0.5f), V(1.0f, -1.2f), V(2.2f, 0.2f) };
                    break;
            }
            return p != null && p.Length == n ? p : GraphLayouts.Circle(n, 1.6f);
        }

        private static Vector3 V(float x, float y) => new Vector3(x, y, 0f);

        private static string Dist(int? d) => d.HasValue ? d.Value.ToString() : "∞";

        /// <summary>
        /// 観察の図。step が null なら最後まで（最短経路を太く）、-1 なら最初の状態、k なら k 番目のステップ（0 始まり）の後。
        /// </summary>
        public static GraphModel Map(ShortestPathResult r, int? step)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            var g = r.Graph;
            var dr = r.Dijkstra;
            IReadOnlyList<int?> dist;
            IReadOnlyList<int?> prev;
            IReadOnlyList<bool> settled;
            DijkstraStep current = null;
            if (step.HasValue && step.Value < 0)
            {
                dist = dr.InitialDistances;
                prev = new int?[g.VertexCount];
                settled = new bool[g.VertexCount];
            }
            else if (step.HasValue && step.Value < dr.Steps.Count)
            {
                current = dr.Steps[step.Value];
                dist = current.DistancesAfter;
                prev = current.PreviousAfter;
                settled = current.SettledAfter;
            }
            else
            {
                dist = dr.Distances;
                prev = dr.Previous;
                settled = Enumerable.Range(0, g.VertexCount).Select(v => dr.Distances[v].HasValue).ToList();
            }

            var final = !step.HasValue;
            var positions = Positions(r.Preset, g.VertexCount);
            var model = new GraphModel();
            for (var v = 0; v < g.VertexCount; v++)
            {
                var highlight = current != null ? v == current.Settled : final && (v == r.Target || v == r.Source);
                var color = settled[v] ? SettledColor : OpenColor;
                model.AddNode(new GraphNode(g.LabelOf(v), positions[v], color, highlight ? NodeStyle.Highlight : NodeStyle.Normal, Dist(dist[v])));
            }

            var tree = new HashSet<(int, int)>();
            for (var v = 0; v < g.VertexCount; v++)
                if (prev[v].HasValue) tree.Add(Key(g, prev[v].Value, v));
            var path = new HashSet<(int, int)>();
            if (final && r.Path != null)
                for (var i = 0; i + 1 < r.Path.Count; i++) path.Add(Key(g, r.Path[i], r.Path[i + 1]));
            var checkedEdges = new Dictionary<(int, int), bool>();
            if (current != null)
                foreach (var x in current.Relaxations) checkedEdges[Key(g, x.From, x.To)] = x.Updated;

            foreach (var (a, b, w) in g.Edges())
            {
                var k = (a, b);
                EdgeStyle style;
                if (path.Contains(k)) style = EdgeStyle.Path;
                else if (checkedEdges.TryGetValue(k, out var updated)) style = updated ? EdgeStyle.NewlyAdded : EdgeStyle.Checked;
                else if (tree.Contains(k)) style = EdgeStyle.Added;
                else style = EdgeStyle.Normal;
                model.AddEdge(new GraphEdge(a, b, style, g.Directed, w.ToString()));
            }
            return model;
        }

        /// <summary>辺の鍵。無向では小さい番号を先に（Edges() と同じ向き）。</summary>
        public static (int, int) Key(WeightedGraph g, int a, int b) => g.Directed || a < b ? (a, b) : (b, a);

        /// <summary>
        /// 練習問題の図。最短距離・経路の問題は出発点と目的地を示し、次の頂点の問題は途中の状態（距離と確定）を示す。
        /// marks があれば印を付けた辺を太く描く（最短経路の辺の問題の解答）。答えは図に出さない。
        /// </summary>
        public static GraphModel MapExercise(ShortestPathExerciseData d, bool showState, bool[,] marks)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            var g = d.Graph;
            var positions = GraphLayouts.Circle(g.VertexCount, 1.7f); // 重みの数が中央で重ならないよう少し広く（板からははみ出さない）
            var model = new GraphModel();
            for (var v = 0; v < g.VertexCount; v++)
            {
                string caption = null;
                var color = OpenColor;
                var style = NodeStyle.Normal;
                if (showState)
                {
                    caption = Dist(d.ShownDistances[v]);
                    if (d.ShownSettled[v]) color = SettledColor;
                }
                else if (v == d.Source) { caption = "出発"; color = EndpointColor; style = NodeStyle.Highlight; }
                else if (v == d.Target) { caption = "目的地"; color = EndpointColor; style = NodeStyle.Highlight; }
                model.AddNode(new GraphNode(g.LabelOf(v), positions[v], color, style, caption));
            }
            var marked = new HashSet<(int, int)>();
            if (marks != null)
                for (var a = 0; a < g.VertexCount; a++)
                    for (var b = 0; b < g.VertexCount; b++)
                        if (marks[a, b] && g.HasEdge(a, b)) marked.Add(Key(g, a, b));
            foreach (var (a, b, w) in g.Edges())
                model.AddEdge(new GraphEdge(a, b, marked.Contains((a, b)) ? EdgeStyle.Path : EdgeStyle.Normal, g.Directed, w.ToString()));
            return model;
        }
    }
}
