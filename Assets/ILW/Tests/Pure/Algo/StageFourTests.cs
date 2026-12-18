using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Algo.Trees;
using NUnit.Framework;

namespace ILW.Tests.Pure.Algo
{
    /// <summary>
    /// 第 4 段階（木構造）のエンジンの確認。返す値の並び・最後の木の形・訪れた順を、ここで別に書いた簡単な模型
    /// （再帰の無い書き方・.NET の集まり）と、乱数の操作の並びで突き合わせる。C のコードとの一致は CVerifyTests で別に確かめる。
    /// </summary>
    public class StageFourTests
    {
        private static IEnumerable<int[]> RandomCases(IStructureAlgorithm st, string variant, int seed)
        {
            var rng = new SplitMix64((ulong)seed);
            for (var t = 0; t < 400; t++) yield return st.RandomOps(rng, rng.NextInt(0, 24), variant);
        }

        private static List<int> Returns(Trace t) => t.Events.Where(e => e.Kind == EventKind.Return).Select(e => e.Result).ToList();

        /// <summary>模型の木のノード（値と左右の子）。</summary>
        private sealed class M
        {
            public int V;
            public M L, R;
        }

        /// <summary>模型の木を、エンジンの Dump と同じ形で書く（行きがけ順、NULL は「.」）。再帰を使わず、スタックで書く。</summary>
        private static string Dump(M root)
        {
            var sb = new System.Text.StringBuilder();
            var stack = new Stack<M>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var m = stack.Pop();
                if (m == null) { sb.Append(" ."); continue; }
                sb.Append(' ').Append(m.V);
                stack.Push(m.R);
                stack.Push(m.L);
            }
            return sb.ToString();
        }

        /// <summary>呼び出しと戻りが対になり、積み重ねは操作の終わりで空。どの操作も Pass で始まり Return で終わる。</summary>
        private static void CheckShape(IStructureAlgorithm st, int[] ops, Trace t)
        {
            Assert.AreEqual(ops.Length, t.Events.Count(e => e.Kind == EventKind.Pass));
            Assert.AreEqual(ops.Length, t.Events.Count(e => e.Kind == EventKind.Return));
            var depth = 0;
            for (var k = 0; k < t.Length; k++)
            {
                var e = t.Events[k];
                if (e.Kind == EventKind.Call) depth++;
                if (e.Kind == EventKind.Leave) depth--;
                Assert.GreaterOrEqual(depth, 0);
                Assert.AreEqual(depth, t.StatesAfter[k].Frames.Count, "積み重ねの段の数");
                if (e.Kind == EventKind.Return || e.Kind == EventKind.Pass) Assert.AreEqual(0, depth, "操作の境目では、どの関数の中でもない");
            }
            Assert.IsTrue(t.Events.All(e => e.TextKey != null && st.TextKeys.ContainsKey(e.TextKey)));
        }

        [Test]
        public void 二分探索木は_模型の木と同じ形になり_返す値も同じ()
        {
            var st = BinarySearchTree.Instance;
            foreach (var ops in RandomCases(st, "basic", 41))
            {
                M root = null;
                var expected = new List<int>();
                foreach (var op in ops)
                {
                    var (code, x, _) = StructureOps.Decode(op);
                    // 模型：ポインタのポインタ（ref）で書いた、再帰の無い二分探索木
                    M parent = null;
                    var p = root;
                    while (p != null && p.V != x) { parent = p; p = x < p.V ? p.L : p.R; }
                    if (code == 2) expected.Add(p != null ? 1 : 0);
                    else if (code == 1)
                    {
                        if (p != null) { expected.Add(0); continue; }
                        var q = new M { V = x };
                        if (parent == null) root = q; else if (x < parent.V) parent.L = q; else parent.R = q;
                        expected.Add(1);
                    }
                    else
                    {
                        if (p == null) { expected.Add(0); continue; }
                        if (p.L != null && p.R != null)
                        {
                            M sp = p, s = p.R;
                            while (s.L != null) { sp = s; s = s.L; }
                            p.V = s.V;
                            parent = sp;
                            p = s;
                        }
                        var child = p.L ?? p.R;
                        if (parent == null) root = child; else if (parent.L == p) parent.L = child; else parent.R = child;
                        expected.Add(1);
                    }
                }
                var t = st.Run(ops, "basic");
                CheckShape(st, ops, t);
                CollectionAssert.AreEqual(expected, Returns(t), StructureOps.FormatAll(st, ops));
                Assert.AreEqual(Dump(root), st.Dump(t.Final, "basic"), StructureOps.FormatAll(st, ops));
                // 二分探索木の決まり：通りがけ順に並べると小さい順で、同じ値は無い
                var inorder = InOrder(t.Final, t.Final.Pointers["root"]);
                CollectionAssert.AreEqual(inorder.Distinct().OrderBy(v => v).ToList(), inorder);
                // 比較の回数は、Compare の処理の数と同じ（数え方の確認）
                Assert.AreEqual(t.Events.Count(e => e.Kind == EventKind.Compare), t.Totals.Comparisons);
            }
        }

        private static List<int> InOrder(ArrayState s, int root)
        {
            var list = new List<int>();
            var stack = new Stack<int>();
            var p = root;
            while (p >= 0 || stack.Count > 0)
            {
                while (p >= 0) { stack.Push(p); p = s.Left[p]; }
                p = stack.Pop();
                list.Add(s[p]);
                p = s.Right[p];
            }
            return list;
        }

        [Test]
        public void ヒープは_いつも残りの最小を取り出し_どの親も子以下()
        {
            var st = MinHeap.Instance;
            foreach (var ops in RandomCases(st, "basic", 43))
            {
                var model = new List<int>();
                var expected = new List<int>();
                foreach (var op in ops)
                {
                    var (code, x, _) = StructureOps.Decode(op);
                    if (code == 1) { if (model.Count == MinHeap.Cap) expected.Add(0); else { model.Add(x); expected.Add(1); } }
                    else if (model.Count == 0) expected.Add(-1);
                    else { var m = model.Min(); expected.Add(m); model.Remove(m); }
                }
                var t = st.Run(ops, "basic");
                CheckShape(st, ops, t);
                CollectionAssert.AreEqual(expected, Returns(t), StructureOps.FormatAll(st, ops));
                var items = MinHeap.Items(t.Final).ToList();
                CollectionAssert.AreEquivalent(model, items);
                // ヒープの決まり：どの操作の後も、位置 i の親 (i−1)/2 の値は i の値以下
                foreach (var k in t.Events.Select((e, k) => (e, k)).Where(x => x.e.Kind == EventKind.Return).Select(x => x.k))
                {
                    var s = t.StatesAfter[k];
                    var heap = MinHeap.Items(s).ToList();
                    for (var i = 1; i < heap.Count; i++) Assert.LessOrEqual(heap[(i - 1) / 2], heap[i]);
                    for (var i = heap.Count; i < s.Count; i++) Assert.IsTrue(s.IsEmpty(i), "位置 n 以降はヒープに入っていない");
                }
            }
        }

        [Test]
        public void ヒープの入れ替えは_多くて木の高さの回数()
        {
            var st = MinHeap.Instance;
            foreach (var ops in RandomCases(st, "basic", 47))
            {
                var t = st.Run(ops, "basic");
                var starts = t.Events.Select((e, k) => (e, k)).Where(x => x.e.Kind == EventKind.Pass).Select(x => x.k).Concat(new[] { t.Length }).ToList();
                for (var m = 0; m + 1 < starts.Count; m++)
                {
                    var n = t.StateAt(starts[m]).Pointers["n"];
                    var height = 0;
                    while ((1 << (height + 1)) <= System.Math.Max(1, n + 1)) height++; // n+1 個の完全二分木の高さ（入れた後の数まで）
                    var swaps = t.Events.Skip(starts[m]).Take(starts[m + 1] - starts[m]).Count(e => e.Kind == EventKind.Swap);
                    Assert.LessOrEqual(swaps, height);
                }
            }
        }

        [Test]
        public void 二分木の数と高さは_別に数えた値と同じで_関数は2n足す1回呼ぶ()
        {
            var st = BinaryTree.Instance;
            foreach (var ops in RandomCases(st, "basic", 53))
            {
                var t = st.Run(ops, "basic");
                CheckShape(st, ops, t);
                var returns = Returns(t);
                var starts = t.Events.Select((e, k) => (e, k)).Where(x => x.e.Kind == EventKind.Pass).Select(x => x.k).ToList();
                for (var m = 0; m < ops.Length; m++)
                {
                    var (code, _, _) = StructureOps.Decode(ops[m]);
                    if (code != 4 && code != 5) continue;
                    var s = t.StateAt(starts[m]);
                    var root = s.Pointers["root"];
                    // 幅優先で段ごとに数える（再帰を使わない別の数え方）
                    var level = new List<int>();
                    if (root >= 0) level.Add(root);
                    int nodes = 0, levels = 0;
                    while (level.Count > 0)
                    {
                        nodes += level.Count;
                        levels++;
                        level = level.SelectMany(p => new[] { s.Left[p], s.Right[p] }).Where(c => c >= 0).ToList();
                    }
                    Assert.AreEqual(code == 4 ? nodes : levels - 1, returns[m], StructureOps.FormatAll(st, ops));
                    var end = m + 1 < starts.Count ? starts[m + 1] : t.Length;
                    var calls = t.Events.Skip(starts[m]).Take(end - starts[m]).Count(e => e.Kind == EventKind.Call);
                    Assert.AreEqual(2 * nodes + 1, calls, "ノード n 個と NULL の子 n+1 個");
                    var deepest = Enumerable.Range(starts[m], end - starts[m]).Max(k => t.StatesAfter[k].Frames.Count);
                    Assert.AreEqual(levels + 1, deepest, "再帰の深さは段の数 + 1（NULL の子の分）");
                }
            }
        }

        [Test]
        public void 二分木の子を足す操作は_相手が無いか子がもうあれば0を返す()
        {
            var st = BinaryTree.Instance;
            var t = st.Run(new[] { "add_left 1, 2", "set_root 1", "set_root 9", "add_left 1, 2", "add_left 1, 3", "add_right 7, 3", "add_right 2, 3", "count" }
                .Select(o => StructureOps.Parse(st, o)).ToArray(), "basic");
            CollectionAssert.AreEqual(new[] { 0, 1, 0, 1, 0, 0, 1, 3 }, Returns(t));
            Assert.AreEqual("1(2(・, 3), ・)", st.Show(t.Final, "basic"));
        }

        [TestCase("pre")]
        [TestCase("in")]
        [TestCase("post")]
        [TestCase("level")]
        public void 木の探索は_別に書いたたどり方と同じ順に_どのノードも1回ずつ訪れる(string variant)
        {
            var st = TreeTraversal.Instance;
            foreach (var ops in RandomCases(st, variant, 59))
            {
                var t = st.Run(ops, variant);
                CheckShape(st, ops, t);
                if (!ops.Any(o => StructureOps.Decode(o).code == 2)) continue;
                // 最後の walk の時点の木（walk の後は木が変わらないとは限らないので、最後の walk の終わりの状態で比べる）
                var lastWalk = t.Events.Select((e, k) => (e, k)).Where(x => x.e.Kind == EventKind.Return && x.e.TextArgs["op"] == "walk").Last().k;
                var at = t.StatesAfter[lastWalk];
                var expected = Expected(at, at.Pointers["root"], variant);
                CollectionAssert.AreEqual(expected, TreeTraversal.Order(at).ToList(), variant + "：" + StructureOps.FormatAll(st, ops));
                Assert.AreEqual(expected.Count, t.Events[lastWalk].Result, "返す値は訪れた数");
                Assert.AreEqual(0, at.List("queue").Count, "終わったらキューは空");
            }
        }

        /// <summary>再帰を使わない（スタック・キュー）たどり方。</summary>
        private static List<int> Expected(ArrayState s, int root, string variant)
        {
            var list = new List<int>();
            if (root < 0) return list;
            switch (variant)
            {
                case "pre":
                {
                    var stack = new Stack<int>(new[] { root });
                    while (stack.Count > 0)
                    {
                        var p = stack.Pop();
                        list.Add(s[p]);
                        if (s.Right[p] >= 0) stack.Push(s.Right[p]);
                        if (s.Left[p] >= 0) stack.Push(s.Left[p]);
                    }
                    return list;
                }
                case "in": return InOrder(s, root);
                case "post":
                {
                    // 自分 → 右 → 左 の行きがけを逆にすると帰りがけ
                    var stack = new Stack<int>(new[] { root });
                    while (stack.Count > 0)
                    {
                        var p = stack.Pop();
                        list.Add(s[p]);
                        if (s.Left[p] >= 0) stack.Push(s.Left[p]);
                        if (s.Right[p] >= 0) stack.Push(s.Right[p]);
                    }
                    list.Reverse();
                    return list;
                }
                default:
                {
                    var q = new Queue<int>(new[] { root });
                    while (q.Count > 0)
                    {
                        var p = q.Dequeue();
                        list.Add(s[p]);
                        if (s.Left[p] >= 0) q.Enqueue(s.Left[p]);
                        if (s.Right[p] >= 0) q.Enqueue(s.Right[p]);
                    }
                    return list;
                }
            }
        }

        [Test]
        public void 状態は_呼び出しと並びの処理を当てて巻き戻せる()
        {
            var s0 = ArrayState.EmptyTree(3);
            var s1 = s0.Apply(new AlgoEvent(EventKind.Call, 2, name: "count"));
            var s2 = s1.Apply(new AlgoEvent(EventKind.Push, 1, name: "queue")).Apply(new AlgoEvent(EventKind.Push, 2, name: "queue"));
            Assert.AreEqual(1, s1.Frames.Count);
            Assert.AreEqual(new CallFrame("count", 2), s1.Frames[0]);
            CollectionAssert.AreEqual(new[] { 1, 2 }, s2.List("queue"));
            CollectionAssert.AreEqual(new[] { 2 }, s2.Apply(new AlgoEvent(EventKind.Shift, name: "queue")).List("queue"));
            Assert.AreEqual(0, s2.Apply(new AlgoEvent(EventKind.Leave)).Frames.Count);
            Assert.AreEqual(0, s0.Frames.Count, "前の状態は変わらない");
            Assert.Throws<InvalidOperationException>(() => s0.Apply(new AlgoEvent(EventKind.Leave)));
            Assert.Throws<InvalidOperationException>(() => s0.Apply(new AlgoEvent(EventKind.Shift, name: "queue")));
            var linked = s0.Apply(new AlgoEvent(EventKind.Link, 0, 1, name: "left")).Apply(new AlgoEvent(EventKind.Link, 0, 2, name: "right"));
            Assert.AreEqual(1, linked.Left[0]);
            Assert.AreEqual(2, linked.Right[0]);
            Assert.AreEqual(-1, linked.Apply(new AlgoEvent(EventKind.Erase, 0)).Left[0], "free したノードのつながりは消える");
        }
    }
}
