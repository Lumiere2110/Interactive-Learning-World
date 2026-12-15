using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.Models.Eng.Circuits;

namespace ILW.Lessons.Eng.Circuit
{
    /// <summary>練習問題の表示用データ。回路は例の回路と同じ形（画面は同じ並べ方で描ける）で、値だけ違う。</summary>
    public sealed class CircuitExerciseData
    {
        internal CircuitExerciseData(CircuitPreset preset, IReadOnlyDictionary<string, int> values, string asked, bool askVoltage, int node)
        {
            Result = new CircuitResult(preset, values, true);
            Asked = asked;
            AskVoltage = askVoltage;
            Node = node;
        }

        public CircuitResult Result { get; }
        /// <summary>聞いている素子（合成抵抗の問題では null）。図ではこの素子の値を隠す。</summary>
        public string Asked { get; }
        /// <summary>電圧を聞いているか（false なら電流）。</summary>
        public bool AskVoltage { get; }
        /// <summary>電流則の問題の節点（それ以外は -1）。</summary>
        public int Node { get; }
    }

    /// <summary>
    /// 「直流回路」の練習問題（3種類、答えは整数）。回路の形は例の回路（直列・並列・直並列）で、値を種から選ぶ。
    /// 正解は Model Engine（節点解析・直並列のまとめ）で求め、答えが整数で 1〜99 になる問題だけを出す。
    /// </summary>
    public static class CircuitExercises
    {
        public const string Equivalent = "equivalent";
        public const string ElementValue = "element";
        public const string Kcl = "kcl";
        public static readonly IReadOnlyList<string> Kinds = Array.AsReadOnly(new[] { Equivalent, ElementValue, Kcl });
        public const int MaxAnswer = 99;
        private const int MaxTries = 200;
        private static readonly int[] NiceOhms = { 1, 2, 3, 4, 5, 6, 8, 10, 12 };

        public static IEnumerable<TextRequirement> Requirements()
        {
            foreach (var k in Kinds)
            {
                yield return new TextRequirement("exercise." + k + ".title");
                yield return new TextRequirement("exercise." + k + ".description");
            }
            yield return new TextRequirement("exercise.no-number");
            yield return new TextRequirement("exercise.equivalent.prompt");
            yield return new TextRequirement("exercise.equivalent.correct", "answer");
            yield return new TextRequirement("exercise.equivalent.wrong", "answer");
            yield return new TextRequirement("exercise.equivalent.added-parallel");
            yield return new TextRequirement("exercise.equivalent.parallel-series");
            yield return new TextRequirement("exercise.element.prompt.current", "name");
            yield return new TextRequirement("exercise.element.prompt.voltage", "name");
            yield return new TextRequirement("exercise.element.correct", "answer", "unit");
            yield return new TextRequirement("exercise.element.wrong", "answer", "unit");
            yield return new TextRequirement("exercise.element.full-voltage", "name", "e");
            yield return new TextRequirement("exercise.element.route", "r", "e", "i");
            yield return new TextRequirement("exercise.kcl.prompt", "node", "name");
            yield return new TextRequirement("exercise.kcl.correct", "answer");
            yield return new TextRequirement("exercise.kcl.wrong", "answer");
        }

        public static IReadOnlyList<ExerciseKind> KindsOf(CircuitTexts t) =>
            Kinds.Select(k => new ExerciseKind(k, t.T("exercise." + k + ".title"), t.T("exercise." + k + ".description"))).ToList().AsReadOnly();

        public static IExercise Create(CircuitTexts texts, string kindId, int seed)
        {
            if (texts == null) throw new ArgumentNullException(nameof(texts));
            var rng = new SeededRandom(seed);
            switch (kindId)
            {
                case Equivalent: return new EquivalentExercise(texts, seed, Generate(rng, d => Integral(d.Result.Reduction.Equivalent), null));
                case ElementValue: return new ElementExercise(texts, seed, GenerateElement(rng));
                case Kcl: return new KclExercise(texts, seed, GenerateKcl(rng));
                default: throw new ArgumentException("練習問題の種類 \"" + kindId + "\" は無い。", nameof(kindId));
            }
        }

        private static bool Integral(Rational? x) => x.HasValue && x.Value.IsInteger && x.Value > Rational.Zero && x.Value <= MaxAnswer;

        private static Dictionary<string, int> RandomValues(SeededRandom rng, CircuitPreset p)
        {
            var v = new Dictionary<string, int>();
            foreach (var param in p.UsedParameters)
                v[param] = param.StartsWith("e") ? rng.Next(1, 25) : NiceOhms[rng.Next(0, NiceOhms.Length)];
            return v;
        }

        private static readonly string[] Shapes = { CircuitPresets.Series, CircuitPresets.Parallel, CircuitPresets.Mixed };

        /// <summary>形と値を種から選び、ok を満たす問題を返す（見つからなければ初期値の直並列）。</summary>
        private static CircuitExerciseData Generate(SeededRandom rng, Func<CircuitExerciseData, bool> ok, Func<CircuitPreset, SeededRandom, (string, bool, int)> pick)
        {
            for (var i = 0; i < MaxTries; i++)
            {
                var p = CircuitPresets.Get(Shapes[rng.Next(0, Shapes.Length)]);
                var (asked, voltage, node) = pick != null ? pick(p, rng) : (null, false, -1);
                var d = new CircuitExerciseData(p, RandomValues(rng, p), asked, voltage, node);
                if (d.Result.Solution.Solved && ok(d)) return d;
            }
            var mixed = CircuitPresets.Get(CircuitPresets.Mixed);
            var fallback = pick != null ? ("R2", false, 2) : ((string)null, false, -1);
            return new CircuitExerciseData(mixed, mixed.Defaults, fallback.Item1, fallback.Item2, fallback.Item3);
        }

        private static CircuitExerciseData GenerateElement(SeededRandom rng) =>
            Generate(rng, d => Integral(Answer(d)), (p, r) =>
            {
                var rs = p.Parts.Where(t => t.Kind == ElementKind.Resistor).ToList();
                return (rs[r.Next(0, rs.Count)].Name, r.Chance(0.5), -1);
            });

        /// <summary>電流則の問題：素子が3つ以上つながる節点で、1つの素子の電流を聞く（ほかの電流は図に出す）。</summary>
        private static CircuitExerciseData GenerateKcl(SeededRandom rng) =>
            Generate(rng, d =>
            {
                if (d.Node < 0) return false;
                var c = d.Result.Circuit;
                var touching = c.Elements.Where(e => e.From == d.Node || e.To == d.Node).ToList();
                return touching.Count >= 3 && touching.All(e => d.Result.Solution.Current(e).IsInteger && !d.Result.Solution.Current(e).IsZero)
                       && Integral(d.Result.Solution.Current(c[d.Asked]).Abs());
            }, (p, r) =>
            {
                var nodes = Enumerable.Range(0, p.Nodes.Count).Where(n => p.Parts.Count(t => t.From == n || t.To == n) >= 3).ToList();
                if (nodes.Count == 0) return (null, false, -1);
                var node = nodes[r.Next(0, nodes.Count)];
                var parts = p.Parts.Where(t => t.From == node || t.To == node).ToList();
                return (parts[r.Next(0, parts.Count)].Name, false, node);
            });

        /// <summary>素子の問題の正解（電圧 V または電流の大きさ A）。</summary>
        internal static Rational? Answer(CircuitExerciseData d)
        {
            if (d.Asked == null || !d.Result.Solution.Solved) return null;
            var e = d.Result.Circuit[d.Asked];
            return d.AskVoltage ? d.Result.Solution.Voltage(e) : d.Result.Solution.Current(e).Abs();
        }
    }

    internal abstract class CircuitExerciseBase : IExercise
    {
        protected readonly CircuitTexts T;

        protected CircuitExerciseBase(CircuitTexts texts, string kind, int seed, CircuitExerciseData data)
        {
            T = texts;
            KindId = kind;
            Seed = seed;
            Info = data;
        }

        public string KindId { get; }
        public int Seed { get; }
        public abstract string Prompt { get; }
        public AnswerFormat Format => AnswerFormat.Integer;
        public IReadOnlyList<ExerciseChoice> Choices => new ExerciseChoice[0];
        public int MatrixSize => 0;
        public bool[,] InitialMatrix => new bool[0, 0];
        public object Data => Info;
        protected CircuitExerciseData Info { get; }
        protected CircuitResult R => Info.Result;
        public abstract GradeResult Grade(Answer answer);

        /// <summary>数で答えていなければ、その旨の不正解。答えていれば null。</summary>
        protected GradeResult NotANumber(Answer a, string summary)
        {
            if (a == null) throw new ArgumentNullException(nameof(a));
            return a.Format != AnswerFormat.Integer || !a.Number.HasValue
                ? new GradeResult(false, summary, new[] { T.T("exercise.no-number") })
                : null;
        }

        /// <summary>合成抵抗をまとめる手順の文（解説として添える）。</summary>
        protected IEnumerable<string> Steps() => T.Combine(R).Select(s => s.Detail);
    }

    /// <summary>① 合成抵抗（Ω）。正解は直並列のまとめ（SeriesParallel）。</summary>
    internal sealed class EquivalentExercise : CircuitExerciseBase
    {
        public EquivalentExercise(CircuitTexts t, int seed, CircuitExerciseData d) : base(t, CircuitExercises.Equivalent, seed, d) { }

        public override string Prompt => T.T("exercise.equivalent.prompt");

        public override GradeResult Grade(Answer answer)
        {
            var expected = R.Reduction.Equivalent.Value;
            var wrong = T.Fill("exercise.equivalent.wrong", "answer", T.V(expected));
            var nan = NotANumber(answer, wrong);
            if (nan != null) return nan;
            if (answer.Number.Value == expected)
                return new GradeResult(true, T.Fill("exercise.equivalent.correct", "answer", T.V(expected)), Steps());
            var details = new List<string>();
            var resistors = R.Circuit.Resistors.ToList();
            var sum = resistors.Aggregate(Rational.Zero, (a, e) => a + e.Value);
            var parallelAll = resistors.Aggregate(Rational.Zero, (a, e) => a + e.Value.Inverse()).Inverse();
            if (answer.Number.Value == sum && R.Preset.Id != CircuitPresets.Series) details.Add(T.T("exercise.equivalent.added-parallel"));
            else if (answer.Number.Value == parallelAll && R.Preset.Id != CircuitPresets.Parallel) details.Add(T.T("exercise.equivalent.parallel-series"));
            details.AddRange(Steps());
            return new GradeResult(false, wrong, details);
        }
    }

    /// <summary>② 抵抗1つの電流（A）か電圧（V）。正解は節点解析。</summary>
    internal sealed class ElementExercise : CircuitExerciseBase
    {
        public ElementExercise(CircuitTexts t, int seed, CircuitExerciseData d) : base(t, CircuitExercises.ElementValue, seed, d) { }

        private string Unit => Info.AskVoltage ? "V" : "A";

        public override string Prompt => T.Fill(Info.AskVoltage ? "exercise.element.prompt.voltage" : "exercise.element.prompt.current", "name", Info.Asked);

        public override GradeResult Grade(Answer answer)
        {
            var expected = CircuitExercises.Answer(Info).Value;
            var wrong = T.Fill("exercise.element.wrong", "answer", T.V(expected), "unit", Unit);
            var nan = NotANumber(answer, wrong);
            if (nan != null) return nan;
            var src = R.Circuit.Sources.Single();
            var total = R.Solution.Current(src);
            var details = new List<string>
            {
                T.Fill("exercise.element.route", "r", T.V(R.Reduction.Equivalent.Value), "e", T.V(src.Value), "i", T.V(total)),
                T.Element(R, Info.Asked),
            };
            if (answer.Number.Value == expected)
                return new GradeResult(true, T.Fill("exercise.element.correct", "answer", T.V(expected), "unit", Unit), details);
            // よくある間違い：電源の電圧がそのまま抵抗にかかると考えた
            var e = R.Circuit[Info.Asked];
            var naive = Info.AskVoltage ? src.Value : src.Value / e.Value;
            if (answer.Number.Value == naive && naive != expected)
                details.Insert(0, T.Fill("exercise.element.full-voltage", "name", Info.Asked, "e", T.V(src.Value)));
            return new GradeResult(false, wrong, details);
        }
    }

    /// <summary>③ 電流則の空欄（A）：節点に出入りする電流のうち1つ。</summary>
    internal sealed class KclExercise : CircuitExerciseBase
    {
        public KclExercise(CircuitTexts t, int seed, CircuitExerciseData d) : base(t, CircuitExercises.Kcl, seed, d) { }

        public override string Prompt => T.Fill("exercise.kcl.prompt", "node", R.Circuit.NodeLabels[Info.Node], "name", Info.Asked);

        public override GradeResult Grade(Answer answer)
        {
            var expected = R.Solution.Current(R.Circuit[Info.Asked]).Abs();
            var wrong = T.Fill("exercise.kcl.wrong", "answer", T.V(expected));
            var nan = NotANumber(answer, wrong);
            if (nan != null) return nan;
            var reason = T.Node(R, Info.Node);
            return answer.Number.Value == expected
                ? new GradeResult(true, T.Fill("exercise.kcl.correct", "answer", T.V(expected)), new[] { reason })
                : new GradeResult(false, wrong, new[] { reason });
        }
    }
}
