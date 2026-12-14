using System.Collections.Generic;
using ILW.Models.Info.Graph;

namespace ILW.Lessons.Info.Graph
{
    /// <summary>「最短経路」教材の計算結果（不変）。すべて Model Engine の値をそのまま持つ。</summary>
    public sealed class ShortestPathResult
    {
        internal ShortestPathResult(WeightedGraph graph, string preset, int source, int target)
        {
            Graph = graph;
            Preset = preset;
            Source = source;
            Target = target;
            Dijkstra = ILW.Models.Info.Graph.Dijkstra.Run(graph, source);
            Path = Dijkstra.PathTo(target);
        }

        public WeightedGraph Graph { get; }
        /// <summary>例のグラフの ID（画面で頂点の並べ方を決めるため）。手で編集したら custom。</summary>
        public string Preset { get; }
        public int Source { get; }
        public int Target { get; }
        public DijkstraResult Dijkstra { get; }
        /// <summary>出発点から目的地への最短経路（到達できなければ null）。</summary>
        public IReadOnlyList<int> Path { get; }
        public int? Distance => Dijkstra.Distances[Target];
    }
}
