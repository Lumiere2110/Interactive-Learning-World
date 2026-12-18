using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using static ILW.Algo.Core.AlgoArgs;

namespace ILW.Algo.Applied
{
    /// <summary>
    /// 文字列の探索（探索研究室、第 6 段階）：文字列 T の中から、パターン P と同じ並びの場所をすべて探し、見つかった数を返す（位置は found に書く）。
    /// 書き方 naive は、P を T のすべての位置に当てて先頭から比べる素朴な方法。書き方 kmp は、先に P の失敗関数 fail
    /// （fail[j] = P[0..j] の、全体ではない接頭辞で接尾辞でもあるものの最長の長さ）を作り、違ったときは fail を使って、T を戻らずに P だけをずらす。
    /// 文字は a・b・c（記録と C には文字の番号 97〜99）。T は 16 文字まで、P は 1〜6 文字。
    /// 処理と行の印は表示する C のコードと一対一で、gcc で一致をテストしている。
    /// </summary>
    public sealed class StringSearch : StructureBase, IStringSearchAlgorithm
    {
        public const string Id = "info.search.kmp";
        private static readonly string[] Cmp = { "i", "j", "a", "b" };
        private static readonly string[] Pair = { "j", "k", "a", "b" };
        public static readonly StringSearch Instance = new StringSearch();

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "naive", "kmp" };
        public IReadOnlyList<string> PointerNames { get; } = new string[0];
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("cmp_yes", "cmp_no") };
        public int Capacity => StringSpec.MaxText;

        public IReadOnlyList<StructureOp> Operations { get; } = new[]
        {
            new StructureOp(1, "text", "文字列 T に 1 文字足す", "c"),
            new StructureOp(2, "pattern", "パターン P に 1 文字足す", "c"),
            new StructureOp(3, "search", "探す"),
        };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } =
            new Dictionary<string, IReadOnlyCollection<string>>
            {
                ["start"] = new string[0], ["op"] = new[] { "k", "op" }, ["ret"] = new[] { "op", "r" },
                ["tadd"] = new[] { "c", "n" }, ["tn_up"] = new[] { "n" }, ["padd"] = new[] { "c", "n" }, ["pn_up"] = new[] { "n" },
                ["reset"] = new string[0], ["j0"] = new string[0], ["j_up"] = new[] { "j" },
                ["cmp_yes"] = Cmp, ["cmp_no"] = Cmp,
                ["found"] = new[] { "s" }, ["fcnt_up"] = new[] { "c" },
                // 素朴な方法
                ["shift_yes"] = new[] { "s", "last" }, ["shift_no"] = new[] { "s", "last" }, ["cmp_all"] = new[] { "j" },
                ["hit_yes"] = new[] { "s", "j", "m" }, ["hit_no"] = new[] { "s", "j", "m" },
                // KMP 法：失敗関数を作る
                ["build"] = new string[0], ["f0"] = new string[0], ["k0"] = new string[0],
                ["fj_yes"] = new[] { "j", "m" }, ["fj_no"] = new[] { "j", "m" },
                ["fback_yes"] = Pair, ["fback_no"] = Pair, ["fback_zero"] = new[] { "j" }, ["fback_set"] = new[] { "k" },
                ["fsame_yes"] = Pair, ["fsame_no"] = Pair, ["k_up"] = new[] { "k" }, ["fset"] = new[] { "j", "k" },
                // KMP 法：探す
                ["scan_yes"] = new[] { "i", "n" }, ["scan_no"] = new[] { "i", "n" },
                ["back_yes"] = Cmp, ["back_no"] = Cmp, ["back_zero"] = new[] { "i" }, ["back_set"] = new[] { "j" },
                ["khit_yes"] = new[] { "i", "j", "m", "s" }, ["khit_no"] = new[] { "i", "j", "m" }, ["hit_back"] = new[] { "j" },
            };

        public int RunCode(string variantId) => 3;
        public bool UsesFail(string variantId) => Check(variantId) == "kmp";

        private string Check(string variantId) =>
            VariantIds.Contains(variantId) ? variantId : throw new ArgumentException("書き方 " + variantId + " は無い（naive・kmp）。");

        public bool UsesLinks(string variantId) => false;
        public string ArrayName(string variantId) => null;
        public IReadOnlyList<(string label, string pointer)> Chains(string variantId) => new (string, string)[0];

        public static string Ch(int c) => ((char)c).ToString();

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var kmp = Check(variantId) == "kmp";
            var r = new OpRecorder();
            var initial = new Dictionary<string, int> { ["tn"] = 0, ["pn"] = 0, ["fcnt"] = 0 };
            foreach (var kv in initial) r.Ptr[kv.Key] = kv.Value;
            for (var k = 0; k < input.Count; k++)
            {
                var (code, a, _) = StructureOps.Decode(input[k]);
                var opText = StructureOps.Format(this, input[k]);
                r.Op(k, opText);
                switch (code)
                {
                    case 1:
                    case 2:
                    {
                        if (StringSpec.Alphabet.IndexOf((char)a) < 0) throw new InvalidOperationException("文字は a・b・c（番号 97〜99）。" + a + " は使えない。");
                        var arr = code == 1 ? "t" : "p";
                        var len = code == 1 ? "tn" : "pn";
                        var n = r.Ptr[len];
                        var max = code == 1 ? StringSpec.MaxText : StringSpec.MaxPattern;
                        if (n == max) throw new InvalidOperationException((code == 1 ? "文字列 T" : "パターン P") + " は " + max + " 文字まで。");
                        r.Set(arr, n, a, code == 1 ? "tadd" : "padd", V("c", a), code == 1 ? "tadd" : "padd", T("c", Ch(a), "n", S(n + 1)));
                        r.Point(len, n + 1, null, null, code == 1 ? "tn_up" : "pn_up", T("n", S(n + 1)));
                        r.Return(0, opText);
                        break;
                    }
                    case 3:
                        if (r.Ptr["pn"] == 0) throw new InvalidOperationException("パターン P は 1 文字以上にしてから探す。");
                        r.Return(kmp ? Kmp(r) : Naive(r), opText);
                        break;
                    default:
                        throw new ArgumentException("操作の種類 " + code + " は無い。");
                }
            }
            return r.Build(new ArrayState(new int[0], pointers: initial));
        }

        private static int Naive(OpRecorder r)
        {
            int tn = r.Ptr["tn"], pn = r.Ptr["pn"];
            r.Point("fcnt", 0, "reset", null, "reset", T());
            for (var s = 0; ; s++)
            {
                var go = s + pn <= tn;
                r.Point("s", s, "shift", V("s", s), go ? "shift_yes" : "shift_no", T("s", S(s), "last", S(tn - pn)));
                if (!go) break;
                r.Point("j", 0, null, null, "j0", T());
                var j = 0;
                while (true)
                {
                    if (j == pn)
                    {
                        r.Step("cmp", V("s", s, "j", j), "cmp_all", T("j", S(j)));
                        break;
                    }
                    int a = r.Get("t", s + j), b = r.Get("p", j);
                    var eq = a == b;
                    r.Compare(s + j, j, eq, "cmp", V("s", s, "j", j), eq ? "cmp_yes" : "cmp_no", T("i", S(s + j), "j", S(j), "a", Ch(a), "b", Ch(b)));
                    if (!eq) break;
                    j++;
                    r.Point("j", j, null, null, "j_up", T("j", S(j)));
                }
                var hit = j == pn;
                r.Step("hit", V("s", s, "j", j), hit ? "hit_yes" : "hit_no", T("s", S(s), "j", S(j), "m", S(pn)));
                if (hit) Found(r, s, "found", V("s", s));
            }
            return r.Ptr["fcnt"];
        }

        private static void Found(OpRecorder r, int s, string line, IReadOnlyDictionary<string, int> vars)
        {
            var c = r.Ptr["fcnt"];
            r.Set("found", c, s, line, vars, "found", T("s", S(s)));
            r.Point("fcnt", c + 1, null, null, "fcnt_up", T("c", S(c + 1)));
        }

        private static void BuildFail(OpRecorder r)
        {
            var pn = r.Ptr["pn"];
            r.Set("fail", 0, 0, "fstart", null, "f0", T());
            r.Point("k", 0, null, null, "k0", T());
            var k = 0;
            for (var j = 1; ; j++)
            {
                var go = j < pn;
                r.Point("j", j, "fj", V("j", j), go ? "fj_yes" : "fj_no", T("j", S(j), "m", S(pn)));
                if (!go) break;
                while (true)
                {
                    if (k == 0)
                    {
                        r.Step("fback", V("j", j, "k", k), "fback_zero", T("j", S(j)));
                        break;
                    }
                    int pj = r.Get("p", j), pk = r.Get("p", k);
                    var ne = pj != pk;
                    r.Compare(j, k, ne, "fback", V("j", j, "k", k), ne ? "fback_yes" : "fback_no", T("j", S(j), "k", S(k), "a", Ch(pj), "b", Ch(pk)));
                    if (!ne) break;
                    k = r.Get("fail", k - 1);
                    r.Point("k", k, null, null, "fback_set", T("k", S(k)));
                }
                int x = r.Get("p", j), y = r.Get("p", k);
                var same = x == y;
                r.Compare(j, k, same, "fsame", V("j", j, "k", k), same ? "fsame_yes" : "fsame_no", T("j", S(j), "k", S(k), "a", Ch(x), "b", Ch(y)));
                if (same)
                {
                    k++;
                    r.Point("k", k, null, null, "k_up", T("k", S(k)));
                }
                r.Set("fail", j, k, "fset", V("j", j, "k", k), "fset", T("j", S(j), "k", S(k)));
            }
        }

        private static int Kmp(OpRecorder r)
        {
            int tn = r.Ptr["tn"], pn = r.Ptr["pn"];
            // i = −1 は「まだ T を調べていない（fail を作っている）」の印（表示に使う。C の i は search の中だけの変数）
            r.Point("i", -1, "build", null, "build", T());
            BuildFail(r);
            r.Point("fcnt", 0, "reset", null, "reset", T());
            r.Point("j", 0, null, null, "j0", T());
            var j = 0;
            for (var i = 0; ; i++)
            {
                var go = i < tn;
                r.Point("i", i, "scan", V("i", i), go ? "scan_yes" : "scan_no", T("i", S(i), "n", S(tn)));
                if (!go) break;
                while (true)
                {
                    if (j == 0)
                    {
                        r.Step("back", V("i", i, "j", j), "back_zero", T("i", S(i)));
                        break;
                    }
                    int ti = r.Get("t", i), pj = r.Get("p", j);
                    var ne = ti != pj;
                    r.Compare(i, j, ne, "back", V("i", i, "j", j), ne ? "back_yes" : "back_no", T("i", S(i), "j", S(j), "a", Ch(ti), "b", Ch(pj)));
                    if (!ne) break;
                    j = r.Get("fail", j - 1);
                    r.Point("j", j, null, null, "back_set", T("j", S(j)));
                }
                int a = r.Get("t", i), b = r.Get("p", j);
                var eq = a == b;
                r.Compare(i, j, eq, "cmp", V("i", i, "j", j), eq ? "cmp_yes" : "cmp_no", T("i", S(i), "j", S(j), "a", Ch(a), "b", Ch(b)));
                if (eq)
                {
                    j++;
                    r.Point("j", j, null, null, "j_up", T("j", S(j)));
                }
                var hit = j == pn;
                r.Step("hit", V("i", i, "j", j), hit ? "khit_yes" : "khit_no", hit ? T("i", S(i), "j", S(j), "m", S(pn), "s", S(i - pn + 1)) : T("i", S(i), "j", S(j), "m", S(pn)));
                if (!hit) continue;
                Found(r, i - pn + 1, "found", V("i", i));
                j = r.Get("fail", j - 1);
                r.Point("j", j, null, null, "hit_back", T("j", S(j)));
            }
            return r.Ptr["fcnt"];
        }

        // ---- 状態の読み方 ----

        private static List<int> Arr(ArrayState s, string name, int count)
        {
            var l = s.List(name);
            return Enumerable.Range(0, count).Select(i => i < l.Count ? l[i] : 0).ToList();
        }

        private static string Str(ArrayState s, string name, string len) => string.Concat(Arr(s, name, s.Pointers[len]).Select(Ch));

        public static string Text(ArrayState s) => Str(s, "t", "tn");
        public static string Pattern(ArrayState s) => Str(s, "p", "pn");
        public static List<int> FoundPositions(ArrayState s) => Arr(s, "found", s.Pointers["fcnt"]);

        /// <summary>C のテスト用の main と同じ形（" tn pn / T の文字の番号 / P / fail（KMP 法だけ）/ found"）。</summary>
        public string Dump(ArrayState state, string variantId)
        {
            int tn = state.Pointers["tn"], pn = state.Pointers["pn"];
            var parts = new List<IEnumerable<int>> { Arr(state, "t", tn), Arr(state, "p", pn) };
            if (UsesFail(variantId)) parts.Add(Arr(state, "fail", pn));
            parts.Add(FoundPositions(state));
            return " " + S(tn) + " " + S(pn) + string.Concat(parts.Select(p => " /" + string.Concat(p.Select(x => " " + S(x)))));
        }

        public string StringsText(ArrayState state) => "文字列 T = \"" + Text(state) + "\"、パターン P = \"" + Pattern(state) + "\"";

        public string Show(ArrayState state, string variantId) =>
            StringsText(state) + "。見つかった位置 [" + string.Join(", ", FoundPositions(state).Select(S)) + "]" +
            (UsesFail(variantId) && state.Pointers["pn"] > 0 && state.List("fail").Count > 0 ? "、fail = [" + string.Join(", ", Arr(state, "fail", state.Pointers["pn"]).Select(S)) + "]" : "");

        public StringView View(ArrayState s, string variantId)
        {
            var kmp = UsesFail(variantId);
            var view = new StringView { Text = Text(s), Pattern = Pattern(s), Found = FoundPositions(s) };
            int pn = s.Pointers["pn"], tn = s.Pointers["tn"];
            var j = s.Pointers.TryGetValue("j", out var jj) ? jj : -1;
            if (kmp && s.List("fail").Count > 0)
            {
                var building = s.Pointers.TryGetValue("i", out var i0) && i0 < 0;
                // 作っている途中は、書いた所（0〜j−1。fail[j] を書いた後は j まで）だけ
                var written = building ? Math.Min(pn, Math.Max(1, s.List("fail").Count)) : pn;
                view.Fail = Arr(s, "fail", Math.Min(written, s.List("fail").Count));
                if (building)
                {
                    // fail[j] を求めている間だけ（j は 1〜pn−1。作り終えて j = 0 に戻した後は出さない）
                    var computing = j >= 1 && j < pn;
                    view.FailJ = computing ? j : -1;
                    view.FailK = computing && s.Pointers.TryGetValue("k", out var k) ? k : -1;
                    return view;
                }
            }
            if (kmp)
            {
                if (s.Pointers.TryGetValue("i", out var i) && i >= 0 && i < tn && j >= 0)
                {
                    view.Shift = i - j;
                    view.J = j;
                }
            }
            else if (s.Pointers.TryGetValue("s", out var sh) && sh + pn <= tn && j >= 0)
            {
                view.Shift = sh;
                view.J = j;
            }
            return view;
        }

        /// <summary>乱数の文字列（4〜16 文字）とパターン（1〜4 文字。半分は T の一部を写す）。count は使わない。</summary>
        public int[] RandomOps(SplitMix64 rng, int count, string variantId)
        {
            var spec = new StringSpec();
            var letters = rng.NextInt(2, 3);
            var tn = rng.NextInt(4, StringSpec.MaxText);
            for (var i = 0; i < tn; i++) spec.Text += StringSpec.Alphabet[rng.NextInt(0, letters - 1)];
            var pn = rng.NextInt(1, Math.Min(4, tn));
            if (rng.NextInt(0, 1) == 0)
            {
                var at = rng.NextInt(0, tn - pn);
                spec.Pattern = spec.Text.Substring(at, pn);
            }
            else for (var i = 0; i < pn; i++) spec.Pattern += StringSpec.Alphabet[rng.NextInt(0, letters - 1)];
            return spec.ToOps(this, variantId);
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var t = Run(input, variantId);
            return (t.Totals.Comparisons, t.Totals.Swaps, new int[0]);
        }

        /// <summary>失敗関数（定義どおりに総当たりで。テスト・問題の確かめ用）。</summary>
        public static int[] FailByDefinition(string p)
        {
            var f = new int[p.Length];
            for (var j = 0; j < p.Length; j++)
                for (var len = j; len >= 0; len--)
                    if (p.Substring(0, len) == p.Substring(j + 1 - len, len)) { f[j] = len; break; }
            return f;
        }

        /// <summary>P が現れる位置（重なりも数える。.NET の文字列の比較で。テスト・問題の確かめ用）。</summary>
        public static List<int> Occurrences(string t, string p) =>
            Enumerable.Range(0, Math.Max(0, t.Length - p.Length + 1)).Where(i => string.CompareOrdinal(t, i, p, 0, p.Length) == 0).ToList();
    }
}
