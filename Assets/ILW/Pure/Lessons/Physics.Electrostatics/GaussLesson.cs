using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Physics;
using ILW.Models.Physics.Display;
using ILW.Models.Physics.Electrostatics;
using ILW.Plots;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>
    /// 2 階の実験 2「ガウスの法則と対称な電荷分布」。球殻・球・直線・平面を囲む閉じた面の、中の電気量・電束・電場を確かめる。
    /// 内容の元：docs/CURRICULUM.md §1-5。
    /// </summary>
    [Lesson(IdText)]
    public sealed class GaussLesson : LabLesson
    {
        public const string IdText = "physics.electrostatics.gauss";
        /// <summary>直線を囲む円柱の長さ（10 cm）と、平面をはさむ円柱の底面積（100 cm²）。</summary>
        public const double SurfaceLength = 0.10, SurfaceArea = 0.01;

        private static string Signed(int v) => (v > 0 ? "+" : "") + v;

        public GaussLesson() : base(IdText, new[]
        {
            LabField.Option("shape", "body", 4),
            new LabField("q", "body", -10, 10, v => Signed(v) + " nC"),
            new LabField("lam", "body", -10, 10, v => Signed(v) + " nC/m"),
            new LabField("sig", "body", -10, 10, v => Signed(v) + " nC/m²"),
            new LabField("rr", "body", 2, 20, v => v + " cm"),
            new LabField("r", "body", 1, 30, v => v + " cm"),
        }) { }

        public static IReadOnlyDictionary<string, int> Case(ChargeShape shape, int amount, int radius, int r) =>
            Set("shape", (int)shape, "q", shape <= ChargeShape.Ball ? amount : 8, "lam", shape == ChargeShape.Line ? amount : 5, "sig", shape == ChargeShape.Plane ? amount : 5, "rr", radius, "r", r);

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("ball", Case(ChargeShape.Ball, 8, 10, 5)),
            new LabPreset("shell", Case(ChargeShape.Shell, 8, 10, 15)),
            new LabPreset("line", Case(ChargeShape.Line, 5, 10, 10)),
            new LabPreset("plane", Case(ChargeShape.Plane, 5, 10, 10)),
        };

        public override bool Uses(string id, IReadOnlyDictionary<string, int> v)
        {
            var s = (ChargeShape)v["shape"];
            switch (id)
            {
                case "q": case "rr": return s == ChargeShape.Shell || s == ChargeShape.Ball;
                case "lam": return s == ChargeShape.Line;
                case "sig": return s == ChargeShape.Plane;
                default: return true;
            }
        }

        protected override string CombinationProblem(IReadOnlyDictionary<string, int> v) =>
            v["shape"] == (int)ChargeShape.Shell && v["r"] == v["rr"] ? "球殻の上（r = R）では電場が不連続で、値が決まらない。r を R からずらす。" : null;

        public static string Flux(double f) => SiFormat.Format(f, "N·m²/C");
        public static string Coulombs(double q) => SiFormat.Format(q, "C");

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new GaussResult(v);
            return (r, new[]
            {
                new CalculationStep(Text("step.enclosed.title"), Fill("step.enclosed." + r.Shape.ToString().ToLowerInvariant(), "q", Coulombs(r.Enclosed))),
                new CalculationStep(Text("step.flux.title"), Fill("step.flux", "q", Coulombs(r.Enclosed), "f", Flux(r.Flux))),
                new CalculationStep(Text("step.field.title"), Fill("step.field", "f", Flux(r.Flux), "a", SiFormat.Scientific(r.Area) + " m²", "e", FieldTexts.Field(r.Field))),
            });
        }

        public override string ResultText(object result)
        {
            var r = (GaussResult)result;
            return Fill("result", "q", Coulombs(r.Enclosed), "f", Flux(r.Flux), "e", FieldTexts.Field(System.Math.Abs(r.Field)), "dir", Text(r.Field > 0 ? "dir.out" : r.Field < 0 ? "dir.in" : "dir.zero"));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var g = (GaussResult)result;
            double At(double cm)
            {
                if (g.Shape == ChargeShape.Shell && System.Math.Abs(cm - g.RadiusCm) < 1e-9) return double.NaN;
                return SymmetricCharge.Field(g.Shape, g.Amount, g.Radius, cm / 100);
            }
            var pts = Enumerable.Range(0, 291).Select(i => 1 + i * 0.1).Select(x => System.Math.Round(x, 6)).ToList();
            var line = new PlotSeries("E", pts.Select(x => (x, At(x))));
            // 点電荷（中心に全部集めた）と比べる：外では同じ、球の中では違う
            var round = g.Shape == ChargeShape.Shell || g.Shape == ChargeShape.Ball;
            var series = new List<PlotSeries> { line };
            if (round && g.Amount != 0) series.Add(new PlotSeries(Text("plot.point"), pts.Select(x => (x, PhysicalConstants.Coulomb * g.Amount / (x * x * 1e-4))), true));
            var y = PlotAxis.Covering("E（N/C、外向きが +）", line.Points.Select(p => p.y));
            return new[] { new PlotData(Text("plot"), new PlotAxis("中心からの距離 r（cm）", 0, 30), y, series, new[] { new PlotMarker(g.RCm, g.Field, "r = " + g.RCm + " cm") }) };
        }

        protected override IEnumerable<string> TextKeys => new[]
        {
            "result:q,f,e,dir", "dir.out", "dir.in", "dir.zero", "step.enclosed.title", "step.enclosed.shell:q", "step.enclosed.ball:q", "step.enclosed.line:q", "step.enclosed.plane:q",
            "step.flux.title", "step.flux:q,f", "step.field.title", "step.field:f,a,e", "plot", "plot.point",
        };

        private static double E(object r) => ((GaussResult)r).Field;
        private static bool Round(IReadOnlyDictionary<string, int> v) => v["shape"] <= (int)ChargeShape.Ball;

        protected override IReadOnlyList<Change> ChangeList => changes;
        private static readonly IReadOnlyList<Change> changes = new[]
        {
            new Change("r.field", "r", 2, E, FieldTexts.Field),
            new Change("r.half", "r", 0.5, E, FieldTexts.Field),
            new Change("r.flux", "r", 2, r => ((GaussResult)r).Flux, Flux, Round),
            new Change("radius", "rr", 0.5, E, FieldTexts.Field, v => Round(v) && v["r"] > v["rr"]),
            new Change("q", "q", 0.5, r => ((GaussResult)r).Flux, Flux, Round),
            new Change("lam", "lam", 2, E, FieldTexts.Field, v => v["shape"] == (int)ChargeShape.Line),
            new Change("sig", "sig", 2, E, FieldTexts.Field, v => v["shape"] == (int)ChargeShape.Plane),
        };

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("flux", "in,out", "all,abs,charge"), ("ball", "q,R,r", "whole,square,linear"), ("field", "body,r", "power,both,cm"), ("ratio", "body,r,r2", ""),
        };

        private string Body(GaussResult r) => Text("option.shape." + (int)r.Shape) + "（" + (r.Shape <= ChargeShape.Ball ? "Q = " + Signed(r.RawAmount) + " nC、R = " + r.RadiusCm + " cm"
            : r.Shape == ChargeShape.Line ? "λ = " + Signed(r.RawAmount) + " nC/m" : "σ = " + Signed(r.RawAmount) + " nC/m²") + "）";

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            LabExerciseData Data(IReadOnlyDictionary<string, int> v) => new LabExerciseData(v, ResultOf(v));
            switch (kind)
            {
                case "flux":
                {
                    int a = NonZero(rng, 9), b = NonZero(rng, 9), o = NonZero(rng, 9);
                    while (a + b == 0) b = NonZero(rng, 9);
                    var f = SymmetricCharge.Flux((a + b) * 1e-9);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.flux.prompt", "in", Signed(a) + " nC と " + Signed(b) + " nC", "out", Signed(o) + " nC"), null, f, Flux, new[]
                    {
                        ("all", SymmetricCharge.Flux((a + b + o) * 1e-9)), ("abs", SymmetricCharge.Flux((System.Math.Abs(a) + System.Math.Abs(b)) * 1e-9)), ("charge", (a + b) * 1e-9),
                    }, new[] { "中の電気量の合計 " + Signed(a + b) + " nC", "Φ = Qin/ε0 = " + Flux(f) });
                }
                case "ball":
                {
                    var R = Pick(rng, 4, 6, 8, 10, 12, 20);
                    var d = Data(Case(ChargeShape.Ball, NonZero(rng, 10), R, R / 2));
                    var r = (GaussResult)d.Result;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.ball.prompt", "q", Signed(r.RawAmount) + " nC", "R", R + " cm", "r", R / 2 + " cm"), d, r.Enclosed, Coulombs, new[]
                    {
                        ("whole", r.Amount), ("square", r.Amount / 4), ("linear", r.Amount / 2),
                    }, new[] { "体積の比 (r/R)³ = 1/8", "Qin = " + Coulombs(r.Enclosed) });
                }
                case "field":
                {
                    var d = Data(DrawValues(() => Case((ChargeShape)rng.Next(0, 4), NonZero(rng, 10), rng.Next(3, 13), Pick(rng, 5, 10, 15, 20)), x => ((GaussResult)x).Shape != ChargeShape.Ball || ((GaussResult)x).R >= ((GaussResult)x).Radius));
                    var r = (GaussResult)d.Result;
                    double e = r.Field, k = PhysicalConstants.Coulomb;
                    var power = r.Shape == ChargeShape.Plane ? SymmetricCharge.Flux(r.Amount) / (4 * System.Math.PI * r.R * r.R)
                        : r.Shape == ChargeShape.Line ? SymmetricCharge.Flux(r.Amount) / (2 * System.Math.PI * r.R * r.R) : e == 0 ? k * r.Amount / (r.R * r.R) : k * r.Amount / r.R;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.field.prompt", "body", Body(r), "r", r.RCm + " cm"), d, e, FieldTexts.Field, new[]
                    {
                        ("power", power), ("both", r.Shape == ChargeShape.Plane ? 2 * e : e == 0 ? k * r.Amount / (r.Radius * r.Radius) : e / 2),
                        ("cm", r.Shape == ChargeShape.Line ? e / 100 : e == 0 ? -k * r.Amount / (r.R * r.R) : e * 1e-4),
                    }, new[] { "中の電気量・面積から：E = Φ/面積 = " + FieldTexts.Field(e) });
                }
                default:
                {
                    var d = Data(DrawValues(() => Case((ChargeShape)rng.Next(0, 4), NonZero(rng, 10), Pick(rng, 4, 20), Pick(rng, 5, 6, 8, 10)),
                        x => { var g = (GaussResult)x; return g.Field != 0 && RatioId(g.At(2 * g.RCm).Field / g.Field) != null; }));
                    var r = (GaussResult)d.Result;
                    var far = r.At(2 * r.RCm);
                    return RatioQuestion(kind, seed, Fill("exercise.ratio.prompt", "body", Body(r), "r", r.RCm + " cm", "r2", 2 * r.RCm + " cm"), d, far.Field / r.Field,
                        new[] { FieldTexts.Field(r.Field) + " → " + FieldTexts.Field(far.Field) });
                }
            }
        }
    }

    /// <summary>2 階の実験 2 の計算結果。</summary>
    public sealed class GaussResult
    {
        private readonly IReadOnlyDictionary<string, int> v;

        public GaussResult(IReadOnlyDictionary<string, int> values)
        {
            v = values;
            Shape = (ChargeShape)v["shape"];
            RawAmount = v[Shape <= ChargeShape.Ball ? "q" : Shape == ChargeShape.Line ? "lam" : "sig"];
            Amount = RawAmount * PhysicalConstants.NanoCoulomb;
            RadiusCm = v["rr"]; Radius = RadiusCm / 100.0;
            RCm = v["r"]; R = RCm / 100.0;
            Enclosed = SymmetricCharge.Enclosed(Shape, Amount, Radius, R, GaussLesson.SurfaceLength, GaussLesson.SurfaceArea);
            Flux = SymmetricCharge.Flux(Enclosed);
            Area = SymmetricCharge.CrossedArea(Shape, R, GaussLesson.SurfaceLength, GaussLesson.SurfaceArea);
            Field = Flux / Area;
        }

        public ChargeShape Shape { get; }
        /// <summary>電気量（nC、nC/m、nC/m²）と、SI の値。</summary>
        public int RawAmount { get; }
        public double Amount { get; }
        public int RadiusCm { get; }
        public double Radius { get; }
        /// <summary>閉じた面の半径（平面では面からの距離）。</summary>
        public int RCm { get; }
        public double R { get; }
        public double Enclosed { get; }
        public double Flux { get; }
        public double Area { get; }
        /// <summary>電場（外向きが正）。</summary>
        public double Field { get; }
        public GaussResult At(int rCm) => new GaussResult(v.ToDictionary(kv => kv.Key, kv => kv.Key == "r" ? rCm : kv.Value));
    }
}
