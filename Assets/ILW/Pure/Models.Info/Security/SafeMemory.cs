using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Info.Security
{
    /// <summary>決まった幅の整数（2 の補数）。計算は折り返すモデル。</summary>
    public sealed class FixedInteger
    {
        public FixedInteger(int bits, bool signed) { if (bits < 2 || bits > 32) throw new ArgumentOutOfRangeException(nameof(bits)); Bits = bits; Signed = signed; }
        public int Bits { get; }
        public bool Signed { get; }
        public long Min => Signed ? -(1L << (Bits - 1)) : 0;
        public long Max => Signed ? (1L << (Bits - 1)) - 1 : (1L << Bits) - 1;
        public long Size => 1L << Bits;
        public bool Fits(long x) => x >= Min && x <= Max;
        public long Wrap(long x) { var u = (x % Size + Size) % Size; return u > Max ? u - Size : u; }
    }

    /// <summary>並んだマスに書きこむ。確認があれば、入りきらないときは 1 つも書かない。</summary>
    public sealed class BufferWrite
    {
        public BufferWrite(int length, int count, bool check) { Length = length; Count = count; Check = check; }
        public int Length { get; }
        public int Count { get; }
        public bool Check { get; }
        public bool Stopped => Check && Count > Length;
        public int Written => Stopped ? 0 : Count;
        /// <summary>となりのデータまで書きかえた数。</summary>
        public int Over => System.Math.Max(0, Written - Length);
    }

    /// <summary>「個数 × 大きさ」の確認。16 ビットで計算してから比べるか、先に割り算で確かめるか。</summary>
    public sealed class SizeCheck
    {
        public static readonly FixedInteger Word = new FixedInteger(16, false);
        public SizeCheck(int count, int each, int capacity, bool divideFirst) { Count = count; Each = each; Capacity = capacity; DivideFirst = divideFirst; }
        public int Count { get; }
        public int Each { get; }
        public int Capacity { get; }
        public bool DivideFirst { get; }
        public long Real => (long)Count * Each;
        public long Computed => Word.Wrap(Real);
        public int Limit => Capacity / Each;
        public bool Passes => DivideFirst ? Count <= Limit : Computed <= Capacity;
        /// <summary>確認を通ったのに、本当は入りきらない。</summary>
        public bool Fooled => Passes && Real > Capacity;
    }

    /// <summary>部品の依存（Uses[i] は、i が使う部品）。</summary>
    public static class Dependencies
    {
        /// <summary>broken に問題があるとき、それを直接か間接に使う部品（自分も含む）。</summary>
        public static IReadOnlyList<int> Affected(IReadOnlyList<int[]> uses, int broken)
        {
            var hit = new SortedSet<int> { broken };
            for (var changed = true; changed;) { changed = false; for (var i = 0; i < uses.Count; i++) if (!hit.Contains(i) && uses[i].Any(hit.Contains)) changed = hit.Add(i); }
            return hit.ToArray();
        }
    }
}
