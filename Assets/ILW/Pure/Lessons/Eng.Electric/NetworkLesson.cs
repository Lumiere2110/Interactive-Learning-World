using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Eng.Circuits;
using ILW.Models.Eng.Networks;
using ILW.Plots;

namespace ILW.Lessons.Eng.Electric
{
    public enum NetworkCase { Superposition, Equivalent, Power }

    /// <summary>「回路網解析の定理」。2 電源と負荷の回路で、重ね合わせ・テブナンとノートン・最大電力供給を分数のまま確かめる。設計：docs/S7_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class NetworkLesson : LabLesson
    {
        public const string IdText = "eng.circuit.theorems";

        public NetworkLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3),
            new LabField("v1", "setup", -12, 12, Volt), new LabField("r1", "setup", 1, 24, Ohm), new LabField("v2", "setup", -12, 12, Volt), new LabField("r2", "setup", 1, 24, Ohm),
            new LabField("load", "setup", 1, 48, Ohm),
        }) { }

        private static string Volt(int v) => v.ToString().Replace('-', '−') + " V";
        private static string Ohm(int v) => v + " Ω";

        public static IReadOnlyDictionary<string, int> Circuit(NetworkCase mode, int v1, int r1, int v2, int r2, int load) => Set("mode", (int)mode, "v1", v1, "r1", r1, "v2", v2, "r2", r2, "load", load);

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("basic", Circuit(NetworkCase.Superposition, 12, 6, 6, 3, 2)), new LabPreset("cancel", Circuit(NetworkCase.Superposition, 12, 6, -6, 3, 2)),
            new LabPreset("equivalent", Circuit(NetworkCase.Equivalent, 12, 6, 6, 3, 6)), new LabPreset("matched", Circuit(NetworkCase.Power, 12, 6, 6, 3, 2)),
            new LabPreset("heavy", Circuit(NetworkCase.Power, 12, 6, 6, 3, 1)), new LabPreset("light", Circuit(NetworkCase.Power, 12, 6, 6, 3, 14)),
        };

        private static string V(Rational x) => Quantity.Of(x, "V");
        private static string A(Rational x) => Quantity.Of(x, "A");
        private static string W(Rational x) => Quantity.Of(x, "W");
        private static string O(Rational x) => Quantity.Of(x, "Ω");

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new NetworkResult(v);
            var n = r.Network;
            CalculationStep Step(string key, params string[] a) => new CalculationStep(Text("step." + key + ".title"), Fill("step." + key + ".text", a));
            var steps = new List<CalculationStep>();
            if (r.Case == NetworkCase.Superposition)
            {
                Rational Parallel(Rational a, Rational b) => a * b / (a + b);
                steps.Add(Step("first", "p", O(Parallel(n.R2, n.Load)), "v", V(n.OnlyFirst)));
                steps.Add(Step("second", "p", O(Parallel(n.R1, n.Load)), "v", V(n.OnlySecond)));
                steps.Add(Step("sum", "a", V(n.OnlyFirst), "b", V(n.OnlySecond), "v", V(n.Voltage), "i", A(n.Current)));
                steps.Add(Step("notpower", "sum", W(n.PowerSum), "p", W(n.Power)));
                return (r, steps);
            }
            steps.Add(Step("short", "a", A(n.V1 / n.R1), "b", A(n.V2 / n.R2), "i", A(n.Norton)));
            steps.Add(Step("resistance", "r1", O(n.R1), "r2", O(n.R2), "r", O(n.Resistance)));
            steps.Add(Step("open", "i", A(n.Norton), "r", O(n.Resistance), "v", V(n.Thevenin)));
            if (r.Case == NetworkCase.Equivalent)
            {
                steps.Add(Step("connect", "v", V(n.Voltage), "i", A(n.Current)));
                steps.Add(Step("check", "a", A(n.CurrentFirst), "b", A(n.CurrentSecond), "i", A(n.Current)));
                return (r, steps);
            }
            steps.Add(Step("power", "i", A(n.Current), "r", O(n.Load), "p", W(n.Power)));
            steps.Add(Step("max", "r", O(n.Resistance), "p", W(n.MaxPower)));
            steps.Add(Step("efficiency", "e", Quantity.Percent(n.Efficiency.ToDouble())));
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (NetworkResult)result;
            var n = r.Network;
            if (r.Case == NetworkCase.Superposition) return Fill("result.superposition", "a", V(n.OnlyFirst), "b", V(n.OnlySecond), "v", V(n.Voltage), "i", A(n.Current));
            if (r.Case == NetworkCase.Equivalent) return Fill("result.equivalent", "vt", V(n.Thevenin), "rt", O(n.Resistance), "in", A(n.Norton), "v", V(n.Voltage), "i", A(n.Current));
            if (n.Thevenin.IsZero) return Text("result.nopower");
            return Fill("result.power", "p", W(n.Power), "max", W(n.MaxPower), "ratio", Quantity.Percent((n.Power / n.MaxPower).ToDouble()), "r", O(n.Resistance), "e", Quantity.Percent(n.Efficiency.ToDouble()));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (NetworkResult)result;
            var n = r.Network;
            double vt = n.Thevenin.ToDouble(), rt = n.Resistance.ToDouble(), load = n.Load.ToDouble(), v = n.Voltage.ToDouble();
            PlotData One(string key, PlotAxis x, PlotAxis y, PlotSeries[] s, PlotMarker[] m) => new PlotData(Text("plot." + key + ".title"), x, y, s, m);
            if (r.Case == NetworkCase.Superposition)
            {
                double slope = n.V1.IsZero ? new TwoSourceNetwork(1, n.R1, 0, n.R2, n.Load).Voltage.ToDouble() : (n.OnlyFirst / n.V1).ToDouble(), other = n.OnlySecond.ToDouble();
                return new[]
                {
                    One("linear", new PlotAxis(Text("plot.linear.x"), -12, 12), PlotAxis.Covering(Text("plot.linear.y"), new[] { -12 * slope, 12 * slope, other - 12 * slope, other + 12 * slope }),
                        new[] { PlotSeries.Of(Text("plot.linear.both"), x => slope * x + other, -12, 12), PlotSeries.Of(Text("plot.linear.only"), x => slope * x, -12, 12, dashed: true) },
                        new[] { new PlotMarker(n.V1.ToDouble(), v, Text("plot.now")) }),
                };
            }
            if (r.Case == NetworkCase.Equivalent)
            {
                var top = System.Math.Max(System.Math.Abs(n.Norton.ToDouble()), 0.1);
                double lo = n.Norton.Sign < 0 ? -top : 0, hi = n.Norton.Sign < 0 ? 0 : top;
                var y = PlotAxis.Covering(Text("plot.line.y"), new[] { vt, vt == 0 ? 1 : 0 });
                return new[]
                {
                    One("line", new PlotAxis(Text("plot.line.x"), lo, hi), y, new[] { PlotSeries.Of(Text("plot.line.source"), i => vt - rt * i, lo, hi), PlotSeries.Of(Text("plot.line.load"), i => load * i, lo, hi, dashed: true) },
                        new[] { new PlotMarker(n.Current.ToDouble(), v, Text("plot.now")) }),
                };
            }
            return new[]
            {
                One("power", new PlotAxis(Text("plot.power.x"), 0, 48), PlotAxis.Covering(Text("plot.power.y"), new[] { n.MaxPower.ToDouble() }),
                    new[] { PlotSeries.Of(Text("plot.power.curve"), n.PowerAt, 0, 48, count: 240) },
                    n.Matched ? new[] { new PlotMarker(load, n.Power.ToDouble(), Text("plot.max")) } : new[] { new PlotMarker(rt, n.MaxPower.ToDouble(), Text("plot.max")), new PlotMarker(load, n.Power.ToDouble(), Text("plot.now")) }),
            };
        }

        protected override IEnumerable<string> TextKeys => new[]
        {
            "result.superposition:a,b,v,i", "result.equivalent:vt,rt,in,v,i", "result.power:p,max,ratio,r,e", "result.nopower",
            "step.first.title", "step.first.text:p,v", "step.second.title", "step.second.text:p,v", "step.sum.title", "step.sum.text:a,b,v,i", "step.notpower.title", "step.notpower.text:sum,p",
            "step.short.title", "step.short.text:a,b,i", "step.resistance.title", "step.resistance.text:r1,r2,r", "step.open.title", "step.open.text:i,r,v", "step.connect.title", "step.connect.text:v,i",
            "step.check.title", "step.check.text:a,b,i", "step.power.title", "step.power.text:i,r,p", "step.max.title", "step.max.text:r,p", "step.efficiency.title", "step.efficiency.text:e",
            "plot.linear.title", "plot.linear.x", "plot.linear.y", "plot.linear.both", "plot.linear.only", "plot.line.title", "plot.line.x", "plot.line.y", "plot.line.source", "plot.line.load",
            "plot.power.title", "plot.power.x", "plot.power.y", "plot.power.curve", "plot.now", "plot.max",
            "choice.up", "choice.same", "choice.down", "choice.short", "choice.open", "choice.keep", "fact.voltage:x", "fact.current:x", "fact.power:x", "fact.thevenin:x",
            "board.both", "board.first", "board.second", "board.original", "board.thevenin", "board.norton", "board.load", "board.shorted", "board.share", "board.lost", "board.most",
            "ask.voltage", "ask.current",
        };

        private static TwoSourceNetwork N(object r) => ((NetworkResult)r).Network;
        private static readonly string[] Moves = { "up", "same", "down" };
        private static string Move(Rational a, Rational b) => b > a ? "up" : b == a ? "same" : "down";

        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string Fact(string key, double x, string unit) => Fill("fact." + key, "x", Quantity.Si(x, unit));
                System.Func<IReadOnlyDictionary<string, int>, bool> Mode(NetworkCase c) => v => v["mode"] == (int)c;
                IReadOnlyDictionary<string, int> Twice(IReadOnlyDictionary<string, int> v, params string[] ids) => With(v, ids.SelectMany(id => new object[] { id, v[id] * 2 }).ToArray());
                IReadOnlyDictionary<string, int> HalfBoth(IReadOnlyDictionary<string, int> v) => v["v1"] % 2 != 0 || v["v2"] % 2 != 0 ? null : With(v, "v1", v["v1"] / 2, "v2", v["v2"] / 2);
                Change Power(string key, System.Func<IReadOnlyDictionary<string, int>, IReadOnlyDictionary<string, int>> apply) =>
                    new Change(key, apply, r => N(r).Power.ToDouble(), x => Fact("power", x, "W"), v => Mode(NetworkCase.Power)(v) && !new NetworkResult(v).Network.Thevenin.IsZero, Moves, (a, b) => Move(N(a).Power, N(b).Power));
                return new[]
                {
                    new Change("both", HalfBoth, r => N(r).Voltage.ToDouble(), x => Fact("voltage", x, "V"), Mode(NetworkCase.Superposition)),
                    new Change("bothpower", HalfBoth, r => N(r).Power.ToDouble(), x => Fact("power", x, "W"), Mode(NetworkCase.Superposition)),
                    new Change("off", v => v["v2"] == 0 ? null : With(v, "v2", 0), r => N(r).Voltage.ToDouble(), x => Fact("voltage", x, "V"), Mode(NetworkCase.Superposition), Moves, (a, b) => Move(N(a).Voltage, N(b).Voltage)),
                    new Change("load", "load", 2, r => N(r).Thevenin.ToDouble(), x => Fact("thevenin", x, "V"), Mode(NetworkCase.Equivalent)),
                    new Change("scale", v => Twice(v, "r1", "r2", "load"), r => N(r).Current.ToDouble(), x => Fact("current", x, "A"), Mode(NetworkCase.Equivalent)),
                    new Change("scalevoltage", v => Twice(v, "r1", "r2", "load"), r => N(r).Voltage.ToDouble(), x => Fact("voltage", x, "V"), Mode(NetworkCase.Equivalent)),
                    Power("bigger", v => With(v, "load", v["load"] * 2)), Power("smaller", v => v["load"] % 2 != 0 ? null : With(v, "load", v["load"] / 2)),
                    Power("match", v => { var m = new NetworkResult(v).Network; return m.Matched || !m.Resistance.IsInteger ? null : With(v, "load", m.Resistance.ToInt()); }),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("superpose", "a,b,load", "powers,minus,current"), ("thevenin", "v1,r1,v2,r2", "swap,average,sum"), ("resistance", "v1,r1,v2,r2", "series,average,larger"),
            ("maxpower", "v,r", "full,half,current"), ("dead", "source", "swap,keep"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            string Exact(double x, string unit) => Quantity.Plain(x) + " " + unit;
            switch (kind)
            {
                case "superpose":
                {
                    var (a, b, load) = Draw(() => (NonZero(rng, 9), NonZero(rng, 9), Pick(rng, 1, 2, 4, 5, 10)), t => t.Item1 + t.Item2 != 0 && System.Math.Abs(t.Item1) != System.Math.Abs(t.Item2));
                    double P(int v) => v * v / (double)load;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.superpose.prompt", "a", Volt(a), "b", Volt(b), "load", Ohm(load)), null, P(a + b), x => Exact(x, "W"),
                        new[] { ("powers", P(a) + P(b)), ("minus", P(a - b)), ("current", System.Math.Abs(a + b) / (double)load) },
                        new[] { "V = (" + Volt(a) + ") + (" + Volt(b) + ") = " + Volt(a + b), "P = V^2 ÷ RL = " + (a + b) * (a + b) + " ÷ " + load + " = " + Exact(P(a + b), "W") });
                }
                case "thevenin":
                case "resistance":
                {
                    var n = Draw(() => new TwoSourceNetwork(rng.Next(1, 13), rng.Next(1, 25), rng.Next(1, 13), rng.Next(1, 25), 1), x => x.Resistance.IsInteger && x.Thevenin.IsInteger && x.R1 != x.R2 && x.V1 != x.V2);
                    var prompt = Fill("exercise." + kind + ".prompt", "v1", V(n.V1), "r1", O(n.R1), "v2", V(n.V2), "r2", O(n.R2));
                    double v1 = n.V1.ToDouble(), v2 = n.V2.ToDouble(), r1 = n.R1.ToDouble(), r2 = n.R2.ToDouble();
                    var parallel = "(" + n.R1 + " × " + n.R2 + ") ÷ (" + n.R1 + " + " + n.R2 + ") = " + O(n.Resistance);
                    if (kind == "resistance")
                        return ValueQuestion(kind, seed, rng, prompt, null, n.Resistance.ToDouble(), x => Exact(x, "Ω"), new[] { ("series", r1 + r2), ("average", (r1 + r2) / 2), ("larger", System.Math.Max(r1, r2)) }, new[] { parallel });
                    return ValueQuestion(kind, seed, rng, prompt, null, n.Thevenin.ToDouble(), x => Exact(System.Math.Round(x, 2), "V"),
                        new[] { ("swap", (v1 * r1 + v2 * r2) / (r1 + r2)), ("average", (v1 + v2) / 2), ("sum", v1 + v2) },
                        new[] { "(" + n.V1 + " × " + n.R2 + " + " + n.V2 + " × " + n.R1 + ") ÷ (" + n.R1 + " + " + n.R2 + ") = " + V(n.Thevenin) });
                }
                case "maxpower":
                {
                    var (v, r) = Draw(() => (rng.Next(2, 21), rng.Next(1, 21)), t => t.Item1 * t.Item1 % t.Item2 == 0 && t.Item2 != 1);
                    double full = v * v / (double)r;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.maxpower.prompt", "v", Volt(v), "r", Ohm(r)), null, full / 4, x => Exact(x, "W"),
                        new[] { ("full", full), ("half", full / 2), ("current", v / 2.0 / r) }, new[] { "RL = " + Ohm(r) + "、V = " + Exact(v / 2.0, "V"), "P = " + v + "^2 ÷ (4 × " + r + ") = " + Exact(full / 4, "W") });
                }
                default:
                {
                    var voltage = rng.Next(0, 2) == 0;
                    var correct = voltage ? "short" : "open";
                    return ChoiceQuestion(kind, seed, Fill("exercise.dead.prompt", "source", Text(voltage ? "ask.voltage" : "ask.current")), null, new[] { "short", "open", "keep" }, correct,
                        new[] { Text("exercise.dead.hint3") }, new Dictionary<string, string> { [voltage ? "open" : "short"] = "swap", ["keep"] = "keep" });
                }
            }
        }
    }

    /// <summary>「回路網解析の定理」の計算結果。</summary>
    public sealed class NetworkResult
    {
        public NetworkResult(IReadOnlyDictionary<string, int> v)
        {
            Case = (NetworkCase)v["mode"];
            Network = new TwoSourceNetwork(v["v1"], v["r1"], v["v2"], v["r2"], v["load"]);
        }

        public NetworkCase Case { get; }
        public TwoSourceNetwork Network { get; }
    }
}
