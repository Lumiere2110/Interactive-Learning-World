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
using ES = ILW.Models.Physics.Electrostatics.Electrostatics;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>
    /// 電磁気学研究棟 2 階の実験 1「電位と等電位面」。電荷を 3 つまで置き、点 A から B へ電荷 q を運ぶ仕事を、電位の差と電場の線積分の両方で求める。
    /// 教材の内容の下書き：Gemini（2026-12-25）。数値はテストで独立に検算している。
    /// </summary>
    [Lesson(IdText)]
    public sealed class PotentialLesson : LabLesson
    {
        public const string IdText = "physics.electrostatics.potential";

        private static string Cm(int v) => v + " cm";

        private static IReadOnlyList<LabField> MakeFields()
        {
            var list = new List<LabField>();
            foreach (var c in "abc")
            {
                list.Add(new LabField("q" + c, c.ToString(), -10, 10, CoulombTexts.NanoCoulomb));
                list.Add(new LabField("x" + c, c.ToString(), -25, 25, Cm));
                list.Add(new LabField("y" + c, c.ToString(), -15, 15, Cm));
            }
            foreach (var p in "ab")
            {
                list.Add(new LabField(p + "x", "points", -30, 30, Cm));
                list.Add(new LabField(p + "y", "points", -20, 20, Cm));
            }
            list.Add(new LabField("q", "carry", -5, 5, CoulombTexts.NanoCoulomb));
            list.Add(LabField.Option("path", "carry", 2));
            return list;
        }

        public PotentialLesson() : base(IdText, MakeFields()) { }

        public static IReadOnlyDictionary<string, int> Case(int qa, int xa, int ya, int qb, int xb, int yb, int qc, int xc, int yc, int ax, int ay, int bx, int by, int q, int path = 0) =>
            Set("qa", qa, "xa", xa, "ya", ya, "qb", qb, "xb", xb, "yb", yb, "qc", qc, "xc", xc, "yc", yc, "ax", ax, "ay", ay, "bx", bx, "by", by, "q", q, "path", path);

        private static readonly IReadOnlyList<LabPreset> PresetList = new[]
        {
            new LabPreset("unequal", Case(5, -10, 0, -3, 10, 0, 0, 0, 12, 0, 0, 10, 15, 2)),
            new LabPreset("single", Case(4, 0, 0, 0, 10, 0, 0, 0, 12, 10, 0, 20, 0, 3)),
            new LabPreset("dipole", Case(6, -10, 0, -6, 10, 0, 0, 0, 12, -15, -12, 15, -12, -2)),
            new LabPreset("same", Case(4, -10, 0, 4, 10, 0, 0, 0, 12, 0, -12, 25, -12, -3)),
            new LabPreset("three", Case(3, -12, 0, 4, 0, 15, -5, 12, 0, 0, 0, 0, -12, 1)),
        };

        public override IReadOnlyList<LabPreset> Presets => PresetList;

        protected override string CombinationProblem(IReadOnlyDictionary<string, int> v)
        {
            var c = "abc".Select(n => (name: char.ToUpperInvariant(n), q: v["q" + n], x: v["x" + n], y: v["y" + n])).Where(x => x.q != 0).ToList();
            for (var i = 0; i < c.Count; i++)
            {
                for (var j = i + 1; j < c.Count; j++)
                    if (Near(c[i].x, c[i].y, c[j].x, c[j].y)) return "電荷 " + c[i].name + " と " + c[j].name + " が近すぎる（電荷どうしは 2 cm 以上離す）。";
                foreach (var p in "ab")
                    if (Near(c[i].x, c[i].y, v[p + "x"], v[p + "y"]))
                        return "点 " + char.ToUpperInvariant(p) + " が電荷 " + c[i].name + " に近すぎる（2 cm 以上離す。点電荷の位置では電位が決まらない）。";
            }
            return null;
        }

        private static bool Near(int x0, int y0, int x1, int y1) => (x0 - x1) * (x0 - x1) + (y0 - y1) * (y0 - y1) < 4;

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = new PotentialResult(v);
            string Terms(Vec3 p) => r.Charges.Count == 0 ? "電荷なし" : string.Join("、", r.Charges.Select(c =>
                r.NameOf(c) + "：" + Volt(PhysicalConstants.Coulomb * c.Charge / Vec3.Distance(p, c.Position)) + "（r = " + (Vec3.Distance(p, c.Position) * 100).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " cm）"));
            return (r, new[]
            {
                new CalculationStep(Text("step.va.title"), Fill("step.v", "terms", Terms(r.A), "v", Volt(r.VA))),
                new CalculationStep(Text("step.vb.title"), Fill("step.v", "terms", Terms(r.B), "v", Volt(r.VB))),
                new CalculationStep(Text("step.work.title"), Fill("step.work", "q", CoulombTexts.NanoCoulomb(r.Q), "dv", Volt(r.VB - r.VA), "ext", Joule(r.ExternalWork), "elec", Joule(r.ElectricWork))),
                new CalculationStep(Text("step.check.title"), Fill("step.check", "path", Shown("path", v["path"]), "w", r.PathWork.HasValue ? Joule(r.PathWork.Value) : Text("step.check.none"))),
            });
        }

        public static string Volt(double v) => SiFormat.Format(v, "V");
        public static string Joule(double v) => SiFormat.Format(v, "J");

        public override string ResultText(object result)
        {
            var r = (PotentialResult)result;
            return Fill("result", "va", Volt(r.VA), "vb", Volt(r.VB), "ext", Joule(r.ExternalWork), "elec", Joule(r.ElectricWork),
                "ea", FieldTexts.Field(r.FieldA.Length), "eb", FieldTexts.Field(r.FieldB.Length));
        }

        public override IReadOnlyList<PlotData> Plots(object result)
        {
            var r = (PotentialResult)result;
            var pts = r.AlongPath(160);
            var total = pts[pts.Count - 1].s;
            const double cap = 3000;
            var y = PlotAxis.Covering("V（V）", pts.Where(p => !double.IsNaN(p.v)).Select(p => System.Math.Max(-cap, System.Math.Min(cap, p.v))));
            var x = total > 0 ? new PlotAxis("A からの道のり（cm）", 0, total * 100) : new PlotAxis("A からの道のり（cm）", 0, 1);
            return new[]
            {
                new PlotData(Text("plot"), x, y, new[] { new PlotSeries("V", pts.Select(p => (p.s * 100, p.v))) },
                    new[] { new PlotMarker(0, r.VA, "A"), new PlotMarker(total * 100, r.VB, "B") }),
            };
        }

        protected override IEnumerable<string> TextKeys => new[]
        {
            "result:va,vb,ext,elec,ea,eb", "step.va.title", "step.vb.title", "step.v:terms,v", "step.work.title", "step.work:q,dv,ext,elec", "step.check.title", "step.check:path,w", "step.check.none",
            "plot", "state:charges", "who.ext", "who.elec",
            "choice.pos", "choice.nil", "choice.neg", "choice.same", "choice.flip", "choice.half", "choice.more", "choice.less",
            "choice.v0e0", "choice.v0e1", "choice.v1e0", "choice.v1e1",
        }.Concat(CompassDirection.All.Where(c => c != Compass.Zero).Select(c => "choice." + CompassDirection.Id(c)));

        private static string SignId(double w) => w > 0 ? "pos" : w < 0 ? "neg" : "nil";
        private static readonly string[] ZeroIds = { "v0e0", "v0e1", "v1e0", "v1e1" };
        private static string ZeroId(PotentialResult r) => "v" + (r.VA == 0 ? 0 : 1) + "e" + (r.FieldA.Length == 0 ? 0 : 1);
        private static bool Single(IReadOnlyDictionary<string, int> v) => v["qa"] != 0 && v["qb"] == 0 && v["qc"] == 0;

        protected override IReadOnlyList<Change> ChangeList => changes;
        private static readonly IReadOnlyList<Change> changes = new[]
        {
            new Change("far", v => With(v, "ax", 2 * v["ax"] - v["xa"], "ay", 2 * v["ay"] - v["ya"]), r => ((PotentialResult)r).VA, Volt, Single),
            new Change("charge", "qa", 2, r => ((PotentialResult)r).VA, Volt, Single),
            new Change("sign", v => With(v, "bx", -v["bx"], "by", -v["by"]), r => ((PotentialResult)r).ExternalWork, Joule, v => v["q"] != 0 && (v["bx"] != 0 || v["by"] != 0),
                new[] { "pos", "nil", "neg" }, (a, b) => SignId(((PotentialResult)b).ExternalWork)),
            new Change("flip", v => With(v, "q", -v["q"]), r => ((PotentialResult)r).ExternalWork, Joule, v => v["q"] != 0,
                new[] { "flip", "same", "half" }, (a, b) => ((PotentialResult)a).ExternalWork == 0 ? null : "flip"),
            new Change("path", v => With(v, "path", 1 - v["path"]), r => ((PotentialResult)r).ExternalWork, Joule, null,
                new[] { "more", "same", "less" }, (a, b) => ((PotentialResult)a).ExternalWork == 0 ? null : "same"),
            new Change("zero", v => v["ax"] == 0 && v["ay"] == 0 ? null : With(v, "ax", 0, "ay", 0), r => ((PotentialResult)r).VA, Volt, null,
                ZeroIds, (a, b) => ZeroId((PotentialResult)b)),
        };

        protected override IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; } = new[]
        {
            ("value", "state", "square,abs,cm"), ("work", "va,vb,q,who", "sign,sum,unit"), ("map", "", "up,along"), ("zero", "state", ""),
        };

        private string State(PotentialResult r) => Fill("state", "charges", string.Join("、", r.Charges.Select(c =>
            r.NameOf(c) + " = " + CoulombTexts.NanoCoulomb((int)System.Math.Round(c.Charge * 1e9)) + "（" + (int)System.Math.Round(c.Position.X * 100) + ", " + (int)System.Math.Round(c.Position.Y * 100) + "）")));

        protected override IExercise Make(string kind, int seed, SeededRandom rng)
        {
            LabExerciseData Data(IReadOnlyDictionary<string, int> v) => new LabExerciseData(v, ResultOf(v));
            switch (kind)
            {
                case "value":
                {
                    // 点 A は原点。電荷は軸の上（距離がきりのよい値になる）
                    var d = Data(DrawValues(() => Case(NonZero(rng, 8), Pick(rng, -20, -15, -10, -5, 5, 10, 15, 20), 0, rng.Chance(0.6) ? NonZero(rng, 8) : 0, 0, Pick(rng, -15, -10, -5, 5, 10, 15), 0, 0, 12, 0, 0, 30, 20, 0),
                        x => ((PotentialResult)x).VA != 0));
                    var r = (PotentialResult)d.Result;
                    double Sum(Func<PointCharge, double, double> f) => r.Charges.Sum(c => f(c, Vec3.Distance(c.Position, r.A)));
                    const double cm = 100;
                    return ValueQuestion(kind, seed, rng, Fill("exercise.value.prompt", "state", State(r)), d, r.VA, Volt, new[]
                    {
                        ("square", Sum((c, x) => PhysicalConstants.Coulomb * c.Charge / (x * x))),
                        ("abs", Sum((c, x) => PhysicalConstants.Coulomb * System.Math.Abs(c.Charge) / x)),
                        ("cm", r.VA / cm),
                    }, r.Charges.Select(c => r.NameOf(c) + "：" + Volt(PhysicalConstants.Coulomb * c.Charge / Vec3.Distance(c.Position, r.A))).Concat(new[] { "合計：" + Volt(r.VA) }));
                }
                case "work":
                {
                    var d = Data(DrawValues(() => Case(NonZero(rng, 8), -10, 0, NonZero(rng, 8), 10, 0, 0, 0, 12, rng.Next(-6, 7), rng.Next(-15, 16), rng.Next(-30, 31), rng.Next(-20, 21), NonZero(rng, 5)),
                        x => System.Math.Abs(((PotentialResult)x).VB - ((PotentialResult)x).VA) >= 20));
                    var r = (PotentialResult)d.Result;
                    // 問題文の電位（有効数字 3 桁）から計算した値を正解にする
                    double va = SiFormat.RoundSig(r.VA, 3), vb = SiFormat.RoundSig(r.VB, 3), q = r.Q * 1e-9;
                    var ext = rng.Next(0, 2) == 0;
                    var w = ext ? q * (vb - va) : q * (va - vb);
                    if (w == 0) return Make(kind, unchecked(seed + 1), rng);
                    return ValueQuestion(kind, seed, rng, Fill("exercise.work.prompt", "va", Volt(va), "vb", Volt(vb), "q", CoulombTexts.NanoCoulomb(r.Q), "who", Text(ext ? "who.ext" : "who.elec")), null, w, Joule, new[]
                    {
                        ("sign", -w), ("sum", q * (va + vb)), ("unit", w * 1e9),
                    }, new[] { "電位の差 VB − VA = " + Volt(vb - va), (ext ? "外力の仕事 = q(VB − VA) = " : "静電気力の仕事 = q(VA − VB) = ") + Joule(w) });
                }
                case "map":
                {
                    var d = Data(DrawValues(() =>
                    {
                        var q = NonZero(rng, 8);
                        var two = rng.Next(0, 3); // 1 つ・双極子・同符号
                        return Case(q, two == 0 ? 0 : -10, 0, two == 0 ? 0 : two == 1 ? -q : q, 10, 0, 0, 0, 12, rng.Next(-4, 5) * 5, rng.Next(-3, 4) * 5, 30, 20, 0);
                    }, x => { var y = (PotentialResult)x; var c = CompassDirection.Of(y.FieldA, y.FieldScaleA); return c.HasValue && c != Compass.Zero && y.FieldA.Length > 200; }));
                    var r = (PotentialResult)d.Result;
                    var dir = (int)CompassDirection.Of(r.FieldA, r.FieldScaleA).Value;
                    string At(int turn) => CompassDirection.Id((Compass)((dir + turn) % 8));
                    var ids = new[] { At(0), At(2), At(4), At(6) };
                    rng.Shuffle(ids);
                    return ChoiceQuestion(kind, seed, Text("exercise.map.prompt"), d, ids, At(0), new[] { State(r), "点 A の電位 " + Volt(r.VA) + "、電場の大きさ " + FieldTexts.Field(r.FieldA.Length) },
                        new Dictionary<string, string> { [At(4)] = "up", [At(2)] = "along", [At(6)] = "along" });
                }
                default:
                {
                    var d = Data(DrawValues(() =>
                    {
                        var q = NonZero(rng, 8);
                        switch (rng.Next(0, 4))
                        {
                            case 0: return Case(q, -10, 0, -q, 10, 0, 0, 0, 12, 0, rng.Next(-3, 4) * 5, 30, 20, 0);
                            case 1: return Case(q, -10, 0, q, 10, 0, 0, 0, 12, 0, 0, 30, 20, 0);
                            case 2: { var h = NonZero(rng, 5); return Case(2 * h, -20, 0, -h, 10, 0, 0, 0, 12, 0, 0, 30, 20, 0); } // 2Q/20 − Q/10 = 0
                            default: return Case(q, -10, 0, rng.Next(0, 2) * q, 10, 0, 0, 0, 12, 5, 5, 30, 20, 0);
                        }
                    }));
                    var r = (PotentialResult)d.Result;
                    return ChoiceQuestion(kind, seed, Fill("exercise.zero.prompt", "state", State(r) + "、点 A =（" + d.Values["ax"] + ", " + d.Values["ay"] + "）"), d, ZeroIds, ZeroId(r),
                        new[] { "V = " + Volt(r.VA) + "（符号つきの足し算）", "E = " + FieldTexts.Field(r.FieldA.Length) + "（ベクトルの足し算）" });
                }
            }
        }

        protected override IReadOnlyList<Diagnostic> Diagnostics => new[] { new Diagnostic(DiagnosticLevel.Info, "点電荷・真空・静止。無限遠の電位を 0 V とする。道にそった仕事は中点則の数値計算。") };
    }

    /// <summary>2 階の実験 1 の計算結果。打ち消し合って 0 になる値は、丸めの残りを捨てて 0 にする。</summary>
    public sealed class PotentialResult
    {
        private readonly IReadOnlyDictionary<string, int> v;
        private double? work;
        private bool worked;

        public PotentialResult(IReadOnlyDictionary<string, int> values)
        {
            v = values;
            BoardCharges = "abc".Select(c => new BoardCharge(v["q" + c], v["x" + c], v["y" + c])).ToList();
            Charges = BoardCharges.Where(c => c.Placed).Select(c => c.ToPointCharge()).ToList();
            A = new Vec3(v["ax"] / 100.0, v["ay"] / 100.0, 0);
            B = new Vec3(v["bx"] / 100.0, v["by"] / 100.0, 0);
            (VA, FieldA, FieldScaleA) = At(A);
            (VB, FieldB, _) = At(B);
            Q = v["q"];
            ExternalWork = Q * PhysicalConstants.NanoCoulomb * (VB - VA);
            Detour = v["path"] == 1;
            Path = MakePath();
        }

        private (double, Vec3, double) At(Vec3 p)
        {
            if (!ES.TryPotential(Charges, p, out var x) || !ES.TryField(Charges, p, out var e)) throw new InvalidOperationException("点が電荷と重なっている。");
            var sv = Charges.Sum(c => PhysicalConstants.Coulomb * System.Math.Abs(c.Charge) / Vec3.Distance(p, c.Position));
            var se = Charges.Sum(c => { var r = Vec3.Distance(p, c.Position); return PhysicalConstants.Coulomb * System.Math.Abs(c.Charge) / (r * r); });
            return (System.Math.Abs(x) <= 1e-12 * sv ? 0 : x, e.Length <= 1e-12 * se ? Vec3.Zero : e, se);
        }

        /// <summary>盤の電荷 A・B・C（0 nC は置いていない）。</summary>
        public IReadOnlyList<BoardCharge> BoardCharges { get; }
        public IReadOnlyList<PointCharge> Charges { get; }
        public Vec3 A { get; }
        public Vec3 B { get; }
        public double VA { get; }
        public double VB { get; }
        public Vec3 FieldA { get; }
        public Vec3 FieldB { get; }
        /// <summary>点 A の、各電荷の電場の大きさの和（打ち消し合いの基準）。</summary>
        public double FieldScaleA { get; }
        /// <summary>運ぶ電荷（nC）。</summary>
        public int Q { get; }
        /// <summary>外力がゆっくり運ぶ仕事 q(VB − VA) [J]。</summary>
        public double ExternalWork { get; }
        /// <summary>静電気力がする仕事 q(VA − VB) [J]。</summary>
        public double ElectricWork => 0 - ExternalWork;
        public bool Detour { get; }
        /// <summary>運ぶ道（まっすぐ、または遠回り）。電荷の 1 cm 以内を通る道しか無いときは空。</summary>
        public IReadOnlyList<Vec3> Path { get; }

        public string NameOf(PointCharge c)
        {
            for (var i = 0; i < 3; i++) if (BoardCharges[i].Placed && BoardCharges[i].Position.Equals(c.Position)) return "Q" + "ABC"[i];
            throw new KeyNotFoundException();
        }

        private double Clearance(Vec3 a, Vec3 b) => Charges.Count == 0 ? 1 : Charges.Min(c => PotentialMap.DistanceToSegment(c.Position, a, b));

        private IReadOnlyList<Vec3> MakePath()
        {
            if (!Detour) return Clearance(A, B) < 0.01 - 1e-12 ? new Vec3[0] : new[] { A, B };
            Vec3? best = null;
            var most = 0.01 - 1e-12;
            for (var x = -30; x <= 30; x += 5)
                for (var y = -20; y <= 20; y += 5)
                {
                    var m = new Vec3(x / 100.0, y / 100.0, 0);
                    if (PotentialMap.DistanceToSegment(m, A, B) < 0.08) continue; // まっすぐな道とはっきり違う道だけ
                    var c = System.Math.Min(Clearance(A, m), Clearance(m, B));
                    if (c > most + 1e-12) { most = c; best = m; }
                }
            return best.HasValue ? new[] { A, best.Value, B } : new Vec3[0];
        }

        /// <summary>道にそって電場を足し合わせて求めた、静電気力の仕事 [J]（電位を使わない確かめ）。通れる道が無ければ null。</summary>
        public double? PathWork
        {
            get
            {
                if (!worked) { work = Path.Count == 0 ? (double?)null : PotentialMap.WorkAlong(Charges, Path, Q * PhysicalConstants.NanoCoulomb); worked = true; }
                // 仕事の大きさの目安（|q| × 電位の大きさ）に比べてごく小さい残りは 0 とみなす
                return work.HasValue && System.Math.Abs(work.Value) <= 1e-7 * System.Math.Abs(Q) * 1e-9 * (System.Math.Abs(VA) + System.Math.Abs(VB) + 100) ? 0 : work;
            }
        }

        /// <summary>道にそった電位（s は A からの道のり [m]）。電荷に近い所は NaN。</summary>
        public IReadOnlyList<(double s, double v)> AlongPath(int count)
        {
            var path = Path.Count == 0 ? new[] { A, B } : Path;
            var list = new List<(double, double)>();
            var start = 0.0;
            for (var i = 0; i + 1 < path.Count; i++)
            {
                var l = Vec3.Distance(path[i], path[i + 1]);
                for (var k = i == 0 ? 0 : 1; k <= count; k++)
                {
                    var p = path[i] + (path[i + 1] - path[i]) * (k / (double)count);
                    list.Add((start + l * k / count, ES.TryPotential(Charges, p, out var x) ? x : double.NaN));
                }
                start += l;
            }
            return list;
        }

        /// <summary>等電位線の間隔 [V]（どの線の間も同じ。電気量の合計が大きいときは広げる）。</summary>
        public double LevelStep => BoardCharges.Sum(c => System.Math.Abs(c.Q)) <= 8 ? 100 : BoardCharges.Sum(c => System.Math.Abs(c.Q)) <= 16 ? 200 : 400;
        /// <summary>等電位線を引く本数（0 V の両側にそれぞれ）。</summary>
        public const int LevelsPerSide = 10;
    }
}
