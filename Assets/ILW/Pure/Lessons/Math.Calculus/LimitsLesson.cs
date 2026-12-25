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
    /// <summary>「極限と連続性」。左右からの極限・ε と δ・二分法。設計：docs/S9_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class LimitsLesson : SketchLesson
    {
        public const string IdText = "math.calculus.limits";

        /// <summary>近づき方を調べる関数：式、近づける点、値、左からの極限、右からの極限（無ければ NaN）、その点での値（無ければ NaN）。</summary>
        public static readonly (string name, double at, Func<double, double> f, double left, double right, double value)[] Approaches =
        {
            ("x^2", 2, x => x * x, 4, 4, 4), ("sin x / x", 0, x => System.Math.Sin(x) / x, 1, 1, double.NaN), ("|x| / x", 0, x => System.Math.Sign(x), -1, 1, double.NaN),
            ("(x^2 − 1)/(x − 1)", 1, x => (x * x - 1) / (x - 1), 2, 2, double.NaN), ("1/x", 0, x => 1 / x, double.NaN, double.NaN, double.NaN), ("x（x < 1）、x + 1（x ≥ 1）", 1, x => x < 1 ? x : x + 1, 1, 2, 2),
        };
        public static readonly (string name, Func<double, double> f, double low, double high)[] Equations =
        {
            ("x^3 − x − 1 = 0", x => x * x * x - x - 1, 1, 2), ("x^2 − 2 = 0", x => x * x - 2, 1, 2), ("cos x − x = 0", x => System.Math.Cos(x) - x, 0, 1),
        };
        private static readonly string[] Steps10 = { "1", "0.1", "0.01", "0.001", "0.0001", "0.00001" };

        public LimitsLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3), LabField.Option("func", "input", 6), new LabField("near", "input", 0, 5, x => Steps10[x]) { BigStep = 2 }, LabField.Option("shape", "input", 3), new LabField("a", "input", 0, 6, x => Num.Plain(x / 2.0)) { BigStep = 2 }, new LabField("eps", "input", 1, 20, x => Num.Plain(x / 10.0)),
            LabField.Option("eq", "input", 3), new LabField("n", "input", 0, 12, x => x + " 回"),
        }) { }

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            switch (v["mode"]) { case 0: return f == "func" || f == "near"; case 1: return f == "shape" || f == "eps" || f == "a" && v["shape"] != 2; default: return f == "eq" || f == "n"; }
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "func", 3, "near", 1, "shape", 1, "a", 4, "eps", 10, "eq", 0, "n", 4);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("hole", Base), new LabPreset("sinc", With(Base, "func", 1)), new LabPreset("jump", With(Base, "func", 5)), new LabPreset("infinite", With(Base, "func", 4)),
            new LabPreset("line", With(Base, "mode", 1, "shape", 0)), new LabPreset("curve", With(Base, "mode", 1)), new LabPreset("broken", With(Base, "mode", 1, "shape", 2, "eps", 5)), new LabPreset("bisect", With(Base, "mode", 2)),
        };

        /// <summary>画面に出す数（大きい・小さい値は 10 の何乗で）。</summary>
        private static string N(double x) => Num.Sig(x, 7);
        private static string Limit(double x) => double.IsNaN(x) ? "−" : N(x);

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new LimitsResult(v);
            var steps = new List<CalculationStep>();
            switch (r.Mode)
            {
                case 0:
                    steps.Add(Step("left", "x", N(r.At - r.Gap), "y", N(r.LeftValue), "l", Limit(r.Function.left))); steps.Add(Step("right", "x", N(r.At + r.Gap), "y", N(r.RightValue), "l", Limit(r.Function.right)));
                    steps.Add(Step(r.Exists ? "exists" : double.IsNaN(r.Function.left) ? "grows" : "differs", "l", Limit(r.Function.left), "r", Limit(r.Function.right))); steps.Add(Step(r.Continuous ? "continuous" : "broken"));
                    break;
                case 1:
                    steps.Add(Step("band", "lo", N(r.Target - r.Epsilon), "hi", N(r.Target + r.Epsilon)));
                    if (r.Shape == 0) steps.Add(Step("line", "e", N(r.Epsilon), "d", N(r.Delta)));
                    else if (r.Shape == 1) steps.Add(Step("curve", "l", N(r.LeftRoom), "r", N(r.Delta), "d", N(r.Delta)));
                    else steps.Add(Step(r.Delta > 0 ? "any" : "none", "e", N(r.Epsilon)));
                    break;
                default:
                    steps.Add(Step("signs", "a", N(r.Equation.low), "x", N(r.Equation.f(r.Equation.low)), "b", N(r.Equation.high), "y", N(r.Equation.f(r.Equation.high))));
                    steps.Add(Step("halve", "n", (r.Brackets.Count - 1).ToString(), "w", N(r.Last.Width))); steps.Add(Step("inside", "a", N(r.Last.Low), "b", N(r.Last.High)));
                    break;
            }
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (LimitsResult)result;
            switch (r.Mode)
            {
                case 0: return Fill(r.Exists ? r.Continuous ? "result.continuous" : "result.hole" : double.IsNaN(r.Function.left) ? "result.grows" : "result.jump", "l", Limit(r.Function.left), "r", Limit(r.Function.right));
                case 1: return r.Shape == 2 ? Text(r.Delta > 0 ? "result.any" : "result.none") : Fill("result.delta", "d", N(r.Delta));
                default: return Fill("result.root", "m", N(r.Last.Middle), "w", N(r.Last.Width / 2));
            }
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (LimitsResult)result;
            if (r.Mode != 1 || r.Shape == 2) return new PlotData[0];
            Func<double, double> d = e => LimitsResult.DeltaOf(r.Shape, r.A, e);
            return new[] { Plot("delta", 0, 2, new[] { 0, d(2) }, new[] { PlotSeries.Of(Text("plot.delta.line"), d, 0, 2) }, new PlotMarker(r.Epsilon, r.Delta, Now)) };
        }

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (LimitsResult)result;
            switch (r.Mode) { case 0: DrawApproach(s, r, answers); break; case 1: DrawBand(s, r, answers); break; default: DrawBisect(s, r, answers); break; }
        }

        private void DrawApproach(Sketch s, LimitsResult r, bool answers)
        {
            var f = r.Function; double x0 = r.At - 2, x1 = r.At + 2;
            var (lo, hi) = r.FunctionIndex == 4 ? (-6.0, 6.0) : r.FunctionIndex == 1 ? (0.0, 1.4) : r.FunctionIndex == 0 ? (-1.0, 10.0) : r.FunctionIndex == 2 ? (-2.0, 2.0) : (-1.5, 4.5);
            var c = s.Chart(-2.25, -1.15, 2.4, 2.75, x0, x1, lo, hi);
            c.Axes(); c.Ticks(new[] { x0, r.At, x1 }, new[] { lo, hi }, x => Num.Plain(x));
            c.Curve(f.f, Tone.Orange, 0.035, 200, x0, r.At - 1e-4); c.Curve(f.f, Tone.Orange, 0.035, 200, r.At + 1e-4, x1);
            if (!double.IsNaN(f.left)) { if (f.value == f.left) c.Dot(r.At, f.left, Tone.Orange); else c.Hole(r.At, f.left, Tone.Orange); if (f.right != f.left) { if (f.value == f.right) c.Dot(r.At, f.right, Tone.Orange); else c.Hole(r.At, f.right, Tone.Orange); } }
            c.Dot(r.At - r.Gap, r.LeftValue, Tone.Sky); c.Dot(r.At + r.Gap, r.RightValue, Tone.Mark);
            s.Text(f.name, -1.15, 1.85, 0.2, Tone.Orange, 0, 2.7);
            // 右の表：近づけた値
            s.Text(Text("board.left"), 0.95, 1.72, 0.16, Tone.Sky, 0, 1.1); s.Text(Text("board.right"), 2.1, 1.72, 0.16, Tone.Mark, 0, 1.1);
            for (var i = 0; i < Steps10.Length; i++)
            {
                double y = 1.4 - 0.34 * i, h = System.Math.Pow(10, -i); var now = i == r.Near; var shown = i <= r.Near;
                s.Cell(shown ? Num.Sig(f.f(r.At - h), 6) : "", 0.95, y, 1.12, 0.33, now ? Tone.Blue : Tone.Cell, 0.15); s.Cell(shown ? Num.Sig(f.f(r.At + h), 6) : "", 2.1, y, 1.12, 0.33, now ? Tone.Blue : Tone.Cell, 0.15);
            }
            s.Text(Text("board.gap") + " " + Steps10[r.Near], 1.52, -0.68, 0.16, Tone.Faint, 0, 2.3);
            s.Text(Text("board.limit") + "  " + (answers ? Limit(f.left) : "?"), 0.95, -1.02, 0.17, Tone.Sky, 0, 1.12); s.Text(Text("board.limit") + "  " + (answers ? Limit(f.right) : "?"), 2.1, -1.02, 0.17, Tone.Mark, 0, 1.12);
            s.Text(answers ? ResultText(r).Split('\n')[0] : "?", 0, -1.78, 0.21, answers && !r.Exists ? Tone.Red : Tone.Green, 0, 5.2);
        }

        private void DrawBand(Sketch s, LimitsResult r, bool answers)
        {
            double at = r.Center, room = r.Shape == 2 ? 2 : System.Math.Max(0.8, System.Math.Min(2.5, r.Delta * 1.8)), x0 = at - room, x1 = at + room;
            Func<double, double> f = r.F;
            double span = r.Shape == 2 ? 2.2 : System.Math.Max(r.Epsilon * 1.8, 0.4), y0 = r.Target - span, y1 = r.Target + span;
            var c = s.Chart(-2.3, -1.3, 4.7, 2.9, x0, x1, y0, y1);
            c.Axes(); c.Ticks(new[] { x0, at, x1 }, new[] { r.Target }, x => Num.Sig(x, 4));
            s.Line(-2.3, c.Y(r.Target + r.Epsilon), 2.4, c.Y(r.Target + r.Epsilon), Tone.Mark); s.Line(-2.3, c.Y(r.Target - r.Epsilon), 2.4, c.Y(r.Target - r.Epsilon), Tone.Mark); s.Text("L + ε", 2.35, c.Y(r.Target + r.Epsilon) + 0.11, 0.15, Tone.Mark, 1); s.Text("L − ε", 2.35, c.Y(r.Target - r.Epsilon) - 0.11, 0.15, Tone.Mark, 1);
            if (r.Shape == 2) { c.Curve(f, Tone.Orange, 0.035, 100, x0, -1e-6); c.Curve(f, Tone.Orange, 0.035, 100, 0, x1); c.Hole(0, 0, Tone.Orange); c.Dot(0, 1, Tone.Orange); } else { c.Curve(f, Tone.Orange, 0.035); c.Dot(at, r.Target, Tone.Orange); }
            if (answers && r.Delta > 0)
            {
                var d = System.Math.Min(r.Delta, room);
                foreach (var x in new[] { at - d, at + d }) s.Line(c.X(x), -1.3, c.X(x), 1.6, Tone.Sky);
                s.Arrow(c.X(at), -1.12, c.X(at + d), -1.12, Tone.Sky, 0.022); s.Text("δ", c.X(at + d / 2), -0.96, 0.17, Tone.Sky);
            }
            s.Text(r.Shape == 0 ? "f(x) = 2x + 1" : r.Shape == 1 ? "f(x) = x^2" : Text("board.step"), 0, 1.84, 0.19, Tone.Orange, 0, 5);
            s.Text(answers ? ResultText(r).Split('\n')[0] : "δ = ?", 0, -1.82, 0.22, answers && r.Delta <= 0 ? Tone.Red : Tone.Sky, 0, 5.2);
        }

        private void DrawBisect(Sketch s, LimitsResult r, bool answers)
        {
            var e = r.Equation; double top = System.Math.Max(System.Math.Abs(e.f(e.low)), System.Math.Abs(e.f(e.high))) * 1.1;
            var c = s.Chart(-2.35, 0.05, 4.7, 1.55, e.low, e.high, -top, top);
            c.Axes(); c.Ticks(new[] { e.low, (e.low + e.high) / 2, e.high }, new double[0], x => Num.Plain(x)); c.Curve(e.f, Tone.Orange, 0.035);
            s.Text(e.name, 0, 1.84, 0.19, Tone.Orange, 0, 5);
            for (var i = 0; i < System.Math.Min(r.Brackets.Count, 9); i++)
            {
                // 段が多いときは、最後の 9 段を出す
                var b = r.Brackets[System.Math.Max(0, r.Brackets.Count - 9) + i]; var last = i == System.Math.Min(r.Brackets.Count, 9) - 1;
                if (!last || answers) s.Box((c.X(b.Low) + c.X(b.High)) / 2, -0.32 - 0.13 * i, System.Math.Max(0.03, c.X(b.High) - c.X(b.Low)), 0.09, last ? Tone.Green : Tone.Blue);
            }
            if (answers) { s.Line(c.X(r.Last.Middle), 0.05, c.X(r.Last.Middle), 1.6, Tone.Green); s.Text("[ " + N(r.Last.Low) + " , " + N(r.Last.High) + " ]", 0, -1.55, 0.21, Tone.Green, 0, 5); } else s.Text("[ ? , ? ]", 0, -1.55, 0.21, Tone.Green);
            s.Text(Text("board.width") + "  " + (answers ? N(r.Last.Width) : "?"), 0, -1.86, 0.17, Tone.Faint, 0, 5);
        }

        protected override string Keys => @"step.left:x,y,l step.right:x,y,l step.exists:l,r step.differs:l,r step.grows:l,r step.continuous step.broken step.band:lo,hi step.line:e,d step.curve:l,r,d step.any:e step.none:e step.signs:a,x,b,y step.halve:n,w step.inside:a,b
            result.continuous:l,r result.hole:l,r result.jump:l,r result.grows:l,r result.any result.none result.delta:d result.root:m,w plot.now.mark plot.delta plot.delta.line
            board.left board.right board.gap board.limit board.step board.width choice.up choice.same choice.down choice.exists choice.missing choice.can choice.cannot choice.closer choice.stay choice.apart fact.apart:x fact.width:x";

        private static LimitsResult R(object r) => (LimitsResult)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string Apart(double x) => Fill("fact.apart", "x", N(x));
                string D(double x) => "δ = " + N(x);
                return new[]
                {
                    new Change("closer", v => With(v, "near", v["near"] + 1), r => R(r).Apart, Apart, v => v["mode"] == 0 && v["near"] < 5 && v["func"] != 1, new[] { "closer", "stay", "apart" }, (a, b) => R(b).FunctionIndex == 2 ? "stay" : R(b).FunctionIndex == 4 ? "apart" : R(b).FunctionIndex == 5 ? null : "closer"),
                    new Change("other", v => With(v, "func", (v["func"] + 1) % 6), r => R(r).Apart, Apart, Mode(0), new[] { "exists", "missing" }, (a, b) => R(b).Exists ? "exists" : "missing"),
                    new Change("half", "eps", 0.5, r => R(r).Delta, D, v => v["mode"] == 1 && v["shape"] == 0),
                    new Change("steeper", v => With(v, "a", v["a"] + 2), r => R(r).Delta, D, v => v["mode"] == 1 && v["shape"] < 2 && v["a"] <= 4, Moves, (a, b) => Move(R(a).Delta, R(b).Delta)),
                    new Change("jump", v => With(v, "shape", 2, "eps", v["eps"] > 10 ? 5 : 15), r => R(r).Epsilon, x => "ε = " + N(x), Mode(1), new[] { "can", "cannot" }, (a, b) => R(b).Delta > 0 ? "can" : "cannot"),
                    new Change("once", v => With(v, "n", v["n"] + 1), r => R(r).Last.Width, x => Fill("fact.width", "x", N(x)), v => v["mode"] == 2 && v["n"] < 12),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("removable", "k,a", "zero,half,one"), ("glue", "a,p,q,r", "plain,plus,flip"), ("delta", "m,b,a,e", "times,same,shift"), ("root", "a,e", "left,tangent,zero"), ("count", "w,e", "floor,ten,linear"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            string P(double x) => Num.Plain(x);
            string S(double x) => x < 0 ? "− " + P(-x) : "+ " + P(x);
            switch (kind)
            {
                case "removable":
                {
                    int k = Pick(rng, 2, 3, 4, 5), a = rng.Next(2, 10);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.removable.prompt", "k", P(k), "a", P(a)).Replace("²", P(a * a)), null, 2 * k * a, P, new[] { ("zero", 0.0), ("half", k * a), ("one", k * (a + 1.0)) }, new[] { k + "(x + " + a + ")(x − " + a + ")/(x − " + a + ") = " + k + "(x + " + a + ")", "x → " + a + "：" + 2 * k * a });
                }
                case "glue":
                {
                    int a = rng.Next(1, 6), p = NonZero(rng, 5), r = NonZero(rng, 5), q = NonZero(rng, 6);
                    while (r == p || r == -p) r = NonZero(rng, 5);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.glue.prompt", "a", P(a), "p", P(p), "q", S(q), "r", P(r)), null, (p - r) * a + q, P, new[] { ("plain", (double)q), ("plus", (p + r) * a + q), ("flip", (r - p) * a + q) }, new[] { P(p) + " × " + a + " " + S(q) + " = " + P(p * a + q), P(p * a + q) + " = " + P(r) + " × " + a + " + s", "s = " + P((p - r) * a + q) });
                }
                case "delta":
                {
                    int m = rng.Next(2, 9), b = rng.Next(1, 10), a = rng.Next(1, 6); double e = Pick(rng, 1, 2, 3, 4, 6) / 10.0;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.delta.prompt", "m", P(m), "b", P(b), "a", P(a), "e", P(e)), null, e / m, x => Num.Sig(x, 4), new[] { ("times", e * m), ("same", e), ("shift", e / (m + b)) }, new[] { "|f(x) − f(" + a + ")| = " + m + "|x − " + a + "| < " + P(e) });
                }
                case "root":
                {
                    int a = rng.Next(1, 7); double e = Pick(rng, 2, 3, 5, 6, 8) / 10.0;
                    double right = System.Math.Sqrt(a * a + e) - a;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.root.prompt", "a", P(a), "e", P(e)), null, right, x => Num.Sig(x, 5), new[] { ("left", a - System.Math.Sqrt(a * a - e)), ("tangent", e / (2 * a)), ("zero", System.Math.Sqrt(e)) }, new[] { "√(" + a * a + " + " + P(e) + ") − " + a + " = " + Num.Sig(right, 5) });
                }
                default:
                {
                    int w = Pick(rng, 1, 2, 3, 4, 5, 8), k = rng.Next(1, 5); var e = System.Math.Pow(10, -k); var n = 0; while (w / System.Math.Pow(2, n) > e * (1 + 1e-12)) n++;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.count.prompt", "w", P(w), "e", Num.Plain(e, "0.####")), null, n, x => Num.Whole(x) + " 回", new[] { ("floor", n - 1.0), ("ten", System.Math.Ceiling(System.Math.Log10(w / e) - 1e-9)), ("linear", System.Math.Ceiling(w / (2 * e) - 1e-9)) }, new[] { "2^" + (n - 1) + " = " + Num.Whole(System.Math.Pow(2, n - 1)) + " < " + Num.Whole(w / e) + " ≤ 2^" + n + " = " + Num.Whole(System.Math.Pow(2, n)) });
                }
            }
        }
    }

    /// <summary>「極限と連続性」の計算結果。</summary>
    public sealed class LimitsResult
    {
        public LimitsResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"]; FunctionIndex = v["func"]; Function = LimitsLesson.Approaches[FunctionIndex]; Near = v["near"]; Gap = System.Math.Pow(10, -Near); LeftValue = Function.f(At - Gap); RightValue = Function.f(At + Gap);
            Shape = v["shape"]; A = v["a"] / 2.0; Epsilon = v["eps"] / 10.0; Delta = DeltaOf(Shape, A, Epsilon);
            Equation = LimitsLesson.Equations[v["eq"]]; Brackets = Bracket.Bisect(Equation.f, Equation.low, Equation.high, v["n"]);
        }

        /// <summary>|x − a| &lt; δ なら |f(x) − f(a)| &lt; ε となる、一番大きい δ（無ければ 0。どれでもよいときは大きな数）。</summary>
        public static double DeltaOf(int shape, double a, double e) => shape == 0 ? e / 2 : shape == 1 ? System.Math.Sqrt(a * a + e) - a : e > 1 ? 1e6 : 0;

        public int Mode { get; }
        public int FunctionIndex { get; }
        public (string name, double at, Func<double, double> f, double left, double right, double value) Function { get; }
        public double At => Function.at;
        public int Near { get; }
        public double Gap { get; }
        public double LeftValue { get; }
        public double RightValue { get; }
        /// <summary>左右から近づけた値の差。</summary>
        public double Apart => System.Math.Abs(RightValue - LeftValue);
        public bool Exists => Function.left == Function.right;
        public bool Continuous => Exists && Function.value == Function.left;

        public int Shape { get; }
        public double A { get; }
        public double Epsilon { get; }
        public double Delta { get; }
        public double Center => Shape == 2 ? 0 : A;
        public double F(double x) => Shape == 0 ? 2 * x + 1 : Shape == 1 ? x * x : x < 0 ? 0 : 1;
        public double Target => F(Center);
        /// <summary>x^2 で、左側に残っている余裕。</summary>
        public double LeftRoom => A * A >= Epsilon ? A - System.Math.Sqrt(A * A - Epsilon) : A + System.Math.Sqrt(A * A + Epsilon);

        public (string name, Func<double, double> f, double low, double high) Equation { get; }
        public IReadOnlyList<Bracket> Brackets { get; }
        public Bracket Last => Brackets[Brackets.Count - 1];
    }
}
