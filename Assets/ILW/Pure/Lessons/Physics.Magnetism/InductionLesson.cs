using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Physics.Display;
using ILW.Models.Physics.Magnetism;
using ILW.Plots;
using static ILW.Lessons.Physics.Magnetism.MagnetismTexts;

namespace ILW.Lessons.Physics.Magnetism
{
    public enum InductionCase { Coil, Rod, Self }

    /// <summary>
    /// 4 階の実験「電磁誘導とファラデー・レンツの法則」。磁場は上向き。コイルの電流は上から見て反時計回りが正（右ねじ）。
    /// 内容の元：docs/CURRICULUM.md §1-9。
    /// </summary>
    [Lesson(IdText)]
    public sealed class InductionLesson : LabLesson
    {
        public const string IdText = "physics.magnetism.induction";

        public InductionLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3),
            new LabField("turns", "setup", 1, 50, v => v * 10 + " 巻き"),
            new LabField("s", "setup", 1, 20, v => v * 10 + " cm²"),
            new LabField("th", "setup", 0, 6, v => v * 15 + "°"),
            new LabField("l", "setup", 2, 10, v => v * 5 + " cm"),
            new LabField("r", "setup", 1, 100, v => v + " Ω"),
            new LabField("ind", "setup", 1, 100, v => v + " mH"),
            new LabField("b1", "change", 0, 50, v => v * 10 + " mT"),
            new LabField("b2", "change", 0, 50, v => v * 10 + " mT"),
            new LabField("b", "change", 1, 50, v => v * 10 + " mT"),
            new LabField("v", "change", 0, 50, v => v * 10 + " cm/s"),
            new LabField("di", "change", -10, 10, v => Signed(v) + " A"),
            new LabField("dt", "change", 1, 100, v => v * 10 + " ms"),
        }) { }

        private static IReadOnlyDictionary<string, int> Base(int mode) =>
            Set("mode", mode, "turns", 20, "s", 5, "th", 0, "l", 4, "r", 2, "ind", 10, "b1", 10, "b2", 30, "b", 50, "v", 40, "di", 5, "dt", 10);
        public static IReadOnlyDictionary<string, int> Coil(int turns, int s, int th, int b1, int b2, int dt) => With(Base(0), "turns", turns, "s", s, "th", th, "b1", b1, "b2", b2, "dt", dt);
        public static IReadOnlyDictionary<string, int> Rod(int l, int v, int b, int r) => With(Base(1), "l", l, "v", v, "b", b, "r", r);
        public static IReadOnlyDictionary<string, int> Self(int ind, int di, int dt) => With(Base(2), "ind", ind, "di", di, "dt", dt);

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("up", Coil(20, 5, 0, 10, 30, 10)), new LabPreset("down", Coil(20, 5, 0, 30, 10, 10)), new LabPreset("rod", Rod(4, 20, 25, 2)), new LabPreset("self", Self(10, 5, 10)),
        };

        public override bool Uses(string id, IReadOnlyDictionary<string, int> v)
        {
            switch (id)
            {
                case "turns": case "s": case "th": case "b1": case "b2": return v["mode"] == 0;
                case "l": case "r": case "b": case "v": return v["mode"] == 1;
                case "ind": case "di": return v["mode"] == 2;
                case "dt": return v["mode"] != 1;
                default: return true;
            }
        }

        private static string Weber(double f) => SiFormat.Format(f, "Wb");
        private static string Watt(double p) => SiFormat.Format(p, "W");

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new InductionResult(v);
            CalculationStep Step(string key, params string[] a) => new CalculationStep(Text("step." + key + ".title"), Fill("step." + key + ".text", a));
            switch (r.Case)
            {
                case InductionCase.Coil:
                    return (r, new[]
                    {
                        Step("flux", "f1", Weber(r.Flux1), "f2", Weber(r.Flux2)),
                        Step("emf", "n", r.Turns.ToString(), "df", Weber(r.Flux2 - r.Flux1), "t", SiFormat.Format(r.Seconds, "s"), "e", Volt(r.Emf)),
                        Step("lenz", "dir", Text("choice." + r.Turn)),
                    });
                case InductionCase.Rod:
                    return (r, new[]
                    {
                        Step("rod", "e", Volt(r.Rod.Emf), "i", Ampere(r.Rod.Current)), Step("brake", "f", Newton(r.Rod.Force)),
                        Step("power", "pm", Watt(r.Rod.MechanicalPower), "pe", Watt(r.Rod.ElectricPower)),
                    });
                default:
                    return (r, new[]
                    {
                        Step("self", "l", SiFormat.Format(r.Inductance, "H"), "di", Signed(r.CurrentChange) + " A", "t", SiFormat.Format(r.Seconds, "s"), "e", Volt(r.Emf)),
                        Step("energy", "u", SiFormat.Format(r.StoredEnergy, "J")),
                    });
            }
        }

        public override string ResultText(object result)
        {
            var r = (InductionResult)result;
            if (r.Case == InductionCase.Rod) return Fill("result.rod", "e", Volt(r.Rod.Emf), "i", Ampere(r.Rod.Current), "f", Newton(r.Rod.Force), "p", Watt(r.Rod.MechanicalPower));
            if (r.Case == InductionCase.Self) return Fill("result.self", "e", Volt(r.Emf), "u", SiFormat.Format(r.StoredEnergy, "J"));
            return Fill("result.coil", "e", Volt(r.Emf), "dir", Text("choice." + r.Turn));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (InductionResult)result;
            if (r.Case == InductionCase.Rod)
            {
                SlidingRod At(double cm) => new SlidingRod(r.Rod.Length, cm / 100, r.Rod.B, r.Rod.Resistance);
                PlotData One(string key, string axis, System.Func<SlidingRod, double> f)
                {
                    var s = PlotSeries.Of(axis, x => f(At(x)), 0, 500);
                    return new PlotData(Text(key), new PlotAxis(Text("plot.v"), 0, 500), PlotAxis.Covering(axis, s.Points.Select(p => p.y)), new[] { s }, new[] { new PlotMarker(r.Rod.Speed * 100, f(r.Rod), "v") });
                }
                return new[] { One("plot.rod.emf", "e（V）", x => x.Emf), One("plot.rod.power", "P（mW）", x => x.MechanicalPower * 1e3) };
            }
            // 変化の前・間・後（間の長さ Δt ずつ）
            var ms = r.Seconds * 1000;
            var coil = r.Case == InductionCase.Coil;
            double q1 = coil ? r.Flux1 * 1e3 : 0, q2 = coil ? r.Flux2 * 1e3 : r.CurrentChange;
            var amount = new PlotSeries(coil ? "Φ" : "I", new[] { (-ms, q1), (0.0, q1), (ms, q2), (2 * ms, q2) });
            var emf = new PlotSeries("e", new[] { (-ms, 0.0), (0.0, 0.0), (0.0, double.NaN), (0.0, r.Emf), (ms, r.Emf), (ms, double.NaN), (ms, 0.0), (2 * ms, 0.0) });
            var t = new PlotAxis(Text("plot.t"), -ms, 2 * ms);
            return new[]
            {
                new PlotData(Text(coil ? "plot.flux" : "plot.current"), t, PlotAxis.Covering(coil ? "Φ（mWb）" : "I（A）", new[] { q1, q2 }), new[] { amount }),
                new PlotData(Text("plot.emf"), t, PlotAxis.Covering("e（V）", new[] { 0, r.Emf }), new[] { emf }, new[] { new PlotMarker(ms / 2, r.Emf, "e = " + Volt(r.Emf)) }),
            };
        }

        protected override IEnumerable<string> TextKeys => new[]
        {
            "result.coil:e,dir", "result.rod:e,i,f,p", "result.self:e,u", "step.flux.title", "step.flux.text:f1,f2", "step.emf.title", "step.emf.text:n,df,t,e", "step.lenz.title", "step.lenz.text:dir",
            "step.rod.title", "step.rod.text:e,i", "step.brake.title", "step.brake.text:f", "step.power.title", "step.power.text:pm,pe", "step.self.title", "step.self.text:l,di,t,e", "step.energy.title", "step.energy.text:u",
            "plot.v", "plot.t", "plot.flux", "plot.current", "plot.emf", "plot.rod.emf", "plot.rod.power", "choice.cw", "choice.ccw", "choice.none",
            "exercise.direction.up", "exercise.direction.down", "exercise.direction.grow", "exercise.direction.shrink", "exercise.direction.keep",
            "quantity.emf", "quantity.current", "quantity.power", "what.v", "what.r",
        };

        private static InductionResult R(object r) => (InductionResult)r;
        private static double Emf(object r) => R(r).Emf;
        private static readonly string[] Turns = { "cw", "ccw", "none" };
        private static bool IsCoil(IReadOnlyDictionary<string, int> v) => v["mode"] == 0;
        private static bool IsRod(IReadOnlyDictionary<string, int> v) => v["mode"] == 1;

        protected override IReadOnlyList<Change> ChangeList => changes;
        private static readonly IReadOnlyList<Change> changes = new[]
        {
            new Change("turns", "turns", 2, Emf, Volt, IsCoil),
            new Change("dt", "dt", 2, Emf, Volt, v => v["mode"] != 1),
            new Change("swap", v => v["b1"] == v["b2"] ? null : With(v, "b1", v["b2"], "b2", v["b1"]), Emf, Volt, IsCoil, Turns, (a, b) => R(b).Turn),
            new Change("keep", v => v["b1"] == v["b2"] ? null : With(v, "b1", v["b2"]), Emf, Volt, IsCoil, Turns, (a, b) => R(b).Turn),
            new Change("v.emf", "v", 2, r => R(r).Rod.Emf, Volt, IsRod),
            new Change("v.power", "v", 2, r => R(r).Rod.MechanicalPower, Watt, IsRod),
            new Change("r.current", "r", 2, r => R(r).Rod.Current, Ampere, IsRod),
            new Change("ind", "ind", 2, Emf, Volt, v => v["mode"] == 2),
            new Change("di.energy", "di", 2, r => R(r).StoredEnergy, u => SiFormat.Format(u, "J"), v => v["mode"] == 2),
        };

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("direction", "b,change", "opposite,flux,still"), ("coil", "turns,s,b1,b2,dt", "turns,area,final"), ("rod", "l,v,b,r", "emf,cm,times"), ("ratio", "what,quantity", ""),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "direction":
                {
                    var up = rng.Next(0, 2) == 0;
                    var change = rng.Next(0, 5); // 0,1 = 増える、2,3 = 減る、4 = 変わらない
                    var word = change < 2 ? "grow" : change < 4 ? "shrink" : "keep";
                    double from = change < 2 ? 1 : 2, to = change < 2 ? 2 : change < 4 ? 1 : 2;
                    var e = Induction.Emf(1, up ? from : -from, up ? to : -to, 1);
                    var correct = e > 0 ? "ccw" : e < 0 ? "cw" : "none";
                    var mistakes = correct == "none" ? new Dictionary<string, string> { { "cw", "flux" }, { "ccw", "flux" } }
                        : new Dictionary<string, string> { { correct == "cw" ? "ccw" : "cw", "opposite" }, { "none", "still" } };
                    return ChoiceQuestion(kind, seed, Fill("exercise.direction.prompt", "b", Text("exercise.direction." + (up ? "up" : "down")), "change", Text("exercise.direction." + word)), null, Turns, correct,
                        new[] { Text("exercise.direction.hint2") }, mistakes);
                }
                case "coil":
                {
                    int n = rng.Next(5, 51), s = rng.Next(1, 21), dt = Pick(rng, 5, 10, 20, 50);
                    var (b1, b2) = Draw(() => (rng.Next(1, 21), rng.Next(1, 41)), t => t.Item2 != t.Item1);
                    var v = Coil(n, s, 0, b1, b2, dt);
                    var r = R(ResultOf(v));
                    var e = System.Math.Abs(r.Emf);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.coil.prompt", "turns", n * 10 + " 巻き", "s", s * 10 + " cm²", "b1", b1 * 10 + " mT", "b2", b2 * 10 + " mT", "dt", dt * 10 + " ms"), new LabExerciseData(v, r), e, Volt, new[]
                    {
                        ("turns", e / r.Turns), ("area", e * 100), ("final", r.Turns * r.Flux2 / r.Seconds),
                    }, new[] { "ΔΦ = " + Weber(r.Flux2 - r.Flux1), "|e| = N|ΔΦ|/Δt = " + Volt(e) });
                }
                case "rod":
                {
                    var v = Rod(rng.Next(2, 11), rng.Next(5, 51), rng.Next(5, 51), Pick(rng, 2, 4, 5, 10));
                    var r = R(ResultOf(v));
                    var i = r.Rod.Current;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.rod.prompt", "l", v["l"] * 5 + " cm", "v", v["v"] * 10 + " cm/s", "b", v["b"] * 10 + " mT", "r", v["r"] + " Ω"), new LabExerciseData(v, r), i, Ampere, new[]
                    {
                        ("emf", r.Rod.Emf), ("cm", i * 100), ("times", r.Rod.Emf * r.Rod.Resistance),
                    }, new[] { "e = vBl = " + Volt(r.Rod.Emf), "I = e/R = " + Ampere(i) });
                }
                default:
                {
                    var speed = rng.Next(0, 2) == 0;
                    var q = Pick(rng, 0, 1, 2);
                    var v = Rod(4, 10, 25, 4);
                    SlidingRod a = R(ResultOf(v)).Rod, b = R(ResultOf(With(v, speed ? "v" : "r", v[speed ? "v" : "r"] * 2))).Rod;
                    double Of(SlidingRod x) => q == 0 ? x.Emf : q == 1 ? x.Current : x.MechanicalPower;
                    return RatioQuestion(kind, seed, Fill("exercise.ratio.prompt", "what", Text(speed ? "what.v" : "what.r"), "quantity", Text("quantity." + (q == 0 ? "emf" : q == 1 ? "current" : "power"))),
                        new LabExerciseData(v, ResultOf(v)), Of(b) / Of(a), new[] { Text("why." + (speed ? q == 2 ? "v.power" : "v.emf" : "r.current")) });
                }
            }
        }
    }

    /// <summary>「電磁誘導」の計算結果。</summary>
    public sealed class InductionResult
    {
        public InductionResult(IReadOnlyDictionary<string, int> v)
        {
            Case = (InductionCase)v["mode"];
            Turns = v["turns"] * 10; Area = v["s"] * 1e-3; Degrees = v["th"] * 15; B1 = v["b1"] / 100.0; B2 = v["b2"] / 100.0; Seconds = v["dt"] / 100.0;
            Flux1 = Induction.Flux(B1, Area, Degrees); Flux2 = Induction.Flux(B2, Area, Degrees);
            Rod = new SlidingRod(v["l"] * 0.05, v["v"] / 10.0, v["b"] / 100.0, v["r"]);
            Inductance = v["ind"] / 1000.0; CurrentChange = v["di"];
            // −0 を 0 にそろえるため 0 を足す
            Emf = (Case == InductionCase.Self ? Induction.SelfEmf(Inductance, CurrentChange, Seconds) : Induction.Emf(Turns, Flux1, Flux2, Seconds)) + 0.0;
            StoredEnergy = Induction.Energy(Inductance, CurrentChange);
        }

        public InductionCase Case { get; }
        public int Turns { get; }
        public double Area { get; }
        /// <summary>磁場と、コイルの面に垂直な線の角度。</summary>
        public int Degrees { get; }
        public double B1 { get; }
        public double B2 { get; }
        public double Seconds { get; }
        public double Flux1 { get; }
        public double Flux2 { get; }
        /// <summary>コイルの起電力（上から見て反時計回りが正）、自己誘導では電流の向きが正。</summary>
        public double Emf { get; }
        public string Turn => Emf > 0 ? "ccw" : Emf < 0 ? "cw" : "none";
        public SlidingRod Rod { get; }
        public double Inductance { get; }
        public int CurrentChange { get; }
        public double StoredEnergy { get; }
    }
}
