using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Physics;
using ILW.Models.Physics.Display;
using ILW.Models.Physics.Magnetism;
using ILW.Plots;
using static ILW.Lessons.Physics.Magnetism.MagnetismTexts;

namespace ILW.Lessons.Physics.Magnetism
{
    public enum WaveCase { Displacement, Wave }

    /// <summary>5 階の実験「マクスウェル方程式と電磁波」。充電中の極板の間の変位電流と、進む平面波。題材の元：docs/CURRICULUM.md の表の 10 番。</summary>
    [Lesson(IdText)]
    public sealed class WaveLesson : LabLesson
    {
        public const string IdText = "physics.emwave.maxwell";
        /// <summary>波を描く長さ（m）と、1 周期を分ける数。</summary>
        public const double Span = 0.60;
        public const int PhaseSteps = 8;

        public WaveLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 2),
            new LabField("cur", "setup", 1, 20, v => (v / 10.0).ToString("0.0") + " A"),
            new LabField("plate", "setup", 2, 10, v => v + " cm"),
            new LabField("r", "setup", 1, 20, v => v + " cm"),
            new LabField("freq", "setup", 3, 30, v => (v / 10.0).ToString("0.0") + " GHz"),
            new LabField("er", "setup", 1, 9, v => v.ToString()),
            new LabField("e0", "setup", 1, 100, v => v + " V/m"),
            new LabField("t", "setup", 0, PhaseSteps, v => v + "/" + PhaseSteps + " 周期"),
        }) { }

        public static IReadOnlyDictionary<string, int> Displacement(int cur, int plate, int r) => Set("mode", 0, "cur", cur, "plate", plate, "r", r, "freq", 10, "er", 1, "e0", 10, "t", 0);
        public static IReadOnlyDictionary<string, int> Wave(int freq, int er, int e0, int t) => Set("mode", 1, "cur", 10, "plate", 10, "r", 5, "freq", freq, "er", er, "e0", e0, "t", t);

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("vacuum", Wave(10, 1, 10, 0)), new LabPreset("medium", Wave(10, 4, 10, 0)), new LabPreset("inside", Displacement(10, 10, 5)), new LabPreset("outside", Displacement(10, 5, 10)),
        };

        public override bool Uses(string id, IReadOnlyDictionary<string, int> v) =>
            id == "mode" || (id == "cur" || id == "plate" || id == "r" ? v["mode"] == 0 : v["mode"] == 1);

        private static string FieldText(double e) => SiFormat.Format(e, "V/m");
        private static string SpeedText(double v) => SiFormat.Scientific(v) + " m/s";
        private static string Watt(double s) => SiFormat.Format(s, "W/m²");

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new WaveResult(v);
            CalculationStep Step(string key, params string[] a) => new CalculationStep(Text("step." + key + ".title"), Fill("step." + key + ".text", a));
            if (r.Case == WaveCase.Displacement)
                return (r, new[]
                {
                    Step("rate", "i", Ampere(r.Current), "s", SiFormat.Scientific(r.PlateArea) + " m²", "rate", SiFormat.Scientific(r.FieldRate) + " V/(m·s)"),
                    Step(r.R < r.Plate ? "inside" : "outside", "id", Ampere(r.Displacement)),
                    Step("field", "id", Ampere(r.Displacement), "r", r.R.ToString("0.00") + " m", "b", Tesla(r.B)),
                });
            return (r, new[]
            {
                Step("speed", "er", r.Er.ToString(), "v", SpeedText(r.Speed)), Step("length", "f", SiFormat.Format(r.Frequency, "Hz"), "l", Meter(r.Wavelength)),
                Step("amplitude", "e", FieldText(r.E0), "b", Tesla(r.B0)), Step("intensity", "s", Watt(r.Intensity)),
            });
        }

        public override string ResultText(object result)
        {
            var r = (WaveResult)result;
            return r.Case == WaveCase.Displacement ? Fill("result.displacement", "id", Ampere(r.Displacement), "b", Tesla(r.B), "wire", Tesla(r.WireB))
                : Fill("result.wave", "v", SpeedText(r.Speed), "l", Meter(r.Wavelength), "b", Tesla(r.B0), "s", Watt(r.Intensity));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (WaveResult)result;
            if (r.Case == WaveCase.Displacement)
            {
                var gap = PlotSeries.Of(Text("plot.gap"), cm => Waves.FieldBetweenPlates(r.Current, r.Plate, cm / 100) * 1e6, 0.1, 20, false, 200);
                // 導線のまわりは、極板の半径より外だけ描く（中では大きくなりすぎて、比べたい線が読めない）
                var wire = PlotSeries.Of(Text("plot.wire"), cm => Magnetostatics.WireMagnitude(r.Current, cm / 100) * 1e6, r.Plate * 50, 20, false, 200, true);
                return new[] { new PlotData(Text("plot.displacement"), new PlotAxis(Text("plot.r"), 0, 20), PlotAxis.Covering("B（μT）", gap.Points.Concat(wire.Points).Select(p => p.y)), new[] { gap, wire }, new[] { new PlotMarker(r.R * 100, r.B * 1e6, "r") }) };
            }
            PlotData One(string key, string axis, double amplitude, System.Func<double, double> f)
            {
                var s = PlotSeries.Of(axis, x => f(x / 100), 0, Span * 100, false, 600);
                return new PlotData(Text(key), new PlotAxis(Text("plot.x"), 0, Span * 100), PlotAxis.Covering(axis, new[] { -amplitude, amplitude }), new[] { s });
            }
            return new[] { One("plot.e", "E（V/m）", r.E0, r.FieldAt), One("plot.b", "B（nT）", r.B0 * 1e9, x => r.FieldAt(x) / r.Speed * 1e9) };
        }

        protected override IEnumerable<string> TextKeys => new[]
        {
            "result.displacement:id,b,wire", "result.wave:v,l,b,s", "step.rate.title", "step.rate.text:i,s,rate", "step.inside.title", "step.inside.text:id", "step.outside.title", "step.outside.text:id",
            "step.field.title", "step.field.text:id,r,b", "step.speed.title", "step.speed.text:er,v", "step.length.title", "step.length.text:f,l", "step.amplitude.title", "step.amplitude.text:e,b",
            "step.intensity.title", "step.intensity.text:s", "plot.gap", "plot.wire", "plot.displacement", "plot.r", "plot.x", "plot.e", "plot.b",
        }.Concat(DirectionKeys);

        private static WaveResult R(object r) => (WaveResult)r;
        private static bool IsWave(IReadOnlyDictionary<string, int> v) => v["mode"] == 1;
        private static bool Inside(IReadOnlyDictionary<string, int> v) => v["mode"] == 0 && 2 * v["r"] <= v["plate"];
        private static bool Outside(IReadOnlyDictionary<string, int> v) => v["mode"] == 0 && v["r"] >= v["plate"];

        protected override IReadOnlyList<Change> ChangeList => changes;
        private static readonly IReadOnlyList<Change> changes = new[]
        {
            new Change("freq.length", "freq", 2, r => R(r).Wavelength, Meter, IsWave),
            new Change("freq.speed", "freq", 2, r => R(r).Speed, SpeedText, IsWave),
            new Change("er.speed", v => v["er"] == 1 ? With(v, "er", 4) : v["er"] == 4 ? With(v, "er", 1) : null, r => R(r).Speed, SpeedText, IsWave),
            new Change("e0.b", "e0", 2, r => R(r).B0, Tesla, IsWave),
            new Change("e0.power", "e0", 2, r => R(r).Intensity, Watt, IsWave),
            new Change("r.in", "r", 2, r => R(r).B, Tesla, Inside),
            new Change("r.id", "r", 2, r => R(r).Displacement, Ampere, Inside),
            new Change("r.out", "r", 2, r => R(r).B, Tesla, Outside),
            new Change("cur", "cur", 2, r => R(r).B, Tesla, v => v["mode"] == 0),
        };

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("direction", "e,b", "opposite,along"), ("length", "f,er", "vacuum,root,inverse"), ("amplitude", "e", "product,same"), ("displacement", "i,plate,r", "whole,linear"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "direction":
                {
                    var (e, b) = Perpendicular(rng);
                    var correct = DirectionOf(Vec3.Cross(Directions[e], Directions[b]));
                    var mistakes = new Dictionary<string, string> { { Opposite(correct), "opposite" } };
                    foreach (var d in new[] { e, b, Opposite(e), Opposite(b) }) mistakes[d] = "along";
                    return ChoiceQuestion(kind, seed, Fill("exercise.direction.prompt", "e", Text("choice." + e), "b", Text("choice." + b)), null, DirectionIds, correct, new[] { Text("exercise.direction.hint2") }, mistakes);
                }
                case "length":
                {
                    int f = rng.Next(3, 31), er = Pick(rng, 2, 3, 4, 6, 9);
                    var r = R(ResultOf(Wave(f, er, 10, 0)));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.length.prompt", "f", (f / 10.0).ToString("0.0") + " GHz", "er", er.ToString()), null, r.Wavelength, Meter, new[]
                    {
                        ("vacuum", Waves.Speed(1) / r.Frequency), ("root", Waves.Speed(1) / er / r.Frequency), ("inverse", r.Frequency / r.Speed),
                    }, new[] { "v = c/√εr = " + SpeedText(r.Speed), "λ = v/f = " + Meter(r.Wavelength) });
                }
                case "amplitude":
                {
                    var e = rng.Next(1, 101);
                    var b = Waves.MagneticAmplitude(e, Waves.Speed(1));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.amplitude.prompt", "e", e + " V/m"), null, b, x => SiFormat.Scientific(x) + " T", new[]
                    {
                        ("product", e * Waves.Speed(1)), ("same", (double)e),
                    }, new[] { "B0 = E0/c = " + Tesla(b) });
                }
                default:
                {
                    int cur = rng.Next(1, 21), plate = Pick(rng, 4, 6, 8, 10);
                    var v = Displacement(cur, plate, plate / 2);
                    var r = R(ResultOf(v));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.displacement.prompt", "i", (cur / 10.0).ToString("0.0") + " A", "plate", plate + " cm", "r", plate / 2 + " cm"), new LabExerciseData(v, r), r.Displacement, Ampere, new[]
                    {
                        ("whole", r.Current), ("linear", r.Current / 2),
                    }, new[] { "面積の比 (r/R)² = 1/4", "Id = " + Ampere(r.Displacement) });
                }
            }
        }
    }

    /// <summary>「電磁波」の計算結果。波は右（+x）へ進み、電場が上（+z）、磁場が手前（−y）に振れる向きを正とする（E×B が進む向き）。</summary>
    public sealed class WaveResult
    {
        public WaveResult(IReadOnlyDictionary<string, int> v)
        {
            Case = (WaveCase)v["mode"];
            Current = v["cur"] / 10.0; Plate = v["plate"] / 100.0; R = v["r"] / 100.0;
            PlateArea = System.Math.PI * Plate * Plate;
            FieldRate = Waves.FieldRate(Current, PlateArea);
            Displacement = Waves.DisplacementCurrent(Current, Plate, R);
            B = Waves.FieldBetweenPlates(Current, Plate, R);
            WireB = Magnetostatics.WireMagnitude(Current, R);
            Frequency = v["freq"] * 1e8; Er = v["er"]; E0 = v["e0"]; Phase = v["t"] / (double)WaveLesson.PhaseSteps;
            Speed = Waves.Speed(Er);
            Wavelength = Speed / Frequency;
            B0 = Waves.MagneticAmplitude(E0, Speed);
            Intensity = Waves.Intensity(E0, Er);
        }

        /// <summary>位置 x（m）の電場。E = E0 sin 2π(x/λ − t/T)。</summary>
        public double FieldAt(double x) => FieldAt(x, Phase);
        /// <param name="phase">時刻（周期の何倍か）。</param>
        public double FieldAt(double x, double phase) => E0 * System.Math.Sin(2 * System.Math.PI * (x / Wavelength - phase));

        public WaveCase Case { get; }
        public double Current { get; }
        public double Plate { get; }
        public double R { get; }
        public double PlateArea { get; }
        public double FieldRate { get; }
        public double Displacement { get; }
        public double B { get; }
        /// <summary>同じ距離の、導線のまわりの磁束密度（比べるため）。</summary>
        public double WireB { get; }
        public double Frequency { get; }
        public int Er { get; }
        public double E0 { get; }
        public double B0 { get; }
        public double Speed { get; }
        public double Wavelength { get; }
        public double Intensity { get; }
        /// <summary>時刻（周期の何倍か）。</summary>
        public double Phase { get; }
    }
}
