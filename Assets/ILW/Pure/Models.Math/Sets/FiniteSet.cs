using System;
using System.Collections.Generic;

namespace ILW.Models.Math.Sets
{
    /// <summary>
    /// 全体集合 U の部分集合（不変）。演算は同じ全体集合の上の集合どうしでのみ行える。
    /// 補集合は U に対する補集合 U \ A。
    /// </summary>
    public sealed class FiniteSet : IEquatable<FiniteSet>
    {
        /// <summary>冪集合を作れる最大要素数（2^16 = 65536 個の部分集合）。</summary>
        public const int MaxPowerSetElements = 16;

        private readonly ulong mask;

        private FiniteSet(Universe universe, ulong mask)
        {
            Universe = universe;
            this.mask = mask;
        }

        public Universe Universe { get; }

        public static FiniteSet Empty(Universe universe)
        {
            if (universe == null) throw new ArgumentNullException(nameof(universe));
            return new FiniteSet(universe, 0UL);
        }

        public static FiniteSet All(Universe universe)
        {
            if (universe == null) throw new ArgumentNullException(nameof(universe));
            return new FiniteSet(universe, universe.AllMask);
        }

        /// <summary>インデックスを並べて集合を作る。重複は1つとみなす（集合なので）。</summary>
        public static FiniteSet Of(Universe universe, params int[] elements)
        {
            if (universe == null) throw new ArgumentNullException(nameof(universe));
            if (elements == null) throw new ArgumentNullException(nameof(elements));
            ulong m = 0;
            foreach (var e in elements)
            {
                universe.CheckIndex(e, nameof(elements));
                m |= Bits.Bit(e);
            }
            return new FiniteSet(universe, m);
        }

        public static FiniteSet OfLabels(Universe universe, params string[] labels)
        {
            if (universe == null) throw new ArgumentNullException(nameof(universe));
            if (labels == null) throw new ArgumentNullException(nameof(labels));
            var idx = new int[labels.Length];
            for (var i = 0; i < labels.Length; i++)
            {
                idx[i] = universe.IndexOf(labels[i]);
                if (idx[i] < 0) throw new ArgumentException("\"" + labels[i] + "\" は全体集合の要素ではない。", nameof(labels));
            }
            return Of(universe, idx);
        }

        public bool Contains(int element)
        {
            Universe.CheckIndex(element, nameof(element));
            return Bits.Has(mask, element);
        }

        /// <summary>要素数 |A|。</summary>
        public int Count => Bits.PopCount(mask);
        public bool IsEmpty => mask == 0;

        /// <summary>要素のインデックス（昇順）。</summary>
        public IReadOnlyList<int> Elements
        {
            get
            {
                var list = new List<int>();
                for (var i = 0; i < Universe.Size; i++) if (Bits.Has(mask, i)) list.Add(i);
                return list;
            }
        }

        /// <summary>和集合 A ∪ B。</summary>
        public FiniteSet Union(FiniteSet other) { Same(other); return new FiniteSet(Universe, mask | other.mask); }
        /// <summary>共通部分 A ∩ B。</summary>
        public FiniteSet Intersect(FiniteSet other) { Same(other); return new FiniteSet(Universe, mask & other.mask); }
        /// <summary>差集合 A \ B。</summary>
        public FiniteSet Except(FiniteSet other) { Same(other); return new FiniteSet(Universe, mask & ~other.mask); }
        /// <summary>対称差 A △ B = (A \ B) ∪ (B \ A)。</summary>
        public FiniteSet SymmetricExcept(FiniteSet other) { Same(other); return new FiniteSet(Universe, mask ^ other.mask); }
        /// <summary>補集合 U \ A。</summary>
        public FiniteSet Complement() => new FiniteSet(Universe, Universe.AllMask & ~mask);

        /// <summary>A ⊆ B。</summary>
        public bool IsSubsetOf(FiniteSet other) { Same(other); return (mask & ~other.mask) == 0; }
        /// <summary>A ⊊ B。</summary>
        public bool IsProperSubsetOf(FiniteSet other) => IsSubsetOf(other) && mask != other.mask;

        /// <summary>直積 A × B（辞書式順序）。|A × B| = |A|·|B|。</summary>
        public IReadOnlyList<OrderedPair> CartesianProduct(FiniteSet other)
        {
            Same(other);
            var list = new List<OrderedPair>();
            foreach (var a in Elements)
                foreach (var b in other.Elements)
                    list.Add(new OrderedPair(a, b));
            return list;
        }

        /// <summary>
        /// 冪集合 P(A)。|P(A)| = 2^|A|。
        /// 並び順：A の要素を昇順に並べ、i 番目の部分集合は「i を2進数で見たときの各ビットの要素を含む」もの
        /// （先頭は ∅、末尾は A 自身）。|A| が <see cref="MaxPowerSetElements"/> を超えると例外。
        /// </summary>
        public IReadOnlyList<FiniteSet> PowerSet()
        {
            var elems = Elements;
            if (elems.Count > MaxPowerSetElements)
                throw new InvalidOperationException("冪集合は要素数 " + MaxPowerSetElements + " 以下の集合でのみ作る（部分集合が多すぎるため）。");
            var total = 1 << elems.Count;
            var list = new List<FiniteSet>(total);
            for (var code = 0; code < total; code++)
            {
                ulong m = 0;
                for (var j = 0; j < elems.Count; j++)
                    if ((code & (1 << j)) != 0) m |= Bits.Bit(elems[j]);
                list.Add(new FiniteSet(Universe, m));
            }
            return list;
        }

        private void Same(FiniteSet other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            Universe.RequireSame(other.Universe, nameof(other));
        }

        public bool Equals(FiniteSet other) => other != null && mask == other.mask && Universe.Equals(other.Universe);
        public override bool Equals(object obj) => Equals(obj as FiniteSet);
        public override int GetHashCode() => unchecked(Universe.GetHashCode() * 31 + mask.GetHashCode());

        /// <summary>ラベルによる表記。例："{a, c}"、空集合は "∅"。</summary>
        public override string ToString()
        {
            if (IsEmpty) return "∅";
            var parts = new List<string>();
            foreach (var e in Elements) parts.Add(Universe.LabelOf(e));
            return "{" + string.Join(", ", parts) + "}";
        }
    }
}
