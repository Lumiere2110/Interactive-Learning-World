using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Math.Calculus;
using ILW.Plots;
using ILW.Sketches;

namespace ILW.Lessons.Math.Calculus
{
    /// <summary>「重積分と変数変換」。柱の和・積分の順序・極座標。設計：docs/S9_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class DoubleLesson : SketchLesson
    {
        public const string IdText = "math.calculus.double";
        /// <summary>円を分ける、扇形の数。</summary>
        public const int Sectors = 12;
        public static readonly (string name, Func<double, double, double> f, Func<double, double, double> exact)[] Solids =
        {
            ("x y", (x, y) => x * y, (a, b) => a * a * b * b / 4), ("x^2 + y^2", (x, y) => x * x + y * y, (a, b) => a * b * (a * a + b * b) / 3), ("4 − x − y", (x, y) => 4 - x - y, (a, b) => 4 * a * b - a * b * (a + b) / 2),
        };
        /// <summary>三角形で積分する関数：y で先に積分した値、x で先に積分した値、全体。</summary>
        public static readonly (string name, Func<double, double> byY, Func<double, double, double> byX, Func<double, double> total, Func<double, double> square)[] Layers =
        {
            ("1", x => x, (y, a) => a - y, a => a * a / 2, a => a * a), ("x y", x => x * x * x / 2, (y, a) => y * (a * a - y * y) / 2, a => a * a * a * a / 8, a => a * a * a * a / 4),
            ("e^(−x^2)", x => x * System.Math.Exp(-x * x), (y, a) => a - y < 1e-12 ? 0 : Quadrature.Simpson(x => System.Math.Exp(-x * x), y, a, 60), a => (1 - System.Math.Exp(-a * a)) / 2, a => a * Quadrature.Simpson(x => System.Math.Exp(-x * x), 0, a, 200)),
        };
        /// <summary>円板で積分する関数：正しい値と、r を忘れた値。</summary>
        public static readonly (string name, string polar, Func<double, double> total, Func<double, double> forgot)[] Discs =
        {
            ("1", "1", a => System.Math.PI * a * a, a => 2 * System.Math.PI * a), ("x^2 + y^2", "r^2", a => System.Math.PI * a * a * a * a / 2, a => 2 * System.Math.PI * a * a * a / 3),
            ("e^(−x^2 − y^2)", "e^(−r^2)", a => System.Math.PI * (1 - System.Math.Exp(-a * a)), a => 2 * System.Math.PI * Quadrature.Simpson(r => System.Math.Exp(-r * r), 0, a, 200)),
        };

        public DoubleLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3), LabField.Option("solid", "input", 3), LabField.Option("layer", "input", 3), LabField.Option("disc", "input", 3), new LabField("a", "input", 1, 4, x => Num.Plain(x / 2.0)), new LabField("b", "input", 1, 4, x => Num.Plain(x / 2.0)), new LabField("n", "input", 1, 12, x => x + " × " + x) { BigStep = 3 },
            LabField.Option("side", "input", 2), new LabField("t", "input", 1, 9, x => Num.Percent(x / 10.0, "0")) { BigStep = 3 }, new LabField("rings", "input", 1, 8, x => x + " 本") { BigStep = 2 }, new LabField("ring", "input", 1, 8, x => x + " 番目") { BigStep = 2 },
        }) { }

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode" || f == "a") return true;
            switch (v["mode"]) { case 0: return f == "solid" || f == "b" || f == "n"; case 1: return f == "layer" || f == "side" || f == "t"; default: return f == "disc" || f == "rings" || f == "ring"; }
        }

        protected override string CombinationProblem(IReadOnlyDictionary<string, int> v) => v["mode"] == 2 && v["ring"] > v["rings"] ? Text("problem.ring") : null;

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "solid", 1, "layer", 0, "disc", 1, "a", 4, "b", 4, "n", 2, "side", 0, "t", 5, "rings", 4, "ring", 3);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("pillars", Base), new LabPreset("many", With(Base, "n", 8)), new LabPreset("product", With(Base, "solid", 0, "a", 2, "n", 4)), new LabPreset("vertical", With(Base, "mode", 1)), new LabPreset("bell", With(Base, "mode", 1, "layer", 2, "a", 2)), new LabPreset("horizontal", With(Base, "mode", 1, "layer", 1, "side", 1)),
            new LabPreset("polar", With(Base, "mode", 2)), new LabPreset("area", With(Base, "mode", 2, "disc", 0, "a", 2)),
        };

        private static string N(double x) => Num.Sig(System.Math.Abs(x) < 1e-12 ? 0 : x, 6);

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new DoubleResult(v);
            var steps = new List<CalculationStep>();
            switch (r.Mode)
            {
                case 0:
                    steps.Add(Step("base", "h", N(r.A / r.Count), "k", N(r.B / r.Count), "s", N(r.A * r.B / r.Count / r.Count))); steps.Add(Step("pillars", "n", (r.Count * r.Count).ToString(), "x", N(r.Sum))); steps.Add(Step("iterated" + v["solid"], "a", N(r.A), "b", N(r.B), "x", N(r.Exact))); steps.Add(Step("error", "x", Num.Sig(r.Error, 3)));
                    break;
                case 1:
                    steps.Add(Step(r.ByY ? "rangey" : "rangex", "a", N(r.A))); steps.Add(Step(r.ByY ? "slicey" : "slicex", "t", N(r.At), "a", N(r.A), "x", N(r.Slice))); if (!r.ByY && r.LayerIndex == 2) steps.Add(Step("hard")); steps.Add(Step("total", "x", N(r.Total))); steps.Add(Step("square", "x", N(r.Square)));
                    break;
                default:
                    steps.Add(Step("cell", "r", N(r.Inner), "d", N(r.Dr), "x", N(r.CellArea))); steps.Add(Step("small", "x", N(r.CellSmall), "y", N(r.CellMiddle))); steps.Add(Step("polar", "f", Discs[r.DiscIndex].polar, "a", N(r.A), "x", N(r.DiscTotal))); steps.Add(Step("forgot", "x", N(r.DiscForgot)));
                    break;
            }
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (DoubleResult)result;
            return r.Mode == 0 ? Fill("result.pillars", "x", N(r.Sum), "y", N(r.Exact)) : r.Mode == 1 ? Fill("result.order", "x", N(r.Total)) : Fill("result.polar", "x", N(r.DiscTotal), "y", N(r.DiscForgot));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (DoubleResult)result;
            if (r.Mode == 0) { var ps = Enumerable.Range(1, 12).Select(n => ((double)n, r.SumOf(n))).ToArray(); return new[] { Plot("count", 1, 12, ps.Select(p => p.Item2).Concat(new[] { r.Exact, r.Exact * 0.98 }), new[] { new PlotSeries(Text("plot.count.sum"), ps), PlotSeries.Of(Text("plot.count.exact"), x => r.Exact, 1, 12, dashed: true) }, new PlotMarker(r.Count, r.Sum, Now)) }; }
            if (r.Mode == 1) { var ys = Enumerable.Range(0, 41).Select(i => r.SliceAt(r.A * i / 40)); return new[] { new PlotData(Text("plot.slice.title"), new PlotAxis(r.ByY ? "x" : "y", 0, r.A), PlotAxis.Covering(Text("plot.slice.y"), ys.Concat(new[] { 0.0 })), new[] { PlotSeries.Of(Text("plot.slice.line"), r.SliceAt, 0, r.A, count: 40) }, new[] { new PlotMarker(r.At, r.Slice, Now) }) }; }
            return new PlotData[0];
        }

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (DoubleResult)result;
            switch (r.Mode) { case 0: Pillars(s, r, answers); break; case 1: Triangle(s, r, answers); break; default: Disc(s, r, answers); break; }
        }

        private void Pillars(Sketch s, DoubleResult r, bool answers)
        {
            // 斜めから見た柱：奥の列から順に、正面の面だけを塗る
            var f = Solids[r.SolidIndex].f; double top = new[] { f(0, 0), f(r.A, 0), f(0, r.B), f(r.A, r.B) }.Max(), kx = 1.55, ky = 0.55, kz = 1.35 / System.Math.Max(top, 1e-9), left = -(kx * r.A + ky * r.B) / 2, bottom = -0.85; int n = r.Count; double h = r.A / n, k = r.B / n;
            (double, double) P(double x, double y, double z) => (left + kx * x + ky * y, bottom + 0.42 * y + kz * z * 0.95);
            void Floor(double x0, double y0, double x1, double y1) { var p = P(x0, y0, 0); var q = P(x1, y1, 0); s.Line(p.Item1, p.Item2, q.Item1, q.Item2, Tone.Faint, 0.015); }
            Floor(0, 0, r.A, 0); Floor(0, 0, 0, r.B); Floor(r.A, 0, r.A, r.B); Floor(0, r.B, r.A, r.B);
            for (var j = n - 1; j >= 0; j--) for (var i = 0; i < n; i++)
            {
                double z = f((i + 0.5) * h, (j + 0.5) * k); var (x0, y0) = P(i * h, (j + 0.5) * k, 0); var (x1, y1) = P((i + 1) * h, (j + 0.5) * k, z); var w = x1 - x0;
                var depth = 2 + (double)(n - 1 - j) / n; s.Fill((x0 + x1) / 2, (y0 + y1) / 2, w * 0.9, y1 - y0, j % 2 == 0 ? Tone.Blue : Tone.Cell, depth); s.Fill((x0 + x1) / 2, y1, w * 0.9, 0.022, Tone.Orange, depth + 0.5 / n);
            }
            var ox = P(r.A / 2, 0, 0); s.Text("x：0 〜 " + N(r.A), ox.Item1, bottom - 0.17, 0.16, Tone.Faint, 0, 2); var oy = P(r.A, r.B / 2, 0); s.Text("y：0 〜 " + N(r.B), System.Math.Min(oy.Item1 + 0.1, 1.75), oy.Item2 - 0.12, 0.16, Tone.Faint, -1, 1);
            s.Text("z = " + Solids[r.SolidIndex].name, 0, 1.84, 0.2, Tone.Orange, 0, 5); s.Text(Text("board.pillars") + "  " + (answers ? N(r.Sum) : "?"), 0, -1.4, 0.23, Tone.Sky, 0, 5); s.Text(Text("board.exact") + "  " + (answers ? N(r.Exact) : "?") + "　　" + Text("board.error") + "  " + (answers ? Num.Sig(r.Error, 3) : "?"), 0, -1.8, 0.18, Tone.Faint, 0, 5.2);
        }

        private void Triangle(Sketch s, DoubleResult r, bool answers)
        {
            var c = s.Chart(-2.2, -0.75, 2.35, 2.35, 0, r.A * 1.12, 0, r.A * 1.12); c.Axes("x", "y"); c.Ticks(new[] { r.A }, new[] { r.A }, x => Num.Plain(x));
            const int n = 56; for (var i = 0; i < n; i++) { double l = r.A * i / n, m = r.A * (i + 1) / n; s.Fill((c.X(l) + c.X(m)) / 2, (c.Y(0) + c.Y((l + m) / 2)) / 2, c.X(m) - c.X(l), c.Y((l + m) / 2) - c.Y(0), Tone.Cell, 0.3); }
            c.Points(new[] { (0.0, 0.0), (r.A, 0), (r.A, r.A), (0, 0) }, Tone.Orange, 0.035, "Region");
            var w = r.A * 0.035; double x0 = r.ByY ? r.At - w : r.At, x1 = r.ByY ? r.At + w : r.A, y0 = r.ByY ? 0 : r.At - w, y1 = r.ByY ? r.At : r.At + w; s.Fill((c.X(x0) + c.X(x1)) / 2, (c.Y(y0) + c.Y(y1)) / 2, c.X(x1) - c.X(x0), c.Y(y1) - c.Y(y0), Tone.Blue, 0.7, "Strip");
            s.Text("f = " + Layers[r.LayerIndex].name, 0, 1.84, 0.2, Tone.Orange, 0, 5);
            // 右：範囲の書き方
            s.Text(Text(r.ByY ? "board.firsty" : "board.firstx"), 1.45, 1.4, 0.19, Tone.Sky, 0, 2.5); s.Text(Text("board.inner"), 1.45, 1.03, 0.15, Tone.Faint, 0, 2.5); s.Text(!answers ? "?" : r.ByY ? "y：0 〜 x" : "x：y 〜 " + N(r.A), 1.45, 0.75, 0.21, Tone.Ink, 0, 2.5);
            s.Text(Text("board.outer"), 1.45, 0.4, 0.15, Tone.Faint, 0, 2.5); s.Text(!answers ? "?" : (r.ByY ? "x" : "y") + "：0 〜 " + N(r.A), 1.45, 0.12, 0.21, Tone.Ink, 0, 2.5); s.Text((r.ByY ? "x = " : "y = ") + N(r.At) + " " + Text("board.slice"), 1.45, -0.25, 0.15, Tone.Faint, 0, 2.5); s.Text(answers ? N(r.Slice) : "?", 1.45, -0.53, 0.21, Tone.Sky, 0, 2.5);
            s.Text(Text("board.total") + "  " + (answers ? N(r.Total) : "?"), 0, -1.35, 0.24, Tone.Green, 0, 5); s.Text(Text("board.square") + "  " + (answers ? N(r.Square) : "?"), 0, -1.78, 0.17, Tone.Red, 0, 5.2);
        }

        private void Disc(Sketch s, DoubleResult r, bool answers)
        {
            const double cx = -1.4, cy = 0.45, full = 1.12; var k = full / r.A; const double t0 = System.Math.PI / 6;
            for (var i = 1; i <= r.Rings; i++) s.Ring(cx, cy, full * i / r.Rings, i == r.Rings ? Tone.Orange : Tone.Faint);
            for (var i = 0; i < Sectors; i++) { var t = 2 * System.Math.PI * i / Sectors; s.Line(cx, cy, cx + full * System.Math.Cos(t), cy + full * System.Math.Sin(t), Tone.Faint, 0.012); }
            (double, double) P(double radius, double t) => (cx + k * radius * System.Math.Cos(t), cy + k * radius * System.Math.Sin(t));
            var arc = Enumerable.Range(0, 9).Select(i => t0 + r.DAngle * i / 8).ToArray(); s.Path(arc.Select(t => P(r.Inner, t)).Concat(arc.Reverse().Select(t => P(r.Inner + r.Dr, t))).Concat(new[] { P(r.Inner, t0) }), Tone.Mark, 0.04, name: "Cell");
            s.Text("f = " + Discs[r.DiscIndex].name + (r.DiscIndex == 0 ? "" : " = " + Discs[r.DiscIndex].polar), 0, 1.84, 0.19, Tone.Orange, 0, 5.2); s.Text(Text("board.radius") + " " + N(r.A), cx, -0.88, 0.16, Tone.Faint, 0, 2.4);
            // 右：黄色の一切れの面積
            s.Text(Text("board.cell"), 1.35, 1.42, 0.17, Tone.Mark, 0, 2.6); s.Text("r = " + N(r.Inner) + "、Δr = " + N(r.Dr) + "、Δθ = π/6", 1.35, 1.12, 0.14, Tone.Faint, 0, 2.6);
            void Row(int i, string name, string value, Tone t) { s.Text(name, 1.35, 0.78 - 0.56 * i, 0.15, Tone.Faint, 0, 2.6); s.Text(value, 1.35, 0.52 - 0.56 * i, 0.2, t, 0, 2.6); }
            Row(0, Text("board.true"), answers ? N(r.CellArea) : "?", Tone.Mark); Row(1, "r Δr Δθ", answers ? N(r.CellSmall) : "?", Tone.Sky); Row(2, "Δr Δθ", answers ? N(r.Dr * r.DAngle) : "?", Tone.Red);
            s.Text(Text("board.total") + "  " + (answers ? N(r.DiscTotal) : "?"), 0, -1.3, 0.24, Tone.Green, 0, 5); s.Text(Text("board.forgot") + "  " + (answers ? N(r.DiscForgot) : "?"), 0, -1.76, 0.18, Tone.Red, 0, 5);
        }

        protected override string Keys => @"problem.ring step.base:h,k,s step.pillars:n,x step.iterated0:a,b,x step.iterated1:a,b,x step.iterated2:a,b,x step.error:x step.rangey:a step.rangex:a step.slicey:t,a,x step.slicex:t,a,x step.hard step.total:x step.square:x step.cell:r,d,x step.small:x,y step.polar:f,a,x step.forgot:x
            result.pillars:x,y result.order:x result.polar:x,y plot.now.mark plot.count plot.count.sum plot.count.exact plot.slice.title plot.slice.y plot.slice.line board.pillars board.exact board.error board.firsty board.firstx board.inner board.outer board.slice board.total board.square board.radius board.cell board.true board.forgot
            choice.up choice.same choice.down fact.error:x fact.volume:x fact.total:x fact.slice:x fact.cell:x";

        private static DoubleResult R(object r) => (DoubleResult)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string T(double x) => Fill("fact.total", "x", N(x));
                return new[]
                {
                    new Change("finer", v => With(v, "n", v["n"] + 2), r => R(r).Error, x => Fill("fact.error", "x", Num.Sig(x, 3)), v => v["mode"] == 0 && v["n"] <= 10, Moves, (a, b) => Move(R(a).Error, R(b).Error)),
                    new Change("wide", "a", 2, r => R(r).Exact, x => Fill("fact.volume", "x", N(x)), v => v["mode"] == 0 && v["solid"] == 0 && v["a"] <= 2),
                    new Change("order", v => With(v, "side", 1 - v["side"]), r => R(r).Total, T, Mode(1), Moves, (a, b) => Move(R(a).Total, R(b).Total)),
                    new Change("slice", v => With(v, "t", v["t"] + 2), r => R(r).Slice, x => Fill("fact.slice", "x", N(x)), v => v["mode"] == 1 && v["t"] <= 7, Moves, (a, b) => Move(R(a).Slice, R(b).Slice)),
                    new Change("outer", v => With(v, "ring", v["ring"] == v["rings"] ? v["ring"] - 1 : v["ring"] + 1), r => R(r).CellArea, x => Fill("fact.cell", "x", N(x)), v => v["mode"] == 2 && v["rings"] > 1, Moves, (a, b) => Move(R(a).CellArea, R(b).CellArea)),
                    new Change("disc", "a", 2, r => R(r).DiscTotal, T, v => v["mode"] == 2 && v["disc"] == 0 && v["a"] <= 2),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("rectangle", "a,b", "third,single,product"), ("pillars", "a,n", "exact,area,corner"), ("triangle", "p,q,a", "swap,square,plain"), ("polar", "a", "forgot,quarter,power"), ("cell", "r,d,t", "half,main,angle"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            string P(double x) => Num.Plain(x);
            string F(double x) => Num.Sig(x, 5);
            switch (kind)
            {
                case "rectangle":
                {
                    int a = rng.Next(1, 7), b = rng.Next(1, 7); while (a == b) b = rng.Next(1, 7);
                    double all = a * b * (a * a + b * b);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.rectangle.prompt", "a", P(a), "b", P(b)), null, all / 3, F, new[] { ("third", all), ("single", (a * a * a + b * b * b) / 3.0), ("product", a * a * a * b * b * b / 9.0) }, new[] { "(" + a + "^3 × " + b + " + " + a + " × " + b + "^3) / 3 = " + F(all / 3) });
                }
                case "pillars":
                {
                    int n = rng.Next(2, 4), h = rng.Next(1, 4), a = n * h; Func<double, double, double> f = (x, y) => x * x + y * y; double right = DoubleIntegral.Pillars(f, a, a, n), corner = 0; for (var i = 0; i < n; i++) for (var j = 0; j < n; j++) corner += f(i * h, j * h) * h * h;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.pillars.prompt", "a", P(a), "n", P(n)), null, right, F, new[] { ("exact", 2 * System.Math.Pow(a, 4) / 3), ("area", h == 1 ? right * n * n : right / (h * h)), ("corner", corner) }, new[] { Text("exercise.pillars.hint1"), h * h + " × " + F(right / (h * h)) + " = " + F(right) });
                }
                case "triangle":
                {
                    int p = rng.Next(1, 7), q = rng.Next(1, 7), a = rng.Next(1, 5); while (p == q) q = rng.Next(1, 7);
                    double c = a * a * a / 6.0; return ValueQuestion(kind, seed, rng, Fill("exercise.triangle.prompt", "p", p == 1 ? "" : P(p), "q", q == 1 ? "" : P(q), "a", P(a)), null, (2 * p + q) * c, F, new[] { ("swap", (p + 2 * q) * c), ("square", 3 * (p + q) * c), ("plain", (p + q) * c) }, new[] { P(p + q / 2.0) + " x^2 → " + P(p + q / 2.0) + " × " + a + "^3 / 3 = " + F((2 * p + q) * c) });
                }
                case "polar":
                {
                    int a = rng.Next(1, 7); double a3 = a * a * a, a4 = a3 * a;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.polar.prompt", "a", P(a)), null, a4 / 2, x => F(x) + "π", new[] { ("forgot", 2 * a3 / 3), ("quarter", a4 / 4), ("power", 2 * a4) }, new[] { "r^2 × r = r^3", "2π × " + a + "^4 / 4 = " + F(a4 / 2) + "π" });
                }
                default:
                {
                    int r = rng.Next(2, 10), t = Pick(rng, 30, 45, 60, 90); double d = Pick(rng, 1, 2, 4, 5) / 10.0, w = t * System.Math.PI / 180, right = d * d * w / 2;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.cell.prompt", "r", P(r), "d", P(d), "t", P(t)), null, right, x => Num.Sig(x, 4), new[] { ("half", 2 * right), ("main", r * d * w), ("angle", d * d / 2) }, new[] { "((r + Δr)^2 − r^2) Δθ / 2 − r Δr Δθ = (Δr)^2 Δθ / 2", P(d) + "^2 × " + Num.Sig(w, 5) + " / 2 = " + Num.Sig(right, 4) });
                }
            }
        }
    }

    /// <summary>「重積分と変数変換」の計算結果。</summary>
    public sealed class DoubleResult
    {
        public DoubleResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"]; A = v["a"] / 2.0; B = v["b"] / 2.0; Count = v["n"]; SolidIndex = v["solid"]; Sum = SumOf(Count); Exact = DoubleLesson.Solids[SolidIndex].exact(A, B);
            LayerIndex = v["layer"]; ByY = v["side"] == 0; At = A * v["t"] / 10; Slice = SliceAt(At); Total = DoubleLesson.Layers[LayerIndex].total(A); Square = DoubleLesson.Layers[LayerIndex].square(A);
            DiscIndex = v["disc"]; Rings = v["rings"]; Dr = A / Rings; Inner = Dr * (v["ring"] - 1); DiscTotal = DoubleLesson.Discs[DiscIndex].total(A); DiscForgot = DoubleLesson.Discs[DiscIndex].forgot(A);
        }

        public int Mode { get; }
        public double A { get; }
        public double B { get; }
        public int Count { get; }
        public int SolidIndex { get; }
        public double Sum { get; }
        public double SumOf(int n) => DoubleIntegral.Pillars(DoubleLesson.Solids[SolidIndex].f, A, B, n);
        public double Exact { get; }
        public double Error { get { var e = System.Math.Abs(Sum - Exact); return e < 1e-12 ? 0 : e; } }

        public int LayerIndex { get; }
        /// <summary>true＝先に y で積分（縦の帯）、false＝先に x で積分（横の帯）。</summary>
        public bool ByY { get; }
        public double At { get; }
        public double Slice { get; }
        public double SliceAt(double t) => ByY ? DoubleLesson.Layers[LayerIndex].byY(t) : DoubleLesson.Layers[LayerIndex].byX(t, A);
        public double Total { get; }
        /// <summary>範囲を直し忘れて、正方形の全部で積分した値。</summary>
        public double Square { get; }

        public int DiscIndex { get; }
        public int Rings { get; }
        public double Dr { get; }
        /// <summary>一切れの、内側の半径。</summary>
        public double Inner { get; }
        public double DAngle => 2 * System.Math.PI / DoubleLesson.Sectors;
        public double CellArea => DoubleIntegral.Sector(Inner, Dr, DAngle);
        public double CellSmall => Inner * Dr * DAngle;
        public double CellMiddle => (Inner + Dr / 2) * Dr * DAngle;
        public double DiscTotal { get; }
        public double DiscForgot { get; }
    }
}
