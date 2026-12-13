using System;

namespace ILW.Models.Math.Sets
{
    /// <summary>順序対 (First, Second)。要素はインデックスで持つ。(a,b) と (b,a) は a≠b なら別物。</summary>
    public readonly struct OrderedPair : IEquatable<OrderedPair>, IComparable<OrderedPair>
    {
        public OrderedPair(int first, int second) { First = first; Second = second; }

        public int First { get; }
        public int Second { get; }

        public bool IsDiagonal => First == Second;
        public OrderedPair Reversed => new OrderedPair(Second, First);

        public bool Equals(OrderedPair other) => First == other.First && Second == other.Second;
        public override bool Equals(object obj) => obj is OrderedPair p && Equals(p);
        public override int GetHashCode() => unchecked(First * 397 ^ Second);

        /// <summary>辞書式順序（First が小さい順、同じなら Second が小さい順）。</summary>
        public int CompareTo(OrderedPair other)
        {
            var c = First.CompareTo(other.First);
            return c != 0 ? c : Second.CompareTo(other.Second);
        }

        public static bool operator ==(OrderedPair a, OrderedPair b) => a.Equals(b);
        public static bool operator !=(OrderedPair a, OrderedPair b) => !a.Equals(b);

        public override string ToString() => "(" + First + "," + Second + ")";

        /// <summary>全体集合のラベルを使った表記。例："(a,b)"</summary>
        public string ToString(Universe universe)
        {
            if (universe == null) throw new ArgumentNullException(nameof(universe));
            return "(" + universe.LabelOf(First) + "," + universe.LabelOf(Second) + ")";
        }
    }
}
