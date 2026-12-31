using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using ILW.Learning.Core.Guided;

namespace ILW.Learning.Core
{
    /// <summary>
    /// 教材データ（JSON から読む文章類）。計算のやり方は含まない。
    /// 名前・学習目標・用語・数式とその意味・解説・パラメータの表示名など。
    /// </summary>
    public sealed class LessonDefinition
    {
        public LessonDefinition(
            LessonId id, string unit, string title, string summary,
            IEnumerable<string> goals, IEnumerable<LessonTerm> terms, IEnumerable<LessonFormula> formulas,
            IEnumerable<LessonSection> sections, IEnumerable<ParameterText> parameters,
            IDictionary<string, string> texts = null, LessonAbout about = null, GuidedLessonDefinition guidedLearning = null)
        {
            About = about;
            GuidedLearning = guidedLearning;
            Id = id;
            Unit = unit ?? throw new ArgumentNullException(nameof(unit));
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Summary = summary ?? throw new ArgumentNullException(nameof(summary));
            Goals = (goals ?? throw new ArgumentNullException(nameof(goals))).ToList().AsReadOnly();
            Terms = (terms ?? throw new ArgumentNullException(nameof(terms))).ToList().AsReadOnly();
            Formulas = (formulas ?? throw new ArgumentNullException(nameof(formulas))).ToList().AsReadOnly();
            Sections = (sections ?? throw new ArgumentNullException(nameof(sections))).ToList().AsReadOnly();
            var dict = new Dictionary<string, ParameterText>(StringComparer.Ordinal);
            foreach (var p in parameters ?? throw new ArgumentNullException(nameof(parameters))) dict.Add(p.ParameterId, p);
            Parameters = dict;
            var textCopy = new Dictionary<string, string>(texts ?? new Dictionary<string, string>(), StringComparer.Ordinal);
            Texts = guidedLearning == null ? textCopy : new GuidedTextDictionary(textCopy, guidedLearning);
        }

        public LessonId Id { get; }
        public Subject Subject => Id.Subject;
        /// <summary>更新日・出典など（古い教材データには無い：null）。</summary>
        public LessonAbout About { get; }
        /// <summary>ガイド無しの既存教材では null。</summary>
        public GuidedLessonDefinition GuidedLearning { get; }
        /// <summary>単元の表示名（例：Sets）。</summary>
        public string Unit { get; }
        public string Title { get; }
        public string Summary { get; }
        /// <summary>学習目標。</summary>
        public IReadOnlyList<string> Goals { get; }
        /// <summary>用語と定義。</summary>
        public IReadOnlyList<LessonTerm> Terms { get; }
        /// <summary>数式と、それが何を意味するか。</summary>
        public IReadOnlyList<LessonFormula> Formulas { get; }
        /// <summary>解説の節。</summary>
        public IReadOnlyList<LessonSection> Sections { get; }
        /// <summary>パラメータの表示名・説明（キーはパラメータID）。</summary>
        public IReadOnlyDictionary<string, ParameterText> Parameters { get; }
        /// <summary>
        /// 教材のコードが組み立てる文（解説・練習問題の文面）のテンプレート。キーはコード側が決め、
        /// 読み込み時に <see cref="TextRequirement.Check"/> で欠けと打ち間違いを調べる。
        /// </summary>
        public IReadOnlyDictionary<string, string> Texts { get; }

        /// <summary>文章テンプレートを取り出す。無ければ KeyNotFoundException（読み込み時に調べてあるので通常は起きない）。</summary>
        public string Text(string key)
        {
            if (Texts.TryGetValue(key, out var t)) return t;
            throw new KeyNotFoundException("教材データ \"" + Id + "\" に文章 \"" + key + "\" が無い。");
        }

        /// <summary>
        /// コード側のパラメータ仕様と照らし合わせ、表示用の文章が欠けていないかを調べる。
        /// 問題の一覧を返す（無ければ空）。
        /// </summary>
        public IReadOnlyList<string> FindMissingTexts(IEnumerable<ParameterSpec> specs)
        {
            var problems = new List<string>();
            var specIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var spec in specs)
            {
                specIds.Add(spec.Id);
                if (!Parameters.TryGetValue(spec.Id, out var text))
                {
                    problems.Add("パラメータ \"" + spec.Id + "\" の表示名が教材データに無い。");
                    continue;
                }
                foreach (var c in spec.Choices)
                    if (!text.ChoiceLabels.ContainsKey(c))
                        problems.Add("パラメータ \"" + spec.Id + "\" の選択肢 \"" + c + "\" の表示名が教材データに無い。");
                foreach (var c in text.ChoiceLabels.Keys)
                    if (!spec.Choices.Contains(c))
                        problems.Add("教材データの選択肢 \"" + spec.Id + "." + c + "\" はコードに存在しない。");
            }
            foreach (var id in Parameters.Keys)
                if (!specIds.Contains(id))
                    problems.Add("教材データのパラメータ \"" + id + "\" はコードに存在しない。");
            return problems;
        }
    }

    // 従来の TextRequirement.Check に、ガイドで検証済みの追加文章キーだけを知らせる。
    // ガイドがない場合の辞書・検証ルールは変えない。旧教材の個別コードにも変更不要。
    internal sealed class GuidedTextDictionary : ReadOnlyDictionary<string, string>
    {
        private readonly HashSet<string> guideKeys = new HashSet<string>(StringComparer.Ordinal);

        internal GuidedTextDictionary(IDictionary<string, string> texts, GuidedLessonDefinition guide) : base(texts)
        {
            foreach (var phase in guide.Steps.SelectMany(s => s.Phases).Concat(guide.Recoveries.Values.Select(r => r.Phase)))
            {
                guideKeys.Add(phase.ExplanationKey);
                if (phase.DetailKey != null) guideKeys.Add(phase.DetailKey);
            }
        }

        internal bool UsedByGuide(string key) => guideKeys.Contains(key);
    }

    public sealed class LessonTerm
    {
        public LessonTerm(string term, string definition)
        {
            Term = term ?? throw new ArgumentNullException(nameof(term));
            Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        }

        public string Term { get; }
        public string Definition { get; }
    }

    public sealed class LessonFormula
    {
        public LessonFormula(string name, string expression, string meaning, string layout = null)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Expression = expression ?? throw new ArgumentNullException(nameof(expression));
            Meaning = meaning ?? throw new ArgumentNullException(nameof(meaning));
            Layout = layout;
        }

        public string Name { get; }
        /// <summary>数式（Unicode の記号で書く。例：∀a ∈ A, aRa）。</summary>
        public string Expression { get; }
        /// <summary>分数や行列の形で見せるための書き方（書き方は ILW.Formulas の MathParser）。無ければ null で、Expression をそのまま出す。</summary>
        public string Layout { get; }
        /// <summary>数式が何を言っているかの説明（指示書 §5「数式の意味を説明する」）。</summary>
        public string Meaning { get; }
    }

    public sealed class LessonSection
    {
        public LessonSection(string heading, string body)
        {
            Heading = heading ?? throw new ArgumentNullException(nameof(heading));
            Body = body ?? throw new ArgumentNullException(nameof(body));
        }

        public string Heading { get; }
        public string Body { get; }
    }

    public sealed class ParameterText
    {
        public ParameterText(string parameterId, string label, string help, IDictionary<string, string> choiceLabels)
        {
            ParameterId = parameterId ?? throw new ArgumentNullException(nameof(parameterId));
            Label = label ?? throw new ArgumentNullException(nameof(label));
            Help = help ?? "";
            ChoiceLabels = new Dictionary<string, string>(choiceLabels ?? new Dictionary<string, string>(), StringComparer.Ordinal);
        }

        public string ParameterId { get; }
        public string Label { get; }
        public string Help { get; }
        /// <summary>選択肢IDから表示名へ（Choice のみ）。</summary>
        public IReadOnlyDictionary<string, string> ChoiceLabels { get; }
    }
}
