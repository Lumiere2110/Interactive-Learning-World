using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Physics.Electrostatics
{
    /// <summary>電気力線がどこで終わったか。</summary>
    public enum FieldLineEnd
    {
        /// <summary>反対の符号の電荷に入った（<see cref="FieldLine.EndCharge"/>）。</summary>
        OnCharge,
        /// <summary>計算する範囲（盤）の外に出た。</summary>
        LeftBounds,
        /// <summary>長さの上限に達した。</summary>
        MaxLength,
        /// <summary>電場がほぼ 0 の点（向きが決まらない点）に着いた。</summary>
        Stagnation,
    }

    /// <summary>1 本の電気力線（点の列 [m]）。</summary>
    public sealed class FieldLine
    {
        public FieldLine(int startCharge, IReadOnlyList<Vec3> points, FieldLineEnd end, int endCharge)
        {
            StartCharge = startCharge; Points = points; End = end; EndCharge = endCharge;
        }

        /// <summary>出発した電荷の番号。</summary>
        public int StartCharge { get; }
        /// <summary>点の列。正の電荷から出た線は E の向きに、負の電荷から出た線は E の逆向きにたどった順。</summary>
        public IReadOnlyList<Vec3> Points { get; }
        public FieldLineEnd End { get; }
        /// <summary><see cref="FieldLineEnd.OnCharge"/> のとき、入った電荷の番号（ほかは -1）。</summary>
        public int EndCharge { get; }
    }

    /// <summary>電気力線を引く設定。長さは m、電気量は C。</summary>
    public sealed class FieldLineSettings
    {
        /// <summary>1 本あたりの電気量（電荷から出る本数 = |q| / これ を四捨五入、0 でない電荷は最低 1 本）。</summary>
        public double ChargePerLine = 1e-9;
        /// <summary>計算する範囲（xy 平面の長方形）。出たら止める。</summary>
        public double MinX = -0.3, MaxX = 0.3, MinY = -0.2, MaxY = 0.2;
        /// <summary>電荷の中心から、線を出し始める距離。</summary>
        public double StartRadius = 0.004;
        /// <summary>反対の符号の電荷にこの距離まで近づいたら、その電荷に入ったとみなす。</summary>
        public double CaptureRadius = 0.004;
        /// <summary>刻み = 一番近い電荷までの距離 × これ（近いほど細かく）。</summary>
        public double StepFactor = 0.05;
        public double MinStep = 0.0002, MaxStep = 0.005;
        /// <summary>1 本の長さの上限。</summary>
        public double MaxLength = 2.0;
        /// <summary>電場の大きさがこれ未満の点は「向きが決まらない点」とみなす [N/C]。</summary>
        public double StagnationField = 1e-6;

        public FieldLineSettings Copy() => (FieldLineSettings)MemberwiseClone();
    }

    /// <summary>
    /// 電気力線（電場の向きにそってたどった曲線）。電荷はすべて xy 平面（z = 0）にあるとする。
    /// そのとき平面の上の電場は平面にそう（平面についての鏡映で配置が変わらないため）ので、平面の中で引いた線は近似なしの力線になる。
    /// 数値積分は 4 次のルンゲ＝クッタ法（向きだけの場 E/|E| を、長さ s についてたどる）。
    ///
    /// 本数の決め方：正の電荷から |q| に比例する本数を等しい角度で出し、E の向きにたどる。
    /// 負の電荷には、正の電荷から入ってきた本数が足りない分だけ、入ってきた線から離れた角度で出し、E の逆向きにたどる
    /// （正の電荷が無い配置では、負の電荷から全部出す）。
    /// </summary>
    public static class FieldLines
    {
        public static IReadOnlyList<FieldLine> Trace(IReadOnlyList<PointCharge> charges, FieldLineSettings settings)
        {
            if (charges == null) throw new ArgumentNullException(nameof(charges));
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            Validate(charges, settings);
            var lines = new List<FieldLine>();
            var arrivals = new Dictionary<int, List<double>>();

            for (var i = 0; i < charges.Count; i++)
            {
                if (charges[i].Charge <= 0) continue;
                var n = LineCount(charges[i].Charge, settings);
                for (var k = 0; k < n; k++)
                {
                    var line = TraceOne(charges, i, 2 * System.Math.PI * k / n, +1, settings);
                    lines.Add(line);
                    if (line.End == FieldLineEnd.OnCharge)
                    {
                        if (!arrivals.TryGetValue(line.EndCharge, out var list)) arrivals[line.EndCharge] = list = new List<double>();
                        var before = line.Points[line.Points.Count - 2] - charges[line.EndCharge].Position;
                        list.Add(System.Math.Atan2(before.Y, before.X));
                    }
                }
            }

            for (var i = 0; i < charges.Count; i++)
            {
                if (charges[i].Charge >= 0) continue;
                var n = LineCount(charges[i].Charge, settings);
                var came = arrivals.TryGetValue(i, out var list) ? list : new List<double>();
                var extra = n - came.Count;
                if (extra <= 0) continue;
                // 等しい角度の候補のうち、入ってきた線から遠いものから使う（同じ距離なら角度の小さい方。毎回同じ結果）
                var candidates = Enumerable.Range(0, n).Select(k => 2 * System.Math.PI * k / n)
                    .Select(a => (angle: a, gap: came.Count == 0 ? System.Math.PI : came.Min(c => AngleGap(a, c))))
                    .OrderByDescending(c => c.gap).ThenBy(c => c.angle)
                    .Take(extra).Select(c => c.angle).OrderBy(a => a);
                foreach (var a in candidates) lines.Add(TraceOne(charges, i, a, -1, settings));
            }
            return lines;
        }

        /// <summary>電荷 q から出る本数。</summary>
        public static int LineCount(double q, FieldLineSettings settings)
        {
            if (q == 0) return 0;
            return System.Math.Max(1, (int)System.Math.Round(System.Math.Abs(q) / settings.ChargePerLine, MidpointRounding.AwayFromZero));
        }

        private static void Validate(IReadOnlyList<PointCharge> charges, FieldLineSettings s)
        {
            foreach (var c in charges)
                if (c.Position.Z != 0) throw new ArgumentException("電気力線は xy 平面（z = 0）の電荷だけで引く：" + c);
            if (!(s.ChargePerLine > 0) || !(s.StartRadius > 0) || !(s.CaptureRadius > 0) || !(s.MinStep > 0) || !(s.MaxStep >= s.MinStep)
                || !(s.MaxLength > 0) || !(s.StepFactor > 0) || !(s.MaxX > s.MinX) || !(s.MaxY > s.MinY))
                throw new ArgumentException("電気力線の設定がおかしい。");
        }

        private static double AngleGap(double a, double b)
        {
            var d = System.Math.Abs(a - b) % (2 * System.Math.PI);
            return d > System.Math.PI ? 2 * System.Math.PI - d : d;
        }

        private static FieldLine TraceOne(IReadOnlyList<PointCharge> charges, int start, double angle, int sign, FieldLineSettings s)
        {
            var origin = charges[start].Position;
            var p = origin + new Vec3(System.Math.Cos(angle), System.Math.Sin(angle), 0) * s.StartRadius;
            var points = new List<Vec3> { origin, p };
            var length = s.StartRadius;
            var previous = p - origin;
            while (true)
            {
                var hit = Captured(charges, start, p, sign, s);
                if (hit >= 0) { points.Add(charges[hit].Position); return new FieldLine(start, points, FieldLineEnd.OnCharge, hit); }
                if (p.X < s.MinX || p.X > s.MaxX || p.Y < s.MinY || p.Y > s.MaxY) return new FieldLine(start, points, FieldLineEnd.LeftBounds, -1);
                if (length >= s.MaxLength) return new FieldLine(start, points, FieldLineEnd.MaxLength, -1);
                var h = System.Math.Min(s.MaxStep, System.Math.Max(s.MinStep, s.StepFactor * Nearest(charges, p)));
                if (!Step(charges, p, h, sign, s, out var next)) return new FieldLine(start, points, FieldLineEnd.Stagnation, -1);
                // 向きがほぼ反対に変わった＝電場が 0 の点をまたいだ（同符号の 2 つの電荷の間など）。そこで止める
                // 進んだ距離が刻みよりずっと短い＝向きが打ち消し合っている（電場が 0 の点の手前）。そこでも止める
                var moved = next - p;
                if (Vec3.Dot(moved, previous) < -0.5 * moved.Length * previous.Length || moved.Length < 0.1 * h) return new FieldLine(start, points, FieldLineEnd.Stagnation, -1);
                previous = moved;
                p = next;
                length += h;
                points.Add(p);
            }
        }

        /// <summary>たどる向きで入る電荷（正からたどる線は負の電荷、負からたどる線は正の電荷）に近づいたか。出発した電荷は除く。</summary>
        private static int Captured(IReadOnlyList<PointCharge> charges, int start, Vec3 p, int sign, FieldLineSettings s)
        {
            for (var j = 0; j < charges.Count; j++)
            {
                if (j == start || charges[j].Charge == 0) continue;
                if (System.Math.Sign(charges[j].Charge) == sign) continue;
                if (Vec3.Distance(p, charges[j].Position) < s.CaptureRadius) return j;
            }
            return -1;
        }

        private static double Nearest(IReadOnlyList<PointCharge> charges, Vec3 p)
        {
            var m = double.MaxValue;
            foreach (var c in charges) m = System.Math.Min(m, Vec3.Distance(p, c.Position));
            return m;
        }

        private static bool Direction(IReadOnlyList<PointCharge> charges, Vec3 p, int sign, FieldLineSettings s, out Vec3 dir)
        {
            dir = Vec3.Zero;
            if (!Electrostatics.TryField(charges, p, out var e)) return false;
            var len = e.Length;
            if (!(len >= s.StagnationField)) return false;
            dir = e * (sign / len);
            return true;
        }

        private static bool Step(IReadOnlyList<PointCharge> charges, Vec3 p, double h, int sign, FieldLineSettings s, out Vec3 next)
        {
            next = p;
            if (!Direction(charges, p, sign, s, out var k1)) return false;
            if (!Direction(charges, p + k1 * (h / 2), sign, s, out var k2)) return false;
            if (!Direction(charges, p + k2 * (h / 2), sign, s, out var k3)) return false;
            if (!Direction(charges, p + k3 * h, sign, s, out var k4)) return false;
            next = p + (k1 + 2 * k2 + 2 * k3 + k4) * (h / 6);
            return true;
        }
    }
}
