using System;
using System.Collections.Generic;

namespace ILW.Models.Math.Sets
{
    /// <summary>二項関係の性質。定義は各値のコメントのとおり（A は関係が定義された集合）。</summary>
    public enum RelationProperty
    {
        /// <summary>反射律：すべての a ∈ A について aRa。</summary>
        Reflexive,
        /// <summary>非反射律：すべての a ∈ A について aRa でない。</summary>
        Irreflexive,
        /// <summary>対称律：aRb ならば bRa。</summary>
        Symmetric,
        /// <summary>反対称律：aRb かつ bRa ならば a = b。</summary>
        Antisymmetric,
        /// <summary>非対称律：aRb ならば bRa でない（a = b でも成り立たなければならない）。</summary>
        Asymmetric,
        /// <summary>推移律：aRb かつ bRc ならば aRc。</summary>
        Transitive,
    }

    /// <summary>
    /// 性質が成り立たないことを示す具体例。
    /// <see cref="Present"/>：R に入っている対（条件の前提を満たしてしまっている対）。
    /// <see cref="Missing"/>：性質が成り立つには R に必要なのに入っていない対。
    /// 例）推移律の反例 Present = [(1,2),(2,3)], Missing = [(1,3)]。
    /// 非反射律・反対称律・非対称律の反例は Missing が空（「入っていてはいけない対」が Present にある）。
    /// </summary>
    public sealed class Counterexample
    {
        internal Counterexample(IReadOnlyList<OrderedPair> present, IReadOnlyList<OrderedPair> missing)
        {
            Present = present;
            Missing = missing;
        }

        public IReadOnlyList<OrderedPair> Present { get; }
        public IReadOnlyList<OrderedPair> Missing { get; }
    }

    /// <summary>性質の判定結果。成り立たない場合は必ず反例を持つ。</summary>
    public sealed class PropertyCheck
    {
        internal PropertyCheck(RelationProperty property, Counterexample counterexample)
        {
            Property = property;
            Counterexample = counterexample;
        }

        public RelationProperty Property { get; }
        public bool Holds => Counterexample == null;
        /// <summary>成り立つときは null。</summary>
        public Counterexample Counterexample { get; }
    }

    /// <summary>
    /// 二項関係の性質の判定。
    /// 反例は辞書式順序で最初に見つかるものを返す（同じ関係なら常に同じ反例 — 解説や表示が揺れない）。
    /// 空集合上の関係ではすべての性質が成り立つ（「すべての a について…」の a が存在しないため：空虚な真）。
    /// </summary>
    public static class RelationProperties
    {
        private static readonly RelationProperty[] AllProperties =
            (RelationProperty[])Enum.GetValues(typeof(RelationProperty));

        public static IReadOnlyList<PropertyCheck> CheckAll(BinaryRelation relation)
        {
            if (relation == null) throw new ArgumentNullException(nameof(relation));
            var list = new List<PropertyCheck>(AllProperties.Length);
            foreach (var p in AllProperties) list.Add(Check(relation, p));
            return list;
        }

        public static PropertyCheck Check(BinaryRelation relation, RelationProperty property)
        {
            if (relation == null) throw new ArgumentNullException(nameof(relation));
            Counterexample ce;
            switch (property)
            {
                case RelationProperty.Reflexive: ce = Reflexive(relation); break;
                case RelationProperty.Irreflexive: ce = Irreflexive(relation); break;
                case RelationProperty.Symmetric: ce = Symmetric(relation); break;
                case RelationProperty.Antisymmetric: ce = Antisymmetric(relation); break;
                case RelationProperty.Asymmetric: ce = Asymmetric(relation); break;
                case RelationProperty.Transitive: ce = Transitive(relation); break;
                default: throw new ArgumentOutOfRangeException(nameof(property), property, "未知の性質。");
            }
            return new PropertyCheck(property, ce);
        }

        public static bool Holds(BinaryRelation relation, RelationProperty property) => Check(relation, property).Holds;

        private static Counterexample Reflexive(BinaryRelation r)
        {
            for (var a = 0; a < r.Size; a++)
                if (!Bits.Has(r.Row(a), a))
                    return Make(None, Pairs(new OrderedPair(a, a)));
            return null;
        }

        private static Counterexample Irreflexive(BinaryRelation r)
        {
            for (var a = 0; a < r.Size; a++)
                if (Bits.Has(r.Row(a), a))
                    return Make(Pairs(new OrderedPair(a, a)), None);
            return null;
        }

        private static Counterexample Symmetric(BinaryRelation r)
        {
            for (var a = 0; a < r.Size; a++)
                for (var b = 0; b < r.Size; b++)
                    if (Bits.Has(r.Row(a), b) && !Bits.Has(r.Row(b), a))
                        return Make(Pairs(new OrderedPair(a, b)), Pairs(new OrderedPair(b, a)));
            return null;
        }

        private static Counterexample Antisymmetric(BinaryRelation r)
        {
            for (var a = 0; a < r.Size; a++)
                for (var b = 0; b < r.Size; b++)
                    if (a != b && Bits.Has(r.Row(a), b) && Bits.Has(r.Row(b), a))
                        return Make(Pairs(new OrderedPair(a, b), new OrderedPair(b, a)), None);
            return null;
        }

        private static Counterexample Asymmetric(BinaryRelation r)
        {
            for (var a = 0; a < r.Size; a++)
                for (var b = 0; b < r.Size; b++)
                    if (Bits.Has(r.Row(a), b) && Bits.Has(r.Row(b), a))
                        return a == b
                            ? Make(Pairs(new OrderedPair(a, a)), None)
                            : Make(Pairs(new OrderedPair(a, b), new OrderedPair(b, a)), None);
            return null;
        }

        // aRb かつ bRc なのに aRc でない (a,b,c) を辞書式順序で最初に探す。
        // 行のビット集合で「b の行 ⊆ a の行」かを見ると速いが、反例の c も必要なので差分から取り出す。
        private static Counterexample Transitive(BinaryRelation r)
        {
            for (var a = 0; a < r.Size; a++)
            {
                var rowA = r.Row(a);
                for (var b = 0; b < r.Size; b++)
                {
                    if (!Bits.Has(rowA, b)) continue;
                    var lacking = r.Row(b) & ~rowA; // bRc なのに aRc でない c の集合
                    if (lacking == 0) continue;
                    var c = 0;
                    while (!Bits.Has(lacking, c)) c++;
                    return Make(Pairs(new OrderedPair(a, b), new OrderedPair(b, c)), Pairs(new OrderedPair(a, c)));
                }
            }
            return null;
        }

        private static readonly OrderedPair[] None = new OrderedPair[0];
        private static OrderedPair[] Pairs(params OrderedPair[] p) => p;
        private static Counterexample Make(OrderedPair[] present, OrderedPair[] missing) =>
            new Counterexample(Array.AsReadOnly(present), Array.AsReadOnly(missing));
    }
}
