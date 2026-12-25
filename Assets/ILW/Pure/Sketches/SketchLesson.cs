using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Plots;

namespace ILW.Sketches
{
    /// <summary>図を純C#で決める教材。</summary>
    public interface ISketchLesson
    {
        /// <summary>計算結果の図。answers が偽の間（予測を考えている間）は、答えになる値を「?」にする。</summary>
        void Draw(Sketch s, object result, bool answers);
    }

    /// <summary>黒板の図も教材の側で決める「実験の教材」。画面は共通の SketchView が描く。</summary>
    public abstract class SketchLesson : LabLesson, ISketchLesson
    {
        protected SketchLesson(string id, IReadOnlyList<LabField> fields) : base(id, fields) { }
        public abstract void Draw(Sketch s, object result, bool answers);

        /// <summary>使う文章の名前（空白で区切る）。「step.名前:値」は見出しと文、「plot.名前」は題・横軸・縦軸をまとめて表す。</summary>
        protected abstract string Keys { get; }

        protected sealed override IEnumerable<string> TextKeys => Keys.Split(new[] { ' ', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries).SelectMany(Expand);

        private static IEnumerable<string> Expand(string key)
        {
            if (key.StartsWith("step.", StringComparison.Ordinal))
            {
                var i = key.IndexOf(':');
                return new[] { (i < 0 ? key : key.Substring(0, i)) + ".title", i < 0 ? key + ".text" : key.Substring(0, i) + ".text" + key.Substring(i) };
            }
            if (key.StartsWith("plot.", StringComparison.Ordinal) && key.IndexOf('.', 5) < 0) return new[] { key + ".title", key + ".x", key + ".y" };
            return new[] { key };
        }

        protected CalculationStep Step(string key, params string[] nameValues) => new CalculationStep(Text("step." + key + ".title"), Fill("step." + key + ".text", nameValues));

        /// <summary>グラフ 1 つ。ys は縦軸に入れる値。</summary>
        protected PlotData Plot(string key, double x0, double x1, IEnumerable<double> ys, IEnumerable<PlotSeries> series, params PlotMarker[] markers) =>
            new PlotData(Text("plot." + key + ".title"), new PlotAxis(Text("plot." + key + ".x"), x0, x1), PlotAxis.Covering(Text("plot." + key + ".y"), ys), series, markers);

        protected string Now => Text("plot.now.mark");
        protected static readonly string[] Moves = { "up", "same", "down" };
        protected static string Move(double a, double b, double tolerance = 1e-9) => System.Math.Abs(a - b) <= tolerance * System.Math.Max(System.Math.Abs(a), System.Math.Abs(b)) ? "same" : b > a ? "up" : "down";
        protected static Func<IReadOnlyDictionary<string, int>, bool> Mode(params int[] modes) => v => modes.Contains(v["mode"]);
    }

    /// <summary>数の書き方（単位の接頭語を使わない教材用）。負の記号は全角のマイナス。</summary>
    public static class Num
    {
        public static string Plain(double x, string format = "0.###") { var s = x.ToString(format, CultureInfo.InvariantCulture); return s.StartsWith("-", StringComparison.Ordinal) ? s.Trim('-', '0', '.') == "" ? s.Substring(1) : "−" + s.Substring(1) : s; }
        public static string Percent(double x, string format = "0.0") => Plain(x * 100, format) + "%";

        /// <summary>有効数字 digits 桁。とても大きい・小さい値は「1.23×10^−7」の形。</summary>
        public static string Sig(double x, int digits = 5)
        {
            if (x == 0) return "0";
            var e = (int)System.Math.Floor(System.Math.Log10(System.Math.Abs(x)));
            if (e >= -4 && e < 7) return Plain(System.Math.Round(x, System.Math.Min(15, System.Math.Max(0, digits - 1 - e))), "0." + new string('#', System.Math.Max(0, digits - 1 - e)));
            var m = System.Math.Round(x / System.Math.Pow(10, e), digits - 1);
            if (System.Math.Abs(m) >= 10) { m /= 10; e++; }
            return Plain(m, "0." + new string('#', digits - 1)) + "×10^" + Plain(e, "0");
        }

        /// <summary>桁の区切りを入れた整数。</summary>
        public static string Whole(double x) => Plain(x, "#,0");
    }
}
