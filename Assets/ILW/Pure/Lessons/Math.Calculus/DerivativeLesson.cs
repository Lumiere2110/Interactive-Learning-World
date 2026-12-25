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
    /// <summary>「微分と導関数」。割線から接線へ・導関数のグラフ・積と商と合成・平均値の定理。設計：docs/S9_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class DerivativeLesson : SketchLesson
    {
        public const string IdText = "math.calculus.derivative";
        public static readonly RealFunction[] Functions = { RealFunction.Square, RealFunction.Cubic, RealFunction.Sine, RealFunction.Exp, RealFunction.Bell, RealFunction.Corner };
        public static readonly double[] Widths = { 2, 1, 0.5, 0.2, 0.1, 1e-2, 1e-3, 1e-4, 1e-5, 1e-6, 1e-7, 1e-8, 1e-9, 1e-10, 1e-11, 1e-12, 1e-13, 1e-14, 1e-15, 1e-16 };

        /// <summary>公式を確かめる式：f と g と、その組み合わせ。</summary>
        public static readonly (string name, string f, string g, Func<double, double> F, Func<double, double> DF, Func<double, double> G, Func<double, double> DG, Func<double, double> all, Func<double, double> derivative)[] Rules =
        {
            ("x^2 e^x", "x^2", "e^x", x => x * x, x => 2 * x, System.Math.Exp, System.Math.Exp, x => x * x * System.Math.Exp(x), x => 2 * x * System.Math.Exp(x) + x * x * System.Math.Exp(x)),
            ("sin x / (x^2 + 1)", "sin x", "x^2 + 1", System.Math.Sin, System.Math.Cos, x => x * x + 1, x => 2 * x, x => System.Math.Sin(x) / (x * x + 1), x => (System.Math.Cos(x) * (x * x + 1) - System.Math.Sin(x) * 2 * x) / ((x * x + 1) * (x * x + 1))),
            ("sin(x^2)", "sin u", "u = x^2", x => System.Math.Sin(x * x), x => System.Math.Cos(x * x), x => x * x, x => 2 * x, x => System.Math.Sin(x * x), x => System.Math.Cos(x * x) * 2 * x),
        };

        public DerivativeLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 4), LabField.Option("func", "input", 6), Tenth("a", -20, 20), new LabField("h", "input", 0, Widths.Length - 1, x => Num.Sig(Widths[x], 1)) { BigStep = 4 }, LabField.Option("rule", "input", 3), Tenth("lo", -20, 20), Tenth("w", 2, 30),
        }) { }

        private static LabField Tenth(string id, int min, int max) => new LabField(id, "input", min, max, x => Num.Plain(x / 10.0)) { BigStep = 5 };

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            switch (v["mode"]) { case 0: return f == "func" || f == "a" || f == "h"; case 1: return f == "func" || f == "a"; case 2: return f == "rule" || f == "a"; default: return f == "func" || f == "lo" || f == "w"; }
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "func", 0, "a", 5, "h", 1, "rule", 0, "lo", 0, "w", 20);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("secant", Base), new LabPreset("tangent", With(Base, "func", 3, "a", 0, "h", 4)), new LabPreset("rounding", With(Base, "func", 3, "a", 0, "h", 17)), new LabPreset("corner", With(Base, "func", 5, "a", 0)),
            new LabPreset("graph", With(Base, "mode", 1, "func", 1)), new LabPreset("product", With(Base, "mode", 2, "a", 10)), new LabPreset("chain", With(Base, "mode", 2, "rule", 2, "a", 10)), new LabPreset("mean", With(Base, "mode", 3, "func", 1)), new LabPreset("middle", With(Base, "mode", 3)), new LabPreset("nomean", With(Base, "mode", 3, "func", 5, "lo", -10, "w", 15)),
        };

        private static string N(double x) => Num.Sig(x, 6);

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new DerivativeResult(v);
            var steps = new List<CalculationStep>();
            switch (r.Mode)
            {
                case 0:
                    steps.Add(Step("forward", "x", N(r.Forward))); steps.Add(Step("central", "x", N(r.Central)));
                    if (!r.Smooth) steps.Add(Step("corner")); else { steps.Add(Step("exact", "f", r.Function.DerivativeName, "x", N(r.Exact))); steps.Add(Step("errors", "a", Num.Sig(r.ForwardError, 3), "b", Num.Sig(r.CentralError, 3))); }
                    if (r.H < 1e-9) steps.Add(Step("rounding"));
                    break;
                case 1:
                    steps.Add(Step("name", "f", r.Function.Name, "d", r.Function.DerivativeName)); steps.Add(r.Smooth ? Step("slope", "a", N(r.A), "x", N(r.Exact)) : Step("corner")); if (r.Smooth) steps.Add(Step(Sign(r.Exact) == "plus" ? "rising" : Sign(r.Exact) == "minus" ? "falling" : "flat"));
                    break;
                case 2:
                    steps.Add(Step("parts", "f", r.Rule.f, "a", N(r.Rule.F(r.A)), "p", N(r.Rule.DF(r.A)), "g", r.Rule.g, "b", N(r.Rule.G(r.A)), "q", N(r.Rule.DG(r.A)))); steps.Add(Step("rule" + v["rule"], "x", N(r.Rule.derivative(r.A)))); steps.Add(Step("measured", "x", N(r.Measured)));
                    break;
                default:
                    steps.Add(Step("average", "a", N(r.Low), "b", N(r.High), "x", N(r.Slope))); steps.Add(r.Means.Count > 0 ? Step("means", "x", string.Join("、", r.Means.Select(N))) : Step("nomeans"));
                    break;
            }
            return (r, steps);
        }

        private static string Sign(double x) => System.Math.Abs(x) < 1e-9 ? "zero" : x > 0 ? "plus" : "minus";

        public override string ResultText(object result)
        {
            var r = (DerivativeResult)result;
            switch (r.Mode)
            {
                case 0: return r.Smooth ? Fill("result.slope", "x", N(r.Forward), "y", N(r.Exact)) : Fill("result.corner", "x", N(r.Forward));
                case 1: return r.Smooth ? Fill("result.point", "a", N(r.A), "x", N(r.Exact)) : Text("result.nopoint");
                case 2: return Fill("result.rule", "x", N(r.Rule.derivative(r.A)));
                default: return r.Means.Count > 0 ? Fill("result.mean", "x", string.Join("、", r.Means.Select(N))) : Text("result.nomean");
            }
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (DerivativeResult)result;
            if (r.Mode != 0 || !r.Smooth) return new PlotData[0];
            // 誤差 0 は対数にできないので、10^-17 とみなす
            double L(double e) => System.Math.Log10(System.Math.Max(e, 1e-17));
            var all = Widths.Select(h => (x: System.Math.Log10(h), f: L(System.Math.Abs(r.Function.Forward(r.A, h) - r.Exact)), c: L(System.Math.Abs(r.Function.Central(r.A, h) - r.Exact)))).OrderBy(p => p.x).ToArray();
            return new[] { Plot("error", -16, 0.5, all.SelectMany(p => new[] { p.f, p.c }), new[] { new PlotSeries(Text("plot.error.forward"), all.Select(p => (p.x, p.f))), new PlotSeries(Text("plot.error.central"), all.Select(p => (p.x, p.c)), true) }, new PlotMarker(System.Math.Log10(r.H), L(r.ForwardError), Now)) };
        }

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (DerivativeResult)result;
            switch (r.Mode) { case 0: Secant(s, r, answers); break; case 1: Graph(s, r, answers); break; case 2: Table(s, r, answers); break; default: Mean(s, r, answers); break; }
        }

        internal static (double lo, double hi) Range(Func<double, double> f, double a, double b, double pad = 0.1)
        {
            var ys = Enumerable.Range(0, 101).Select(i => f(a + (b - a) * i / 100)).Where(y => !double.IsNaN(y) && !double.IsInfinity(y)).ToArray();
            double lo = ys.Min(), hi = ys.Max(), p = System.Math.Max((hi - lo) * pad, 0.1);
            return (lo - p, hi + p);
        }

        private void Secant(Sketch s, DerivativeResult r, bool answers)
        {
            double x0 = r.A - 2.2, x1 = r.A + 2.2; var (lo, hi) = Range(r.Function.F, x0, x1, 0.15);
            var c = s.Chart(-2.15, -1.15, 2.7, 2.75, x0, x1, lo, hi);
            c.Axes(); c.Ticks(new[] { x0, r.A, x1 }, new[] { lo, hi }, x => Num.Sig(x, 3)); c.Curve(r.Function.F, Tone.Orange, 0.035);
            double y = r.Function.F(r.A);
            void Tangent(double m, Tone t, double w, string name) => c.Line(x0, y + m * (x0 - r.A), x1, y + m * (x1 - r.A), t, w, name);
            if (answers) { if (r.Smooth) Tangent(r.Exact, Tone.Mark, 0.022, "Tangent"); Tangent(r.Forward, Tone.Sky, 0.022, "Secant"); }
            c.Dot(r.A, y, Tone.Mark); c.Dot(r.A + r.H, r.Function.F(r.A + r.H), Tone.Sky);
            s.Text("f(x) = " + r.Function.Name, -0.9, 1.85, 0.19, Tone.Orange, 0, 3);
            void Row(int i, string name, string value, Tone tone) { s.Text(name, 1.7, 1.6 - 0.72 * i, 0.16, Tone.Faint, 0, 2); s.Text(value, 1.7, 1.3 - 0.72 * i, 0.21, tone, 0, 2.05); }
            Row(0, Text("board.width") + " h = " + Num.Sig(r.H, 1), "", Tone.Ink); s.Text("a = " + N(r.A), 1.7, 1.3, 0.18, Tone.Ink, 0, 2);
            Row(1, Text("board.forward"), answers ? N(r.Forward) : "?", Tone.Sky); Row(2, Text("board.central"), answers ? N(r.Central) : "?", Tone.Ink); Row(3, Text("board.exact"), !answers ? "?" : r.Smooth ? N(r.Exact) : Text("board.none"), r.Smooth ? Tone.Mark : Tone.Red);
            s.Text(!answers ? "?" : r.Smooth ? Text("board.error") + " " + Num.Sig(r.ForwardError, 3) + " ／ " + Num.Sig(r.CentralError, 3) : Text("board.sides"), 0, -1.78, 0.19, Tone.Faint, 0, 5.2);
        }

        private void Graph(Sketch s, DerivativeResult r, bool answers)
        {
            const double x0 = -2.2, x1 = 2.2; var f = r.Function; var (a, b) = Range(f.F, x0, x1); var (p, q) = Range(f.D, x0, x1);
            p = System.Math.Min(p, -0.2); q = System.Math.Max(q, 0.2);
            var top = s.Chart(-2.35, 0.3, 4.7, 1.4, x0, x1, a, b); top.Axes(); top.Curve(f.F, Tone.Orange, 0.035); s.Text("f(x) = " + f.Name, -2.3, 1.85, 0.17, Tone.Orange, -1, 4);
            var low = s.Chart(-2.35, -1.5, 4.7, 1.4, x0, x1, p, q); low.Axes(); s.Text("f'(x)" + (answers ? " = " + f.DerivativeName : ""), -2.3, 0.07, 0.17, Tone.Sky, -1, 4);
            // 導関数を考えている間は、下のグラフを伏せる
            if (answers) { if (f == RealFunction.Corner) { low.Line(x0, -1, 0, -1, Tone.Sky, 0.035); low.Line(0, 1, x1, 1, Tone.Sky, 0.035); low.Hole(0, -1, Tone.Sky); low.Hole(0, 1, Tone.Sky); } else low.Curve(f.D, Tone.Sky, 0.035); } else s.Text("?", 0, -0.8, 0.5, Tone.Sky);
            top.Dot(r.A, f.F(r.A), Tone.Mark);
            if (r.Smooth) { top.Line(r.A - 0.6, f.F(r.A) - 0.6 * r.Exact, r.A + 0.6, f.F(r.A) + 0.6 * r.Exact, Tone.Mark, 0.025); if (answers) low.Dot(r.A, r.Exact, Tone.Mark); }
            s.Text(answers ? ResultText(r).Split('\n')[0] : "?", 0, -1.8, 0.19, Tone.Green, 0, 5.2);
        }

        private void Table(Sketch s, DerivativeResult r, bool answers)
        {
            var u = r.Rule;
            s.Text(u.name + "　　x = " + N(r.A), 0, 1.75, 0.22, Tone.Orange, 0, 5);
            var rows = new[] { new[] { "", Text("board.value"), Text("board.slope") }, new[] { u.f, N(u.F(r.A)), N(u.DF(r.A)) }, new[] { u.g, N(u.G(r.A)), N(u.DG(r.A)) } };
            s.Table(rows, -2.4, 1.35, new[] { 1.4, 1.7, 1.7 }, 0.45, 0.19, (y, x) => y == 0 ? Tone.Blue : Tone.Cell);
            s.Text(Text("board.rule" + r.RuleIndex), 0, -0.3, 0.2, Tone.Sky, 0, 5.2);
            s.Text(Text("board.right") + "  " + (answers ? N(u.derivative(r.A)) : "?"), 0, -0.72, 0.24, Tone.Green, 0, 5); s.Text(Text("board.measured") + "  " + (answers ? N(r.Measured) : "?"), 0, -1.1, 0.19, Tone.Faint, 0, 5);
            s.Text(Text("board.separate") + "  " + (!answers ? "?" : double.IsNaN(r.Separate) ? "−" : N(r.Separate)), 0, -1.6, 0.19, Tone.Red, 0, 5);
        }

        private void Mean(Sketch s, DerivativeResult r, bool answers)
        {
            double pad = (r.High - r.Low) * 0.12, x0 = r.Low - pad, x1 = r.High + pad; var (lo, hi) = Range(r.Function.F, x0, x1, 0.2);
            var c = s.Chart(-2.1, -1.2, 4.4, 2.8, x0, x1, lo, hi); c.Axes(); c.Ticks(new[] { r.Low, r.High }, new[] { lo, hi }, x => Num.Plain(x, "0.##")); c.Curve(r.Function.F, Tone.Orange, 0.035);
            c.Line(r.Low, r.Function.F(r.Low), r.High, r.Function.F(r.High), Tone.Sky, 0.03, "Chord"); c.Dot(r.Low, r.Function.F(r.Low), Tone.Sky); c.Dot(r.High, r.Function.F(r.High), Tone.Sky);
            if (answers) foreach (var m in r.Means) { double y = r.Function.F(m), w = (r.High - r.Low) * 0.3; c.Line(m - w, y - w * r.Slope, m + w, y + w * r.Slope, Tone.Mark, 0.025); c.Dot(m, y, Tone.Mark); }
            s.Text("f(x) = " + r.Function.Name, 0, 1.85, 0.19, Tone.Orange, 0, 4); s.Text(Text("board.average") + " " + N(r.Slope), -2.4, -1.8, 0.18, Tone.Sky, -1, 2.3); s.Text("c = " + (!answers ? "?" : r.Means.Count == 0 ? Text("board.none") : string.Join("、", r.Means.Select(x => Num.Sig(x, 4)))), 2.5, -1.8, 0.19, r.Means.Count == 0 && answers ? Tone.Red : Tone.Mark, 1, 2.4);
        }

        protected override string Keys => @"step.forward:x step.central:x step.exact:f,x step.errors:a,b step.corner step.rounding step.name:f,d step.slope:a,x step.rising step.falling step.flat step.parts:f,a,p,g,b,q step.rule0:x step.rule1:x step.rule2:x step.measured:x step.average:a,b,x step.means:x step.nomeans
            result.slope:x,y result.corner:x result.point:a,x result.nopoint result.rule:x result.mean:x result.nomean plot.now.mark plot.error plot.error.forward plot.error.central
            board.width board.forward board.central board.exact board.none board.error board.sides board.value board.slope board.rule0 board.rule1 board.rule2 board.right board.measured board.separate board.average
            choice.up choice.same choice.down choice.plus choice.zero choice.minus choice.exists choice.missing choice.better choice.worse fact.error:x fact.slope:x fact.mean:n";

        private static DerivativeResult R(object r) => (DerivativeResult)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string E(double x) => Fill("fact.error", "x", Num.Sig(x, 3));
                string Slope(double x) => Fill("fact.slope", "x", N(x));
                return new[]
                {
                    new Change("smaller", v => With(v, "h", v["h"] + 1), r => R(r).ForwardError, E, v => v["mode"] == 0 && v["h"] < 7 && R(ResultOf(v)).Smooth, Moves, (a, b) => Move(R(a).ForwardError, R(b).ForwardError, 1e-3)),
                    new Change("tiny", v => With(v, "h", v["h"] > 14 ? 9 : 19, "func", 3), r => R(r).ForwardError, E, v => v["mode"] == 0 && v["h"] > 3 && v["func"] == 3, new[] { "better", "worse" }, (a, b) => R(b).ForwardError < R(a).ForwardError ? "better" : "worse"),
                    new Change("sides", v => With(v, "func", 5, "a", v["a"] == 0 ? 10 : 0), r => R(r).Forward, Slope, Mode(0), new[] { "exists", "missing" }, (a, b) => R(b).Smooth ? "exists" : "missing"),
                    new Change("move", v => With(v, "a", v["a"] == 10 ? -5 : 10), r => R(r).Exact, Slope, v => v["mode"] == 1 && v["func"] != 5, new[] { "plus", "zero", "minus" }, (a, b) => Sign(R(b).Exact)),
                    new Change("rule", v => With(v, "a", v["a"] == 0 ? 5 : 0), r => R(r).Rule.derivative(R(r).A), Slope, Mode(2), new[] { "plus", "zero", "minus" }, (a, b) => Sign(R(b).Rule.derivative(R(b).A))),
                    new Change("wider", v => With(v, "func", 0, "w", v["w"] + 5), r => R(r).Means[0], x => "c = " + N(x), v => v["mode"] == 3 && v["func"] == 0 && v["w"] <= 25, Moves, (a, b) => Move(R(a).Means[0], R(b).Means[0], 1e-6)),
                    new Change("corner", v => With(v, "func", v["func"] == 5 ? 0 : 5, "lo", -10, "w", 15), r => R(r).Means.Count, x => Fill("fact.mean", "n", Num.Plain(x)), Mode(3), new[] { "exists", "missing" }, (a, b) => R(b).Means.Count > 0 ? "exists" : "missing"),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("central", "k,a,h", "width,forward,limit"), ("product", "p,q,a", "separate,only,minus"), ("chain", "p,q,n,a", "inner,power,lost"), ("onesided", "m,a,c,d", "right,middle,part"), ("mean", "a,b", "middle,harmonic,square"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            string P(double x) => Num.Plain(x);
            string S(double x) => x < 0 ? "− " + P(-x) : "+ " + P(x);
            switch (kind)
            {
                case "central":
                {
                    int k = rng.Next(1, 9), a = rng.Next(1, 5), h = rng.Next(1, 4); double x = 3 * a * a - k + h * h;
                    if (x == 0) { k++; x--; }
                    return ValueQuestion(kind, seed, rng, Fill("exercise.central.prompt", "k", P(k), "a", P(a), "h", P(h)), null, x, P, new[] { ("width", 2 * x), ("forward", x + 3 * a * h), ("limit", 3.0 * a * a - k) }, new[] { "3 × " + a + "^2 − " + k + " + " + h + "^2 = " + P(x) });
                }
                case "product":
                {
                    int p = rng.Next(2, 7), q = NonZero(rng, 6), a = rng.Next(1, 4);
                    while (p * a + q == 0 || p * a + q == 2 * p) q = NonZero(rng, 6);
                    string E(double c) => P(c) + " e^" + a;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.product.prompt", "p", P(p), "q", S(q), "a", P(a)), null, p * a + p + q, E, new[] { ("separate", (double)p), ("only", p * a + q), ("minus", p * a + q - p) }, new[] { p + " e^x + (" + p + "x " + S(q) + ") e^x", "x = " + a + "：" + E(p * a + p + q) });
                }
                case "chain":
                {
                    int p = rng.Next(2, 5), n = rng.Next(2, 5), a = rng.Next(1, 4), q = NonZero(rng, 5);
                    while (System.Math.Abs(p * a + q) < 2) q = NonZero(rng, 5);
                    double u = p * a + q, x = n * p * System.Math.Pow(u, n - 1);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.chain.prompt", "p", P(p), "q", S(q), "n", P(n), "a", P(a)), null, x, P, new[] { ("inner", x / p), ("power", x * u), ("lost", n * System.Math.Pow(p * a, n - 1)) }, new[] { n + " × (" + P(u) + ")^" + (n - 1) + " × " + p + " = " + P(x) });
                }
                case "onesided":
                {
                    int m = rng.Next(1, 8), c = rng.Next(1, 8), a = rng.Next(1, 7), d = rng.Next(1, 9);
                    while (m == c) c = rng.Next(1, 8);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.onesided.prompt", "m", P(m), "a", P(a), "c", P(c), "d", P(d)), null, c - m, P, new[] { ("right", c + (double)m), ("middle", c), ("part", -m) }, new[] { "x < " + a + "：f(x) = −" + m + "(x − " + a + ") + " + c + "x + " + d, "−" + m + " + " + c + " = " + P(c - m) });
                }
                default:
                {
                    int k = rng.Next(1, 4), i = rng.Next(1, 4), j = i + rng.Next(1, 3), a = k * i * i, b = k * j * j;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.mean.prompt", "a", P(a), "b", P(b)), null, k * i * j, x => Num.Sig(x, 4), new[] { ("middle", (a + b) / 2.0), ("harmonic", 2.0 * a * b / (a + b)), ("square", (double)a * b) }, new[] { "−1/(" + a + " × " + b + ") = −1/c^2", "c = √" + a * b + " = " + k * i * j });
                }
            }
        }
    }

    /// <summary>「微分と導関数」の計算結果。</summary>
    public sealed class DerivativeResult
    {
        public DerivativeResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"]; Function = DerivativeLesson.Functions[v["func"]]; A = v["a"] / 10.0; H = DerivativeLesson.Widths[v["h"]]; Smooth = Function != RealFunction.Corner || v["a"] != 0;
            Exact = Smooth ? Function.D(A) : 0; Forward = Function.Forward(A, H); Central = Function.Central(A, H);
            RuleIndex = v["rule"]; Rule = DerivativeLesson.Rules[RuleIndex]; const double h = 1e-5; Measured = (Rule.all(A + h) - Rule.all(A - h)) / (2 * h);
            // よくある間違い：別々に微分して、そのまま組み合わせる
            Separate = RuleIndex == 0 ? Rule.DF(A) * Rule.DG(A) : RuleIndex == 1 ? A == 0 ? double.NaN : Rule.DF(A) / Rule.DG(A) : Rule.DF(A);
            Low = v["lo"] / 10.0; High = (v["lo"] + v["w"]) / 10.0; Slope = (Function.F(High) - Function.F(Low)) / (High - Low); Means = Mode == 3 ? Function.MeanPoints(Low, High) : new double[0];
        }

        public int Mode { get; }
        public RealFunction Function { get; }
        public double A { get; }
        public double H { get; }
        /// <summary>その点で微分できるか。</summary>
        public bool Smooth { get; }
        public double Exact { get; }
        public double Forward { get; }
        public double Central { get; }
        public double ForwardError => System.Math.Abs(Forward - Exact);
        public double CentralError => System.Math.Abs(Central - Exact);
        public int RuleIndex { get; }
        public (string name, string f, string g, Func<double, double> F, Func<double, double> DF, Func<double, double> G, Func<double, double> DG, Func<double, double> all, Func<double, double> derivative) Rule { get; }
        public double Measured { get; }
        public double Separate { get; }
        public double Low { get; }
        public double High { get; }
        public double Slope { get; }
        public IReadOnlyList<double> Means { get; }
    }
}
