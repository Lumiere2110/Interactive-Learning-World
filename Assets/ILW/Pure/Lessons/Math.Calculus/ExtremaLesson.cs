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
    /// <summary>「関数の増減・極値と最適化」。増減表・閉区間の最大と最小・箱と囲い・ニュートン法。設計：docs/S9_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class ExtremaLesson : SketchLesson
    {
        public const string IdText = "math.calculus.extrema";
        public static readonly (string name, Func<double, double> f, Func<double, double> d)[] Equations =
        {
            ("x^2 − 2 = 0", x => x * x - 2, x => 2 * x), ("x^3 − 2x − 5 = 0", x => x * x * x - 2 * x - 5, x => 3 * x * x - 2), ("x^3 − 2x + 2 = 0", x => x * x * x - 2 * x + 2, x => 3 * x * x - 2),
        };

        public ExtremaLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3), Int("a", "cubic", -3, 3), Int("b", "cubic", -3, 3), Int("c", "cubic", -3, 3), Int("d", "cubic", -3, 3), Int("lo", "range", -4, 0), Int("hi", "range", 1, 4),
            LabField.Option("shape", "input", 2), new LabField("size", "input", 4, 30, x => x + " cm") { BigStep = 6 }, new LabField("cut", "input", 0, 100, x => x + "%") { BigStep = 10 },
            LabField.Option("eq", "input", 3), new LabField("start", "input", -30, 30, x => Num.Plain(x / 10.0)) { BigStep = 10 }, new LabField("n", "input", 0, 8, x => x + " 回"),
        }) { }

        private static LabField Int(string id, string group, int min, int max) => new LabField(id, group, min, max, x => Num.Plain(x)) { BigStep = 2 };

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            switch (v["mode"]) { case 0: return f.Length == 1 && f != "n" || f == "lo" || f == "hi"; case 1: return f == "shape" || f == "size" || f == "cut"; default: return f == "eq" || f == "start" || f == "n"; }
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "a", 1, "b", -3, "c", 0, "d", 1, "lo", -1, "hi", 4, "shape", 0, "size", 12, "cut", 33, "eq", 1, "start", 20, "n", 3);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("two", Base), new LabPreset("flat", With(Base, "b", 0, "d", 0, "lo", -2, "hi", 2)), new LabPreset("ends", With(Base, "b", 0, "c", -3, "d", 0, "lo", -2, "hi", 3)), new LabPreset("box", With(Base, "mode", 1)), new LabPreset("fence", With(Base, "mode", 1, "shape", 1, "size", 20, "cut", 30)),
            new LabPreset("newton", With(Base, "mode", 2)), new LabPreset("root", With(Base, "mode", 2, "eq", 0, "start", 10, "n", 4)), new LabPreset("swing", With(Base, "mode", 2, "eq", 2, "start", 0, "n", 6)),
        };

        protected override string CombinationProblem(IReadOnlyDictionary<string, int> v) => v["mode"] == 0 && v["a"] == 0 && v["b"] == 0 && v["c"] == 0 ? Text("problem.constant") : null;

        private static string N(double x) => Num.Sig(x, 6);

        /// <summary>式の文字（0 の項は書かない）。</summary>
        public static string Formula(int a, int b, int c, int d)
        {
            var s = "";
            foreach (var (k, x) in new[] { (a, "x^3"), (b, "x^2"), (c, "x"), (d, "") })
            {
                if (k == 0) continue;
                var size = System.Math.Abs(k) == 1 && x != "" ? "" : System.Math.Abs(k).ToString();
                s += (s == "" ? k < 0 ? "−" : "" : k < 0 ? " − " : " + ") + size + x;
            }
            return s == "" ? "0" : s;
        }

        private string Kind(int k) => Text(k > 0 ? "word.max" : k < 0 ? "word.min" : "word.none");

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new ExtremaResult(v);
            var steps = new List<CalculationStep>();
            switch (r.Mode)
            {
                case 0:
                    var f = r.Curve;
                    steps.Add(Step("derivative", "x", Formula(0, 3 * v["a"], 2 * v["b"], v["c"])));
                    steps.Add(f.Stationary.Count == 0 ? Step("never") : Step("stationary", "x", string.Join("、", f.Stationary.Select(N))));
                    foreach (var x in f.Stationary) steps.Add(new CalculationStep("x = " + N(x), Fill("fact.kind", "k", Kind(f.Kind(x)), "y", N(f.F(x)))));
                    if (f.Inflection.HasValue) steps.Add(Step("inflection", "x", N(f.Inflection.Value)));
                    steps.Add(Step("compare", "x", string.Join("、", f.Candidates(r.Low, r.High).Select(x => "f(" + N(x) + ") = " + N(f.F(x))))));
                    break;
                case 1:
                    steps.Add(Step(r.Box ? "box" : "fence", "x", N(r.X), "l", N(r.Size), "y", N(r.Value))); steps.Add(Step(r.Box ? "bestbox" : "bestfence", "x", N(r.BestX), "y", N(r.Best))); steps.Add(Step("domain", "x", N(r.LimitX)));
                    break;
                default:
                    steps.Add(Step("rule"));
                    for (var i = 1; i < r.Iterates.Count; i++) steps.Add(new CalculationStep(i + " 回目", N(r.Iterates[i])));
                    steps.Add(Step(r.Stopped ? "stopped" : r.Settled ? "settled" : r.Swings ? "swings" : "notyet"));
                    break;
            }
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (ExtremaResult)result;
            switch (r.Mode)
            {
                case 0: return Fill("result.range", "n", r.Curve.Extrema.Count.ToString(), "max", N(r.Max), "min", N(r.Min));
                case 1: return Fill(r.Box ? "result.box" : "result.fence", "y", N(r.Value), "p", Num.Percent(r.Value / r.Best));
                default: return Fill(r.Stopped ? "result.stopped" : r.Settled ? "result.settled" : r.Swings ? "result.swings" : "result.notyet", "x", N(r.Last));
            }
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (ExtremaResult)result;
            if (r.Mode == 0) return new[] { new PlotData(Text("plot.slope.title"), new PlotAxis(Text("plot.slope.x"), r.Low, r.High), PlotAxis.Covering(Text("plot.slope.y"), Enumerable.Range(0, 41).Select(i => r.Curve.D(r.Low + (r.High - r.Low) * i / 40.0)).Concat(new[] { 0.0 })), new[] { PlotSeries.Of("f'(x)", r.Curve.D, r.Low, r.High), PlotSeries.Of("0", x => 0, r.Low, r.High, dashed: true) }) };
            if (r.Mode == 1) return new[] { Plot("value", 0, r.LimitX, new[] { 0, r.Best * 1.05 }, new[] { PlotSeries.Of(Text(r.Box ? "plot.value.box" : "plot.value.fence"), r.ValueAt, 0, r.LimitX) }, new PlotMarker(r.X, r.Value, Now)) };
            return new PlotData[0];
        }

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (ExtremaResult)result;
            switch (r.Mode) { case 0: Curve(s, r, answers); break; case 1: Best(s, r, answers); break; default: Tangents(s, r, answers); break; }
        }

        private void Curve(Sketch s, ExtremaResult r, bool answers)
        {
            var f = r.Curve; var (lo, hi) = DerivativeLesson.Range(f.F, r.Low, r.High, 0.18);
            var c = s.Chart(-2.3, -0.65, 4.7, 2.2, r.Low, r.High, lo, hi); c.Axes(); c.Ticks(new double[] { r.Low, r.High }, new[] { lo, hi }, x => Num.Sig(x, 3)); c.Curve(f.F, Tone.Orange, 0.035);
            s.Text("f(x) = " + r.Name, 0, 1.82, 0.2, Tone.Orange, 0, 5);
            if (answers)
            {
                foreach (var x in f.Stationary) { var w = (r.High - r.Low) * 0.09; c.Line(x - w, f.F(x), x + w, f.F(x), Tone.Green); c.Dot(x, f.F(x), f.Kind(x) == 0 ? Tone.Faint : Tone.Green); }
                if (f.Inflection.HasValue) c.Hole(f.Inflection.Value, f.F(f.Inflection.Value), Tone.Sky);
                c.Dot(r.MaxAt, r.Max, Tone.Red, Text("board.max"), r.MaxAt > (r.Low + r.High) / 2.0 ? 1 : -1, 0.04, "Max"); c.Dot(r.MinAt, r.Min, Tone.Sky, Text("board.min"), r.MinAt > (r.Low + r.High) / 2.0 ? 1 : -1, -0.13, "Min");
            }
            // 増減表：水平な所で区切り、間の符号を書く
            var cuts = f.Stationary.ToArray(); var n = 2 * cuts.Length + 1; double width = 4.0 / n, left = -1.55;
            s.Cell("x", -2.1, -1.1, 1.05, 0.3, Tone.Blue, 0.16); s.Cell("f'(x)", -2.1, -1.4, 1.05, 0.3, Tone.Blue, 0.16); s.Cell("f(x)", -2.1, -1.7, 1.05, 0.3, Tone.Blue, 0.16);
            for (var i = 0; i < n; i++)
            {
                double x = left + width * (i + 0.5); var at = i % 2 == 1;
                double probe = at ? cuts[i / 2] : cuts.Length == 0 ? 0 : i == 0 ? cuts[0] - 1 : i == n - 1 ? cuts[cuts.Length - 1] + 1 : (cuts[i / 2 - 1] + cuts[i / 2]) / 2;
                var up = f.D(probe) > 0;
                s.Cell(at && answers ? Num.Sig(probe, 4) : at ? "?" : "…", x, -1.1, width, 0.3, Tone.Cell, 0.15); s.Cell(!answers ? "?" : at ? "0" : up ? "＋" : "−", x, -1.4, width, 0.3, Tone.Cell, 0.16, Tone.Ink); s.Cell(!answers ? "?" : at ? Num.Sig(f.F(probe), 4) : up ? "↗" : "↘", x, -1.7, width, 0.3, Tone.Cell, 0.16, at ? f.Kind(probe) == 0 ? Tone.Faint : Tone.Green : Tone.Ink);
            }
        }

        private void Best(Sketch s, ExtremaResult r, bool answers)
        {
            // 左：形、右：値のグラフ
            const double cx = -1.45, cy = 0.45, side = 2.0;
            if (r.Box)
            {
                var k = side / r.Size; var x = r.X * k;
                s.Frame(cx, cy, side, side, Tone.Ink); s.Box(cx, cy, side - 2 * x, side - 2 * x, Tone.Blue);
                foreach (var (i, j) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) }) s.Box(cx + i * (side - x) / 2, cy + j * (side - x) / 2, x, x, Tone.Red);
                s.Text(Text("board.cut") + " " + N(r.X) + " cm", cx, -0.8, 0.18, Tone.Red, 0, 2.4); s.Text(Text("board.sheet") + " " + r.Size + " cm", cx, 1.68, 0.17, Tone.Ink, 0, 2.4);
            }
            else
            {
                double k = 2 * side / r.Size, w = System.Math.Max(0.02, (r.Size / 2.0 - r.X) * k), h = System.Math.Max(0.02, r.X * k);
                s.Box(cx, cy, w, h, Tone.Blue); s.Frame(cx, cy, w + 0.05, h + 0.05, Tone.Orange); s.Text(Text("board.sides") + " " + N(r.X) + " × " + N(r.Size / 2.0 - r.X) + " cm", cx, -0.8, 0.18, Tone.Orange, 0, 2.5); s.Text(Text("board.around") + " " + r.Size + " cm", cx, 1.72, 0.17, Tone.Ink, 0, 2.5);
            }
            var c = s.Chart(0.35, -0.55, 2.1, 1.95, 0, r.LimitX, 0, r.Best * 1.12); c.Axes(Text("board.x")); c.Ticks(new[] { 0, r.LimitX }, new[] { 0.0 }, N);
            if (answers) { c.Curve(r.ValueAt, Tone.Orange); c.Line(r.BestX, 0, r.BestX, r.Best, Tone.Green); c.Dot(r.BestX, r.Best, Tone.Green); c.Dot(r.X, r.Value, Tone.Mark); } else s.Text("?", 1.4, 0.4, 0.5, Tone.Orange);
            s.Text(Text(r.Box ? "board.volume" : "board.area") + " " + (answers ? N(r.Value) : "?") + (r.Box ? " cm^3" : " cm^2"), 0, -1.25, 0.24, Tone.Sky, 0, 5); s.Text(Text("board.best") + " x = " + (answers ? N(r.BestX) : "?") + " cm", 0, -1.68, 0.2, Tone.Green, 0, 5);
        }

        private void Tangents(Sketch s, ExtremaResult r, bool answers)
        {
            var e = r.Equation; var shown = answers ? r.Iterates.Count : 1;
            // 近くだけを写す（遠くへ飛んだ点は、数の表で見る）
            const double x0 = -3.2, x1 = 3.2; const double y0 = -9, y1 = 9;
            var c = s.Chart(-2.35, -1.45, 3.2, 3.05, x0, x1, y0, y1); c.Axes(); c.Ticks(new[] { -3.0, 0, 3 }, new double[0], x => Num.Plain(x)); c.Curve(e.f, Tone.Orange, 0.035);
            for (var i = 0; i + 1 < shown; i++) { double x = r.Iterates[i], y = e.f(x), z = r.Iterates[i + 1]; if (System.Math.Abs(x) > 1e4) break; c.Line(x, 0, x, y, Tone.Faint, 0.015); c.Points(Enumerable.Range(0, 41).Select(k => (x + (z - x) * k / 40.0, y * (1 - k / 40.0))), i == shown - 2 ? Tone.Green : Tone.Sky, 0.022); }
            c.Dot(r.Iterates[0], 0, Tone.Mark); if (answers) c.Dot(r.Last, 0, Tone.Green);
            s.Text(e.name, -0.75, 1.82, 0.2, Tone.Orange, 0, 3.2);
            s.Text("n", 1.2, 1.7, 0.16, Tone.Faint); s.Text("x", 2.0, 1.7, 0.16, Tone.Faint);
            for (var i = 0; i <= r.Count; i++) { s.Cell(i.ToString(), 1.2, 1.4 - 0.31 * i, 0.35, 0.3, Tone.Cell, 0.15); s.Cell(i < shown ? N(r.Iterates[i]) : i < r.Iterates.Count ? "?" : "−", 2.02, 1.4 - 0.31 * i, 1.25, 0.3, i == r.Count ? Tone.Blue : Tone.Cell, 0.16); }
            s.Text(answers ? ResultText(r).Split('\n')[0] : "?", 0, -1.83, 0.19, answers && !r.Settled ? Tone.Red : Tone.Green, 0, 5.2);
        }

        protected override string Keys => @"problem.constant word.max word.min word.none step.derivative:x step.never step.stationary:x fact.kind:k,y step.inflection:x step.compare:x step.box:x,l,y step.fence:x,l,y step.bestbox:x,y step.bestfence:x,y step.domain:x step.rule step.stopped step.settled step.swings step.notyet
            result.range:n,max,min result.box:y,p result.fence:y,p result.stopped:x result.settled:x result.swings:x result.notyet:x plot.now.mark plot.slope plot.value plot.value.box plot.value.fence
            board.max board.min board.cut board.sheet board.sides board.around board.x board.volume board.area board.best choice.up choice.same choice.down choice.none choice.one choice.two choice.settles choice.wanders fact.extrema:n fact.max:x fact.area:x fact.last:x";

        private static ExtremaResult R(object r) => (ExtremaResult)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string E(double x) => Fill("fact.extrema", "n", Num.Plain(x));
                string M(double x) => Fill("fact.max", "x", N(x));
                string A(double x) => Fill("fact.area", "x", N(x));
                return new[]
                {
                    new Change("tilt", v => With(v, "a", 1, "b", 0, "c", v["c"] < 0 ? 0 : -3), r => R(r).Curve.Extrema.Count, E, Mode(0), new[] { "none", "one", "two" }, (a, b) => new[] { "none", "one", "two" }[R(b).Curve.Extrema.Count]),
                    new Change("raise", v => With(v, "d", v["d"] + 1), r => R(r).Max, M, v => v["mode"] == 0 && v["d"] < 3, Moves, (a, b) => Move(R(a).Max, R(b).Max)),
                    new Change("widen", v => With(v, "hi", v["hi"] == 4 ? 2 : v["hi"] + 1), r => R(r).Max, M, Mode(0), Moves, (a, b) => Move(R(a).Max, R(b).Max)),
                    new Change("cut", v => With(v, "cut", v["cut"] > 20 ? v["cut"] - 10 : v["cut"] + 10), r => R(r).Value, A, Mode(1), Moves, (a, b) => Move(R(a).Value, R(b).Value)),
                    new Change("size", "size", 2, r => R(r).Best, A, Mode(1)),
                    new Change("start", v => With(v, "eq", 2, "start", v["start"] == 0 ? -20 : 0, "n", 8), r => R(r).Last, x => Fill("fact.last", "x", N(x)), Mode(2), new[] { "settles", "wanders" }, (a, b) => R(b).Settled ? "settles" : "wanders"),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("extremum", "f", "other,inflection,sign"), ("inflection", "f", "half,flip,zero"), ("closed", "f,p,q", "peak,where,small"), ("box", "l", "half,quarter,edge"), ("newton", "m,x", "plus,upside,nodivide"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            string P(double x) => Num.Plain(x);
            switch (kind)
            {
                case "extremum":
                {
                    // f' = 6s(x − p)(x − q)：答えが整数になる形
                    int p = rng.Next(-4, 3), q = p + rng.Next(1, 5), sign = rng.Next(0, 2) == 0 ? 1 : -1;
                    while (p + q == 0 || p == 0 && q == 0 || (p + q) % 2 != 0 && -p == q) q++;
                    int a = 2 * sign, b = -3 * (p + q) * sign, c = 6 * p * q * sign; var right = sign > 0 ? p : q;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.extremum.prompt", "f", Formula(a, b, c, rng.Next(1, 9))), null, right, x => "x = " + P(x), new[] { ("other", (double)(sign > 0 ? q : p)), ("inflection", (p + q) / 2.0), ("sign", -right) }, new[] { "f'(x) = " + Formula(0, 3 * a, 2 * b, c) + " = 0", "x = " + P(p) + "、" + P(q), Text(sign > 0 ? "exercise.extremum.hint2" : "exercise.extremum.hint3") });
                }
                case "inflection":
                {
                    int a = NonZero(rng, 3), k = NonZero(rng, 4), b = -3 * a * k;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.inflection.prompt", "f", Formula(a, b, rng.Next(-9, 10), rng.Next(1, 9))), null, k, x => "x = " + P(x), new[] { ("half", 1.5 * k), ("flip", (double)-k), ("zero", 0.0) }, new[] { "f''(x) = " + Formula(0, 0, 6 * a, 2 * b) + " = 0", "x = " + P(k) });
                }
                case "closed":
                {
                    // x^3 − 3k^2 x：極大は x = −k。右の端が極大値をこえるようにする
                    int k = rng.Next(1, 4), q = 2 * k + rng.Next(1, 3), p = -k - rng.Next(0, 2); double F(double x) => x * x * x - 3 * k * k * x;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.closed.prompt", "f", Formula(1, 0, -3 * k * k, 0), "p", P(p), "q", P(q)), null, F(q), P, new[] { ("peak", F(-k)), ("where", (double)q), ("small", F(k)) }, new[] { "f'(x) = 0：x = " + P(-k) + "、" + P(k), "f(" + P(p) + ") = " + P(F(p)) + "、f(" + P(-k) + ") = " + P(F(-k)) + "、f(" + P(k) + ") = " + P(F(k)) + "、f(" + P(q) + ") = " + P(F(q)) });
                }
                case "box":
                {
                    int l = 6 * rng.Next(1, 9);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.box.prompt", "l", P(l)), null, l / 6.0, x => P(x) + " cm", new[] { ("half", l / 3.0), ("quarter", l / 4.0), ("edge", l / 2.0) }, new[] { "V'(x) = 12x^2 − " + 8 * l + "x + " + l * l + " = 0", "x = " + l / 6 + "、" + l / 2 });
                }
                default:
                {
                    int x = rng.Next(1, 7), m = rng.Next(2, 31);
                    while (m == x * x) m = rng.Next(2, 31);
                    double f = x * x - m;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.newton.prompt", "m", P(m), "x", P(x)), null, x - f / (2 * x), y => Num.Sig(y, 5), new[] { ("plus", x + f / (2 * x)), ("upside", x - 2 * x / f), ("nodivide", x - f) }, new[] { x + " − (" + P(f) + ") / " + 2 * x + " = " + Num.Sig(x - f / (2 * x), 5) });
                }
            }
        }
    }

    /// <summary>「関数の増減・極値と最適化」の計算結果。</summary>
    public sealed class ExtremaResult
    {
        public ExtremaResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"]; Curve = new Cubic(v["a"], v["b"], v["c"], v["d"]); Name = ExtremaLesson.Formula(v["a"], v["b"], v["c"], v["d"]); Low = v["lo"]; High = v["hi"];
            MaxAt = MinAt = Low; foreach (var x in Curve.Candidates(Low, High)) { if (Curve.F(x) > Curve.F(MaxAt)) MaxAt = x; if (Curve.F(x) < Curve.F(MinAt)) MinAt = x; }
            Box = v["shape"] == 0; Size = v["size"]; X = LimitX * v["cut"] / 100;
            Equation = ExtremaLesson.Equations[v["eq"]]; Count = v["n"]; Iterates = Newton.Run(Equation.f, Equation.d, v["start"] / 10.0, Count);
        }

        public int Mode { get; }
        public Cubic Curve { get; }
        public string Name { get; }
        public int Low { get; }
        public int High { get; }
        public double MaxAt { get; }
        public double MinAt { get; }
        public double Max => Curve.F(MaxAt);
        public double Min => Curve.F(MinAt);

        /// <summary>true＝紙の箱、false＝囲い。</summary>
        public bool Box { get; }
        public int Size { get; }
        public double X { get; }
        /// <summary>x の範囲の右の端（どちらも、長さの半分）。</summary>
        public double LimitX => Size / 2.0;
        public double ValueAt(double x) => Box ? x * (Size - 2 * x) * (Size - 2 * x) : x * (Size / 2.0 - x);
        public double Value => ValueAt(X);
        public double BestX => Box ? Size / 6.0 : Size / 4.0;
        public double Best => ValueAt(BestX);

        public (string name, Func<double, double> f, Func<double, double> d) Equation { get; }
        public int Count { get; }
        public IReadOnlyList<double> Iterates { get; }
        public double Last => Iterates[Iterates.Count - 1];
        /// <summary>接線が水平で、次へ進めない。</summary>
        public bool Stopped => Iterates.Count <= Count;
        public bool Settled => !Stopped && System.Math.Abs(Equation.f(Last)) < 1e-6;
        /// <summary>2 つ前と同じ値に戻っている。</summary>
        public bool Swings => !Settled && Iterates.Count > 2 && System.Math.Abs(Last - Iterates[Iterates.Count - 3]) < 1e-9;
    }
}
