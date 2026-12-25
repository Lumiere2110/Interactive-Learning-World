using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Math.Graphs
{
    public enum EulerKind { None, Trail, Circuit }

    /// <summary>
    /// 単純な無向グラフ（頂点は 0 から。自己ループと多重辺は無い）と、その性質。
    /// 総当たりを使うものがあるので、頂点は 8 個まで。重みつきの最短経路などは Models.Info と ALGORITHM LAB にある。
    /// </summary>
    public sealed class SimpleGraph
    {
        public const int MaxVertices = 8;
        private readonly int[] near; // near[v] の桁 u ＝ v と u がつながっている

        public SimpleGraph(int vertices, IEnumerable<(int a, int b)> edges)
        {
            if (vertices < 1 || vertices > MaxVertices) throw new ArgumentOutOfRangeException(nameof(vertices));
            near = new int[vertices];
            foreach (var (a, b) in edges)
            {
                if (a < 0 || b < 0 || a >= vertices || b >= vertices) throw new ArgumentOutOfRangeException(nameof(edges));
                if (a == b) throw new ArgumentException("自己ループは扱わない。");
                near[a] |= 1 << b;
                near[b] |= 1 << a;
            }
        }

        private SimpleGraph(int[] near) { this.near = near; }

        public static SimpleGraph Complete(int n) => new SimpleGraph(n, from a in Enumerable.Range(0, n) from b in Enumerable.Range(0, a) select (a, b));
        public static SimpleGraph CompleteBipartite(int m, int n) => new SimpleGraph(m + n, from a in Enumerable.Range(0, m) from b in Enumerable.Range(m, n) select (a, b));
        public static SimpleGraph Cycle(int n) => new SimpleGraph(n, Enumerable.Range(0, n).Select(i => (i, (i + 1) % n)));

        public int VertexCount => near.Length;
        public bool Has(int a, int b) => (near[a] >> b & 1) != 0;
        public IEnumerable<int> Neighbors(int v) => Enumerable.Range(0, VertexCount).Where(u => Has(v, u));
        public IReadOnlyList<(int a, int b)> Edges => (from a in Enumerable.Range(0, VertexCount) from b in Enumerable.Range(a + 1, VertexCount - a - 1) where Has(a, b) select (a, b)).ToList();
        public int EdgeCount => Edges.Count;
        public int Degree(int v) => Neighbors(v).Count();

        /// <summary>次数の合計（握手補題：辺の数の 2 倍になる）。</summary>
        public int DegreeSum => Enumerable.Range(0, VertexCount).Sum(Degree);
        public IReadOnlyList<int> OddVertices => Enumerable.Range(0, VertexCount).Where(v => Degree(v) % 2 == 1).ToList();

        /// <summary>連結成分（つながっている頂点の集まり）。</summary>
        public IReadOnlyList<IReadOnlyList<int>> Components()
        {
            var seen = 0;
            var all = new List<IReadOnlyList<int>>();
            for (var s = 0; s < VertexCount; s++)
            {
                if ((seen >> s & 1) != 0) continue;
                var set = Reach(s);
                seen |= set;
                all.Add(Enumerable.Range(0, VertexCount).Where(v => (set >> v & 1) != 0).ToList());
            }
            return all;
        }

        public bool Connected => Reach(0) == (1 << VertexCount) - 1;

        /// <summary>木：連結で、閉路が無い（辺の数 ＝ 頂点の数 − 1）。</summary>
        public bool IsTree => Connected && EdgeCount == VertexCount - 1;

        private int Reach(int start)
        {
            int set = 1 << start, before;
            do
            {
                before = set;
                for (var v = 0; v < VertexCount; v++) if ((before >> v & 1) != 0) set |= near[v];
            } while (set != before);
            return set;
        }

        /// <summary>2 色で塗る。塗れたら colors（0・1）、塗れないときは理由になる奇数の長さの閉路 oddCycle を返す。</summary>
        public bool TryTwoColor(out IReadOnlyList<int> colors, out IReadOnlyList<int> oddCycle)
        {
            var color = Enumerable.Repeat(-1, VertexCount).ToArray();
            var parent = Enumerable.Repeat(-1, VertexCount).ToArray();
            for (var s = 0; s < VertexCount; s++)
            {
                if (color[s] >= 0) continue;
                color[s] = 0;
                var queue = new Queue<int>();
                queue.Enqueue(s);
                while (queue.Count > 0)
                {
                    var v = queue.Dequeue();
                    foreach (var u in Neighbors(v))
                    {
                        if (color[u] < 0) { color[u] = 1 - color[v]; parent[u] = v; queue.Enqueue(u); }
                        else if (color[u] == color[v]) { colors = null; oddCycle = CycleThrough(parent, v, u); return false; }
                    }
                }
            }
            colors = color; oddCycle = null;
            return true;
        }

        // 探索の木で v と u から根へたどり、初めて出会う所までをつなぐ（同じ色どうしなので長さは奇数）
        private static IReadOnlyList<int> CycleThrough(int[] parent, int v, int u)
        {
            List<int> Up(int x) { var path = new List<int>(); for (; x >= 0; x = parent[x]) path.Add(x); return path; }
            List<int> a = Up(v), b = Up(u);
            var meet = a.First(b.Contains);
            var cycle = a.TakeWhile(x => x != meet).Concat(new[] { meet }).ToList();
            cycle.AddRange(b.TakeWhile(x => x != meet).Reverse());
            return cycle;
        }

        /// <summary>オイラー路（全部の辺を 1 回ずつ通る道）。辺のある頂点がつながっていて、奇数次数の頂点が 0 個なら閉じた道、2 個なら開いた道。</summary>
        public EulerKind Euler
        {
            get
            {
                if (Components().Count(c => c.Count > 1) > 1) return EulerKind.None;
                var odd = OddVertices.Count;
                return odd == 0 ? EulerKind.Circuit : odd == 2 ? EulerKind.Trail : EulerKind.None;
            }
        }

        /// <summary>オイラー路の頂点の列（無ければ null。辺が無いグラフは頂点 1 つだけ）。</summary>
        public IReadOnlyList<int> EulerTrail()
        {
            if (Euler == EulerKind.None) return null;
            var rest = (int[])near.Clone();
            var start = OddVertices.Count > 0 ? OddVertices[0] : System.Math.Max(0, Array.FindIndex(near, x => x != 0));
            var stack = new Stack<int>();
            var trail = new List<int>();
            stack.Push(start);
            while (stack.Count > 0)
            {
                var v = stack.Peek();
                if (rest[v] == 0) { trail.Add(stack.Pop()); continue; }
                var u = 0;
                while ((rest[v] >> u & 1) == 0) u++;
                rest[v] &= ~(1 << u);
                rest[u] &= ~(1 << v);
                stack.Push(u);
            }
            trail.Reverse();
            return trail;
        }

        /// <summary>ハミルトン路（全部の頂点を 1 回ずつ通る道。closed なら出発点に戻れるもの。頂点 3 個以上）。無ければ null。順に試して探す。</summary>
        public IReadOnlyList<int> HamiltonPath(bool closed)
        {
            if (closed && VertexCount < 3) return null;
            var path = new List<int>();
            bool Go(int v, int used)
            {
                path.Add(v);
                if (path.Count == VertexCount && (!closed || Has(v, path[0]))) return true;
                foreach (var u in Neighbors(v)) if ((used >> u & 1) == 0 && Go(u, used | 1 << u)) return true;
                path.RemoveAt(path.Count - 1);
                return false;
            }
            for (var s = 0; s < (closed ? 1 : VertexCount); s++) if (Go(s, 1 << s)) return path;
            return null;
        }

        /// <summary>隣どうしが違う色になる塗り方のうち、色の数がいちばん少ないもの（彩色数は最大の値 ＋ 1）。</summary>
        public IReadOnlyList<int> MinimumColoring()
        {
            for (var k = 1; ; k++)
            {
                var color = Enumerable.Repeat(-1, VertexCount).ToArray();
                bool Go(int v, int used)
                {
                    if (v == VertexCount) return true;
                    for (var c = 0; c < System.Math.Min(k, used + 1); c++)
                    {
                        if (Neighbors(v).Any(u => u < v && color[u] == c)) continue;
                        color[v] = c;
                        if (Go(v + 1, System.Math.Max(used, c + 1))) return true;
                    }
                    color[v] = -1;
                    return false;
                }
                if (Go(0, 0)) return color;
            }
        }

        public int ChromaticNumber => MinimumColoring().Max() + 1;

        /// <summary>
        /// 平面グラフにできるか（辺が交わらないように描けるか）。ワグナーの定理：辺を縮めたグラフのどれかに
        /// K5 か K3,3 が含まれるときだけ描けない。
        /// </summary>
        public bool Planar => !HasForbiddenMinor(new HashSet<string>());

        private bool HasForbiddenMinor(HashSet<string> seen)
        {
            if (VertexCount < 5 || EdgeCount < 9 || !seen.Add(string.Join(",", near))) return false;
            if (ContainsK5() || ContainsK33()) return true;
            return Edges.Any(e => Contract(e.a, e.b).HasForbiddenMinor(seen));
        }

        private SimpleGraph Contract(int a, int b)
        {
            int Map(int v) => v == b ? a : v > b ? v - 1 : v; // a ＜ b
            var next = new int[VertexCount - 1];
            foreach (var (x, y) in Edges)
            {
                int p = Map(x), q = Map(y);
                if (p == q) continue;
                next[p] |= 1 << q;
                next[q] |= 1 << p;
            }
            return new SimpleGraph(next);
        }

        private IEnumerable<int> Subsets(int size) => Enumerable.Range(0, 1 << VertexCount).Where(s => Size(s) == size);
        private static int Size(int set) { var n = 0; for (; set != 0; set &= set - 1) n++; return n; }

        private bool ContainsK5() => Subsets(5).Any(s => Enumerable.Range(0, VertexCount).All(v => (s >> v & 1) == 0 || (near[v] & s) == (s & ~(1 << v))));

        private bool ContainsK33() => Subsets(3).Any(s => Size(Enumerable.Range(0, VertexCount).Where(v => (s >> v & 1) != 0).Aggregate(~0, (c, v) => c & near[v])) >= 3);

        /// <summary>交わらないように描いたときの面の数（外側も 1 つ）。オイラーの公式 V − E + F ＝ 1 ＋ 連結成分の数。描けないなら null。</summary>
        public int? Faces => Planar ? EdgeCount - VertexCount + 1 + Components().Count : (int?)null;
    }
}
