using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Models.Math.Information
{
    /// <summary>誤りを見つける・直す符号。ビットの列は 0 と 1 の文字で表す。</summary>
    public static class ErrorCodes
    {
        private static void Require(string bits)
        {
            if (bits == null || bits.Any(c => c != '0' && c != '1')) throw new ArgumentException("0 と 1 だけの列にする。");
        }

        /// <summary>ハミング距離：同じ長さの列で、違っている桁の数。</summary>
        public static int Distance(string a, string b)
        {
            Require(a); Require(b);
            if (a.Length != b.Length) throw new ArgumentException("長さが違う列の距離は決めない。");
            return a.Zip(b, (x, y) => x == y ? 0 : 1).Sum();
        }

        /// <summary>符号語どうしの最小の距離 d。d − 1 個までの誤りを見つけられ、(d − 1) / 2 個（切り捨て）までの誤りを直せる。</summary>
        public static int MinimumDistance(IReadOnlyList<string> words)
        {
            if (words.Count < 2) throw new ArgumentException("符号語は 2 つ以上。");
            return (from i in Enumerable.Range(0, words.Count) from j in Enumerable.Range(0, i) select Distance(words[i], words[j])).Min();
        }

        /// <summary>1 の数を偶数にするパリティビット。</summary>
        public static char EvenParity(string bits) { Require(bits); return bits.Count(c => c == '1') % 2 == 0 ? '0' : '1'; }

        /// <summary>1 の数が偶数か（偶数個の誤りは見つけられない）。</summary>
        public static bool ParityHolds(string word) { Require(word); return word.Count(c => c == '1') % 2 == 0; }

        public static string Flip(string bits, int position)
        {
            Require(bits);
            if (position < 1 || position > bits.Length) throw new ArgumentOutOfRangeException(nameof(position));
            var c = bits.ToCharArray();
            c[position - 1] = c[position - 1] == '0' ? '1' : '0';
            return new string(c);
        }
    }

    /// <summary>
    /// ハミング (7, 4) 符号。位置を左から 1〜7 とし、1・2・4 が検査ビット、3・5・6・7 がデータ（この順に d1〜d4）。
    /// 検査ビット 2^i は、位置の番号の 2^i の桁が 1 の場所の「1 の数」を偶数にする。
    /// </summary>
    public static class Hamming74
    {
        public const int Length = 7;
        private static readonly int[] DataPositions = { 3, 5, 6, 7 };

        /// <summary>検査ビット parity（1・2・4）が見る位置。</summary>
        public static IReadOnlyList<int> Covered(int parity)
        {
            if (parity != 1 && parity != 2 && parity != 4) throw new ArgumentOutOfRangeException(nameof(parity));
            return Enumerable.Range(1, Length).Where(p => (p & parity) != 0).ToList();
        }

        public static string Encode(string data)
        {
            if (data == null || data.Length != 4) throw new ArgumentException("データは 4 ビット。");
            var word = new string('0', Length).ToCharArray();
            for (var i = 0; i < 4; i++) word[DataPositions[i] - 1] = data[i];
            foreach (var parity in new[] { 1, 2, 4 }) word[parity - 1] = ErrorCodes.EvenParity(new string(Covered(parity).Select(p => word[p - 1]).ToArray()));
            return new string(word);
        }

        /// <summary>シンドローム：合わなかった検査ビットの番号の和。0 なら誤りなし、1〜7 ならその位置が誤り（誤りが 1 個以下のとき）。</summary>
        public static int Syndrome(string word)
        {
            RequireWord(word);
            return new[] { 1, 2, 4 }.Where(parity => !ErrorCodes.ParityHolds(new string(Covered(parity).Select(p => word[p - 1]).ToArray()))).Sum();
        }

        /// <summary>シンドロームの位置を反転して直す。誤りが 2 個あると、別の符号語に「直して」しまう。</summary>
        public static string Correct(string word)
        {
            var s = Syndrome(word);
            return s == 0 ? word : ErrorCodes.Flip(word, s);
        }

        public static string Data(string word) { RequireWord(word); return new string(DataPositions.Select(p => word[p - 1]).ToArray()); }

        private static void RequireWord(string word)
        {
            if (word == null || word.Length != Length) throw new ArgumentException("7 ビットにする。");
        }
    }
}
