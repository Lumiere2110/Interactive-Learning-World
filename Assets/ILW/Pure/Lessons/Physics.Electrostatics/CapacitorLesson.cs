using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Physics.Display;
using ILW.Models.Physics.Electrostatics;
using ILW.Plots;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>
    /// 2 階の実験 3「平行板コンデンサと誘電体」。はじめに電源で充電し、電源をつないだまま（V が一定）・切ってから（Q が一定）
    /// 間隔と誘電体を変えて、C・Q・V・E・U の変わり方を比べる。内容の元：docs/CURRICULUM.md §1-6。
    /// </summary>
    [Lesson(IdText)]
    public sealed class CapacitorLesson : LabLesson
    {
        public const string IdText = "physics.electrostatics.capacitor";

        public CapacitorLesson() : base(IdText, new[]
        {
            new LabField("s", "before", 1, 20, v => v * 10 + " cm²"),
            new LabField("v", "before", 1, 100, v => v + " V"),
            new LabField("d1", "before", 1, 20, v => v + " mm"),
            new LabField("e1", "before", 1, 10, v => v.ToString()),
            LabField.Option("sw", "after", 2),
            new LabField("d2", "after", 1, 20, v => v + " mm"),
            new LabField("e2", "after", 1, 10, v => v.ToString()),
        }) { }

        public static IReadOnlyDictionary<string, int> Case(int s, int v, int d1, int e1, int sw, int d2, int e2) => Set("s", s, "v", v, "d1", d1, "e1", e1, "sw", sw, "d2", d2, "e2", e2);

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("cut", Case(10, 10, 2, 1, 1, 2, 5)),
            new LabPreset("connected", Case(10, 10, 2, 1, 0, 2, 5)),
            new LabPreset("cut.gap", Case(10, 10, 2, 1, 1, 4, 1)),
            new LabPreset("connected.gap", Case(10, 10, 2, 1, 0, 4, 1)),
        };

        public static string F(double v) => SiFormat.Format(v, "F");
        public static string C(double v) => SiFormat.Format(v, "C");
        public static string V(double v) => SiFormat.Format(v, "V");
        public static string E(double v) => SiFormat.Format(v, "V/m");
        public static string U(double v) => SiFormat.Format(v, "J");

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new CapacitorResult(v);
            string Row(ParallelPlate p) => "C = " + F(p.Capacitance) + "、Q = " + C(p.Charge) + "、V = " + V(p.Voltage) + "、E = " + E(p.Field) + "、U = " + U(p.Energy);
            return (r, new[]
            {
                new CalculationStep(Text("step.before.title"), Fill("step.before", "row", Row(r.Before))),
                new CalculationStep(Text(r.Cut ? "step.after.cut.title" : "step.after.connected.title"), Fill("step.after", "row", Row(r.After))),
                new CalculationStep(Text("step.energy.title"), Fill(r.Cut ? "step.energy.cut" : "step.energy.connected", "du", U(r.After.Energy - r.Before.Energy), "w", U(r.SupplyWork))),
            });
        }

        public override string ResultText(object result)
        {
            var r = (CapacitorResult)result;
            string X(double a, double b) => SiFormat.RoundSig(b / a, 3).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + " 倍";
            return Fill("result", "c", X(r.Before.Capacitance, r.After.Capacitance), "q", X(r.Before.Charge, r.After.Charge), "v", X(r.Before.Voltage, r.After.Voltage),
                       "e", X(r.Before.Field, r.After.Field), "u", X(r.Before.Energy, r.After.Energy))
                   + (r.EdgeMatters ? "\n" + Text("edge") : "");
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (CapacitorResult)result;
            double Of(double mm, int e) => ParallelPlate.CapacitanceOf(r.Before.Area, mm / 1000, e) * 1e12;
            var e1 = (int)r.Before.RelativePermittivity;
            var e2 = (int)r.After.RelativePermittivity;
            var series = new List<PlotSeries> { PlotSeries.Of("εr = " + e1, x => Of(x, e1), 1, 20, true, 60) };
            if (e2 != e1) series.Add(PlotSeries.Of("εr = " + e2, x => Of(x, e2), 1, 20, true, 60));
            return new[]
            {
                new PlotData(Text("plot"), new PlotAxis("間隔 d（mm、対数）", 1, 20, true), PlotAxis.Covering("C（pF、対数）", series.SelectMany(s => s.Points).Select(p => p.y), true), series, new[]
                {
                    new PlotMarker(r.Before.Gap * 1000, r.Before.Capacitance * 1e12, "はじめ"), new PlotMarker(r.After.Gap * 1000, r.After.Capacitance * 1e12, "あと", series.Count - 1),
                }),
            };
        }

        protected override IEnumerable<string> TextKeys => new[]
        {
            "result:c,q,v,e,u", "edge", "step.before.title", "step.before:row", "step.after.cut.title", "step.after.connected.title", "step.after:row", "step.energy.title", "step.energy.cut:du,w", "step.energy.connected:du,w", "plot",
            "quantity.C", "quantity.Q", "quantity.V", "quantity.E", "quantity.U", "combine.series", "combine.parallel",
        };

        private static readonly IReadOnlyList<(string id, Func<ParallelPlate, double> of, Func<double, string> format)> Quantities = new (string, Func<ParallelPlate, double>, Func<double, string>)[]
        {
            ("C", p => p.Capacitance, F), ("Q", p => p.Charge, C), ("V", p => p.Voltage, V), ("E", p => p.Field, E), ("U", p => p.Energy, U),
        };

        protected override IReadOnlyList<Change> ChangeList => changes;
        private static readonly IReadOnlyList<Change> changes = Quantities.Select(q => new Change("gap." + q.id, "d2", 2, r => q.of(((CapacitorResult)r).After), q.format))
            .Concat(Quantities.Select(q => new Change("er." + q.id, v => v["e2"] * 2 > 10 ? null : With(v, "e2", v["e2"] * 2), r => q.of(((CapacitorResult)r).After), q.format))).ToList();

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("capacitance", "s,d,e", "area,gap,er"), ("change", "sw,what,quantity", ""), ("energy", "c,v", "half,linear,unit"), ("combine", "c1,c2,how", "swap,average,one"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "capacitance":
                {
                    var v = Case(rng.Next(5, 21), 10, rng.Next(1, 6), rng.Next(1, 8), 0, 2, 1);
                    v = With(v, "d2", v["d1"], "e2", v["e1"]);
                    var d = new LabExerciseData(v, ResultOf(v));
                    var c = ((CapacitorResult)d.Result).Before.Capacitance;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.capacitance.prompt", "s", Shown("s", v["s"]), "d", Shown("d1", v["d1"]), "e", Shown("e1", v["e1"])), d, c, F,
                        new[] { ("area", c * 100), ("gap", c / 1000), ("er", c / v["e1"] / v["e1"]) }, new[] { "C = ε0 εr S/d = " + F(c) });
                }
                case "change":
                {
                    // 電源のつなぎ方 × 変えるもの（間隔・誘電体） × 聞く量
                    var gap = rng.Next(0, 2) == 0;
                    var k = Pick(rng, 2, 4);
                    var v = Case(10, 10, 2, 1, rng.Next(0, 2), gap ? 2 * k : 2, gap ? 1 : k);
                    var d = new LabExerciseData(v, ResultOf(v));
                    var r = (CapacitorResult)d.Result;
                    var usable = Quantities.Where(q => RatioId(q.of(r.After) / q.of(r.Before)) != null).ToList();
                    var (id, of, format) = usable[rng.Next(0, usable.Count)];
                    return RatioQuestion(kind, seed, Fill("exercise.change.prompt", "sw", Text("option.sw." + v["sw"]), "what", gap ? "極板の間隔を " + k + " 倍に広げる" : "比誘電率 " + k + " の誘電体をすき間なく入れる", "quantity", Text("quantity." + id)), d,
                        of(r.After) / of(r.Before), new[] { format(of(r.Before)) + " → " + format(of(r.After)), Text(r.Cut ? "step.after.cut.title" : "step.after.connected.title") });
                }
                case "energy":
                {
                    int pf = rng.Next(2, 21) * 10, volt = rng.Next(2, 21) * 5;
                    var u = pf * 1e-12 * volt * volt / 2;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.energy.prompt", "c", pf + " pF", "v", volt + " V"), null, u, U,
                        new[] { ("half", u * 2), ("linear", pf * 1e-12 * volt / 2), ("unit", u * 1e12) }, new[] { "U = CV²/2 = " + U(u) });
                }
                default:
                {
                    int a = rng.Next(1, 13) * 10, b = rng.Next(1, 13) * 10;
                    var series = rng.Next(0, 2) == 0;
                    double c1 = a * 1e-12, c2 = b * 1e-12, s = ParallelPlate.Series(c1, c2), p = ParallelPlate.Parallel(c1, c2);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.combine.prompt", "c1", a + " pF", "c2", b + " pF", "how", Text(series ? "combine.series" : "combine.parallel")), null, series ? s : p, F,
                        new[] { ("swap", series ? p : s), ("average", (c1 + c2) / 2), ("one", 1 / (1.0 / a + 1.0 / b) * 2e-12) },
                        new[] { series ? "1/C = 1/C1 + 1/C2 → C = " + F(s) : "C = C1 + C2 = " + F(p) });
                }
            }
        }
    }

    /// <summary>2 階の実験 3 の計算結果（変える前と後）。</summary>
    public sealed class CapacitorResult
    {
        public CapacitorResult(IReadOnlyDictionary<string, int> v)
        {
            var s = v["s"] * 1e-3; // 10 cm² = 10^-3 m²
            Before = ParallelPlate.AtVoltage(s, v["d1"] * 1e-3, v["e1"], v["v"]);
            Cut = v["sw"] == 1;
            After = Cut ? ParallelPlate.WithCharge(s, v["d2"] * 1e-3, v["e2"], Before.Charge) : ParallelPlate.AtVoltage(s, v["d2"] * 1e-3, v["e2"], v["v"]);
        }

        public ParallelPlate Before { get; }
        public ParallelPlate After { get; }
        /// <summary>電源を切ってから変えるか。</summary>
        public bool Cut { get; }
        /// <summary>変える間に電源がした仕事 VΔQ [J]（切ってあれば 0）。</summary>
        public double SupplyWork => Cut ? 0 : Before.Voltage * (After.Charge - Before.Charge);
        /// <summary>間隔が極板の 1 辺の 1/5 より広く、端の広がりを無視できないか（目安）。</summary>
        public bool EdgeMatters => System.Math.Max(Before.Gap, After.Gap) > System.Math.Sqrt(Before.Area) / 5;
    }
}
