using System.Collections.Generic;
using System.Globalization;
using ILW.Algo.Core;
using ILW.Lab.Content;

namespace ILW.Lab.Quiz
{
    /// <summary>
    /// 処理の説明の文（「今の処理」）を作る。文のひな形は教材データ（texts）、差し込む値はすべてエンジンの記録から取る。
    /// 表示側（3D・2D・コード）はこの文をそのまま出す（文を自分で作らない）。
    /// </summary>
    public static class SortNarration
    {
        /// <summary>教材データに必要な文の鍵と、差し込む値の名前。</summary>
        public static readonly IReadOnlyDictionary<string, IReadOnlyCollection<string>> RequiredTexts =
            new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0],
                ["pass"] = new[] { "k", "i", "last" },
                ["compare_swap"] = new[] { "j", "j1", "a", "b" },
                ["compare_keep"] = new[] { "j", "j1", "a", "b" },
                ["swap"] = new[] { "j", "j1", "a", "b" },
                ["fix"] = new[] { "p", "v" },
                ["check_swapped"] = new[] { "k" },
                ["check_none"] = new[] { "k" },
                ["done"] = new string[0],
            };

        private static string S(int v) => v.ToString(CultureInfo.InvariantCulture);

        /// <summary>位置 k（k 個の処理を終えた後）の説明。k = 0 は始める前。</summary>
        public static string Describe(AlgorithmContent content, Trace trace, int k)
        {
            var e = trace.EventAt(k);
            if (e == null) return content.Text("start", new Dictionary<string, string>());
            var before = trace.StateAt(k - 1);
            var after = trace.StateAt(k);
            var n = before.Count;
            switch (e.Kind)
            {
                case EventKind.Pass:
                    return content.Text("pass", new Dictionary<string, string> { ["k"] = S(e.A + 1), ["i"] = S(e.A), ["last"] = S(n - 1 - e.A) });
                case EventKind.Compare:
                    return content.Text(e.Result > 0 ? "compare_swap" : "compare_keep", new Dictionary<string, string>
                        { ["j"] = S(e.A), ["j1"] = S(e.B), ["a"] = S(before[e.A]), ["b"] = S(before[e.B]) });
                case EventKind.Swap:
                    return content.Text("swap", new Dictionary<string, string>
                        { ["j"] = S(e.A), ["j1"] = S(e.B), ["a"] = S(before[e.A]), ["b"] = S(before[e.B]) });
                case EventKind.Fix:
                    return content.Text("fix", new Dictionary<string, string> { ["p"] = S(e.A), ["v"] = S(after[e.A]) });
                case EventKind.CheckSwapped:
                    return content.Text(e.Result != 0 ? "check_swapped" : "check_none", new Dictionary<string, string> { ["k"] = S(e.A + 1) });
                default:
                    return content.Text("done", new Dictionary<string, string>());
            }
        }
    }
}
