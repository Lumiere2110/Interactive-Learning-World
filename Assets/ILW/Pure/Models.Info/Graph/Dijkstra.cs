using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Info.Graph
{
    /// <summary>距離の更新（緩和）を1つ調べた記録。</summary>
    public sealed class Relaxation
    {
        internal Relaxation(int from, int to, int weight, int? before, int candidate, bool updated)
        {
            From = from;
            To = to;
            Weight = weight;
            Before = before;
            Candidate = candidate;
            Updated = updated;
        }

        public int From { get; }
        public int To { get; }
        public int Weight { get; }
        /// <summary>調べる前の d(To)。∞ なら null。</summary>
        public int? Before { get; }
        /// <summary>d(From) + w(From, To)。</summary>
        public int Candidate { get; }
        /// <summary>候補の方が小さく、d(To) を書き換えたか。</summary>
        public bool Updated { get; }
    }

    /// <summary>ダイクストラ法の1ステップ：頂点を1つ確定し、そこから出る辺で距離を更新する。</summary>
    public sealed class DijkstraStep
    {
        internal DijkstraStep(int index, int settled, int distance, IReadOnlyList<Relaxation> relaxations,
            IReadOnlyList<int?> distancesBefore, IReadOnlyList<bool> settledBefore,
            IReadOnlyList<int?> distancesAfter, IReadOnlyList<int?> previousAfter, IReadOnlyList<bool> settledAfter,
            IReadOnlyList<int> tiedWith)
        {
            Index = index;
            Settled = settled;
            Distance = distance;
            Relaxations = relaxations;
            DistancesBefore = distancesBefore;
            SettledBefore = settledBefore;
            DistancesAfter = distancesAfter;
            PreviousAfter = previousAfter;
            SettledAfter = settledAfter;
            TiedWith = tiedWith;
        }

        /// <summary>何番目のステップか（0 始まり）。</summary>
        public int Index { get; }
        /// <summary>このステップで確定した頂点。</summary>
        public int Settled { get; }
        /// <summary>確定した頂点の距離（最短距離）。</summary>
        public int Distance { get; }
        /// <summary>確定した頂点から出る辺のうち、行き先がまだ確定していないものを調べた記録（行き先の番号順）。</summary>
        public IReadOnlyList<Relaxation> Relaxations { get; }
        public IReadOnlyList<int?> DistancesBefore { get; }
        public IReadOnlyList<bool> SettledBefore { get; }
        public IReadOnlyList<int?> DistancesAfter { get; }
        public IReadOnlyList<int?> PreviousAfter { get; }
        public IReadOnlyList<bool> SettledAfter { get; }
        /// <summary>確定した頂点と同じ距離で並んでいた、ほかの未確定の頂点（番号の小さい方を先に確定した）。</summary>
        public IReadOnlyList<int> TiedWith { get; }
    }

    /// <summary>ダイクストラ法の結果（不変）。</summary>
    public sealed class DijkstraResult
    {
        internal DijkstraResult(WeightedGraph graph, int source, IReadOnlyList<int?> distances, IReadOnlyList<int?> previous,
            IReadOnlyList<DijkstraStep> steps)
        {
            Graph = graph;
            Source = source;
            Distances = distances;
            Previous = previous;
            Steps = steps;
        }

        public WeightedGraph Graph { get; }
        public int Source { get; }
        /// <summary>出発点からの最短距離。到達できなければ null（∞）。</summary>
        public IReadOnlyList<int?> Distances { get; }
        /// <summary>最短経路での直前の頂点（出発点と到達できない頂点は null）。</summary>
        public IReadOnlyList<int?> Previous { get; }
        public IReadOnlyList<DijkstraStep> Steps { get; }

        /// <summary>出発点だけを距離 0 にした最初の状態。</summary>
        public IReadOnlyList<int?> InitialDistances =>
            Enumerable.Range(0, Graph.VertexCount).Select(v => v == Source ? (int?)0 : null).ToList().AsReadOnly();

        /// <summary>出発点から target への最短経路（頂点の列）。到達できなければ null。</summary>
        public IReadOnlyList<int> PathTo(int target)
        {
            if (target < 0 || target >= Graph.VertexCount) throw new ArgumentOutOfRangeException(nameof(target));
            if (!Distances[target].HasValue) return null;
            var path = new List<int> { target };
            var v = target;
            while (v != Source)
            {
                v = Previous[v] ?? throw new InvalidOperationException("前の頂点が途切れている（" + v + "）。");
                path.Add(v);
            }
            path.Reverse();
            return path.AsReadOnly();
        }
    }

    /// <summary>
    /// ダイクストラ法（重みが 0 以上のグラフの、1つの出発点からの最短距離）。
    /// 未確定の頂点のうち距離が最小のものを確定し、そこから出る辺で距離を更新する、を繰り返す。
    /// 同じ距離の頂点が複数あれば番号の小さい方を先に確定する（結果を毎回同じにするため。最短距離はどれを選んでも同じ）。
    /// 距離は候補が「より小さい」ときだけ更新する（同じなら前の頂点を変えない）。
    /// </summary>
    public static class Dijkstra
    {
        public static DijkstraResult Run(WeightedGraph graph, int source)
        {
            if (graph == null) throw new ArgumentNullException(nameof(graph));
            var n = graph.VertexCount;
            if (source < 0 || source >= n) throw new ArgumentOutOfRangeException(nameof(source), source, "出発点は 0〜" + (n - 1) + "。");
            if (graph.HasNegativeWeight)
                throw new ArgumentException("重みが負の辺がある。ダイクストラ法は重みが 0 以上のグラフでしか正しく求められない。", nameof(graph));

            var dist = new int?[n];
            var prev = new int?[n];
            var settled = new bool[n];
            dist[source] = 0;
            var steps = new List<DijkstraStep>();

            while (true)
            {
                var u = -1;
                for (var v = 0; v < n; v++)
                    if (!settled[v] && dist[v].HasValue && (u < 0 || dist[v].Value < dist[u].Value)) u = v;
                if (u < 0) break; // 残りは到達できない

                var distBefore = Snapshot(dist);
                var settledBefore = Snapshot(settled);
                var tied = Enumerable.Range(0, n).Where(v => v != u && !settled[v] && dist[v] == dist[u]).ToList().AsReadOnly();
                settled[u] = true;
                var relaxations = new List<Relaxation>();
                foreach (var (to, w) in graph.OutEdges(u))
                {
                    if (settled[to]) continue;
                    var candidate = checked(dist[u].Value + w);
                    var before = dist[to];
                    var updated = !before.HasValue || candidate < before.Value;
                    if (updated)
                    {
                        dist[to] = candidate;
                        prev[to] = u;
                    }
                    relaxations.Add(new Relaxation(u, to, w, before, candidate, updated));
                }
                steps.Add(new DijkstraStep(steps.Count, u, dist[u].Value, relaxations.AsReadOnly(), distBefore, settledBefore,
                    Snapshot(dist), Snapshot(prev), Snapshot(settled), tied));
            }
            return new DijkstraResult(graph, source, Snapshot(dist), Snapshot(prev), steps.AsReadOnly());
        }

        private static IReadOnlyList<T> Snapshot<T>(T[] a) => Array.AsReadOnly((T[])a.Clone());
    }
}
