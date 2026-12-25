using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.Plots;

namespace ILW.Experiments
{
    /// <summary>値を変える部品の形。Number＝数を増減、Option＝名前から選ぶ、Cycle＝押すたびに次の記号、Bits＝マスごとに入れる・消す。</summary>
    public enum LabFieldKind { Number, Option, Cycle, Bits }

    /// <summary>実験で変える 1 つの値（整数の段）。名前・説明は教材データの parameters、表示のしかたはここで決める。</summary>
    public sealed class LabField
    {
        public LabField(string id, string group, int min, int max, Func<int, string> format)
        {
            Id = id; Group = group; Min = min; Max = max;
            Format = format ?? throw new ArgumentNullException(nameof(format));
        }

        /// <summary>選ぶ値（0 から。文字は教材データの texts「option.値の名前.番号」）。</summary>
        public static LabField Option(string id, string group, int count) => new LabField(id, group, 0, count - 1, v => v.ToString()) { OptionCount = count, Kind = LabFieldKind.Option };

        /// <summary>押すたびに次へ進む記号（同じまとまりで続くものは、画面で横に並んで 1 つの式に見える）。</summary>
        public static LabField Cycle(string id, string group, IReadOnlyList<string> symbols) =>
            new LabField(id, group, 0, symbols.Count - 1, v => v < 0 || v >= symbols.Count ? v.ToString() : symbols[v]) { Kind = LabFieldKind.Cycle };

        /// <summary>
        /// 0/1 のマスの並び（i 番目のマスは 2 進数の i 桁目）。使うマスの数は今の設定から、マスの文字は番号と今の設定から決める。
        /// </summary>
        public static LabField Bits(string id, string group, int max, int columns, Func<IReadOnlyDictionary<string, int>, int> count,
            Func<int, bool, IReadOnlyDictionary<string, int>, string> cell) =>
            new LabField(id, group, 0, (1 << max) - 1, v => v.ToString()) { Kind = LabFieldKind.Bits, BitMax = max, BitColumns = columns, BitCount = count, BitText = cell };

        public string Id { get; }
        /// <summary>まとまり（画面では 1 つずつ出す。名前は texts「group.まとまり」）。</summary>
        public string Group { get; }
        public int Min { get; }
        public int Max { get; }
        public Func<int, string> Format { get; }
        /// <summary>選ぶ値なら選べる数、数の値なら 0。</summary>
        public int OptionCount { get; private set; }
        public LabFieldKind Kind { get; private set; }
        /// <summary>数の値の、大きい方のボタンで変わる量。</summary>
        public int BigStep { get; set; } = 5;
        public int BitMax { get; private set; }
        public int BitColumns { get; private set; }
        public Func<IReadOnlyDictionary<string, int>, int> BitCount { get; private set; }
        public Func<int, bool, IReadOnlyDictionary<string, int>, string> BitText { get; private set; }
    }

    /// <summary>よく使う設定（ボタンの文字は texts「preset.名前」）。</summary>
    public sealed class LabPreset
    {
        public LabPreset(string id, IReadOnlyDictionary<string, int> values) { Id = id; Values = values; }
        public string Id { get; }
        public IReadOnlyDictionary<string, int> Values { get; }
    }

    /// <summary>予測の問題：「After に変えると、どうなる？」。正解は計算から決める。</summary>
    public sealed class LabPrediction
    {
        public LabPrediction(string prompt, IReadOnlyList<ExerciseChoice> choices, string correct,
            IReadOnlyDictionary<string, int> before, IReadOnlyDictionary<string, int> after, string change, string fact, string why)
        {
            if (choices.All(c => c.Id != correct)) throw new InvalidOperationException("正解 \"" + correct + "\" が選択肢に無い。");
            Prompt = prompt; Choices = choices; Correct = correct; Before = before; After = after; Change = change; Fact = fact; Why = why;
        }

        public string Prompt { get; }
        public IReadOnlyList<ExerciseChoice> Choices { get; }
        public string Correct { get; }
        public IReadOnlyDictionary<string, int> Before { get; }
        public IReadOnlyDictionary<string, int> After { get; }
        /// <summary>変えること（実験のボタンの文字）。</summary>
        public string Change { get; }
        /// <summary>計算の結果の文（変える前 → 変えた後の値）。</summary>
        public string Fact { get; }
        /// <summary>そうなる理由。</summary>
        public string Why { get; }
        public string Label(string choiceId) => Choices.FirstOrDefault(c => c.Id == choiceId)?.Label;
        public bool IsCorrect(string choiceId) => choiceId == Correct;
    }

    /// <summary>確認問題の表示用データ（出題した設定と計算結果）。</summary>
    public sealed class LabExerciseData
    {
        public LabExerciseData(IReadOnlyDictionary<string, int> values, object result) { Values = values; Result = result; }
        public IReadOnlyDictionary<string, int> Values { get; }
        public object Result { get; }
    }

    /// <summary>画面（LabView）が「実験の教材」に求めること。計算の中身は知らない。</summary>
    public interface ILabLesson
    {
        IReadOnlyList<LabField> Fields { get; }
        IReadOnlyList<LabPreset> Presets { get; }
        /// <summary>今の設定で使う値か（使わない値は画面に出さない）。</summary>
        bool Uses(string fieldId, IReadOnlyDictionary<string, int> values);
        string Text(string key);
        string ResultText(object result);
        IReadOnlyList<PlotData> Plots(object result);
        /// <summary>予測の問題を作る（作れる問題が無ければ null）。</summary>
        LabPrediction CreatePrediction(IReadOnlyDictionary<string, int> values, int seed);
        IReadOnlyDictionary<string, int> CurrentValues { get; }
    }

    /// <summary>
    /// 式を実験で確かめる教材の土台（科目によらない）。教材は、値・計算・変化の候補・確認問題を書くだけにする。
    /// 文章はすべて教材データの texts に置き、足りない・余計な文章は読み込みで見つける。
    /// </summary>
    public abstract class LabLesson : IntegerLessonBase, ILabLesson, ISettingsText
    {
        /// <summary>「何倍になるか」の選択肢。</summary>
        private static readonly (string id, double ratio, string label)[] Ratios =
        {
            ("r8", 8, "8倍"), ("r4", 4, "4倍"), ("r2", 2, "2倍"), ("r1", 1, "変わらない"), ("r1_2", 0.5, "1/2倍"), ("r1_4", 0.25, "1/4倍"), ("r1_8", 0.125, "1/8倍"),
        };

        protected LabLesson(string id, IReadOnlyList<LabField> fields)
            : base(id, fields.Select(f => ParameterSpec.Integer(f.Id, f.Min, f.Max)).ToList().AsReadOnly()) { Fields = fields; }

        public IReadOnlyList<LabField> Fields { get; }
        public abstract IReadOnlyList<LabPreset> Presets { get; }
        public IReadOnlyDictionary<string, int> CurrentValues => Values;
        protected override IReadOnlyDictionary<string, int> InitialValues => Presets[0].Values;
        public virtual bool Uses(string fieldId, IReadOnlyDictionary<string, int> values) => true;
        public abstract string ResultText(object result);
        public abstract IReadOnlyList<PlotData> Plots(object result);

        // ---- 文章 ----

        /// <summary>この教材が使う文章（「名前」または「名前:入れる値,入れる値」）。</summary>
        protected abstract IEnumerable<string> TextKeys { get; }
        /// <summary>確認問題の種類（名前と、問題文に入れる値）。</summary>
        protected abstract IReadOnlyList<(string id, string prompt, string mistakes)> ExerciseList { get; }
        public const int HintCount = 3;

        private IEnumerable<TextRequirement> Requirements()
        {
            TextRequirement Req(string s)
            {
                var i = s.IndexOf(':');
                return i < 0 ? new TextRequirement(s) : new TextRequirement(s.Substring(0, i), s.Substring(i + 1).Split(','));
            }
            foreach (var k in TextKeys) yield return Req(k);
            foreach (var c in ChangeList) { yield return Req("predict." + c.Key); yield return Req("why." + c.Key); }
            foreach (var p in Presets) yield return Req("preset." + p.Id);
            foreach (var g in Fields.Select(f => f.Group).Distinct()) yield return Req("group." + g);
            foreach (var f in Fields.Where(f => f.OptionCount > 0))
                for (var i = 0; i < f.OptionCount; i++) yield return Req("option." + f.Id + "." + i);
            foreach (var (id, prompt, mistakes) in ExerciseList)
            {
                yield return Req("exercise." + id + ".title");
                yield return Req("exercise." + id + ".description");
                yield return Req("exercise." + id + ".prompt" + (prompt == "" ? "" : ":" + prompt));
                for (var h = 1; h <= HintCount; h++) yield return Req("exercise." + id + ".hint" + h);
                foreach (var m in mistakes.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) yield return Req("exercise." + id + ".mistake." + m);
            }
            yield return Req("legend");
            yield return Req("ideal");
            yield return Req("exercise.legend");
        }

        protected override IEnumerable<string> CheckTexts(LessonDefinition d) => TextRequirement.Check(d.Texts, Requirements());
        protected override void OnLoaded(LessonDefinition d) { }
        public IReadOnlyList<KeyValuePair<string, string>> SettingsText()
        {
            var v = CurrentValues;
            return Fields.Where(f => Uses(f.Id, v)).Select(f => new KeyValuePair<string, string>(Definition.Parameters[f.Id].Label, Shown(f.Id, v[f.Id]))).ToList();
        }

        public string Text(string key) => Definition.Text(key);
        protected string Fill(string key, params string[] nameValues) => TextTemplate.Fill(Definition.Text(key), nameValues);
        protected string Label(string fieldId) => Definition.Parameters[fieldId].Label;

        /// <summary>値を画面の文字にする（選ぶ値は選択肢の名前）。</summary>
        public string Shown(string fieldId, int value)
        {
            var f = Fields.First(x => x.Id == fieldId);
            return f.OptionCount > 0 ? Text("option." + fieldId + "." + value) : f.Format(value);
        }

        /// <summary>予測の問題に出す「何をどう変えるか」の文。表の値（Bits）は内部の数のままでは読めないので、教材ごとに文を決める。</summary>
        protected virtual string ChangeText(string fieldId, IReadOnlyDictionary<string, int> before, IReadOnlyDictionary<string, int> after)
        {
            if (Fields.First(x => x.Id == fieldId).Kind == LabFieldKind.Bits) throw new NotSupportedException(Id.Value + " " + fieldId + "：表の値の変え方の文（ChangeText）が無い。");
            return Label(fieldId) + "：" + Shown(fieldId, before[fieldId]) + " → " + Shown(fieldId, after[fieldId]);
        }

        protected override string RangeProblem(ParameterSpec spec, int value)
        {
            var f = Fields.First(x => x.Id == spec.Id);
            // 表から選ぶ値（刻み幅など）は、範囲の外の値を文字にできない。書くのは両端だけにする
            return Label(spec.Id) + "は " + f.Format(spec.Min) + " 〜 " + f.Format(spec.Max) + "（これより先は範囲外）。";
        }

        protected override string CombinationProblem(IReadOnlyDictionary<string, int> v) => null;
        protected override IReadOnlyList<Explanation> ExplainResult(object result) => new[]
        {
            new Explanation("result", "結果", ResultText(result)),
            new Explanation("ideal", "理想化と現実のずれ", Text("ideal")),
        };

        // ---- 値の組 ----

        protected static IReadOnlyDictionary<string, int> Set(params object[] nameValues)
        {
            var d = new Dictionary<string, int>();
            for (var i = 0; i < nameValues.Length; i += 2) d[(string)nameValues[i]] = (int)nameValues[i + 1];
            return d;
        }

        protected static IReadOnlyDictionary<string, int> With(IReadOnlyDictionary<string, int> v, params object[] nameValues)
        {
            var d = v.ToDictionary(kv => kv.Key, kv => kv.Value);
            for (var i = 0; i < nameValues.Length; i += 2)
            {
                if (!d.ContainsKey((string)nameValues[i])) throw new KeyNotFoundException((string)nameValues[i]);
                d[(string)nameValues[i]] = (int)nameValues[i + 1];
            }
            return d;
        }

        private bool IsValid(IReadOnlyDictionary<string, int> v) =>
            Parameters.All(p => v[p.Id] >= p.Min && v[p.Id] <= p.Max) && CombinationProblem(v) == null;

        protected object ResultOf(IReadOnlyDictionary<string, int> v) => Compute(v).result;

        // ---- 予測 ----

        /// <summary>「この値をこう変えると、この量は？」の 1 つ。</summary>
        protected sealed class Change
        {
            /// <summary>何倍になるかを聞く。field を factor 倍（割り切れる・範囲の中のときだけ出す）にし、ほかの値は moves で変える。</summary>
            public Change(string key, string field, double factor, Func<object, double> value, Func<double, string> format, Func<IReadOnlyDictionary<string, int>, bool> when = null)
            {
                Key = key; Field = field; Value = value; Format = format; When = when ?? (_ => true);
                Apply = v =>
                {
                    var x = v[field] * factor;
                    return x == 0 || x != System.Math.Round(x) || x == v[field] ? null : With(v, field, (int)x);
                };
            }

            /// <summary>変え方を自由に書く。choice があれば、倍率の代わりにその選択肢（id と文字の名前）で聞く。</summary>
            public Change(string key, Func<IReadOnlyDictionary<string, int>, IReadOnlyDictionary<string, int>> apply, Func<object, double> value, Func<double, string> format,
                Func<IReadOnlyDictionary<string, int>, bool> when = null, string[] choices = null, Func<object, object, string> choice = null)
            {
                Key = key; Apply = apply; Value = value; Format = format; When = when ?? (_ => true); Choices = choices; Choice = choice;
            }

            public string Key { get; }
            public string Field { get; }
            public Func<IReadOnlyDictionary<string, int>, IReadOnlyDictionary<string, int>> Apply { get; }
            public Func<object, double> Value { get; }
            public Func<double, string> Format { get; }
            public Func<IReadOnlyDictionary<string, int>, bool> When { get; }
            public string[] Choices { get; }
            public Func<object, object, string> Choice { get; }
        }

        protected abstract IReadOnlyList<Change> ChangeList { get; }

        /// <summary>今の設定から出せる予測の問題を全部（テストで正解を確かめるため公開）。</summary>
        public IReadOnlyList<LabPrediction> Predictions(IReadOnlyDictionary<string, int> values)
        {
            var list = new List<LabPrediction>();
            var before = ResultOf(values);
            foreach (var c in ChangeList)
            {
                if (!c.When(values)) continue;
                var after = c.Apply(values);
                if (after == null || !IsValid(after)) continue;
                var r = ResultOf(after);
                double a = c.Value(before), b = c.Value(r);
                string correct;
                IReadOnlyList<ExerciseChoice> choices;
                if (c.Choices != null)
                {
                    correct = c.Choice(before, r);
                    if (correct == null) continue;
                    choices = c.Choices.Select(x => new ExerciseChoice(x, Text("choice." + x))).ToList();
                }
                else
                {
                    if (a == 0 || !(System.Math.Abs(a) > 0)) continue;
                    correct = Ratios.Where(x => System.Math.Abs(b / a / x.ratio - 1) < 1e-9).Select(x => x.id).FirstOrDefault();
                    if (correct == null) continue; // 選択肢に無い倍率になる変え方は出さない
                    choices = Ratios.Select(x => new ExerciseChoice(x.id, x.label)).ToList();
                }
                var change = string.Join("、", values.Keys.Where(k => values[k] != after[k]).Select(k => ChangeText(k, values, after)));
                list.Add(new LabPrediction("今の設定から\n" + change + "\nに変える。\n" + Text("predict." + c.Key), choices, correct, values, after, change,
                    c.Format(a) + " → " + c.Format(b), Text("why." + c.Key)));
            }
            return list;
        }

        public LabPrediction CreatePrediction(IReadOnlyDictionary<string, int> values, int seed)
        {
            var list = Predictions(values);
            return list.Count == 0 ? null : list[new SeededRandom(seed).Next(0, list.Count)];
        }

        // ---- 確認問題 ----

        protected override IReadOnlyList<ExerciseKind> Kinds =>
            ExerciseList.Select(k => new ExerciseKind(k.id, Text("exercise." + k.id + ".title"), Text("exercise." + k.id + ".description"))).ToList().AsReadOnly();

        protected abstract IExercise Make(string kind, int seed, SeededRandom rng);

        protected override IExercise MakeExercise(string kindId, int seed)
        {
            if (ExerciseList.All(k => k.id != kindId)) throw new ArgumentException("確認問題の種類 \"" + kindId + "\" は無い。", nameof(kindId));
            return Make(kindId, seed, new SeededRandom(seed));
        }

        /// <summary>条件に合う設定が出るまで乱数で作る。</summary>
        protected T Draw<T>(Func<T> make, Func<T, bool> ok)
        {
            for (var i = 0; i < 2000; i++) { var x = make(); if (ok(x)) return x; }
            throw new InvalidOperationException("条件に合う問題を作れなかった。");
        }

        /// <summary>乱数で選んだ設定（使える組み合わせになるまで選び直す）。</summary>
        protected IReadOnlyDictionary<string, int> DrawValues(Func<IReadOnlyDictionary<string, int>> make, Func<object, bool> ok = null) =>
            Draw(make, v => IsValid(v) && (ok == null || ok(ResultOf(v))));

        protected static int Pick(SeededRandom rng, params int[] of) => of[rng.Next(0, of.Length)];
        protected static int NonZero(SeededRandom rng, int max) => (rng.Next(0, 2) == 0 ? -1 : 1) * rng.Next(1, max + 1);

        private IReadOnlyList<string> Hints(string kind) => Enumerable.Range(1, HintCount).Select(i => Text("exercise." + kind + ".hint" + i)).ToList();

        private Func<bool, GradeResult> Grade(string answer, IEnumerable<string> details)
        {
            var d = details.ToList();
            return ok => new GradeResult(ok, (ok ? "正解：" : "不正解：正しくは ") + answer, d);
        }

        private const string ChooseOne = "1つ選んでから答え合わせをする。";

        /// <summary>値を選ぶ問題。wrong は「よくある間違いの名前と、その値」。文字が正解と同じになった間違いは出さない。</summary>
        protected IExercise ValueQuestion(string kind, int seed, SeededRandom rng, string prompt, LabExerciseData data, double correct, Func<double, string> format,
            IEnumerable<(string id, double value)> wrong, IEnumerable<string> details)
        {
            var c = new List<(string, double, string)> { ("correct", correct, null) };
            c.AddRange(wrong.Select(w => (w.id, w.value, Text("exercise." + kind + ".mistake." + w.id))));
            var (choices, mistakes) = ValueChoices.Build(c, format, rng);
            if (choices.Count < 3)
            {
                // 間違いの値が正解と重なって選択肢が足りないときは、2 倍・半分を足す
                c.Add(("double", correct == 0 ? 1 : correct * 2, "選んだ値は、正しい値の2倍。式の係数を確かめる。"));
                c.Add(("half", correct == 0 ? -1 : correct / 2, "選んだ値は、正しい値の半分。式の係数を確かめる。"));
                (choices, mistakes) = ValueChoices.Build(c, format, rng);
            }
            return new SingleChoice(ChooseOne, kind, seed, prompt, choices, "correct", data, Grade(format(correct), details), mistakes, Hints(kind));
        }

        /// <summary>決まった選択肢（texts「choice.名前」）から選ぶ問題。</summary>
        protected IExercise ChoiceQuestion(string kind, int seed, string prompt, LabExerciseData data, IEnumerable<string> choiceIds, string correct, IEnumerable<string> details,
            IReadOnlyDictionary<string, string> mistakes = null) =>
            new SingleChoice(ChooseOne, kind, seed, prompt, choiceIds.Select(x => new ExerciseChoice(x, Text("choice." + x))).ToList(), correct, data,
                Grade(Text("choice." + correct), details), mistakes?.ToDictionary(m => m.Key, m => Text("exercise." + kind + ".mistake." + m.Value)), Hints(kind));

        /// <summary>
        /// 文字の選択肢（式や文など、出題ごとに作るもの）から選ぶ問題。wrong は「間違いの名前と、その文字」。正解や前の間違いと同じ文字は出さない。
        /// </summary>
        protected IExercise TextQuestion(string kind, int seed, SeededRandom rng, string prompt, LabExerciseData data, string correct,
            IEnumerable<(string id, string text)> wrong, IEnumerable<string> details)
        {
            var c = new List<ExerciseChoice> { new ExerciseChoice("correct", correct) };
            foreach (var (id, text) in wrong) if (c.All(x => x.Label != text && x.Id != id)) c.Add(new ExerciseChoice(id, text));
            var arr = c.ToArray();
            rng.Shuffle(arr);
            return new SingleChoice(ChooseOne, kind, seed, prompt, arr, "correct", data, Grade(correct, details),
                arr.Where(x => x.Id != "correct").ToDictionary(x => x.Id, x => Text("exercise." + kind + ".mistake." + x.Id.Split('~')[0])), Hints(kind));
        }

        /// <summary>何倍になるかを選ぶ問題（倍率は選択肢のどれかになること）。</summary>
        protected IExercise RatioQuestion(string kind, int seed, string prompt, LabExerciseData data, double ratio, IEnumerable<string> details)
        {
            var correct = RatioId(ratio) ?? throw new InvalidOperationException("倍率 " + ratio + " は選択肢に無い。");
            return new SingleChoice(ChooseOne, kind, seed, prompt, Ratios.Select(x => new ExerciseChoice(x.id, x.label)).ToList(), correct, data,
                Grade(Ratios.First(x => x.id == correct).label, details), null, Hints(kind));
        }

        protected static string RatioId(double ratio) => Ratios.Where(x => System.Math.Abs(ratio / x.ratio - 1) < 1e-9).Select(x => x.id).FirstOrDefault();
    }
}
