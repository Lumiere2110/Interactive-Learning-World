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
    /// <summary>「多変数関数と偏微分」。勾配と方向微分・接平面・停留点の判定。設計：docs/S9_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class PartialLesson : SketchLesson
    {
        public const string IdText = "math.calculus.partial";
        public static readonly Surface[] Surfaces = { Surface.Saddle, Surface.Hill, Surface.Product, Surface.Waves, Surface.Bowl };
        /// <summary>停留点の例：曲面と、その場所。</summary>
        public static readonly (Surface f, double x, double y, string at)[] Spots =
        {
            (Surface.Saddle, 0, 0, "(0, 0)"), (Surface.Hill, 0, 0, "(0, 0)"), (Surface.Bowl, 0, 0, "(0, 0)"), (Surface.Product, 0, 0, "(0, 0)"), (Surface.Waves, System.Math.PI / 2, 0, "(π/2, 0)"), (Surface.Waves, -System.Math.PI / 2, 0, "(−π/2, 0)"), (Surface.Waves, 0, System.Math.PI / 2, "(0, π/2)"),
            (Surface.FlatBowl, 0, 0, "(0, 0)"), (Surface.Cubic, 0, 0, "(0, 0)"),
        };

        public PartialLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3), LabField.Option("func", "input", 5), Tenth("x", 20), Tenth("y", 20), new LabField("angle", "input", 0, 23, x => x * 15 + "°") { BigStep = 3 }, Tenth("dx", 10), Tenth("dy", 10), LabField.Option("spot", "input", 9),
        }) { }

        private static LabField Tenth(string id, int max) => new LabField(id, "input", -max, max, x => Num.Plain(x / 10.0)) { BigStep = 5 };

        public override bool Uses(string f, IReadOnlyDictionary<string, int> v)
        {
            if (f == "mode") return true;
            switch (v["mode"]) { case 0: return f == "func" || f == "x" || f == "y" || f == "angle"; case 1: return f == "func" || f == "x" || f == "y" || f == "dx" || f == "dy"; default: return f == "spot"; }
        }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "func", 4, "x", 10, "y", 5, "angle", 2, "dx", 6, "dy", 4, "spot", 0);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("bowl", Base), new LabPreset("saddle", With(Base, "func", 0, "x", 10, "y", 5)), new LabPreset("hill", With(Base, "func", 1, "x", -8, "y", 5, "angle", 0)), new LabPreset("plane", With(Base, "mode", 1)), new LabPreset("close", With(Base, "mode", 1, "func", 1, "x", 5, "y", 5, "dx", 4, "dy", -2)),
            new LabPreset("kind", With(Base, "mode", 2)), new LabPreset("peak", With(Base, "mode", 2, "spot", 4)), new LabPreset("unknown", With(Base, "mode", 2, "spot", 7)),
        };

        private static string N(double x) => Num.Sig(System.Math.Abs(x) < 1e-12 ? 0 : x, 6);
        private static string KindOf(PartialResult r) { switch (r.Kind) { case CriticalKind.Maximum: return "max"; case CriticalKind.Minimum: return "min"; case CriticalKind.Saddle: return "saddle"; default: return "unknown"; } }

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new PartialResult(v);
            var steps = new List<CalculationStep>();
            switch (r.Mode)
            {
                case 0:
                    steps.Add(Step("gradient", "a", N(r.Gradient.x), "b", N(r.Gradient.y))); steps.Add(Step("length", "x", N(r.Length))); if (r.Length > 1e-9) steps.Add(Step("steepest", "a", Num.Sig(r.SteepestDegrees, 4))); else steps.Add(Step("level")); steps.Add(Step("directional", "a", N(r.Gradient.x), "b", N(r.Gradient.y), "t", r.Degrees.ToString(), "x", N(r.Slope)));
                    break;
                case 1:
                    steps.Add(Step("height", "x", N(r.Height))); steps.Add(Step("gradient", "a", N(r.Gradient.x), "b", N(r.Gradient.y))); steps.Add(Step("plane", "z", N(r.Height), "a", N(r.Gradient.x), "b", N(r.Gradient.y), "p", N(r.Dx), "q", N(r.Dy), "x", N(r.Plane))); steps.Add(Step("actual", "x", N(r.Actual), "e", Num.Sig(r.Error, 3)));
                    break;
                default:
                    steps.Add(Step("stationary")); steps.Add(Step("second", "a", N(r.Second.xx), "b", N(r.Second.xy), "c", N(r.Second.yy))); steps.Add(Step("hessian", "a", N(r.Second.xx), "b", N(r.Second.xy), "c", N(r.Second.yy), "h", N(r.Hessian))); steps.Add(Step(KindOf(r)));
                    break;
            }
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (PartialResult)result;
            return r.Mode == 0 ? Fill("result.gradient", "a", N(r.Gradient.x), "b", N(r.Gradient.y), "x", N(r.Length), "s", N(r.Slope)) : r.Mode == 1 ? Fill("result.plane", "x", N(r.Plane), "y", N(r.Actual), "e", Num.Sig(r.Error, 3)) : Fill("result." + KindOf(r), "h", N(r.Hessian));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (PartialResult)result;
            if (r.Mode == 0 && r.Length > 1e-9) { Func<double, double> f = t => r.Surface.Directional(r.X, r.Y, t * System.Math.PI / 180); return new[] { Plot("turn", 0, 360, new[] { -r.Length, r.Length }, new[] { PlotSeries.Of(Text("plot.turn.line"), f, 0, 360) }, new PlotMarker(r.Degrees, r.Slope, Now)) }; }
            if (r.Mode == 1 && (r.Dx != 0 || r.Dy != 0))
            {
                Func<double, double> real = t => r.Surface.F(r.X + r.Dx * t, r.Y + r.Dy * t), flat = t => r.Surface.Tangent(r.X, r.Y, r.Dx * t, r.Dy * t);
                return new[] { Plot("walk", 0, 2, Enumerable.Range(0, 21).SelectMany(i => new[] { real(i / 10.0), flat(i / 10.0) }), new[] { PlotSeries.Of(Text("plot.walk.real"), real, 0, 2), PlotSeries.Of(Text("plot.walk.flat"), flat, 0, 2, dashed: true) }, new PlotMarker(1, r.Actual, Now)) };
            }
            return new PlotData[0];
        }

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (PartialResult)result; var f = r.Surface; var range = f.Range;
            var samples = Enumerable.Range(0, 441).Select(i => f.F(-range + range * (i % 21) / 10, -range + range * (i / 21) / 10)).ToArray(); double lo = samples.Min(), hi = samples.Max();
            // 左：斜め上から見た曲面
            const double cx = -1.38, cy = 0.5; var k = 1.2 / (2 * range * 0.71);
            (double, double) P(double x, double y, double z) => (cx + (x * 0.906 - y * 0.423) * k, cy - (x * 0.178 + y * 0.381) * k + ((z - lo) / (hi - lo) - 0.5) * 1.05);
            for (var i = 0; i <= 12; i++)
            {
                var u = -range + range * i / 6; var edge = i == 0 || i == 12;
                s.Path(Enumerable.Range(0, 25).Select(j => { var w = -range + range * j / 12; return P(u, w, f.F(u, w)); }), edge ? Tone.Sky : Tone.Faint, 0.012); s.Path(Enumerable.Range(0, 25).Select(j => { var w = -range + range * j / 12; return P(w, u, f.F(w, u)); }), edge ? Tone.Sky : Tone.Faint, 0.012);
            }
            var here = P(r.X, r.Y, r.Height);
            if (r.Mode == 1 && answers)
            {
                double w = range * 0.28; var corners = new[] { (-w, -w), (w, -w), (w, w), (-w, w), (-w, -w) }.Select(d => P(r.X + d.Item1, r.Y + d.Item2, f.Tangent(r.X, r.Y, d.Item1, d.Item2))).ToArray();
                // 急な所では、板の角が黒板の外へ出る。その分だけ小さく描く
                double Fit(double q, double c0, double low, double high) => q > high ? (high - c0) / (q - c0) : q < low ? (low - c0) / (q - c0) : 1;
                var scale = corners.Min(q => System.Math.Min(Fit(q.Item1, here.Item1, -2.7, -0.05), Fit(q.Item2, here.Item2, -0.75, 1.62))); s.Path(corners.Select(q => (here.Item1 + (q.Item1 - here.Item1) * scale, here.Item2 + (q.Item2 - here.Item2) * scale)), Tone.Green, 0.03, name: "Plane");
            }
            s.Disc(here.Item1, here.Item2, 0.06, Tone.Mark);
            // 右：等高線
            var c = s.Chart(0.25, -0.65, 2.1, 2.1, -range, range, -range, range); c.Ticks(new[] { -range, 0, range }, new[] { -range, range }, x => Num.Plain(x)); s.Frame(1.3, 0.4, 2.1, 2.1, Tone.Faint);
            var step = (hi - lo) / 10; for (var i = 1; i < 10; i++) foreach (var line in f.Contour(lo + step * i, 24)) c.Points(line, i < 5 ? Tone.Sky : i == 5 ? Tone.Ink : Tone.Orange, 0.015);
            c.Dot(r.X, r.Y, Tone.Mark);
            double px = c.X(r.X), py = c.Y(r.Y);
            s.Text("z = " + f.Name, -1.38, 1.84, 0.19, Tone.Orange, 0, 2.6); s.Text(Text("board.contour"), 1.3, 1.62, 0.16, Tone.Faint, 0, 2.6);
            if (r.Mode == 0)
            {
                s.Arrow(px, py, px + 0.42 * System.Math.Cos(r.Angle), py + 0.42 * System.Math.Sin(r.Angle), Tone.Sky, 0.025);
                if (answers && r.Length > 1e-9) { var len = 0.2 + 0.22 * System.Math.Min(1, r.Length / 4); s.Arrow(px, py, px + len * r.Gradient.x / r.Length, py + len * r.Gradient.y / r.Length, Tone.Red, 0.035, "Gradient"); }
                s.Text("∇f = " + (answers ? "(" + N(r.Gradient.x) + ", " + N(r.Gradient.y) + ")" : "(?, ?)") + "　　|∇f| = " + (answers ? N(r.Length) : "?"), 0, -1.35, 0.2, Tone.Red, 0, 5.2); s.Text(Fill("board.toward", "a", r.Degrees.ToString()) + "  " + (answers ? N(r.Slope) : "?"), 0, -1.76, 0.21, Tone.Sky, 0, 5.2);
            }
            else if (r.Mode == 1)
            {
                double tx = r.X + r.Dx, ty = r.Y + r.Dy; if (c.Inside(tx, ty)) { if (r.Dx != 0 || r.Dy != 0) s.Arrow(px, py, c.X(tx), c.Y(ty), Tone.Sky, 0.022); c.Dot(tx, ty, Tone.Sky); }
                s.Text(Text("board.plane") + "  " + (answers ? N(r.Plane) : "?"), -1.35, -1.35, 0.2, Tone.Green, 0, 2.6); s.Text(Text("board.actual") + "  " + (answers ? N(r.Actual) : "?"), 1.35, -1.35, 0.2, Tone.Orange, 0, 2.6); s.Text(Text("board.error") + "  " + (answers ? Num.Sig(r.Error, 3) : "?"), 0, -1.78, 0.2, Tone.Mark, 0, 5);
            }
            else
            {
                s.Text(Text("board.spot") + " " + r.At, 0, -1.02, 0.17, Tone.Mark, 0, 5); s.Text(Fill("board.second", "a", N(r.Second.xx), "b", N(r.Second.xy), "c", N(r.Second.yy)), 0, -1.35, 0.18, Tone.Ink, 0, 5.3); s.Text("H = " + (answers ? N(r.Hessian) + "　　" + Text("choice." + KindOf(r)) : "?"), 0, -1.76, 0.23, r.Kind == CriticalKind.Unknown && answers ? Tone.Red : Tone.Green, 0, 5.2);
            }
        }

        protected override string Keys => @"step.gradient:a,b step.length:x step.steepest:a step.level step.directional:a,b,t,x step.height:x step.plane:z,a,b,p,q,x step.actual:x,e step.stationary step.second:a,b,c step.hessian:a,b,c,h step.max step.min step.saddle step.unknown
            result.gradient:a,b,x,s result.plane:x,y,e result.max:h result.min:h result.saddle:h result.unknown:h plot.now.mark plot.turn plot.turn.line plot.walk plot.walk.real plot.walk.flat board.contour board.toward:a board.plane board.actual board.error board.spot board.second:a,b,c
            choice.up choice.same choice.down choice.plus choice.zero choice.minus choice.max choice.min choice.saddle choice.unknown fact.slope:x fact.length:x fact.error:x fact.hessian:x";

        private static PartialResult R(object r) => (PartialResult)r;
        private static string Sign(double x) => System.Math.Abs(x) < 1e-9 ? "zero" : x > 0 ? "plus" : "minus";
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string S(double x) => Fill("fact.slope", "x", N(x));
                return new[]
                {
                    new Change("opposite", v => With(v, "angle", (v["angle"] + 12) % 24), r => R(r).Slope, S, Mode(0), new[] { "plus", "zero", "minus" }, (a, b) => Sign(R(b).Slope)),
                    new Change("along", v => With(v, "func", 4, "x", 10, "y", 10, "angle", v["angle"] == 9 ? 3 : 9), r => R(r).Slope, S, Mode(0), new[] { "plus", "zero", "minus" }, (a, b) => Sign(R(b).Slope)),
                    new Change("outward", v => With(v, "x", v["x"] >= 0 ? v["x"] + 5 : v["x"] - 5), r => R(r).Length, x => Fill("fact.length", "x", N(x)), v => v["mode"] == 0 && System.Math.Abs(v["x"]) <= 15, Moves, (a, b) => Move(R(a).Length, R(b).Length)),
                    new Change("nearer", v => With(v, "dx", v["dx"] / 2, "dy", v["dy"] / 2), r => R(r).Error, x => Fill("fact.error", "x", Num.Sig(x, 3)), v => v["mode"] == 1 && System.Math.Abs(v["dx"]) >= 2 && System.Math.Abs(v["dy"]) >= 2, Moves, (a, b) => Move(R(a).Error, R(b).Error)),
                    new Change("kind", v => With(v, "spot", (v["spot"] + 1) % 9), r => R(r).Hessian, x => Fill("fact.hessian", "x", N(x)), Mode(2), new[] { "max", "min", "saddle", "unknown" }, (a, b) => KindOf(R(b))),
                    new Change("waves", v => With(v, "spot", v["spot"] == 5 ? 6 : 5), r => R(r).Hessian, x => Fill("fact.hessian", "x", N(x)), Mode(2), new[] { "max", "min", "saddle", "unknown" }, (a, b) => KindOf(R(b))),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("length", "p,q,a,b", "sum,value,half"), ("directional", "a,b,t", "swap,plain,size"), ("plane", "z,p,q,dx,dy", "base,flip,swap"), ("angle", "a,b", "swap,back,contour"), ("kind", "a,b,c", "wrong"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            string P(double x) => Num.Plain(x);
            string F(double x) => Num.Sig(x, 4);
            switch (kind)
            {
                case "length":
                {
                    int p = rng.Next(1, 5), q = rng.Next(1, 5), a = NonZero(rng, 4), b = NonZero(rng, 4); double x = 2 * p * a, y = 2 * q * b;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.length.prompt", "p", p == 1 ? "" : P(p), "q", q == 1 ? "" : P(q), "a", P(a), "b", P(b)), null, System.Math.Sqrt(x * x + y * y), F, new[] { ("sum", System.Math.Abs(x) + System.Math.Abs(y)), ("value", p * a * a + q * b * (double)b), ("half", System.Math.Sqrt(x * x + y * y) / 2) }, new[] { "∇f = (" + P(x) + ", " + P(y) + ")", "√(" + P(x * x) + " + " + P(y * y) + ") = " + F(System.Math.Sqrt(x * x + y * y)) });
                }
                case "directional":
                {
                    int a = NonZero(rng, 9), b = NonZero(rng, 9), t = Pick(rng, 30, 60, 120, 150); var w = t * System.Math.PI / 180; double right = a * System.Math.Cos(w) + b * System.Math.Sin(w);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.directional.prompt", "a", P(a), "b", P(b), "t", P(t)), null, right, F, new[] { ("swap", a * System.Math.Sin(w) + b * System.Math.Cos(w)), ("plain", a + b), ("size", System.Math.Sqrt(a * a + b * b)) }, new[] { P(a) + " × " + F(System.Math.Cos(w)) + " + (" + P(b) + ") × " + F(System.Math.Sin(w)) + " = " + F(right) });
                }
                case "plane":
                {
                    int z = rng.Next(1, 10), p = NonZero(rng, 6), q = NonZero(rng, 6); double dx = NonZero(rng, 4) / 10.0, dy = NonZero(rng, 4) / 10.0;
                    while (p == q) q = NonZero(rng, 6);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.plane.prompt", "z", P(z), "p", P(p), "q", P(q), "dx", P(dx), "dy", P(dy)), null, z + p * dx + q * dy, P, new[] { ("base", p * dx + q * dy), ("flip", z - p * dx - q * dy), ("swap", z + q * dx + p * dy) }, new[] { z + " + (" + P(p) + ") × (" + P(dx) + ") + (" + P(q) + ") × (" + P(dy) + ") = " + P(z + p * dx + q * dy) });
                }
                case "angle":
                {
                    int a = NonZero(rng, 9), b = NonZero(rng, 9); while (System.Math.Abs(a) == System.Math.Abs(b)) b = NonZero(rng, 9);
                    double D(double y, double x) => (System.Math.Atan2(y, x) * 180 / System.Math.PI + 360) % 360; var right = D(b, a);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.angle.prompt", "a", P(a), "b", P(b)), null, right, x => F(x) + "°", new[] { ("swap", D(a, b)), ("back", (right + 180) % 360), ("contour", (right + 90) % 360) }, new[] { "∇f = (" + P(a) + ", " + P(b) + ")", "tan θ = " + P(b) + " / " + P(a) });
                }
                default:
                {
                    var ids = new[] { "max", "min", "saddle", "unknown" }; var right = Pick(rng, 0, 1, 2, 3); int a, b, c;
                    if (right == 3) { a = NonZero(rng, 4); b = Pick(rng, 2, 4) * System.Math.Sign(a); if (b * b % a != 0) b = a; c = b * b / a; }
                    else do { a = NonZero(rng, 9); b = rng.Next(-4, 5); c = NonZero(rng, 9); } while ((int)Surface.Classify(a, b, c) != right);
                    return ChoiceQuestion(kind, seed, Fill("exercise.kind.prompt", "a", P(a), "b", P(b), "c", P(c)), null, ids, ids[right], new[] { "H = " + P(a) + " × " + "(" + P(c) + ") − (" + P(b) + ")^2 = " + P(a * c - b * b), Text("step." + ids[right] + ".text") }, ids.Where(i => i != ids[right]).ToDictionary(i => i, i => "wrong"));
                }
            }
        }
    }

    /// <summary>「多変数関数と偏微分」の計算結果。</summary>
    public sealed class PartialResult
    {
        public PartialResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"]; var spot = PartialLesson.Spots[v["spot"]]; At = spot.at; Surface = Mode == 2 ? spot.f : PartialLesson.Surfaces[v["func"]]; X = Mode == 2 ? spot.x : v["x"] / 10.0; Y = Mode == 2 ? spot.y : v["y"] / 10.0;
            Degrees = v["angle"] * 15; Dx = v["dx"] / 10.0; Dy = v["dy"] / 10.0; Height = Surface.F(X, Y); Gradient = Surface.Gradient(X, Y); Second = Surface.Second(X, Y);
        }

        public int Mode { get; }
        public string At { get; }
        public Surface Surface { get; }
        public double X { get; }
        public double Y { get; }
        public double Height { get; }
        public (double x, double y) Gradient { get; }
        public double Length => System.Math.Sqrt(Gradient.x * Gradient.x + Gradient.y * Gradient.y);
        public double SteepestDegrees => (System.Math.Atan2(Gradient.y, Gradient.x) * 180 / System.Math.PI + 360) % 360;
        public int Degrees { get; }
        public double Angle => Degrees * System.Math.PI / 180;
        public double Slope => Surface.Directional(X, Y, Angle);

        public double Dx { get; }
        public double Dy { get; }
        public double Plane => Surface.Tangent(X, Y, Dx, Dy);
        public double Actual => Surface.F(X + Dx, Y + Dy);
        public double Error { get { var e = System.Math.Abs(Plane - Actual); return e < 1e-13 ? 0 : e; } }

        public (double xx, double xy, double yy) Second { get; }
        public double Hessian => Surface.Hessian(Second.xx, Second.xy, Second.yy);
        public CriticalKind Kind => Surface.Classify(Second.xx, Second.xy, Second.yy);
    }
}
