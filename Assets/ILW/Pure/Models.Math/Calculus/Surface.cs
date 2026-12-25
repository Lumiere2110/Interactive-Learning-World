using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Math.Calculus
{
    public enum CriticalKind { Maximum, Minimum, Saddle, Unknown }

    /// <summary>2 変数の関数。値と、2 階までの偏導関数。</summary>
    public sealed class Surface
    {
        private Surface(string name, double range, Func<double, double, double> f, Func<double, double, (double, double)> g, Func<double, double, (double, double, double)> h) { Name = name; Range = range; F = f; Gradient = g; Second = h; }
        public string Name { get; }
        /// <summary>図に写す範囲（−Range〜Range）。</summary>
        public double Range { get; }
        public Func<double, double, double> F { get; }
        /// <summary>(∂f/∂x, ∂f/∂y)。</summary>
        public Func<double, double, (double x, double y)> Gradient { get; }
        /// <summary>(∂²f/∂x², ∂²f/∂x∂y, ∂²f/∂y²)。</summary>
        public Func<double, double, (double xx, double xy, double yy)> Second { get; }

        private static double Bell(double x, double y) => System.Math.Exp(-x * x - y * y);
        public static readonly Surface Saddle = new Surface("x^2 − y^2", 2, (x, y) => x * x - y * y, (x, y) => (2 * x, -2 * y), (x, y) => (2, 0, -2));
        public static readonly Surface Hill = new Surface("e^(−x^2 − y^2)", 2, Bell, (x, y) => (-2 * x * Bell(x, y), -2 * y * Bell(x, y)), (x, y) => ((4 * x * x - 2) * Bell(x, y), 4 * x * y * Bell(x, y), (4 * y * y - 2) * Bell(x, y)));
        public static readonly Surface Product = new Surface("x y", 2, (x, y) => x * y, (x, y) => (y, x), (x, y) => (0, 1, 0));
        public static readonly Surface Waves = new Surface("sin x cos y", 3, (x, y) => System.Math.Sin(x) * System.Math.Cos(y), (x, y) => (System.Math.Cos(x) * System.Math.Cos(y), -System.Math.Sin(x) * System.Math.Sin(y)), (x, y) => (-System.Math.Sin(x) * System.Math.Cos(y), -System.Math.Cos(x) * System.Math.Sin(y), -System.Math.Sin(x) * System.Math.Cos(y)));
        public static readonly Surface Bowl = new Surface("x^2 + y^2", 2, (x, y) => x * x + y * y, (x, y) => (2 * x, 2 * y), (x, y) => (2, 0, 2));
        public static readonly Surface FlatBowl = new Surface("x^4 + y^4", 1.4, (x, y) => x * x * x * x + y * y * y * y, (x, y) => (4 * x * x * x, 4 * y * y * y), (x, y) => (12 * x * x, 0, 12 * y * y));
        public static readonly Surface Cubic = new Surface("x^3 + y^3", 1.4, (x, y) => x * x * x + y * y * y, (x, y) => (3 * x * x, 3 * y * y), (x, y) => (6 * x, 0, 6 * y));

        /// <summary>角度（ラジアン）の向きへの傾き。</summary>
        public double Directional(double x, double y, double angle) { var g = Gradient(x, y); return g.x * System.Math.Cos(angle) + g.y * System.Math.Sin(angle); }
        /// <summary>接平面の高さ。</summary>
        public double Tangent(double x, double y, double dx, double dy) { var g = Gradient(x, y); return F(x, y) + g.x * dx + g.y * dy; }

        public static double Hessian(double xx, double xy, double yy) => xx * yy - xy * xy;
        /// <summary>停留点の種類（H = 0 では、これだけでは決まらない）。</summary>
        public static CriticalKind Classify(double xx, double xy, double yy) { var h = Hessian(xx, xy, yy); return System.Math.Abs(h) < 1e-12 ? CriticalKind.Unknown : h < 0 ? CriticalKind.Saddle : xx < 0 ? CriticalKind.Maximum : CriticalKind.Minimum; }

        /// <summary>高さ level の等高線（つないだ折れ線）。格子を三角に分けて追う。</summary>
        public IReadOnlyList<IReadOnlyList<(double x, double y)>> Contour(double level, int cells)
        {
            var next = new Dictionary<(int, int, int, int), List<((int, int, int, int) edge, (double, double) point)>>(); var step = 2 * Range / cells;
            // ちょうど格子点を通ると線が切れるので、高さをほんの少しずらす
            var at = level + 1e-9 * Range; double X(int i) => -Range + i * step; double V(int i, int j) => F(X(i), X(j)) - at;
            var points = new Dictionary<(int, int, int, int), (double, double)>();
            void Join((int, int, int, int) a, (int, int, int, int) b) { foreach (var (p, q) in new[] { (a, b), (b, a) }) { if (!next.TryGetValue(p, out var l)) next[p] = l = new List<((int, int, int, int), (double, double))>(); l.Add((q, points[q])); } }
            // 辺の上で高さがちょうど同じになる所（半分ずつせばめる）
            double Cross((int i, int j) p, (int i, int j) q, bool above)
            {
                double l = 0, r = 1;
                for (var k = 0; k < 24; k++) { var m = (l + r) / 2; if (F(X(p.i) + (X(q.i) - X(p.i)) * m, X(p.j) + (X(q.j) - X(p.j)) * m) - at > 0 == above) l = m; else r = m; }
                return (l + r) / 2;
            }
            void Triangle((int i, int j) a, (int i, int j) b, (int i, int j) c)
            {
                var found = new List<(int, int, int, int)>();
                foreach (var (p, q) in new[] { (a, b), (b, c), (a, c) })
                {
                    double u = V(p.i, p.j), v = V(q.i, q.j); if (u > 0 == v > 0) continue;
                    var key = p.CompareTo(q) < 0 ? (p.i, p.j, q.i, q.j) : (q.i, q.j, p.i, p.j); var t = Cross(p, q, u > 0); points[key] = (X(p.i) + (X(q.i) - X(p.i)) * t, X(p.j) + (X(q.j) - X(p.j)) * t); found.Add(key);
                }
                if (found.Count == 2) Join(found[0], found[1]);
            }
            for (var i = 0; i < cells; i++) for (var j = 0; j < cells; j++) { Triangle((i, j), (i + 1, j), (i + 1, j + 1)); Triangle((i, j), (i, j + 1), (i + 1, j + 1)); }

            var used = new HashSet<(int, int, int, int)>(); var lines = new List<IReadOnlyList<(double, double)>>();
            // 端のある線から先に、残りは輪として追う
            foreach (var start in next.Keys.OrderBy(k => next[k].Count).ThenBy(k => k).ToArray())
            {
                if (!used.Add(start)) continue;
                var line = new List<(double, double)> { points[start] }; var now = start;
                while (true) { var go = next[now].Where(n => !used.Contains(n.edge)).ToArray(); if (go.Length == 0) break; now = go[0].edge; used.Add(now); line.Add(points[now]); }
                if (next[start].Count == 2 && next[now].Any(n => n.edge.Equals(start)) && line.Count > 2) line.Add(points[start]);
                if (line.Count > 1) lines.Add(line);
            }
            return lines;
        }
    }

    /// <summary>重積分（長方形・三角形・円板）。</summary>
    public static class DoubleIntegral
    {
        /// <summary>[0, a] × [0, b] を n × n に分け、真ん中の高さの柱を足す。</summary>
        public static double Pillars(Func<double, double, double> f, double a, double b, int n)
        {
            double h = a / n, k = b / n, s = 0; for (var i = 0; i < n; i++) for (var j = 0; j < n; j++) s += f((i + 0.5) * h, (j + 0.5) * k);
            return s * h * k;
        }

        /// <summary>扇形の輪の一切れの、正確な面積。</summary>
        public static double Sector(double r, double dr, double angle) => ((r + dr) * (r + dr) - r * r) * angle / 2;
    }
}
