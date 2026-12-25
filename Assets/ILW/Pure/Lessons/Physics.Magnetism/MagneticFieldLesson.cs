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
    public enum CurrentShape { Wires, Loop, Solenoid }

    /// <summary>3 階の実験 1「電流がつくる磁場」。直線電流（1〜2 本）・円形コイル・ソレノイド。内容の元：docs/CURRICULUM.md §1-7。</summary>
    [Lesson(IdText)]
    public sealed class MagneticFieldLesson : LabLesson
    {
        public const string IdText = "physics.magnetism.field";
        /// <summary>2 本の導線の位置（x = ∓10 cm）。</summary>
        public const int WireCm = 10;

        public MagneticFieldLesson() : base(IdText, new[]
        {
            LabField.Option("mode", "setup", 3),
            new LabField("i1", "setup", -10, 10, v => Signed(v) + " A"),
            new LabField("i2", "setup", -10, 10, v => Signed(v) + " A"),
            new LabField("px", "setup", -25, 25, v => Signed(v) + " cm"),
            new LabField("py", "setup", -25, 25, v => Signed(v) + " cm"),
            new LabField("a", "setup", 2, 20, v => v + " cm"),
            new LabField("turns", "setup", 1, 20, v => v + " 巻き"),
            new LabField("z", "setup", -25, 25, v => Signed(v) + " cm"),
            new LabField("n", "setup", 1, 20, v => v * 100 + " 巻き/m"),
        }) { }

        public static IReadOnlyDictionary<string, int> Wires(int i1, int i2, int px, int py) =>
            Set("mode", 0, "i1", i1, "i2", i2, "px", px, "py", py, "a", 10, "turns", 10, "z", 0, "n", 10);
        public static IReadOnlyDictionary<string, int> Loop(int i, int a, int turns, int z) =>
            Set("mode", 1, "i1", i, "i2", 0, "px", 0, "py", 5, "a", a, "turns", turns, "z", z, "n", 10);
        public static IReadOnlyDictionary<string, int> Coil(int i, int n) =>
            Set("mode", 2, "i1", i, "i2", 0, "px", 0, "py", 5, "a", 10, "turns", 10, "z", 0, "n", n);

        public override IReadOnlyList<LabPreset> Presets { get; } = new[]
        {
            new LabPreset("one", Wires(5, 0, -5, 0)), new LabPreset("two", Wires(4, 2, 0, 0)), new LabPreset("loop", Loop(2, 10, 10, 0)), new LabPreset("solenoid", Coil(2, 10)),
        };

        public override bool Uses(string id, IReadOnlyDictionary<string, int> v)
        {
            switch (id)
            {
                case "i2": case "px": case "py": return v["mode"] == 0;
                case "a": case "turns": case "z": return v["mode"] == 1;
                case "n": return v["mode"] == 2;
                default: return true;
            }
        }

        protected override string CombinationProblem(IReadOnlyDictionary<string, int> v) =>
            v["mode"] == 0 && v["py"] == 0 && ((v["px"] == -WireCm && v["i1"] != 0) || (v["px"] == WireCm && v["i2"] != 0)) ? "観測点が導線の上にある。導線から 1 cm 以上離す。" : null;

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new MagneticFieldResult(v);
            var steps = new List<CalculationStep>();
            CalculationStep Step(string key, params string[] a) => new CalculationStep(Text("step." + key + ".title"), Fill("step." + key + ".text", a));
            if (r.Shape == CurrentShape.Wires)
            {
                string One(int k) => r.Currents[k] == 0 ? Text("none") : Fill("one", "i", Signed(r.Currents[k]) + " A", "r", (r.Distances[k] * 100).ToString("0.0") + " cm", "b", Tesla(Magnetostatics.WireMagnitude(r.Currents[k], r.Distances[k])));
                steps.Add(Step("each", "one", One(0), "two", One(1)));
                steps.Add(Step("sum", "x", Tesla(r.B.X), "y", Tesla(r.B.Y), "b", Tesla(r.Magnitude)));
            }
            else if (r.Shape == CurrentShape.Loop) steps.Add(Step("loop", "n", r.Turns.ToString(), "i", Signed(r.Currents[0]) + " A", "a", r.RadiusCm + " cm", "z", Signed(r.AxisCm) + " cm", "b", Tesla(r.B.X)));
            else steps.Add(Step("solenoid", "n", r.PerMeter + " /m", "i", Signed(r.Currents[0]) + " A", "b", Tesla(r.B.X)));
            steps.Add(Step("h", "b", Tesla(r.Magnitude), "h", SiFormat.Format(r.H, "A/m")));
            return (r, steps);
        }

        public override string ResultText(object result)
        {
            var r = (MagneticFieldResult)result;
            return Fill("result", "b", Tesla(r.Magnitude), "h", SiFormat.Format(r.H, "A/m"), "dir", Direction(r));
        }

        private string Direction(MagneticFieldResult r)
        {
            if (r.Magnitude == 0) return Text("dir.zero");
            if (r.Shape != CurrentShape.Wires) return Text(r.B.X > 0 ? "choice.right" : "choice.left");
            if (r.B.X == 0) return Text(r.B.Y > 0 ? "choice.far" : "choice.near");
            if (r.B.Y == 0) return Text(r.B.X > 0 ? "choice.right" : "choice.left");
            var deg = System.Math.Atan2(r.B.Y, r.B.X) * 180 / System.Math.PI;
            return Fill("dir.angle", "deg", (deg < 0 ? deg + 360 : deg).ToString("0") + "°");
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (MagneticFieldResult)result;
            if (r.Shape == CurrentShape.Wires)
            {
                var series = new List<PlotSeries>();
                var marks = new List<PlotMarker>();
                for (var k = 0; k < 2; k++)
                {
                    if (r.Currents[k] == 0 && (k == 1 || r.Currents[1] != 0)) continue;
                    var i = r.Currents[k];
                    var d = r.Distances[k];
                    if (d > 0) marks.Add(new PlotMarker(d * 100, Magnetostatics.WireMagnitude(i, d) * 1e6, "r" + (k + 1), series.Count));
                    series.Add(PlotSeries.Of(Text("plot.wire" + (k + 1)), cm => Magnetostatics.WireMagnitude(i, cm / 100) * 1e6, 1, 45, false, 441));
                }
                return new[] { new PlotData(Text("plot.wires"), new PlotAxis(Text("plot.r"), 0, 45), PlotAxis.Covering("B（μT）", series.SelectMany(s => s.Points).Select(p => p.y)), series, marks) };
            }
            if (r.Shape == CurrentShape.Loop)
            {
                var s = PlotSeries.Of("B", cm => Magnetostatics.LoopOnAxis(r.Currents[0], r.RadiusCm / 100.0, r.Turns, cm / 100) * 1e6, -30, 30, false, 241);
                return new[] { new PlotData(Text("plot.loop"), new PlotAxis(Text("plot.z"), -30, 30), PlotAxis.Covering(Text("plot.bx"), s.Points.Select(p => p.y)), new[] { s }, new[] { new PlotMarker(r.AxisCm, r.B.X * 1e6, "z = " + r.AxisCm + " cm") }) };
            }
            var line = PlotSeries.Of("B", n => Magnetostatics.Solenoid(r.Currents[0], n) * 1e3, 0, 2000);
            return new[] { new PlotData(Text("plot.solenoid"), new PlotAxis(Text("plot.n"), 0, 2000), PlotAxis.Covering("B（mT）", line.Points.Select(p => p.y)), new[] { line }, new[] { new PlotMarker(r.PerMeter, r.B.X * 1e3, "n = " + r.PerMeter) }) };
        }

        protected override IEnumerable<string> TextKeys => new[]
        {
            "result:b,h,dir", "dir.zero", "dir.angle:deg", "none", "one:i,r,b", "step.each.title", "step.each.text:one,two", "step.sum.title", "step.sum.text:x,y,b",
            "step.loop.title", "step.loop.text:n,i,a,z,b", "step.solenoid.title", "step.solenoid.text:n,i,b", "step.h.title", "step.h.text:b,h",
            "plot.wires", "plot.wire1", "plot.wire2", "plot.r", "plot.loop", "plot.z", "plot.bx", "plot.solenoid", "plot.n", "choice.none",
            "exercise.direction.current.up", "exercise.direction.current.down",
        }.Concat(DirectionKeys.Where(k => k != "choice.up" && k != "choice.down"));

        private static double B(object r) => ((MagneticFieldResult)r).Magnitude;
        private static bool Single(IReadOnlyDictionary<string, int> v) => v["mode"] != 0 || v["i2"] == 0;

        protected override IReadOnlyList<Change> ChangeList => changes;
        private static readonly IReadOnlyList<Change> changes = new[]
        {
            new Change("r", v => With(v, "px", -WireCm + 2 * (v["px"] + WireCm)), B, Tesla, v => v["mode"] == 0 && v["i2"] == 0 && v["py"] == 0),
            new Change("i", "i1", 2, B, Tesla, Single),
            new Change("a", "a", 2, B, Tesla, v => v["mode"] == 1 && v["z"] == 0),
            new Change("turns", "turns", 2, B, Tesla, v => v["mode"] == 1),
            new Change("n", "n", 2, B, Tesla, v => v["mode"] == 2),
            new Change("flip", v => v["i2"] == 0 ? null : With(v, "i2", -v["i2"]), r => ((MagneticFieldResult)r).B.Y, Tesla, v => v["mode"] == 0 && v["py"] == 0 && v["i1"] != 0,
                new[] { "far", "near", "none" }, (a, b) => Vertical((MagneticFieldResult)b)),
        };

        private static string Vertical(MagneticFieldResult r) => r.B.Y > 0 ? "far" : r.B.Y < 0 ? "near" : "none";

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("direction", "current,side", "opposite,radial"), ("wire", "i,r", "square,pi,cm"), ("zero", "i1,i2,d", "swap,middle"), ("solenoid", "turns,len,i", "total,cm,half"),
        };

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            switch (kind)
            {
                case "direction":
                {
                    var up = rng.Next(0, 2) == 0;
                    var side = DirectionIds[rng.Next(0, 4)];
                    var o = Directions[side];
                    Magnetostatics.TryWires(new[] { new LongWire(0, 0, up ? 1 : -1) }, o.X, o.Y, out var b);
                    var correct = DirectionOf(b);
                    var mistakes = new Dictionary<string, string> { { Opposite(correct), "opposite" }, { side, "radial" }, { Opposite(side), "radial" } };
                    return ChoiceQuestion(kind, seed, Fill("exercise.direction.prompt", "current", Text("exercise.direction.current." + (up ? "up" : "down")), "side", Text("choice." + side)), null,
                        new[] { "right", "left", "far", "near" }, correct, new[] { Text("exercise.direction.hint2") }, mistakes);
                }
                case "wire":
                {
                    int i = rng.Next(1, 11), cm = rng.Next(2, 21);
                    var v = Wires(i, 0, -WireCm + cm, 0);
                    var b = B(ResultOf(v));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.wire.prompt", "i", i + " A", "r", cm + " cm"), new LabExerciseData(v, ResultOf(v)), b, Tesla, new[]
                    {
                        ("square", b / (cm / 100.0)), ("pi", b * System.Math.PI), ("cm", b / 100),
                    }, new[] { "B = μ0 I/(2πr) = " + Tesla(b) });
                }
                case "zero":
                {
                    var (i1, i2, d) = Draw(() => (rng.Next(1, 11), rng.Next(1, 11), Pick(rng, 12, 15, 20, 24, 30)), t => t.Item1 != t.Item2 && t.Item3 * t.Item1 % (t.Item1 + t.Item2) == 0);
                    var x = (double)d * i1 / (i1 + i2);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.zero.prompt", "i1", i1 + " A", "i2", i2 + " A", "d", d + " cm"), null, x, c => c.ToString("0.0") + " cm", new[]
                    {
                        ("swap", (double)d * i2 / (i1 + i2)), ("middle", d / 2.0),
                    }, new[] { "I1/r1 = I2/r2、r1 + r2 = " + d + " cm から r1 = " + x.ToString("0.0") + " cm" });
                }
                default:
                {
                    int len = Pick(rng, 20, 25, 40, 50), turns = Pick(rng, 100, 200, 300, 400, 500), i = rng.Next(1, 11);
                    var b = Magnetostatics.Solenoid(i, turns / (len / 100.0));
                    return ValueQuestion(kind, seed, rng, Fill("exercise.solenoid.prompt", "turns", turns + " 巻き", "len", len + " cm", "i", i + " A"), null, b, Tesla, new[]
                    {
                        ("total", Magnetostatics.Solenoid(i, turns)), ("cm", b / 100), ("half", b / 2),
                    }, new[] { "n = " + turns + " ÷ " + (len / 100.0).ToString("0.00") + " m = " + (turns * 100 / len) + " 巻き/m", "B = μ0 n I = " + Tesla(b) });
                }
            }
        }
    }

    /// <summary>「電流がつくる磁場」の計算結果。</summary>
    public sealed class MagneticFieldResult
    {
        public MagneticFieldResult(IReadOnlyDictionary<string, int> v)
        {
            Shape = (CurrentShape)v["mode"];
            Currents = new[] { v["i1"], Shape == CurrentShape.Wires ? v["i2"] : 0 };
            RadiusCm = v["a"]; Turns = v["turns"]; AxisCm = v["z"]; PerMeter = v["n"] * 100;
            Point = new Vec3(v["px"] / 100.0, v["py"] / 100.0, 0);
            const double x = MagneticFieldLesson.WireCm / 100.0;
            WireList = new[] { new LongWire(-x, 0, Currents[0]), new LongWire(x, 0, Currents[1]) }.Where(w => w.Current != 0).ToArray();
            Distances = new[] { Vec3.Distance(Point, new Vec3(-x, 0, 0)), Vec3.Distance(Point, new Vec3(x, 0, 0)) };
            if (Shape == CurrentShape.Wires) { Magnetostatics.TryWires(WireList, Point.X, Point.Y, out var b); B = Clean(b); }
            else B = new Vec3(Shape == CurrentShape.Loop ? Magnetostatics.LoopOnAxis(Currents[0], RadiusCm / 100.0, Turns, AxisCm / 100.0) : Magnetostatics.Solenoid(Currents[0], PerMeter), 0, 0);
            H = Magnitude / PhysicalConstants.VacuumPermeability;
        }

        /// <summary>打ち消し合うはずの成分に残った丸め誤差を 0 にする。</summary>
        private Vec3 Clean(Vec3 b)
        {
            var size = WireList.Sum(w => Magnetostatics.WireMagnitude(w.Current, System.Math.Max(1e-9, Vec3.Distance(Point, new Vec3(w.X, w.Y, 0)))));
            double C(double x) => System.Math.Abs(x) <= size * 1e-12 ? 0 : x;
            return new Vec3(C(b.X), C(b.Y), 0);
        }

        public CurrentShape Shape { get; }
        public IReadOnlyList<int> Currents { get; }
        public IReadOnlyList<LongWire> WireList { get; }
        /// <summary>観測点（直線電流のとき、m）と、2 本の導線からの距離。</summary>
        public Vec3 Point { get; }
        public IReadOnlyList<double> Distances { get; }
        public int RadiusCm { get; }
        public int Turns { get; }
        public int AxisCm { get; }
        public int PerMeter { get; }
        /// <summary>観測点の磁束密度。コイル・ソレノイドでは軸（右向き）が x。</summary>
        public Vec3 B { get; }
        public double Magnitude => B.Length;
        public double H { get; }
    }
}
