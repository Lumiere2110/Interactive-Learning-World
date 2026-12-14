using System;
using System.Collections.Generic;
using UnityEngine;

namespace ILW.Visualization.Graph
{
    /// <summary>辺の見た目。意味は教材側の対応付け（マッパー）が決め、ここは描き分けるだけ。</summary>
    public enum EdgeStyle
    {
        /// <summary>関係に含まれる対。</summary>
        Normal,
        /// <summary>反例として「ある」対（赤く点滅）。</summary>
        Violation,
        /// <summary>反例として「足りない」対（赤い点線）。</summary>
        Missing,
        /// <summary>閉包で加わった対（緑）。</summary>
        Added,
        /// <summary>いまのステップで加わった対（黄色く点滅）。</summary>
        NewlyAdded,
        /// <summary>いま調べている辺（黄色、点滅しない）。</summary>
        Checked,
        /// <summary>答えの道（太い緑：最短経路など）。</summary>
        Path,
    }

    public enum NodeStyle { Normal, Highlight }

    /// <summary>描く頂点。位置はグラフの中心を原点とするローカル座標（m）。</summary>
    public sealed class GraphNode
    {
        public GraphNode(string label, Vector3 position, Color color, NodeStyle style = NodeStyle.Normal, string caption = null)
        {
            Caption = caption;
            Label = label ?? throw new ArgumentNullException(nameof(label));
            Position = position;
            Color = color;
            Style = style;
        }

        public string Label { get; }
        public Vector3 Position { get; }
        public Color Color { get; }
        public NodeStyle Style { get; }
        /// <summary>頂点の横に添える短い文（例：いまの距離）。無ければ null。</summary>
        public string Caption { get; }
    }

    /// <summary>描く辺。From == To はループ。Directed が false なら矢じりの無い線（ハッセ図）。</summary>
    public sealed class GraphEdge
    {
        public GraphEdge(int from, int to, EdgeStyle style, bool directed = true, string label = null)
        {
            Label = label;
            From = from;
            To = to;
            Style = style;
            Directed = directed;
        }

        public int From { get; }
        public int To { get; }
        public EdgeStyle Style { get; }
        public bool Directed { get; }
        /// <summary>辺の中ほどに添える文（例：重み）。無ければ null。</summary>
        public string Label { get; }
        public bool IsLoop => From == To;
        public override string ToString() => "(" + From + "→" + To + ", " + Style + (Directed ? "" : ", 無向") + ")";
    }

    /// <summary>
    /// 描くグラフ（表示用のデータ）。計算結果から教材ごとのマッパーが作り、<see cref="GraphView"/> が描く。
    /// 同じ頂点の組に同じ向きの辺を2本入れることはできない（見た目で区別できないため）。
    /// </summary>
    public sealed class GraphModel
    {
        private readonly List<GraphNode> nodes = new List<GraphNode>();
        private readonly List<GraphEdge> edges = new List<GraphEdge>();
        private readonly HashSet<(int, int)> keys = new HashSet<(int, int)>();

        public IReadOnlyList<GraphNode> Nodes => nodes;
        public IReadOnlyList<GraphEdge> Edges => edges;

        public GraphModel AddNode(GraphNode node)
        {
            nodes.Add(node ?? throw new ArgumentNullException(nameof(node)));
            return this;
        }

        public GraphModel AddEdge(GraphEdge edge)
        {
            if (edge == null) throw new ArgumentNullException(nameof(edge));
            if (edge.From < 0 || edge.From >= nodes.Count || edge.To < 0 || edge.To >= nodes.Count)
                throw new ArgumentOutOfRangeException(nameof(edge), "辺 " + edge + " の端が頂点の範囲（0〜" + (nodes.Count - 1) + "）外。");
            if (!keys.Add((edge.From, edge.To)))
                throw new InvalidOperationException("辺 " + edge + " が2回指定された。");
            edges.Add(edge);
            return this;
        }

        public bool HasEdge(int from, int to) => keys.Contains((from, to));

        public int Count(EdgeStyle style)
        {
            var c = 0;
            foreach (var e in edges) if (e.Style == style) c++;
            return c;
        }
    }
}
