using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Algo.Core
{
    /// <summary>
    /// 再帰の教材（第 6 段階）。操作の並びの形で、1 つの操作（fact n・fib n）が関数を 1 回呼ぶ。
    /// 呼び出しは Call（名前が関数、A が引数）と Leave（Result が戻り値）で記録し、表示は記録から呼び出しの木を作る（<see cref="CallTree"/>）。
    /// </summary>
    public interface IRecursionAlgorithm : IStructureAlgorithm
    {
        /// <summary>この書き方で呼ぶ操作の種類の番号。</summary>
        int RunCode(string variantId);

        /// <summary>引数 n の上限（下限は 0）。表示と記録の長さで決めた。</summary>
        int MaxArg(string variantId);

        /// <summary>関数の名前（fact・fib）。</summary>
        string Function(string variantId);
    }

    /// <summary>呼び出しの木の 1 つの呼び出し。</summary>
    public sealed class CallNode
    {
        public int Id;
        /// <summary>呼んだ側の呼び出し（一番外は −1）。</summary>
        public int Parent;
        public string Function;
        public int Arg;
        public int Depth;
        /// <summary>戻り値（まだ戻っていなければ null）。</summary>
        public int? Result;
        /// <summary>親から何番目に呼ばれたか（0 から）。</summary>
        public int ChildIndex;
        public readonly List<int> Children = new List<int>();
    }

    /// <summary>記録の Call・Leave から、処理 k の時点までの呼び出しの木を作る（表示・テスト・問題で共通）。</summary>
    public static class CallTree
    {
        public static List<CallNode> Build(Trace t, int k)
        {
            var nodes = new List<CallNode>();
            var stack = new Stack<int>();
            for (var j = 0; j < Math.Min(k, t.Length); j++)
            {
                var e = t.Events[j];
                if (e.Kind == EventKind.Call)
                {
                    var parent = stack.Count > 0 ? stack.Peek() : -1;
                    var node = new CallNode
                    {
                        Id = nodes.Count, Parent = parent, Function = e.Name, Arg = e.A, Depth = stack.Count,
                        ChildIndex = parent < 0 ? 0 : nodes[parent].Children.Count,
                    };
                    if (parent >= 0) nodes[parent].Children.Add(node.Id);
                    nodes.Add(node);
                    stack.Push(node.Id);
                }
                else if (e.Kind == EventKind.Leave)
                {
                    if (stack.Count == 0) throw new InvalidOperationException("呼び出していないのに戻った（処理 " + j + "）。");
                    nodes[stack.Pop()].Result = e.Result;
                }
            }
            return nodes;
        }

        /// <summary>今動いている呼び出し（一番深い、まだ戻っていない呼び出し。無ければ −1）。</summary>
        public static int Active(IReadOnlyList<CallNode> nodes)
        {
            for (var i = nodes.Count - 1; i >= 0; i--)
                if (nodes[i].Result == null) return i;
            return -1;
        }
    }

    /// <summary>
    /// 文字列の探索の教材（第 6 段階：素朴な方法と KMP 法）。操作 1 = text c（文字列 T の後ろに 1 文字）、2 = pattern c（パターン P の後ろに 1 文字）、3 = search。
    /// 文字は a・b・c で、操作と記録には文字の番号（a = 97。C の char と同じ）を入れる。
    /// </summary>
    public interface IStringSearchAlgorithm : IStructureAlgorithm
    {
        int RunCode(string variantId);

        /// <summary>この書き方が失敗関数 fail を作るか（KMP 法）。</summary>
        bool UsesFail(string variantId);

        /// <summary>画面の読み方（文字列・パターン・今のずれ・fail・見つかった位置）。</summary>
        StringView View(ArrayState state, string variantId);

        /// <summary>文字列とパターンを文字で（問題の文に使う）。例「文字列 T = "abcab"、パターン P = "ab"」。</summary>
        string StringsText(ArrayState state);
    }

    /// <summary>文字列の装置に出すもの。</summary>
    public sealed class StringView
    {
        public string Text = "";
        public string Pattern = "";
        /// <summary>パターンを当てている位置（P[0] が T の何文字目に来るか。当てていなければ −1）。</summary>
        public int Shift = -1;
        /// <summary>パターンの今の位置 j（当てているとき。−1 は無し）。</summary>
        public int J = -1;
        /// <summary>失敗関数（作っている途中なら作った所まで。素朴な方法では null）。</summary>
        public List<int> Fail;
        /// <summary>fail を作っている所（P[j] と P[k]。作っていなければ −1）。</summary>
        public int FailJ = -1, FailK = -1;
        public List<int> Found = new List<int>();
    }

    /// <summary>操作実験で作る文字列とパターン（操作の並びとの変換）。</summary>
    public sealed class StringSpec
    {
        public const int MaxText = 16;
        public const int MaxPattern = 6;
        public const string Alphabet = "abc";

        public string Text = "";
        public string Pattern = "";

        public StringSpec Copy() => new StringSpec { Text = Text, Pattern = Pattern };

        public int[] ToOps(IStringSearchAlgorithm g, string variantId)
        {
            var ops = Text.Select(c => StructureOps.Encode(1, c)).Concat(Pattern.Select(c => StructureOps.Encode(2, c))).ToList();
            ops.Add(StructureOps.Encode(g.RunCode(variantId)));
            return ops.ToArray();
        }

        /// <summary>操作の並びから（text・pattern の文字を順につなぐ。search より後の操作は使わない）。</summary>
        public static StringSpec FromOps(IStringSearchAlgorithm g, IReadOnlyList<int> ops)
        {
            var s = new StringSpec();
            foreach (var op in ops)
            {
                var (code, a, _) = StructureOps.Decode(op);
                if (code == 1) s.Text += (char)a;
                else if (code == 2) s.Pattern += (char)a;
                else break;
            }
            return s;
        }
    }
}
