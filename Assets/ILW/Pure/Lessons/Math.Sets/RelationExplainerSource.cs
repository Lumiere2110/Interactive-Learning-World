using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ILW.Explainer;
using ILW.Models.Math.Sets;

namespace ILW.Lessons.Math.Sets
{
    public enum RelationExplainerMode { Relation, Closure, Hasse }

    /// <summary>演出の対象：元と対（計算結果から決めたもの）。</summary>
    public sealed class RelationExplainerTarget
    {
        internal RelationExplainerTarget(IEnumerable<int> elements, IEnumerable<OrderedPair> pairs)
        {
            Elements = new HashSet<int>(elements);
            Pairs = new HashSet<OrderedPair>(pairs);
        }

        public ISet<int> Elements { get; }
        public ISet<OrderedPair> Pairs { get; }
    }

    /// <summary>解説の 1 場面に描くもの。</summary>
    public sealed class RelationExplainerModel
    {
        internal RelationExplainerModel(BinaryRelationResult result, RelationExplainerMode mode, RelationProperty? property, int? step,
            IReadOnlyDictionary<string, RelationExplainerTarget> targets)
        {
            Result = result;
            Mode = mode;
            Property = property;
            Step = step;
            Targets = targets;
        }

        public BinaryRelationResult Result { get; }
        public RelationExplainerMode Mode { get; }
        /// <summary>反例を見せる性質（無ければ null）。</summary>
        public RelationProperty? Property { get; }
        /// <summary>推移閉包の途中（0 始まり）。null なら閉包ができあがった所。</summary>
        public int? Step { get; }
        public IReadOnlyDictionary<string, RelationExplainerTarget> Targets { get; }
    }

    /// <summary>
    /// 「集合と二項関係」の解説に使う計算。教材と同じ <see cref="BinaryRelationResult"/> から、字幕の値と演出の対象を取り出す。
    /// state：size（1〜8）、preset（関係の例）か pairs（"1-2,2-3"。無ければ空の関係）、show（relation・closure・hasse）、
    ///        property（反例を見せる性質。relation のとき）、step（推移閉包の何番目か。closure のとき）。
    /// 値：n・count・pairs／反例がある property：present・missing／step：via・added・before・after／closure：closure・closure_count・added_count／hasse：cover・cover_count・minimal・maximal
    /// 対象：counterexample／via・added／minimal・maximal
    /// </summary>
    public sealed class RelationExplainerSource : IExplainerModelSource
    {
        private static readonly string[] Keys = { "size", "preset", "pairs", "show", "property", "step" };
        private static readonly IReadOnlyList<ExplainerEffectKind> HighlightOnly = new[] { ExplainerEffectKind.Highlight };
        private static readonly IReadOnlyList<ExplainerEffectKind> Both = new[] { ExplainerEffectKind.Highlight, ExplainerEffectKind.Reveal };

        public ExplainerFrame Evaluate(IReadOnlyDictionary<string, string> state)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            foreach (var k in state.Keys) if (!Keys.Contains(k)) throw new FormatException("state の知らない名前 \"" + k + "\"。");
            string Get(string key) => state.TryGetValue(key, out var v) ? v : null;

            var u = RelationPresets.NumberSet(Integer(Get("size") ?? throw new FormatException("state に size が無い。"), "size", 1, 8));
            if (Get("preset") != null && Get("pairs") != null) throw new FormatException("preset と pairs は、どちらか一方だけ書く。");
            BinaryRelation relation;
            if (Get("preset") is string preset)
            {
                if (preset == RelationPresets.Custom || !RelationPresets.AllChoices.Contains(preset)) throw new FormatException("関係の例 \"" + preset + "\" は無い。");
                relation = RelationPresets.Build(preset, u);
            }
            else
            {
                var pairs = new HashSet<OrderedPair>((Get("pairs") ?? "").Split(',').Where(x => x.Trim().Length > 0).Select(x => Pair(x, u.Size)));
                relation = BinaryRelation.FromPredicate(u, (a, b) => pairs.Contains(new OrderedPair(a, b)));
            }
            var r = new BinaryRelationResult(relation);
            var mode = Mode(Get("show"));
            if (Get("property") != null && mode != RelationExplainerMode.Relation) throw new FormatException("property は show が relation のときだけ使える。");
            if (Get("step") != null && mode != RelationExplainerMode.Closure) throw new FormatException("step は show が closure のときだけ使える。");

            var values = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["n"] = Text(u.Size), ["count"] = Text(relation.Pairs.Count()), ["pairs"] = Show(relation.Pairs, u),
            };
            var targets = new Dictionary<string, RelationExplainerTarget>(StringComparer.Ordinal);
            var kinds = new Dictionary<string, IReadOnlyList<ExplainerEffectKind>>(StringComparer.Ordinal);
            RelationProperty? property = null;
            int? step = null;
            if (Get("property") is string name)
            {
                if (!Enum.TryParse(name, out RelationProperty p) || !Enum.IsDefined(typeof(RelationProperty), p) || p.ToString() != name)
                    throw new FormatException("性質 \"" + name + "\" は無い。");
                property = p;
                var ce = r.Properties.Single(x => x.Property == p).Counterexample;
                if (ce != null)
                {
                    values["present"] = Show(ce.Present, u);
                    values["missing"] = Show(ce.Missing, u);
                    var all = ce.Present.Concat(ce.Missing).ToList();
                    targets["counterexample"] = new RelationExplainerTarget(all.SelectMany(x => new[] { x.First, x.Second }), all);
                    kinds["counterexample"] = HighlightOnly;
                }
            }
            if (mode == RelationExplainerMode.Closure)
            {
                IEnumerable<OrderedPair> added;
                if (Get("step") is string number)
                {
                    step = Integer(number, "step", 1, r.TransitiveSteps.Count) - 1;
                    var s = r.TransitiveSteps[step.Value];
                    added = s.Added;
                    values["via"] = u.LabelOf(s.Via);
                    values["added"] = Show(s.Added, u);
                    values["before"] = Text(s.Before.Pairs.Count());
                    values["after"] = Text(s.After.Pairs.Count());
                    targets["via"] = new RelationExplainerTarget(new[] { s.Via }, Enumerable.Empty<OrderedPair>());
                    kinds["via"] = HighlightOnly;
                }
                else
                {
                    added = r.TransitiveClosure.Pairs.Where(x => !relation.Contains(x)).ToList();
                    values["closure"] = Show(r.TransitiveClosure.Pairs, u);
                    values["closure_count"] = Text(r.TransitiveClosure.Pairs.Count());
                    values["added_count"] = Text(added.Count());
                }
                if (added.Any())
                {
                    targets["added"] = new RelationExplainerTarget(Enumerable.Empty<int>(), added);
                    kinds["added"] = Both;
                }
            }
            if (mode == RelationExplainerMode.Hasse)
            {
                var order = r.PartialOrder;
                if (!order.IsPartialOrder) throw new FormatException("半順序ではないので、ハッセ図は描けない。");
                values["cover"] = Show(order.CoverRelation.Pairs, u);
                values["cover_count"] = Text(order.CoverRelation.Pairs.Count());
                values["minimal"] = string.Join(", ", order.Minimal.Elements.Select(u.LabelOf));
                values["maximal"] = string.Join(", ", order.Maximal.Elements.Select(u.LabelOf));
                targets["minimal"] = new RelationExplainerTarget(order.Minimal.Elements, Enumerable.Empty<OrderedPair>());
                targets["maximal"] = new RelationExplainerTarget(order.Maximal.Elements, Enumerable.Empty<OrderedPair>());
                kinds["minimal"] = kinds["maximal"] = HighlightOnly;
            }
            return new ExplainerFrame(new RelationExplainerModel(r, mode, property, step, targets), values, kinds);
        }

        private static RelationExplainerMode Mode(string show)
        {
            switch (show)
            {
                case null: case "relation": return RelationExplainerMode.Relation;
                case "closure": return RelationExplainerMode.Closure;
                case "hasse": return RelationExplainerMode.Hasse;
                default: throw new FormatException("show \"" + show + "\" は無い（relation・closure・hasse）。");
            }
        }

        private static OrderedPair Pair(string text, int n)
        {
            var parts = text.Split('-');
            if (parts.Length != 2) throw new FormatException("対 \"" + text + "\" は 1-2 のように書く。");
            return new OrderedPair(Integer(parts[0], "対の元", 1, n) - 1, Integer(parts[1], "対の元", 1, n) - 1);
        }

        private static int Integer(string text, string name, int min, int max)
        {
            if (int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var v) && v >= min && v <= max) return v;
            throw new FormatException(name + " \"" + text + "\" は " + min + "〜" + max + " の整数であること。");
        }

        private static string Text(int v) => v.ToString(CultureInfo.InvariantCulture);

        private static string Show(IEnumerable<OrderedPair> pairs, Universe u)
        {
            var list = pairs.Select(p => "(" + u.LabelOf(p.First) + ", " + u.LabelOf(p.Second) + ")").ToList();
            return list.Count == 0 ? "無し" : string.Join(" ", list);
        }
    }
}
