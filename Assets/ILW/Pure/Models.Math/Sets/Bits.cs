namespace ILW.Models.Math.Sets
{
    /// <summary>ビット演算の補助（Unity の .NET プロファイルには BitOperations が無いため自前）。</summary>
    internal static class Bits
    {
        public static int PopCount(ulong x)
        {
            var count = 0;
            while (x != 0) { x &= x - 1; count++; }
            return count;
        }

        public static ulong Bit(int index) => 1UL << index;
        public static bool Has(ulong mask, int index) => (mask & (1UL << index)) != 0;
    }
}
