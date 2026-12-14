using System;

namespace ILW.Assessment
{
    /// <summary>
    /// 種から決まる乱数（SplitMix64）。System.Random は .NET の版によって同じ種でも結果が変わりうるため、
    /// 「同じ種なら同じ問題」をどの環境でも守るために自前で持つ。
    /// </summary>
    public sealed class SeededRandom
    {
        private ulong state;

        public SeededRandom(int seed)
        {
            // 種をかき混ぜてから使う。種 × 定数 をそのまま初期値にすると、1回引くたびに同じ定数を足すため
            // 種 s+1 の列が種 s の列を1つずらしただけになり、隣の番号どうしで同じ問題が出ていた（L2 のテストで発見）。
            unchecked
            {
                var z = (ulong)(uint)seed + 0x632BE59BD9B4E019UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                state = z ^ (z >> 31);
            }
        }

        private ulong NextBits()
        {
            unchecked
            {
                var z = state += 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>min 以上 maxExclusive 未満の整数。</summary>
        public int Next(int min, int maxExclusive)
        {
            if (maxExclusive <= min) throw new ArgumentOutOfRangeException(nameof(maxExclusive), "max は min より大きいこと。");
            var range = (ulong)((long)maxExclusive - min);
            // 偏りを無くすため、range の倍数に収まらない値は引き直す
            var limit = ulong.MaxValue - ulong.MaxValue % range;
            ulong x;
            do x = NextBits(); while (x >= limit);
            return (int)((long)min + (long)(x % range));
        }

        /// <summary>確率 p で true。</summary>
        public bool Chance(double p) => (NextBits() >> 11) * (1.0 / (1UL << 53)) < p;

        /// <summary>配列を並べ替える（Fisher–Yates）。</summary>
        public void Shuffle<T>(T[] items)
        {
            for (var i = items.Length - 1; i > 0; i--)
            {
                var j = Next(0, i + 1);
                var t = items[i]; items[i] = items[j]; items[j] = t;
            }
        }
    }
}
