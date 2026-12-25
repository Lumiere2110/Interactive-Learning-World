using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Eng.Signals;
using ILW.Plots;

namespace ILW.Lessons.Eng.Electric
{
    /// <summary>「過渡現象」。RC・RL の直流回路でスイッチを切りかえたあとの電圧・電流・エネルギー。設計：docs/S7_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class TransientLesson : LabLesson
    {
        public const string IdText = "eng.circuit.transient";
        /// <summary>グラフと図に出す時間の長さ（時定数の何倍か）。</summary>
        public const int Span = 6;

        public TransientLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 4), new LabField("e", "setup", 1, 24, v => v + " V"),
            new LabField("rk", "setup", 1, 100, v => v + " kΩ") { BigStep = 10 }, new LabField("c", "setup", 1, 100, v => v + " μF") { BigStep = 10 },
            new LabField("ro", "setup", 1, 100, v => v + " Ω") { BigStep = 10 }, new LabField("l", "setup", 1, 100, v => v + " mH") { BigStep = 10 },
            new LabField("t", "setup", 0, Span * 10, v => v / 10 + "." + v % 10 + " τ") { BigStep = 10 },
        }) { }

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "e", 10, "rk", 10, "c", 100, "ro", 5, "l", 50, "t", 10);
        public static IReadOnlyDictionary<string, int> Rc(bool charge, int e, int kiloOhm, int microFarad, int tenths) => With(Base, "mode", charge ? 0 : 1, "e", e, "rk", kiloOhm, "c", microFarad, "t", tenths);
        public static IReadOnlyDictionary<string, int> Rl(bool rise, int e, int ohm, int milliHenry, int tenths) => With(Base, "mode", rise ? 2 : 3, "e", e, "ro", ohm, "l", milliHenry, "t", tenths);

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("charge", Rc(true, 10, 10, 100, 10)), new LabPreset("full", Rc(true, 10, 10, 100, 50)), new LabPreset("quick", Rc(true, 10, 1, 10, 10)),
            new LabPreset("discharge", Rc(false, 10, 10, 100, 10)), new LabPreset("rise", Rl(true, 10, 5, 50, 10)), new LabPreset("decay", Rl(false, 10, 5, 50, 10)),
        };

        public override bool Uses(string id, IReadOnlyDictionary<string, int> v)
        {
            var capacitor = v["mode"] < 2;
            return id == "rk" || id == "c" ? capacitor : id == "ro" || id == "l" ? !capacitor : true;
        }

        private static string S(double x) => Quantity.Si(x, "s");
        private static string V(double x) => Quantity.Si(x, "V");
        private static string A(double x) => Quantity.Si(x, "A");
        private static string J(double x) => Quantity.Si(x, "J");

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new TransientResult(v);
            var m = r.Model;
            CalculationStep Step(string key, params string[] a) => new CalculationStep(Text("step." + key + ".title"), Fill("step." + key + ".text", a));
            string rs = Quantity.Si(m.R, "Ω"), ss = m.IsCapacitor ? v["c"] + " μF" : v["l"] + " mH", e = v["e"] + " V";
            return (r, new[]
            {
                Step(m.IsCapacitor ? "taurc" : "taurl", "r", rs, "x", ss, "tau", S(m.Tau)),
                Step("ends." + (int)m.Kind, "e", e, "i", A(m.E / m.R)),
                Step("left", "n", Quantity.Plain(r.Multiple, "0.0"), "left", Quantity.Plain(System.Math.Exp(-r.Multiple), "0.0000"), "done", Quantity.Plain(1 - System.Math.Exp(-r.Multiple), "0.0000")),
                Step(m.IsCapacitor ? "valuerc" : "valuerl", "storage", V(m.StorageVoltage(r.Time)), "resistor", V(m.ResistorVoltage(r.Time)), "i", A(m.Current(r.Time))),
                Step(m.Driven ? "energyin" : "energyout", "before", J(m.Driven ? m.Supplied(r.Time) : m.Stored(0)), "stored", J(m.Stored(r.Time)), "heat", J(m.Heat(r.Time))),
            });
        }

        public override string ResultText(object result)
        {
            var r = (TransientResult)result;
            var m = r.Model;
            return Fill("result." + (int)m.Kind, "tau", S(m.Tau), "t", S(r.Time), "v", V(m.StorageVoltage(r.Time)), "i", A(m.Current(r.Time)), "p", Quantity.Percent(m.State(r.Time) / m.StateFull));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (TransientResult)result;
            var m = r.Model;
            var end = Span * m.Tau;
            var (ts, tu) = Quantity.Axis(end, "s");
            var (cs, cu) = Quantity.Axis(m.E / m.R, "A");
            var x = new PlotAxis(Fill("plot.time", "unit", tu), 0, end * ts);
            PlotSeries Line(string name, System.Func<double, double> f, double scale, bool dashed = false) => PlotSeries.Of(Text(name), t => f(System.Math.Max(0, t / ts)) * scale, 0, end * ts, dashed: dashed);
            // 初めの傾きのまま進むと、ちょうど時定数で最終の値に着く
            PlotSeries Tangent(double scale) => PlotSeries.Of(Text("plot.tangent"), t => m.StateFull * scale * (m.Driven ? t / ts / m.Tau : 1 - t / ts / m.Tau), 0, m.Tau * ts, dashed: true);
            PlotSeries[] With(PlotSeries tangent, params PlotSeries[] lines) => tangent == null ? lines : lines.Append(tangent).ToArray();
            var sign = m.StorageVoltage(0) < 0 || m.ResistorVoltage(0) < 0;
            return new[]
            {
                new PlotData(Text("plot.voltage.title"), x, PlotAxis.Covering(Text("plot.voltage.y"), sign ? new[] { -m.E, m.E } : new[] { m.E }),
                    With(m.IsCapacitor ? Tangent(1) : null, Line(m.IsCapacitor ? "plot.capacitor" : "plot.inductor", m.StorageVoltage, 1), Line("plot.resistor", m.ResistorVoltage, 1, true)),
                    new[] { new PlotMarker(r.Time * ts, m.StorageVoltage(r.Time), Text("plot.now")) }),
                new PlotData(Text("plot.current.title"), x, PlotAxis.Covering(Fill("plot.current.y", "unit", cu), new[] { (m.Kind == TransientKind.Discharge ? -1 : 1) * m.E / m.R * cs }),
                    With(m.IsCapacitor ? null : Tangent(cs), Line("plot.current.line", m.Current, cs)), new[] { new PlotMarker(r.Time * ts, m.Current(r.Time) * cs, Text("plot.now")) }),
            };
        }

        protected override IEnumerable<string> TextKeys => new[]
        {
            "result.0:tau,t,v,i,p", "result.1:tau,t,v,i,p", "result.2:tau,t,v,i,p", "result.3:tau,t,v,i,p",
            "step.taurc.title", "step.taurc.text:r,x,tau", "step.taurl.title", "step.taurl.text:r,x,tau",
            "step.ends.0.title", "step.ends.0.text:e,i", "step.ends.1.title", "step.ends.1.text:e,i", "step.ends.2.title", "step.ends.2.text:e,i", "step.ends.3.title", "step.ends.3.text:e,i",
            "step.left.title", "step.left.text:n,left,done", "step.valuerc.title", "step.valuerc.text:storage,resistor,i", "step.valuerl.title", "step.valuerl.text:storage,resistor,i",
            "step.energyin.title", "step.energyin.text:before,stored,heat", "step.energyout.title", "step.energyout.text:before,stored,heat",
            "plot.time:unit", "plot.voltage.title", "plot.voltage.y", "plot.capacitor", "plot.inductor", "plot.resistor", "plot.current.title", "plot.current.y:unit", "plot.current.line", "plot.now", "plot.tangent",
            "choice.up", "choice.same", "choice.down", "fact.tau:x", "fact.energy:x", "fact.current:x", "fact.heat:x", "fact.voltage:x",
            "board.supplied", "board.stored", "board.heat", "board.first", "board.state.0", "board.state.1", "board.state.2", "board.state.3",
            "ask.start.0", "ask.start.2", "ask.end.0", "ask.end.2", "ask.capacitor:x,e", "ask.inductor:x,i",
        };

        private static TransientResult R(object r) => (TransientResult)r;
        private static readonly string[] Moves = { "up", "same", "down" };

        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string Fact(string key, double x, string unit) => Fill("fact." + key, "x", Quantity.Si(x, unit));
                Change Tau(string key, string field) => new Change(key, field, 2, r => R(r).Model.Tau, x => Fact("tau", x, "s"), v => Uses(field, v));
                string Move(double a, double b) => System.Math.Abs(a - b) <= 1e-9 * System.Math.Abs(a) ? "same" : b > a ? "up" : "down";
                return new[]
                {
                    Tau("rrc", "rk"), Tau("c", "c"), Tau("rrl", "ro"), Tau("l", "l"), Tau("e", "e"),
                    new Change("energy", "e", 2, r => R(r).Model.Stored(R(r).Time), x => Fact("energy", x, "J"), v => v["t"] > 0),
                    new Change("rush", "rk", 2, r => System.Math.Abs(R(r).Model.Current(0)), x => Fact("current", x, "A"), v => v["mode"] < 2),
                    new Change("heat", "rk", 2, r => R(r).Model.Heat(R(r).Time), x => Fact("heat", x, "J"), v => v["mode"] == 0 && v["t"] >= 30),
                    new Change("later", v => With(v, "t", v["t"] + 10), r => System.Math.Abs(R(r).Model.StorageVoltage(R(r).Time)), x => Fact("voltage", x, "V"), null, Moves,
                        (a, b) => Move(System.Math.Abs(R(a).Model.StorageVoltage(R(a).Time)), System.Math.Abs(R(b).Model.StorageVoltage(R(b).Time)))),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("tau", "parts", "ratio,unit,product,inverse,double"), ("value", "e,parts,n", "left,linear,half"), ("moment", "case,e,r", "opposite,half,reverse"), ("energy", "parts", "nohalf,nosquare,swap"), ("time", "parts,p", "linear,full,count"),
        };

        private string Parts(bool capacitor, int r, int x) => capacitor ? "R = " + r + " kΩ、C = " + x + " μF" : "R = " + r + " Ω、L = " + x + " mH";

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            var capacitor = rng.Next(0, 2) == 0;
            switch (kind)
            {
                case "tau":
                {
                    // RC：kΩ × μF = ms。RL：mH ÷ Ω = ms
                    var (r, x) = Draw(() => (rng.Next(2, 51), rng.Next(2, 101)), t => capacitor ? t.Item1 * t.Item2 < 1000 : t.Item2 % t.Item1 == 0 && t.Item2 > t.Item1);
                    var tau = (capacitor ? r * x : x / (double)r) * 1e-3;
                    var wrong = capacitor ? new[] { ("ratio", x / (double)r * 1e-3), ("unit", r * x * 1e-6), ("double", 2 * tau) } : new[] { ("product", r * x * 1e-3), ("inverse", r / (double)x), ("double", 2 * tau) };
                    return ValueQuestion(kind, seed, rng, Fill("exercise.tau.prompt", "parts", Parts(capacitor, r, x)), null, tau, t => S(t), wrong,
                        new[] { capacitor ? "τ = R C = " + r + " kΩ × " + x + " μF = " + S(tau) : "τ = L ÷ R = " + x + " mH ÷ " + r + " Ω = " + S(tau) });
                }
                case "value":
                {
                    int e = rng.Next(1, 13) * 2, n = rng.Next(1, 4);
                    var left = System.Math.Exp(-n);
                    // 充電の電圧（たまる）か放電の電圧（減る）か
                    var correct = capacitor ? e * (1 - left) : e * left;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.value.prompt", "e", e + " V", "parts", Text(capacitor ? "board.state.0" : "board.state.1"), "n", n.ToString()), null, correct, x => V(x),
                        new[] { ("left", capacitor ? e * left : e * (1 - left)), ("linear", capacitor ? e * n / 5.0 : e * (1 - n / 5.0)), ("half", e / 2.0) },
                        new[] { "e^(−" + n + ") = " + Quantity.Plain(left, "0.0000"), e + " × " + Quantity.Plain(capacitor ? 1 - left : left, "0.0000") + " = " + V(correct) });
                }
                case "moment":
                {
                    var start = rng.Next(0, 2) == 0;
                    var (e, r) = Draw(() => (rng.Next(2, 25), rng.Next(2, 13)), t => t.Item1 % t.Item2 == 0 && t.Item1 > t.Item2);
                    var flows = capacitor == start; // C はつないだ直後だけ、L は十分あとに E/R が流れる
                    double full = e / (double)r, correct = flows ? full : 0;
                    string F(double x) => Quantity.Plain(x) + " A";
                    return ValueQuestion(kind, seed, rng, Fill("exercise.moment.prompt", "case", Text("ask." + (start ? "start." : "end.") + (capacitor ? 0 : 2)), "e", e + " V", "r", r + " Ω"), null, correct, F,
                        new[] { ("opposite", flows ? 0 : full), ("half", full / 2), ("reverse", r / (double)e) }, new[] { Text("exercise.moment.hint3"), flows ? e + " ÷ " + r + " = " + F(full) : F(0) });
                }
                case "energy":
                {
                    var (x, y) = Draw(() => (rng.Next(1, 51) * 2, rng.Next(2, 13)), t => true);
                    // C は μF と V、L は mH と A
                    var unit = capacitor ? 1e-6 : 1e-3;
                    var correct = 0.5 * x * y * y * unit;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.energy.prompt", "parts", capacitor ? Fill("ask.capacitor", "x", x + " μF", "e", y + " V") : Fill("ask.inductor", "x", x + " mH", "i", y + " A")), null, correct, v => J(v),
                        new[] { ("nohalf", 2 * correct), ("nosquare", 0.5 * x * y * unit), ("swap", 0.5 * x * x * y * unit) },
                        new[] { "(1/2) × " + x + (capacitor ? " μF" : " mH") + " × " + y + "^2 = " + J(correct) });
                }
                default:
                {
                    var (r, x) = Draw(() => (rng.Next(1, 11), rng.Next(1, 101)), t => capacitor || (t.Item2 % t.Item1 == 0 && t.Item2 > t.Item1));
                    var n = rng.Next(1, 4);
                    var tau = (capacitor ? r * x : x / (double)r) * 1e-3;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.time.prompt", "parts", Parts(capacitor, r, x), "p", new[] { "63.2%", "86.5%", "95.0%" }[n - 1]), null, n * tau, t => S(t),
                        new[] { ("linear", (1 - System.Math.Exp(-n)) * tau), ("full", 5 * tau), ("count", (n == 1 ? 2 : n - 1) * tau) },
                        new[] { "τ = " + S(tau), "1 − e^(−" + n + ") = " + Quantity.Plain(1 - System.Math.Exp(-n), "0.000") + " → t = " + n + " τ = " + S(n * tau) });
                }
            }
        }
    }

    /// <summary>「過渡現象」の計算結果。</summary>
    public sealed class TransientResult
    {
        public TransientResult(IReadOnlyDictionary<string, int> v)
        {
            var kind = (TransientKind)v["mode"];
            Model = v["mode"] < 2 ? new FirstOrderTransient(kind, v["e"], v["rk"] * 1e3, v["c"] * 1e-6) : new FirstOrderTransient(kind, v["e"], v["ro"], v["l"] * 1e-3);
            Multiple = v["t"] / 10.0;
        }

        public FirstOrderTransient Model { get; }
        /// <summary>見る時刻（時定数の何倍か）。</summary>
        public double Multiple { get; }
        public double Time => Multiple * Model.Tau;
    }
}
