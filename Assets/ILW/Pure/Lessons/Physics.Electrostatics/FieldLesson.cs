using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Experiments;
using ILW.Learning.Core;
using ILW.Models.Physics;
using ILW.Models.Physics.Display;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>
    /// 電磁気学研究棟 1 階の実験 2「電場と試験電荷」（設計 §4.1 の 2）。
    /// 盤の中心の源の電荷 Q が点 P につくる電場 E と、P に置いた試験電荷 q が受ける力 F を比べ、E = F/q が q によらないことを確かめる。
    /// パラメータ：Q（−10〜+10 nC）、q（−5〜+5 nC）、P の x（−30〜30 cm）・y（−20〜20 cm）。P は Q と同じ点にできない。
    /// </summary>
    [Lesson(IdText)]
    public sealed class FieldLesson : IntegerLessonBase
    {
        public const string IdText = "physics.electrostatics.field";
        public const string Source = "source", Test = "test", X = "x", Y = "y";
        public static readonly FieldSetting Initial = new FieldSetting(4, 1, 10, 0);

        private static readonly IReadOnlyList<ParameterSpec> Specs = Array.AsReadOnly(new[]
        {
            ParameterSpec.Integer(Source, FieldSetting.MinSource, FieldSetting.MaxSource),
            ParameterSpec.Integer(Test, FieldSetting.MinTest, FieldSetting.MaxTest),
            ParameterSpec.Integer(X, FieldSetting.MinX, FieldSetting.MaxX),
            ParameterSpec.Integer(Y, FieldSetting.MinY, FieldSetting.MaxY),
        });

        public FieldLesson() : base(IdText, Specs) { }

        public FieldTexts Texts { get; private set; }

        public static IReadOnlyDictionary<string, int> ValuesOf(FieldSetting s) =>
            new Dictionary<string, int> { { Source, s.Source }, { Test, s.Test }, { X, s.X }, { Y, s.Y } };

        public static FieldSetting SettingOf(IReadOnlyDictionary<string, int> v) => new FieldSetting(v[Source], v[Test], v[X], v[Y]);

        public ParameterChangeResult TrySet(FieldSetting s) => TrySetAll(ValuesOf(s));

        protected override IReadOnlyDictionary<string, int> InitialValues => ValuesOf(Initial);
        protected override IEnumerable<string> CheckTexts(LessonDefinition d) => TextRequirement.Check(d.Texts, FieldTexts.Requirements());
        protected override void OnLoaded(LessonDefinition d) => Texts = new FieldTexts(d);

        protected override string CombinationProblem(IReadOnlyDictionary<string, int> v) =>
            v[X] == 0 && v[Y] == 0 ? "点 P を源の電荷 Q と同じ点（盤の中心）には置けない（点電荷の位置では電場が決まらない）。" : null;

        protected override string RangeProblem(ParameterSpec spec, int value)
        {
            switch (spec.Id)
            {
                case Source: return "源の電荷 Q は " + spec.Min + "〜+" + spec.Max + " nC（" + value + " nC は範囲外）。";
                case Test: return "試験電荷 q は " + spec.Min + "〜+" + spec.Max + " nC（" + value + " nC は範囲外）。試験電荷は小さくして、まわりの電荷を動かさないようにする。";
                default: return "点 P は盤の中（x " + FieldSetting.MinX + "〜" + FieldSetting.MaxX + "・y " + FieldSetting.MinY + "〜" + FieldSetting.MaxY + " cm）に置く（" + spec.Id + " = " + value + " は範囲外）。";
            }
        }

        protected override (object result, IReadOnlyList<CalculationStep> steps) Compute(IReadOnlyDictionary<string, int> v)
        {
            var r = SettingOf(v).Compute();
            return (r, Texts.Steps(r));
        }

        protected override IReadOnlyList<Explanation> ExplainResult(object result) => Texts.Explain((FieldResult)result);
        protected override IReadOnlyList<ExerciseKind> Kinds => FieldExercises.KindsOf(Texts);
        protected override IExercise MakeExercise(string kindId, int seed) => FieldExercises.Create(Texts, kindId, seed);

        protected override IReadOnlyList<Diagnostic> Diagnostics => new[]
        {
            new Diagnostic(DiagnosticLevel.Info, "電荷は点電荷、まわりは真空、電荷は止まっている。試験電荷は源の電荷を動かさないとして計算している（理想化したモデル）。"),
        };
    }

    /// <summary>実験 2 の文章（教材データの texts から組み立てる。数は計算結果から）。</summary>
    public sealed class FieldTexts
    {
        private readonly LessonDefinition definition;

        public FieldTexts(LessonDefinition definition) { this.definition = definition ?? throw new ArgumentNullException(nameof(definition)); }

        public static IEnumerable<TextRequirement> Requirements()
        {
            yield return new TextRequirement("state", "Q", "q", "x", "y", "r");
            yield return new TextRequirement("dir.out");
            yield return new TextRequirement("dir.in");
            yield return new TextRequirement("result.field", "e", "dir");
            yield return new TextRequirement("result.field.zero");
            yield return new TextRequirement("result.force", "f", "dir", "fq");
            yield return new TextRequirement("result.force.zero");
            yield return new TextRequirement("step.units.title");
            yield return new TextRequirement("step.units", "Q", "q", "r");
            yield return new TextRequirement("step.field.title");
            yield return new TextRequirement("step.field", "k", "Q", "r", "e");
            yield return new TextRequirement("step.force.title");
            yield return new TextRequirement("step.force", "q", "e", "f");
            yield return new TextRequirement("step.check.title");
            yield return new TextRequirement("step.check", "f", "q", "fq");
            yield return new TextRequirement("step.check.none");
            yield return new TextRequirement("explain.result.title");
            yield return new TextRequirement("explain.ideal.title");
            yield return new TextRequirement("explain.ideal");
            yield return new TextRequirement("arrow.legend", "per");
            yield return new TextRequirement("arrow.clipped");
            yield return new TextRequirement("predict.change.test-double", "from", "to");
            yield return new TextRequirement("predict.change.test-flip", "from", "to");
            yield return new TextRequirement("predict.change.source-double", "from", "to");
            yield return new TextRequirement("predict.change.source-flip", "from", "to");
            yield return new TextRequirement("predict.change.distance-double", "from", "to");
            yield return new TextRequirement("predict.change.distance-half", "from", "to");
            yield return new TextRequirement("predict.prompt", "state", "change");
            yield return new TextRequirement("predict.unavailable");
            yield return new TextRequirement("same.yes");
            yield return new TextRequirement("same.no");
            yield return new TextRequirement("compare.ratio", "predicted", "correct", "measured");
            yield return new TextRequirement("compare.dir", "predicted", "correct");
            yield return new TextRequirement("compare.force", "before", "after");
            yield return new TextRequirement("compare.why.test");
            yield return new TextRequirement("compare.why.source");
            yield return new TextRequirement("compare.why.source-flip");
            yield return new TextRequirement("compare.why.distance");
            foreach (var r in FieldExercises.Requirements()) yield return r;
        }

        public string T(string key) => definition.Text(key);
        public string Fill(string key, params string[] nv) => TextTemplate.Fill(definition.Text(key), nv);

        public static string Field(double nPerC) => SiFormat.Format(nPerC, "N/C");
        public static string Point(int x, int y) => "(" + x + ", " + y + ") cm";
        public static string Distance(double cm) => SiFormat.RoundSig(cm, 3).ToString(System.Globalization.CultureInfo.InvariantCulture) + " cm";

        public string State(FieldSetting s) => Fill("state", "Q", CoulombTexts.NanoCoulomb(s.Source), "q", CoulombTexts.NanoCoulomb(s.Test),
            "x", s.X.ToString(System.Globalization.CultureInfo.InvariantCulture), "y", s.Y.ToString(System.Globalization.CultureInfo.InvariantCulture), "r", Distance(s.DistanceCm));

        public string FieldDirection(FieldResult r) => T(r.FieldOutward ? "dir.out" : "dir.in");
        public string ForceDirection(FieldResult r) => T(Vec3.Dot(r.Force, r.Point) > 0 ? "dir.out" : "dir.in");

        public string ResultField(FieldResult r) =>
            r.Setting.Source == 0 ? T("result.field.zero") : Fill("result.field", "e", Field(r.Field.Length), "dir", FieldDirection(r));

        public string ResultForce(FieldResult r) =>
            r.Setting.Test == 0 || r.Setting.Source == 0 ? T("result.force.zero")
                : Fill("result.force", "f", CoulombTexts.Force(r.Force.Length), "dir", ForceDirection(r), "fq", Field(r.ForcePerCharge.Value.Length));

        public IReadOnlyList<CalculationStep> Steps(FieldResult r)
        {
            var q = CoulombTexts.Coulomb(r.TestCharge);
            var e = Field(r.Field.Length);
            return new[]
            {
                new CalculationStep(T("step.units.title"), Fill("step.units", "Q", CoulombTexts.Coulomb(r.SourceCharge.Charge), "q", q, "r", SiFormat.Scientific(r.Distance, 3))),
                new CalculationStep(T("step.field.title"), Fill("step.field", "k", SiFormat.Scientific(PhysicalConstants.Coulomb, 3),
                    "Q", CoulombTexts.Coulomb(r.SourceCharge.Charge), "r", SiFormat.Scientific(r.Distance, 3), "e", e)),
                new CalculationStep(T("step.force.title"), Fill("step.force", "q", q, "e", e, "f", CoulombTexts.Force(r.Force.Length))),
                new CalculationStep(T("step.check.title"), r.ForcePerCharge.HasValue
                    ? Fill("step.check", "f", CoulombTexts.Force(r.Force.Length), "q", q, "fq", Field(r.ForcePerCharge.Value.Length))
                    : T("step.check.none")),
            };
        }

        public IReadOnlyList<Explanation> Explain(FieldResult r) => new[]
        {
            new Explanation("result", T("explain.result.title"), ResultField(r) + ResultForce(r)),
            new Explanation("ideal", T("explain.ideal.title"), T("explain.ideal")),
        };

        public string ChangeText(FieldPredictionTask t)
        {
            var b = t.Before; var a = t.After;
            switch (t.Change)
            {
                case FieldChange.TestDouble: return Fill("predict.change.test-double", "from", CoulombTexts.NanoCoulomb(b.Test), "to", CoulombTexts.NanoCoulomb(a.Test));
                case FieldChange.TestFlip: return Fill("predict.change.test-flip", "from", CoulombTexts.NanoCoulomb(b.Test), "to", CoulombTexts.NanoCoulomb(a.Test));
                case FieldChange.SourceDouble: return Fill("predict.change.source-double", "from", CoulombTexts.NanoCoulomb(b.Source), "to", CoulombTexts.NanoCoulomb(a.Source));
                case FieldChange.SourceFlip: return Fill("predict.change.source-flip", "from", CoulombTexts.NanoCoulomb(b.Source), "to", CoulombTexts.NanoCoulomb(a.Source));
                case FieldChange.DistanceDouble: return Fill("predict.change.distance-double", "from", Point(b.X, b.Y), "to", Point(a.X, a.Y));
                default: return Fill("predict.change.distance-half", "from", Point(b.X, b.Y), "to", Point(a.X, a.Y));
            }
        }

        public string Prompt(FieldPredictionTask t) => Fill("predict.prompt", "state", State(t.Before), "change", ChangeText(t));
        public string Same(bool same) => T(same ? "same.yes" : "same.no");

        /// <summary>比較の文（倍率・向き・試験電荷が受ける力、そして理由）。</summary>
        public IReadOnlyList<string> Comparison(FieldComparison c)
        {
            var t = c.Task;
            return new[]
            {
                Fill("compare.ratio", "predicted", c.PredictedRatio ?? "－", "correct", t.CorrectRatio,
                    "measured", Field(t.BeforeResult.Field.Length) + " → " + Field(t.AfterResult.Field.Length)),
                Fill("compare.dir", "predicted", c.PredictedSame.HasValue ? Same(c.PredictedSame.Value) : "－", "correct", Same(t.CorrectSame)),
                Fill("compare.force", "before", CoulombTexts.Force(t.BeforeResult.Force.Length), "after", CoulombTexts.Force(t.AfterResult.Force.Length)),
                T(t.Change == FieldChange.TestDouble || t.Change == FieldChange.TestFlip ? "compare.why.test"
                    : t.Change == FieldChange.SourceDouble ? "compare.why.source"
                    : t.Change == FieldChange.SourceFlip ? "compare.why.source-flip" : "compare.why.distance"),
            };
        }
    }

    /// <summary>実験 2 の確認問題の表示用データ（出題した設定）。</summary>
    public sealed class FieldExerciseData
    {
        internal FieldExerciseData(FieldSetting s, FieldPredictionTask task = null) { Setting = s; Result = s.Compute(); Task = task; }
        public FieldSetting Setting { get; }
        public FieldResult Result { get; }
        /// <summary>倍率の問題の変え方（それ以外は null）。</summary>
        public FieldPredictionTask Task { get; }
    }

    /// <summary>
    /// 実験 2 の確認問題（4 種類、1 つ選ぶ）。正解は計算から決める。
    /// 倍率・試験電荷によらないこと・力の向き・電場の大きさ（2 乗を忘れる・cm のまま・F と取り違える、を選択肢にする）。
    /// </summary>
    public static class FieldExercises
    {
        public const string Ratio = "ratio", Independence = "independence", Direction = "direction", Value = "value";
        public static readonly IReadOnlyList<string> Kinds = Array.AsReadOnly(new[] { Ratio, Independence, Direction, Value });
        private static readonly int[] NiceDistances = { 2, 3, 4, 5, 10, 20 };

        public static IEnumerable<TextRequirement> Requirements()
        {
            foreach (var k in Kinds)
            {
                yield return new TextRequirement("exercise." + k + ".title");
                yield return new TextRequirement("exercise." + k + ".description");
            }
            yield return new TextRequirement("exercise.choose-one");
            yield return new TextRequirement("exercise.ratio.prompt", "state", "change");
            yield return new TextRequirement("exercise.independence.prompt", "state", "from", "to");
            yield return new TextRequirement("exercise.independence.choice", "e", "f");
            yield return new TextRequirement("exercise.direction.prompt", "state");
            yield return new TextRequirement("exercise.value.prompt", "state");
            yield return new TextRequirement("exercise.value.mistake.no-square");
            yield return new TextRequirement("exercise.value.mistake.cm");
            yield return new TextRequirement("exercise.value.mistake.force");
            yield return new TextRequirement("exercise.value.how", "k", "Q", "r", "e");
            yield return new TextRequirement("exercise.correct", "answer");
            yield return new TextRequirement("exercise.wrong", "answer");
        }

        public static IReadOnlyList<ExerciseKind> KindsOf(FieldTexts t) =>
            Kinds.Select(k => new ExerciseKind(k, t.T("exercise." + k + ".title"), t.T("exercise." + k + ".description"))).ToList().AsReadOnly();

        private static int NonZero(SeededRandom rng, int max) => (rng.Next(0, 2) == 0 ? -1 : 1) * rng.Next(1, max + 1);

        /// <summary>軸の上の点（Q から d cm、4 方向のどれか）。</summary>
        private static (int x, int y) OnAxis(SeededRandom rng, int d)
        {
            switch (rng.Next(0, 4))
            {
                case 0: return (d, 0);
                case 1: return (-d, 0);
                case 2: return (0, System.Math.Min(d, FieldSetting.MaxY));
                default: return (0, -System.Math.Min(d, FieldSetting.MaxY));
            }
        }

        public static IExercise Create(FieldTexts t, string kindId, int seed)
        {
            if (t == null) throw new ArgumentNullException(nameof(t));
            var rng = new SeededRandom(seed);
            switch (kindId)
            {
                case Ratio: return RatioExercise(t, seed, rng);
                case Independence: return IndependenceExercise(t, seed, rng);
                case Direction: return DirectionExercise(t, seed, rng);
                case Value: return ValueExercise(t, seed, rng);
                default: throw new ArgumentException("確認問題の種類 \"" + kindId + "\" は無い。", nameof(kindId));
            }
        }

        private static GradeResult Grade(FieldTexts t, bool ok, string answer, params string[] details) =>
            new GradeResult(ok, t.Fill(ok ? "exercise.correct" : "exercise.wrong", "answer", answer), details);

        private static IExercise RatioExercise(FieldTexts t, int seed, SeededRandom rng)
        {
            while (true)
            {
                var (x, y) = OnAxis(rng, 2 * rng.Next(1, 8));
                var s = new FieldSetting(NonZero(rng, 5), NonZero(rng, 2), x, y);
                var task = FieldPrediction.Create(s, rng.Next(0, int.MaxValue));
                if (task == null) continue;
                var choices = CoulombPrediction.RatioChoices.Select(c => new ExerciseChoice(c, c + " 倍")).ToList();
                var why = t.Comparison(task.Compare(task.CorrectRatio, task.CorrectSame))[3];
                return new SingleChoice(t.T("exercise.choose-one"), Ratio, seed, t.Fill("exercise.ratio.prompt", "state", t.State(s), "change", t.ChangeText(task)),
                    choices, task.CorrectRatio, new FieldExerciseData(s, task), ok => Grade(t, ok, task.CorrectRatio + " 倍", why));
            }
        }

        private static IExercise IndependenceExercise(FieldTexts t, int seed, SeededRandom rng)
        {
            var m = rng.Next(2, 4);
            var q = NonZero(rng, 1);
            var (x, y) = OnAxis(rng, NiceDistances[rng.Next(0, NiceDistances.Length)]);
            var before = new FieldSetting(NonZero(rng, 10), q, x, y);
            var after = new FieldSetting(before.Source, q * m, x, y);
            var b = before.Compute();
            var a = after.Compute();
            // 正解の組は計算した比から選ぶ
            var eRatio = CoulombPrediction.MatchRatio(a.Field.Length / b.Field.Length);
            var fRatio = CoulombPrediction.MatchRatio(a.Force.Length / b.Force.Length);
            var ms = m.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var pairs = new[] { ("1", ms), (ms, ms), ("1/" + ms, "1"), ("1", "1") };
            var choices = pairs.Select((p, i) => new ExerciseChoice("c" + i, t.Fill("exercise.independence.choice", "e", p.Item1, "f", p.Item2))).ToList();
            var correctIndex = Array.FindIndex(pairs, p => p.Item1 == eRatio && p.Item2 == fRatio);
            if (correctIndex < 0) throw new InvalidOperationException("計算した比（E " + eRatio + "、F " + fRatio + "）が選択肢に無い。");
            var arr = choices.ToArray();
            rng.Shuffle(arr);
            return new SingleChoice(t.T("exercise.choose-one"), Independence, seed,
                t.Fill("exercise.independence.prompt", "state", t.State(before), "from", CoulombTexts.NanoCoulomb(q), "to", CoulombTexts.NanoCoulomb(q * m)),
                arr, "c" + correctIndex, new FieldExerciseData(before),
                ok => Grade(t, ok, choices[correctIndex].Label, t.T("compare.why.test")));
        }

        private static IExercise DirectionExercise(FieldTexts t, int seed, SeededRandom rng)
        {
            var (x, y) = OnAxis(rng, NiceDistances[rng.Next(0, NiceDistances.Length)]);
            var s = new FieldSetting(NonZero(rng, 10), NonZero(rng, 5), x, y);
            var data = new FieldExerciseData(s);
            var correct = Vec3.Dot(data.Result.Force, data.Result.Point) > 0 ? "out" : "in";
            var choices = new[] { new ExerciseChoice("out", t.T("dir.out")), new ExerciseChoice("in", t.T("dir.in")) };
            return new SingleChoice(t.T("exercise.choose-one"), Direction, seed, t.Fill("exercise.direction.prompt", "state", t.State(s)), choices, correct, data,
                ok => Grade(t, ok, t.ForceDirection(data.Result), t.ResultField(data.Result)));
        }

        private static IExercise ValueExercise(FieldTexts t, int seed, SeededRandom rng)
        {
            var d = NiceDistances[rng.Next(0, NiceDistances.Length)];
            var (x, y) = OnAxis(rng, d);
            var s = new FieldSetting(NonZero(rng, 10), NonZero(rng, 5), x, y);
            var data = new FieldExerciseData(s);
            var r = data.Result;
            var k = PhysicalConstants.Coulomb;
            var absQ = System.Math.Abs(r.SourceCharge.Charge);
            var cm = s.DistanceCm;
            var candidates = new List<(string, double, string)>
            {
                ("correct", r.Field.Length, null),
                ("no-square", k * absQ / r.Distance, t.T("exercise.value.mistake.no-square")),
                ("cm", k * absQ / (cm * cm), t.T("exercise.value.mistake.cm")),
                ("force", r.Force.Length, t.T("exercise.value.mistake.force")),
            };
            var (choices, mistakes) = ValueChoices.Build(candidates, FieldTexts.Field, rng);
            var how = t.Fill("exercise.value.how", "k", SiFormat.Scientific(k, 3), "Q", CoulombTexts.Coulomb(r.SourceCharge.Charge),
                "r", SiFormat.Scientific(r.Distance, 3), "e", FieldTexts.Field(r.Field.Length));
            return new SingleChoice(t.T("exercise.choose-one"), Value, seed, t.Fill("exercise.value.prompt", "state", t.State(s)), choices, "correct", data,
                ok => Grade(t, ok, "E = " + FieldTexts.Field(r.Field.Length), how), mistakes);
        }
    }
}
