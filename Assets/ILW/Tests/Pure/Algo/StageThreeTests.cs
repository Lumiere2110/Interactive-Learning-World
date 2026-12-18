using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Core;
using ILW.Algo.Structures;
using NUnit.Framework;

namespace ILW.Tests.Pure.Algo
{
    /// <summary>
    /// 第 3 段階（データ構造）のエンジンの確認。返す値の並びと最後の中身を、ここで別に書いた簡単な模型
    /// （.NET の List・Stack・Queue など）と、乱数の操作の並びで突き合わせる。C のコードとの一致は CVerifyTests で別に確かめる。
    /// </summary>
    public class StageThreeTests
    {
        private static IEnumerable<int[]> RandomCases(IStructureAlgorithm st, string variant, int seed)
        {
            var rng = new SplitMix64((ulong)seed);
            for (var t = 0; t < 400; t++) yield return st.RandomOps(rng, rng.NextInt(0, 24), variant);
        }

        private static List<int> Returns(Trace t) => t.Events.Where(e => e.Kind == EventKind.Return).Select(e => e.Result).ToList();

        private static string Join(IEnumerable<int> v) => string.Concat(v.Select(x => " " + x));

        /// <summary>どの操作も Pass で始まり Return で終わり、返す値は操作ごとに 1 つ。</summary>
        private static void CheckShape(IStructureAlgorithm st, string variant, int[] ops, Trace t)
        {
            Assert.AreEqual(ops.Length, t.Events.Count(e => e.Kind == EventKind.Pass));
            Assert.AreEqual(ops.Length, t.Events.Count(e => e.Kind == EventKind.Return));
            var kinds = t.Events.Where(e => e.Kind == EventKind.Pass || e.Kind == EventKind.Return).Select(e => e.Kind).ToList();
            for (var k = 0; k < kinds.Count; k++) Assert.AreEqual(k % 2 == 0 ? EventKind.Pass : EventKind.Return, kinds[k]);
            // 文の鍵はすべてエンジンの一覧にある
            Assert.IsTrue(t.Events.All(e => e.TextKey != null && st.TextKeys.ContainsKey(e.TextKey)));
        }

        [Test]
        public void スタックは_後に入れた値から出し_満杯と空を正しく扱う()
        {
            var st = ILW.Algo.Structures.Stack.Instance;
            foreach (var ops in RandomCases(st, "basic", 31))
            {
                var model = new List<int>();
                var expected = new List<int>();
                foreach (var op in ops)
                {
                    var (code, x, _) = StructureOps.Decode(op);
                    if (code == 1) { if (model.Count == 8) expected.Add(0); else { model.Add(x); expected.Add(1); } }
                    else if (model.Count == 0) expected.Add(-1);
                    else { expected.Add(model[model.Count - 1]); model.RemoveAt(model.Count - 1); }
                }
                var t = st.Run(ops, "basic");
                CheckShape(st, "basic", ops, t);
                CollectionAssert.AreEqual(expected, Returns(t), StructureOps.FormatAll(st, ops));
                Assert.AreEqual(Join(model), st.Dump(t.Final, "basic"));
                Assert.AreEqual(model.Count, t.Final.Pointers["top"]);
            }
        }

        [Test]
        public void キューは_先に入れた値から出し_配列の終わりで先頭に戻る()
        {
            var st = ILW.Algo.Structures.Queue.Instance;
            var wrapped = false;
            foreach (var ops in RandomCases(st, "basic", 32))
            {
                var model = new Queue<int>();
                var expected = new List<int>();
                var head = 0;
                foreach (var op in ops)
                {
                    var (code, x, _) = StructureOps.Decode(op);
                    if (code == 1) { if (model.Count == 6) expected.Add(0); else { model.Enqueue(x); expected.Add(1); } }
                    else if (model.Count == 0) expected.Add(-1);
                    else { expected.Add(model.Dequeue()); head = (head + 1) % 6; }
                    if (head + model.Count > 6) wrapped = true;
                }
                var t = st.Run(ops, "basic");
                CheckShape(st, "basic", ops, t);
                CollectionAssert.AreEqual(expected, Returns(t), StructureOps.FormatAll(st, ops));
                Assert.AreEqual(Join(model), st.Dump(t.Final, "basic"));
                Assert.AreEqual(head, t.Final.Pointers["head"], "head は取り出した数 % 6");
            }
            Assert.IsTrue(wrapped, "乱数のケースに、配列の終わりを越えて先頭に戻る場面がある");
        }

        [Test]
        public void キューの例_一周して空いた場所に入る()
        {
            var st = ILW.Algo.Structures.Queue.Instance;
            var ops = new[] { "enqueue 1", "enqueue 2", "enqueue 3", "enqueue 4", "enqueue 5", "enqueue 6", "dequeue", "dequeue", "enqueue 7" }
                .Select(o => StructureOps.Parse(st, o)).ToArray();
            var t = st.Run(ops, "basic");
            Assert.AreEqual(7, t.Final[0], "7 は queue[0] に入る");
            Assert.AreEqual(2, t.Final.Pointers["head"]);
            Assert.IsFalse(t.Final.IsEmpty(0));
            Assert.IsTrue(t.Final.IsEmpty(1), "取り出した queue[1] は空");
        }

        [Test]
        public void 配列は_途中への追加と削除で後ろをずらし_ずらす回数は位置で決まる()
        {
            var st = ArrayList.Instance;
            foreach (var ops in RandomCases(st, "basic", 33))
            {
                var model = new List<int>();
                var expected = new List<int>();
                var moves = 0;
                foreach (var op in ops)
                {
                    var (code, i, x) = StructureOps.Decode(op);
                    switch (code)
                    {
                        case 1: expected.Add(i < model.Count ? model[i] : -1); break;
                        case 2:
                            if (model.Count == 8 || i > model.Count) { expected.Add(0); break; }
                            moves += model.Count - i;
                            model.Insert(i, x);
                            expected.Add(1);
                            break;
                        default:
                            if (i >= model.Count) { expected.Add(0); break; }
                            moves += model.Count - 1 - i;
                            model.RemoveAt(i);
                            expected.Add(1);
                            break;
                    }
                }
                var t = st.Run(ops, "basic");
                CheckShape(st, "basic", ops, t);
                CollectionAssert.AreEqual(expected, Returns(t), StructureOps.FormatAll(st, ops));
                Assert.AreEqual(Join(model), st.Dump(t.Final, "basic"));
                Assert.AreEqual(moves, t.Events.Count(e => e.LineId == "move" || e.LineId == "dmove"), "ずらす回数：追加は n − i、削除は n − 1 − i");
            }
        }

        [Test]
        public void 連結リストは_つなぎ替えで追加と削除をし_外したノードは空に戻る()
        {
            var st = ILW.Algo.Structures.LinkedList.Instance;
            foreach (var ops in RandomCases(st, "basic", 34))
            {
                var model = new List<int>();
                var expected = new List<int>();
                foreach (var op in ops)
                {
                    var (code, x, _) = StructureOps.Decode(op);
                    switch (code)
                    {
                        case 1: model.Insert(0, x); expected.Add(1); break;
                        case 2: model.Add(x); expected.Add(1); break;
                        case 3: expected.Add(model.IndexOf(x)); break;
                        default: expected.Add(model.Remove(x) ? 1 : 0); break;
                    }
                }
                var t = st.Run(ops, "basic");
                CheckShape(st, "basic", ops, t);
                CollectionAssert.AreEqual(expected, Returns(t), StructureOps.FormatAll(st, ops));
                Assert.AreEqual(Join(model), st.Dump(t.Final, "basic"));
                // 使っているノードの数 ＝ つながっているノードの数（free したノードは残らない）
                Assert.AreEqual(model.Count, Enumerable.Range(0, t.Final.Count).Count(k => !t.Final.IsEmpty(k)));
                Assert.AreEqual(string.Concat(model.Select(v => v + " → ")) + "NULL", st.Show(t.Final, "basic"));
            }
        }

        [Test]
        public void 連結リストの例_表示と途中の削除()
        {
            var st = ILW.Algo.Structures.LinkedList.Instance;
            var ops = new[] { "add_last 1", "add_last 2", "add_last 3", "remove_value 2" }.Select(o => StructureOps.Parse(st, o)).ToArray();
            var t = st.Run(ops, "basic");
            Assert.AreEqual("1 → 3 → NULL", st.Show(t.Final, "basic"));
            Assert.AreEqual(1, t.Events.Count(e => e.LineId == "unlink"), "先頭でないので prev->next をつなぎ替える");
            Assert.AreEqual(0, t.Events.Count(e => e.LineId == "unhead"));
        }

        [Test]
        public void ハッシュの線形探査は_ぶつかったら次の場所へ進み_空に会えば無いと分かる()
        {
            var st = HashTable.Instance;
            foreach (var ops in RandomCases(st, "probe", 35))
            {
                var table = Enumerable.Repeat(-1, 7).ToArray();
                var expected = new List<int>();
                foreach (var op in ops)
                {
                    var (code, x, _) = StructureOps.Decode(op);
                    var found = -1;
                    var done = false;
                    for (var i = 0; i < 7 && !done; i++)
                    {
                        var s = (x % 7 + i) % 7;
                        if (code == 1) { if (table[s] == -1) { table[s] = x; found = s; done = true; } }
                        else if (table[s] == -1) done = true;
                        else if (table[s] == x) { found = s; done = true; }
                    }
                    expected.Add(code == 1 ? (found >= 0 ? 1 : 0) : found);
                }
                var t = st.Run(ops, "probe");
                CheckShape(st, "probe", ops, t);
                CollectionAssert.AreEqual(expected, Returns(t), StructureOps.FormatAll(st, ops));
                Assert.AreEqual(string.Concat(table.Select(v => v < 0 ? " -" : " " + v)), st.Dump(t.Final, "probe"));
            }
        }

        [Test]
        public void ハッシュのチェイン法は_場所のリストの先頭につなぎ_探すとその場所を返す()
        {
            var st = HashTable.Instance;
            foreach (var ops in RandomCases(st, "chain", 36))
            {
                var buckets = Enumerable.Range(0, 7).Select(_ => new List<int>()).ToArray();
                var expected = new List<int>();
                var comparisons = 0;
                foreach (var op in ops)
                {
                    var (code, x, _) = StructureOps.Decode(op);
                    var b = buckets[x % 7];
                    if (code == 1) { b.Insert(0, x); expected.Add(1); continue; }
                    var at = b.IndexOf(x);
                    comparisons += at >= 0 ? at + 1 : b.Count;
                    expected.Add(at >= 0 ? x % 7 : -1);
                }
                var t = st.Run(ops, "chain");
                CheckShape(st, "chain", ops, t);
                CollectionAssert.AreEqual(expected, Returns(t), StructureOps.FormatAll(st, ops));
                Assert.AreEqual(string.Concat(buckets.Select(b => " /" + Join(b))), st.Dump(t.Final, "chain"));
                Assert.AreEqual(comparisons, t.Totals.Comparisons, "比べる回数：見つかればその位置 + 1、無ければリストの長さ");
            }
        }

        [Test]
        public void 操作の文字と数の行き来()
        {
            var st = ArrayList.Instance;
            var op = StructureOps.Parse(st, "insert_at 2, 7");
            Assert.AreEqual(20207, op);
            Assert.AreEqual("insert_at 2, 7", StructureOps.Format(st, op));
            Assert.AreEqual("pop", StructureOps.Format(ILW.Algo.Structures.Stack.Instance, StructureOps.Parse(ILW.Algo.Structures.Stack.Instance, "pop")));
            Assert.Throws<FormatException>(() => StructureOps.Parse(st, "push 3"), "知らない操作");
            Assert.Throws<FormatException>(() => StructureOps.Parse(st, "get"), "引数の数が違う");
            Assert.Throws<ArgumentOutOfRangeException>(() => StructureOps.Encode(1, 100));
        }

        [Test]
        public void ノードを置ける数を超えると_黙って続けずに知らせる()
        {
            var st = ILW.Algo.Structures.LinkedList.Instance;
            var ops = Enumerable.Range(0, ILW.Algo.Structures.LinkedList.Pool + 1).Select(v => StructureOps.Encode(1, v % 9 + 1)).ToArray();
            Assert.Throws<InvalidOperationException>(() => st.Run(ops, "basic"));
        }
    }
}
