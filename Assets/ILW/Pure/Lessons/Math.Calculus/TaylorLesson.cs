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
    /// <summary>「テイラー展開と近似」。多項式の重ね方・誤差の上限・収束する範囲。設計：docs/S9_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class TaylorLesson : SketchLesson
    {
        public const string IdText = "math.calculus.taylor";
        public const int MaxDegree = 10;

        public TaylorLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3), LabField.Option("func", "input", 5), new LabField("n", "input", 0, MaxDegree, x => x + " 次") { BigStep = 3 }, new LabField("x", "input", -30, 30, x => Num.Plain(x / 10.0)) { BigStep = 5 },
        }) { }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "func", 0, "n", 3, "x", 10);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("sine", Base), new LabPreset("more", With(Base, "n", 7, "x", 20)), new LabPreset("exp", With(Base, "func", 2, "n", 4, "x", 5)), new LabPreset("terms", With(Base, "mode", 1, "func", 2, "n", 4, "x", 5)), new LabPreset("log", With(Base, "mode", 1, "func", 3, "n", 4, "x", 5)),
            new LabPreset("inside", With(Base, "mode", 2, "func", 4, "n", 10, "x", 5)), new LabPreset("outside", With(Base, "mode", 2, "func", 3, "n", 6, "x", 20)),
        };

        private static string N(double x) => Num.Sig(x, 6);

        /// <summary>多項式の文字（分数の係数は分母で書く）。</summary>
        public static string Formula(int func, int n)
        {
            var s = "";
            for (var k = 0; k <= n; k++)
            {
                var c = Taylor.All[func].Coefficient(k);
                if (c == 0) continue;
                var under = (long)System.Math.Round(1 / System.Math.Abs(c)); var x = k == 0 ? "1" : k == 1 ? "x" : "x^" + k;
                s += (s == "" ? c < 0 ? "−" : "" : c < 0 ? " − " : " + ") + x + (under == 1 ? "" : "/" + under);
            }
            return s == "" ? "0" : s;
        }

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new TaylorResult(v);
            var steps = new List<CalculationStep> { Step("formula", "n", r.Degree.ToString(), "p", Formula(r.Index, System.Math.Min(r.Degree, 7)) + (r.Degree > 7 ? " …" : "")), Step("value", "x", N(r.X), "y", N(r.Approx)) };
            steps.Add(r.Exists ? Step("exact", "f", r.Series.Name, "y", N(r.Exact)) : Step("undefined"));
            if (r.Exists) steps.Add(Step("error", "e", Num.Sig(r.Error, 3)));
            if (!double.IsNaN(r.Bound)) steps.Add(Step("bound", "n", (r.Degree + 1).ToString(), "e", Num.Sig(r.Bound, 3)));
            steps.Add(Step(double.IsInfinity(r.Series.Radius) ? "everywhere" : r.Series.Converges(r.X) ? "inside" : "outside"));
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (TaylorResult)result;
            return r.Mode == 2 ? Text(r.Series.Converges(r.X) ? "result.converges" : "result.diverges") : r.Exists ? Fill("result.error", "p", N(r.Approx), "e", Num.Sig(r.Error, 3)) : Fill("result.undefined", "p", N(r.Approx));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (TaylorResult)result;
            if (!r.Exists || r.X == 0) return new PlotData[0];
            double L(double e) => System.Math.Log10(System.Math.Max(e, 1e-17));
            var error = Enumerable.Range(0, MaxDegree + 1).Select(n => ((double)n, L(r.Series.Error(n, r.X)))).ToArray();
            var series = new List<PlotSeries> { new PlotSeries(Text("plot.error.line"), error) };
            if (!double.IsNaN(r.Bound)) series.Add(new PlotSeries(Text("plot.error.bound"), Enumerable.Range(0, MaxDegree + 1).Select(n => ((double)n, L(r.Series.Bound(n, r.X)))), true));
            return new[] { Plot("error", 0, MaxDegree, series.SelectMany(p => p.Points.Select(q => q.y)), series, new PlotMarker(r.Degree, L(r.Error), Now)) };
        }

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (TaylorResult)result;
            switch (r.Mode) { case 0: Curves(s, r, answers); break; case 1: Terms(s, r, answers); break; default: Sums(s, r, answers); break; }
        }

        private void Curves(Sketch s, TaylorResult r, bool answers)
        {
            var (lo, hi) = r.Index < 2 ? (-2.2, 2.2) : r.Index == 2 ? (-2.0, 10.0) : r.Index == 3 ? (-4.0, 3.0) : (-4.0, 6.0);
            var c = s.Chart(-2.35, -1.0, 4.7, 2.6, -3, 3, lo, hi); c.Axes(); c.Ticks(new[] { -3.0, 0, 3 }, new[] { lo, hi }, x => Num.Plain(x));
            if (!double.IsInfinity(r.Series.Radius)) foreach (var x in new[] { -1.0, 1 }) s.Line(c.X(x), -1.0, c.X(x), 1.6, Tone.Cell);
            if (r.Index == 4) { c.Curve(r.Series.F, Tone.Orange, 0.035, 200, -3, 0.999); c.Curve(r.Series.F, Tone.Orange, 0.035, 200, 1.001, 3); } else c.Curve(r.Series.F, Tone.Orange, 0.035, 240);
            if (answers) { c.Curve(x => r.Series.Polynomial(r.Degree, x), Tone.Sky, 0.028, 240, name: "Polynomial"); if (r.Exists) c.Dot(r.X, r.Exact, Tone.Orange); c.Dot(r.X, r.Approx, Tone.Sky); }
            s.Line(c.X(r.X), -1.0, c.X(r.X), 1.6, Tone.Mark, 0.012);
            s.Text("f(x) = " + r.Series.Name, -2.4, 1.84, 0.18, Tone.Orange, -1, 2.3); s.Text(Text("board.x") + " " + N(r.X), 2.4, 1.84, 0.18, Tone.Mark, 1, 2.2);
            s.Text("P(x) = " + (answers ? Formula(r.Index, System.Math.Min(r.Degree, 7)) + (r.Degree > 7 ? " …" : "") : "?"), 0, -1.42, 0.19, Tone.Sky, 0, 5.2);
            s.Text(answers ? ResultText(r).Split('\n')[0] : "?", 0, -1.8, 0.19, Tone.Green, 0, 5.2);
        }

        private void Terms(Sketch s, TaylorResult r, bool answers)
        {
            s.Text("f(x) = " + r.Series.Name + "　　x = " + N(r.X), 0, 1.84, 0.19, Tone.Orange, 0, 5);
            s.Text(Text("board.degree"), -2.2, 1.55, 0.15, Tone.Faint, 0, 0.8); s.Text(Text("board.term"), -1.0, 1.55, 0.15, Tone.Faint, 0, 1.5); s.Text(Text("board.sum"), 0.65, 1.55, 0.15, Tone.Faint, 0, 1.6); s.Text(Text("board.error"), 2.05, 1.55, 0.15, Tone.Faint, 0, 1.2);
            for (var k = 0; k <= MaxDegree; k++)
            {
                double y = 1.3 - 0.235 * k; var on = k <= r.Degree; var show = on && (answers || k < r.Degree); var tone = k == r.Degree ? Tone.Blue : Tone.Cell;
                s.Cell(k.ToString(), -2.2, y, 0.7, 0.225, tone, 0.14); s.Cell(show ? Num.Sig(r.Series.Term(k, r.X), 5) : on ? "?" : "", -1.0, y, 1.6, 0.225, tone, 0.14); s.Cell(show ? N(r.Series.Polynomial(k, r.X)) : on ? "?" : "", 0.65, y, 1.6, 0.225, tone, 0.14); s.Cell(!on ? "" : !show ? "?" : r.Exists ? Num.Sig(r.Series.Error(k, r.X), 3) : "−", 2.05, y, 1.1, 0.225, tone, 0.14, Tone.Mark);
            }
            s.Text(Text("board.exact") + "  " + (r.Exists ? N(r.Exact) : Text("board.none")), -2.4, -1.42, 0.18, Tone.Orange, -1, 2.4); s.Text(Text("board.bound") + "  " + (!answers ? "?" : double.IsNaN(r.Bound) ? Text("board.none") : Num.Sig(r.Bound, 3)), 2.5, -1.42, 0.18, Tone.Sky, 1, 2.4);
            s.Text(Text("board.always"), 0, -1.8, 0.15, Tone.Faint, 0, 5.2);
        }

        private void Sums(Sketch s, TaylorResult r, bool answers)
        {
            var sums = Enumerable.Range(0, r.Degree + 1).Select(n => r.Series.Polynomial(n, r.X)).ToArray(); var near = r.Exists ? r.Exact : 0;
            // 大きく外れても枠に入る範囲（はみ出した点は、枠の端に矢印で示す）
            const double reach = 6; double lo = near - reach, hi = near + reach;
            var c = s.Chart(-2.3, -0.75, 4.65, 2.2, -0.5, MaxDegree + 0.5, lo, hi); c.Axes(Text("board.degree")); c.Ticks(Enumerable.Range(0, 6).Select(i => 2.0 * i), new[] { lo, hi }, x => Num.Sig(x, 3));
            if (r.Exists) { c.Line(-0.5, r.Exact, MaxDegree + 0.5, r.Exact, Tone.Orange, 0.025, "Exact"); }
            for (var n = 0; n < sums.Length; n++)
            {
                if (!answers && n > 0) break;
                if (c.Inside(n, sums[n])) c.Dot(n, sums[n], Tone.Sky); else { var up = sums[n] > hi; var y = up ? 1.45 : -0.75; s.Arrow(c.X(n), y - (up ? 0.3 : -0.3), c.X(n), y, Tone.Red); }
            }
            s.Text("f(x) = " + r.Series.Name + "　　x = " + N(r.X), 0, 1.84, 0.19, Tone.Orange, 0, 5); s.Text(Text("board.radius") + "  " + (double.IsInfinity(r.Series.Radius) ? Text("board.everywhere") : "1"), 0, -1.32, 0.18, Tone.Faint, 0, 5);
            s.Text(answers ? ResultText(r).Split('\n')[0] : "?", 0, -1.72, 0.22, answers && !r.Series.Converges(r.X) ? Tone.Red : Tone.Green, 0, 5.2);
        }

        protected override string Keys => @"step.formula:n,p step.value:x,y step.exact:f,y step.undefined step.error:e step.bound:n,e step.everywhere step.inside step.outside result.converges result.diverges result.error:p,e result.undefined:p plot.now.mark plot.error plot.error.line plot.error.bound
            board.x board.degree board.term board.sum board.error board.exact board.none board.bound board.always board.radius board.everywhere choice.up choice.same choice.down choice.converges choice.diverges choice.novalue fact.error:x fact.sum:x";

        private static TaylorResult R(object r) => (TaylorResult)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string E(double x) => Fill("fact.error", "x", Num.Sig(x, 3));
                return new[]
                {
                    new Change("degree", v => With(v, "n", v["n"] > 8 ? v["n"] - 2 : v["n"] + 2), r => R(r).Error, E, v => R(ResultOf(v)).Exists && v["x"] != 0, Moves, (a, b) => Move(R(a).Error, R(b).Error)),
                    new Change("empty", v => With(v, "func", 0, "n", v["n"] % 2 == 0 ? v["n"] - 1 : v["n"] + 1), r => R(r).Error, E, v => v["mode"] < 2 && v["func"] == 0 && v["n"] > 0 && v["x"] != 0, Moves, (a, b) => Move(R(a).Error, R(b).Error)),
                    new Change("nearer", v => With(v, "x", v["x"] / 2), r => R(r).Error, E, v => v["mode"] < 2 && v["x"] >= 2 && R(ResultOf(v)).Exists, Moves, (a, b) => Move(R(a).Error, R(b).Error)),
                    new Change("range", v => With(v, "func", v["func"] < 3 ? 3 : v["func"], "x", v["x"] > 10 ? 5 : 15), r => R(r).Approx, x => Fill("fact.sum", "x", N(x)), Mode(2), new[] { "converges", "diverges" }, (a, b) => R(b).Series.Converges(R(b).X) ? "converges" : "diverges"),
                    new Change("whole", v => With(v, "func", v["func"] < 2 ? 2 : 0), r => R(r).Approx, x => Fill("fact.sum", "x", N(x)), Mode(2), new[] { "converges", "diverges" }, (a, b) => R(b).Series.Converges(R(b).X) ? "converges" : "diverges"),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("value", "f,n,x", "factorial,sign,short"), ("bound", "n,x,m", "power,small,nofact"), ("first", "n,x", "last,zero,sum"), ("range", "f,x", "wrong"), ("geometric", "n,x", "shift,nodivide,value"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            string P(double x) => Num.Plain(x);
            double F(int n) { double r = 1; for (var i = 2; i <= n; i++) r *= i; return r; }
            switch (kind)
            {
                case "value":
                {
                    var f = rng.Next(0, 4); int n = f == 0 ? 3 : f == 1 ? 4 : rng.Next(2, 4); double x = Pick(rng, 5, 10, 20) / 10.0; var t = Taylor.All[f];
                    double none = 0, plus = 0; for (var k = 0; k <= n; k++) { var c = t.Coefficient(k); none += System.Math.Sign(c) * System.Math.Pow(x, k); plus += System.Math.Abs(c) * System.Math.Pow(x, k); }
                    // ln(1 + x) の間違いは、分母を階乗にするもの。e^x には符号の間違いが無いので、次の項まで足したものを使う
                    if (f == 3) { none = 0; for (var k = 1; k <= n; k++) none += (k % 2 == 1 ? 1 : -1) * System.Math.Pow(x, k) / F(k); }
                    var wrong = new List<(string, double)> { ("factorial", none) }; if (f != 2) wrong.Add(("sign", plus)); wrong.Add(("short", t.Polynomial(n - (f < 2 ? 2 : 1), x)));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.value.prompt", "f", t.Name, "n", P(n), "x", P(x)), null, t.Polynomial(n, x), y => Num.Sig(y, 5), wrong, new[] { "P(x) = " + Formula(f, n), "P(" + P(x) + ") = " + Num.Sig(t.Polynomial(n, x), 5) });
                }
                case "bound":
                {
                    int n = rng.Next(1, 5), m = Pick(rng, 2, 3, 5); double x = Pick(rng, 2, 3, 4, 5, 6) / 10.0, right = m * System.Math.Pow(x, n + 1) / F(n + 1);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.bound.prompt", "n", P(n), "x", P(x), "m", P(m)), null, right, y => Num.Sig(y, 4), new[] { ("power", m * System.Math.Pow(x, n) / F(n)), ("small", right / m), ("nofact", right * F(n + 1)) }, new[] { m + " × " + P(x) + "^" + (n + 1) + " / " + P(F(n + 1)) + " = " + Num.Sig(right, 4) });
                }
                case "first":
                {
                    int n = Pick(rng, 1, 3, 5); double x = Pick(rng, 5, 8, 10) / 10.0; double T(int k) => System.Math.Pow(x, k) / F(k);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.first.prompt", "n", P(n), "x", P(x)), null, T(n + 2), y => Num.Sig(y, 4), new[] { ("last", T(n)), ("zero", T(n + 1)), ("sum", T(n + 2) + T(n + 4)) }, new[] { P(x) + "^" + (n + 2) + " / " + (n + 2) + "! = " + Num.Sig(T(n + 2), 4) });
                }
                case "range":
                {
                    var f = rng.Next(0, 5); double x = f < 3 ? rng.Next(2, 10) * (rng.Next(0, 2) == 0 ? 1 : -1) : f == 3 ? Pick(rng, -9, -5, 5, 9, 10, 11, 15, 20, 30) / 10.0 : Pick(rng, -20, -15, -10, -9, -5, 5, 9, 15, 20, 30) / 10.0;
                    var ids = new[] { "converges", "diverges", "novalue" }; var right = Taylor.All[f].Converges(x) ? "converges" : "diverges";
                    return ChoiceQuestion(kind, seed, Fill("exercise.range.prompt", "f", Taylor.All[f].Name, "x", P(x)), null, ids, right, new[] { Text(f < 3 ? "step.everywhere.text" : right == "converges" ? "step.inside.text" : "step.outside.text") }, ids.Where(i => i != right).ToDictionary(i => i, i => "wrong"));
                }
                default:
                {
                    int n = rng.Next(2, 6); double x = Pick(rng, -5, 2, 4, 5, 8) / 10.0, right = System.Math.Pow(System.Math.Abs(x), n + 1) / (1 - x);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.geometric.prompt", "n", P(n), "x", P(x)), null, right, y => Num.Sig(y, 4), new[] { ("shift", System.Math.Pow(System.Math.Abs(x), n) / (1 - x)), ("nodivide", System.Math.Pow(System.Math.Abs(x), n + 1)), ("value", 1 / (1 - x)) }, new[] { "|" + P(x) + "|^" + (n + 1) + " / (1 − " + (x < 0 ? "(" + P(x) + ")" : P(x)) + ") = " + Num.Sig(right, 4) });
                }
            }
        }
    }

    /// <summary>「テイラー展開と近似」の計算結果。</summary>
    public sealed class TaylorResult
    {
        public TaylorResult(IReadOnlyDictionary<string, int> v) { Mode = v["mode"]; Index = v["func"]; Series = Taylor.All[Index]; Degree = v["n"]; X = v["x"] / 10.0; Exact = Series.F(X); Approx = Series.Polynomial(Degree, X); Bound = Series.Bound(Degree, X); }
        public int Mode { get; }
        public int Index { get; }
        public Taylor Series { get; }
        public int Degree { get; }
        public double X { get; }
        public double Exact { get; }
        /// <summary>元の関数に、この x での値があるか。</summary>
        public bool Exists => !double.IsNaN(Exact);
        public double Approx { get; }
        public double Error => Exists ? System.Math.Abs(Exact - Approx) : 0;
        public double Bound { get; }
    }
}
