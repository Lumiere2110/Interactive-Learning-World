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
    public enum ForceCase { Particle, Wire, Pair }

    /// <summary>
    /// 3 階の実験 2「磁場が電流・荷電粒子におよぼす力」。粒子では磁場が上（+z）、電場が奥（+y）、速度が右（+x）と上の間。
    /// 導線では電流が右（+x）、磁場は水平面の中で導線と角度 θ。内容の元：docs/CURRICULUM.md §1-8。
    /// </summary>
    [Lesson(IdText)]
    public sealed class MagneticForceLesson : LabLesson
    {
        public const string IdText = "physics.magnetism.force";
        /// <summary>この速さを超える組み合わせは、相対論が要るので扱わない（光の速さの 1/10）。</summary>
        public const double MaxSpeed = PhysicalConstants.SpeedOfLight / 10;

        public MagneticForceLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3),
            LabField.Option("kind", "setup", 3),
            new LabField("v", "setup", 1, 10, v => v + "×10^5 m/s"),
            new LabField("th", "setup", 0, 6, v => v * 15 + "°"),
            new LabField("b", "setup", -50, 50, v => Signed(v) + " mT"),
            new LabField("e", "setup", 0, 20, v => v + " kV/m"),
            new LabField("i1", "setup", -10, 10, v => Signed(v) + " A"),
            new LabField("len", "setup", 5, 50, v => v + " cm"),
            new LabField("wb", "setup", 0, 50, v => v * 10 + " mT"),
            new LabField("wth", "setup", 0, 12, v => v * 15 + "°"),
            new LabField("i2", "setup", -10, 10, v => Signed(v) + " A"),
            new LabField("d", "setup", 2, 30, v => v + " cm"),
        }) { }

        private static IReadOnlyDictionary<string, int> Base(int mode) =>
            Set("mode", mode, "kind", 0, "v", 2, "th", 6, "b", 20, "e", 0, "i1", 5, "len", 20, "wb", 20, "wth", 2, "i2", 5, "d", 10);
        public static IReadOnlyDictionary<string, int> Particle(int kind, int v, int th, int b, int e) => With(Base(0), "kind", kind, "v", v, "th", th, "b", b, "e", e);
        public static IReadOnlyDictionary<string, int> Wire(int i, int len, int b, int th) => With(Base(1), "i1", i, "len", len, "wb", b, "wth", th);
        public static IReadOnlyDictionary<string, int> Pair(int i1, int i2, int d) => With(Base(2), "i1", i1, "i2", i2, "d", d);

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("circle", Particle(0, 2, 6, 20, 0)), new LabPreset("helix", Particle(0, 2, 4, 20, 0)), new LabPreset("selector", Particle(0, 2, 6, 20, 4)),
            new LabPreset("wire", Wire(5, 20, 20, 2)), new LabPreset("pair", Pair(5, 5, 10)),
        };

        public override bool Uses(string id, IReadOnlyDictionary<string, int> v)
        {
            switch (id)
            {
                case "kind": case "v": case "th": case "b": case "e": return v["mode"] == 0;
                case "i1": return v["mode"] > 0;
                case "len": case "wb": case "wth": return v["mode"] == 1;
                case "i2": case "d": return v["mode"] == 2;
                default: return true;
            }
        }

        protected override string CombinationProblem(IReadOnlyDictionary<string, int> v) =>
            v["mode"] == 0 && v["b"] != 0 && v["e"] != 0 && v["v"] * 1e5 + 2 * v["e"] * 1e6 / System.Math.Abs(v["b"]) > MaxSpeed
                ? "この電場と磁場では粒子が光の速さの 1/10 を超えて、この式（相対論なし）が使えない。電場を弱くするか、磁場を強くする。" : null;

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new MagneticForceResult(v);
            CalculationStep Step(string key, params string[] a) => new CalculationStep(Text("step." + key + ".title"), Fill("step." + key + ".text", a));
            if (r.Case == ForceCase.Wire) return (r, new[] { Step("wire", "i", Signed(r.I1) + " A", "l", (r.LengthM).ToString("0.00") + " m", "b", Tesla(r.WireB), "th", r.WireDegrees + "°", "f", Newton(r.WireForce)) });
            if (r.Case == ForceCase.Pair) return (r, new[] { Step("pair", "i1", Signed(r.I1) + " A", "i2", Signed(r.I2) + " A", "d", r.DistanceM.ToString("0.00") + " m", "f", SiFormat.Format(r.PairForce, "N/m")) });
            var list = new List<CalculationStep>
            {
                Step("magnetic", "q", SiFormat.Scientific(r.Charge, 4) + " C", "v", SiFormat.Scientific(r.Speed) + " m/s", "b", Tesla(r.B), "th", r.Degrees + "°", "f", Newton(r.MagneticForce)),
                Step("net", "fe", Newton(r.ElectricForce), "f", Newton(r.Force)),
            };
            if (r.Circles) list.Add(Step("circle", "r", Meter(r.Radius), "t", SiFormat.Format(r.Period, "s"), "p", Meter(r.Pitch)));
            return (r, list);
        }

        private string Side(double y) => Text(y > 0 ? "choice.far" : y < 0 ? "choice.near" : "choice.none");

        public override string ResultText(object result)
        {
            var r = (MagneticForceResult)result;
            if (r.Case == ForceCase.Wire) return Fill("result.wire", "f", Newton(System.Math.Abs(r.WireForce)), "dir", Text(r.WireForce > 0 ? "choice.up" : r.WireForce < 0 ? "choice.down" : "choice.none"));
            if (r.Case == ForceCase.Pair) return Fill("result.pair", "f", SiFormat.Format(System.Math.Abs(r.PairForce), "N/m"), "dir", Text("choice." + PairWord(r)));
            var s = Fill("result.particle", "f", Newton(System.Math.Abs(r.Force)), "dir", Side(r.Force));
            return s + "\n" + (r.Circles ? Fill("result.circle", "r", Meter(r.Radius), "t", SiFormat.Format(r.Period, "s")) : Text(r.Force == 0 ? "result.straight" : "result.bend"));
        }

        private static string PairWord(MagneticForceResult r) => r.PairForce > 0 ? "attract" : r.PairForce < 0 ? "repel" : "none";

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (MagneticForceResult)result;
            if (r.Case == ForceCase.Wire)
            {
                var s = PlotSeries.Of("F", deg => r.I1 * r.LengthM * r.WireB * System.Math.Sin(deg * System.Math.PI / 180) * 1e3, 0, 180, false, 181);
                return new[] { new PlotData(Text("plot.wire"), new PlotAxis(Text("plot.theta"), 0, 180), PlotAxis.Covering(Text("plot.up"), s.Points.Select(p => p.y)), new[] { s }, new[] { new PlotMarker(r.WireDegrees, r.WireForce * 1e3, r.WireDegrees + "°") }) };
            }
            if (r.Case == ForceCase.Pair)
            {
                var s = PlotSeries.Of("F/L", cm => Magnetostatics.ParallelForce(r.I1, r.I2, cm / 100) * 1e6, 2, 30, false, 281);
                return new[] { new PlotData(Text("plot.pair"), new PlotAxis(Text("plot.d"), 0, 30), PlotAxis.Covering(Text("plot.attract"), s.Points.Select(p => p.y)), new[] { s }, new[] { new PlotMarker(r.DistanceM * 100, r.PairForce * 1e6, (r.DistanceM * 100).ToString("0") + " cm") }) };
            }
            var sin = MagneticForceResult.Sin(r.Degrees);
            var f = PlotSeries.Of("F", v => r.Charge * (r.E - v * 1e5 * r.B * sin) * 1e15, 0, 10);
            var list = new List<PlotData> { new PlotData(Text("plot.force"), new PlotAxis(Text("plot.v"), 0, 10), PlotAxis.Covering(Text("plot.far"), f.Points.Select(p => p.y)), new[] { f }, new[] { new PlotMarker(r.Speed / 1e5, r.Force * 1e15, "v") }) };
            if (r.Circles)
            {
                var c = PlotSeries.Of("r", v => ChargedParticle.Radius(r.Mass, r.Charge, v * 1e5 * sin, r.B) * 100, 0, 10);
                list.Add(new PlotData(Text("plot.radius"), new PlotAxis(Text("plot.v"), 0, 10), PlotAxis.Covering("r（cm）", c.Points.Select(p => p.y)), new[] { c }, new[] { new PlotMarker(r.Speed / 1e5, r.Radius * 100, "r") }));
            }
            return list;
        }

        protected override IEnumerable<string> TextKeys => new[]
        {
            "result.particle:f,dir", "result.circle:r,t", "result.straight", "result.bend", "result.wire:f,dir", "result.pair:f,dir",
            "step.magnetic.title", "step.magnetic.text:q,v,b,th,f", "step.net.title", "step.net.text:fe,f", "step.circle.title", "step.circle.text:r,t,p",
            "step.wire.title", "step.wire.text:i,l,b,th,f", "step.pair.title", "step.pair.text:i1,i2,d,f",
            "plot.force", "plot.v", "plot.far", "plot.radius", "plot.wire", "plot.theta", "plot.up", "plot.pair", "plot.d", "plot.attract", "choice.none", "choice.attract", "choice.repel",
            "exercise.direction.positive", "exercise.direction.negative",
        }.Concat(DirectionKeys);

        private static MagneticForceResult R(object r) => (MagneticForceResult)r;
        private static double Pull(object r) => R(r).PairForce;
        private static string PairF(double f) => SiFormat.Format(f, "N/m");
        private static bool Circle(IReadOnlyDictionary<string, int> v) => v["mode"] == 0 && v["b"] != 0 && v["e"] == 0 && v["th"] != 0;
        private static string Second(double t) => SiFormat.Format(t, "s");

        protected override IReadOnlyList<Change> ChangeList => changes;
        private static readonly IReadOnlyList<Change> changes = new[]
        {
            new Change("v.r", "v", 2, r => R(r).Radius, Meter, Circle),
            new Change("v.t", "v", 2, r => R(r).Period, Second, Circle),
            new Change("b.r", "b", 2, r => R(r).Radius, Meter, Circle),
            new Change("sign", v => With(v, "kind", v["kind"] == 1 ? 0 : 1), r => R(r).Force, Newton, Circle, new[] { "far", "near", "none" }, (a, b) => R(b).Force > 0 ? "far" : R(b).Force < 0 ? "near" : "none"),
            new Change("select", v => With(v, "v", v["v"] * 2), r => R(r).Force, Newton, v => v["mode"] == 0 && v["e"] != 0, new[] { "far", "near", "none" }, (a, b) => R(b).Force > 0 ? "far" : R(b).Force < 0 ? "near" : "none"),
            new Change("wire.len", "len", 2, r => R(r).WireForce, Newton, v => v["mode"] == 1),
            new Change("wire.angle", v => v["wth"] == 2 ? With(v, "wth", 6) : null, r => R(r).WireForce, Newton, v => v["mode"] == 1),
            new Change("pair.d", "d", 2, Pull, PairF, v => v["mode"] == 2),
            new Change("pair.both", v => With(v, "i1", v["i1"] * 2, "i2", v["i2"] * 2), Pull, PairF, v => v["mode"] == 2),
            new Change("pair.flip", v => v["i2"] == 0 ? null : With(v, "i2", -v["i2"]), Pull, PairF, v => v["mode"] == 2 && v["i1"] != 0, new[] { "attract", "repel", "none" }, (a, b) => PairWord(R(b))),
        };

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("direction", "charge,v,b", "opposite,along"), ("radius", "kind,v,b", "inverse,charge,period"), ("selector", "e,b", "product,unit"), ("pair", "i1,i2,d", "square,pi,cm"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "direction":
                {
                    var positive = rng.Next(0, 2) == 0;
                    var (v, b) = Perpendicular(rng);
                    var correct = DirectionOf(ChargedParticle.Force(positive ? 1 : -1, Directions[v], Vec3.Zero, Directions[b]));
                    var mistakes = new Dictionary<string, string> { { Opposite(correct), "opposite" } };
                    foreach (var d in new[] { v, b, Opposite(v), Opposite(b) }) mistakes[d] = "along";
                    return ChoiceQuestion(kind, seed, Fill("exercise.direction.prompt", "charge", Text("exercise.direction." + (positive ? "positive" : "negative")), "v", Text("choice." + v), "b", Text("choice." + b)), null,
                        DirectionIds, correct, new[] { Text("exercise.direction.hint1") }, mistakes);
                }
                case "radius":
                {
                    var values = Particle(rng.Next(0, 3), rng.Next(1, 11), 6, Pick(rng, 5, 10, 20, 25, 40, 50), 0);
                    var r = R(ResultOf(values));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.radius.prompt", "kind", Text("option.kind." + values["kind"]), "v", values["v"] + "×10^5 m/s", "b", values["b"] + " mT"), new LabExerciseData(values, r), r.Radius, Meter, new[]
                    {
                        ("inverse", 1 / r.Radius), ("charge", r.Kind == 2 ? 2 * r.Radius : r.Radius / 1000), ("period", r.Radius * 2 * System.Math.PI),
                    }, new[] { "r = mv/(|q|B) = " + Meter(r.Radius) });
                }
                case "selector":
                {
                    int e = rng.Next(1, 21), b = Pick(rng, 10, 20, 25, 40, 50);
                    var speed = e * 1000.0 / (b * 1e-3);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.selector.prompt", "e", e + " kV/m", "b", b + " mT"), null, speed, x => SiFormat.Scientific(x) + " m/s", new[]
                    {
                        ("product", e * 1000.0 * (b * 1e-3)), ("unit", e * 1000.0 / b),
                    }, new[] { "qE = qvB から v = E/B = " + SiFormat.Scientific(speed) + " m/s" });
                }
                default:
                {
                    int i1 = rng.Next(1, 11), i2 = rng.Next(1, 11), d = rng.Next(2, 31);
                    var values = Pair(i1, i2, d);
                    var f = Pull(ResultOf(values));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.pair.prompt", "i1", i1 + " A", "i2", i2 + " A", "d", d + " cm"), new LabExerciseData(values, ResultOf(values)), f, PairF, new[]
                    {
                        ("square", f / (d / 100.0)), ("pi", f * System.Math.PI), ("cm", f / 100),
                    }, new[] { "F/L = μ0 I1 I2/(2πd) = " + PairF(f) });
                }
            }
        }
    }

    /// <summary>「磁場の力」の計算結果。粒子の力は奥（+y）が正、導線の力は上（+z）が正、平行電流の力は引き合う向きが正。</summary>
    public sealed class MagneticForceResult
    {
        private const int TraceSteps = 600;

        public MagneticForceResult(IReadOnlyDictionary<string, int> v)
        {
            Case = (ForceCase)v["mode"];
            Kind = v["kind"];
            Charge = (Kind == 1 ? -1 : Kind == 2 ? 2 : 1) * PhysicalConstants.ElementaryCharge;
            Mass = Kind == 1 ? PhysicalConstants.ElectronMass : Kind == 2 ? PhysicalConstants.AlphaMass : PhysicalConstants.ProtonMass;
            Speed = v["v"] * 1e5; Degrees = v["th"] * 15; B = v["b"] / 1000.0; E = v["e"] * 1000.0;
            double sin = Sin(Degrees), cos = Sin(90 - Degrees);
            Velocity = new Vec3(Speed * sin, 0, Speed * cos);
            ElectricForce = Charge * E;
            MagneticForce = -Charge * Speed * B * sin;
            var net = E * 1.0 - Speed * B * sin;
            Force = System.Math.Abs(net) <= 1e-12 * (E + System.Math.Abs(Speed * B)) ? 0 : Charge * net;
            Circles = B != 0 && E == 0 && sin > 0;
            if (B != 0) Period = ChargedParticle.Period(Mass, Charge, B);
            if (Circles) { Radius = ChargedParticle.Radius(Mass, Charge, Speed * sin, B); Pitch = Speed * cos * Period; }

            I1 = v["i1"]; I2 = v["i2"]; LengthM = v["len"] / 100.0; WireB = v["wb"] / 100.0; WireDegrees = v["wth"] * 15; DistanceM = v["d"] / 100.0;
            var ws = Sin(WireDegrees);
            WireField = new Vec3(WireB * Sin(90 - WireDegrees), WireB * ws, 0);
            WireForce = Magnetostatics.WireForce(I1, new Vec3(LengthM, 0, 0), WireField).Z;
            PairForce = Magnetostatics.ParallelForce(I1, I2, DistanceM);
        }

        /// <summary>15° きざみの角度の sin（0・30・90 度などは誤差の無い値）。</summary>
        public static double Sin(int degrees)
        {
            if (degrees < 0) return -Sin(-degrees);
            if (degrees > 90) return Sin(180 - degrees);
            return degrees == 0 ? 0 : degrees == 30 ? 0.5 : degrees == 90 ? 1 : System.Math.Sin(degrees * System.Math.PI / 180);
        }

        /// <summary>軌道（はじめの位置が原点）。磁場があれば 1.5 周期、無ければ 10 cm 進む間。</summary>
        public IReadOnlyList<Vec3> Trace()
        {
            var a = System.Math.Abs(ElectricForce) / Mass;
            var time = B != 0 ? 1.5 * Period : a > 0 ? System.Math.Min(0.1 / Speed, System.Math.Sqrt(0.2 / a)) : 0.1 / Speed;
            return ChargedParticle.Trace(Charge, Mass, Velocity, new Vec3(0, E, 0), new Vec3(0, 0, B), time, TraceSteps, out _);
        }

        public ForceCase Case { get; }
        /// <summary>0 = 陽子、1 = 電子、2 = α 粒子。</summary>
        public int Kind { get; }
        public double Charge { get; }
        public double Mass { get; }
        public double Speed { get; }
        public int Degrees { get; }
        public Vec3 Velocity { get; }
        public double B { get; }
        public double E { get; }
        public double ElectricForce { get; }
        public double MagneticForce { get; }
        public double Force { get; }
        /// <summary>円かせんの運動になるか（磁場だけで、磁場に垂直な速さがある）。</summary>
        public bool Circles { get; }
        public double Radius { get; }
        public double Period { get; }
        /// <summary>1 周する間に磁場の向きに進む長さ。</summary>
        public double Pitch { get; }
        public int I1 { get; }
        public int I2 { get; }
        public double LengthM { get; }
        public double WireB { get; }
        public Vec3 WireField { get; }
        public int WireDegrees { get; }
        public double WireForce { get; }
        public double DistanceM { get; }
        public double PairForce { get; }
    }
}
