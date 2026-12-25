using System;
using System.Collections.Generic;

namespace ILW.Models.Physics.Electrostatics
{
    /// <summary>電位の図のための計算：等電位線（格子からたどる近似）と、道にそった仕事（電場の線積分）。</summary>
    public static class PotentialMap
    {
        /// <summary>盤の範囲の格子点の電位 [V]。電荷に近すぎて決まらない点は NaN。v[列, 行]。</summary>
        public static double[,] Sample(IReadOnlyList<PointCharge> charges, double minX, double maxX, double minY, double maxY, int columns, int rows)
        {
            if (columns < 2 || rows < 2) throw new ArgumentOutOfRangeException(nameof(columns), "格子は 2 × 2 以上。");
            var v = new double[columns, rows];
            for (var i = 0; i < columns; i++)
                for (var j = 0; j < rows; j++)
                {
                    var p = new Vec3(minX + (maxX - minX) * i / (columns - 1), minY + (maxY - minY) * j / (rows - 1), 0);
                    v[i, j] = Electrostatics.TryPotential(charges, p, out var x) ? x : double.NaN;
                }
            return v;
        }

        /// <summary>
        /// 値が level の線（等電位線）を、格子のマスごとの短い線分で返す（マーチングスクエア法）。
        /// マスの辺の上は直線で補間する。NaN の角があるマスは描かない。
        /// </summary>
        public static IReadOnlyList<(Vec3 a, Vec3 b)> Contour(double[,] v, double level, double minX, double maxX, double minY, double maxY)
        {
            int nx = v.GetLength(0), ny = v.GetLength(1);
            double dx = (maxX - minX) / (nx - 1), dy = (maxY - minY) / (ny - 1);
            var list = new List<(Vec3, Vec3)>();
            var cut = new List<Vec3>(4);
            for (var i = 0; i + 1 < nx; i++)
                for (var j = 0; j + 1 < ny; j++)
                {
                    double a = v[i, j] - level, b = v[i + 1, j] - level, c = v[i + 1, j + 1] - level, d = v[i, j + 1] - level;
                    if (double.IsNaN(a + b + c + d)) continue;
                    double x = minX + i * dx, y = minY + j * dy;
                    cut.Clear();
                    // 角の値が 0 のときは正の側とみなす（同じ角を 2 回数えない）
                    void Edge(double p, double q, double x0, double y0, double x1, double y1)
                    {
                        if (p >= 0 == q >= 0) return;
                        var t = p / (p - q);
                        cut.Add(new Vec3(x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, 0));
                    }
                    Edge(a, b, x, y, x + dx, y);
                    Edge(b, c, x + dx, y, x + dx, y + dy);
                    Edge(c, d, x + dx, y + dy, x, y + dy);
                    Edge(d, a, x, y + dy, x, y);
                    if (cut.Count == 2) list.Add((cut[0], cut[1]));
                    else if (cut.Count == 4)
                    {
                        // 鞍の形：マスの真ん中の値で、どちらの組をつなぐかを決める
                        if (a + b + c + d >= 0 == a >= 0) { list.Add((cut[0], cut[1])); list.Add((cut[2], cut[3])); }
                        else { list.Add((cut[3], cut[0])); list.Add((cut[1], cut[2])); }
                    }
                }
            return list;
        }

        /// <summary>
        /// 折れ線の道にそって電荷 q を運ぶとき、静電気力がする仕事 q∫E・dl [J]（中点則の数値計算）。電位を使わずに求める。
        /// 道が電荷の上を通るなら例外。
        /// </summary>
        public static double WorkAlong(IReadOnlyList<PointCharge> charges, IReadOnlyList<Vec3> path, double q, int stepsPerSegment = 4000)
        {
            if (stepsPerSegment < 1) throw new ArgumentOutOfRangeException(nameof(stepsPerSegment));
            var sum = 0.0;
            for (var s = 0; s + 1 < path.Count; s++)
            {
                var d = (path[s + 1] - path[s]) / stepsPerSegment;
                for (var i = 0; i < stepsPerSegment; i++)
                {
                    if (!Electrostatics.TryField(charges, path[s] + d * (i + 0.5), out var e)) throw new ArgumentException("道が電荷の上を通る。", nameof(path));
                    sum += Vec3.Dot(e, d);
                }
            }
            return q * sum;
        }

        /// <summary>点 p と線分 a–b の距離。</summary>
        public static double DistanceToSegment(Vec3 p, Vec3 a, Vec3 b)
        {
            var d = b - a;
            var l2 = d.SqrLength;
            var t = l2 == 0 ? 0 : System.Math.Max(0, System.Math.Min(1, Vec3.Dot(p - a, d) / l2));
            return Vec3.Distance(p, a + d * t);
        }
    }
}
