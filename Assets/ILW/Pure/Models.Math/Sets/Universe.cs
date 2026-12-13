using System;
using System.Collections.Generic;

namespace ILW.Models.Math.Sets
{
    /// <summary>
    /// 有限集合の「全体集合」。要素は 0..Size-1 のインデックスで扱い、表示用のラベルを持つ。
    /// 計算上の上限は 64 要素（1要素=1ビットで正確に計算するため）。
    /// 教材画面での要素数の制限（1〜8 など）は教材側で行い、ここでは決めない。
    /// 要素数 0（空集合）も数学的に正しい入力として受け付ける。
    /// </summary>
    public sealed class Universe : IEquatable<Universe>
    {
        public const int MaxSize = 64;

        private readonly string[] labels;

        public Universe(IEnumerable<string> labels)
        {
            if (labels == null) throw new ArgumentNullException(nameof(labels));
            var list = new List<string>(labels);
            if (list.Count > MaxSize)
                throw new ArgumentOutOfRangeException(nameof(labels), list.Count, "要素数は " + MaxSize + " 以下にすること。");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var l in list)
            {
                if (string.IsNullOrEmpty(l)) throw new ArgumentException("ラベルに null や空文字は使えない。", nameof(labels));
                if (!seen.Add(l)) throw new ArgumentException("ラベル \"" + l + "\" が重複している。集合の要素は互いに異なる。", nameof(labels));
            }
            this.labels = list.ToArray();
        }

        /// <summary>ラベルが "0", "1", …, "n-1" の全体集合。</summary>
        public static Universe OfSize(int size)
        {
            if (size < 0 || size > MaxSize)
                throw new ArgumentOutOfRangeException(nameof(size), size, "要素数は 0〜" + MaxSize + "。");
            var l = new string[size];
            for (var i = 0; i < size; i++) l[i] = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return new Universe(l);
        }

        public int Size => labels.Length;
        public IReadOnlyList<string> Labels => labels;
        public string LabelOf(int index) { CheckIndex(index, nameof(index)); return labels[index]; }

        /// <summary>ラベルのインデックス。無ければ -1。</summary>
        public int IndexOf(string label) => Array.IndexOf(labels, label);

        /// <summary>全要素を表すビットマスク。</summary>
        internal ulong AllMask => Size == 64 ? ulong.MaxValue : (1UL << Size) - 1UL;

        internal void CheckIndex(int index, string paramName)
        {
            if (index < 0 || index >= Size)
                throw new ArgumentOutOfRangeException(paramName, index, "要素のインデックスは 0〜" + (Size - 1) + "。");
        }

        public bool Equals(Universe other)
        {
            if (ReferenceEquals(this, other)) return true;
            if (other == null || other.labels.Length != labels.Length) return false;
            for (var i = 0; i < labels.Length; i++)
                if (!string.Equals(labels[i], other.labels[i], StringComparison.Ordinal)) return false;
            return true;
        }

        public override bool Equals(object obj) => Equals(obj as Universe);

        public override int GetHashCode()
        {
            var h = 17;
            foreach (var l in labels) h = unchecked(h * 31 + StringComparer.Ordinal.GetHashCode(l));
            return h;
        }

        public override string ToString() => "{" + string.Join(", ", labels) + "}";

        internal void RequireSame(Universe other, string paramName)
        {
            if (other == null) throw new ArgumentNullException(paramName);
            if (!Equals(other))
                throw new ArgumentException("異なる全体集合の上の集合・関係どうしは演算できない。", paramName);
        }
    }
}
