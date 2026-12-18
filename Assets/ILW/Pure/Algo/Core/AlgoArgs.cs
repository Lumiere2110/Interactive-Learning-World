using System.Collections.Generic;

namespace ILW.Algo.Core
{
    /// <summary>処理に付ける変数の値（V）と説明の文の値（T）を短く書くための道具。</summary>
    public static class AlgoArgs
    {
        public static IReadOnlyDictionary<string, int> V(string k1, int v1) => new Dictionary<string, int> { [k1] = v1 };
        public static IReadOnlyDictionary<string, int> V(string k1, int v1, string k2, int v2) => new Dictionary<string, int> { [k1] = v1, [k2] = v2 };
        public static IReadOnlyDictionary<string, int> V(string k1, int v1, string k2, int v2, string k3, int v3) =>
            new Dictionary<string, int> { [k1] = v1, [k2] = v2, [k3] = v3 };

        /// <summary>名前と値を交互に並べて渡す（"j", "3", "a", "5"）。</summary>
        public static IReadOnlyDictionary<string, string> T(params string[] kv)
        {
            var d = new Dictionary<string, string>();
            for (var i = 0; i + 1 < kv.Length; i += 2) d[kv[i]] = kv[i + 1];
            return d;
        }
    }
}
