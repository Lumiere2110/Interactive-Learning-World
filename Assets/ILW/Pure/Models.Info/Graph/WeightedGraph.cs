using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Info.Graph
{
    /// <summary>
    /// 重み付きグラフ（不変）。頂点は 0〜n−1 の番号とラベル（A, B, C, …）。辺の重みは整数。
    /// 有向なら a→b と b→a は別の辺。無向なら a–b は1本の辺で、どちらの向きにも同じ重みで通れる。
    /// 自分自身への辺（ループ）は持たない。
    /// </summary>
    public sealed class WeightedGraph
    {
        public const int MaxVertices = 26;

        private readonly int?[,] weights;
        private readonly string[] labels;

        /// <param name="weights">weights[a, b] は辺 a→b の重み。辺が無ければ null。</param>
        public WeightedGraph(int?[,] weights, bool directed, IReadOnlyList<string> labels = null)
        {
            if (weights == null) throw new ArgumentNullException(nameof(weights));
            var n = weights.GetLength(0);
            if (weights.GetLength(1) != n) throw new ArgumentException("重みの表は正方行列であること。", nameof(weights));
            if (n > MaxVertices) throw new ArgumentException("頂点は " + MaxVertices + " 個まで（" + n + " 個）。", nameof(weights));
            for (var a = 0; a < n; a++)
            {
                if (weights[a, a].HasValue) throw new ArgumentException("自分自身への辺（" + a + "）は持てない。", nameof(weights));
                if (!directed)
                    for (var b = 0; b < n; b++)
                        if (weights[a, b] != weights[b, a])
                            throw new ArgumentException("無向グラフでは a–b と b–a の重みが同じであること（" + a + ", " + b + "）。", nameof(weights));
            }
            this.weights = (int?[,])weights.Clone();
            Directed = directed;
            if (labels == null) this.labels = Enumerable.Range(0, n).Select(DefaultLabel).ToArray();
            else
            {
                if (labels.Count != n) throw new ArgumentException("ラベルの数が頂点の数と違う。", nameof(labels));
                this.labels = labels.ToArray();
            }
        }

        /// <summary>0 → A, 1 → B, …</summary>
        public static string DefaultLabel(int i) => ((char)('A' + i)).ToString();

        public int VertexCount => labels.Length;
        public bool Directed { get; }
        public IReadOnlyList<string> Labels => labels;
        public string LabelOf(int v) => labels[v];

        /// <summary>辺 a→b の重み（無ければ null）。</summary>
        public int? Weight(int a, int b)
        {
            Check(a);
            Check(b);
            return weights[a, b];
        }

        public bool HasEdge(int a, int b) => Weight(a, b).HasValue;

        /// <summary>a から出る辺（行き先の番号順）。</summary>
        public IEnumerable<(int To, int Weight)> OutEdges(int a)
        {
            Check(a);
            for (var b = 0; b < VertexCount; b++)
                if (weights[a, b].HasValue) yield return (b, weights[a, b].Value);
        }

        /// <summary>
        /// 辺の一覧。有向なら (a, b) すべて、無向なら a &lt; b の組だけ（1本として数える）。
        /// </summary>
        public IEnumerable<(int From, int To, int Weight)> Edges()
        {
            for (var a = 0; a < VertexCount; a++)
                for (var b = Directed ? 0 : a + 1; b < VertexCount; b++)
                    if (weights[a, b].HasValue) yield return (a, b, weights[a, b].Value);
        }

        public bool HasNegativeWeight => Edges().Any(e => e.Weight < 0);

        /// <summary>経路（頂点の列）の長さ＝通る辺の重みの和。辺が無い区間があれば null。</summary>
        public int? PathLength(IReadOnlyList<int> path)
        {
            if (path == null) throw new ArgumentNullException(nameof(path));
            var sum = 0;
            for (var i = 0; i + 1 < path.Count; i++)
            {
                var w = Weight(path[i], path[i + 1]);
                if (!w.HasValue) return null;
                sum += w.Value;
            }
            return sum;
        }

        private void Check(int v)
        {
            if (v < 0 || v >= VertexCount) throw new ArgumentOutOfRangeException(nameof(v), v, "頂点は 0〜" + (VertexCount - 1) + "。");
        }
    }
}
