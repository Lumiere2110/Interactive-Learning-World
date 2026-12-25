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
    /// <summary>「広義積分と数値積分」。1/x^p の収束と、中点則・台形則・シンプソン則の誤差。設計：docs/S9_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class NumericalLesson : SketchLesson
    {
        public const string IdText = "math.calculus.numerical";
        public static readonly (RealFunction f, double low, double high, string range)[] Problems =
        {
            (RealFunction.Exp, 0, 1, "0 〜 1"), (RealFunction.Sine, 0, System.Math.PI / 2, "0 〜 π/2"), (RealFunction.Bell, 0, 2, "0 〜 2"), (RealFunction.Root, 0, 1, "0 〜 1"), (RealFunction.Root, 1, 2, "1 〜 2"),
        };

        public NumericalLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3), new LabField("p", "input", 1, 30, x => Num.Plain(x / 10.0)) { BigStep = 5 }, new LabField("far", "input", 1, 6, x => Num.Whole(System.Math.Pow(10, x))), new LabField("near", "input", 1, 6, x => Num.Plain(System.Math.Pow(10, -x), "0.######")),
            LabField.Option("func", "input", 5), LabField.Option("rule", "input", 3), new LabField("n", "input", 1, 8, x => (1 << x) + " 個") { BigStep = 3 },
        }) { }

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            switch (v["mode"]) { case 0: return f == "p" || f == "far"; case 1: return f == "p" || f == "near"; default: return f == "func" || f == "rule" || f == "n"; }
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "p", 20, "far", 2, "near", 2, "func", 1, "rule", 1, "n", 1);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("converge", Base), new LabPreset("border", With(Base, "p", 10)), new LabPreset("slow", With(Base, "p", 11, "far", 4)), new LabPreset("wall", With(Base, "mode", 1, "p", 5)), new LabPreset("wallout", With(Base, "mode", 1, "p", 15)),
            new LabPreset("trapezoid", With(Base, "mode", 2)), new LabPreset("simpson", With(Base, "mode", 2, "rule", 2, "n", 2)), new LabPreset("rough", With(Base, "mode", 2, "func", 3, "rule", 2, "n", 4)),
        };

        private static string N(double x) => Num.Sig(x, 6);
        private string Limit(double x) => double.IsInfinity(x) ? Text("word.diverges") : N(x);

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new NumericalResult(v);
            var steps = new List<CalculationStep>();
            if (r.Mode < 2)
            {
                steps.Add(Step(System.Math.Abs(r.P - 1) < 1e-9 ? "log" : "power", "p", N(r.P), "q", N(1 - r.P))); steps.Add(Step(r.Mode == 0 ? "far" : "near", "r", N(r.End), "x", N(r.Partial)));
                steps.Add(double.IsInfinity(r.Limit) ? Step(r.Mode == 0 ? "outdiverge" : "indiverge") : Step(r.Mode == 0 ? "outconverge" : "inconverge", "x", N(r.Limit)));
            }
            else
            {
                steps.Add(Step("width", "h", N(r.H))); steps.Add(Step("rule" + r.Rule, "x", N(r.Value))); steps.Add(Step("exact", "x", N(r.Exact), "e", Num.Sig(r.Error, 3)));
                if (r.Rounding) steps.Add(Step("rounding")); else if (r.Ratio > 0) steps.Add(Step("order", "r", Num.Sig(r.Ratio, 3), "p", Num.Sig(r.Order, 3)));
            }
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (NumericalResult)result;
            if (r.Mode == 2) return Fill("result.rule", "x", N(r.Value), "e", Num.Sig(r.Error, 3));
            return double.IsInfinity(r.Limit) ? Fill("result.diverge", "x", N(r.Partial)) : Fill("result.converge", "x", N(r.Partial), "y", N(r.Limit));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (NumericalResult)result;
            if (r.Mode < 2)
            {
                Func<double, double> f = x => r.PartialAt(x);
                return new[] { new PlotData(Text(r.Mode == 0 ? "plot.far.title" : "plot.near.title"), new PlotAxis(Text(r.Mode == 0 ? "plot.far.x" : "plot.near.x"), 0, 6), PlotAxis.Covering(Text(r.Mode == 0 ? "plot.far.y" : "plot.near.y"), new[] { 0, f(6), double.IsInfinity(r.Limit) ? 0 : r.Limit }), double.IsInfinity(r.Limit) ? new[] { PlotSeries.Of(Text("plot.series.partial"), f, 0, 6) } : new[] { PlotSeries.Of(Text("plot.series.partial"), f, 0, 6), PlotSeries.Of(Text("plot.series.limit"), x => r.Limit, 0, 6, dashed: true) }, new[] { new PlotMarker(r.Exponent, r.Partial, Now) }) };
            }
            double L(double e) => System.Math.Log10(System.Math.Max(e, 1e-17));
            var all = Enumerable.Range(0, 3).Select(k => new PlotSeries(Text("option.rule." + k), Enumerable.Range(1, 8).Select(i => ((double)i, L(r.ErrorOf(k, 1 << i)))), k == 0)).ToArray();
            return new[] { Plot("error", 1, 8, all.SelectMany(s => s.Points.Select(p => p.y)), all, new PlotMarker(r.Exponent, L(r.Error), Now)) };
        }

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (NumericalResult)result;
            if (r.Mode < 2) Improper(s, r, answers); else Rules(s, r, answers);
        }

        private void Improper(Sketch s, NumericalResult r, bool answers)
        {
            Func<double, double> f = x => System.Math.Pow(x, -r.P); var outer = r.Mode == 0; double x0 = 0, x1 = outer ? 10 : 1.4, top = outer ? 1.6 : 8;
            var c = s.Chart(-2.15, -0.45, 4.5, 2.0, x0, x1, 0, top);
            double a = outer ? 1 : System.Math.Max(r.End, 0.002), b = outer ? System.Math.Min(r.End, 10) : 1;
            const int n = 90; for (var i = 0; i < n; i++) { double l = a + (b - a) * i / n, m = a + (b - a) * (i + 1) / n, y = System.Math.Min(top, f((l + m) / 2)); s.Fill(c.X((l + m) / 2), (c.Y(0) + c.Y(y)) / 2, c.X(m) - c.X(l), System.Math.Max(0.004, c.Y(y) - c.Y(0)), Tone.Blue); }
            c.Axes(); c.Ticks(outer ? new[] { 1.0, 5, 10 } : new[] { 0.5, 1 }, new[] { outer ? 1.0 : 5 }, x => Num.Plain(x)); c.Curve(f, Tone.Orange, 0.035, 300, outer ? 0.2 : 0.01);
            if (outer && r.End > 10) s.Arrow(1.9, -0.25, 2.45, -0.25, Tone.Mark); if (!outer) s.Arrow(c.X(0.12), 1.3, c.X(0.12), 1.58, Tone.Mark);
            s.Text("1/x^p　　p = " + N(r.P), 0, 1.84, 0.21, Tone.Orange, 0, 5); s.Text(outer ? Fill("board.outer", "r", Num.Whole(r.End)) : Fill("board.inner", "a", Num.Plain(r.End, "0.######")), 0, -1.0, 0.19, Tone.Faint, 0, 5.2);
            s.Text(Text("board.partial") + "  " + (answers ? N(r.Partial) : "?"), 0, -1.35, 0.23, Tone.Sky, 0, 5); s.Text(Text("board.limit") + "  " + (answers ? Limit(r.Limit) : "?"), 0, -1.76, 0.21, answers && double.IsInfinity(r.Limit) ? Tone.Red : Tone.Green, 0, 5);
        }

        private void Rules(Sketch s, NumericalResult r, bool answers)
        {
            var p = r.Problem; var f = p.f.F; var (lo, hi) = DerivativeLesson.Range(f, p.low, p.high); lo = 0;
            var c = s.Chart(-2.15, -0.1, 4.5, 1.65, p.low, p.high, lo, hi); var shown = r.Count <= 32;
            for (var i = 0; shown && i < r.Count; i++)
            {
                double l = p.low + i * r.H, m = l + r.H;
                if (r.Rule == 0) { c.Bar(l, m, f((l + m) / 2), Tone.Blue); continue; }
                Func<double, double> g;
                if (r.Rule == 1) g = x => f(l) + (f(m) - f(l)) * (x - l) / r.H;
                else { double o = p.low + (i / 2 * 2 + 1) * r.H, h = r.H, y0 = f(o - h), y1 = f(o), y2 = f(o + h); g = x => y1 + (y2 - y0) * (x - o) / (2 * h) + (y0 - 2 * y1 + y2) * (x - o) * (x - o) / (2 * h * h); }
                var parts = r.Count <= 4 ? 24 : r.Count <= 8 ? 12 : r.Count <= 16 ? 6 : 3;
                for (var k = 0; k < parts; k++) { double u = l + r.H * k / parts, w = l + r.H * (k + 1) / parts, y = g((u + w) / 2); s.Fill(c.X((u + w) / 2), (c.Y(0) + c.Y(y)) / 2, c.X(w) - c.X(u), System.Math.Max(0.004, c.Y(y) - c.Y(0)), Tone.Blue); }
                c.Curve(g, Tone.Sky, 0.02, 12, l, m); s.Line(c.X(l), c.Y(0), c.X(l), c.Y(f(l)), Tone.Ink, 0.01);
            }
            c.Axes(); c.Ticks(new[] { p.low, p.high }, new double[0], x => Num.Sig(x, 4)); c.Curve(f, Tone.Orange, 0.03);
            s.Text("f(x) = " + p.f.Name + "　　" + p.range, 0, 1.84, 0.19, Tone.Orange, 0, 5);
            var head = new[] { "", Text("option.rule.0"), Text("option.rule.1"), Text("option.rule.2") };
            var rows = new[] { head, new[] { Text("board.value") }.Concat(Enumerable.Range(0, 3).Select(k => answers ? N(r.ValueOf(k, r.Count)) : "?")).ToArray(), new[] { Text("board.error") }.Concat(Enumerable.Range(0, 3).Select(k => answers ? Num.Sig(r.ErrorOf(k, r.Count), 3) : "?")).ToArray(), new[] { Text("board.ratio") }.Concat(Enumerable.Range(0, 3).Select(k => !answers ? "?" : r.ErrorOf(k, r.Count) < 1e-13 ? "−" : r.Count == 2 && k == 2 ? "−" : "1/" + Num.Sig(r.ErrorOf(k, r.Count / 2) / r.ErrorOf(k, r.Count), 3))).ToArray() };
            s.Table(rows, -2.5, -0.5, new[] { 1.1, 1.3, 1.3, 1.3 }, 0.29, 0.15, (y, x) => y == 0 ? Tone.Blue : x == r.Rule + 1 ? Tone.Blue : Tone.Cell);
            s.Text(Text("board.exact") + "  " + N(r.Exact), 0, -1.85, 0.18, Tone.Green, 0, 5);
        }

        protected override string Keys => @"word.diverges step.log:p,q step.power:p,q step.far:r,x step.near:r,x step.outdiverge step.indiverge step.outconverge:x step.inconverge:x step.width:h step.rule0:x step.rule1:x step.rule2:x step.exact:x,e step.rounding step.order:r,p
            result.rule:x,e result.diverge:x result.converge:x,y plot.now.mark plot.far.title plot.far.x plot.far.y plot.near.title plot.near.x plot.near.y plot.series.partial plot.series.limit plot.error board.outer:r board.inner:a board.partial board.limit board.value board.error board.ratio board.exact
            choice.up choice.same choice.down choice.converges choice.diverges fact.partial:x fact.error:x";

        private static NumericalResult R(object r) => (NumericalResult)r;
        private static bool Finite(double x) => !double.IsInfinity(x);
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string S(double x) => Fill("fact.partial", "x", N(x));
                string E(double x) => Fill("fact.error", "x", Num.Sig(x, 3));
                return new[]
                {
                    new Change("power", v => With(v, "p", v["p"] > 10 ? 5 : 20), r => R(r).Partial, S, Mode(0), new[] { "converges", "diverges" }, (a, b) => Finite(R(b).Limit) ? "converges" : "diverges"),
                    new Change("border", v => With(v, "p", v["p"] == 10 ? 11 : 10), r => R(r).Partial, S, Mode(0), new[] { "converges", "diverges" }, (a, b) => Finite(R(b).Limit) ? "converges" : "diverges"),
                    new Change("inner", v => With(v, "p", v["p"] < 10 ? 20 : 5), r => R(r).Partial, S, Mode(1), new[] { "converges", "diverges" }, (a, b) => Finite(R(b).Limit) ? "converges" : "diverges"),
                    new Change("both", v => With(v, "mode", 1 - v["mode"]), r => R(r).Partial, S, v => v["mode"] < 2 && v["p"] != 10, new[] { "converges", "diverges" }, (a, b) => Finite(R(b).Limit) ? "converges" : "diverges"),
                    new Change("finer", v => With(v, "n", v["n"] + 1), r => R(r).Error, E, v => v["mode"] == 2 && v["n"] < 6, Moves, (a, b) => Move(R(a).Error, R(b).Error)),
                    new Change("simpson", v => With(v, "rule", v["rule"] == 2 ? 1 : 2), r => R(r).Error, E, Mode(2), Moves, (a, b) => Move(R(a).Error, R(b).Error)),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("outer", "c,p", "wrong,flip,plus"), ("inner", "c,p", "wrong,flip,plus"), ("trapezoid", "ys,h", "ends,left,width"), ("simpson", "ys,h", "flat,swap,third"), ("order", "e1,e2,n,m,k", "linear,once,square"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            string P(double x) => Num.Plain(x);
            switch (kind)
            {
                case "outer":
                case "inner":
                {
                    var outer = kind == "outer"; int c = rng.Next(2, 10); double p = outer ? Pick(rng, 5, 8, 10, 15, 20, 30, 40, 50) / 10.0 : Pick(rng, 2, 4, 5, 6, 8, 10, 15, 20) / 10.0;
                    var ok = outer ? p > 1 : p < 1; string F(double x) => Num.Sig(x, 4); double d = System.Math.Abs(p - 1), value = d == 0 ? c : c / d; var none = Text("word.diverges");
                    var wrong = new List<(string, string)>(); if (ok) wrong.Add(("wrong", none)); else wrong.Add(("wrong", F(value)));
                    wrong.Add(("flip", F(ok ? c * (d == 1 ? p : d) : c * (p + 1)))); wrong.Add(("plus", F(c / (p + 1))));
                    return TextQuestion(kind, seed, rng, Fill("exercise." + kind + ".prompt", "c", P(c), "p", P(p)), null, ok ? F(value) : none, wrong, new[] { ok ? c + " / " + P(d) + " = " + F(value) : Text(outer ? "step.outdiverge.text" : "step.indiverge.text") });
                }
                case "trapezoid":
                case "simpson":
                {
                    var simpson = kind == "simpson"; var y = Enumerable.Range(0, 5).Select(i => rng.Next(1, 10)).ToArray(); double h = Pick(rng, 5, 10, 20) / 10.0;
                    while (y[1] + y[3] == 2 * y[2] || y[1] + y[3] == y[2]) y[2] = rng.Next(1, 10);
                    if (y[0] == y[4]) y[4]++;
                    double ends = y[0] + y[4], odd = y[1] + y[3], even = y[2], right = simpson ? h / 3 * (ends + 4 * odd + 2 * even) : h * (ends / 2 + odd + even);
                    var wrong = simpson ? new[] { ("flat", h * (ends / 2 + odd + even)), ("swap", h / 3 * (ends + 2 * odd + 4 * even)), ("third", h * (ends + 4 * odd + 2 * even)) } : new[] { ("ends", h * (ends + odd + even)), ("left", h * (y[0] + odd + even)), ("width", ends / 2 + odd + even == right ? 2 * right : ends / 2 + odd + even) };
                    var line = string.Join("、", y); return ValueQuestion(kind, seed, rng, Fill("exercise." + kind + ".prompt", "ys", line, "h", P(h)), null, right, x => Num.Sig(x, 5), wrong, new[] { simpson ? P(h) + "/3 × (" + y[0] + " + 4 × " + odd + " + 2 × " + even + " + " + y[4] + ") = " + Num.Sig(right, 5) : P(h) + " × (" + P(ends) + "/2 + " + P(odd + even) + ") = " + Num.Sig(right, 5) });
                }
                default:
                {
                    int order = Pick(rng, 2, 4), n = Pick(rng, 4, 8, 10, 20), k = Pick(rng, 2, 4); double e = rng.Next(2, 10) * 1e-3 * System.Math.Pow(2, order), e2 = e / System.Math.Pow(2, order), right = e2 / System.Math.Pow(k, order); string F(double x) => Num.Sig(x, 3);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.order.prompt", "e1", F(e), "e2", F(e2), "n", P(n), "m", P(2 * n), "k", P(2 * n * k)), null, right, F, new[] { ("linear", e2 / k), ("once", e2 / (System.Math.Pow(2, order) * (k == 2 ? 2 * k : 1))), ("square", e2 / System.Math.Pow(k, order == 2 ? 4 : 2)) }, new[] { F(e) + " / " + F(e2) + " = 2^" + order, F(e2) + " / " + k + "^" + order + " = " + F(right) });
                }
            }
        }
    }

    /// <summary>「広義積分と数値積分」の計算結果。</summary>
    public sealed class NumericalResult
    {
        public NumericalResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"]; P = v["p"] / 10.0; Exponent = Mode == 0 ? v["far"] : Mode == 1 ? v["near"] : v["n"]; End = System.Math.Pow(10, Mode == 1 ? -v["near"] : v["far"]);
            Partial = Mode == 1 ? PowerIntegral.Inner(P, End) : PowerIntegral.Outer(P, End); Limit = Mode == 1 ? PowerIntegral.InnerLimit(P) : PowerIntegral.OuterLimit(P);
            Problem = NumericalLesson.Problems[v["func"]]; Rule = v["rule"]; Count = 1 << v["n"]; H = (Problem.high - Problem.low) / Count; Exact = Problem.f.A(Problem.high) - Problem.f.A(Problem.low);
            Value = ValueOf(Rule, Count); Error = ErrorOf(Rule, Count); Rounding = Error < 1e-13; Ratio = Rounding || Count == 2 && Rule == 2 ? 0 : ErrorOf(Rule, Count / 2) / Error; Order = Ratio > 0 ? System.Math.Log(Ratio, 2) : 0;
        }

        /// <summary>0＝1 から先、1＝0 の近く、2＝数値積分。</summary>
        public int Mode { get; }
        public double P { get; }
        public int Exponent { get; }
        public double End { get; }
        public double Partial { get; }
        public double Limit { get; }
        /// <summary>10 の x 乗（mode 1 では −x 乗）まで積分した値。</summary>
        public double PartialAt(double x) => Mode == 1 ? PowerIntegral.Inner(P, System.Math.Pow(10, -x)) : PowerIntegral.Outer(P, System.Math.Pow(10, x));

        public (RealFunction f, double low, double high, string range) Problem { get; }
        /// <summary>0＝中点則、1＝台形則、2＝シンプソン則。</summary>
        public int Rule { get; }
        public int Count { get; }
        public double H { get; }
        public double Exact { get; }
        public double Value { get; }
        public double Error { get; }
        /// <summary>計算機の丸め誤差と同じくらいまで、小さくなった。</summary>
        public bool Rounding { get; }
        /// <summary>分割数が半分のときの誤差は、今の何倍か（求められないときは 0）。</summary>
        public double Ratio { get; }
        public double Order { get; }
        public double ValueOf(int rule, int n) => rule == 0 ? Quadrature.Middle(Problem.f.F, Problem.low, Problem.high, n) : rule == 1 ? Quadrature.Trapezoid(Problem.f.F, Problem.low, Problem.high, n) : Quadrature.Simpson(Problem.f.F, Problem.low, Problem.high, System.Math.Max(2, n));
        public double ErrorOf(int rule, int n) => System.Math.Abs(ValueOf(rule, n) - Exact);
    }
}
