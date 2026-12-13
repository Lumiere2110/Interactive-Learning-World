using System;
using System.Collections.Generic;

namespace ILW.Models.Math.Sets
{
    /// <summary>
    /// 集合 A 上の二項関係 R ⊆ A × A（不変）。A は <see cref="Carrier"/> の全要素。
    /// 内部では関係行列を「行ごとのビット集合」で持つ：行 a のビット b が 1 ⇔ (a,b) ∈ R ⇔ aRb。
    /// </summary>
    public sealed class BinaryRelation : IEquatable<BinaryRelation>
    {
        private readonly ulong[] rows;

        private BinaryRelation(Universe carrier, ulong[] rows)
        {
            Carrier = carrier;
            this.rows = rows;
        }

        /// <summary>関係が定義されている集合 A。</summary>
        public Universe Carrier { get; }
        public int Size => Carrier.Size;

        /// <summary>空関係 ∅（どの対も関係しない）。</summary>
        public static BinaryRelation Empty(Universe carrier)
        {
            if (carrier == null) throw new ArgumentNullException(nameof(carrier));
            return new BinaryRelation(carrier, new ulong[carrier.Size]);
        }

        /// <summary>恒等関係 I_A = {(a,a) | a ∈ A}。</summary>
        public static BinaryRelation Identity(Universe carrier)
        {
            if (carrier == null) throw new ArgumentNullException(nameof(carrier));
            var r = new ulong[carrier.Size];
            for (var a = 0; a < r.Length; a++) r[a] = Bits.Bit(a);
            return new BinaryRelation(carrier, r);
        }

        /// <summary>全関係 A × A（すべての対が関係する）。</summary>
        public static BinaryRelation Full(Universe carrier)
        {
            if (carrier == null) throw new ArgumentNullException(nameof(carrier));
            var r = new ulong[carrier.Size];
            for (var a = 0; a < r.Length; a++) r[a] = carrier.AllMask;
            return new BinaryRelation(carrier, r);
        }

        public static BinaryRelation FromPairs(Universe carrier, IEnumerable<OrderedPair> pairs)
        {
            if (carrier == null) throw new ArgumentNullException(nameof(carrier));
            if (pairs == null) throw new ArgumentNullException(nameof(pairs));
            var r = new ulong[carrier.Size];
            foreach (var p in pairs)
            {
                carrier.CheckIndex(p.First, nameof(pairs));
                carrier.CheckIndex(p.Second, nameof(pairs));
                r[p.First] |= Bits.Bit(p.Second);
            }
            return new BinaryRelation(carrier, r);
        }

        /// <summary>条件 related(a,b) が真の対をすべて集めた関係 {(a,b) | related(a,b)}。</summary>
        public static BinaryRelation FromPredicate(Universe carrier, Func<int, int, bool> related)
        {
            if (carrier == null) throw new ArgumentNullException(nameof(carrier));
            if (related == null) throw new ArgumentNullException(nameof(related));
            var r = new ulong[carrier.Size];
            for (var a = 0; a < r.Length; a++)
                for (var b = 0; b < r.Length; b++)
                    if (related(a, b)) r[a] |= Bits.Bit(b);
            return new BinaryRelation(carrier, r);
        }

        /// <summary>aRb か（(a,b) ∈ R か）。関係行列の a 行 b 列。</summary>
        public bool Contains(int a, int b)
        {
            Carrier.CheckIndex(a, nameof(a));
            Carrier.CheckIndex(b, nameof(b));
            return Bits.Has(rows[a], b);
        }

        public bool Contains(OrderedPair p) => Contains(p.First, p.Second);

        public BinaryRelation With(int a, int b) => Set(a, b, true);
        public BinaryRelation Without(int a, int b) => Set(a, b, false);
        public BinaryRelation Toggle(int a, int b) => Set(a, b, !Contains(a, b));

        private BinaryRelation Set(int a, int b, bool value)
        {
            Carrier.CheckIndex(a, nameof(a));
            Carrier.CheckIndex(b, nameof(b));
            var r = (ulong[])rows.Clone();
            if (value) r[a] |= Bits.Bit(b); else r[a] &= ~Bits.Bit(b);
            return new BinaryRelation(Carrier, r);
        }

        /// <summary>関係に含まれる対の個数 |R|。</summary>
        public int Count
        {
            get { var c = 0; foreach (var row in rows) c += Bits.PopCount(row); return c; }
        }

        /// <summary>関係に含まれる対（辞書式順序）。</summary>
        public IReadOnlyList<OrderedPair> Pairs
        {
            get
            {
                var list = new List<OrderedPair>();
                for (var a = 0; a < rows.Length; a++)
                    for (var b = 0; b < rows.Length; b++)
                        if (Bits.Has(rows[a], b)) list.Add(new OrderedPair(a, b));
                return list;
            }
        }

        /// <summary>a と関係する要素の集合 {b | aRb}（関係行列の a 行）。</summary>
        public FiniteSet Successors(int a)
        {
            Carrier.CheckIndex(a, nameof(a));
            return FiniteSet.Of(Carrier, ElementsOf(rows[a]));
        }

        /// <summary>和 R ∪ S。</summary>
        public BinaryRelation Union(BinaryRelation other)
        {
            Same(other);
            var r = new ulong[rows.Length];
            for (var a = 0; a < r.Length; a++) r[a] = rows[a] | other.rows[a];
            return new BinaryRelation(Carrier, r);
        }

        /// <summary>共通部分 R ∩ S。</summary>
        public BinaryRelation Intersect(BinaryRelation other)
        {
            Same(other);
            var r = new ulong[rows.Length];
            for (var a = 0; a < r.Length; a++) r[a] = rows[a] & other.rows[a];
            return new BinaryRelation(Carrier, r);
        }

        /// <summary>R ⊆ S。</summary>
        public bool IsSubsetOf(BinaryRelation other)
        {
            Same(other);
            for (var a = 0; a < rows.Length; a++) if ((rows[a] & ~other.rows[a]) != 0) return false;
            return true;
        }

        /// <summary>逆関係 R⁻¹ = {(b,a) | (a,b) ∈ R}（関係行列の転置）。</summary>
        public BinaryRelation Inverse()
        {
            var r = new ulong[rows.Length];
            for (var a = 0; a < rows.Length; a++)
                for (var b = 0; b < rows.Length; b++)
                    if (Bits.Has(rows[a], b)) r[b] |= Bits.Bit(a);
            return new BinaryRelation(Carrier, r);
        }

        /// <summary>
        /// 合成「R のあとに S」= {(a,c) | ある b があって aRb かつ bSc}。
        /// 数学では S∘R と書くことが多い（右から先に適用）ので、記号の順序に注意：
        /// <c>R.Then(S)</c> が S∘R を表す。
        /// </summary>
        public BinaryRelation Then(BinaryRelation other)
        {
            Same(other);
            var r = new ulong[rows.Length];
            for (var a = 0; a < rows.Length; a++)
                for (var b = 0; b < rows.Length; b++)
                    if (Bits.Has(rows[a], b)) r[a] |= other.rows[b];
            return new BinaryRelation(Carrier, r);
        }

        internal ulong Row(int a) => rows[a];

        /// <summary>行のビット集合から作る（配列は複製する）。</summary>
        internal static BinaryRelation FromRows(Universe carrier, ulong[] rows)
        {
            var copy = (ulong[])rows.Clone();
            for (var a = 0; a < copy.Length; a++) copy[a] &= carrier.AllMask;
            return new BinaryRelation(carrier, copy);
        }

        private static int[] ElementsOf(ulong mask)
        {
            var list = new List<int>();
            for (var i = 0; i < 64; i++) if (Bits.Has(mask, i)) list.Add(i);
            return list.ToArray();
        }

        private void Same(BinaryRelation other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            Carrier.RequireSame(other.Carrier, nameof(other));
        }

        public bool Equals(BinaryRelation other)
        {
            if (other == null || !Carrier.Equals(other.Carrier)) return false;
            for (var a = 0; a < rows.Length; a++) if (rows[a] != other.rows[a]) return false;
            return true;
        }

        public override bool Equals(object obj) => Equals(obj as BinaryRelation);

        public override int GetHashCode()
        {
            var h = Carrier.GetHashCode();
            foreach (var row in rows) h = unchecked(h * 31 + row.GetHashCode());
            return h;
        }

        /// <summary>例："{(a,a), (a,b)}"、空関係は "∅"。</summary>
        public override string ToString()
        {
            var pairs = Pairs;
            if (pairs.Count == 0) return "∅";
            var parts = new List<string>(pairs.Count);
            foreach (var p in pairs) parts.Add(p.ToString(Carrier));
            return "{" + string.Join(", ", parts) + "}";
        }
    }
}
