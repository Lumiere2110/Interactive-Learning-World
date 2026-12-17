using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Algo.Core
{
    /// <summary>実験の初期状態（データの並び方）。</summary>
    public enum InputKind
    {
        /// <summary>乱数（同じ値が入ることもある）。</summary>
        Random,
        /// <summary>小さい順に並んでいる。</summary>
        Sorted,
        /// <summary>大きい順に並んでいる（逆順）。</summary>
        Reversed,
        /// <summary>同じ値が多い（4 種類の値だけ）。</summary>
        FewUnique,
    }

    /// <summary>
    /// 実験に使う配列を作る。同じ種・同じ条件なら必ず同じ配列（再現できる）。
    /// 値は表示しやすいよう 1〜99（棒の高さと数字で表す）。
    /// </summary>
    public static class ArrayInputs
    {
        public const int MinValue = 1;
        public const int MaxValue = 99;

        public static int[] Make(InputKind kind, int n, ulong seed)
        {
            if (n < 0) throw new ArgumentOutOfRangeException(nameof(n), n, "要素の数は 0 以上。");
            var rng = new SplitMix64(seed);
            switch (kind)
            {
                case InputKind.Random:
                    return Enumerable.Range(0, n).Select(_ => rng.NextInt(MinValue, MaxValue)).ToArray();
                case InputKind.Sorted:
                    return Distinctish(rng, n).OrderBy(v => v).ToArray();
                case InputKind.Reversed:
                    return Distinctish(rng, n).OrderByDescending(v => v).ToArray();
                case InputKind.FewUnique:
                    var pool = new[] { 20, 40, 60, 80 };
                    return Enumerable.Range(0, n).Select(_ => pool[rng.NextInt(0, pool.Length - 1)]).ToArray();
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        /// <summary>なるべく違う値（n が 99 以下なら全部違う値）。</summary>
        private static IEnumerable<int> Distinctish(SplitMix64 rng, int n)
        {
            var all = Enumerable.Range(MinValue, MaxValue - MinValue + 1).ToList();
            for (var i = all.Count - 1; i > 0; i--)
            {
                var k = rng.NextInt(0, i);
                (all[i], all[k]) = (all[k], all[i]);
            }
            for (var i = 0; i < n; i++) yield return all[i % all.Count];
        }

        public static string Label(InputKind kind)
        {
            switch (kind)
            {
                case InputKind.Random: return "乱数";
                case InputKind.Sorted: return "整列済み";
                case InputKind.Reversed: return "逆順";
                default: return "同じ値が多い";
            }
        }
    }

    /// <summary>決まった種から決まった列を出す乱数（SplitMix64）。</summary>
    public sealed class SplitMix64
    {
        private ulong state;
        public SplitMix64(ulong seed) => state = seed;

        public ulong Next()
        {
            var z = state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>min 以上 max 以下の整数（偏りは 2^64 に対して無視できる大きさ）。</summary>
        public int NextInt(int min, int max)
        {
            if (max < min) throw new ArgumentException("max < min");
            var range = (ulong)((long)max - min + 1);
            return (int)((long)min + (long)(Next() % range));
        }
    }
}
