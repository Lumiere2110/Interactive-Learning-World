using System.Collections.Generic;
using System.Linq;
using ILW.Algo.Basics;
using ILW.Algo.Core;
using ILW.Algo.Searching;
using ILW.Algo.Structures;
using ILW.Algo.Trees;
using ILW.Algo.Applied;
using ILW.Algo.Graphs;
using ILW.Algo.Sorting;
using ILW.Lab.Content;

namespace ILW.Lab.Quiz
{
    /// <summary>
    /// ALGORITHM LAB の教材のアルゴリズムの一覧（ここに足すと、教材画面・問題・C の検証のテストで使われる）。
    /// </summary>
    public static class AlgorithmCatalog
    {
        public static IReadOnlyList<IArrayAlgorithm> All { get; } = new IArrayAlgorithm[]
        {
            BranchProgram.Instance, LoopProgram.Instance, Recursion.Instance, LinearSearch.Instance, BinarySearch.Instance, StringSearch.Instance,
            BubbleSort.Instance, SelectionSort.Instance, InsertionSort.Instance, MergeSort.Instance, QuickSort.Instance,
            ArrayList.Instance, Stack.Instance, Queue.Instance, LinkedList.Instance, HashTable.Instance,
            BinaryTree.Instance, BinarySearchTree.Instance, MinHeap.Instance, TreeTraversal.Instance,
            BreadthFirst.Instance, DepthFirst.Instance, Dijkstra.Instance, SpanningTree.Instance,
            Greedy.Instance, DynamicProgramming.Instance, Queens.Instance, AStar.Instance,
        };

        public static IArrayAlgorithm Get(string id) =>
            All.FirstOrDefault(a => a.Id == id) ?? throw new KeyNotFoundException("アルゴリズム " + id + " はエンジンに無い。");

        public static bool TryGet(string id, out IArrayAlgorithm algorithm)
        {
            algorithm = All.FirstOrDefault(a => a.Id == id);
            return algorithm != null;
        }

        /// <summary>教材データに必要な文の鍵：アルゴリズムの文と、名前の付いた位置の名前（pointer_名前）。</summary>
        public static IReadOnlyDictionary<string, IReadOnlyCollection<string>> RequiredTexts(IArrayAlgorithm algorithm)
        {
            var d = algorithm.TextKeys.ToDictionary(kv => kv.Key, kv => kv.Value);
            foreach (var p in algorithm.PointerNames) d["pointer_" + p] = new string[0];
            // 問題に使う文：パスの呼び方（パス・分割など）と、「次の処理の予測」の問いと 2 つの答え（比較の処理と同じ値を使う）
            d["pass_word"] = new string[0];
            var compareArgs = algorithm.TextKeys[algorithm.Outcomes[0].yes];
            d["q_compare"] = compareArgs;
            d["q_next_yes"] = compareArgs;
            d["q_next_no"] = compareArgs;
            // データ構造：操作ごとに調べる条件が違うので、2 つ目からの条件にも問いと答えの文を持つ（q_compare_2 など）
            if (algorithm is IStructureAlgorithm)
                for (var o = 1; o < algorithm.Outcomes.Count; o++)
                {
                    var a = algorithm.TextKeys[algorithm.Outcomes[o].yes];
                    d["q_compare_" + (o + 1)] = a;
                    d["q_next_yes_" + (o + 1)] = a;
                    d["q_next_no_" + (o + 1)] = a;
                }
            if (algorithm.ReturnsValue) d["q_predict"] = new[] { "arr", "x" };
            if (algorithm.UsesRange) d["range_label"] = new[] { "lo", "hi" };
            return d;
        }
    }

    /// <summary>
    /// 処理の説明の文（「今の処理」）を作る。文のひな形は教材データ（texts）、差し込む値はエンジンが処理に付けたもの。
    /// 表示側（3D・2D・コード）はこの文をそのまま出す（文を自分で作らない）。どのアルゴリズムでも同じ。
    /// </summary>
    public static class Narration
    {
        /// <summary>位置 k（k 個の処理を終えた後）の説明。k = 0 は始める前。</summary>
        public static string Describe(AlgorithmContent content, Trace trace, int k)
        {
            var e = trace.EventAt(k);
            if (e == null) return content.Text("start", new Dictionary<string, string>());
            if (e.TextKey == null) throw new KeyNotFoundException("処理 " + e + " に説明の文の鍵が無い（エンジンの誤り）。");
            return content.Text(e.TextKey, e.TextArgs);
        }
    }
}
