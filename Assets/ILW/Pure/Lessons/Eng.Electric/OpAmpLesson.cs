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
    /// <summary>「オペアンプ回路」。負帰還の反転・非反転・ボルテージフォロワ・加算。設計：docs/S7_LESSONS_DESIGN.md。</summary>
    [Lesson(IdText)]
    public sealed class OpAmpLesson : SketchLesson
    {
        public const string IdText = "eng.semiconductor.opamp";
        public const int IdealGain = 5;

        public OpAmpLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 4), new LabField("v1", "setup", -100, 100, x => V(x / 10.0)) { BigStep = 10 }, new LabField("v2", "setup", -100, 100, x => V(x / 10.0)) { BigStep = 10 },
            new LabField("r1", "setup", 1, 100, x => x + " kΩ") { BigStep = 10 }, new LabField("r2", "setup", 1, 100, x => x + " kΩ") { BigStep = 10 }, new LabField("rf", "setup", 1, 100, x => x + " kΩ") { BigStep = 10 },
            new LabField("vs", "setup", 5, 15, x => "±" + x + " V"), LabField.Option("a", "setup", 6),
        }) { }

        private static string V(double x) => Quantity.Si(x, "V");
        public override bool Uses(string f, IReadOnlyDictionary<string, int> v) => f == "v2" || f == "r2" ? v["mode"] == 3 : f == "r1" || f == "rf" ? v["mode"] != 2 : true;

        private static readonly IReadOnlyDictionary<string, int> Base = Set("mode", 0, "v1", 10, "v2", 20, "r1", 10, "r2", 20, "rf", 50, "vs", 12, "a", IdealGain);
        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("inverting", Base), new LabPreset("noninverting", With(Base, "mode", 1)), new LabPreset("follower", With(Base, "mode", 2, "v1", 35)), new LabPreset("summing", With(Base, "mode", 3)),
            new LabPreset("saturated", With(Base, "v1", 40)), new LabPreset("finite", With(Base, "a", 0)),
        };

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var c = new OpAmpCircuit((OpAmpKind)v["mode"], v["v1"] / 10.0, v["v2"] / 10.0, v["r1"] * 1e3, v["r2"] * 1e3, v["rf"] * 1e3, v["vs"], v["a"] == IdealGain ? double.PositiveInfinity : System.Math.Pow(10, v["a"] + 2));
            string K(string f) => Fields.First(x => x.Id == f).Format(v[f]);
            var steps = new List<CalculationStep>();
            switch (c.Kind)
            {
                case OpAmpKind.Inverting: steps.Add(Step("inverting", "rf", K("rf"), "r1", K("r1"), "v1", V(c.V1), "g", Quantity.Plain(-c.Rf / c.R1), "x", V(c.Ideal))); break;
                case OpAmpKind.NonInverting: steps.Add(Step("noninverting", "rf", K("rf"), "r1", K("r1"), "v1", V(c.V1), "g", Quantity.Plain(c.NoiseGain), "x", V(c.Ideal))); break;
                case OpAmpKind.Follower: steps.Add(Step("follower", "x", V(c.Ideal))); break;
                default: steps.Add(Step("summing", "a", V(-c.Rf / c.R1 * c.V1), "b", V(-c.Rf / c.R2 * c.V2), "x", V(c.Ideal))); break;
            }
            if (v["a"] != IdealGain) steps.Add(Step("finite", "a", Shown("a", v["a"]), "n", Quantity.Plain(c.NoiseGain), "x", V(c.Linear), "e", c.Ideal == 0 ? "0%" : Quantity.Plain(100 * (1 - c.Linear / c.Ideal), "0.###") + "%"));
            steps.Add(Step(c.Saturated ? "saturated" : "within", "vs", K("vs"), "x", V(c.Output)));
            steps.Add(Step(c.Saturated ? "noshort" : "short", "p", V(c.Plus), "m", V(c.Minus), "d", V(c.Difference)));
            if (c.Kind != OpAmpKind.Follower) steps.Add(Step("current", "i", Quantity.Si(System.Math.Abs(c.FeedbackCurrent), "A")));
            return (c, steps);
        }

        public override string ResultText(object result)
        {
            var c = (OpAmpCircuit)result;
            return Fill(c.Saturated ? "result.saturated" : "result.linear", "x", V(c.Output), "d", V(c.Difference));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var c = (OpAmpCircuit)result;
            return new[] { Plot("transfer", -10, 10, new[] { -c.Limit, c.Limit }, new[] { PlotSeries.Of(Text("plot.transfer.line"), x => c.WithInput(x).Output, -10, 10, count: 400) }, new PlotMarker(c.V1, c.Output, Now)) };
        }

        public override void Draw(Sketch s, object result, bool answers)
        {
            var c = (OpAmpCircuit)result;
            double ax = 0.05, ay = 0.35, left = -2.2, node = -0.45, minus = ay + 0.24, plus = ay - 0.24, outX = 1.6;
            s.OpAmp(ax, ay, Tone.Ink);
            s.Wire(Tone.Orange, (ax + 0.9, ay), (outX, ay)); s.Ring(outX + 0.05, ay, 0.05, Tone.Orange); s.Joint(1.2, ay);
            s.Text("V_out", outX + 0.15, ay + 0.27, 0.17, Tone.Orange, 0, 0.9);
            s.Text(answers ? V(c.Output) : "?", outX + 0.15, ay - 0.27, 0.21, Tone.Orange, 0, 1.2, "Out");
            var follower = c.Kind == OpAmpKind.Follower;
            void Input(double y, double volts, double ohms, string name)
            {
                s.Ring(left - 0.05, y, 0.05, Tone.Sky);
                s.Text(name + " " + V(volts), left - 0.1, y + 0.24, 0.17, Tone.Sky, -1, 1.0);
                if (ohms > 0) { s.Resistor(left, y, node, y, Tone.Ink); s.Text(Quantity.Si(ohms, "Ω"), (left + node) / 2 + 0.25, y - 0.24, 0.16, Tone.Ink, 0, 0.9); }
            }
            // 帰還の道
            if (follower) s.Wire(Tone.Green, (ax, minus), (node, minus), (node, 1.35), (1.2, 1.35), (1.2, ay));
            else
            {
                s.Wire(Tone.Green, (node, minus), (node, 1.35)); s.Resistor(node, 1.35, 1.2, 1.35, Tone.Green); s.Wire(Tone.Green, (1.2, 1.35), (1.2, ay));
                s.Text(Quantity.Si(c.Rf, "Ω"), 0.38, 1.65, 0.17, Tone.Green);
                s.Wire(Tone.Ink, (node, minus), (ax, minus)); s.Joint(node, minus);
            }
            if (c.Kind == OpAmpKind.Inverting || c.Kind == OpAmpKind.Summing)
            {
                Input(minus, c.V1, c.R1, "V_1");
                if (c.Kind == OpAmpKind.Summing) { Input(-0.35, c.V2, c.R2, "V_2"); s.Wire(Tone.Ink, (node, -0.35), (node, minus)); }
                s.Wire(Tone.Ink, (ax, plus), (-0.15, plus), (-0.15, plus - 0.35)); s.Ground(-0.15, plus - 0.35);
            }
            else
            {
                Input(plus - 0.35, c.V1, 0, "V_1"); s.Wire(Tone.Sky, (left, plus - 0.35), (-0.15, plus - 0.35), (-0.15, plus), (ax, plus));
                if (!follower) { s.Resistor(left + 0.35, minus, node, minus, Tone.Ink); s.Ground(left + 0.35, minus); s.Text(Quantity.Si(c.R1, "Ω"), -1.05, minus + 0.24, 0.16); }
            }
            // 電圧の高さを棒で比べる
            const double y0 = -1.35, w = 1.75;
            double Px(double v) => 0.35 + w * v / c.Limit;
            s.Line(0.35 - w, y0, 0.35 + w, y0, Tone.Faint, 0.014);
            foreach (var e in new[] { -1, 1 }) { s.Line(0.35 + w * e, y0 - 0.28, 0.35 + w * e, y0 + 0.28, Tone.Red, 0.03); s.Text((e < 0 ? "−" : "+") + c.Limit + " V", 0.35 + w * e, y0 + 0.4, 0.15, Tone.Red); }
            s.Line(0.35, y0 - 0.28, 0.35, y0 + 0.28, Tone.Faint, 0.014);
            if (answers && c.Output != 0) s.Box((Px(0) + Px(c.Output)) / 2, y0, System.Math.Abs(Px(c.Output) - Px(0)), 0.22, Tone.Orange, "Bar");
            s.Text(Text("board.range"), -2.6, y0, 0.15, Tone.Orange, -1, 1.1);
            s.Text(!answers ? "V+ − V− = ?" : Text(c.Saturated ? "board.noshort" : "board.short").Replace("{d}", V(c.Difference)), 0, -1.82, 0.17, c.Saturated && answers ? Tone.Red : Tone.Green, 0, 5.1, "Short");
        }

        protected override string Keys => @"result.linear:x,d result.saturated:x,d step.inverting:rf,r1,v1,g,x step.noninverting:rf,r1,v1,g,x step.follower:x step.summing:a,b,x step.finite:a,n,x,e step.saturated:vs,x step.within:vs,x
            step.short:p,m,d step.noshort:p,m,d step.current:i plot.now.mark plot.transfer plot.transfer.line choice.up choice.same choice.down choice.plus choice.minus choice.zero board.range board.short:d board.noshort:d";

        private static OpAmpCircuit R(object r) => (OpAmpCircuit)r;
        protected override IReadOnlyList<Change> ChangeList
        {
            get
            {
                string Out(double x) => "V_out = " + V(x);
                bool Linear(IReadOnlyDictionary<string, int> v) => v["a"] == IdealGain && !R(ResultOf(v)).Saturated;
                Change Size(string key, System.Func<IReadOnlyDictionary<string, int>, IReadOnlyDictionary<string, int>> apply, System.Func<IReadOnlyDictionary<string, int>, bool> when) =>
                    new Change(key, apply, r => System.Math.Abs(R(r).Output), x => "|V_out| = " + V(x), when, Moves, (a, b) => Move(System.Math.Abs(R(a).Output), System.Math.Abs(R(b).Output)));
                return new[]
                {
                    new Change("rf", "rf", 2, r => System.Math.Abs(R(r).Output), x => "|V_out| = " + V(x), v => v["mode"] == 0 && Linear(v) && System.Math.Abs(v["v1"]) <= 10),
                    Size("rfnon", v => With(v, "rf", v["rf"] * 2 > 100 ? v["rf"] / 2 : v["rf"] * 2), v => v["mode"] == 1 && v["v1"] != 0),
                    Size("bigger", v => With(v, "v1", v["v1"] + (v["v1"] > 0 ? 20 : -20)), v => v["mode"] == 0 && v["a"] == IdealGain && R(ResultOf(v)).Saturated),
                    Size("supply", v => With(v, "vs", v["vs"] == 15 ? 10 : 15), v => v["mode"] < 3 && v["a"] == IdealGain),
                    new Change("sign", v => With(v, "mode", 1), r => R(r).Output, Out, v => v["mode"] == 0 && v["v1"] != 0, new[] { "plus", "zero", "minus" }, (a, b) => R(b).Output > 0 ? "plus" : R(b).Output < 0 ? "minus" : "zero"),
                    new Change("second", v => With(v, "v2", System.Math.Min(100, v["v2"] + 10)), r => R(r).Output, Out, v => v["mode"] == 3 && Linear(v), Moves, (a, b) => Move(R(a).Output, R(b).Output)),
                    Size("loop", v => With(v, "a", v["a"] + 2), v => v["a"] < 3 && v["v1"] != 0 && v["mode"] < 3),
                };
            }
        }

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("inverting", "r1,rf,v", "sign,plus,inverse"), ("noninverting", "r1,rf,v", "plain,sign,inverse"), ("summing", "r1,r2,rf,v1,v2", "sign,swap,first"), ("clip", "g,v,vs", "free,sign,input"), ("design", "g,r1", "inverse,plus,same"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            int r1 = Pick(rng, 1, 2, 5, 10), k = rng.Next(2, 9);
            double v = NonZero(rng, 10) / 10.0;
            switch (kind)
            {
                case "inverting":
                    return ValueQuestion(kind, seed, rng, Fill("exercise.inverting.prompt", "r1", r1 + " kΩ", "rf", r1 * k + " kΩ", "v", V(v)), null, -k * v, V, new[] { ("sign", k * v), ("plus", -(1 + k) * v), ("inverse", -v / k) }, new[] { "−" + r1 * k + " ÷ " + r1 + " = −" + k, "−" + k + " × (" + V(v) + ") = " + V(-k * v) });
                case "noninverting":
                    return ValueQuestion(kind, seed, rng, Fill("exercise.noninverting.prompt", "r1", r1 + " kΩ", "rf", r1 * k + " kΩ", "v", V(v)), null, (1 + k) * v, V, new[] { ("plain", k * v), ("sign", -(1 + k) * v), ("inverse", (1 + 1.0 / k) * v) }, new[] { "1 + " + r1 * k + " ÷ " + r1 + " = " + (1 + k), (1 + k) + " × (" + V(v) + ") = " + V((1 + k) * v) });
                case "summing":
                {
                    int rf = 20, a = Pick(rng, 5, 10, 20), b = Pick(rng, 4, 20, 40);
                    double v1 = NonZero(rng, 10) / 10.0, v2 = NonZero(rng, 10) / 10.0, x = -(rf / (double)a * v1 + rf / (double)b * v2);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.summing.prompt", "r1", a + " kΩ", "r2", b + " kΩ", "rf", rf + " kΩ", "v1", V(v1), "v2", V(v2)), null, x, V, new[] { ("sign", -x), ("swap", -(rf / (double)b * v1 + rf / (double)a * v2)), ("first", -rf / (double)a * v1) },
                        new[] { "−" + Quantity.Plain(rf / (double)a) + " × (" + V(v1) + ") = " + V(-rf / (double)a * v1), "−" + Quantity.Plain(rf / (double)b) + " × (" + V(v2) + ") = " + V(-rf / (double)b * v2), V(x) });
                }
                case "clip":
                {
                    int g = -rng.Next(4, 13), vs = Pick(rng, 5, 9, 12, 15), w = (rng.Next(0, 2) == 0 ? -1 : 1) * (vs / -g + rng.Next(1, 4));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.clip.prompt", "g", Quantity.Plain(g), "v", V(w), "vs", "±" + vs + " V"), null, w > 0 ? -vs : vs, V, new[] { ("free", (double)g * w), ("sign", w > 0 ? vs : -vs), ("input", (double)w) }, new[] { Quantity.Plain(g) + " × (" + V(w) + ") = " + V(g * w) });
                }
                default:
                {
                    var g = rng.Next(3, 21);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.design.prompt", "g", g.ToString(), "r1", r1 + " kΩ"), null, (g - 1) * r1 * 1000.0, x => Quantity.Si(x, "Ω"), new[] { ("inverse", r1 * 1000.0 / (g - 1)), ("plus", (g + 1) * r1 * 1000.0), ("same", g * r1 * 1000.0) }, new[] { "(" + g + " − 1) × " + r1 + " kΩ = " + (g - 1) * r1 + " kΩ" });
                }
            }
        }
    }
}
