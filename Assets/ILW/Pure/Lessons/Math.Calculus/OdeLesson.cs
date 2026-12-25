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
    /// <summary>「常微分方程式」。方向の場と解・減衰する振動・オイラー法と RK4。設計：docs/S9_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class OdeLesson : SketchLesson
    {
        public const string IdText = "math.calculus.ode";
        /// <summary>落ち着く値と、環境の限界。</summary>
        public const double Goal = 10;
        public const double Span1 = 5, Span2 = 10, Span3 = 6;

        public OdeLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3), LabField.Option("eq", "input", 3), Tenth("k", 1, 30), new LabField("y0", "input", 0, 15, x => x.ToString()) { BigStep = 3 }, new LabField("w", "input", 1, 4, x => x.ToString()), Tenth("g", 0, 40), Tenth("t", 0, 100), new LabField("h", "input", 1, 30, x => Num.Plain(x / 20.0)) { BigStep = 5 },
        }) { }

        private static LabField Tenth(string id, int min, int max) => new LabField(id, "input", min, max, x => Num.Plain(x / 10.0)) { BigStep = 5 };

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            switch (v["mode"]) { case 0: return f == "eq" || f == "k" || f == "y0" || f == "t"; case 1: return f == "w" || f == "g" || f == "t"; default: return f == "k" || f == "h"; }
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "eq", 1, "k", 10, "y0", 0, "w", 2, "g", 4, "t", 10, "h", 10);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("relax", Base), new LabPreset("decay", With(Base, "eq", 0, "y0", 10)), new LabPreset("logistic", With(Base, "eq", 2, "y0", 1, "t", 20)), new LabPreset("weak", With(Base, "mode", 1)), new LabPreset("critical", With(Base, "mode", 1, "g", 20)), new LabPreset("strong", With(Base, "mode", 1, "g", 40)),
            new LabPreset("euler", With(Base, "mode", 2, "k", 10)), new LabPreset("blowup", With(Base, "mode", 2, "k", 20, "h", 24)),
        };

        private static string N(double x) => Num.Sig(System.Math.Abs(x) < 1e-12 ? 0 : x, 6);

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new OdeResult(v);
            var steps = new List<CalculationStep>();
            switch (r.Mode)
            {
                case 0:
                    steps.Add(Step("solution" + r.Equation, "k", N(r.K), "y", N(r.Start))); steps.Add(Step("value", "t", N(r.Time), "y", N(r.Value))); steps.Add(Step("slope", "y", N(r.Value), "x", N(r.Slope(r.Value))));
                    if (r.Equation == 0) steps.Add(Step("half", "t", N(System.Math.Log(2) / r.K))); else if (r.Equation == 2) steps.Add(Step("fastest", "x", N(r.K * Goal / 4)));
                    break;
                case 1:
                    steps.Add(Step("roots", "g", N(r.Gamma), "w", N(r.Omega), "d", N(r.Gamma * r.Gamma - r.Omega * r.Omega))); steps.Add(r.Kind < 0 ? Step("weak", "w", N(System.Math.Sqrt(r.Omega * r.Omega - r.Gamma * r.Gamma))) : Step(r.Kind == 0 ? "critical" : "strong")); steps.Add(Step("state", "t", N(r.Time), "x", N(r.Position), "v", N(r.Velocity)));
                    break;
                default:
                    steps.Add(Step("factors", "e", N(1 - r.K * r.H), "r", N(r.RungeFactor), "x", N(System.Math.Exp(-r.K * r.H)))); steps.Add(Step("last", "n", (r.Euler.Count - 1).ToString(), "e", N(r.Euler.Last()), "r", N(r.Runge.Last()), "x", N(r.TrueLast))); steps.Add(Step(r.Behaviour, "h", N(2 / r.K)));
                    break;
            }
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (OdeResult)result;
            if (r.Mode == 0) return Fill("result.value", "t", N(r.Time), "y", N(r.Value));
            if (r.Mode == 1) return Fill(r.Kind < 0 ? r.Gamma == 0 ? "result.free" : "result.weak" : r.Kind == 0 ? "result.critical" : "result.strong", "x", N(r.Position));
            return Fill("result." + r.Behaviour, "e", Num.Sig(r.EulerError, 3), "r", Num.Sig(r.RungeError, 3));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (OdeResult)result;
            if (r.Mode == 0) return new[] { new PlotData(Text("plot.rate.title"), new PlotAxis(Text("plot.rate.x"), 0, 15), PlotAxis.Covering(Text("plot.rate.y"), Enumerable.Range(0, 31).Select(i => r.Slope(i / 2.0)).Concat(new[] { 0.0 })), new[] { PlotSeries.Of("dy/dt", r.Slope, 0, 15), PlotSeries.Of("0", x => 0, 0, 15, dashed: true) }, new[] { new PlotMarker(r.Value, r.Slope(r.Value), Now) }) };
            if (r.Mode == 1) { var points = Enumerable.Range(0, 201).Select(i => { var (x, v) = Ode.Oscillator(r.Gamma, r.Omega, 1, 0, Span2 * i / 200); return (x, v); }).ToArray(); return new[] { new PlotData(Text("plot.phase.title"), PlotAxis.Covering(Text("plot.phase.x"), points.Select(p => p.x).Concat(new[] { -0.2, 1.05 })), PlotAxis.Covering(Text("plot.phase.y"), points.Select(p => p.v).Concat(new[] { 0.2 })), new[] { new PlotSeries(Text("plot.phase.line"), points) }, new[] { new PlotMarker(r.Position, r.Velocity, Now) }) }; }
            return new PlotData[0];
        }

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (OdeResult)result;
            switch (r.Mode) { case 0: Field(s, r, answers); break; case 1: Swing(s, r, answers); break; default: Methods(s, r, answers); break; }
        }

        private void Field(Sketch s, OdeResult r, bool answers)
        {
            const double left = -2.2, bottom = -1.2, width = 4.6, height = 2.8;
            var c = s.Chart(left, bottom, width, height, 0, Span1, 0, 15); c.Axes("t", "y"); c.Ticks(new[] { 0.0, 1, 2, 3, 4, 5 }, new[] { 5.0, 10, 15 }, x => Num.Plain(x));
            // 方向の場：画面の上の傾きに直して、同じ長さの短い線で描く
            for (var i = 0; i < 13; i++) for (var j = 0; j <= 10; j++)
            {
                double t = (i + 0.5) * Span1 / 13, y = j * 1.5, dx = width / Span1, dy = r.Slope(y) * height / 15, len = System.Math.Sqrt(dx * dx + dy * dy), a = 0.1 * dx / len, b = 0.1 * dy / len;
                double px = c.X(t), py = c.Y(y); if (py + b > bottom + height + 0.02 || py - b < bottom - 0.02 || py - System.Math.Abs(b) < bottom - 0.02 || py + System.Math.Abs(b) > bottom + height + 0.02) continue; s.Line(px - a, py - b, px + a, py + b, Tone.Faint, 0.014);
            }
            if (r.Equation > 0) c.Line(0, Goal, Span1, Goal, Tone.Green, 0.015);
            c.Dot(0, r.Start, Tone.Mark); if (answers) { c.Curve(r.ValueAt, Tone.Orange, 0.04); c.Dot(r.Time, r.Value, Tone.Sky); }
            s.Text(Text("board.eq" + r.Equation) + "　　k = " + N(r.K), 0, 1.84, 0.2, Tone.Orange, 0, 5.2); s.Text("y(" + N(r.Time) + ") = " + (answers ? N(r.Value) : "?"), 0, -1.75, 0.23, Tone.Sky, 0, 5);
        }

        private void Swing(Sketch s, OdeResult r, bool answers)
        {
            var c = s.Chart(-2.2, -0.35, 4.6, 1.95, 0, Span2, -1.1, 1.1); c.Axes("t", "x"); c.Ticks(new[] { 5.0, 10 }, new[] { -1.0, 1 }, x => Num.Plain(x));
            if (answers) { c.Curve(t => Ode.Oscillator(r.Gamma, r.Omega, 1, 0, t).x, Tone.Orange, 0.035, 300); if (r.Kind < 0 && r.Gamma > 0) { var top = r.Omega / System.Math.Sqrt(r.Omega * r.Omega - r.Gamma * r.Gamma); c.Curve(t => { var y = top * System.Math.Exp(-r.Gamma * t); return y > 1.1 ? double.NaN : y; }, Tone.Faint, 0.015, 300); c.Curve(t => { var y = -top * System.Math.Exp(-r.Gamma * t); return y < -1.1 ? double.NaN : y; }, Tone.Faint, 0.015, 300); } c.Dot(r.Time, r.Position, Tone.Sky); } else c.Dot(0, 1, Tone.Mark);
            s.Text("x'' + 2γx' + ω^2 x = 0　　γ = " + N(r.Gamma) + "、ω = " + N(r.Omega), 0, 1.84, 0.18, Tone.Orange, 0, 5.3);
            // ばねと、おもり
            var x = answers ? r.Position : 1; const double wall = -2.4, rest = -0.1, y0 = -1.05; double at = rest + 1.5 * x; s.Box(wall, y0, 0.1, 0.6, Tone.Ink); s.Line(-2.35, -1.36, 2.4, -1.36, Tone.Faint);
            var spring = Enumerable.Range(0, 25).Select(i => (wall + 0.05 + (at - 0.22 - wall - 0.05) * i / 24, y0 + (i == 0 || i == 24 ? 0 : i % 2 == 0 ? 0.1 : -0.1))).ToArray(); s.Path(spring, Tone.Sky, 0.02); s.Box(at, y0, 0.44, 0.44, Tone.Blue); s.Line(rest, -1.5, rest, -1.3, Tone.Green);
            s.Text(Text("board.rest"), rest, -1.6, 0.13, Tone.Green); s.Text(answers ? ResultText(r).Split('\n')[0] : "?", 0, -1.86, 0.19, Tone.Green, 0, 5.2);
        }

        private void Methods(Sketch s, OdeResult r, bool answers)
        {
            var c = s.Chart(-2.2, -0.62, 4.6, 2.2, 0, Span3, -1.6, 1.6); c.Axes("t", "y"); c.Ticks(new[] { 2.0, 4, 6 }, new[] { -1.0, 1 }, x => Num.Plain(x)); c.Curve(t => System.Math.Exp(-r.K * t), Tone.Orange, 0.035);
            if (answers)
            {
                void Go(IReadOnlyList<double> ys, Tone tone, string name) { var ps = ys.Select((y, i) => (i * r.H, y)).TakeWhile(p => System.Math.Abs(p.y) <= 1.6).ToArray(); if (ps.Length > 1) c.Points(ps, tone, 0.02, name); if (ps.Length <= 30) foreach (var p in ps) c.Dot(p.Item1, p.y, tone); }
                Go(r.Runge, Tone.Mark, "RungeKutta"); Go(r.Euler, Tone.Sky, "Euler");
            }
            s.Text("y' = −k y　　k = " + N(r.K) + "、h = " + N(r.H), 0, 1.84, 0.2, Tone.Orange, 0, 5);
            s.Text(Text("board.factor"), -2.55, -1.12, 0.15, Tone.Faint, -1, 1); s.Text(Text("board.euler") + "  " + (answers ? Num.Sig(1 - r.K * r.H, 4) : "?"), -0.98, -1.12, 0.16, Tone.Sky, 0, 1.15); s.Text("RK4  " + (answers ? Num.Sig(r.RungeFactor, 4) : "?"), 0.32, -1.12, 0.16, Tone.Mark, 0, 1.15); s.Text(Text("board.true") + "  " + Num.Sig(System.Math.Exp(-r.K * r.H), 4), 2.2, -1.12, 0.16, Tone.Orange, 1, 1.25);
            s.Text(answers ? Text("step." + r.Behaviour + ".title") : "?", 0, -1.5, 0.24, answers && r.Behaviour == "grows" ? Tone.Red : Tone.Green, 0, 5.2); s.Text(Text("board.border") + "  h = 2/k = " + N(2 / r.K), 0, -1.85, 0.17, Tone.Faint, 0, 5);
        }

        protected override string Keys => @"step.solution0:k,y step.solution1:k,y step.solution2:k,y step.value:t,y step.slope:y,x step.half:t step.fastest:x step.roots:g,w,d step.weak:w step.critical step.strong step.state:t,x,v step.factors:e,r,x step.last:n,e,r,x step.smooth:h step.flips:h step.grows:h
            result.value:t,y result.free:x result.weak:x result.critical:x result.strong:x result.smooth:e,r result.flips:e,r result.grows:e,r plot.now.mark plot.rate plot.phase plot.phase.line
            board.eq0 board.eq1 board.eq2 board.rest board.factor board.euler board.true board.border choice.up choice.same choice.down choice.crosses choice.stays choice.settles choice.explodes fact.value:x fact.error:x";

        private static OdeResult R(object r) => (OdeResult)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string V(double x) => Fill("fact.value", "x", N(x));
                string E(double x) => Fill("fact.error", "x", Num.Sig(x, 3));
                return new[]
                {
                    new Change("faster", v => With(v, "k", v["k"] + 5), r => R(r).Value, V, v => v["mode"] == 0 && v["k"] <= 25 && v["t"] > 0, Moves, (a, b) => Move(R(a).Value, R(b).Value, 1e-6)),
                    new Change("begin", v => With(v, "eq", 1, "y0", v["y0"] == 10 ? 15 : 10), r => R(r).Value, V, v => v["mode"] == 0 && v["t"] > 0, Moves, (a, b) => Move(R(b).Start, R(b).Value, 1e-9)),
                    new Change("damp", v => With(v, "g", v["g"] < 10 * v["w"] ? 10 * v["w"] : 2), r => R(r).Gamma, x => "γ = " + N(x), Mode(1), new[] { "crosses", "stays" }, (a, b) => R(b).Kind < 0 ? "crosses" : "stays"),
                    new Change("step", v => With(v, "h", v["k"] * v["h"] > 400 ? 200 / v["k"] : System.Math.Min(30, 440 / v["k"] + 1)), r => R(r).EulerError, E, v => v["mode"] == 2 && v["k"] >= 15, new[] { "settles", "explodes" }, (a, b) => R(b).Behaviour == "grows" ? "explodes" : "settles"),
                    new Change("halve", v => With(v, "h", v["h"] / 2), r => R(r).EulerError, E, v => v["mode"] == 2 && v["h"] % 2 == 0 && v["k"] * v["h"] <= 200, Moves, (a, b) => Move(R(a).EulerError, R(b).EulerError)),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("relax", "a,y,k,t", "zero,minus,decay"), ("logistic", "r,k", "start,half,full"), ("omega", "b,c", "whole,natural,squared"), ("euler", "k,h,y", "once,plus,line"), ("limit", "k", "half,double,time"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            string P(double x) => Num.Plain(x);
            string F(double x) => Num.Sig(x, 4);
            switch (kind)
            {
                case "relax":
                {
                    int a = 10 * rng.Next(2, 11), y = 10 * rng.Next(1, 11); double k = Pick(rng, 1, 2, 5) / 10.0; var t = rng.Next(1, 6);
                    while (y == a) y = 10 * rng.Next(1, 11);
                    var e = System.Math.Exp(-k * t);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.relax.prompt", "a", P(a), "y", P(y), "k", P(k), "t", P(t)), null, a + (y - a) * e, F, new[] { ("zero", a * (1 - e)), ("minus", a - (y - a) * e), ("decay", y * e) }, new[] { a + " + (" + y + " − " + a + ") × e^(−" + P(k * t) + ") = " + F(a + (y - a) * e) });
                }
                case "logistic":
                {
                    double r = rng.Next(1, 10) / 10.0; int k = 100 * rng.Next(1, 11); var y = k / 10;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.logistic.prompt", "r", P(r), "k", P(k)), null, r * k / 4, P, new[] { ("start", r * y * 0.9), ("half", r * k / 2), ("full", r * k) }, new[] { "y = K/2 = " + P(k / 2.0), P(r) + " × " + P(k / 2.0) + " × 1/2 = " + P(r * k / 4) });
                }
                case "omega":
                {
                    int b = 2 * rng.Next(1, 5), half = b / 2, c = half * half + rng.Next(1, 20); var right = System.Math.Sqrt(c - half * half);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.omega.prompt", "b", P(b), "c", P(c)), null, right, F, new[] { ("natural", System.Math.Sqrt(c)), ("whole", c > b * b ? System.Math.Sqrt(c - b * b) : System.Math.Sqrt(c + b * b)), ("squared", right == 1 ? 2.0 : right * right) }, new[] { "γ = " + half + "、ω^2 = " + c, "√(" + c + " − " + half * half + ") = " + F(right) });
                }
                case "euler":
                {
                    int k = rng.Next(1, 5), y = 10 * rng.Next(1, 11); double h = Pick(rng, 1, 2, 3, 4) / 10.0;
                    while (System.Math.Abs(1 - k * h) < 1e-9 || 1 - 2 * k * h == 0) h = Pick(rng, 1, 2, 3) / 10.0;
                    double g = 1 - k * h;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.euler.prompt", "k", P(k), "h", P(h), "y", P(y)), null, g * g * y, F, new[] { ("once", g * y), ("plus", (1 + k * h) * (1 + k * h) * y), ("line", (1 - 2 * k * h) * y) }, new[] { "1 − " + k + " × " + P(h) + " = " + P(g), "(" + P(g) + ")^2 × " + y + " = " + F(g * g * y) });
                }
                default:
                {
                    var k = Pick(rng, 2, 4, 5, 8, 10, 16, 20, 25, 40, 50);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.limit.prompt", "k", P(k)), null, 2.0 / k, F, new[] { ("half", 1.0 / k), ("double", 4.0 / k), ("time", k / 2.0) }, new[] { "1 − kh = −1", "h = 2 / " + k + " = " + F(2.0 / k) });
                }
            }
        }
    }

    /// <summary>「常微分方程式」の計算結果。</summary>
    public sealed class OdeResult
    {
        public OdeResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"]; Equation = v["eq"]; K = v["k"] / 10.0; Start = v["y0"]; Time = System.Math.Min(v["t"] / 10.0, Mode == 0 ? OdeLesson.Span1 : OdeLesson.Span2); Value = ValueAt(Time);
            Omega = v["w"]; Gamma = v["g"] / 10.0; Kind = v["g"].CompareTo(10 * v["w"]); (Position, Velocity) = Ode.Oscillator(Gamma, Omega, 1, 0, Time);
            H = v["h"] / 20.0; var n = (int)System.Math.Floor(OdeLesson.Span3 / H + 1e-9); Euler = Ode.Euler((t, y) => -K * y, 1, H, n); Runge = Ode.RungeKutta((t, y) => -K * y, 1, H, n); RungeFactor = Runge[1]; TrueLast = System.Math.Exp(-K * H * n);
            // 境目の h = 2/k では、同じ大きさのまま往復する
            var kh = v["k"] * v["h"]; Behaviour = kh <= 200 ? "smooth" : kh <= 400 ? "flips" : "grows";
        }

        public int Mode { get; }
        /// <summary>0＝−ky、1＝k(A − y)、2＝ロジスティック。</summary>
        public int Equation { get; }
        public double K { get; }
        public double Start { get; }
        public double Time { get; }
        public double Value { get; }
        public double ValueAt(double t) => Equation == 0 ? Ode.Decay(K, Start, t) : Equation == 1 ? Ode.Relax(K, OdeLesson.Goal, Start, t) : Ode.Logistic(K, OdeLesson.Goal, Start, t);
        /// <summary>高さ y での傾き dy/dt。</summary>
        public double Slope(double y) => Equation == 0 ? -K * y : Equation == 1 ? K * (OdeLesson.Goal - y) : K * y * (1 - y / OdeLesson.Goal);

        public double Omega { get; }
        public double Gamma { get; }
        /// <summary>負＝弱い減衰、0＝臨界、正＝強い減衰。</summary>
        public int Kind { get; }
        public double Position { get; }
        public double Velocity { get; }

        public double H { get; }
        public IReadOnlyList<double> Euler { get; }
        public IReadOnlyList<double> Runge { get; }
        public double RungeFactor { get; }
        public double TrueLast { get; }
        /// <summary>計算した点での、正しい値との差の、いちばん大きいもの。</summary>
        public double EulerError => Largest(Euler);
        public double RungeError => Largest(Runge);
        private double Largest(IReadOnlyList<double> ys) => ys.Select((y, i) => System.Math.Abs(y - System.Math.Exp(-K * H * i))).Max();
        public string Behaviour { get; }
    }
}
