using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using static ILW.Algo.Core.AlgoArgs;

namespace ILW.Algo.Structures
{
    /// <summary>
    /// データ構造の教材の記録を作る手伝い：操作ごとに Pass（始まり）と Return（返す値）を付け、状態（値・空のマス・つながり・名前の付いた位置）を追う。
    /// 処理の順番と行の印は、表示する C のコードと一対一（gcc で実行して一致をテストしている）。
    /// </summary>
    internal sealed class Recorder
    {
        public readonly List<AlgoEvent> Events = new List<AlgoEvent>();
        public readonly int[] Values;
        public readonly bool[] Used;
        public readonly int[] Next;
        public readonly Dictionary<string, int> Ptr = new Dictionary<string, int>();

        public Recorder(int capacity, bool linked)
        {
            Values = new int[capacity];
            Used = new bool[capacity];
            Next = linked ? Enumerable.Repeat(-1, capacity).ToArray() : null;
        }

        public void Add(AlgoEvent e) => Events.Add(e);

        public void Write(int cell, int value, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args, int from = -1)
        {
            Events.Add(new AlgoEvent(EventKind.Write, cell, from, value, line, vars, key, args));
            Values[cell] = value;
            Used[cell] = true;
        }

        public void Erase(int cell, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Erase, cell, lineId: line, vars: vars, textKey: key, textArgs: args));
            Used[cell] = false;
            if (Next != null) Next[cell] = -1;
        }

        public void Link(int node, int to, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Link, node, to, lineId: line, vars: vars, textKey: key, textArgs: args));
            Next[node] = to;
        }

        public void Point(string name, int at, string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args)
        {
            Events.Add(new AlgoEvent(EventKind.Point, at, lineId: line, vars: vars, textKey: key, textArgs: args, name: name));
            Ptr[name] = at;
        }

        public void Step(string line, IReadOnlyDictionary<string, int> vars, string key, IReadOnlyDictionary<string, string> args) =>
            Events.Add(new AlgoEvent(EventKind.Step, lineId: line, vars: vars, textKey: key, textArgs: args));

        public void Return(int value, string op, string line = null, IReadOnlyDictionary<string, int> vars = null) =>
            Events.Add(new AlgoEvent(EventKind.Return, result: value, lineId: line, vars: vars, textKey: "ret",
                textArgs: T("op", op, "r", value.ToString(System.Globalization.CultureInfo.InvariantCulture))));

        public Trace Build(ArrayState initial) => new Trace(initial, Events);
    }

    // ==================================================================== 配列

    /// <summary>配列：a[0]〜a[n−1] に値を並べて持つ。読み出し（get）は O(1)、途中への追加・削除は後ろの値をずらすので O(n)。</summary>
    public sealed class ArrayList : StructureBase, IStructureAlgorithm
    {
        public const string Id = "info.ds.array";
        public const int Cap = 8;
        private static readonly string[] CheckArgs = { "i", "n", "cap" };
        public static readonly ArrayList Instance = new ArrayList();

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "basic" };
        public int Capacity => Cap;
        public bool UsesLinks(string variantId) => false;
        public string ArrayName(string variantId) => "a";
        public IReadOnlyList<(string label, string pointer)> Chains(string variantId) => NoChains;
        internal static readonly (string, string)[] NoChains = new (string, string)[0];
        public IReadOnlyList<string> PointerNames { get; } = new[] { "n" };
        public IReadOnlyList<StructureOp> Operations { get; } = new[]
        {
            new StructureOp(1, "get", "読み出す", "i"), new StructureOp(2, "insert_at", "途中に入れる", "i", "x"), new StructureOp(3, "delete_at", "消す", "i"),
        };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("check_yes", "check_no"), ("icheck_yes", "icheck_no"), ("dcheck_yes", "dcheck_no") };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["start"] = new string[0], ["op"] = new[] { "k", "op" }, ["ret"] = new[] { "op", "r" },
            ["check_yes"] = CheckArgs, ["check_no"] = CheckArgs, ["icheck_yes"] = CheckArgs, ["icheck_no"] = CheckArgs,
            ["dcheck_yes"] = CheckArgs, ["dcheck_no"] = CheckArgs,
            ["shift_yes"] = new[] { "k", "i" }, ["shift_no"] = new[] { "k", "i" },
            ["move"] = new[] { "k", "k1", "v" },
            ["put"] = new[] { "i", "v" }, ["n_up"] = new[] { "n" },
            ["dshift_yes"] = new[] { "k", "n1" }, ["dshift_no"] = new[] { "k", "n1" },
            ["dmove"] = new[] { "k", "k1", "v" },
            ["n_down"] = new[] { "n" }, ["clear"] = new[] { "p" },
        };

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            Check(variantId);
            var r = new Recorder(Cap, false);
            var n = 0;
            r.Ptr["n"] = 0;
            for (var k = 0; k < input.Count; k++)
            {
                var (code, i, x) = StructureOps.Decode(input[k]);
                var opText = StructureOps.Format(this, input[k]);
                r.Add(new AlgoEvent(EventKind.Pass, k, textKey: "op", textArgs: T("k", S(k + 1), "op", opText)));
                var ca = T("i", S(i), "n", S(n), "cap", S(Cap));
                switch (code)
                {
                    case 1:
                    {
                        var bad = i < 0 || i >= n;
                        r.Step("check", V("i", i, "n", n), bad ? "check_yes" : "check_no", ca);
                        if (bad) { r.Return(-1, opText); break; }
                        r.Return(r.Values[i], opText, "read", V("i", i));
                        break;
                    }
                    case 2:
                    {
                        var bad = n == Cap || i < 0 || i > n;
                        r.Step("icheck", V("i", i, "n", n), bad ? "icheck_yes" : "icheck_no", ca);
                        if (bad) { r.Return(0, opText); break; }
                        for (var j = n; ; j--)
                        {
                            var go = j > i;
                            r.Step("shift", V("k", j), go ? "shift_yes" : "shift_no", T("k", S(j), "i", S(i)));
                            if (!go) break;
                            r.Write(j, r.Values[j - 1], "move", V("k", j), "move", T("k", S(j), "k1", S(j - 1), "v", S(r.Values[j - 1])), j - 1);
                        }
                        r.Write(i, x, "put", V("i", i), "put", T("i", S(i), "v", S(x)));
                        n++;
                        r.Point("n", n, null, null, "n_up", T("n", S(n)));
                        r.Return(1, opText);
                        break;
                    }
                    case 3:
                    {
                        var bad = i < 0 || i >= n;
                        r.Step("dcheck", V("i", i, "n", n), bad ? "dcheck_yes" : "dcheck_no", ca);
                        if (bad) { r.Return(0, opText); break; }
                        for (var j = i; ; j++)
                        {
                            var go = j < n - 1;
                            r.Step("dshift", V("k", j), go ? "dshift_yes" : "dshift_no", T("k", S(j), "n1", S(n - 1)));
                            if (!go) break;
                            r.Write(j, r.Values[j + 1], "dmove", V("k", j), "dmove", T("k", S(j), "k1", S(j + 1), "v", S(r.Values[j + 1])), j + 1);
                        }
                        n--;
                        r.Point("n", n, null, null, "n_down", T("n", S(n)));
                        r.Erase(n, null, null, "clear", T("p", S(n)));
                        r.Return(1, opText);
                        break;
                    }
                    default: throw new ArgumentException("操作の種類 " + code + " は無い。");
                }
            }
            return r.Build(ArrayState.EmptyCells(Cap, false, new Dictionary<string, int> { ["n"] = 0 }));
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var t = Run(input, variantId);
            return (t.Totals.Comparisons, t.Totals.Swaps, t.Final.Values.ToArray());
        }

        private static int N(ArrayState s) => s.Pointers["n"];
        public string Dump(ArrayState s, string v) => string.Concat(Enumerable.Range(0, N(s)).Select(k => " " + S(s[k])));
        public string Show(ArrayState s, string v) => "[" + string.Join(", ", Enumerable.Range(0, N(s)).Select(k => S(s[k]))) + "]";

        public int[] RandomOps(SplitMix64 rng, int count, string variantId)
        {
            var ops = new List<int>();
            var n = 0;
            for (var k = 0; k < count; k++)
            {
                var c = rng.NextInt(1, 10);
                // 位置はときどき範囲の外（n や n＋1）にもして、失敗する操作も出す
                if (c <= 5)
                {
                    var i = rng.NextInt(0, n + (c == 5 ? 1 : 0));
                    ops.Add(StructureOps.Encode(2, i, rng.NextInt(1, 9)));
                    if (n < Cap && i <= n) n++;
                }
                else if (c <= 7) ops.Add(StructureOps.Encode(1, rng.NextInt(0, n)));
                else
                {
                    var i = rng.NextInt(0, n);
                    ops.Add(StructureOps.Encode(3, i));
                    if (i < n) n--;
                }
            }
            return ops.ToArray();
        }

        internal static void Check(string variantId)
        {
            if (variantId != "basic") throw new ArgumentException("変種 " + variantId + " は無い（basic）。");
        }
    }

    // ==================================================================== スタック

    /// <summary>スタック：後に入れた値から取り出す（LIFO）。配列 stack と、入っている数 top で作る。push・pop はどちらも O(1)。</summary>
    public sealed class Stack : StructureBase, IStructureAlgorithm
    {
        public const string Id = "info.ds.stack";
        public const int Cap = 8;
        private static readonly string[] CheckArgs = { "top", "cap" };
        public static readonly Stack Instance = new Stack();

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "basic" };
        public int Capacity => Cap;
        public bool UsesLinks(string variantId) => false;
        public string ArrayName(string variantId) => "stack";
        public IReadOnlyList<(string label, string pointer)> Chains(string variantId) => ArrayList.NoChains;
        public IReadOnlyList<string> PointerNames { get; } = new[] { "top" };
        public IReadOnlyList<StructureOp> Operations { get; } = new[] { new StructureOp(1, "push", "入れる", "x"), new StructureOp(2, "pop", "取り出す") };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("full_yes", "full_no"), ("empty_yes", "empty_no") };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["start"] = new string[0], ["op"] = new[] { "k", "op" }, ["ret"] = new[] { "op", "r" },
            ["full_yes"] = CheckArgs, ["full_no"] = CheckArgs, ["empty_yes"] = CheckArgs, ["empty_no"] = CheckArgs,
            ["put"] = new[] { "top", "v" }, ["top_up"] = new[] { "top" }, ["top_down"] = new[] { "top" }, ["take"] = new[] { "top", "v" },
        };

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            ArrayList.Check(variantId);
            var r = new Recorder(Cap, false);
            var top = 0;
            for (var k = 0; k < input.Count; k++)
            {
                var (code, x, _) = StructureOps.Decode(input[k]);
                var opText = StructureOps.Format(this, input[k]);
                r.Add(new AlgoEvent(EventKind.Pass, k, textKey: "op", textArgs: T("k", S(k + 1), "op", opText)));
                if (code == 1)
                {
                    var full = top == Cap;
                    r.Step("full", V("top", top), full ? "full_yes" : "full_no", T("top", S(top), "cap", S(Cap)));
                    if (full) { r.Return(0, opText); continue; }
                    r.Write(top, x, "put", V("top", top), "put", T("top", S(top), "v", S(x)));
                    top++;
                    r.Point("top", top, null, null, "top_up", T("top", S(top)));
                    r.Return(1, opText);
                }
                else if (code == 2)
                {
                    var empty = top == 0;
                    r.Step("empty", V("top", top), empty ? "empty_yes" : "empty_no", T("top", S(top), "cap", S(Cap)));
                    if (empty) { r.Return(-1, opText); continue; }
                    top--;
                    r.Point("top", top, null, null, "top_down", T("top", S(top)));
                    var v = r.Values[top];
                    r.Erase(top, null, null, "take", T("top", S(top), "v", S(v)));
                    r.Return(v, opText, "get", V("top", top));
                }
                else throw new ArgumentException("操作の種類 " + code + " は無い。");
            }
            return r.Build(ArrayState.EmptyCells(Cap, false, new Dictionary<string, int> { ["top"] = 0 }));
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var t = Run(input, variantId);
            return (t.Totals.Comparisons, t.Totals.Swaps, t.Final.Values.ToArray());
        }

        public string Dump(ArrayState s, string v) => string.Concat(Enumerable.Range(0, s.Pointers["top"]).Select(k => " " + S(s[k])));
        public string Show(ArrayState s, string v) => "[" + string.Join(", ", Enumerable.Range(0, s.Pointers["top"]).Select(k => S(s[k]))) + "]（右が上）";

        public int[] RandomOps(SplitMix64 rng, int count, string variantId) =>
            Enumerable.Range(0, count).Select(_ => rng.NextInt(1, 10) <= 6 ? StructureOps.Encode(1, rng.NextInt(1, 9)) : StructureOps.Encode(2)).ToArray();
    }

    // ==================================================================== キュー

    /// <summary>
    /// キュー（リングバッファ）：先に入れた値から取り出す（FIFO）。先頭の位置 head と入っている数 count を持ち、
    /// 次に入れる位置は (head + count) % CAP。配列の終わりの次は先頭に戻って使う。enqueue・dequeue はどちらも O(1)。
    /// </summary>
    public sealed class Queue : StructureBase, IStructureAlgorithm
    {
        public const string Id = "info.ds.queue";
        public const int Cap = 6;
        private static readonly string[] CheckArgs = { "count", "cap", "head" };
        public static readonly Queue Instance = new Queue();

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "basic" };
        public int Capacity => Cap;
        public bool UsesLinks(string variantId) => false;
        public string ArrayName(string variantId) => "queue";
        public IReadOnlyList<(string label, string pointer)> Chains(string variantId) => ArrayList.NoChains;
        public IReadOnlyList<string> PointerNames { get; } = new[] { "head" };
        public IReadOnlyList<StructureOp> Operations { get; } = new[] { new StructureOp(1, "enqueue", "入れる", "x"), new StructureOp(2, "dequeue", "取り出す") };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("full_yes", "full_no"), ("empty_yes", "empty_no") };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["start"] = new string[0], ["op"] = new[] { "k", "op" }, ["ret"] = new[] { "op", "r" },
            ["full_yes"] = CheckArgs, ["full_no"] = CheckArgs, ["empty_yes"] = CheckArgs, ["empty_no"] = CheckArgs,
            ["put"] = new[] { "p", "head", "count", "v" }, ["count_up"] = new[] { "count" },
            ["take"] = new[] { "head", "v" }, ["head_move"] = new[] { "head" }, ["count_down"] = new[] { "count" },
        };

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            ArrayList.Check(variantId);
            var r = new Recorder(Cap, false);
            int head = 0, count = 0;
            for (var k = 0; k < input.Count; k++)
            {
                var (code, x, _) = StructureOps.Decode(input[k]);
                var opText = StructureOps.Format(this, input[k]);
                r.Add(new AlgoEvent(EventKind.Pass, k, textKey: "op", textArgs: T("k", S(k + 1), "op", opText)));
                var ca = T("count", S(count), "cap", S(Cap), "head", S(head));
                if (code == 1)
                {
                    var full = count == Cap;
                    r.Step("full", V("count", count), full ? "full_yes" : "full_no", ca);
                    if (full) { r.Return(0, opText); continue; }
                    var p = (head + count) % Cap;
                    r.Write(p, x, "put", V("head", head, "count", count), "put", T("p", S(p), "head", S(head), "count", S(count), "v", S(x)));
                    count++;
                    r.Point("count", count, null, null, "count_up", T("count", S(count)));
                    r.Return(1, opText);
                }
                else if (code == 2)
                {
                    var empty = count == 0;
                    r.Step("empty", V("count", count), empty ? "empty_yes" : "empty_no", ca);
                    if (empty) { r.Return(-1, opText); continue; }
                    var v = r.Values[head];
                    r.Erase(head, "get", V("head", head), "take", T("head", S(head), "v", S(v)));
                    head = (head + 1) % Cap;
                    r.Point("head", head, null, null, "head_move", T("head", S(head)));
                    count--;
                    r.Point("count", count, null, null, "count_down", T("count", S(count)));
                    r.Return(v, opText);
                }
                else throw new ArgumentException("操作の種類 " + code + " は無い。");
            }
            return r.Build(ArrayState.EmptyCells(Cap, false, new Dictionary<string, int> { ["head"] = 0, ["count"] = 0 }));
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var t = Run(input, variantId);
            return (t.Totals.Comparisons, t.Totals.Swaps, t.Final.Values.ToArray());
        }

        private static IEnumerable<int> Items(ArrayState s) =>
            Enumerable.Range(0, s.Pointers["count"]).Select(k => s[(s.Pointers["head"] + k) % Cap]);

        public string Dump(ArrayState s, string v) => string.Concat(Items(s).Select(x => " " + S(x)));
        public string Show(ArrayState s, string v) => "[" + string.Join(", ", Items(s).Select(S)) + "]（左が先頭）";

        public int[] RandomOps(SplitMix64 rng, int count, string variantId) =>
            Enumerable.Range(0, count).Select(_ => rng.NextInt(1, 10) <= 6 ? StructureOps.Encode(1, rng.NextInt(1, 9)) : StructureOps.Encode(2)).ToArray();
    }

    // ==================================================================== 連結リスト

    /// <summary>
    /// 連結リスト：ノード（値と、次のノードへのポインタ next）をつなぐ。head は先頭のノード（無ければ NULL）。
    /// ノードは malloc で作り free で返す。ノードが記憶のどこに作られるかは決まっていないので、表示はつながりの順だけを表す。
    /// </summary>
    public sealed class LinkedList : StructureBase, IStructureAlgorithm
    {
        public const string Id = "info.ds.list";
        public const int Pool = 12;
        private static readonly string[] EqArgs = { "v", "x" };
        public static readonly LinkedList Instance = new LinkedList();

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "basic" };
        public int Capacity => Pool;
        public bool UsesLinks(string variantId) => true;
        public string ArrayName(string variantId) => "node";
        public IReadOnlyList<(string label, string pointer)> Chains(string variantId) => new[] { ("head", "head") };
        public IReadOnlyList<string> PointerNames { get; } = new[] { "head", "p", "q", "prev" };
        public IReadOnlyList<StructureOp> Operations { get; } = new[]
        {
            new StructureOp(1, "add_first", "先頭に足す", "x"), new StructureOp(2, "add_last", "末尾に足す", "x"),
            new StructureOp(3, "find", "探す", "x"), new StructureOp(4, "remove_value", "消す", "x"),
        };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("eq_yes", "eq_no"), ("req_yes", "req_no") };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["start"] = new string[0], ["op"] = new[] { "k", "op" }, ["ret"] = new[] { "op", "r" },
            ["alloc"] = new[] { "x" }, ["link"] = new[] { "to" }, ["sethead"] = new string[0],
            ["empty_yes"] = new string[0], ["empty_no"] = new string[0], ["sethead_empty"] = new string[0],
            ["q_start"] = new[] { "v" }, ["walk_yes"] = new[] { "v" }, ["walk_no"] = new[] { "v" }, ["q_move"] = new[] { "v" }, ["linklast"] = new[] { "v" },
            ["scan_yes"] = new[] { "i", "v" }, ["scan_no"] = new[] { "i" },
            ["eq_yes"] = EqArgs, ["eq_no"] = EqArgs, ["req_yes"] = EqArgs, ["req_no"] = EqArgs,
            ["prev_start"] = new string[0], ["rscan_yes"] = new[] { "v" }, ["rscan_no"] = new string[0],
            ["unhead"] = new[] { "to" }, ["unlink"] = new[] { "pv", "to" }, ["free"] = new[] { "v" }, ["prev_move"] = new[] { "v" },
        };

        /// <summary>ノード n の次（NULL は −1）を文字で。</summary>
        private static string NodeText(int[] values, int n) => n < 0 ? "NULL" : S(values[n]) + " のノード";

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            ArrayList.Check(variantId);
            var r = new Recorder(Pool, true);
            var head = -1;
            r.Ptr["head"] = -1;
            for (var k = 0; k < input.Count; k++)
            {
                var (code, x, _) = StructureOps.Decode(input[k]);
                var opText = StructureOps.Format(this, input[k]);
                r.Add(new AlgoEvent(EventKind.Pass, k, textKey: "op", textArgs: T("k", S(k + 1), "op", opText)));
                switch (code)
                {
                    case 1:
                    {
                        var p = FreeSlot(r.Used);
                        r.Write(p, x, "alloc", V("x", x), "alloc", T("x", S(x)));
                        r.Link(p, head, "link", null, "link", T("to", NodeText(r.Values, head)));
                        head = p;
                        r.Point("head", head, "sethead", null, "sethead", T());
                        r.Return(1, opText);
                        break;
                    }
                    case 2:
                    {
                        var p = FreeSlot(r.Used);
                        r.Write(p, x, "lalloc", V("x", x), "alloc", T("x", S(x)));
                        var empty = head < 0;
                        r.Step("empty", null, empty ? "empty_yes" : "empty_no", T());
                        if (empty)
                        {
                            head = p;
                            r.Point("head", head, null, null, "sethead_empty", T());
                            r.Return(1, opText);
                            break;
                        }
                        var q = head;
                        r.Point("q", q, null, null, "q_start", T("v", S(r.Values[q])));
                        while (true)
                        {
                            var go = r.Next[q] >= 0;
                            r.Step("walk", null, go ? "walk_yes" : "walk_no", T("v", S(r.Values[q])));
                            if (!go) break;
                            q = r.Next[q];
                            r.Point("q", q, null, null, "q_move", T("v", S(r.Values[q])));
                        }
                        r.Link(q, p, "linklast", null, "linklast", T("v", S(r.Values[q])));
                        r.Return(1, opText);
                        break;
                    }
                    case 3:
                    {
                        var i = 0;
                        var found = -1;
                        for (var p = head; ; p = r.Next[p])
                        {
                            r.Point("p", p, "scan", V("i", i), p >= 0 ? "scan_yes" : "scan_no", p >= 0 ? T("i", S(i), "v", S(r.Values[p])) : T("i", S(i)));
                            if (p < 0) break;
                            var eq = r.Values[p] == x;
                            r.Add(new AlgoEvent(EventKind.Compare, p, -1, Math.Sign(r.Values[p].CompareTo(x)), "cmp", V("i", i),
                                eq ? "eq_yes" : "eq_no", T("v", S(r.Values[p]), "x", S(x))));
                            if (eq) { found = i; break; }
                            i++;
                        }
                        r.Return(found, opText);
                        break;
                    }
                    case 4:
                    {
                        var prev = -1;
                        r.Point("prev", prev, null, null, "prev_start", T());
                        var removed = 0;
                        for (var p = head; ; p = r.Next[p])
                        {
                            r.Point("p", p, "rscan", null, p >= 0 ? "rscan_yes" : "rscan_no", p >= 0 ? T("v", S(r.Values[p])) : T());
                            if (p < 0) break;
                            var eq = r.Values[p] == x;
                            r.Add(new AlgoEvent(EventKind.Compare, p, -1, Math.Sign(r.Values[p].CompareTo(x)), "rcmp", null,
                                eq ? "req_yes" : "req_no", T("v", S(r.Values[p]), "x", S(x))));
                            if (eq)
                            {
                                var after = r.Next[p];
                                if (prev < 0)
                                {
                                    head = after;
                                    r.Point("head", head, "unhead", null, "unhead", T("to", NodeText(r.Values, after)));
                                }
                                else r.Link(prev, after, "unlink", null, "unlink", T("pv", S(r.Values[prev]), "to", NodeText(r.Values, after)));
                                var v = r.Values[p];
                                r.Erase(p, "free", null, "free", T("v", S(v)));
                                removed = 1;
                                break;
                            }
                            prev = p;
                            r.Point("prev", prev, null, null, "prev_move", T("v", S(r.Values[prev])));
                        }
                        r.Return(removed, opText);
                        break;
                    }
                    default: throw new ArgumentException("操作の種類 " + code + " は無い。");
                }
            }
            return r.Build(ArrayState.EmptyCells(Pool, true, new Dictionary<string, int> { ["head"] = -1 }));
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var t = Run(input, variantId);
            return (t.Totals.Comparisons, t.Totals.Swaps, t.Final.Values.ToArray());
        }

        /// <summary>head からつながりをたどった値（輪になっていたら例外：エンジンの誤り）。</summary>
        public static IEnumerable<int> Chain(ArrayState s, int start)
        {
            var seen = 0;
            for (var p = start; p >= 0; p = s.Next[p])
            {
                if (++seen > s.Count) throw new InvalidOperationException("つながりが輪になっている。");
                yield return p;
            }
        }

        public string Dump(ArrayState s, string v) => string.Concat(Chain(s, s.Pointers["head"]).Select(p => " " + S(s[p])));
        public string Show(ArrayState s, string v) => string.Concat(Chain(s, s.Pointers["head"]).Select(p => S(s[p]) + " → ")) + "NULL";

        public int[] RandomOps(SplitMix64 rng, int count, string variantId)
        {
            var ops = new List<int>();
            var values = new List<int>(); // 今つながっている値（消す操作が当たったかを正しく追う）
            for (var k = 0; k < count; k++)
            {
                var c = rng.NextInt(1, 10);
                if (values.Count >= Pool && c <= 5) c = 6; // ノードを置ける数を超えないように、探すにする
                // 探す・消す値は、半分ほどはリストにある値にする
                var x = values.Count > 0 && rng.NextInt(0, 1) == 0 ? values[rng.NextInt(0, values.Count - 1)] : rng.NextInt(1, 9);
                if (c <= 3) { ops.Add(StructureOps.Encode(1, x)); values.Insert(0, x); }
                else if (c <= 5) { ops.Add(StructureOps.Encode(2, x)); values.Add(x); }
                else if (c <= 7) ops.Add(StructureOps.Encode(3, x));
                else { ops.Add(StructureOps.Encode(4, x)); values.Remove(x); }
            }
            return ops.ToArray();
        }
    }

    // ==================================================================== ハッシュテーブル

    /// <summary>
    /// ハッシュテーブル（大きさ 7、ハッシュ関数 x % 7）。衝突の解決は 2 通り：
    /// probe（線形探査：ふさがっていたら次の場所を順に調べる。配列だけで作る）と chain（チェイン法：同じ場所のノードを連結リストでつなぐ）。
    /// 削除はこの教材では扱わない（線形探査の削除には「削除済み」の印が要る）。
    /// </summary>
    public sealed class HashTable : StructureBase, IStructureAlgorithm
    {
        public const string Id = "info.ds.hash";
        public const int Size = 7;
        public const int Pool = 14;
        private static readonly string[] DecArgs = { "s", "v", "x" };
        public static readonly HashTable Instance = new HashTable();

        string IArrayAlgorithm.Id => Id;
        public IReadOnlyList<string> VariantIds { get; } = new[] { "probe", "chain" };
        public int Capacity => Pool;
        public bool UsesLinks(string variantId) => variantId == "chain";
        public string ArrayName(string variantId) => variantId == "chain" ? "node" : "table";
        public IReadOnlyList<(string label, string pointer)> Chains(string variantId) =>
            variantId == "chain" ? Enumerable.Range(0, Size).Select(k => ("bucket[" + S(k) + "]", Bucket(k))).ToArray() : ArrayList.NoChains;
        public IReadOnlyList<string> PointerNames { get; } = new[] { "p" };
        public IReadOnlyList<StructureOp> Operations { get; } = new[] { new StructureOp(1, "insert", "入れる", "x"), new StructureOp(2, "search", "探す", "x") };
        public IReadOnlyList<(string yes, string no)> Outcomes { get; } = new[] { ("empty_yes", "empty_no"), ("sempty_yes", "sempty_no"), ("eq_yes", "eq_no") };

        public IReadOnlyDictionary<string, IReadOnlyCollection<string>> TextKeys { get; } = new Dictionary<string, IReadOnlyCollection<string>>
        {
            ["start"] = new string[0], ["op"] = new[] { "k", "op" }, ["ret"] = new[] { "op", "r" },
            ["hash"] = new[] { "x", "k" }, ["sempty_yes"] = DecArgs, ["sempty_no"] = DecArgs,
            ["probe_yes"] = new[] { "i", "s" }, ["probe_no"] = new[] { "i" },
            ["empty_yes"] = DecArgs, ["empty_no"] = DecArgs, ["eq_yes"] = DecArgs, ["eq_no"] = DecArgs,
            ["put"] = new[] { "s", "x" },
            ["alloc"] = new[] { "x", "k" }, ["link"] = new[] { "k", "to" }, ["sethead"] = new[] { "k" },
            ["scan_yes"] = new[] { "k", "i", "v" }, ["scan_no"] = new[] { "k", "i" },
        };

        private static string Bucket(int k) => "b" + S(k);

        public Trace Run(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            if (variantId != "probe" && variantId != "chain") throw new ArgumentException("変種 " + variantId + " は無い（probe・chain）。");
            return variantId == "probe" ? RunProbe(input) : RunChain(input);
        }

        private Trace RunProbe(IReadOnlyList<int> input)
        {
            var r = new Recorder(Size, false);
            for (var n = 0; n < input.Count; n++)
            {
                var (code, x, _) = StructureOps.Decode(input[n]);
                var opText = StructureOps.Format(this, input[n]);
                r.Add(new AlgoEvent(EventKind.Pass, n, textKey: "op", textArgs: T("k", S(n + 1), "op", opText)));
                var k = x % Size;
                var insert = code == 1;
                if (code != 1 && code != 2) throw new ArgumentException("操作の種類 " + code + " は無い。");
                r.Step(insert ? "hash" : "shash", V("x", x), "hash", T("x", S(x), "k", S(k)));
                var result = insert ? 0 : -1;
                for (var i = 0; ; i++)
                {
                    var go = i < Size;
                    var s = (k + i) % Size;
                    r.Step(insert ? "probe" : "sprobe", V("k", k, "i", i), go ? "probe_yes" : "probe_no", go ? T("i", S(i), "s", S(s)) : T("i", S(i)));
                    if (!go) break;
                    var empty = !r.Used[s];
                    var vText = empty ? "空" : S(r.Values[s]);
                    r.Step(insert ? "isempty" : "sempty", V("i", i), (insert ? "" : "s") + (empty ? "empty_yes" : "empty_no"), T("s", S(s), "v", vText, "x", S(x)));
                    if (insert)
                    {
                        if (!empty) continue;
                        r.Write(s, x, "put", V("i", i), "put", T("s", S(s), "x", S(x)));
                        result = 1;
                        break;
                    }
                    if (empty) break;
                    var eq = r.Values[s] == x;
                    r.Add(new AlgoEvent(EventKind.Compare, s, -1, Math.Sign(r.Values[s].CompareTo(x)), "scmp", V("i", i),
                        eq ? "eq_yes" : "eq_no", T("s", S(s), "v", S(r.Values[s]), "x", S(x))));
                    if (eq) { result = s; break; }
                }
                r.Return(result, opText);
            }
            return r.Build(ArrayState.EmptyCells(Size, false));
        }

        private Trace RunChain(IReadOnlyList<int> input)
        {
            var r = new Recorder(Pool, true);
            var heads = new int[Size];
            var start = new Dictionary<string, int>();
            for (var k = 0; k < Size; k++) { heads[k] = -1; start[Bucket(k)] = -1; r.Ptr[Bucket(k)] = -1; }
            for (var n = 0; n < input.Count; n++)
            {
                var (code, x, _) = StructureOps.Decode(input[n]);
                var opText = StructureOps.Format(this, input[n]);
                r.Add(new AlgoEvent(EventKind.Pass, n, textKey: "op", textArgs: T("k", S(n + 1), "op", opText)));
                var k = x % Size;
                if (code == 1)
                {
                    r.Step("hash", V("x", x), "hash", T("x", S(x), "k", S(k)));
                    var p = FreeSlot(r.Used);
                    r.Write(p, x, "alloc", V("k", k), "alloc", T("x", S(x), "k", S(k)));
                    r.Link(p, heads[k], "link", V("k", k), "link", T("k", S(k), "to", heads[k] < 0 ? "NULL" : S(r.Values[heads[k]]) + " のノード"));
                    heads[k] = p;
                    r.Point(Bucket(k), p, "sethead", V("k", k), "sethead", T("k", S(k)));
                    r.Return(1, opText);
                }
                else if (code == 2)
                {
                    r.Step("shash", V("x", x), "hash", T("x", S(x), "k", S(k)));
                    var i = 0;
                    var result = -1;
                    for (var p = heads[k]; ; p = r.Next[p])
                    {
                        r.Point("p", p, "scan", V("k", k, "i", i), p >= 0 ? "scan_yes" : "scan_no",
                            p >= 0 ? T("k", S(k), "i", S(i), "v", S(r.Values[p])) : T("k", S(k), "i", S(i)));
                        if (p < 0) break;
                        var eq = r.Values[p] == x;
                        r.Add(new AlgoEvent(EventKind.Compare, p, -1, Math.Sign(r.Values[p].CompareTo(x)), "scmp", V("k", k, "i", i),
                            eq ? "eq_yes" : "eq_no", T("s", S(k), "v", S(r.Values[p]), "x", S(x))));
                        if (eq) { result = k; break; }
                        i++;
                    }
                    r.Return(result, opText);
                }
                else throw new ArgumentException("操作の種類 " + code + " は無い。");
            }
            return r.Build(ArrayState.EmptyCells(Pool, true, start));
        }

        public (int comparisons, int swaps, int[] sorted) Count(IReadOnlyList<int> input, string variantId, int target = 0)
        {
            var t = Run(input, variantId);
            return (t.Totals.Comparisons, t.Totals.Swaps, t.Final.Values.ToArray());
        }

        public string Dump(ArrayState s, string v) => v == "probe"
            ? string.Concat(Enumerable.Range(0, Size).Select(k => s.IsEmpty(k) ? " -" : " " + S(s[k])))
            : string.Concat(Enumerable.Range(0, Size).Select(k => " /" + string.Concat(LinkedList.Chain(s, s.Pointers[Bucket(k)]).Select(p => " " + S(s[p])))));

        public string Show(ArrayState s, string v) => v == "probe"
            ? "[" + string.Join(", ", Enumerable.Range(0, Size).Select(k => s.IsEmpty(k) ? "-" : S(s[k]))) + "]"
            : string.Join(" ／ ", Enumerable.Range(0, Size).Select(k => S(k) + "：" +
                string.Join(" → ", LinkedList.Chain(s, s.Pointers[Bucket(k)]).Select(p => S(s[p])).DefaultIfEmpty("なし"))));

        public int[] RandomOps(SplitMix64 rng, int count, string variantId)
        {
            var inserted = new List<int>();
            var ops = new List<int>();
            for (var k = 0; k < count; k++)
            {
                if (rng.NextInt(1, 10) <= 6 && inserted.Count < Pool - 1)
                {
                    var x = rng.NextInt(1, 40);
                    inserted.Add(x);
                    ops.Add(StructureOps.Encode(1, x));
                }
                else ops.Add(StructureOps.Encode(2, inserted.Count > 0 && rng.NextInt(0, 1) == 0 ? inserted[rng.NextInt(0, inserted.Count - 1)] : rng.NextInt(1, 40)));
            }
            return ops.ToArray();
        }
    }
}
