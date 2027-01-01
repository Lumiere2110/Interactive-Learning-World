using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Models.Math.Sets;

namespace ILW.Lessons.Math.Sets
{
    /// <summary>推移律やWarshall法における 2 ホップ経路 (a → b → c) と短絡辺 (a → c) の可視化モデル。</summary>
    public sealed class RelationTwoHopPath
    {
        public RelationTwoHopPath(int start, int via, int end, bool shortcutPresent, bool addedNow)
        {
            Start = start;
            Via = via;
            End = end;
            ShortcutPresent = shortcutPresent;
            AddedNow = addedNow;
        }
        public int Start { get; }
        public int Via { get; }
        public int End { get; }
        public bool ShortcutPresent { get; }
        public bool AddedNow { get; }
        public OrderedPair FirstHop => new OrderedPair(Start, Via);
        public OrderedPair SecondHop => new OrderedPair(Via, End);
        public OrderedPair Shortcut => new OrderedPair(Start, End);

        public string Format(Universe u)
        {
            string a = u.LabelOf(Start), b = u.LabelOf(Via), c = u.LabelOf(End);
            string head = a + " → " + b + " → " + c;
            if (AddedNow) return head + " により (" + a + "," + c + ") を追加";
            return ShortcutPresent
                ? head + " に対し (" + a + "," + c + ") あり"
                : head + " があるのに (" + a + "," + c + ") が不足";
        }
    }

    /// <summary>四性質の成立・不成立を視覚アニメーションで段階表示するための理由フレーム。</summary>
    public sealed class RelationPropertyFrame
    {
        public RelationPropertyFrame(RelationProperty property, bool holds, string headline, string detail,
            IReadOnlyList<OrderedPair> highlightPresent, IReadOnlyList<OrderedPair> highlightMissing,
            RelationTwoHopPath twoHop = null)
        {
            Property = property;
            Holds = holds;
            Headline = headline;
            Detail = detail;
            HighlightPresent = highlightPresent;
            HighlightMissing = highlightMissing;
            TwoHop = twoHop;
        }
        public RelationProperty Property { get; }
        public bool Holds { get; }
        public string Headline { get; }
        public string Detail { get; }
        public IReadOnlyList<OrderedPair> HighlightPresent { get; }
        public IReadOnlyList<OrderedPair> HighlightMissing { get; }
        public RelationTwoHopPath TwoHop { get; }
    }

    /// <summary>同値類の形成過程（3条件確認 → 島ごとの分割）を可視化するための段階モデル。</summary>
    public sealed class EquivalenceFormationSummary
    {
        public EquivalenceFormationSummary(bool reflexive, bool symmetric, bool transitive, bool isEquivalence,
            IReadOnlyList<IReadOnlyList<int>> classes, string summary)
        {
            Reflexive = reflexive;
            Symmetric = symmetric;
            Transitive = transitive;
            IsEquivalence = isEquivalence;
            Classes = classes;
            Summary = summary;
        }
        public bool Reflexive { get; }
        public bool Symmetric { get; }
        public bool Transitive { get; }
        public bool IsEquivalence { get; }
        public IReadOnlyList<IReadOnlyList<int>> Classes { get; }
        public string Summary { get; }
    }

    /// <summary>
    /// 既存の BinaryRelationResult を正本として、四性質の理由フレーム・2ホップ経路・Warshall経路・同値類形成過程・
    /// 候補対リストを組み立てる Pure 視覚モデル。判定や閉包は再計算しない。
    /// </summary>
    public static class GuidedRelationVisuals
    {
        public static string PairText(Universe u, OrderedPair p) =>
            "(" + u.LabelOf(p.First) + "," + u.LabelOf(p.Second) + ")";

        public static string PropertyName(RelationProperty p)
        {
            switch (p)
            {
                case RelationProperty.Reflexive: return "反射律";
                case RelationProperty.Symmetric: return "対称律";
                case RelationProperty.Antisymmetric: return "反対称律";
                default: return "推移律";
            }
        }

        public static string PropertyFormula(RelationProperty p)
        {
            switch (p)
            {
                case RelationProperty.Reflexive: return "∀a∈A: (a,a)∈R";
                case RelationProperty.Symmetric: return "(a,b)∈R ⇒ (b,a)∈R";
                case RelationProperty.Antisymmetric: return "(a,b),(b,a)∈R ⇒ a=b";
                default: return "(a,b),(b,c)∈R ⇒ (a,c)∈R";
            }
        }

        /// <summary>指定された性質について、成立・不成立の理由フレームを既存の PropertyCheck から生成する。</summary>
        public static RelationPropertyFrame BuildPropertyFrame(BinaryRelationResult result, RelationProperty property)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            var check = GuidedRelationAssessment.Property(result, property);
            var u = result.Set;
            var r = result.Relation;

            if (!check.Holds)
            {
                var ce = check.Counterexample;
                var present = ce.Present;
                var missing = ce.Missing;
                RelationTwoHopPath twoHop = null;
                string detail;
                switch (property)
                {
                    case RelationProperty.Reflexive:
                        detail = "対角の " + PairText(u, missing[0]) + "（自己ループ）が欠けているため不成立";
                        break;
                    case RelationProperty.Symmetric:
                        detail = PairText(u, present[0]) + " はあるのに逆向きの " + PairText(u, missing[0]) + " が無いため不成立";
                        break;
                    case RelationProperty.Antisymmetric:
                        detail = "異なる頂点どうしに双方向 " + PairText(u, present[0]) + " と " + PairText(u, present[1]) + " があるため不成立";
                        break;
                    default:
                        twoHop = ExtractTransitiveCounterexample(present, missing);
                        detail = twoHop != null ? twoHop.Format(u) + " → 不成立" : "2ホップ先への直接辺が不足しているため不成立";
                        break;
                }
                return new RelationPropertyFrame(property, false, PropertyName(property) + "：不成立", detail,
                    present, missing, twoHop);
            }

            // 成立時の確認対象（ウィットネス）を既存の Relation から抽出
            var witnesses = new List<OrderedPair>();
            RelationTwoHopPath satisfiedTwoHop = null;
            string okDetail;
            switch (property)
            {
                case RelationProperty.Reflexive:
                    for (int i = 0; i < r.Size; i++) witnesses.Add(new OrderedPair(i, i));
                    okDetail = "全要素 " + r.Size + " 個の対角セル（自己ループ）がすべて 1 のため成立";
                    break;
                case RelationProperty.Symmetric:
                    witnesses.AddRange(r.Pairs);
                    okDetail = r.Pairs.Count == 0
                        ? "対が 0 個のため反例がなく成立"
                        : "すべての矢印に逆向きの矢印（行列の対角対称）が揃っているため成立";
                    break;
                case RelationProperty.Antisymmetric:
                    witnesses.AddRange(r.Pairs);
                    okDetail = "異なる 2 頂点間に双方向の矢印が無いため成立（自己ループは違反ではない）";
                    break;
                default:
                    satisfiedTwoHop = FindFirstTwoHop(r, requireMissing: false);
                    if (satisfiedTwoHop != null)
                    {
                        witnesses.Add(satisfiedTwoHop.FirstHop);
                        witnesses.Add(satisfiedTwoHop.SecondHop);
                        witnesses.Add(satisfiedTwoHop.Shortcut);
                        okDetail = "2ホップ経路（例：" + satisfiedTwoHop.Format(u) + "）にすべて直接辺があり成立";
                    }
                    else
                    {
                        witnesses.AddRange(r.Pairs);
                        okDetail = "不足する 2 ホップ経路が 1 組も無いため成立";
                    }
                    break;
            }
            return new RelationPropertyFrame(property, true, PropertyName(property) + "：成立", okDetail,
                witnesses, Array.Empty<OrderedPair>(), satisfiedTwoHop);
        }

        /// <summary>推移律の不成立反例、または成立時の2ホップ実例を返す。</summary>
        public static RelationTwoHopPath ExtractTransitiveTwoHop(BinaryRelationResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            var check = GuidedRelationAssessment.Property(result, RelationProperty.Transitive);
            if (!check.Holds)
                return ExtractTransitiveCounterexample(check.Counterexample.Present, check.Counterexample.Missing);
            return FindFirstTwoHop(result.Relation, requireMissing: false);
        }

        /// <summary>Warshall ステップ k における 2 ホップ経路 (i → k → j ⇒ (i,j) 追加) をすべて返す。</summary>
        public static IReadOnlyList<RelationTwoHopPath> ExtractWarshallPaths(BinaryRelationResult result, int stepIndex)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (stepIndex < 0 || stepIndex >= result.TransitiveSteps.Count) return Array.Empty<RelationTwoHopPath>();
            var step = result.TransitiveSteps[stepIndex];
            var list = new List<RelationTwoHopPath>(step.Added.Count);
            foreach (var added in step.Added)
                list.Add(new RelationTwoHopPath(added.First, step.Via, added.Second, shortcutPresent: true, addedNow: true));
            return list;
        }

        /// <summary>同値類の形成過程（3性質チェックと分割結果）を既存の EquivalenceResult から組み立てる。</summary>
        public static EquivalenceFormationSummary BuildEquivalenceFormation(BinaryRelationResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            bool refOk = GuidedRelationAssessment.Property(result, RelationProperty.Reflexive).Holds;
            bool symOk = GuidedRelationAssessment.Property(result, RelationProperty.Symmetric).Holds;
            bool traOk = GuidedRelationAssessment.Property(result, RelationProperty.Transitive).Holds;
            var eq = result.Equivalence;
            if (!eq.IsEquivalence)
            {
                var failed = string.Join("・", eq.FailedProperties.Select(p => PropertyName(p.Property)));
                return new EquivalenceFormationSummary(refOk, symOk, traOk, false, Array.Empty<IReadOnlyList<int>>(),
                    failed + " が不成立のため同値関係ではなく、同値類に分割できません。");
            }
            var classes = eq.Classes.Select(c => (IReadOnlyList<int>)c.Elements.ToList()).ToList();
            var desc = string.Join(" / ", classes.Select((cls, i) =>
                "類" + (i + 1) + " {" + string.Join(", ", cls.Select(x => result.Set.LabelOf(x))) + "}"));
            return new EquivalenceFormationSummary(refOk, symOk, traOk, true, classes,
                "3性質すべて成立 → " + classes.Count + " 個の島に分割：" + desc);
        }

        /// <summary>推移閉包の追加対問題で、まだ関係に含まれていない候補対 (a,b) を列挙する。</summary>
        public static IReadOnlyList<OrderedPair> CandidatePairsNotInRelation(BinaryRelation relation)
        {
            if (relation == null) throw new ArgumentNullException(nameof(relation));
            var list = new List<OrderedPair>();
            for (int a = 0; a < relation.Size; a++)
                for (int b = 0; b < relation.Size; b++)
                    if (!relation.Contains(a, b)) list.Add(new OrderedPair(a, b));
            return list;
        }

        /// <summary>グループ割り当て配列（各要素の 0..k-1 グループ番号）から FiniteSet の分割を構築する。</summary>
        public static IReadOnlyList<FiniteSet> BuildPartitionFromAssignments(Universe u, IReadOnlyList<int> groupIds)
        {
            if (u == null) throw new ArgumentNullException(nameof(u));
            if (groupIds == null || groupIds.Count != u.Size) return null;
            var buckets = new SortedDictionary<int, List<string>>();
            for (int i = 0; i < u.Size; i++)
            {
                int g = groupIds[i];
                if (g < 0) return null;
                if (!buckets.TryGetValue(g, out var list)) buckets[g] = list = new List<string>();
                list.Add(u.LabelOf(i));
            }
            return buckets.Values.Select(labels => FiniteSet.OfLabels(u, labels.ToArray())).ToList();
        }

        private static RelationTwoHopPath ExtractTransitiveCounterexample(
            IReadOnlyList<OrderedPair> present, IReadOnlyList<OrderedPair> missing)
        {
            if (present.Count >= 2 && missing.Count >= 1)
            {
                var p1 = present[0];
                var p2 = present[1];
                var m = missing[0];
                if (p1.Second == p2.First && p1.First == m.First && p2.Second == m.Second)
                    return new RelationTwoHopPath(p1.First, p1.Second, p2.Second, shortcutPresent: false, addedNow: false);
                if (p2.Second == p1.First && p2.First == m.First && p1.Second == m.Second)
                    return new RelationTwoHopPath(p2.First, p2.Second, p1.Second, shortcutPresent: false, addedNow: false);
            }
            return null;
        }

        private static RelationTwoHopPath FindFirstTwoHop(BinaryRelation r, bool requireMissing)
        {
            // 非自明な経路 (a != b, b != c) を優先して初学者に分かりやすい例を選ぶ
            for (int pass = 0; pass < 2; pass++)
            {
                bool nonTrivialOnly = pass == 0;
                foreach (var p1 in r.Pairs)
                {
                    if (nonTrivialOnly && p1.First == p1.Second) continue;
                    foreach (var p2 in r.Pairs)
                    {
                        if (p1.Second != p2.First) continue;
                        if (nonTrivialOnly && (p2.First == p2.Second || p1.First == p2.Second)) continue;
                        bool hasShortcut = r.Contains(p1.First, p2.Second);
                        if (requireMissing && hasShortcut) continue;
                        return new RelationTwoHopPath(p1.First, p1.Second, p2.Second, hasShortcut, addedNow: false);
                    }
                }
            }
            return null;
        }
    }
}
