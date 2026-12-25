using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Math.Graphs
{
    /// <summary>
    /// 平面グラフを、辺がまっすぐで交わらないように格子点に置く。
    /// 頂点を 1 つずつ動かして、ぶつかりが減る場所を選ぶ（始めの置き方を変えて何度か試す。同じグラフなら毎回同じ図になる）。
    /// </summary>
    public static class PlanarDrawing
    {
        /// <summary>格子の一辺の点の数。</summary>
        public const int Size = 7;
        private const int Restarts = 80, Sweeps = 14;

        /// <summary>頂点ごとの格子点。平面グラフでないときと、見つからなかったときは null。</summary>
        public static IReadOnlyList<(int x, int y)> Find(SimpleGraph g)
        {
            if (!g.Planar) return null;
            var edges = g.Edges.ToArray();
            var mine = Enumerable.Range(0, g.VertexCount).Select(v => edges.Where(e => e.a == v || e.b == v).ToArray()).ToArray();
            uint state = 1;
            int Next(int n) { state = state * 1664525 + 1013904223; return (int)((state >> 8) % (uint)n); }
            for (var t = 0; t < Restarts; t++)
            {
                var at = Enumerable.Range(0, Size * Size).Select(i => (x: i % Size, y: i / Size)).ToArray();
                for (var i = at.Length - 1; i > 0; i--) { var j = Next(i + 1); (at[i], at[j]) = (at[j], at[i]); }
                var p = at.Take(g.VertexCount).ToArray();
                for (var s = 0; s < Sweeps; s++)
                {
                    var moved = false;
                    for (var v = 0; v < p.Length; v++) moved |= Improve(p, v, (q, w) => Conflicts(q, w, mine[w], edges));
                    if (!moved) break;
                }
                if (Enumerable.Range(0, p.Length).Any(v => Conflicts(p, v, mine[v], edges) > 0)) continue;
                // 交わらない形ができたら、見やすさ（点どうし・点と線の近さ、線の長さ）で整える
                for (var s = 0; s < 6; s++)
                {
                    var moved = false;
                    for (var v = 0; v < p.Length; v++) moved |= Improve(p, v, (q, w) => 1000.0 * Conflicts(q, w, mine[w], edges) + Crowding(q, edges));
                    if (!moved) break;
                }
                return p;
            }
            return null;
        }

        private static bool Improve((int x, int y)[] p, int v, Func<(int x, int y)[], int, double> cost)
        {
            var was = p[v];
            var best = was;
            var least = cost(p, v);
            for (var i = 0; i < Size * Size; i++)
            {
                (int x, int y) at = (i % Size, i / Size);
                if (Array.IndexOf(p, at) >= 0) continue;
                p[v] = at;
                var c = cost(p, v);
                if (c < least - 1e-9) { least = c; best = at; }
            }
            p[v] = best;
            return best != was;
        }

        /// <summary>頂点 v とその辺が、ほかの点・辺にぶつかる数。</summary>
        private static int Conflicts((int x, int y)[] p, int v, (int a, int b)[] mine, (int a, int b)[] edges)
        {
            var n = 0;
            foreach (var e in edges) if (e.a != v && e.b != v && OnSegment(p[e.a], p[e.b], p[v])) n++;
            foreach (var m in mine)
            {
                for (var u = 0; u < p.Length; u++) if (u != m.a && u != m.b && OnSegment(p[m.a], p[m.b], p[u])) n++;
                foreach (var e in edges) if (e.a != m.a && e.a != m.b && e.b != m.a && e.b != m.b && Cross(p[m.a], p[m.b], p[e.a], p[e.b])) n++;
            }
            return n;
        }

        private static double Crowding((int x, int y)[] p, (int a, int b)[] edges)
        {
            double sum = 0;
            for (var u = 0; u < p.Length; u++)
            {
                for (var w = 0; w < u; w++) sum += 3.0 / Square(p[u], p[w]);
                foreach (var e in edges)
                    if (e.a != u && e.b != u)
                    {
                        double dx = p[e.b].x - p[e.a].x, dy = p[e.b].y - p[e.a].y;
                        var t = System.Math.Max(0, System.Math.Min(1, ((p[u].x - p[e.a].x) * dx + (p[u].y - p[e.a].y) * dy) / (dx * dx + dy * dy)));
                        double ex = p[e.a].x + t * dx - p[u].x, ey = p[e.a].y + t * dy - p[u].y;
                        sum += 1.0 / System.Math.Max(0.01, ex * ex + ey * ey);
                    }
            }
            foreach (var e in edges) sum += 0.02 * Square(p[e.a], p[e.b]);
            return sum;
        }

        private static int Square((int x, int y) a, (int x, int y) b) => (a.x - b.x) * (a.x - b.x) + (a.y - b.y) * (a.y - b.y);
        private static int Turn((int x, int y) a, (int x, int y) b, (int x, int y) c) => System.Math.Sign((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x));

        /// <summary>点 q が線分 ab の上にある（端も含む）。</summary>
        public static bool OnSegment((int x, int y) a, (int x, int y) b, (int x, int y) q) =>
            Turn(a, b, q) == 0 && q.x >= System.Math.Min(a.x, b.x) && q.x <= System.Math.Max(a.x, b.x) && q.y >= System.Math.Min(a.y, b.y) && q.y <= System.Math.Max(a.y, b.y);

        /// <summary>線分 ab と cd が交わる（触れるだけでも）。</summary>
        public static bool Cross((int x, int y) a, (int x, int y) b, (int x, int y) c, (int x, int y) d) =>
            Turn(a, b, c) * Turn(a, b, d) < 0 && Turn(c, d, a) * Turn(c, d, b) < 0 || OnSegment(a, b, c) || OnSegment(a, b, d) || OnSegment(c, d, a) || OnSegment(c, d, b);
    }
}
