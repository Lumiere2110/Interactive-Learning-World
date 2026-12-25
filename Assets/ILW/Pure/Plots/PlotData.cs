using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ILW.Plots
{
    /// <summary>グラフの 1 本の軸（ふつうの目盛り・対数の目盛り）。値を 0〜1 の位置にする計算と、きりのよい目盛りを持つ。</summary>
    public sealed class PlotAxis
    {
        public PlotAxis(string label, double min, double max, bool log = false)
        {
            Label = label ?? throw new ArgumentNullException(nameof(label));
            if (!Finite(min) || !Finite(max) || !(max > min)) throw new ArgumentOutOfRangeException(nameof(max), max, "軸の範囲は、有限で 最小 < 最大。");
            if (log && !(min > 0)) throw new ArgumentOutOfRangeException(nameof(min), min, "対数の軸の最小は 0 より大きい。");
            Min = min; Max = max; Log = log;
        }

        public string Label { get; }
        public double Min { get; }
        public double Max { get; }
        /// <summary>対数の目盛り（1 目盛りで 10 倍）か。</summary>
        public bool Log { get; }

        private static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        /// <summary>値の位置（最小で 0、最大で 1。範囲の外は 0 未満・1 より大きい）。対数の軸の 0 以下と、有限でない値は NaN。</summary>
        public double Position(double value)
        {
            if (!Finite(value) || (Log && value <= 0)) return double.NaN;
            return Log ? System.Math.Log10(value / Min) / System.Math.Log10(Max / Min) : (value - Min) / (Max - Min);
        }

        /// <summary>範囲を含むきりのよい軸を作る。値が全部同じでも幅を持たせる。zero なら 0 を必ず含める。</summary>
        public static PlotAxis Covering(string label, IEnumerable<double> values, bool log = false, bool zero = true)
        {
            var v = values.Where(x => Finite(x) && (!log || x > 0)).ToList();
            if (v.Count == 0) return log ? new PlotAxis(label, 1, 10, true) : new PlotAxis(label, 0, 1);
            double lo = v.Min(), hi = v.Max();
            if (log)
            {
                var a = System.Math.Floor(System.Math.Log10(lo) + 1e-9);
                var b = System.Math.Ceiling(System.Math.Log10(hi) - 1e-9);
                if (b <= a) b = a + 1;
                return new PlotAxis(label, System.Math.Pow(10, a), System.Math.Pow(10, b), true);
            }
            if (zero) { lo = System.Math.Min(lo, 0); hi = System.Math.Max(hi, 0); }
            if (hi - lo <= System.Math.Max(System.Math.Abs(hi), System.Math.Abs(lo)) * 1e-9)
            {
                var pad = hi == 0 ? 1 : System.Math.Abs(hi) * 0.5;
                hi += pad;
                if (lo != 0 || !zero) lo -= pad;
            }
            var step = Step(hi - lo);
            return new PlotAxis(label, System.Math.Floor(lo / step + 1e-9) * step, System.Math.Ceiling(hi / step - 1e-9) * step);
        }

        /// <summary>目盛りの間隔（1・2・5 × 10 の累乗。だいたい 4〜5 個になる）。</summary>
        public static double Step(double span)
        {
            var raw = span / 4;
            var p = System.Math.Pow(10, System.Math.Floor(System.Math.Log10(raw)));
            var m = raw / p;
            return (m < 1.5 ? 1 : m < 3.5 ? 2 : m < 7.5 ? 5 : 10) * p;
        }

        /// <summary>目盛りの値。対数の軸は 10 の累乗（多いときは間を抜く）。</summary>
        public IReadOnlyList<double> Ticks()
        {
            var list = new List<double>();
            if (Log)
            {
                int a = (int)System.Math.Ceiling(System.Math.Log10(Min) - 1e-9), b = (int)System.Math.Floor(System.Math.Log10(Max) + 1e-9);
                var skip = System.Math.Max(1, (int)System.Math.Ceiling((b - a) / 5.0));
                for (var e = a; e <= b; e += skip) list.Add(System.Math.Pow(10, e));
                return list;
            }
            var step = Step(Max - Min);
            var first = (long)System.Math.Ceiling(Min / step - 1e-6);
            var last = (long)System.Math.Floor(Max / step + 1e-6);
            for (var i = first; i <= last; i++) list.Add(i * step);
            return list;
        }

        /// <summary>目盛りの文字（0.001 より小さい・10 万以上は指数）。</summary>
        public static string TickText(double v)
        {
            if (v == 0) return "0";
            var a = System.Math.Abs(v);
            if (a >= 0.001 * (1 - 1e-9) && a < 1e5) return v.ToString("0.####", CultureInfo.InvariantCulture);
            var e = (int)System.Math.Floor(System.Math.Log10(a) + 1e-9);
            var m = (v / System.Math.Pow(10, e)).ToString("0.##", CultureInfo.InvariantCulture);
            return (m == "1" ? "" : m == "-1" ? "-" : m + "×") + "10^" + e.ToString(CultureInfo.InvariantCulture);
        }
    }

    /// <summary>グラフの 1 本の線。NaN の点で線が切れる（不連続な所）。</summary>
    public sealed class PlotSeries
    {
        public PlotSeries(string name, IEnumerable<(double x, double y)> points, bool dashed = false)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Points = (points ?? throw new ArgumentNullException(nameof(points))).ToList().AsReadOnly();
            Dashed = dashed;
        }

        public string Name { get; }
        public IReadOnlyList<(double x, double y)> Points { get; }
        /// <summary>破線（目安の線・比べる線）。</summary>
        public bool Dashed { get; }

        /// <summary>関数から作る（対数の軸では、位置が等間隔になるように取る）。</summary>
        public static PlotSeries Of(string name, Func<double, double> f, double min, double max, bool logX = false, int count = 120, bool dashed = false)
        {
            if (count < 2) throw new ArgumentOutOfRangeException(nameof(count));
            return new PlotSeries(name, Enumerable.Range(0, count).Select(i =>
            {
                var t = i / (count - 1.0);
                var x = i == count - 1 ? max : logX ? min * System.Math.Pow(max / min, t) : min + (max - min) * t;
                return (x, f(x));
            }), dashed);
        }
    }

    /// <summary>グラフの中の印（今の値など）。</summary>
    public sealed class PlotMarker
    {
        public PlotMarker(double x, double y, string label, int series = 0) { X = x; Y = y; Label = label ?? ""; Series = series; }
        public double X { get; }
        public double Y { get; }
        public string Label { get; }
        /// <summary>何番目の線の印か（色を合わせる）。</summary>
        public int Series { get; }
    }

    /// <summary>1 枚のグラフ（縦の軸は 1 本だけ。単位の違う量は別のグラフにする）。表示側はこれを写すだけ。</summary>
    public sealed class PlotData
    {
        /// <summary>1 枚に入れる線の上限（色を見分けられる数）。</summary>
        public const int MaxSeries = 3;

        public PlotData(string title, PlotAxis x, PlotAxis y, IEnumerable<PlotSeries> series, IEnumerable<PlotMarker> markers = null)
        {
            Title = title ?? throw new ArgumentNullException(nameof(title));
            X = x ?? throw new ArgumentNullException(nameof(x));
            Y = y ?? throw new ArgumentNullException(nameof(y));
            Series = (series ?? throw new ArgumentNullException(nameof(series))).ToList().AsReadOnly();
            if (Series.Count == 0 || Series.Count > MaxSeries) throw new ArgumentException("線は 1〜" + MaxSeries + " 本。", nameof(series));
            Markers = (markers ?? new PlotMarker[0]).ToList().AsReadOnly();
            if (Markers.Any(m => m.Series < 0 || m.Series >= Series.Count)) throw new ArgumentException("印の線の番号が範囲の外。", nameof(markers));
        }

        public string Title { get; }
        public PlotAxis X { get; }
        public PlotAxis Y { get; }
        public IReadOnlyList<PlotSeries> Series { get; }
        public IReadOnlyList<PlotMarker> Markers { get; }

        /// <summary>
        /// 線を、枠の中（0〜1 × 0〜1）の線分にする。枠からはみ出す所は枠で切り、描けない点（NaN・対数の 0 以下）では切れる。
        /// </summary>
        public IReadOnlyList<(double x0, double y0, double x1, double y1)> Segments(PlotSeries s)
        {
            var list = new List<(double, double, double, double)>();
            for (var i = 0; i + 1 < s.Points.Count; i++)
            {
                double ax = X.Position(s.Points[i].x), ay = Y.Position(s.Points[i].y), bx = X.Position(s.Points[i + 1].x), by = Y.Position(s.Points[i + 1].y);
                if (double.IsNaN(ax + ay + bx + by)) continue;
                if (Clip(ref ax, ref ay, ref bx, ref by)) list.Add((ax, ay, bx, by));
            }
            return list;
        }

        /// <summary>印が枠の中に入るか。</summary>
        public bool Visible(PlotMarker m)
        {
            double x = X.Position(m.X), y = Y.Position(m.Y);
            return x >= -1e-9 && x <= 1 + 1e-9 && y >= -1e-9 && y <= 1 + 1e-9;
        }

        // リャン＝バースキーの線分の切り取り
        private static bool Clip(ref double ax, ref double ay, ref double bx, ref double by)
        {
            double t0 = 0, t1 = 1, dx = bx - ax, dy = by - ay;
            foreach (var (p, q) in new[] { (-dx, ax), (dx, 1 - ax), (-dy, ay), (dy, 1 - ay) })
            {
                if (p == 0) { if (q < -1e-12) return false; continue; }
                var r = q / p;
                if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; }
                else { if (r < t0) return false; if (r < t1) t1 = r; }
            }
            double x0 = ax, y0 = ay;
            ax = x0 + t0 * dx; ay = y0 + t0 * dy; bx = x0 + t1 * dx; by = y0 + t1 * dy;
            return true;
        }
    }
}
