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
    /// <summary>「定積分と微積分学の基本定理」。長方形の和・面積の関数・置換積分と部分積分。設計：docs/S9_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class IntegralLesson : SketchLesson
    {
        public const string IdText = "math.calculus.integral";
        public static readonly RealFunction[] Functions = { RealFunction.Square, RealFunction.Sine, RealFunction.Exp, RealFunction.Wave };
        public static readonly int[] Counts = { 1, 2, 3, 4, 5, 6, 8, 10, 20, 50, 100 };
        /// <summary>増減が変わる所（−2〜4 の範囲）。</summary>
        public static readonly double[][] Turning = { new[] { 0.0 }, new[] { -System.Math.PI / 2, System.Math.PI / 2 }, new double[0], new[] { -1 / System.Math.Sqrt(3), 1 / System.Math.Sqrt(3) } };

        /// <summary>置換積分の 3 題と、部分積分の 2 題。</summary>
        public static readonly (string left, string middle, string right, double value, double naive, double low, double high, double newLow, double newHigh, Func<double, double> f, Func<double, double> g)[] Rules =
        {
            ("2x (x^2 + 1)^2", "u = x^2 + 1", "u^2", 124.0 / 3, 8.0 / 3, 0, 2, 1, 5, x => 2 * x * (x * x + 1) * (x * x + 1), u => u * u),
            ("cos x × sin x", "u = sin x", "u", 0.5, System.Math.PI * System.Math.PI / 8, 0, System.Math.PI / 2, 0, 1, x => System.Math.Cos(x) * System.Math.Sin(x), u => u),
            ("x e^x", "f = x、g' = e^x", "e^x", 1, 0.5 * (System.Math.E - 1), 0, 1, 0, 1, x => x * System.Math.Exp(x), System.Math.Exp),
            ("x sin x", "f = x、g' = sin x", "cos x", 1, System.Math.PI * System.Math.PI / 8, 0, System.Math.PI / 2, 0, System.Math.PI / 2, x => x * System.Math.Sin(x), System.Math.Cos),
        };

        public IntegralLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3), LabField.Option("func", "input", 4), LabField.Option("rule", "input", 4), new LabField("a", "input", -4, 3, x => Num.Plain(x / 2.0)), new LabField("w", "input", 1, 8, x => Num.Plain(x / 2.0)) { BigStep = 2 },
            new LabField("n", "input", 0, Counts.Length - 1, x => Counts[x] + " 個") { BigStep = 3 }, LabField.Option("sum", "input", 5), new LabField("x", "input", 0, 20, x => Num.Percent(x / 20.0, "0")) { BigStep = 4 },
        }) { }

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            switch (v["mode"]) { case 0: return f == "func" || f == "a" || f == "w" || f == "n" || f == "sum"; case 1: return f == "func" || f == "a" || f == "w" || f == "x"; default: return f == "rule"; }
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "func", 0, "rule", 0, "a", 0, "w", 4, "n", 3, "sum", 0, "x", 10);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("left", Base), new LabPreset("middle", With(Base, "sum", 2)), new LabPreset("upper", With(Base, "func", 3, "a", -2, "sum", 4)), new LabPreset("fine", With(Base, "n", 9)), new LabPreset("area", With(Base, "mode", 1)), new LabPreset("signed", With(Base, "mode", 1, "func", 3, "x", 8)),
            new LabPreset("replace", With(Base, "mode", 2)), new LabPreset("parts", With(Base, "mode", 2, "rule", 2)),
        };

        private static string N(double x) => Num.Sig(System.Math.Abs(x) < 1e-12 ? 0 : x, 6);

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new IntegralResult(v, Turning[v["func"]]);
            var steps = new List<CalculationStep>();
            switch (r.Mode)
            {
                case 0:
                    steps.Add(Step("width", "a", N(r.Low), "b", N(r.High), "n", r.Count.ToString(), "h", N(r.H))); steps.Add(Step("sum" + r.Kind, "x", N(r.Sum))); steps.Add(Step("exact", "x", N(r.Exact))); steps.Add(Step("error", "x", Num.Sig(r.Error, 3)));
                    break;
                case 1:
                    steps.Add(Step("area", "a", N(r.Low), "x", N(r.X), "y", N(r.Area))); steps.Add(Step("back", "x", N(r.X), "y", N(r.Function.F(r.X)))); steps.Add(Step(System.Math.Abs(r.Function.F(r.X)) < 1e-9 ? "flat" : r.Function.F(r.X) > 0 ? "grow" : "shrink"));
                    break;
                default:
                    steps.Add(Step("split" + v["rule"])); steps.Add(Step("solve" + v["rule"])); steps.Add(Step("both", "x", N(r.LeftSide), "y", N(r.Rule.value)));
                    break;
            }
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (IntegralResult)result;
            return r.Mode == 0 ? Fill("result.sum", "x", N(r.Sum), "y", N(r.Exact)) : r.Mode == 1 ? Fill("result.area", "x", N(r.X), "y", N(r.Area), "f", N(r.Function.F(r.X))) : Fill("result.rule", "x", N(r.Rule.value));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (IntegralResult)result;
            if (r.Mode != 0) return new PlotData[0];
            var points = Counts.Select((n, i) => ((double)i, r.SumOf(n))).ToArray(); var index = System.Array.IndexOf(Counts, r.Count);
            return new[] { new PlotData(Text("plot.count.title"), new PlotAxis(Text("plot.count.x"), 0, Counts.Length - 1), PlotAxis.Covering(Text("plot.count.y"), points.Select(p => p.Item2).Concat(new[] { r.Exact })), new[] { new PlotSeries(Text("plot.count.sum"), points), PlotSeries.Of(Text("plot.count.exact"), x => r.Exact, 0, Counts.Length - 1, dashed: true) }, new[] { new PlotMarker(index, r.Sum, Now) }) };
        }

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (IntegralResult)result;
            switch (r.Mode) { case 0: Rectangles(s, r, answers); break; case 1: Areas(s, r, answers); break; default: RulePicture(s, r, answers); break; }
        }

        private static (double, double) Range(IntegralResult r) { var (lo, hi) = DerivativeLesson.Range(r.Function.F, r.Low, r.High); return (System.Math.Min(lo, 0), System.Math.Max(hi, 0)); }

        private void Rectangles(Sketch s, IntegralResult r, bool answers)
        {
            var (lo, hi) = Range(r); var c = s.Chart(-2.15, -0.95, 4.5, 2.55, r.Low, r.High, lo, hi);
            for (var i = 0; i < r.Count; i++) { double l = r.Low + i * r.H, m = l + r.H, y = r.HeightAt(i); if (System.Math.Abs(y) > 1e-9) c.Bar(l, m, y, y > 0 ? Tone.Blue : Tone.Red); }
            c.Axes(); c.Ticks(new[] { r.Low, r.High }, new[] { lo, hi }, x => Num.Sig(x, 3)); c.Curve(r.Function.F, Tone.Orange, 0.035);
            if (r.Count <= 10 && r.Kind < 3) for (var i = 0; i < r.Count; i++) { var x = r.Low + (i + (r.Kind == 0 ? 0 : r.Kind == 1 ? 1 : 0.5)) * r.H; c.Dot(x, r.Function.F(x), Tone.Mark); }
            s.Text("f(x) = " + r.Function.Name, 0, 1.84, 0.19, Tone.Orange, 0, 5); s.Text(Text("board.sum") + "  " + (answers ? N(r.Sum) : "?"), 0, -1.42, 0.23, Tone.Sky, 0, 5.2); s.Text(Text("board.exact") + "  " + (answers ? N(r.Exact) : "?") + "　　" + Text("board.error") + "  " + (answers ? Num.Sig(r.Error, 3) : "?"), 0, -1.8, 0.18, Tone.Faint, 0, 5.2);
        }

        private void Areas(Sketch s, IntegralResult r, bool answers)
        {
            var (lo, hi) = Range(r); var f = r.Function;
            var top = s.Chart(-2.15, 0.25, 4.5, 1.4, r.Low, r.High, lo, hi);
            const int n = 60; for (var i = 0; i < n; i++) { double l = r.Low + (r.X - r.Low) * i / n, m = r.Low + (r.X - r.Low) * (i + 1) / n, y = f.F((l + m) / 2); if (m - l > 1e-9 && System.Math.Abs(y) > 1e-9) s.Fill(top.X((l + m) / 2), (top.Y(0) + top.Y(y)) / 2, top.X(m) - top.X(l), System.Math.Max(0.004, System.Math.Abs(top.Y(y) - top.Y(0))), y > 0 ? Tone.Blue : Tone.Red); }
            top.Axes(); top.Curve(f.F, Tone.Orange, 0.035); top.Dot(r.X, f.F(r.X), Tone.Mark); s.Text("f(x) = " + f.Name, -2.2, 1.84, 0.17, Tone.Orange, -1, 4);
            var (p, q) = DerivativeLesson.Range(r.AreaAt, r.Low, r.High); p = System.Math.Min(p, 0); q = System.Math.Max(q, 0);
            var low = s.Chart(-2.15, -1.5, 4.5, 1.4, r.Low, r.High, p, q); low.Axes(); low.Ticks(new[] { r.Low, r.High }, new double[0], x => Num.Sig(x, 3)); s.Text(Text("board.area"), -2.2, 0.04, 0.17, Tone.Sky, -1, 4);
            if (answers) { low.Curve(r.AreaAt, Tone.Sky, 0.035); var w = (r.High - r.Low) * 0.1; low.Line(r.X - w, r.Area - w * f.F(r.X), r.X + w, r.Area + w * f.F(r.X), Tone.Green, 0.025); low.Dot(r.X, r.Area, Tone.Mark); } else s.Text("?", 0, -0.8, 0.5, Tone.Sky);
            s.Text(answers ? "F(" + N(r.X) + ") = " + N(r.Area) + "　　F'(" + N(r.X) + ") = " + N(f.F(r.X)) : "?", 0, -1.86, 0.18, Tone.Green, 0, 5.2);
        }

        private void RulePicture(Sketch s, IntegralResult r, bool answers)
        {
            var u = r.Rule; var replace = r.RuleIndex < 2;
            void Side(double cx, Func<double, double> f, double a, double b, string name, Tone t)
            {
                var (lo, hi) = DerivativeLesson.Range(f, a, b); lo = 0; var c = s.Chart(cx - 0.95, -0.35, 1.95, 1.5, a, b, lo, hi);
                const int n = 50; for (var i = 0; i < n; i++) { double l = a + (b - a) * i / n, m = a + (b - a) * (i + 1) / n, y = f((l + m) / 2); s.Fill(c.X((l + m) / 2), (c.Y(0) + c.Y(y)) / 2, c.X(m) - c.X(l), System.Math.Max(0.004, c.Y(y) - c.Y(0)), Tone.Blue); }
                c.Axes(); c.Ticks(new[] { a, b }, new double[0], x => Num.Sig(x, 4)); c.Curve(f, t, 0.035); s.Text(name, cx, 1.4, 0.18, t, 0, 2.5);
            }
            Side(-1.35, u.f, u.low, u.high, u.left, Tone.Orange); Side(1.45, u.g, u.newLow, u.newHigh, u.right, Tone.Sky);
            s.Text(u.middle, 0, 1.8, 0.2, Tone.Mark, 0, 5);
            if (!replace) s.Text(Text("board.parts"), 0, -0.85, 0.19, Tone.Ink, 0, 5.3); else s.Text(Text("board.ranges"), 0, -0.85, 0.19, Tone.Ink, 0, 5.3);
            s.Text(Text("board.answer") + "  " + (answers ? N(u.value) : "?"), 0, -1.25, 0.25, Tone.Green, 0, 5); s.Text(Text(replace ? "board.forget" : "board.separate") + "  " + (answers ? N(u.naive) : "?"), 0, -1.7, 0.18, Tone.Red, 0, 5.2);
        }

        protected override string Keys => @"step.width:a,b,n,h step.sum0:x step.sum1:x step.sum2:x step.sum3:x step.sum4:x step.exact:x step.error:x step.area:a,x,y step.back:x,y step.flat step.grow step.shrink step.split0 step.split1 step.split2 step.split3 step.solve0 step.solve1 step.solve2 step.solve3 step.both:x,y
            result.sum:x,y result.area:x,y,f result.rule:x plot.now.mark plot.count plot.count.sum plot.count.exact board.sum board.exact board.error board.area board.parts board.ranges board.answer board.forget board.separate
            choice.up choice.same choice.down choice.plus choice.zero choice.minus choice.over choice.under fact.error:x fact.slope:x fact.value:x";

        private static IntegralResult R(object r) => (IntegralResult)r;
        private static string Sign(double x) => System.Math.Abs(x) < 1e-9 ? "zero" : x > 0 ? "plus" : "minus";
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string E(double x) => Fill("fact.error", "x", Num.Sig(x, 3));
                return new[]
                {
                    new Change("finer", v => With(v, "n", v["n"] + 1), r => R(r).Error, E, v => v["mode"] == 0 && v["n"] < Counts.Length - 1, Moves, (a, b) => Move(R(a).Error, R(b).Error, 1e-7)),
                    new Change("side", v => With(v, "func", v["func"] == 0 ? 2 : 0, "a", 0, "sum", v["sum"] == 0 ? 1 : 0), r => R(r).Sum - R(r).Exact, x => Fill("fact.value", "x", Num.Sig(x, 4)), Mode(0), new[] { "over", "under" }, (a, b) => R(b).Sum > R(b).Exact ? "over" : "under"),
                    new Change("slope", v => With(v, "func", 3, "a", 0, "w", 4, "x", v["x"] < 10 ? 16 : 5), r => R(r).Function.F(R(r).X), x => Fill("fact.slope", "x", N(x)), Mode(1), new[] { "plus", "zero", "minus" }, (a, b) => Sign(R(b).Function.F(R(b).X))),
                    new Change("cancel", v => With(v, "func", 3, "a", v["a"] == -2 ? 0 : -2, "w", v["a"] == -2 ? 2 : 4, "x", 20), r => R(r).Area, x => Fill("fact.value", "x", N(x)), Mode(1), new[] { "plus", "zero", "minus" }, (a, b) => Sign(R(b).Area)),
                    new Change("other", v => With(v, "rule", (v["rule"] + 1) % 4), r => R(r).Rule.value, x => Fill("fact.value", "x", N(x)), Mode(2), Moves, (a, b) => Move(R(a).Rule.value, R(b).Rule.value)),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("riemann", "c,n,b", "width,right,extra"), ("signed", "k2,a,b", "sum,size,nohalf"), ("fundamental", "p,q,x", "antiderivative,again,start"), ("replace", "p,q,n,b", "inner,range,power"), ("parts", "k,b", "separate,plus,start"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            string P(double x) => Num.Plain(x);
            switch (kind)
            {
                case "riemann":
                {
                    int c = rng.Next(1, 6), n = rng.Next(3, 6), h = rng.Next(1, 4); double left = 0; for (var i = 0; i < n; i++) left += c * i * h * i * h;
                    double last = c * n * h * n * h;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.riemann.prompt", "c", c == 1 ? "" : P(c), "n", P(n), "b", P(n * h)), null, left * h, P, h == 1 ? new[] { ("right", (left + last) * h), ("extra", (left + last / 2) * h) } : new[] { ("width", left), ("right", (left + last) * h) }, new[] { "h = " + h, h + " × (" + string.Join(" + ", Enumerable.Range(0, n).Select(i => P(c * i * h * i * h))) + ") = " + P(left * h) });
                }
                case "signed":
                {
                    int k = rng.Next(1, 4), a = rng.Next(0, 3), b = a + 2 * rng.Next(1, 3); double F(double x) => x * x * x * x / 4 - k * k * x * x / 2.0; double right = F(b) - F(a);
                    if (System.Math.Abs(right) < 1e-9) { b += 2; right = F(b) - F(a); }
                    double G(double x) => x * x * x * x / 4 - k * k * x * x;
                    double size = 0; for (double l = a; l < b; l++) size += System.Math.Abs(F(l + 1) - F(l));
                    var wrong = new List<(string, double)> { ("nohalf", G(b) - G(a)) }; if (System.Math.Abs(size - System.Math.Abs(right)) > 1e-9) wrong.Add(("size", size)); if (a > 0 && System.Math.Abs(F(a)) > 1e-9) wrong.Add(("sum", F(b) + F(a)));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.signed.prompt", "k2", k == 1 ? "" : P(k * k), "a", P(a), "b", P(b)), null, right, P, wrong, new[] { "F(x) = x^4/4 − " + P(k * k) + "x^2/2", P(F(b)) + " − (" + P(F(a)) + ") = " + P(right) });
                }
                case "fundamental":
                {
                    int p = rng.Next(2, 7), q = rng.Next(1, 8), x = rng.Next(1, 5); double f = p * x * x + q;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.fundamental.prompt", "p", P(p), "q", P(q), "x", P(x)), null, f, P, new[] { ("antiderivative", p * x * x * x / 3.0 + q * x), ("again", 2.0 * p * x), ("start", f - q) }, new[] { "F'(x) = f(x)", "f(" + x + ") = " + P(f) });
                }
                case "replace":
                {
                    int p = rng.Next(2, 5), q = rng.Next(1, 5), n = rng.Next(2, 4), b = rng.Next(1, 4); double lo = q, hi = p * b + q; double U(double u) => System.Math.Pow(u, n + 1) / (n + 1);
                    var right = (U(hi) - U(lo)) / p;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.replace.prompt", "p", P(p), "q", P(q), "n", P(n), "b", P(b)), null, right, y => Num.Sig(y, 5), new[] { ("inner", right * p), ("range", U(b) / p), ("power", (System.Math.Pow(hi, n) - System.Math.Pow(lo, n)) / p) }, new[] { "u = " + p + "x + " + q + "：" + q + " → " + P(hi), "(" + P(hi) + "^" + (n + 1) + " − " + q + "^" + (n + 1) + ") / (" + (n + 1) + " × " + p + ") = " + Num.Sig(right, 5) });
                }
                default:
                {
                    int k = rng.Next(1, 5), b = rng.Next(1, 4); while (k * b > 8) b--; double e = System.Math.Exp(k * b), right = b * e / k - (e - 1) / (k * k);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.parts.prompt", "k", k == 1 ? "" : P(k), "b", P(b)), null, right, y => Num.Sig(y, 5), new[] { ("separate", b * b / 2.0 * (e - 1) / k), ("plus", b * e / k + (e - 1) / (k * k)), ("start", b * e / k - e / (k * k)) }, new[] { "b e^(kb)/k − (e^(kb) − 1)/k^2", Num.Sig(b * e / k, 5) + " − " + Num.Sig((e - 1) / (k * k), 5) + " = " + Num.Sig(right, 5) });
                }
            }
        }
    }

    /// <summary>「定積分と微積分学の基本定理」の計算結果。</summary>
    public sealed class IntegralResult
    {
        private readonly double[] turning;
        public IntegralResult(IReadOnlyDictionary<string, int> v, double[] turning)
        {
            this.turning = turning; Mode = v["mode"]; Function = IntegralLesson.Functions[v["func"]]; Low = v["a"] / 2.0; High = Low + v["w"] / 2.0; Count = IntegralLesson.Counts[v["n"]]; Kind = v["sum"]; H = (High - Low) / Count;
            Exact = Function.A(High) - Function.A(Low); Sum = SumOf(Count); X = Low + (High - Low) * v["x"] / 20.0; RuleIndex = v["rule"]; Rule = IntegralLesson.Rules[RuleIndex]; LeftSide = Quadrature.Simpson(Rule.f, Rule.low, Rule.high, 400);
        }

        public int Mode { get; }
        public RealFunction Function { get; }
        public double Low { get; }
        public double High { get; }
        public int Count { get; }
        public double H { get; }
        /// <summary>0＝左端、1＝右端、2＝中点、3＝下和、4＝上和。</summary>
        public int Kind { get; }
        public double Exact { get; }
        public double Sum { get; }
        public double Error => System.Math.Abs(Sum - Exact);
        public double SumOf(int n)
        {
            switch (Kind) { case 0: return Quadrature.Left(Function.F, Low, High, n); case 1: return Quadrature.Right(Function.F, Low, High, n); case 2: return Quadrature.Middle(Function.F, Low, High, n); }
            var (lo, hi) = Quadrature.Bounds(Function.F, Low, High, n, turning); return Kind == 3 ? lo : hi;
        }
        /// <summary>i 番目の長方形の高さ。</summary>
        public double HeightAt(int i)
        {
            var l = Low + i * H;
            if (Kind < 3) return Function.F(l + H * (Kind == 0 ? 0 : Kind == 1 ? 1 : 0.5));
            var (lo, hi) = Quadrature.Extremes(Function.F, l, l + H, turning); return Kind == 3 ? lo : hi;
        }
        public double X { get; }
        public double AreaAt(double x) => Function.A(x) - Function.A(Low);
        public double Area => AreaAt(X);
        public int RuleIndex { get; }
        public (string left, string middle, string right, double value, double naive, double low, double high, double newLow, double newHigh, Func<double, double> f, Func<double, double> g) Rule { get; }
        /// <summary>左の積分を、数値で直接求めた値。</summary>
        public double LeftSide { get; }
    }
}
