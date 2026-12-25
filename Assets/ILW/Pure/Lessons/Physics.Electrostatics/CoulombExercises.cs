using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.Models.Physics;

namespace ILW.Lessons.Physics.Electrostatics
{
    /// <summary>確認問題の表示用データ（出題した設定。図はこの設定で描く）。</summary>
    public sealed class CoulombExerciseData
    {
        internal CoulombExerciseData(CoulombSetting setting, PredictionTask change)
        {
            Setting = setting;
            Result = setting.Compute();
            Change = change;
        }

        public CoulombSetting Setting { get; }
        public CoulombResult Result { get; }
        /// <summary>倍率の問題の変え方（それ以外は null）。</summary>
        public PredictionTask Change { get; }
    }

    /// <summary>
    /// 「クーロンの法則」の確認問題（4 種類、1 つ選ぶ）。設定は種から選び、正解は Model Engine の計算から決める（手書きの正解を持たない）。
    /// 倍率・力の向き・力の大きさ（よくある間違いを選択肢にする）・作用反作用。
    /// </summary>
    public static class CoulombExercises
    {
        public const string Ratio = "ratio";
        public const string Direction = "direction";
        public const string Value = "value";
        public const string Reaction = "reaction";
        public static readonly IReadOnlyList<string> Kinds = Array.AsReadOnly(new[] { Ratio, Direction, Value, Reaction });
        /// <summary>力の大きさの問題で使う距離（cm）。</summary>
        private static readonly int[] NiceDistances = { 2, 3, 4, 5, 10, 20, 30 };

        public static IEnumerable<TextRequirement> Requirements()
        {
            foreach (var k in Kinds)
            {
                yield return new TextRequirement("exercise." + k + ".title");
                yield return new TextRequirement("exercise." + k + ".description");
            }
            yield return new TextRequirement("exercise.ratio.prompt", "state", "change");
            yield return new TextRequirement("exercise.ratio.correct", "answer");
            yield return new TextRequirement("exercise.ratio.wrong", "answer");
            yield return new TextRequirement("exercise.direction.prompt", "state");
            yield return new TextRequirement("exercise.direction.toward");
            yield return new TextRequirement("exercise.direction.away");
            yield return new TextRequirement("exercise.direction.correct", "kind");
            yield return new TextRequirement("exercise.direction.wrong", "kind");
            yield return new TextRequirement("exercise.value.prompt", "state");
            yield return new TextRequirement("exercise.value.correct", "answer");
            yield return new TextRequirement("exercise.value.wrong", "answer");
            yield return new TextRequirement("exercise.value.mistake.no-square");
            yield return new TextRequirement("exercise.value.mistake.cm");
            yield return new TextRequirement("exercise.value.mistake.no-k");
            yield return new TextRequirement("exercise.value.how", "k", "q1", "q2", "r", "f");
            yield return new TextRequirement("exercise.reaction.prompt", "state");
            yield return new TextRequirement("exercise.reaction.q1");
            yield return new TextRequirement("exercise.reaction.q2");
            yield return new TextRequirement("exercise.reaction.same");
            yield return new TextRequirement("exercise.reaction.correct", "f");
            yield return new TextRequirement("exercise.reaction.wrong", "f");
            yield return new TextRequirement("exercise.choose-one");
        }

        public static IReadOnlyList<ExerciseKind> KindsOf(CoulombTexts t) =>
            Kinds.Select(k => new ExerciseKind(k, t.T("exercise." + k + ".title"), t.T("exercise." + k + ".description"))).ToList().AsReadOnly();

        public static IExercise Create(CoulombTexts texts, string kindId, int seed)
        {
            if (texts == null) throw new ArgumentNullException(nameof(texts));
            var rng = new SeededRandom(seed);
            switch (kindId)
            {
                case Ratio: return RatioExercise(texts, seed, rng);
                case Direction: return DirectionExercise(texts, seed, rng);
                case Value: return ValueExercise(texts, seed, rng);
                case Reaction: return ReactionExercise(texts, seed, rng);
                default: throw new ArgumentException("確認問題の種類 \"" + kindId + "\" は無い。", nameof(kindId));
            }
        }

        private static int SmallCharge(SeededRandom rng) => (rng.Next(0, 2) == 0 ? -1 : 1) * rng.Next(1, 6);
        private static int NonZeroCharge(SeededRandom rng) => (rng.Next(0, 2) == 0 ? -1 : 1) * rng.Next(1, CoulombSetting.MaxCharge + 1);

        private static IExercise RatioExercise(CoulombTexts t, int seed, SeededRandom rng)
        {
            // 変え方が出せる設定を選ぶ（電荷は ±1〜5 nC、距離は 2〜16 cm の偶数なので、電荷が 0 でないので必ず 1 つ以上出せる）
            while (true)
            {
                var s = new CoulombSetting(SmallCharge(rng), SmallCharge(rng), 2 * rng.Next(1, 9));
                var task = CoulombPrediction.Create(s, rng.Next(0, int.MaxValue));
                if (task == null) continue;
                var data = new CoulombExerciseData(s, task);
                var choices = CoulombPrediction.RatioChoices.Select(c => new ExerciseChoice(c, c + " 倍")).ToList();
                return new ChoiceExercise(t.T("exercise.choose-one"), Ratio, seed, t.Fill("exercise.ratio.prompt", "state", t.State(s), "change", t.ChangeText(task)), choices, task.CorrectRatio, data,
                    ok => new GradeResult(ok, t.Fill(ok ? "exercise.ratio.correct" : "exercise.ratio.wrong", "answer", task.CorrectRatio + " 倍"),
                        t.Comparison(task.Compare(task.CorrectRatio, task.CorrectKind, null)).Skip(3)));
            }
        }

        private static IExercise DirectionExercise(CoulombTexts t, int seed, SeededRandom rng)
        {
            var s = new CoulombSetting(NonZeroCharge(rng), NonZeroCharge(rng), rng.Next(2, 31));
            var data = new CoulombExerciseData(s, null);
            var correct = data.Result.ForceOn2TowardQ1 ? "toward" : "away";
            var choices = new[] { new ExerciseChoice("toward", t.T("exercise.direction.toward")), new ExerciseChoice("away", t.T("exercise.direction.away")) };
            return new ChoiceExercise(t.T("exercise.choose-one"), Direction, seed, t.Fill("exercise.direction.prompt", "state", t.State(s)), choices, correct, data,
                ok => new GradeResult(ok, t.Fill(ok ? "exercise.direction.correct" : "exercise.direction.wrong", "kind", t.Kind(data.Result.Kind)), new string[0]));
        }

        private static IExercise ValueExercise(CoulombTexts t, int seed, SeededRandom rng)
        {
            var s = new CoulombSetting(NonZeroCharge(rng), NonZeroCharge(rng), NiceDistances[rng.Next(0, NiceDistances.Length)]);
            var data = new CoulombExerciseData(s, null);
            var r = data.Result;
            var k = PhysicalConstants.Coulomb;
            var qq = System.Math.Abs(r.Q1 * r.Q2);
            // 正解と、よくある間違い（2 乗を忘れる・cm のまま計算する・k を掛け忘れる）。値は計算で作る
            var values = new List<(string id, double f, string mistake)>
            {
                ("correct", r.Magnitude, null),
                ("no-square", k * qq / r.Distance, "exercise.value.mistake.no-square"),
                ("cm", k * qq / (s.R * (double)s.R), "exercise.value.mistake.cm"),
                ("no-k", qq / (r.Distance * r.Distance), "exercise.value.mistake.no-k"),
            };
            var order = values.ToArray();
            rng.Shuffle(order);
            var choices = order.Select(v => new ExerciseChoice(v.id, CoulombTexts.Force(v.f))).ToList();
            var how = t.Fill("exercise.value.how", "k", Models.Physics.Display.SiFormat.Scientific(k, 3), "q1", CoulombTexts.Coulomb(r.Q1),
                "q2", CoulombTexts.Coulomb(r.Q2), "r", Models.Physics.Display.SiFormat.Scientific(r.Distance, 3), "f", CoulombTexts.Force(r.Magnitude));
            return new ChoiceExercise(t.T("exercise.choose-one"), Value, seed, t.Fill("exercise.value.prompt", "state", t.State(s)), choices, "correct", data,
                ok => new GradeResult(ok, t.Fill(ok ? "exercise.value.correct" : "exercise.value.wrong", "answer", CoulombTexts.Force(r.Magnitude)), new[] { how }),
                chosen => values.Where(v => v.id == chosen && v.mistake != null).Select(v => t.T(v.mistake)));
        }

        private static IExercise ReactionExercise(CoulombTexts t, int seed, SeededRandom rng)
        {
            int q1, q2;
            do { q1 = NonZeroCharge(rng); q2 = NonZeroCharge(rng); } while (System.Math.Abs(q1) == System.Math.Abs(q2));
            var s = new CoulombSetting(q1, q2, rng.Next(2, 31));
            var data = new CoulombExerciseData(s, null);
            var f1 = data.Result.ForceOn1.Length;
            var f2 = data.Result.ForceOn2.Length;
            var correct = System.Math.Abs(f1 - f2) <= 1e-12 * System.Math.Max(f1, f2) ? "same" : f1 > f2 ? "q1" : "q2";
            var choices = new[]
            {
                new ExerciseChoice("q1", t.T("exercise.reaction.q1")), new ExerciseChoice("q2", t.T("exercise.reaction.q2")), new ExerciseChoice("same", t.T("exercise.reaction.same")),
            };
            return new ChoiceExercise(t.T("exercise.choose-one"), Reaction, seed, t.Fill("exercise.reaction.prompt", "state", t.State(s)), choices, correct, data,
                ok => new GradeResult(ok, t.Fill(ok ? "exercise.reaction.correct" : "exercise.reaction.wrong", "f", CoulombTexts.Force(f1)), new string[0]));
        }

        /// <summary>1 つ選ぶ問題（採点は正解の選択肢と比べるだけ。正解は作るときに計算で決めてある）。</summary>
        private sealed class ChoiceExercise : IExercise
        {
            private readonly string correct;
            private readonly Func<bool, GradeResult> grade;
            private readonly Func<string, IEnumerable<string>> mistakeOf;
            private readonly string chooseOne;

            public ChoiceExercise(string chooseOne, string kind, int seed, string prompt, IReadOnlyList<ExerciseChoice> choices, string correct, CoulombExerciseData data,
                Func<bool, GradeResult> grade, Func<string, IEnumerable<string>> mistakeOf = null)
            {
                KindId = kind; Seed = seed; Prompt = prompt; Choices = choices; Data = data;
                this.correct = correct; this.grade = grade; this.mistakeOf = mistakeOf;
                if (choices.All(c => c.Id != correct)) throw new InvalidOperationException("正解 \"" + correct + "\" が選択肢に無い。");
                if (choices.Select(c => c.Label).Distinct().Count() != choices.Count) throw new InvalidOperationException("同じ文字の選択肢がある：" + string.Join("／", choices.Select(c => c.Label)));
                this.chooseOne = chooseOne;
            }

            public string KindId { get; }
            public int Seed { get; }
            public string Prompt { get; }
            public AnswerFormat Format => AnswerFormat.SingleChoice;
            public IReadOnlyList<ExerciseChoice> Choices { get; }
            public int MatrixSize => 0;
            public bool[,] InitialMatrix => null;
            public object Data { get; }
            public string Correct => correct;

            public GradeResult Grade(Answer answer)
            {
                if (answer == null) throw new ArgumentNullException(nameof(answer));
                if (answer.ChoiceIds.Count != 1) return new GradeResult(false, chooseOne, new string[0]);
                var chosen = answer.ChoiceIds[0];
                var ok = chosen == correct;
                var g = grade(ok);
                if (ok || mistakeOf == null) return g;
                var why = mistakeOf(chosen).ToList();
                return new GradeResult(false, g.Summary, why.Concat(g.Details), why.FirstOrDefault());
            }
        }
    }
}
