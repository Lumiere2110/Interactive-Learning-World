using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Eng.Electronics;
using ILW.Plots;
using ILW.Sketches;

namespace ILW.Lessons.Eng.Electric
{
    /// <summary>「半導体とダイオード」。電圧と電流の関係・動作点・半波整流・全波整流・平滑。設計：docs/S7_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class DiodeLesson : SketchLesson
    {
        public const string IdText = "eng.semiconductor.diode";

        public DiodeLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3), new LabField("v", "setup", -50, 50, x => V(x / 10.0)) { BigStep = 10 }, new LabField("r", "setup", 1, 100, x => Quantity.Si(x * 10, "Ω")) { BigStep = 10 },
            new LabField("vp", "setup", 1, 20, x => x + " V"), LabField.Option("f", "setup", 2), new LabField("rl", "setup", 1, 100, x => Quantity.Si(x * 100, "Ω")) { BigStep = 10 },
            new LabField("c", "setup", 0, 200, x => x * 10 + " μF") { BigStep = 10 },
        }) { }

        private static string V(double x) => Quantity.Si(x, "V");
        private static string A(double x) => (x != 0 && System.Math.Abs(x) < 1e-12 ? "約 " : "") + Quantity.Si(x, "A");
        public override bool Uses(string f, IReadOnlyDictionary<string, int> v) => f == "mode" || (v["mode"] == 0) == (f == "v" || f == "r");

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "v", 50, "r", 43, "vp", 10, "f", 0, "rl", 10, "c", 0);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("forward", Base), new LabPreset("low", With(Base, "v", 4)), new LabPreset("reverse", With(Base, "v", -50)), new LabPreset("half", With(Base, "mode", 1)),
            new LabPreset("smooth", With(Base, "mode", 1, "c", 47)), new LabPreset("full", With(Base, "mode", 2)), new LabPreset("bridge", With(Base, "mode", 2, "c", 100)),
        };

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new DiodeResult(v);
            if (r.Mode == 0)
                return (r, new[]
                {
                    Step("line", "v", V(r.Source), "r", Quantity.Si(r.R, "Ω"), "i", A(System.Math.Abs(r.Source) / r.R)), Step("shockley", "vd", V(r.Vd), "i", A(r.Id)),
                    Step("share", "vd", V(r.Vd), "vr", V(r.Id * r.R), "v", V(r.Source)), Step(r.Source > Diode.Drop ? "approx" : "off", "i", A(System.Math.Max(0, (r.Source - Diode.Drop) / r.R))),
                });
            var m = r.Rectifier;
            var steps = new List<CalculationStep> { Step("top", "vp", V(m.Peak), "n", r.Mode + " 個", "d", V(m.Drop), "top", V(m.Top)) };
            if (m.Top <= 0) steps.Add(Step("none"));
            else if (m.Farad > 0)
            {
                steps.Add(Step("discharge", "tau", Quantity.Si(m.Load * m.Farad, "s"), "f", m.RippleHertz + " Hz", "t", Quantity.Si(1 / m.RippleHertz, "s")));
                steps.Add(Step("ripple", "low", V(m.Bottom), "x", V(m.Ripple), "a", V(m.Estimate)));
            }
            else steps.Add(Step("bare", "f", m.RippleHertz + " Hz"));
            steps.Add(Step("mean", "x", V(m.Average()), "i", A(m.Average() / m.Load)));
            steps.Add(Step("inverse", "x", V(m.PeakInverse)));
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (DiodeResult)result;
            if (r.Mode == 0) return Fill(r.Source > Diode.Drop ? "result.on" : r.Source < 0 ? "result.reverse" : "result.small", "vd", V(r.Vd), "i", A(r.Id));
            return Fill("result.rectifier", "top", V(r.Rectifier.Top), "ripple", V(r.Rectifier.Ripple), "mean", V(r.Rectifier.Average()));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (DiodeResult)result;
            if (r.Mode == 0)
            {
                // 電流を対数で見ると直線になる（順方向だけ）
                return new[] { new PlotData(Text("plot.log.title"), new PlotAxis(Text("plot.log.x"), 0.1, 0.9), new PlotAxis(Text("plot.log.y"), -12, 2),
                    new[] { PlotSeries.Of(Text("plot.log.line"), x => System.Math.Log10(Diode.Current(x)), 0.1, 0.9) }, r.Vd >= 0.1 ? new[] { new PlotMarker(r.Vd, System.Math.Log10(r.Id), Now) } : null) };
            }
            var m = r.Rectifier;
            double Ripple(double c) => new Rectifier(m.Full, m.Peak, m.Hertz, m.Load, c * 1e-6).Ripple;
            return new[] { Plot("ripple", 0, 2000, new[] { 0, System.Math.Max(m.Top, 0.1) }, new[] { PlotSeries.Of(Text("plot.ripple.exact"), Ripple, 0, 2000),
                PlotSeries.Of(Text("plot.ripple.estimate"), c => c < 1 ? double.NaN : new Rectifier(m.Full, m.Peak, m.Hertz, m.Load, c * 1e-6).Estimate, 1, 2000, dashed: true, count: 400) },
                new PlotMarker(m.Farad * 1e6, m.Ripple, Now)) };
        }

        public override void Draw(Sketch s, object result, bool answers)
        {
            var r = (DiodeResult)result;
            if (r.Mode == 0) DrawCurve(s, r, answers); else DrawRectifier(s, r, answers);
        }

        private void DrawCurve(Sketch s, DiodeResult r, bool answers)
        {
            const double l = -2.35, m = -0.75, t = 1.2, b = -0.9;
            s.Battery(l, b, l, t, Tone.Mark);
            s.Text(V(r.Source), l + 0.22, 0.5, 0.18, Tone.Mark, -1, 0.7);
            s.Resistor(l, t, m, t, Tone.Ink);
            s.Text(Quantity.Si(r.R, "Ω"), (l + m) / 2, t + 0.28, 0.18);
            s.Diode(m, t, m, b, Tone.Orange);
            s.Wire(Tone.Ink, (l, b), (m, b));
            s.Text(Text("board.diode"), m, t + 0.28, 0.16, Tone.Orange, 0, 0.9);
            s.Text(answers ? V(r.Vd) : "?", m - 0.18, -0.25, 0.18, Tone.Orange, 1, 0.8);
            s.Text(answers ? "I = " + A(r.Id) : "I = ?", (l + m) / 2, b - 0.3, 0.19, Tone.Sky, 0, 1.8);
            if (answers && r.Id > 1e-9) s.Arrow(-1.95, t - 0.25, -1.15, t - 0.25, Tone.Sky);
            var forward = r.Source > 0;
            // 順方向は 0〜1 V、逆方向は電源の電圧まで
            double top = forward ? System.Math.Max(r.Source / r.R * 1.15, 1e-3) : 1e-3, x0 = forward ? 0 : System.Math.Min(r.Source * 1.1, -0.5), x1 = forward ? System.Math.Max(1, r.Source * 1.05) : 0.9;
            var (scale, unit) = Quantity.Axis(top, "A");
            var c = s.Chart(0.35, -1.25, 2.1, 2.75, x0, x1, forward ? 0 : -top * 0.3, top);
            c.Axes(Text("board.vd"), Text("board.id").Replace("{unit}", unit));
            if (forward) c.Line(0, r.Source / r.R, r.Source, 0, Tone.Mark, 0.025, "Load");
            c.Curve(Diode.Current, Tone.Orange, 0.035, 600);
            if (forward) c.Ticks(new[] { 0, x1 / 2, x1 }, new[] { 0, top / 2, top }, x => Quantity.Plain(x > 0.1 * top * scale ? x : x * scale, "0.##"));
            if (answers) c.Dot(r.Vd, r.Id, Tone.Sky, name: "Point");
            s.Text(Text(forward ? "board.load" : "board.block"), 1.4, -1.82, 0.16, forward ? Tone.Mark : Tone.Faint, 0, 2.5);
        }

        private void DrawRectifier(Sketch s, DiodeResult r, bool answers)
        {
            var m = r.Rectifier;
            const double l = -2.3, t = 1.6, b = 0.35, load = 1.75, cap = 1.0;
            s.AcSource(l, b, l, t, Tone.Sky);
            if (m.Full)
            {
                // ブリッジ：左右が交流、上が＋、下が−。電流の通る 2 個を色で示す（電源の上が正のとき）
                double x = -0.75, y = (t + b) / 2, d = 0.55;
                s.Wire(Tone.Ink, (l, t), (-1.6, t), (-1.6, y), (x - d, y));
                s.Wire(Tone.Ink, (l, b), (l, b - 0.13), (0.05, b - 0.13), (0.05, y), (x + d, y));
                s.Diode(x - d, y, x, y + d, Tone.Orange); s.Diode(x + d, y, x, y + d, Tone.Ink);
                s.Diode(x, y - d, x - d, y, Tone.Ink); s.Diode(x, y - d, x + d, y, Tone.Orange);
                s.Wire(Tone.Ink, (x, y + d), (x, t), (load, t));
                s.Wire(Tone.Ink, (x, y - d), (x, b + 0.02), (load, b + 0.02));
            }
            else { s.Diode(l, t, 0.2, t, Tone.Orange); s.Wire(Tone.Ink, (0.2, t), (load, t)); s.Wire(Tone.Ink, (l, b), (load, b)); }
            s.Resistor(load, m.Full ? b + 0.02 : b, load, t, Tone.Ink);
            s.Text(Quantity.Si(m.Load, "Ω"), load + 0.18, (t + b) / 2, 0.16, Tone.Ink, -1, 0.75);
            if (m.Farad > 0) { s.Capacitor(cap, m.Full ? b + 0.02 : b, cap, t, Tone.Green); s.Text(Quantity.Plain(m.Farad * 1e6, "0") + " μF", cap - 0.28, (t + b) / 2 - 0.22, 0.15, Tone.Green, 1, 0.66); }
            s.Text(V(m.Peak) + "  " + m.Hertz + " Hz", l - 0.35, t + 0.26, 0.16, Tone.Sky, -1, 1.7);
            // 波形（2 周期）
            const double left = -2.45, width = 4.9;
            var c = s.Chart(left, -1.7, width, 1.5, 0, 4 * System.Math.PI, -m.Peak * 1.05, m.Peak * 1.05);
            c.Axes();
            c.Curve(m.Source, Tone.Sky, 0.02, 240);
            if (answers)
            {
                c.Curve(m.Output, Tone.Orange, 0.04, 480, name: "Output");
                if (m.Farad > 0 && m.Top > 0) c.Line(0, m.Bottom, 4 * System.Math.PI, m.Bottom, Tone.Mark, 0.012);
            }
            s.Text(Text("board.waves"), left, -0.06, 0.15, Tone.Faint, -1, 2.6);
            s.Text(answers ? Text("board.ripple").Replace("{x}", V(m.Ripple)) : Text("board.ripple").Replace("{x}", "?"), left + width, -0.06, 0.16, Tone.Mark, 1, 2.2);
            s.Text(Text(m.Full ? "board.two" : "board.one"), 0, -1.88, 0.15, Tone.Orange, 0, 4.9);
        }

        protected override string Keys => @"result.on:vd,i result.reverse:vd,i result.small:vd,i result.rectifier:top,ripple,mean step.line:v,r,i step.shockley:vd,i step.share:vd,vr,v step.approx:i step.off step.top:vp,n,d,top step.none
            step.discharge:tau,f,t step.ripple:low,x,a step.bare:f step.mean:x,i step.inverse:x plot.now.mark plot.log plot.log.line plot.ripple plot.ripple.exact plot.ripple.estimate
            choice.up choice.same choice.down choice.on choice.off choice.tiny choice.little choice.half choice.twice board.diode board.vd board.id:unit board.load board.block board.waves board.ripple:x board.one board.two ask.half ask.full";

        private static DiodeResult R(object r) => (DiodeResult)r;
        protected override IReadOnlyList<Change> ChangeList => new[]
        {
            new Change("source", v => With(v, "v", System.Math.Min(50, v["v"] + 10)), r => R(r).Id, x => "I = " + A(x), v => v["mode"] == 0 && v["v"] >= 4 && v["v"] < 50, Moves, (a, b) => Move(R(a).Id, R(b).Id)),
            new Change("double", v => With(v, "r", v["r"] * 2), r => R(r).Vd, x => "V_D = " + V(x), v => v["mode"] == 0 && v["v"] > 20, new[] { "half", "little", "twice" }, (a, b) => "little"),
            new Change("flip", v => With(v, "v", -v["v"]), r => R(r).Id, x => "I = " + A(x), v => v["mode"] == 0 && System.Math.Abs(v["v"]) >= 10, new[] { "on", "off" }, (a, b) => R(b).Id > 1e-6 ? "on" : "off"),
            new Change("addc", v => With(v, "c", 100), r => R(r).Rectifier.Ripple, x => Text("board.ripple").Replace("{x}", V(x)), v => v["mode"] > 0 && v["c"] < 50, Moves, (a, b) => Move(R(a).Rectifier.Ripple, R(b).Rectifier.Ripple)),
            new Change("load", v => With(v, "rl", v["rl"] / 2), r => R(r).Rectifier.Ripple, x => Text("board.ripple").Replace("{x}", V(x)), v => v["mode"] > 0 && v["c"] > 0, Moves, (a, b) => Move(R(a).Rectifier.Ripple, R(b).Rectifier.Ripple)),
            new Change("tofull", v => With(v, "mode", 2), r => R(r).Rectifier.Top, x => V(x), v => v["mode"] == 1, Moves, (a, b) => Move(R(a).Rectifier.Top, R(b).Rectifier.Top)),
            new Change("fullripple", v => With(v, "mode", 1), r => R(r).Rectifier.Ripple, x => Text("board.ripple").Replace("{x}", V(x)), v => v["mode"] == 2 && v["c"] > 0, Moves, (a, b) => Move(R(a).Rectifier.Ripple, R(b).Rectifier.Ripple)),
        };

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("current", "v,r", "nodrop,plus,drop"), ("state", "v", "reversed,small,over"), ("peak", "kind,vp", "none,other,add"), ("ripple", "kind,i,f,c", "other,unit,root"), ("frequency", "kind,f", "same,twice,half"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            var full = rng.Next(0, 2) == 0;
            var name = Text(full ? "ask.full" : "ask.half");
            switch (kind)
            {
                case "current":
                {
                    int v = rng.Next(2, 21), r = Pick(rng, 100, 220, 330, 470, 1000, 2200);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.current.prompt", "v", v + " V", "r", Quantity.Si(r, "Ω")), null, (v - 0.7) / r, A, new[] { ("nodrop", v / (double)r), ("plus", (v + 0.7) / r), ("drop", 0.7 / r) },
                        new[] { V(v - 0.7) + " ÷ " + Quantity.Si(r, "Ω") + " = " + A((v - 0.7) / r) });
                }
                case "state":
                {
                    var v = Pick(rng, -12, -9, -5, -3, 3, 5, 9, 12, 0);
                    var tenth = v == 0 ? Pick(rng, 1, 2, 3) : 0;
                    var correct = v > 0 ? "on" : v < 0 ? "off" : "tiny";
                    var all = new Dictionary<string, string> { ["on"] = v < 0 ? "reversed" : "small", ["off"] = "over", ["tiny"] = v < 0 ? "reversed" : "over" };
                    return ChoiceQuestion(kind, seed, Fill("exercise.state.prompt", "v", V(v + tenth / 10.0)), null, new[] { "on", "tiny", "off" }, correct, new[] { Text("exercise.state.hint2") }, all.Where(x => x.Key != correct).ToDictionary(x => x.Key, x => x.Value));
                }
                case "peak":
                {
                    int vp = rng.Next(3, 21);
                    double d = full ? 1.4 : 0.7;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.peak.prompt", "kind", name, "vp", vp + " V"), null, vp - d, V, new[] { ("none", (double)vp), ("other", vp - 2.1 + d), ("add", vp + d) }, new[] { vp + " − " + Quantity.Plain(d) + " = " + V(vp - d) });
                }
                case "ripple":
                {
                    int ma = rng.Next(1, 21) * 5, c = Pick(rng, 220, 470, 1000, 2200), f = Pick(rng, 50, 60);
                    double g = full ? 2 * f : f, x = ma * 1e-3 / (g * c * 1e-6);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.ripple.prompt", "kind", name, "i", ma + " mA", "f", f + " Hz", "c", c + " μF"), null, x, V, new[] { ("other", full ? 2 * x : x / 2), ("unit", x * 1000), ("root", x / 10) },
                        new[] { "f = " + g + " Hz", Quantity.Plain(ma / 1000.0) + " ÷ (" + g + " × " + Quantity.Plain(c * 1e-6, "0.######") + ") = " + V(x) });
                }
                default:
                {
                    var f = rng.Next(8, 25) * 5;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.frequency.prompt", "kind", name, "f", f + " Hz"), null, full ? 2 * f : f, x => Quantity.Plain(x) + " Hz", full ? new[] { ("same", (double)f), ("half", f / 2.0) } : new[] { ("twice", 2.0 * f), ("half", f / 2.0) }, new[] { Text("exercise.frequency.hint2") });
                }
            }
        }
    }

    /// <summary>「半導体とダイオード」の計算結果。</summary>
    public sealed class DiodeResult
    {
        public DiodeResult(IReadOnlyDictionary<string, int> v)
        {
            Mode = v["mode"];
            Source = v["v"] / 10.0; R = v["r"] * 10;
            Vd = Diode.Operating(Source, R); Id = Diode.Current(Vd);
            if (Mode > 0) Rectifier = new Rectifier(Mode == 2, v["vp"], v["f"] == 0 ? 50 : 60, v["rl"] * 100, v["c"] * 10e-6);
        }

        public int Mode { get; }
        public double Source { get; }
        public double R { get; }
        public double Vd { get; }
        public double Id { get; }
        public Rectifier Rectifier { get; }
    }
}
