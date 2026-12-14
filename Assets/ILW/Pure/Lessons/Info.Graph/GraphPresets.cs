using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Models.Info.Graph;

namespace ILW.Lessons.Info.Graph
{
    /// <summary>例のグラフ（頂点の数・向き・辺の重み・出発点・目的地）。距離はテストで手計算と照合している。</summary>
    public sealed class GraphPreset
    {
        internal GraphPreset(string id, int size, bool directed, int source, int target, params (int a, int b, int w)[] edges)
        {
            Id = id;
            Size = size;
            Directed = directed;
            Source = source;
            Target = target;
            Edges = edges;
        }

        public string Id { get; }
        public int Size { get; }
        public bool Directed { get; }
        public int Source { get; }
        public int Target { get; }
        public IReadOnlyList<(int a, int b, int w)> Edges { get; }

        /// <summary>重みの表（0 は辺なし）。無向なら左右対称。</summary>
        public int[,] Weights()
        {
            var m = new int[Size, Size];
            foreach (var (a, b, w) in Edges)
            {
                m[a, b] = w;
                if (!Directed) m[b, a] = w;
            }
            return m;
        }
    }

    public static class GraphPresets
    {
        public const string Custom = "custom";
        public const string Basic = "basic";
        public const string Detour = "detour";
        public const string OneWay = "oneway";
        public const string Unreachable = "unreachable";

        private const int A = 0, B = 1, C = 2, D = 3, E = 4, F = 5;

        private static readonly GraphPreset[] All =
        {
            // 6駅の路線図（無向）。A→F の最短は A-C-B-D-E-F = 13
            new GraphPreset(Basic, 6, false, A, F,
                (A, B, 4), (A, C, 2), (B, C, 1), (B, D, 5), (C, D, 8), (C, E, 9), (D, E, 2), (D, F, 6), (E, F, 3)),
            // 遠回りが近い（無向）。A-D は直接 9、A-B-C-D は 7
            new GraphPreset(Detour, 4, false, A, D, (A, D, 9), (A, B, 2), (B, C, 3), (C, D, 2)),
            // 一方通行の道（有向）。A→E の最短は A-B-C-D-E = 8。E から A へは戻れない
            new GraphPreset(OneWay, 5, true, A, E, (A, B, 3), (A, D, 8), (B, C, 2), (C, D, 2), (D, E, 1), (E, B, 4), (B, E, 9)),
            // 到達できない頂点がある（無向）。D・E は A とつながっていない
            new GraphPreset(Unreachable, 5, false, A, E, (A, B, 1), (B, C, 2), (A, C, 4), (D, E, 3)),
        };

        public static readonly IReadOnlyList<string> AllChoices = Array.AsReadOnly(new[] { Custom, Basic, Detour, OneWay, Unreachable });

        public static GraphPreset Get(string id) =>
            All.FirstOrDefault(p => p.Id == id) ?? throw new ArgumentException("例のグラフ \"" + id + "\" は無い。", nameof(id));

        /// <summary>重みの表（0 は辺なし）からグラフを作る。</summary>
        public static WeightedGraph ToGraph(int[,] weights, bool directed)
        {
            var n = weights.GetLength(0);
            var m = new int?[n, n];
            for (var a = 0; a < n; a++)
                for (var b = 0; b < n; b++)
                    if (weights[a, b] != 0) m[a, b] = weights[a, b];
            return new WeightedGraph(m, directed);
        }
    }
}
