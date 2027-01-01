using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Learning.Core;
using ILW.Models.Math.Sets;

namespace ILW.Lessons.Math.Sets
{
    /// <summary>
    /// 「集合と二項関係」の文章を、教材データ（texts）のテンプレートと Model Engine の計算結果から組み立てる。
    /// 文の中の対・要素はすべて計算結果（反例・閉包・同値類…）から取り、ここで判定し直さない。
    /// </summary>
    public sealed class RelationTexts
    {
        private readonly LessonDefinition definition;

        public RelationTexts(LessonDefinition definition)
        {
            this.definition = definition ?? throw new ArgumentNullException(nameof(definition));
        }

        public static readonly ClosureKindText[] ClosureKinds =
        {
            ClosureKindText.Reflexive, ClosureKindText.Symmetric, ClosureKindText.Transitive, ClosureKindText.Equivalence,
        };

        /// <summary>この教材のコードが使う文章の一覧（読み込み時に教材データと照らし合わせる）。</summary>
        public static IEnumerable<TextRequirement> Requirements()
        {
            foreach (RelationProperty p in Enum.GetValues(typeof(RelationProperty)))
            {
                yield return new TextRequirement("name." + p);
                yield return new TextRequirement("property." + p + ".holds");
            }
            yield return new TextRequirement("property.Reflexive.fails", "missing");
            yield return new TextRequirement("property.Irreflexive.fails", "present");
            yield return new TextRequirement("property.Symmetric.fails", "present", "missing");
            yield return new TextRequirement("property.Antisymmetric.fails", "first", "second", "a", "b");
            yield return new TextRequirement("property.Asymmetric.fails.loop", "present");
            yield return new TextRequirement("property.Asymmetric.fails.pair", "first", "second");
            yield return new TextRequirement("property.Transitive.fails", "first", "second", "missing");

            yield return new TextRequirement("relation.title");
            yield return new TextRequirement("relation.body", "pairs", "count", "total");
            yield return new TextRequirement("equivalence.title");
            yield return new TextRequirement("equivalence.yes", "count", "classes");
            yield return new TextRequirement("equivalence.no", "failed");
            yield return new TextRequirement("order.title");
            yield return new TextRequirement("order.yes", "minimal", "maximal", "least", "greatest");
            yield return new TextRequirement("order.no", "failed");
            yield return new TextRequirement("word.none");
            foreach (OrderFeature f in Enum.GetValues(typeof(OrderFeature)))
            {
                yield return new TextRequirement("subset." + f + ".name");
                yield return new TextRequirement("subset." + f + ".definition");
            }
            foreach (var f in CandidateFeatures) yield return new TextRequirement("subset." + f + ".several", "items");
            yield return new TextRequirement("subset.heading", "set");
            yield return new TextRequirement("subset.value", "name", "value");
            yield return new TextRequirement("subset.found", "name", "value");
            yield return new TextRequirement("subset.outside", "items");
            yield return new TextRequirement("subset.absent", "name", "reason");
            yield return new TextRequirement("subset.reason.empty");
            yield return new TextRequirement("subset.reason.no-upper");
            yield return new TextRequirement("subset.reason.no-lower");
            yield return new TextRequirement("subset.vacuous");
            foreach (var k in ClosureKinds)
            {
                yield return new TextRequirement("closure." + k + ".name");
                yield return new TextRequirement("closure." + k + ".property");
            }
            yield return new TextRequirement("closure.added", "closure", "added", "count");
            yield return new TextRequirement("closure.none", "closure", "property");
            yield return new TextRequirement("warshall.title", "step", "via");
            yield return new TextRequirement("warshall.none");
            yield return new TextRequirement("warshall.added", "items");
            yield return new TextRequirement("warshall.item", "pair", "left", "right");

            foreach (var r in RelationExercises.Requirements()) yield return r;
        }

        public string T(string key) => definition.Text(key);
        public string Fill(string key, params string[] nameValues) => TextTemplate.Fill(definition.Text(key), nameValues);

        public string PropertyName(RelationProperty p) => T("name." + p);

        /// <summary>性質の判定理由（成り立つ／成り立たない＋反例）。</summary>
        public string Property(PropertyCheck check, Universe u)
        {
            var p = check.Property;
            if (check.Holds) return T("property." + p + ".holds");
            var ce = check.Counterexample;
            switch (p)
            {
                case RelationProperty.Reflexive:
                    return Fill("property.Reflexive.fails", "missing", Pairs(ce.Missing, u));
                case RelationProperty.Irreflexive:
                    return Fill("property.Irreflexive.fails", "present", Pairs(ce.Present, u));
                case RelationProperty.Symmetric:
                    return Fill("property.Symmetric.fails", "present", Pairs(ce.Present, u), "missing", Pairs(ce.Missing, u));
                case RelationProperty.Antisymmetric:
                    return Fill("property.Antisymmetric.fails",
                        "first", ce.Present[0].ToString(u), "second", ce.Present[1].ToString(u),
                        "a", u.LabelOf(ce.Present[0].First), "b", u.LabelOf(ce.Present[0].Second));
                case RelationProperty.Asymmetric:
                    return ce.Present.Count == 1
                        ? Fill("property.Asymmetric.fails.loop", "present", ce.Present[0].ToString(u))
                        : Fill("property.Asymmetric.fails.pair", "first", ce.Present[0].ToString(u), "second", ce.Present[1].ToString(u));
                case RelationProperty.Transitive:
                    return Fill("property.Transitive.fails",
                        "first", ce.Present[0].ToString(u), "second", ce.Present[1].ToString(u), "missing", Pairs(ce.Missing, u));
                default:
                    throw new ArgumentOutOfRangeException(nameof(check), p, "知らない性質。");
            }
        }

        /// <summary>現在の関係の解説一式。</summary>
        public IReadOnlyList<Explanation> Explain(BinaryRelationResult r)
        {
            var u = r.Set;
            var list = new List<Explanation>
            {
                new Explanation("relation", T("relation.title"),
                    Fill("relation.body", "pairs", PairSet(r.Relation.Pairs, u), "count", r.Relation.Count.ToString(), "total", (u.Size * u.Size).ToString())),
            };
            foreach (var check in r.Properties)
                list.Add(new Explanation("property." + check.Property, PropertyName(check.Property), Property(check, u)));

            var eq = r.Equivalence;
            list.Add(new Explanation("equivalence", T("equivalence.title"), eq.IsEquivalence
                ? Fill("equivalence.yes", "count", eq.Classes.Count.ToString(),
                    "classes", string.Join("、", eq.Classes.Select(c => "[" + u.LabelOf(c.Elements[0]) + "] = " + ElementSet(c.Elements, u))))
                : Fill("equivalence.no", "failed", FailedNames(eq.FailedProperties))));

            var po = r.PartialOrder;
            list.Add(new Explanation("partial-order", T("order.title"), po.IsPartialOrder
                ? Fill("order.yes", "minimal", ElementSet(po.Minimal.Elements, u), "maximal", ElementSet(po.Maximal.Elements, u),
                    "least", po.Least.HasValue ? u.LabelOf(po.Least.Value) : T("word.none"),
                    "greatest", po.Greatest.HasValue ? u.LabelOf(po.Greatest.Value) : T("word.none"))
                : Fill("order.no", "failed", FailedNames(po.FailedProperties))));

            foreach (var k in ClosureKinds)
            {
                var closure = ClosureOf(r, k);
                var added = closure.Pairs.Where(p => !r.Relation.Contains(p)).ToList();
                var name = T("closure." + k + ".name");
                list.Add(new Explanation("closure." + k, name, added.Count == 0
                    ? Fill("closure.none", "closure", name, "property", T("closure." + k + ".property"))
                    : Fill("closure.added", "closure", name, "added", PairSet(added, u), "count", added.Count.ToString())));
            }
            return list.AsReadOnly();
        }

        /// <summary>1 つに決まらないことがあるもの（候補を挙げて説明する）。</summary>
        private static readonly OrderFeature[] CandidateFeatures =
            { OrderFeature.Greatest, OrderFeature.Least, OrderFeature.Supremum, OrderFeature.Infimum };

        public string FeatureName(OrderFeature f) => T("subset." + f + ".name");

        /// <summary>
        /// 部分集合 S の説明。focus があれば、その定義・答え・根拠（無いときはその理由）、無ければ 8 つの答えの一覧。
        /// 半順序でなければ、足りない性質を書く。
        /// </summary>
        public string Subset(SubsetOrderResult s, OrderFeature? focus)
        {
            if (!s.IsDefined) return Fill("order.no", "failed", FailedNames(s.Order.FailedProperties));
            var u = s.Subset.Universe;
            var lines = new List<string> { Fill("subset.heading", "set", s.Subset.ToString()) };
            if (!focus.HasValue)
            {
                foreach (OrderFeature f in Enum.GetValues(typeof(OrderFeature)))
                    lines.Add(Fill("subset.value", "name", FeatureName(f), "value", FeatureValue(s, f)));
            }
            else
            {
                var f = focus.Value;
                lines.Add(T("subset." + f + ".definition"));
                var why = s.WhyAbsent(f);
                if (why == OrderAbsence.None)
                {
                    lines.Add(Fill("subset.found", "name", FeatureName(f), "value", FeatureValue(s, f)));
                    var outside = s.Of(f).Where(e => !s.Subset.Contains(e)).ToList();
                    if (outside.Count > 0) lines.Add(Fill("subset.outside", "items", ElementSet(outside, u)));
                }
                else lines.Add(Fill("subset.absent", "name", FeatureName(f), "reason", AbsenceReason(s, f, why)));
            }
            var bound = !focus.HasValue || focus == OrderFeature.UpperBounds || focus == OrderFeature.LowerBounds ||
                        focus == OrderFeature.Supremum || focus == OrderFeature.Infimum;
            if (s.Subset.IsEmpty && bound) lines.Add(T("subset.vacuous"));
            return string.Join("\n", lines);
        }

        private string FeatureValue(SubsetOrderResult s, OrderFeature f)
        {
            var found = s.Of(f);
            if (found.Count == 0) return T("word.none");
            var u = s.Subset.Universe;
            return f == OrderFeature.Maximal || f == OrderFeature.Minimal || f == OrderFeature.UpperBounds || f == OrderFeature.LowerBounds
                ? ElementSet(found, u) : u.LabelOf(found[0]);
        }

        private string AbsenceReason(SubsetOrderResult s, OrderFeature f, OrderAbsence why)
        {
            switch (why)
            {
                case OrderAbsence.EmptySubset: return T("subset.reason.empty");
                case OrderAbsence.SeveralCandidates: return Fill("subset." + f + ".several", "items", ElementSet(s.Candidates(f), s.Subset.Universe));
                default: return T(f == OrderFeature.UpperBounds || f == OrderFeature.Supremum ? "subset.reason.no-upper" : "subset.reason.no-lower");
            }
        }

        /// <summary>推移閉包（Warshall 法）の各ステップの文。</summary>
        public IEnumerable<CalculationStep> WarshallSteps(BinaryRelationResult r)
        {
            var u = r.Set;
            foreach (var s in r.TransitiveSteps)
            {
                var title = Fill("warshall.title", "step", (s.Via + 1).ToString(), "via", u.LabelOf(s.Via));
                var detail = s.Added.Count == 0
                    ? T("warshall.none")
                    : Fill("warshall.added", "items", string.Join("、", s.Added.Select(p => Fill("warshall.item",
                        "pair", p.ToString(u),
                        "left", new OrderedPair(p.First, s.Via).ToString(u),
                        "right", new OrderedPair(s.Via, p.Second).ToString(u)))));
                yield return new CalculationStep(title, detail);
            }
        }

        public static BinaryRelation ClosureOf(BinaryRelationResult r, ClosureKindText kind)
        {
            switch (kind)
            {
                case ClosureKindText.Reflexive: return r.ReflexiveClosure;
                case ClosureKindText.Symmetric: return r.SymmetricClosure;
                case ClosureKindText.Transitive: return r.TransitiveClosure;
                default: return r.EquivalenceClosure;
            }
        }

        public string FailedNames(IEnumerable<PropertyCheck> failed) => string.Join("・", failed.Select(f => PropertyName(f.Property)));

        public static string Pairs(IEnumerable<OrderedPair> pairs, Universe u) => string.Join("、", pairs.Select(p => p.ToString(u)));
        public static string PairSet(IEnumerable<OrderedPair> pairs, Universe u) => "{" + string.Join(", ", pairs.Select(p => p.ToString(u))) + "}";
        public static string ElementSet(IEnumerable<int> elements, Universe u) => "{" + string.Join(", ", elements.Select(u.LabelOf)) + "}";
    }

    /// <summary>閉包の種類（解説のキーに使う名前）。</summary>
    public enum ClosureKindText { Reflexive, Symmetric, Transitive, Equivalence }
}
