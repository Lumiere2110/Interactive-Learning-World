using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Eng.Signals;
using ILW.Plots;

namespace ILW.Lessons.Eng.Electric
{
    public enum ImpedanceCase { R, RL, RC, RLC }

    /// <summary>「交流回路とインピーダンス」。R・L・C の直列回路のフェーザ・波形・電力・共振。大きさは実効値。設計：docs/S7_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class ImpedanceLesson : LabLesson
    {
        public const string IdText = "eng.ac.impedance";
        private const double LowHertz = 10, HighHertz = 1000;

        public ImpedanceLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 4), new LabField("v", "setup", 1, 100, v => v + " V") { BigStep = 10 }, new LabField("f", "setup", 1, 100, v => v * 10 + " Hz"),
            new LabField("r", "setup", 1, 200, v => v + " Ω") { BigStep = 10 }, new LabField("l", "setup", 1, 200, v => v + " mH") { BigStep = 10 }, new LabField("c", "setup", 1, 200, v => v + " μF") { BigStep = 10 },
        }) { }

        /// <param name="tens">周波数（10 Hz 単位）。</param>
        public static IReadOnlyDictionary<string, int> Circuit(ImpedanceCase mode, int volts, int tens, int ohm, int milliHenry = 100, int microFarad = 100) => Set("mode", (int)mode, "v", volts, "f", tens, "r", ohm, "l", milliHenry, "c", microFarad);

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("resistor", Circuit(ImpedanceCase.R, 50, 5, 50)), new LabPreset("inductive", Circuit(ImpedanceCase.RL, 100, 5, 30, 127)), new LabPreset("capacitive", Circuit(ImpedanceCase.RC, 100, 5, 30, 127, 80)),
            new LabPreset("series", Circuit(ImpedanceCase.RLC, 100, 10, 30, 100, 100)), new LabPreset("resonance", Circuit(ImpedanceCase.RLC, 100, 5, 10, 101, 100)), new LabPreset("damped", Circuit(ImpedanceCase.RLC, 100, 5, 100, 101, 100)),
        };

        public override bool Uses(string id, IReadOnlyDictionary<string, int> v)
        {
            var mode = (ImpedanceCase)v["mode"];
            return id == "l" ? mode == ImpedanceCase.RL || mode == ImpedanceCase.RLC : id != "c" || mode == ImpedanceCase.RC || mode == ImpedanceCase.RLC;
        }

        private static string V(double x) => Quantity.Si(x, "V");
        private static string A(double x) => Quantity.Si(x, "A");
        private static string O(double x) => Quantity.Si(x, "Ω");

        /// <summary>電流の位相の言い方（遅れ・進み・同じ）。0.05° 未満は「同じ」とみなす。</summary>
        public static string PhaseKey(double phase) => System.Math.Abs(phase) * 180 / System.Math.PI < 0.05 ? "word.same" : phase > 0 ? "word.lag" : "word.lead";
        private string PhaseText(double phase) => Fill(PhaseKey(phase), "a", Quantity.Degrees(System.Math.Abs(phase)));

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new ImpedanceResult(v);
            var m = r.Model;
            CalculationStep Step(string key, params string[] a) => new CalculationStep(Text("step." + key + ".title"), Fill("step." + key + ".text", a));
            var steps = new List<CalculationStep> { Step("omega", "f", Quantity.Plain(m.Hertz), "w", Quantity.Plain(m.Omega, "0.0")) };
            var x = new List<string>();
            if (r.HasL) x.Add(Fill("step.reactance.l", "x", O(m.InductiveReactance)));
            if (r.HasC) x.Add(Fill("step.reactance.c", "x", O(m.CapacitiveReactance)));
            if (x.Count == 0) x.Add(Text("step.reactance.none"));
            steps.Add(new CalculationStep(Text("step.reactance.title"), string.Join("\n", x)));
            steps.Add(Step("impedance", "r", O(m.R), "x", O(m.Reactance), "z", O(m.Impedance), "i", A(m.Current)));
            steps.Add(Step("voltages", "vr", V(m.ResistorVoltage), "vl", V(m.InductorVoltage), "vc", V(m.CapacitorVoltage), "sum", V(m.ResistorVoltage + m.InductorVoltage + m.CapacitorVoltage), "v", V(m.Volts)));
            steps.Add(Step("power", "s", Quantity.Si(m.Apparent, "VA"), "p", Quantity.Si(m.Active, "W"), "q", Quantity.Si(m.Reactive, "var"), "pf", Quantity.Plain(m.PowerFactor, "0.000")));
            if (m.Resonance != null) steps.Add(Step("resonance", "f", Quantity.Si(m.Resonance.Value, "Hz"), "q", Quantity.Plain(m.Quality.Value, "0.00"), "b", Quantity.Si(m.Bandwidth.Value, "Hz")));
            if (m.Resonance > HighHertz || m.Resonance < LowHertz) steps.Add(new CalculationStep(Text("step.outside.title"), Text("step.outside.text")));
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var m = ((ImpedanceResult)result).Model;
            return Fill("result", "z", O(m.Impedance), "i", A(m.Current), "phase", PhaseText(m.Phase), "pf", Quantity.Plain(m.PowerFactor, "0.000"), "p", Quantity.Si(m.Active, "W"));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (ImpedanceResult)result;
            var m = r.Model;
            var period = 1 / m.Hertz;
            var (ts, tu) = Quantity.Axis(2 * period * 0.999, "s");
            double root = System.Math.Sqrt(2), end = 2 * period * ts;
            var (cs, cu) = Quantity.Axis(r.Peak, "A");
            var curve = PlotSeries.Of(Text("plot.curve.line"), f => m.At(f).Current * cs, LowHertz, HighHertz, true, 240);
            var points = curve.Points.ToList();
            // 鋭い山の頂上を落とさないように、共振周波数の点を必ず入れる
            if (m.Resonance is double top && top > LowHertz && top < HighHertz) { points.Add((top, m.At(top).Current * cs)); points = points.OrderBy(p => p.x).ToList(); }
            return new[]
            {
                new PlotData(Text("plot.wave.title"), new PlotAxis(Fill("plot.time", "unit", tu), 0, end), new PlotAxis(Text("plot.wave.y"), -1, 1),
                    new[] { PlotSeries.Of(Text("plot.wave.v"), t => m.VoltageAt(t / ts) / (root * m.Volts), 0, end), PlotSeries.Of(Text("plot.wave.i"), t => m.CurrentAt(t / ts) / (root * m.Current), 0, end) }),
                new PlotData(Text("plot.curve.title"), new PlotAxis(Text("plot.curve.x"), LowHertz, HighHertz, true), PlotAxis.Covering(Fill("plot.curve.y", "unit", cu), new[] { r.Peak * cs }),
                    new[] { new PlotSeries(curve.Name, points) }, new[] { new PlotMarker(m.Hertz, m.Current * cs, Text("plot.now")) }),
            };
        }

        protected override IEnumerable<string> TextKeys => new[]
        {
            "result:z,i,phase,pf,p", "word.lag:a", "word.lead:a", "word.same",
            "step.omega.title", "step.omega.text:f,w", "step.reactance.title", "step.reactance.l:x", "step.reactance.c:x", "step.reactance.none", "step.impedance.title", "step.impedance.text:r,x,z,i",
            "step.voltages.title", "step.voltages.text:vr,vl,vc,sum,v", "step.power.title", "step.power.text:s,p,q,pf", "step.resonance.title", "step.resonance.text:f,q,b", "step.outside.title", "step.outside.text",
            "plot.time:unit", "plot.wave.title", "plot.wave.y", "plot.wave.v", "plot.wave.i", "plot.curve.title", "plot.curve.x", "plot.curve.y:unit", "plot.curve.line", "plot.now",
            "choice.up", "choice.same", "choice.down", "choice.lag", "choice.lead", "choice.zero",
            "fact.xl:x", "fact.xc:x", "fact.power:x", "fact.current:x", "fact.factor:x", "fact.phase:x",
            "board.current", "board.source", "board.r", "board.l", "board.c", "ask.xl:l", "ask.xc:c", "ask.active", "ask.reactive",
        };

        private static SeriesImpedance M(object r) => ((ImpedanceResult)r).Model;
        private static readonly string[] Moves = { "up", "same", "down" }, Phases = { "lag", "lead", "zero" };

        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string Fact(string key, double x, string unit) => Fill("fact." + key, "x", Quantity.Si(x, unit));
                string Move(double a, double b) => System.Math.Abs(a - b) <= 1e-9 * System.Math.Abs(a) ? "same" : b > a ? "up" : "down";
                string Phase(double p) => PhaseKey(p) == "word.same" ? "zero" : p > 0 ? "lag" : "lead";
                bool L(IReadOnlyDictionary<string, int> v) => Uses("l", v);
                bool C(IReadOnlyDictionary<string, int> v) => Uses("c", v);
                Change Current(string key, System.Func<IReadOnlyDictionary<string, int>, IReadOnlyDictionary<string, int>> apply, System.Func<IReadOnlyDictionary<string, int>, bool> when) =>
                    new Change(key, apply, r => M(r).Current, x => Fact("current", x, "A"), when, Moves, (a, b) => Move(M(a).Current, M(b).Current));
                return new[]
                {
                    new Change("xl", "f", 2, r => M(r).InductiveReactance, x => Fact("xl", x, "Ω"), L), new Change("xc", "f", 2, r => M(r).CapacitiveReactance, x => Fact("xc", x, "Ω"), C),
                    new Change("power", "v", 2, r => M(r).Active, x => Fact("power", x, "W")), new Change("half", "v", 0.5, r => M(r).Active, x => Fact("power", x, "W")),
                    Current("flat", v => With(v, "f", v["f"] * 2), v => !L(v) && !C(v)), Current("higherl", v => With(v, "f", v["f"] * 2), v => L(v) && !C(v)), Current("higherc", v => With(v, "f", v["f"] * 2), v => C(v) && !L(v)),
                    Current("tune", v =>
                    {
                        var best = (int)System.Math.Round(M(ResultOf(v)).Resonance.Value / 10);
                        return best == v["f"] ? null : With(v, "f", best);
                    }, v => L(v) && C(v)),
                    new Change("factor", v => With(v, "r", v["r"] * 2), r => M(r).PowerFactor, x => Fill("fact.factor", "x", Quantity.Plain(x, "0.000")), v => L(v) || C(v), Moves, (a, b) => Move(M(a).PowerFactor, M(b).PowerFactor)),
                    new Change("high", v => v["f"] == 100 ? null : With(v, "f", 100), r => M(r).Phase, x => Fill("fact.phase", "x", Quantity.Degrees(x)), v => L(v) && C(v), Phases, (a, b) => Phase(M(b).Phase)),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("reactance", "part,f", "omega,inverse,unit"), ("impedance", "r,xl,xc", "sum,alladd,plus"), ("phase", "r,xl,xc", "reverse,none,some"), ("power", "v,i,pf,ask", "apparent,other,divide"), ("resonance", "l,c", "omega,noroot,half"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "reactance":
                {
                    var coil = rng.Next(0, 2) == 0;
                    int f = Pick(rng, 50, 60, 100, 200, 500), l = rng.Next(1, 21) * 10, c = rng.Next(1, 21) * 5;
                    double w = 2 * System.Math.PI * f, xl = w * l * 1e-3, xc = 1 / (w * c * 1e-6);
                    var correct = coil ? xl : xc;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.reactance.prompt", "part", coil ? Fill("ask.xl", "l", l + " mH") : Fill("ask.xc", "c", c + " μF"), "f", f + " Hz"), null, correct, x => O(x),
                        new[] { ("omega", coil ? f * l * 1e-3 : 1 / (f * c * 1e-6)), ("inverse", 1 / correct), ("unit", coil ? xl * 1000 : xc / 1000) },
                        new[] { "ω = 2π × " + f + " = " + Quantity.Plain(w, "0.0") + " rad/s", (coil ? "X_L = ω L = " : "X_C = 1 ÷ (ω C) = ") + O(correct) });
                }
                case "impedance":
                case "phase":
                {
                    var (a, b, h) = Triple(rng);
                    var sign = rng.Next(0, 2) == 0 ? 1 : -1;
                    var other = rng.Next(1, 40);
                    var zero = kind == "phase" && rng.Next(0, 4) == 0;
                    int xl = zero ? b : sign > 0 ? b + other : other, xc = zero ? b : sign > 0 ? other : b + other;
                    var prompt = Fill("exercise." + kind + ".prompt", "r", a + " Ω", "xl", xl + " Ω", "xc", xc + " Ω");
                    var difference = "X_L − X_C = " + xl + " − " + xc + " = " + Quantity.Plain(xl - xc) + " Ω";
                    if (kind == "impedance")
                        return ValueQuestion(kind, seed, rng, prompt, null, h, x => Quantity.Plain(x, "0.#") + " Ω", new[] { ("sum", a + b), ("alladd", (double)a + xl + xc), ("plus", System.Math.Sqrt((double)a * a + (double)(xl + xc) * (xl + xc))) },
                            new[] { difference, "Z = √(" + a + "^2 + " + b + "^2) = " + h + " Ω" });
                    var correct = zero ? "zero" : sign > 0 ? "lag" : "lead";
                    return ChoiceQuestion(kind, seed, prompt, null, Phases, correct, new[] { difference, Text("exercise.phase.hint3") },
                        Phases.Where(x => x != correct).ToDictionary(x => x, x => x == "zero" ? "none" : zero ? "some" : "reverse"));
                }
                case "power":
                {
                    var active = rng.Next(0, 2) == 0;
                    int v = rng.Next(1, 11) * 10, i = rng.Next(1, 11), pf = Pick(rng, 6, 8);
                    double s = v * i, p = s * pf / 10, q = s * (14 - pf) / 10, correct = active ? p : q;
                    string F(double x) => Quantity.Plain(x, "0.#") + (active ? " W" : " var");
                    return ValueQuestion(kind, seed, rng, Fill("exercise.power.prompt", "v", v + " V", "i", i + " A", "pf", "0." + pf, "ask", Text(active ? "ask.active" : "ask.reactive")), null, correct, F,
                        new[] { ("apparent", s), ("other", active ? q : p), ("divide", s * 10 / pf) },
                        new[] { "S = " + v + " × " + i + " = " + Quantity.Plain(s) + " VA", active ? "P = S cos φ = " + F(p) : "sin φ = √(1 − 0." + pf + "^2) = 0." + (14 - pf) + "、Q = S sin φ = " + F(q) });
                }
                default:
                {
                    int l = rng.Next(1, 21) * 10, c = rng.Next(1, 21) * 5;
                    double lc = l * 1e-3 * c * 1e-6, w = 1 / System.Math.Sqrt(lc), f = w / (2 * System.Math.PI);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.resonance.prompt", "l", l + " mH", "c", c + " μF"), null, f, x => Quantity.Si(x, "Hz"),
                        new[] { ("omega", w), ("noroot", 1 / (2 * System.Math.PI * lc)), ("half", f / 2) },
                        new[] { "ω_0 = 1 ÷ √(L C) = " + Quantity.Plain(w, "0.0") + " rad/s", "f_0 = ω_0 ÷ (2π) = " + Quantity.Si(f, "Hz") });
                }
            }
        }

        /// <summary>直角三角形になる整数の組（R、X、Z）。</summary>
        private static (int a, int b, int h) Triple(SeededRandom rng)
        {
            var (a, b, h) = new[] { (3, 4, 5), (4, 3, 5), (5, 12, 13), (12, 5, 13), (8, 15, 17), (15, 8, 17) }[rng.Next(0, 6)];
            var k = h == 5 ? rng.Next(2, 13) : rng.Next(1, 5);
            return (a * k, b * k, h * k);
        }
    }

    /// <summary>「交流回路とインピーダンス」の計算結果。</summary>
    public sealed class ImpedanceResult
    {
        public ImpedanceResult(IReadOnlyDictionary<string, int> v)
        {
            Case = (ImpedanceCase)v["mode"];
            Model = new SeriesImpedance(v["v"], v["f"] * 10, v["r"], HasL ? v["l"] * 1e-3 : 0, HasC ? v["c"] * 1e-6 : (double?)null);
            var ends = new[] { Model.At(10).Current, Model.At(1000).Current, Model.Current };
            Peak = Model.Resonance is double f && f >= 10 && f <= 1000 ? Model.At(f).Current : ends.Max();
        }

        public ImpedanceCase Case { get; }
        public SeriesImpedance Model { get; }
        public bool HasL => Case == ImpedanceCase.RL || Case == ImpedanceCase.RLC;
        public bool HasC => Case == ImpedanceCase.RC || Case == ImpedanceCase.RLC;
        /// <summary>グラフの範囲（10〜1000 Hz）での電流の最大。</summary>
        public double Peak { get; }
    }
}
