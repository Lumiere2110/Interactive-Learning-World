using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ILW.Models.Info.Security
{
    /// <summary>
    /// 学習用の 8 ビットのブロック暗号（鍵も 8 ビット）。暗号モードの違いを見るためだけのもので、総当たりですぐ破れる。
    /// </summary>
    public static class ToyCipher
    {
        private static readonly int[] S = { 12, 5, 6, 11, 9, 0, 10, 13, 3, 14, 15, 8, 4, 7, 1, 2 };
        private const int Rounds = 4;
        private static int Key(int key, int round) => (Left(key, round * 3) + round * 29) & 255;
        private static int Left(int x, int n) { n &= 7; return (x << n | x >> (8 - n)) & 255; }

        public static int Encrypt(int key, int x)
        {
            for (var r = 0; r < Rounds; r++) { x ^= Key(key, r); x = Left(S[x >> 4] << 4 | S[x & 15], 3); }
            return x ^ Key(key, Rounds);
        }

        public static int Decrypt(int key, int y)
        {
            y ^= Key(key, Rounds);
            for (var r = Rounds - 1; r >= 0; r--) { y = Left(y, 5); y = Array.IndexOf(S, y >> 4) << 4 | Array.IndexOf(S, y & 15); y ^= Key(key, r); }
            return y;
        }

        /// <summary>ブロックを 1 つずつ別々に暗号化する。</summary>
        public static IReadOnlyList<int> Ecb(int key, IEnumerable<int> plain) => plain.Select(p => Encrypt(key, p)).ToArray();

        /// <summary>1 つ前の暗号文（はじめは IV）と混ぜてから暗号化する。</summary>
        public static IReadOnlyList<int> Cbc(int key, int iv, IEnumerable<int> plain)
        {
            var before = iv;
            return plain.Select(p => before = Encrypt(key, p ^ before)).ToArray();
        }

        public static IReadOnlyList<int> CbcDecrypt(int key, int iv, IReadOnlyList<int> cipher) => cipher.Select((c, i) => Decrypt(key, c) ^ (i == 0 ? iv : cipher[i - 1])).ToArray();
    }

    /// <summary>SHA-256（FIPS 180-4）と HMAC（RFC 2104）。教材で値を見せるためのもので、実際の保護には使わない。</summary>
    public static class Sha256
    {
        private static readonly uint[] K = new uint[64], H0 = new uint[8];
        static Sha256()
        {
            // 定数は、はじめの素数の立方根・平方根の小数部分の 32 ビット（FIPS 180-4 の定義どおりに作る）
            int found = 0;
            for (var n = 2; found < 64; n++)
            {
                if (Enumerable.Range(2, n - 2).Any(d => d * d <= n && n % d == 0)) continue;
                if (found < 8) H0[found] = Fraction(n, 2);
                K[found++] = Fraction(n, 3);
            }
        }

        /// <summary>n の k 乗根の小数部分の上から 32 ビット（整数だけで求める）。</summary>
        private static uint Fraction(int n, int k)
        {
            var target = new System.Numerics.BigInteger(n) << (32 * k);
            System.Numerics.BigInteger low = 0, high = System.Numerics.BigInteger.One << 40;
            while (high - low > 1) { var mid = (low + high) / 2; if (System.Numerics.BigInteger.Pow(mid, k) <= target) low = mid; else high = mid; }
            return (uint)(low & uint.MaxValue);
        }

        private static uint R(uint x, int n) => x >> n | x << (32 - n);

        public static byte[] Hash(byte[] data)
        {
            var length = (data.Length + 9 + 63) / 64 * 64;
            var m = new byte[length];
            Array.Copy(data, m, data.Length);
            m[data.Length] = 0x80;
            for (var i = 0; i < 8; i++) m[length - 1 - i] = (byte)((ulong)data.Length * 8 >> (8 * i));
            var h = (uint[])H0.Clone();
            var w = new uint[64];
            for (var at = 0; at < length; at += 64)
            {
                for (var t = 0; t < 16; t++) w[t] = (uint)(m[at + 4 * t] << 24 | m[at + 4 * t + 1] << 16 | m[at + 4 * t + 2] << 8 | m[at + 4 * t + 3]);
                unchecked
                {
                    for (var t = 16; t < 64; t++)
                        w[t] = (R(w[t - 2], 17) ^ R(w[t - 2], 19) ^ w[t - 2] >> 10) + w[t - 7] + (R(w[t - 15], 7) ^ R(w[t - 15], 18) ^ w[t - 15] >> 3) + w[t - 16];
                    uint a = h[0], b = h[1], c = h[2], d = h[3], e = h[4], f = h[5], g = h[6], q = h[7];
                    for (var t = 0; t < 64; t++)
                    {
                        var t1 = q + (R(e, 6) ^ R(e, 11) ^ R(e, 25)) + (e & f ^ ~e & g) + K[t] + w[t];
                        var t2 = (R(a, 2) ^ R(a, 13) ^ R(a, 22)) + (a & b ^ a & c ^ b & c);
                        q = g; g = f; f = e; e = d + t1; d = c; c = b; b = a; a = t1 + t2;
                    }
                    h[0] += a; h[1] += b; h[2] += c; h[3] += d; h[4] += e; h[5] += f; h[6] += g; h[7] += q;
                }
            }
            return h.SelectMany(x => new[] { (byte)(x >> 24), (byte)(x >> 16), (byte)(x >> 8), (byte)x }).ToArray();
        }

        public static byte[] Hash(string text) => Hash(Encoding.UTF8.GetBytes(text));

        public static byte[] Hmac(byte[] key, byte[] data)
        {
            var k = new byte[64];
            var used = key.Length > 64 ? Hash(key) : key;
            Array.Copy(used, k, used.Length);
            return Hash(k.Select(x => (byte)(x ^ 0x5c)).Concat(Hash(k.Select(x => (byte)(x ^ 0x36)).Concat(data).ToArray())).ToArray());
        }

        public static byte[] Hmac(string key, string text) => Hmac(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(text));
        public static string Hex(IEnumerable<byte> x) => string.Concat(x.Select(b => b.ToString("x2")));
        /// <summary>違うビットの数。</summary>
        public static int Distance(IReadOnlyList<byte> a, IReadOnlyList<byte> b) => Enumerable.Range(0, a.Count).Sum(i => { int d = a[i] ^ b[i], n = 0; for (; d > 0; d &= d - 1) n++; return n; });
    }

    /// <summary>誕生日の問題：n ビットのハッシュ値を k 件集めたとき、どれか 2 つが同じになる確率。</summary>
    public static class Birthday
    {
        public static double Collision(int bits, long count)
        {
            var size = System.Math.Pow(2, bits);
            if (count > size) return 1;
            if (count < 2) return 0;
            // ln Π(1 − i/N)。件数が多いときは、和を式で近似しても誤差はごく小さい
            double log = 0;
            if (count > 2000 && count > size * 0.9) return 1;
            if (count <= 2000) for (long i = 1; i < count; i++) log += System.Math.Log(1 - i / size);
            else log = -(size - count + 0.5) * System.Math.Log(1 - (double)count / size) - count;
            return 1 - System.Math.Exp(log);
        }

        /// <summary>確率が 50% になる件数の目安。</summary>
        public static double Half(int bits) => System.Math.Sqrt(2 * System.Math.Log(2) * System.Math.Pow(2, bits));
    }

    /// <summary>証明書の連鎖（ルート → 中間 → サーバ）の確認。架空の証明書で、年だけを見る。</summary>
    public sealed class CertificateChain
    {
        public static readonly (int from, int to) Root = (2020, 2040), Middle = (2024, 2031), Server = (2026, 2027);
        public CertificateChain(int year, bool sameName, bool goodSignature, bool trusted) { Year = year; SameName = sameName; GoodSignature = goodSignature; Trusted = trusted; }
        public int Year { get; }
        public bool SameName { get; }
        public bool GoodSignature { get; }
        public bool Trusted { get; }
        public bool InTime => new[] { Root, Middle, Server }.All(x => Valid(x));
        public bool Valid((int from, int to) x) => Year >= x.from && Year <= x.to;
        public bool Accepted => InTime && SameName && GoodSignature && Trusted;
    }
}
