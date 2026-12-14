using System;
using System.Collections.Generic;
using System.Linq;
using ILW.Assessment;
using ILW.Learning.Core;
using ILW.Lessons.Math.Sets;
using ILW.Models.Math.Sets;
using NUnit.Framework;

namespace ILW.Tests.Pure.Learning
{
    /// <summary>
    /// 練習問題（S7）。正解が合っているかは、教材が使う Model Engine とは別に、
    /// このテストの中の素朴な計算（定義どおりの判定・全分割の総当たり・たどり着けるかの探索）で確かめる。
    /// </summary>
    public class RelationExerciseTests
    {
        private const int Seeds = 300;

        private static BinaryRelationLesson NewLesson()
        {
            var l = new BinaryRelationLesson();
            l.Initialize(new LessonContext());
            l.Load(LessonTestData.Load(BinaryRelationLesson.IdText));
            return l;
        }

        private static RelationExerciseData Data(IExercise e) => (RelationExerciseData)e.Data;

        private static bool[,] Matrix(BinaryRelation r)
        {
            var m = new bool[r.Size, r.Size];
            foreach (var p in r.Pairs) m[p.First, p.Second] = true;
            return m;
        }

        // ---------------- 素朴な計算（テスト側の基準） ----------------

        private static bool NaiveHolds(bool[,] m, RelationProperty p)
        {
            var n = m.GetLength(0);
            var idx = Enumerable.Range(0, n).ToList();
            switch (p)
            {
                case RelationProperty.Reflexive: return idx.All(a => m[a, a]);
                case RelationProperty.Irreflexive: return idx.All(a => !m[a, a]);
                case RelationProperty.Symmetric: return idx.All(a => idx.All(b => !m[a, b] || m[b, a]));
                case RelationProperty.Antisymmetric: return idx.All(a => idx.All(b => !(m[a, b] && m[b, a]) || a == b));
                case RelationProperty.Asymmetric: return idx.All(a => idx.All(b => !m[a, b] || !m[b, a]));
                default: return idx.All(a => idx.All(b => idx.All(c => !(m[a, b] && m[b, c]) || m[a, c])));
            }
        }

        /// <summary>R を含む同値関係のうち対の数が最小のもの（集合の分割を総当たり）。</summary>
        private static bool[,] SmallestEquivalenceByPartitions(bool[,] r)
        {
            var n = r.GetLength(0);
            bool[,] best = null;
            var bestCount = int.MaxValue;
            foreach (var block in Partitions(n))
            {
                var ok = true;
                for (var a = 0; a < n && ok; a++)
                    for (var b = 0; b < n && ok; b++)
                        if (r[a, b] && block[a] != block[b]) ok = false;
                if (!ok) continue;
                var count = 0;
                var m = new bool[n, n];
                for (var a = 0; a < n; a++)
                    for (var b = 0; b < n; b++)
                        if (block[a] == block[b]) { m[a, b] = true; count++; }
                if (count < bestCount) { bestCount = count; best = m; }
            }
            return best;
        }

        /// <summary>{0..n-1} の分割をすべて（要素 → ブロック番号。制限成長列）。</summary>
        private static IEnumerable<int[]> Partitions(int n)
        {
            var a = new int[n];
            IEnumerable<int[]> Go(int i, int max)
            {
                if (i == n) { yield return (int[])a.Clone(); yield break; }
                for (var b = 0; b <= max + 1; b++)
                {
                    a[i] = b;
                    foreach (var x in Go(i + 1, System.Math.Max(max, b))) yield return x;
                }
            }
            if (n == 0) return new[] { new int[0] };
            return Go(1, 0); // a[0] = 0
        }

        /// <summary>ハッセ図の線（下→上）を 0 本以上たどって行けるか（a ≤ b）。</summary>
        private static bool[,] ReachableFromCovers(BinaryRelation cover)
        {
            var n = cover.Size;
            var m = new bool[n, n];
            for (var s = 0; s < n; s++)
            {
                var stack = new Stack<int>();
                stack.Push(s);
                while (stack.Count > 0)
                {
                    var x = stack.Pop();
                    if (m[s, x]) continue;
                    m[s, x] = true;
                    for (var y = 0; y < n; y++) if (cover.Contains(x, y)) stack.Push(y);
                }
            }
            return m;
        }

        private static bool Same(bool[,] x, bool[,] y) =>
            x.GetLength(0) == y.GetLength(0) && Enumerable.Range(0, x.GetLength(0)).All(a => Enumerable.Range(0, x.GetLength(0)).All(b => x[a, b] == y[a, b]));

        // ---------------- 共通 ----------------

        [Test]
        public void 種類は3つで_名前と説明が教材データから来る()
        {
            var kinds = NewLesson().ExerciseKinds;
            CollectionAssert.AreEqual(RelationExercises.Kinds, kinds.Select(k => k.Id));
            Assert.IsTrue(kinds.All(k => k.Title.Length > 0 && k.Description.Length > 0));
            Assert.Throws<ArgumentException>(() => NewLesson().CreateExercise("unknown", 0));
        }

        [Test]
        public void 同じ種なら同じ問題_違う種なら色々な問題()
        {
            var l = NewLesson();
            foreach (var kind in RelationExercises.Kinds)
            {
                var prompts = new HashSet<string>();
                for (var seed = 0; seed < Seeds; seed++)
                {
                    var a = l.CreateExercise(kind, seed);
                    var b = l.CreateExercise(kind, seed);
                    Assert.AreEqual(a.Prompt, b.Prompt, kind + " seed=" + seed);
                    Assert.AreEqual(Data(a).Relation, Data(b).Relation);
                    Assert.AreEqual(seed, a.Seed);
                    Assert.AreEqual(kind, a.KindId);
                    StringAssert.DoesNotContain("{" + "set}", a.Prompt);
                    prompts.Add(Data(a).Relation.ToString()); // ハッセ図の問題文は集合しか書かないので、出題した関係で数える
                }
                // 性質の問題は、要素数 3 で閉包を取ると同じ関係に行き着くことがあり、77% 程度になる（乱数の不具合を直した後の値）
                Assert.Greater(prompts.Count, Seeds * (kind == RelationExercises.Properties ? 0.7 : 0.8), kind + "：問題が大きく偏らない");
            }
        }

        [Test]
        public void 表の大きさが違う解答は不正解でその理由を言う()
        {
            var e = NewLesson().CreateExercise(RelationExercises.Hasse, 1);
            var g = e.Grade(Answer.Matrix(new bool[e.MatrixSize + 1, e.MatrixSize + 1]));
            Assert.IsFalse(g.Correct);
            StringAssert.Contains("合わない", g.Summary);
        }

        // ---------------- ① 性質を選ぶ ----------------

        [Test]
        public void 性質_正解は定義どおりの判定と一致し_1つでも違えば不正解()
        {
            var l = NewLesson();
            var answerSets = new HashSet<string>();
            for (var seed = 0; seed < Seeds; seed++)
            {
                var e = l.CreateExercise(RelationExercises.Properties, seed);
                Assert.AreEqual(AnswerFormat.MultipleChoice, e.Format);
                Assert.AreEqual(6, e.Choices.Count);
                var m = Matrix(Data(e).Relation);
                Assert.IsTrue(Same(m, e.InitialMatrix), "問題の関係を表で見せる");
                var truth = e.Choices.Where(c => NaiveHolds(m, (RelationProperty)Enum.Parse(typeof(RelationProperty), c.Id))).Select(c => c.Id).ToList();
                answerSets.Add(string.Join(",", truth));

                var g = e.Grade(Answer.Choices(truth));
                Assert.IsTrue(g.Correct, "seed=" + seed + " " + g.Summary + string.Join("/", g.Details));
                CollectionAssert.IsEmpty(g.Details);

                foreach (var flip in e.Choices.Select(c => c.Id))
                {
                    var wrong = truth.Contains(flip) ? truth.Where(x => x != flip) : truth.Concat(new[] { flip });
                    var w = e.Grade(Answer.Choices(wrong));
                    Assert.IsFalse(w.Correct, "seed=" + seed + " flip=" + flip);
                    Assert.AreEqual(1, w.Details.Count, "違う1つだけを説明する");
                }
            }
            Assert.GreaterOrEqual(answerSets.Count, 10, "答えの組み合わせが偏らない：" + string.Join(" | ", answerSets));
        }

        [Test]
        public void 性質_選び忘れと選びすぎの説明に反例が入る()
        {
            var l = NewLesson();
            for (var seed = 0; seed < 50; seed++)
            {
                var e = l.CreateExercise(RelationExercises.Properties, seed);
                var r = Data(e).Relation;
                var sym = RelationProperties.Check(r, RelationProperty.Symmetric);
                if (sym.Holds) continue;
                var g = e.Grade(Answer.Choices(new[] { "Symmetric" }));
                var detail = g.Details.Single(d => d.StartsWith("対称律は成り立たない"));
                StringAssert.Contains(sym.Counterexample.Present[0].ToString(r.Carrier), detail);
                StringAssert.Contains(sym.Counterexample.Missing[0].ToString(r.Carrier), detail);
                return;
            }
            Assert.Fail("対称でない問題が見つからなかった");
        }

        [Test]
        public void 性質_知らない選択肢は不正解として報告する()
        {
            var e = NewLesson().CreateExercise(RelationExercises.Properties, 3);
            var g = e.Grade(Answer.Choices(new[] { "Unknown" }));
            Assert.IsFalse(g.Correct);
            Assert.IsTrue(g.Details.Any(d => d.Contains("Unknown")));
        }

        // ---------------- ② 同値関係にする ----------------

        [Test]
        public void 同値_正解は分割の総当たりで求めた最小の同値関係と一致する()
        {
            var l = NewLesson();
            for (var seed = 0; seed < Seeds; seed++)
            {
                var e = l.CreateExercise(RelationExercises.Equivalence, seed);
                var r = Data(e).Relation;
                Assert.IsFalse(EquivalenceAnalysis.Analyze(r).IsEquivalence, "もとから同値関係の問題は出さない");
                Assert.IsTrue(Same(Matrix(r), e.InitialMatrix), "解答欄は R から始まる");
                var expected = SmallestEquivalenceByPartitions(Matrix(r));
                Assert.IsTrue(e.Grade(Answer.Matrix(expected)).Correct, "seed=" + seed);
                Assert.IsFalse(e.Grade(Answer.Matrix(e.InitialMatrix)).Correct, "R のままは不正解");
            }
        }

        [Test]
        public void 同値_消した対_余分な対_足りない性質を説明する()
        {
            var l = NewLesson();
            var e = l.CreateExercise(RelationExercises.Equivalence, 7);
            var r = Data(e).Relation;
            var n = r.Size;
            var best = SmallestEquivalenceByPartitions(Matrix(r));

            // 余分：全関係（同値関係だが最小ではない、R が全関係の同値閉包でない限り）
            var full = new bool[n, n];
            for (var a = 0; a < n; a++) for (var b = 0; b < n; b++) full[a, b] = true;
            if (!Same(full, best))
            {
                var g = e.Grade(Answer.Matrix(full));
                Assert.IsFalse(g.Correct);
                Assert.IsTrue(g.Details.Any(d => d.Contains("最小ではない")), string.Join("\n", g.Details));
            }

            // 消した：正解から R の対を1つ消す
            var removedPair = r.Pairs[0];
            var removed = (bool[,])best.Clone();
            removed[removedPair.First, removedPair.Second] = false;
            var g2 = e.Grade(Answer.Matrix(removed));
            Assert.IsFalse(g2.Correct);
            Assert.IsTrue(g2.Details.Any(d => d.Contains("消している") && d.Contains(removedPair.ToString(r.Carrier))), string.Join("\n", g2.Details));

            // 足りない：R のまま → 反射律が成り立たない（R には (a,a) を入れていない）
            var g3 = e.Grade(Answer.Matrix(e.InitialMatrix));
            Assert.IsTrue(g3.Details.Any(d => d.StartsWith("答えの関係では反射律が成り立たない")), string.Join("\n", g3.Details));
        }

        // ---------------- ③ ハッセ図から関係行列 ----------------

        [Test]
        public void ハッセ_正解はハッセ図の線をたどって行ける組と一致する()
        {
            var l = NewLesson();
            for (var seed = 0; seed < Seeds; seed++)
            {
                var e = l.CreateExercise(RelationExercises.Hasse, seed);
                var d = Data(e);
                Assert.IsTrue(d.Order.IsPartialOrder);
                var n = d.Set.Size;
                var reach = ReachableFromCovers(d.Order.CoverRelation);
                Assert.IsTrue(e.Grade(Answer.Matrix(reach)).Correct, "seed=" + seed);
                var comparable = Enumerable.Range(0, n).Sum(a => Enumerable.Range(0, n).Count(b => a != b && reach[a, b]));
                Assert.Less(comparable, n * (n - 1) / 2, "全順序（一直線）は出さない");
                Assert.GreaterOrEqual(comparable, 2);
                Assert.IsFalse(e.InitialMatrix.Cast<bool>().Any(x => x), "解答欄は空から始める");
            }
        }

        [Test]
        public void ハッセ_線だけ書いた解答には反射律と推移律の不足を言う()
        {
            var l = NewLesson();
            for (var seed = 0; seed < 100; seed++)
            {
                var e = l.CreateExercise(RelationExercises.Hasse, seed);
                var d = Data(e);
                var reach = ReachableFromCovers(d.Order.CoverRelation);
                var coverOnly = Matrix(d.Order.CoverRelation);
                var needsTransitive = d.Order.CoverRelation.Count + d.Set.Size < d.Relation.Count;
                if (!needsTransitive) continue;
                var g = e.Grade(Answer.Matrix(coverOnly));
                Assert.IsFalse(g.Correct);
                Assert.IsTrue(g.Details.Any(x => x.Contains("反射律")), string.Join("\n", g.Details));
                Assert.IsTrue(g.Details.Any(x => x.Contains("推移律")), string.Join("\n", g.Details));

                // 余分：たどれない組を1つ入れる
                var extra = (bool[,])reach.Clone();
                var n = d.Set.Size;
                var pair = Enumerable.Range(0, n * n).Select(i => (i / n, i % n)).First(p => !reach[p.Item1, p.Item2]);
                extra[pair.Item1, pair.Item2] = true;
                var g2 = e.Grade(Answer.Matrix(extra));
                Assert.IsFalse(g2.Correct);
                Assert.AreEqual(1, g2.Details.Count);
                StringAssert.Contains("ではない", g2.Details[0]);
                return;
            }
            Assert.Fail("推移で決まる組のある問題が見つからなかった");
        }
    }

    public class SeededRandomTests
    {
        [Test]
        public void 同じ種なら同じ列()
        {
            var a = new SeededRandom(42);
            var b = new SeededRandom(42);
            for (var i = 0; i < 1000; i++) Assert.AreEqual(a.Next(0, 1000), b.Next(0, 1000));
        }

        [Test]
        public void 範囲内でかたよりが小さい()
        {
            var r = new SeededRandom(7);
            var counts = new int[6];
            for (var i = 0; i < 60000; i++)
            {
                var x = r.Next(3, 9);
                Assert.That(x, Is.InRange(3, 8));
                counts[x - 3]++;
            }
            foreach (var c in counts) Assert.That(c, Is.InRange(9400, 10600));
            Assert.Throws<ArgumentOutOfRangeException>(() => r.Next(5, 5));
        }

        [Test]
        public void 確率と並べ替え()
        {
            var r = new SeededRandom(1);
            var hits = Enumerable.Range(0, 20000).Count(_ => r.Chance(0.25));
            Assert.That(hits, Is.InRange(4600, 5400));
            var items = Enumerable.Range(0, 10).ToArray();
            r.Shuffle(items);
            CollectionAssert.AreEquivalent(Enumerable.Range(0, 10), items);
        }

        [Test]
        public void 種の値を記録しておけば別の環境でも同じ問題になる()
        {
            // 期待値は SplitMix64 を別の言語（JavaScript の BigInt）で計算した値。
            // 実装を変えて同じ種から違う問題が出るようになったら、ここで気づける。
            var r = new SeededRandom(0);
            CollectionAssert.AreEqual(new[] { 50, 69, 34, 69, 79 }, Enumerable.Range(0, 5).Select(_ => r.Next(0, 100)).ToArray());
        }

        [Test]
        public void 隣の種の列は1つずらした同じ列にならない()
        {
            // 以前の実装では種 s+1 の列が種 s の列を1つずらしたものになり、隣の問題番号で同じ問題が出ていた
            for (var seed = 0; seed < 200; seed++)
            {
                var a = new SeededRandom(seed);
                var b = new SeededRandom(seed + 1);
                var xs = Enumerable.Range(0, 21).Select(_ => a.Next(0, 1000000)).ToArray();
                var ys = Enumerable.Range(0, 20).Select(_ => b.Next(0, 1000000)).ToArray();
                CollectionAssert.AreNotEqual(xs.Skip(1).ToArray(), ys, "seed=" + seed);
                CollectionAssert.AreNotEqual(xs.Take(20).ToArray(), ys, "seed=" + seed);
            }
        }
    }
}
