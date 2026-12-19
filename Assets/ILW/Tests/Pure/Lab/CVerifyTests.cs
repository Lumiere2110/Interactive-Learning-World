using System.Collections.Generic;
using System.IO;
using System.Linq;
using ILW.Algo.Core;
using ILW.Lab.Content;
using ILW.Lab.Quiz;
using ILW.Tests.Pure.Architecture;
using NUnit.Framework;

namespace ILW.Tests.Pure.Lab
{
    /// <summary>
    /// 表示する C のコードと、アニメーションを作るエンジンの動きが一致することを、gcc で実際に動かして確かめる（設計書 §4.6）。
    /// エンジンの一覧（AlgorithmCatalog）のすべてのアルゴリズム・すべての変種について行う。
    /// </summary>
    public class CVerifyTests
    {
        public static string Dir(string algorithmId) =>
            Path.Combine(AsmdefCatalog.FindProjectRoot(), "Assets", "ILW", "Resources", "Lab", "Algorithms", algorithmId);

        public static CCode LoadCode(string algorithmId, string file) => CCode.Parse(File.ReadAllText(Path.Combine(Dir(algorithmId), file)));

        public static AlgorithmContent Content(IArrayAlgorithm a) =>
            AlgorithmContent.Parse(File.ReadAllText(Path.Combine(Dir(a.Id), "content.json")), a.Id + "/content.json",
                AlgorithmCatalog.RequiredTexts(a), f => LoadCode(a.Id, f));

        /// <summary>すべてのアルゴリズムと変種の組（テストの引数）。</summary>
        public static IEnumerable<TestCaseData> AlgorithmVariants() =>
            AlgorithmCatalog.All.SelectMany(a => a.VariantIds.Select(v => new TestCaseData(a.Id, v).SetName("{m}(" + a.Id + "," + v + ")")));

        public static List<int[]> Cases()
        {
            var list = new List<int[]> { new int[0], new[] { 4 }, new[] { 5, 1, 4, 2, 8 }, new[] { 2, 2, 1, 1 }, new[] { -3, 7, -3, 0 } };
            var rng = new SplitMix64(2026);
            for (var t = 0; t < 300; t++)
            {
                var n = rng.NextInt(0, 12);
                var r = rng.NextInt(1, 9);
                list.Add(Enumerable.Range(0, n).Select(_ => rng.NextInt(-r, r)).ToArray());
            }
            foreach (InputKind k in System.Enum.GetValues(typeof(InputKind))) list.Add(ArrayInputs.Make(k, 16, 5));
            return list;
        }

        /// <summary>アルゴリズムに合わせたケース：整列済みが前提なら小さい順にする。</summary>
        public static List<int[]> CasesFor(IArrayAlgorithm a, string variant = null) =>
            a is IGraphAlgorithm g ? GraphCases(g, variant ?? g.VariantIds[0])
            : a is IRecursionAlgorithm rec ? RecursionCases(rec, variant ?? rec.VariantIds[0])
            : a is IStringSearchAlgorithm str ? StringCases(str, variant ?? str.VariantIds[0])
            : a is IGridAlgorithm grid ? GridCases(grid, variant ?? grid.VariantIds[0])
            : a is IStructureAlgorithm st ? StructureCases(st) : Cases().Select(c => a.NeedsSortedInput ? c.OrderBy(v => v).ToArray() : c).ToList();

        /// <summary>再帰のケース：n = 0〜上限を 1 回ずつ、続けて呼ぶ（calls が足されていく）、と乱数。</summary>
        public static List<int[]> RecursionCases(IRecursionAlgorithm r, string variant)
        {
            var list = Enumerable.Range(0, r.MaxArg(variant) + 1).Select(n => new[] { StructureOps.Encode(r.RunCode(variant), n) }).ToList();
            list.Add(new[] { 3, 0, r.MaxArg(variant), 1 }.Select(n => StructureOps.Encode(r.RunCode(variant), n)).ToArray());
            var rng = new SplitMix64(6060);
            for (var t = 0; t < 60; t++) list.Add(r.RandomOps(rng, 0, variant));
            return list;
        }

        /// <summary>
        /// 表で見せる教材のケース（書き方ごと）：貪欲法が最少にならない硬貨・払えない金額・0 を払う・続けて払う、
        /// 重なる予定・予定が無い・続けて 2 回選ぶ、容量 0・品物が入らない・最大の大きさ、盤の大きさ 1〜6 と続けて呼ぶ、と乱数。
        /// </summary>
        public static List<int[]> GridCases(IGridAlgorithm g, string variant)
        {
            int E(int code, int a = 0, int b = 0) => StructureOps.Encode(code, a, b);
            int[] Coins(int x, params int[] cs) => cs.Select(c => E(1, c)).Append(E(2, x)).ToArray();
            int[] Tasks(params int[] ab) => Enumerable.Range(0, ab.Length / 2).Select(k => E(3, ab[2 * k], ab[2 * k + 1])).Append(E(4)).ToArray();
            int[] Items(int cap, params int[] wv) => Enumerable.Range(0, wv.Length / 2).Select(k => E(3, wv[2 * k], wv[2 * k + 1])).Append(E(4, cap)).ToArray();
            var list = new List<int[]>();
            if (g is IMapAlgorithm map)
            {
                // 地図：壁なし・回り込む壁・道が無い（ゴールを囲む）・スタートの隣がゴール・続けて 2 回 search・最初のスタートとゴールのまま、と乱数
                int[] Map(int sx, int sy, int gx, int gy, params int[] w) =>
                    new[] { E(1, sx, sy), E(2, gx, gy) }.Concat(Enumerable.Range(0, w.Length / 2).Select(k => E(3, w[2 * k], w[2 * k + 1]))).Append(E(4)).ToArray();
                list.Add(Map(1, 1, 6, 4));
                list.Add(Map(0, 2, 7, 2, 4, 0, 4, 1, 4, 2, 4, 3, 4, 4));
                list.Add(Map(7, 2, 1, 0, 2, 0, 1, 1, 7, 1));
                list.Add(Map(0, 0, 7, 5, 6, 5, 7, 4));
                list.Add(Map(3, 3, 4, 3));
                list.Add(new[] { E(4) });
                list.Add(Map(0, 0, 5, 0, 2, 0, 2, 1).Concat(new[] { E(3, 3, 3), E(1, 6, 5), E(4) }).ToArray());
                var mr = new SplitMix64(8282UL);
                for (var t = 0; t < 40; t++) list.Add(g.RandomOps(mr, 0, variant));
                return list;
            }
            if (variant == "coin")
            {
                list.Add(Coins(6, 1, 3, 4));
                list.Add(Coins(18, 1, 5, 10));
                list.Add(Coins(7, 3, 5));
                list.Add(Coins(0, 2));
                list.Add(Coins(20, 4));
                list.Add(Coins(19, 1, 2, 7, 20));
                list.Add(Coins(1, 2, 3));
                list.Add(Coins(6, 1, 3, 4).Append(E(2, 20)).Append(E(2, 2)).ToArray());
            }
            else if (variant == "interval")
            {
                list.Add(Tasks(0, 6, 1, 3, 3, 5, 5, 8, 6, 9));
                list.Add(Tasks());
                list.Add(Tasks(0, 12));
                list.Add(Tasks(2, 4, 2, 4, 2, 4));
                list.Add(Tasks(0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6));
                list.Add(Tasks(5, 7, 0, 3, 3, 5, 1, 12, 7, 11, 0, 2));
                list.Add(Tasks(1, 3, 2, 5).Append(E(3, 6, 7)).Append(E(4)).ToArray());
            }
            else if (variant == "knap")
            {
                list.Add(Items(5, 2, 3, 3, 4, 4, 5, 5, 6));
                list.Add(Items(0, 1, 5));
                list.Add(Items(3, 4, 9, 6, 2));
                list.Add(Items(10, 6, 30, 5, 20, 4, 19, 3, 12, 2, 9));
                list.Add(Items(10, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1));
                list.Add(Items(4, 2, 3, 2, 4).Append(E(4, 2)).ToArray());
            }
            else
            {
                for (var n = 1; n <= 6; n++) list.Add(new[] { E(1, n) });
                list.Add(new[] { E(1, 4), E(1, 3), E(1, 5) });
            }
            var rng = new SplitMix64(variant == "all" ? 8181UL : 8080UL);
            for (var t = 0; t < (variant == "all" ? 12 : 150); t++) list.Add(g.RandomOps(rng, 0, variant));
            return list;
        }

        /// <summary>
        /// 文字列の探索のケース：P が T より長い・1 文字・T 全体・重なる現れ方・fail が大きく戻る並び・最長の T、
        /// 探した後に文字を足して 2 回目を探す、と乱数。
        /// </summary>
        public static List<int[]> StringCases(IStringSearchAlgorithm g, string variant)
        {
            int[] O(string t, string p) => new StringSpec { Text = t, Pattern = p }.ToOps(g, variant);
            var list = new List<int[]>
            {
                O("", "a"), O("ab", "abc"), O("a", "a"), O("abc", "c"), O("aaaaaaaaaaaaaaaa", "a"), O("aaaaaaaaaaaaaaaa", "aaaaaa"),
                O("abababa", "aba"), O("abababcab", "ababc"), O("aaaaaaaab", "aaab"), O("abcabcabcabcabca", "abcabc"),
                O("aabaabaaabaabaaa", "aabaaa"), O("abacabab", "abab"), O("cbacbacbcbacbacb", "acbacb"), O("bbbbbbbb", "a"),
            };
            var twice = O("abab", "ab").ToList();
            twice.Add(StructureOps.Encode(1, 97));
            twice.Add(StructureOps.Encode(1, 98));
            twice.Add(StructureOps.Encode(2, 97));
            twice.Add(StructureOps.Encode(g.RunCode(variant)));
            list.Add(twice.ToArray());
            var rng = new SplitMix64(7070);
            for (var t = 0; t < 250; t++) list.Add(g.RandomOps(rng, 0, variant));
            return list;
        }

        /// <summary>
        /// グラフのケース（書き方ごと。最小全域木はプリム法とクラスカル法で実行の操作が違う）：頂点 1 個・つながっていない・一方通行・
        /// 同じ距離（番号の小さい方を先に選ぶ）・頂点 8 個のすべての組に辺・作り直し・2 回続けて実行、と乱数のグラフ。
        /// </summary>
        public static List<int[]> GraphCases(IGraphAlgorithm g, string variant)
        {
            GraphSpec G(int n, bool dir, int s, params (int u, int v, int w)[] edges)
            {
                var spec = new GraphSpec { N = n, Directed = dir && g.AllowsDirected, Source = s };
                foreach (var (u, v, w) in edges)
                {
                    spec.W[u, v] = w;
                    if (!spec.Directed) spec.W[v, u] = w;
                }
                return spec;
            }
            var complete = G(8, false, 0, Enumerable.Range(0, 8).SelectMany(u => Enumerable.Range(u + 1, 7 - u).Select(v => (u, v, (u * 3 + v * 5) % 9 + 1))).ToArray());
            var specs = new List<GraphSpec>
            {
                G(1, false, 0),
                G(2, false, 1),
                G(4, false, 0, (0, 1, 3), (2, 3, 1)),
                G(4, true, 0, (1, 0, 2), (0, 2, 4), (2, 1, 1), (3, 0, 5)),
                G(4, false, 0, (0, 1, 2), (0, 2, 2), (1, 3, 1), (2, 3, 1)),
                G(5, false, 4, (0, 1, 1), (1, 2, 1), (2, 3, 1), (3, 4, 1)),
                G(6, false, 2, (0, 1, 7), (0, 2, 9), (0, 5, 4), (1, 2, 6), (1, 3, 8), (2, 3, 1), (2, 5, 2), (3, 4, 6), (4, 5, 9)),
                complete,
                G(8, true, 7, Enumerable.Range(0, 7).Select(v => (v + 1, v, v + 1)).ToArray()),
            };
            var list = specs.Select(x => x.ToOps(g, variant)).ToList();
            // 作り直し（init をもう一度）と、同じグラフで 2 回続けて実行
            list.Add(specs[6].ToOps(g, variant).Concat(specs[2].ToOps(g, variant)).ToArray());
            var twice = complete.ToOps(g, variant);
            list.Add(twice.Concat(new[] { twice[twice.Length - 1] }).ToArray());
            var rng = new SplitMix64(5150);
            for (var t = 0; t < 250; t++) list.Add(g.RandomOps(rng, 0, variant));
            return list;
        }

        /// <summary>データ構造のケース：決まった境目の操作（あふれ・空からの取り出し・一周など）と、乱数の操作の並び。</summary>
        public static List<int[]> StructureCases(IStructureAlgorithm st)
        {
            int[] P(params string[] ops) => ops.Select(o => StructureOps.Parse(st, o)).ToArray();
            var list = new List<int[]> { new int[0] };
            switch (st.Id)
            {
                case "info.ds.stack":
                    list.Add(P("pop"));
                    list.Add(Enumerable.Range(1, 9).Select(v => StructureOps.Parse(st, "push " + v)).Concat(P("pop", "pop")).ToArray());
                    break;
                case "info.ds.queue":
                    list.Add(P("dequeue"));
                    list.Add(P("enqueue 1", "enqueue 2", "enqueue 3", "enqueue 4", "enqueue 5", "enqueue 6", "enqueue 7", "dequeue", "dequeue", "dequeue",
                        "enqueue 8", "enqueue 9", "enqueue 1", "dequeue", "dequeue", "dequeue", "dequeue", "dequeue", "dequeue", "dequeue"));
                    break;
                case "info.ds.array":
                    list.Add(P("get 0", "delete_at 0", "insert_at 1, 5"));
                    list.Add(Enumerable.Range(0, 9).Select(v => StructureOps.Parse(st, "insert_at 0, " + (v + 1))).Concat(P("get 7", "get 8", "delete_at 3", "delete_at 6", "insert_at 7, 2")).ToArray());
                    break;
                case "info.ds.list":
                    list.Add(P("remove_value 3", "find 3", "add_last 4", "add_first 2", "add_last 6", "remove_value 2", "remove_value 6", "find 4", "remove_value 4", "find 4"));
                    break;
                case "info.ds.hash":
                    list.Add(P("search 3", "insert 3", "insert 10", "insert 17", "search 17", "insert 6", "insert 13", "search 20", "search 13"));
                    list.Add(Enumerable.Range(1, 8).Select(v => StructureOps.Parse(st, "insert " + (v * 7))).Concat(P("search 0", "search 49", "search 1")).ToArray());
                    break;
                case "info.tree.bst":
                    // 子が 0・1・2 つのノード、根、右の子がそのまま最小のとき、一直線の木、同じ値
                    list.Add(P("remove_value 5", "search 5", "insert 5", "insert 5", "insert 3", "insert 8", "insert 2", "insert 4", "insert 7", "insert 9", "insert 6",
                        "remove_value 2", "remove_value 3", "remove_value 5", "remove_value 8", "search 6", "remove_value 6", "remove_value 7", "remove_value 9", "remove_value 4", "search 4"));
                    list.Add(Enumerable.Range(1, 15).Select(v => StructureOps.Parse(st, "insert " + v)).Concat(P("search 15", "remove_value 1", "remove_value 15", "search 14")).ToArray());
                    break;
                case "info.tree.binary":
                    list.Add(P("count", "height", "add_left 1, 2", "set_root 1", "set_root 2", "add_left 1, 2", "add_left 1, 3", "add_right 1, 3", "add_right 9, 4",
                        "add_left 3, 4", "add_right 4, 5", "add_left 2, 6", "count", "height", "add_right 2, 7", "count", "height"));
                    list.Add(new[] { StructureOps.Parse(st, "set_root 1") }.Concat(Enumerable.Range(1, 14).Select(v => StructureOps.Parse(st, "add_right " + v + ", " + (v + 1))))
                        .Concat(P("count", "height", "add_left 30, 16")).ToArray());
                    break;
                case "info.tree.traverse":
                    list.Add(P("walk", "add 5", "walk", "add 5", "add 3", "add 8", "add 1", "add 4", "add 9", "add 7", "walk", "walk"));
                    list.Add(Enumerable.Range(1, 15).Select(v => StructureOps.Parse(st, "add " + (16 - v))).Concat(P("walk")).ToArray());
                    break;
                case "info.tree.heap":
                    list.Add(P("pop_min", "insert 4", "pop_min", "pop_min", "insert 2", "insert 2", "insert 1", "pop_min", "pop_min", "pop_min"));
                    list.Add(Enumerable.Range(1, 16).Select(v => StructureOps.Parse(st, "insert " + (20 - v))).Concat(Enumerable.Range(0, 17).Select(_ => StructureOps.Parse(st, "pop_min"))).ToArray());
                    break;
            }
            var rng = new SplitMix64(9090);
            for (var t = 0; t < 250; t++) list.Add(st.RandomOps(rng, rng.NextInt(1, 18), st.VariantIds[0]));
            return list;
        }

        /// <summary>データ構造：エンジンの記録から、C の harness の出力と同じ形の行を作る（記録の行・ret・end）。</summary>
        public static List<string> ExpectedStructure(IStructureAlgorithm st, string variant, Trace t, CCode code)
        {
            var lines = new List<string>();
            for (var k = 0; k < t.Length; k++)
            {
                var e = t.Events[k];
                if (e.LineId != null)
                {
                    var mark = code.Mark(e.LineId);
                    Assert.IsNotNull(mark, "エンジンの行の印 " + e.LineId + " がコードに無い");
                    lines.Add("@" + e.LineId + string.Concat(mark.Vars.Select(v => " " + v + "=" + e.Vars[v])) + " |" + st.Dump(t.StateAt(k), variant));
                }
                if (e.Kind == EventKind.Return) lines.Add("ret " + e.Result);
            }
            lines.Add("end |" + st.Dump(t.Final, variant));
            return lines;
        }

        /// <summary>ケースごとの探す値：配列にある値と無い値を交互に（決まった選び方）。</summary>
        public static List<int> TargetsFor(IReadOnlyList<int[]> cases) =>
            cases.Select((c, i) => i % 2 == 0 && c.Length > 0 ? c[(i / 2) % c.Length] : 100 + i % 7 - (i % 3 == 0 ? 210 : 0)).ToList();

        /// <summary>エンジンの記録から、C の記録用の出力と同じ形の行を作る（印のある処理だけ。値は処理の直前の状態）。</summary>
        public static List<string> Expected(Trace t, CCode code, bool returns = false)
        {
            var lines = new List<string>();
            for (var k = 0; k < t.Length; k++)
            {
                var e = t.Events[k];
                if (e.LineId == null) continue;
                var mark = code.Mark(e.LineId);
                Assert.IsNotNull(mark, "エンジンの行の印 " + e.LineId + " がコードに無い");
                var before = t.StateAt(k);
                lines.Add("@" + e.LineId + string.Concat(mark.Vars.Select(v => " " + v + "=" + e.Vars[v])) + " |" +
                          string.Concat(before.Values.Select(x => " " + x)));
            }
            if (returns) lines.Add("ret " + t.ReturnValue().Value);
            lines.Add("end |" + string.Concat(t.Final.Values.Select(x => " " + x)));
            return lines;
        }

        [TestCaseSource(nameof(AlgorithmVariants))]
        public void 表示するCのコードを実行した処理の列は_エンジンの処理の列と完全に一致する(string algorithmId, string variant)
        {
            Gcc.RequireOrIgnore();
            var algorithm = AlgorithmCatalog.Get(algorithmId);
            var v = Content(algorithm).Variant(variant);
            var code = LoadCode(algorithmId, v.CodeFile);
            if (algorithm is IStructureAlgorithm st)
            {
                var graph = algorithm is IGraphAlgorithm;
                // データ構造：記録用の文を入れたコード ＋ テスト用の main（操作を読んで関数を呼ぶ）
                Assert.IsNotNull(v.Harness, algorithmId + " の変種 " + variant + " に harness が無い");
                var program = code.Instrumented(false) + "\n" + File.ReadAllText(Path.Combine(Dir(algorithmId), v.Harness));
                var opCases = CasesFor(algorithm, variant);
                var got = Gcc.RunProgram(program, opCases, graph);
                Assert.AreEqual(opCases.Count, got.Count);
                for (var c = 0; c < opCases.Count; c++)
                    CollectionAssert.AreEqual(ExpectedStructure(st, variant, algorithm.Run(opCases[c], variant), code), got[c],
                        algorithmId + " " + variant + " 操作 " + StructureOps.FormatAll(st, opCases[c]));
                return;
            }
            var cases = CasesFor(algorithm);
            var targets = TargetsFor(cases);
            var actual = Gcc.RunSort(code.Instrumented(), cases, true, v.Entry, algorithm.ReturnsValue, algorithm.UsesTarget ? targets : null);
            Assert.AreEqual(cases.Count, actual.Count);
            for (var c = 0; c < cases.Count; c++)
                CollectionAssert.AreEqual(Expected(algorithm.Run(cases[c], variant, targets[c]), code, algorithm.ReturnsValue), actual[c],
                    algorithmId + " " + variant + " 入力 [" + string.Join(", ", cases[c]) + "]" + (algorithm.UsesTarget ? " x = " + targets[c] : ""));
        }

        [TestCaseSource(nameof(AlgorithmVariants))]
        public void エンジンの行の印はすべてコードにあり_コードの印もすべてエンジンが使う(string algorithmId, string variant)
        {
            var algorithm = AlgorithmCatalog.Get(algorithmId);
            var code = LoadCode(algorithmId, Content(algorithm).Variant(variant).CodeFile);
            var cases = CasesFor(algorithm, variant);
            var targets = TargetsFor(cases);
            var used = cases.SelectMany((c, i) => algorithm.Run(c, variant, targets[i]).Events).Where(e => e.LineId != null).Select(e => e.LineId).Distinct();
            CollectionAssert.AreEquivalent(code.Marks.Select(m => m.Id), used);
            Assert.IsFalse(code.Lines.Any(l => l.Contains("/*@")), "表示する行に印が残らない");
        }

        [Test]
        public void エンジンの一覧と教材データの変種は一対一()
        {
            foreach (var a in AlgorithmCatalog.All)
                CollectionAssert.AreEquivalent(a.VariantIds, Content(a).Variants.Select(v => v.Id), a.Id);
        }
    }
}
