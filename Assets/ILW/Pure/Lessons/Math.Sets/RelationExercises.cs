using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.Models.Math.Sets;

namespace ILW.Lessons.Math.Sets
{
    /// <summary>練習問題の表示用データ。出題した関係（Hasse のときは半順序とその分析）。</summary>
    public sealed class RelationExerciseData
    {
        internal RelationExerciseData(BinaryRelation relation, PartialOrderResult order)
        {
            Relation = relation;
            Order = order;
        }

        /// <summary>出題した関係（Hasse の問題では答えの半順序そのもの。表示には Order のハッセ図だけを使う）。</summary>
        public BinaryRelation Relation { get; }
        /// <summary>ハッセ図の問題のときの半順序の分析（被覆関係・高さ）。それ以外は null。</summary>
        public PartialOrderResult Order { get; }
        public Universe Set => Relation.Carrier;
    }

    /// <summary>
    /// 「集合と二項関係」の練習問題（設計書 §4.6）。
    /// 問題は種から作る（同じ種なら同じ問題）。正解は Model Engine（性質の判定・同値閉包・半順序の分析）で計算する。
    /// </summary>
    public static class RelationExercises
    {
        public const string Properties = "properties";
        public const string Equivalence = "equivalence";
        public const string Hasse = "hasse";
        public static readonly IReadOnlyList<string> Kinds = Array.AsReadOnly(new[] { Properties, Equivalence, Hasse });

        /// <summary>何度引き直しても条件に合う問題が出ないときの上限（その後は決まった問題を出す）。</summary>
        private const int MaxTries = 64;

        public static IEnumerable<TextRequirement> Requirements()
        {
            foreach (var k in Kinds)
            {
                yield return new TextRequirement("exercise." + k + ".title");
                yield return new TextRequirement("exercise." + k + ".description");
            }
            yield return new TextRequirement("exercise.size-mismatch", "expected", "actual");
            yield return new TextRequirement("exercise.properties.prompt", "set", "pairs");
            yield return new TextRequirement("exercise.properties.correct", "answer");
            yield return new TextRequirement("exercise.properties.wrong", "answer");
            yield return new TextRequirement("exercise.properties.missed", "name", "reason");
            yield return new TextRequirement("exercise.properties.extra", "name", "reason");
            yield return new TextRequirement("exercise.properties.unknown", "id");
            yield return new TextRequirement("exercise.equivalence.prompt", "set", "pairs");
            yield return new TextRequirement("exercise.equivalence.correct", "added");
            yield return new TextRequirement("exercise.equivalence.wrong", "added", "count");
            yield return new TextRequirement("exercise.equivalence.removed", "pairs");
            yield return new TextRequirement("exercise.equivalence.not-equivalence", "name", "reason");
            yield return new TextRequirement("exercise.equivalence.extra", "pairs");
            yield return new TextRequirement("exercise.hasse.prompt", "set");
            yield return new TextRequirement("exercise.hasse.correct", "count");
            yield return new TextRequirement("exercise.hasse.wrong", "count");
            yield return new TextRequirement("exercise.hasse.missing-reflexive", "pairs");
            yield return new TextRequirement("exercise.hasse.missing-cover", "pairs");
            yield return new TextRequirement("exercise.hasse.missing-transitive", "pairs");
            yield return new TextRequirement("exercise.hasse.extra", "pairs");
        }

        public static IReadOnlyList<ExerciseKind> KindsOf(RelationTexts texts) =>
            Kinds.Select(k => new ExerciseKind(k, texts.T("exercise." + k + ".title"), texts.T("exercise." + k + ".description"))).ToList().AsReadOnly();

        public static IExercise Create(RelationTexts texts, string kindId, int seed)
        {
            if (texts == null) throw new ArgumentNullException(nameof(texts));
            var rng = new SeededRandom(seed);
            switch (kindId)
            {
                case Properties: return new PropertySelectExercise(texts, seed, GeneratePropertyRelation(rng));
                case Equivalence: return new EquivalenceCompletionExercise(texts, seed, GenerateEquivalenceProblem(rng));
                case Hasse: return new HasseMatrixExercise(texts, seed, GeneratePartialOrder(rng));
                default: throw new ArgumentException("練習問題の種類 \"" + kindId + "\" は無い。", nameof(kindId));
            }
        }

        // ---------------- 問題の生成 ----------------

        /// <summary>性質を選ぶ問題の関係。答えが偏らないよう、閉包を取って性質を持たせることもある。</summary>
        internal static BinaryRelation GeneratePropertyRelation(SeededRandom rng)
        {
            var u = RelationPresets.NumberSet(rng.Next(3, 5));
            var r = BinaryRelation.FromPredicate(u, (a, b) => rng.Chance(0.35));
            if (rng.Chance(0.4)) r = RelationClosures.Reflexive(r);
            if (rng.Chance(0.35)) r = RelationClosures.Symmetric(r);
            if (rng.Chance(0.3)) r = RelationClosures.Transitive(r);
            return r;
        }

        /// <summary>同値関係にする問題の関係。もとから同値関係ではなく、対が2個以上あり、加える対が 3〜14 個になるもの。</summary>
        internal static BinaryRelation GenerateEquivalenceProblem(SeededRandom rng)
        {
            for (var i = 0; i < MaxTries; i++)
            {
                var u = RelationPresets.NumberSet(rng.Next(4, 6));
                var r = BinaryRelation.FromPredicate(u, (a, b) => a != b && rng.Chance(0.22));
                var added = RelationClosures.Equivalence(r).Count - r.Count;
                if (r.Count >= 2 && added >= 3 && added <= 14 && !EquivalenceAnalysis.Analyze(r).IsEquivalence) return r;
            }
            var fallback = RelationPresets.NumberSet(4);
            return BinaryRelation.FromPairs(fallback, new[] { new OrderedPair(0, 1), new OrderedPair(2, 3) });
        }

        /// <summary>ハッセ図の問題の半順序。全順序でも、どれも比べられない順序でもないもの。</summary>
        internal static BinaryRelation GeneratePartialOrder(SeededRandom rng)
        {
            for (var i = 0; i < MaxTries; i++)
            {
                var n = rng.Next(4, 6);
                var u = RelationPresets.NumberSet(n);
                // 並べ方（線形拡大）を決め、前から後ろへだけ対を張る → 閉路が無いので反射推移閉包は半順序になる
                var order = Enumerable.Range(0, n).ToArray();
                rng.Shuffle(order);
                var rank = new int[n];
                for (var k = 0; k < n; k++) rank[order[k]] = k;
                var dag = BinaryRelation.FromPredicate(u, (a, b) => rank[a] < rank[b] && rng.Chance(0.4));
                var po = RelationClosures.Transitive(RelationClosures.Reflexive(dag));
                var analysis = PartialOrderAnalysis.Analyze(po);
                var comparable = po.Count - n;
                var total = n * (n - 1) / 2;
                if (analysis.IsPartialOrder && comparable >= 2 && comparable < total && analysis.CoverRelation.Count >= n - 2) return po;
            }
            return RelationPresets.Build(RelationPresets.Divides, RelationPresets.NumberSet(4));
        }

        internal static bool[,] ToMatrix(BinaryRelation r)
        {
            var m = new bool[r.Size, r.Size];
            for (var a = 0; a < r.Size; a++)
                for (var b = 0; b < r.Size; b++)
                    m[a, b] = r.Contains(a, b);
            return m;
        }

        internal static BinaryRelation FromMatrix(Universe u, bool[,] m) => BinaryRelation.FromPredicate(u, (a, b) => m[a, b]);

        /// <summary>表の大きさが違えば採点できない旨の結果を返す（違わなければ null）。</summary>
        internal static GradeResult CheckMatrixAnswer(RelationTexts texts, Answer answer, int n)
        {
            if (answer == null) throw new ArgumentNullException(nameof(answer));
            if (answer.Format != AnswerFormat.Matrix || answer.MatrixSize != n)
                return new GradeResult(false, texts.Fill("exercise.size-mismatch", "expected", n + "×" + n,
                    "actual", answer.Format == AnswerFormat.Matrix ? answer.MatrixSize + "×" + answer.MatrixSize : "選択肢"), null);
            return null;
        }
    }

    internal abstract class RelationExerciseBase : IExercise
    {
        protected readonly RelationTexts Texts;

        protected RelationExerciseBase(RelationTexts texts, string kind, int seed, RelationExerciseData data)
        {
            Texts = texts;
            KindId = kind;
            Seed = seed;
            Info = data;
        }

        public string KindId { get; }
        public int Seed { get; }
        public abstract string Prompt { get; }
        public abstract AnswerFormat Format { get; }
        public virtual IReadOnlyList<ExerciseChoice> Choices => new ExerciseChoice[0];
        public int MatrixSize => Info.Set.Size;
        public abstract bool[,] InitialMatrix { get; }
        public object Data => Info;
        protected RelationExerciseData Info { get; }
        protected Universe U => Info.Set;
        public abstract GradeResult Grade(Answer answer);
    }

    /// <summary>① 成り立つ性質をすべて選ぶ。正解は RelationProperties.CheckAll。</summary>
    internal sealed class PropertySelectExercise : RelationExerciseBase
    {
        private readonly IReadOnlyList<PropertyCheck> checks;

        public PropertySelectExercise(RelationTexts texts, int seed, BinaryRelation r)
            : base(texts, RelationExercises.Properties, seed, new RelationExerciseData(r, null))
        {
            checks = RelationProperties.CheckAll(r);
        }

        public override string Prompt => Texts.Fill("exercise.properties.prompt", "set", U.ToString(), "pairs", RelationTexts.PairSet(Info.Relation.Pairs, U));
        public override AnswerFormat Format => AnswerFormat.MultipleChoice;
        public override IReadOnlyList<ExerciseChoice> Choices =>
            checks.Select(c => new ExerciseChoice(c.Property.ToString(), Texts.PropertyName(c.Property))).ToList().AsReadOnly();
        public override bool[,] InitialMatrix => RelationExercises.ToMatrix(Info.Relation);

        public override GradeResult Grade(Answer answer)
        {
            if (answer == null) throw new ArgumentNullException(nameof(answer));
            var holds = checks.Where(c => c.Holds).ToList();
            var answerText = holds.Count == 0 ? Texts.T("word.none") : string.Join("・", holds.Select(c => Texts.PropertyName(c.Property)));
            var details = new List<string>();
            if (answer.Format != AnswerFormat.MultipleChoice)
                return new GradeResult(false, Texts.Fill("exercise.properties.wrong", "answer", answerText), null);
            var chosen = new HashSet<string>(answer.ChoiceIds, StringComparer.Ordinal);
            foreach (var id in chosen.Where(id => checks.All(c => c.Property.ToString() != id)))
                details.Add(Texts.Fill("exercise.properties.unknown", "id", id));
            foreach (var c in checks)
            {
                var picked = chosen.Contains(c.Property.ToString());
                if (c.Holds && !picked)
                    details.Add(Texts.Fill("exercise.properties.missed", "name", Texts.PropertyName(c.Property), "reason", Texts.Property(c, U)));
                else if (!c.Holds && picked)
                    details.Add(Texts.Fill("exercise.properties.extra", "name", Texts.PropertyName(c.Property), "reason", Texts.Property(c, U)));
            }
            var correct = details.Count == 0;
            return new GradeResult(correct, Texts.Fill(correct ? "exercise.properties.correct" : "exercise.properties.wrong", "answer", answerText), details);
        }
    }

    /// <summary>② 最少の対を加えて同値関係にする。正解は同値閉包（RelationClosures.Equivalence）。</summary>
    internal sealed class EquivalenceCompletionExercise : RelationExerciseBase
    {
        private readonly BinaryRelation expected;

        public EquivalenceCompletionExercise(RelationTexts texts, int seed, BinaryRelation r)
            : base(texts, RelationExercises.Equivalence, seed, new RelationExerciseData(r, null))
        {
            expected = RelationClosures.Equivalence(r);
        }

        public override string Prompt => Texts.Fill("exercise.equivalence.prompt", "set", U.ToString(), "pairs", RelationTexts.PairSet(Info.Relation.Pairs, U));
        public override AnswerFormat Format => AnswerFormat.Matrix;
        public override bool[,] InitialMatrix => RelationExercises.ToMatrix(Info.Relation);

        public override GradeResult Grade(Answer answer)
        {
            var bad = RelationExercises.CheckMatrixAnswer(Texts, answer, U.Size);
            if (bad != null) return bad;
            var given = RelationExercises.FromMatrix(U, answer.ToMatrix());
            var r = Info.Relation;
            var added = expected.Pairs.Where(p => !r.Contains(p)).ToList();
            if (given.Equals(expected))
                return new GradeResult(true, Texts.Fill("exercise.equivalence.correct", "added", RelationTexts.PairSet(added, U)), null);

            var details = new List<string>();
            var removed = r.Pairs.Where(p => !given.Contains(p)).ToList();
            if (removed.Count > 0) details.Add(Texts.Fill("exercise.equivalence.removed", "pairs", RelationTexts.Pairs(removed, U)));
            var eq = EquivalenceAnalysis.Analyze(given);
            foreach (var f in eq.FailedProperties)
                details.Add(Texts.Fill("exercise.equivalence.not-equivalence", "name", Texts.PropertyName(f.Property), "reason", Texts.Property(f, U)));
            if (eq.IsEquivalence && removed.Count == 0)
            {
                // 同値関係で R を含むなら同値閉包を含む（最小性）。余分な対＝答え − 同値閉包
                var extra = given.Pairs.Where(p => !expected.Contains(p)).ToList();
                details.Add(Texts.Fill("exercise.equivalence.extra", "pairs", RelationTexts.Pairs(extra, U)));
            }
            return new GradeResult(false, Texts.Fill("exercise.equivalence.wrong", "added", RelationTexts.PairSet(added, U), "count", added.Count.ToString()), details);
        }
    }

    /// <summary>③ ハッセ図から半順序の関係行列を答える。正解は出題した半順序そのもの。</summary>
    internal sealed class HasseMatrixExercise : RelationExerciseBase
    {
        public HasseMatrixExercise(RelationTexts texts, int seed, BinaryRelation order)
            : base(texts, RelationExercises.Hasse, seed, new RelationExerciseData(order, PartialOrderAnalysis.Analyze(order)))
        {
            if (!Info.Order.IsPartialOrder) throw new ArgumentException("ハッセ図の問題には半順序が必要。", nameof(order));
        }

        public override string Prompt => Texts.Fill("exercise.hasse.prompt", "set", U.ToString());
        public override AnswerFormat Format => AnswerFormat.Matrix;
        public override bool[,] InitialMatrix => new bool[U.Size, U.Size];

        public override GradeResult Grade(Answer answer)
        {
            var bad = RelationExercises.CheckMatrixAnswer(Texts, answer, U.Size);
            if (bad != null) return bad;
            var given = RelationExercises.FromMatrix(U, answer.ToMatrix());
            var order = Info.Relation;
            var count = order.Count.ToString();
            if (given.Equals(order)) return new GradeResult(true, Texts.Fill("exercise.hasse.correct", "count", count), null);

            var missing = order.Pairs.Where(p => !given.Contains(p)).ToList();
            var cover = Info.Order.CoverRelation;
            var details = new List<string>();
            var reflexive = missing.Where(p => p.IsDiagonal).ToList();
            var covers = missing.Where(p => !p.IsDiagonal && cover.Contains(p)).ToList();
            var transitive = missing.Where(p => !p.IsDiagonal && !cover.Contains(p)).ToList();
            if (reflexive.Count > 0) details.Add(Texts.Fill("exercise.hasse.missing-reflexive", "pairs", RelationTexts.Pairs(reflexive, U)));
            if (covers.Count > 0) details.Add(Texts.Fill("exercise.hasse.missing-cover", "pairs", RelationTexts.Pairs(covers, U)));
            if (transitive.Count > 0) details.Add(Texts.Fill("exercise.hasse.missing-transitive", "pairs", RelationTexts.Pairs(transitive, U)));
            var extra = given.Pairs.Where(p => !order.Contains(p)).ToList();
            if (extra.Count > 0) details.Add(Texts.Fill("exercise.hasse.extra", "pairs", RelationTexts.Pairs(extra, U)));
            return new GradeResult(false, Texts.Fill("exercise.hasse.wrong", "count", count), details);
        }
    }
}
