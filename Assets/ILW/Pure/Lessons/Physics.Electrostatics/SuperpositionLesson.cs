using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Physics;
using ILW.Models.Physics.Display;
using ILW.Models.Physics.Electrostatics;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>
    /// 電磁気学研究棟 1 階の実験 3「電場の重ね合わせと電気力線」（設計 §4.1 の 3）。
    /// 電荷を 3 つまで置き、点 P の電場を各電荷からの電場の和（ベクトルの和）として確かめる。盤全体の電気力線も描く。
    /// パラメータ：電荷 A・B・C の電気量（−10〜+10 nC、0 は置かない）と位置（x −25〜25・y −15〜15 cm）、P の位置（x −30〜30・y −20〜20 cm）。
    /// </summary>
    [Lesson(IdText)]
    public sealed class SuperpositionLesson : IntegerLessonBase
    {
        public const string IdText = "physics.electrostatics.superposition";
        public const string PX = "px", PY = "py";
        public static string QOf(int i) => "q" + "abc"[i];
        public static string XOf(int i) => "x" + "abc"[i];
        public static string YOf(int i) => "y" + "abc"[i];

        /// <summary>はじめは双極子（+4 nC と −4 nC、20 cm 離す）、P は 2 つの間の真ん中から奥へ 10 cm。</summary>
        public static readonly SuperpositionSetting Initial = Presets.Dipole;

        private static readonly IReadOnlyList<ParameterSpec> Specs = Array.AsReadOnly(Enumerable.Range(0, 3).SelectMany(i => new[]
        {
            ParameterSpec.Integer(QOf(i), SuperpositionSetting.MinCharge, SuperpositionSetting.MaxCharge),
            ParameterSpec.Integer(XOf(i), SuperpositionSetting.ChargeMinX, SuperpositionSetting.ChargeMaxX),
            ParameterSpec.Integer(YOf(i), SuperpositionSetting.ChargeMinY, SuperpositionSetting.ChargeMaxY),
        }).Concat(new[]
        {
            ParameterSpec.Integer(PX, SuperpositionSetting.PointMinX, SuperpositionSetting.PointMaxX),
            ParameterSpec.Integer(PY, SuperpositionSetting.PointMinY, SuperpositionSetting.PointMaxY),
        }).ToArray());

        public SuperpositionLesson() : base(IdText, Specs) { }

        public SuperpositionTexts Texts { get; private set; }

        public static IReadOnlyDictionary<string, int> ValuesOf(SuperpositionSetting s)
        {
            var d = new Dictionary<string, int>();
            for (var i = 0; i < 3; i++)
            {
                d[QOf(i)] = s.Charges[i].Q; d[XOf(i)] = s.Charges[i].X; d[YOf(i)] = s.Charges[i].Y;
            }
            d[PX] = s.PX; d[PY] = s.PY;
            return d;
        }

        public static SuperpositionSetting SettingOf(IReadOnlyDictionary<string, int> v) => new SuperpositionSetting(
            new BoardCharge(v[QOf(0)], v[XOf(0)], v[YOf(0)]), new BoardCharge(v[QOf(1)], v[XOf(1)], v[YOf(1)]),
            new BoardCharge(v[QOf(2)], v[XOf(2)], v[YOf(2)]), v[PX], v[PY]);

        public ParameterChangeResult TrySet(SuperpositionSetting s) => TrySetAll(ValuesOf(s));

        protected override IReadOnlyDictionary<string, int> InitialValues => ValuesOf(Initial);
        protected override IEnumerable<string> CheckTexts(LessonDefinition d) => TextRequirement.Check(d.Texts, SuperpositionTexts.Requirements());
        protected override void OnLoaded(LessonDefinition d) => Texts = new SuperpositionTexts(d);
        protected override string CombinationProblem(IReadOnlyDictionary<string, int> v) => SettingOf(v).Problem;

        protected override string RangeProblem(ParameterSpec spec, int value)
        {
            if (spec.Id == PX || spec.Id == PY)
                return "点 P は盤の中（x " + SuperpositionSetting.PointMinX + "〜" + SuperpositionSetting.PointMaxX + "・y " + SuperpositionSetting.PointMinY + "〜" + SuperpositionSetting.PointMaxY + " cm）に置く（" + value + " は範囲外）。";
            var name = SuperpositionSetting.Names["abc".IndexOf(spec.Id[1])];
            if (spec.Id[0] == 'q') return "電荷 " + name + " の電気量は " + spec.Min + "〜+" + spec.Max + " nC（" + value + " nC は範囲外）。";
            return "電荷 " + name + " は x " + SuperpositionSetting.ChargeMinX + "〜" + SuperpositionSetting.ChargeMaxX + "・y " + SuperpositionSetting.ChargeMinY + "〜" + SuperpositionSetting.ChargeMaxY
                   + " cm に置く（" + value + " は範囲外。電気力線を盤の中で見るため）。";
        }

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = SettingOf(v).Compute();
            return (r, Texts.Steps(r));
        }

        protected override IReadOnlyList<Explanation> ExplainResult(object result) => Texts.Explain((SuperpositionResult)result);
        protected override IReadOnlyList<ExerciseKind> Kinds => SuperpositionExercises.KindsOf(Texts);
        protected override IExercise MakeExercise(string kindId, int seed) => SuperpositionExercises.Create(Texts, kindId, seed);

        protected override IReadOnlyList<Diagnostic> Diagnostics => new[]
        {
            new Diagnostic(DiagnosticLevel.Info, "電荷は点電荷、まわりは真空、電荷は止まっているとして計算している。電気力線は数値積分（ルンゲ＝クッタ法）で引いた近似の曲線。"),
        };
    }

    /// <summary>実験 3 のよく使う配置（ボタンで選べる）。</summary>
    public static class Presets
    {
        private static readonly BoardCharge None = new BoardCharge(0, 0, 0);
        public static readonly SuperpositionSetting Dipole = new SuperpositionSetting(new BoardCharge(4, -10, 0), new BoardCharge(-4, 10, 0), None, 0, 10);
        public static readonly SuperpositionSetting SameSign = new SuperpositionSetting(new BoardCharge(4, -10, 0), new BoardCharge(4, 10, 0), None, 0, 10);
        public static readonly SuperpositionSetting Unequal = new SuperpositionSetting(new BoardCharge(8, -10, 0), new BoardCharge(-2, 10, 0), None, 0, 10);
        public static readonly SuperpositionSetting Three = new SuperpositionSetting(new BoardCharge(4, -10, -5), new BoardCharge(4, 10, -5), new BoardCharge(-4, 0, 10), 0, 0);
        public static readonly SuperpositionSetting Single = new SuperpositionSetting(new BoardCharge(4, 0, 0), None, None, 10, 0);

        public static readonly IReadOnlyList<(string id, SuperpositionSetting setting)> All = Array.AsReadOnly(new[]
        {
            ("dipole", Dipole), ("same", SameSign), ("unequal", Unequal), ("three", Three), ("single", Single),
        });
    }

    /// <summary>実験 3 の予測：「この配置で P をここに置くと、合成電場はどの向き？」。正解は Model Engine の計算から。</summary>
    public static class SuperpositionPrediction
    {
        /// <summary>P の候補（盤の 5 cm ごとの点で、電荷と重ならず、向きが 8 方位か 0 にはっきり決まる点）。</summary>
        public static IReadOnlyList<SuperpositionSetting> Candidates(SuperpositionSetting s)
        {
            var list = new List<SuperpositionSetting>();
            for (var x = SuperpositionSetting.PointMinX + 5; x <= SuperpositionSetting.PointMaxX - 5; x += 5)
                for (var y = SuperpositionSetting.PointMinY + 5; y <= SuperpositionSetting.PointMaxY - 5; y += 5)
                {
                    var t = s.WithPoint(x, y);
                    if (!t.IsValid || (x == s.PX && y == s.PY)) continue;
                    if (t.Compute().NetDirection.HasValue) list.Add(t);
                }
            return list;
        }

        public static SuperpositionPredictionTask Create(SuperpositionSetting s, int seed)
        {
            if (s == null || !s.IsValid) return null;
            var c = Candidates(s);
            if (c.Count == 0) return null;
            return new SuperpositionPredictionTask(s, c[new SeededRandom(seed).Next(0, c.Count)]);
        }
    }

    public sealed class SuperpositionPredictionTask
    {
        public SuperpositionPredictionTask(SuperpositionSetting before, SuperpositionSetting after)
        {
            Before = before; After = after;
            AfterResult = after.Compute();
            CorrectDirection = AfterResult.NetDirection ?? throw new ArgumentException("P の合成電場の向きが 8 方位からはっきり決まらない。");
        }

        public SuperpositionSetting Before { get; }
        public SuperpositionSetting After { get; }
        public SuperpositionResult AfterResult { get; }
        public Compass CorrectDirection { get; }
        public bool IsCorrect(Compass? predicted) => predicted == CorrectDirection;
    }

    /// <summary>実験 3 の文章。</summary>
    public sealed class SuperpositionTexts
    {
        private readonly LessonDefinition definition;

        public SuperpositionTexts(LessonDefinition definition) { this.definition = definition ?? throw new ArgumentNullException(nameof(definition)); }

        public static IEnumerable<TextRequirement> Requirements()
        {
            yield return new TextRequirement("state.charge", "name", "q", "x", "y");
            yield return new TextRequirement("state", "charges", "point");
            foreach (var c in CompassDirection.All) yield return new TextRequirement("compass." + CompassDirection.Id(c));
            yield return new TextRequirement("dir.angle", "deg");
            yield return new TextRequirement("result.net", "e", "dir");
            yield return new TextRequirement("result.zero");
            yield return new TextRequirement("step.each.title");
            yield return new TextRequirement("step.each", "name", "q", "r", "e", "dir");
            yield return new TextRequirement("step.sum.title");
            yield return new TextRequirement("step.sum", "ex", "ey", "e");
            yield return new TextRequirement("step.lines.title");
            yield return new TextRequirement("step.lines", "n", "on", "out");
            yield return new TextRequirement("explain.result.title");
            yield return new TextRequirement("explain.ideal.title");
            yield return new TextRequirement("explain.ideal");
            yield return new TextRequirement("explain.lines");
            yield return new TextRequirement("arrow.legend", "per");
            yield return new TextRequirement("arrow.clipped");
            yield return new TextRequirement("predict.prompt", "state", "point");
            yield return new TextRequirement("predict.unavailable");
            yield return new TextRequirement("compare.dir", "predicted", "correct");
            yield return new TextRequirement("compare.each", "list");
            yield return new TextRequirement("compare.why");
            yield return new TextRequirement("compare.why.zero");
            foreach (var r in SuperpositionExercises.Requirements()) yield return r;
        }

        public string T(string key) => definition.Text(key);
        public string Fill(string key, params string[] nv) => TextTemplate.Fill(definition.Text(key), nv);

        private static string I(int v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);

        public string State(SuperpositionSetting s) => Fill("state",
            "charges", string.Join("、", s.Charges.Select((c, i) => (c, i)).Where(p => p.c.Placed)
                .Select(p => Fill("state.charge", "name", SuperpositionSetting.Names[p.i], "q", CoulombTexts.NanoCoulomb(p.c.Q), "x", I(p.c.X), "y", I(p.c.Y)))),
            "point", FieldTexts.Point(s.PX, s.PY));

        public string CompassLabel(Compass c) => T("compass." + CompassDirection.Id(c));

        /// <summary>ベクトルの向き（8 方位にはっきり入れば方位、そうでなければ角度）。</summary>
        public string Direction(Vec3 v, double reference)
        {
            var c = CompassDirection.Of(v, reference);
            if (c.HasValue) return CompassLabel(c.Value);
            var deg = System.Math.Atan2(v.Y, v.X) * 180 / System.Math.PI;
            if (deg < 0) deg += 360;
            return Fill("dir.angle", "deg", I((int)System.Math.Round(deg)));
        }

        public string Result(SuperpositionResult r) =>
            r.NetDirection == Compass.Zero ? T("result.zero")
                : Fill("result.net", "e", FieldTexts.Field(r.NetField.Length), "dir", Direction(r.NetField, r.SumOfMagnitudes));

        public string Each(FieldContribution c, Vec3 point) => Fill("step.each", "name", c.Name, "q", CoulombTexts.NanoCoulomb(c.Charge.Q),
            "r", SiFormat.Scientific(Vec3.Distance(c.Charge.Position, point), 3), "e", FieldTexts.Field(c.Field.Length), "dir", Direction(c.Field, c.Field.Length));

        public IReadOnlyList<CalculationStep> Steps(SuperpositionResult r)
        {
            var lines = r.Lines;
            return new[]
            {
                new CalculationStep(T("step.each.title"), string.Join("\n", r.Contributions.Select(c => Each(c, r.Point)))),
                new CalculationStep(T("step.sum.title"), Fill("step.sum", "ex", SiFormat.Scientific(r.NetField.X, 3), "ey", SiFormat.Scientific(r.NetField.Y, 3),
                    "e", FieldTexts.Field(r.NetField.Length))),
                new CalculationStep(T("step.lines.title"), Fill("step.lines", "n", I(lines.Count), "on", I(lines.Count(l => l.End == FieldLineEnd.OnCharge)),
                    "out", I(lines.Count(l => l.End != FieldLineEnd.OnCharge)))),
            };
        }

        public IReadOnlyList<Explanation> Explain(SuperpositionResult r) => new[]
        {
            new Explanation("result", T("explain.result.title"), Result(r)),
            new Explanation("ideal", T("explain.ideal.title"), T("explain.ideal")),
            new Explanation("lines", T("explain.ideal.title"), T("explain.lines")),
        };

        public string Prompt(SuperpositionPredictionTask t) => Fill("predict.prompt", "state", State(t.Before), "point", FieldTexts.Point(t.After.PX, t.After.PY));

        public IReadOnlyList<string> Comparison(SuperpositionPredictionTask t, Compass? predicted)
        {
            var r = t.AfterResult;
            return new[]
            {
                Fill("compare.dir", "predicted", predicted.HasValue ? CompassLabel(predicted.Value) : "－", "correct", CompassLabel(t.CorrectDirection)),
                Fill("compare.each", "list", string.Join("、", r.Contributions.Select(c => c.Name + "：" + FieldTexts.Field(c.Field.Length) + " " + Direction(c.Field, c.Field.Length)))),
                T(t.CorrectDirection == Compass.Zero ? "compare.why.zero" : "compare.why"),
            };
        }
    }

    /// <summary>実験 3 の確認問題の表示用データ（出題した配置）。</summary>
    public sealed class SuperpositionExerciseData
    {
        internal SuperpositionExerciseData(SuperpositionSetting s) { Setting = s; Result = s.Compute(); }
        public SuperpositionSetting Setting { get; }
        public SuperpositionResult Result { get; }
    }

    /// <summary>
    /// 実験 3 の確認問題（2 種類、1 つ選ぶ）。合成電場の向き（8 方位と 0）と、2 つの電荷の真ん中の電場の大きさ
    /// （向きを考えずに足す・引く、片方だけ、cm のまま、を選択肢にする）。正解は計算から決める。
    /// </summary>
    public static class SuperpositionExercises
    {
        public const string Direction = "direction", Value = "value";
        public static readonly IReadOnlyList<string> Kinds = Array.AsReadOnly(new[] { Direction, Value });
        private static readonly int[] HalfDistances = { 2, 3, 5, 10 };

        public static IEnumerable<TextRequirement> Requirements()
        {
            foreach (var k in Kinds)
            {
                yield return new TextRequirement("exercise." + k + ".title");
                yield return new TextRequirement("exercise." + k + ".description");
                yield return new TextRequirement("exercise." + k + ".prompt", "state");
            }
            yield return new TextRequirement("exercise.choose-one");
            yield return new TextRequirement("exercise.value.mistake.add");
            yield return new TextRequirement("exercise.value.mistake.sub");
            yield return new TextRequirement("exercise.value.mistake.one");
            yield return new TextRequirement("exercise.value.mistake.cm");
            yield return new TextRequirement("exercise.correct", "answer");
            yield return new TextRequirement("exercise.wrong", "answer");
        }

        public static IReadOnlyList<ExerciseKind> KindsOf(SuperpositionTexts t) =>
            Kinds.Select(k => new ExerciseKind(k, t.T("exercise." + k + ".title"), t.T("exercise." + k + ".description"))).ToList().AsReadOnly();

        public static IExercise Create(SuperpositionTexts t, string kindId, int seed)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            var rng = new SeededRandom(seed);
            switch (kindId)
            {
                case Direction: return DirectionExercise(t, seed, rng);
                case Value: return ValueExercise(t, seed, rng);
                default: throw new ArgumentException("確認問題の種類 \"" + kindId + "\" は無い。", nameof(kindId));
            }
        }

        private static int NonZero(SeededRandom rng, int max) => (rng.Next(0, 2) == 0 ? -1 : 1) * rng.Next(1, max + 1);

        private static GradeResult Grade(SuperpositionTexts t, bool ok, string answer, IEnumerable<string> details) =>
            new GradeResult(ok, t.Fill(ok ? "exercise.correct" : "exercise.wrong", "answer", answer), details);

        private static IExercise DirectionExercise(SuperpositionTexts t, int seed, SeededRandom rng)
        {
            // 配置（双極子・同符号・大きさ違い・3 つ）の電気量を変え、向きがはっきり決まる P を選ぶ
            while (true)
            {
                var a = NonZero(rng, 8);
                var b = NonZero(rng, 8);
                var basis = Presets.All[rng.Next(0, 4)].setting;
                var s = basis.WithCharge(0, new BoardCharge(a, basis.Charges[0].X, basis.Charges[0].Y))
                             .WithCharge(1, new BoardCharge(b, basis.Charges[1].X, basis.Charges[1].Y));
                var task = SuperpositionPrediction.Create(s, rng.Next(0, int.MaxValue));
                if (task == null) continue;
                var data = new SuperpositionExerciseData(task.After);
                var choices = CompassDirection.All.Select(c => new ExerciseChoice(CompassDirection.Id(c), t.CompassLabel(c))).ToList();
                return new SingleChoice(t.T("exercise.choose-one"), Direction, seed, t.Fill("exercise.direction.prompt", "state", t.State(task.After)), choices,
                    CompassDirection.Id(task.CorrectDirection), data,
                    ok => Grade(t, ok, t.CompassLabel(task.CorrectDirection), t.Comparison(task, task.CorrectDirection).Skip(1)));
            }
        }

        private static IExercise ValueExercise(SuperpositionTexts t, int seed, SeededRandom rng)
        {
            var d = HalfDistances[rng.Next(0, HalfDistances.Length)];
            var none = new BoardCharge(0, 0, 0);
            var s = new SuperpositionSetting(new BoardCharge(NonZero(rng, 10), -d, 0), new BoardCharge(NonZero(rng, 10), d, 0), none, 0, 0);
            var data = new SuperpositionExerciseData(s);
            var r = data.Result;
            var e1 = r.Contributions[0].Field.Length;
            var e2 = r.Contributions[1].Field.Length;
            var candidates = new List<(string, double, string)>
            {
                ("correct", r.NetField.Length, null),
                ("add", e1 + e2, t.T("exercise.value.mistake.add")),
                ("sub", System.Math.Abs(e1 - e2), t.T("exercise.value.mistake.sub")),
                ("one", e1, t.T("exercise.value.mistake.one")),
                ("cm", r.NetField.Length * 1e-4, t.T("exercise.value.mistake.cm")),
            };
            var (choices, mistakes) = ValueChoices.Build(candidates, FieldTexts.Field, rng);
            var details = r.Contributions.Select(c => t.Each(c, r.Point)).Concat(new[] { t.Result(r) });
            return new SingleChoice(t.T("exercise.choose-one"), Value, seed, t.Fill("exercise.value.prompt", "state", t.State(s)), choices, "correct", data,
                ok => Grade(t, ok, "E = " + FieldTexts.Field(r.NetField.Length), details), mistakes);
        }
    }
}
