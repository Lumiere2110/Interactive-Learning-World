using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ILW.Algo.Core
{
    /// <summary>データ構造の操作の種類（push・pop など）。Name は C の関数名、Label は画面の名前。</summary>
    public sealed class StructureOp
    {
        public StructureOp(int code, string name, string label, params string[] argNames)
        {
            if (code < 1 || code > 99) throw new ArgumentOutOfRangeException(nameof(code));
            Code = code; Name = name; Label = label; ArgNames = argNames;
        }

        public int Code { get; }
        public string Name { get; }
        public string Label { get; }
        /// <summary>引数の名前（0〜2 個。例 x、i）。</summary>
        public IReadOnlyList<string> ArgNames { get; }
    }

    /// <summary>
    /// データ構造の教材の共通の形（Phase 5 第 3 段階）。入力の配列の 1 つの要素が 1 つの操作で、
    /// 操作の種類と引数を「種類 × 10000 ＋ 引数1 × 100 ＋ 引数2」に詰めて表す（引数は 0〜99）。
    /// 最初の状態は空のデータ構造。各操作は Pass の処理で始まり、Return の処理（返す値）で終わる。
    /// </summary>
    public interface IStructureAlgorithm : IArrayAlgorithm
    {
        IReadOnlyList<StructureOp> Operations { get; }

        /// <summary>入れられる数（配列の大きさ・ノードの数の上限）。</summary>
        int Capacity { get; }

        /// <summary>この書き方がノードのつながり（連結リスト）で表すか（表示を連結リストの形にする）。</summary>
        bool UsesLinks(string variantId);

        /// <summary>C のコードの配列の名前（表に stack[0] のように出す）。ノードで作る書き方では使わない。</summary>
        string ArrayName(string variantId);

        /// <summary>つながりの行（表示の名前と、先頭を持つポインタの名前）。ノードで作る書き方だけ（配列で作るなら空）。</summary>
        IReadOnlyList<(string label, string pointer)> Chains(string variantId);

        /// <summary>中身を、C のテスト用の main が出すのと同じ形で書く（" 3 5"。C の実行と突き合わせる）。</summary>
        string Dump(ArrayState state, string variantId);

        /// <summary>中身を画面と問題に出す形で書く（例 [3, 5]、3 → 5 → NULL）。</summary>
        string Show(ArrayState state, string variantId);

        /// <summary>問題・テストに使う操作の並び（同じ乱数なら同じ並び）。</summary>
        int[] RandomOps(SplitMix64 rng, int count, string variantId);
    }

    /// <summary>操作の詰め方と、文字（"push 3"）との変換。</summary>
    public static class StructureOps
    {
        public static int Encode(int code, int a = 0, int b = 0)
        {
            if (a < 0 || a > 99 || b < 0 || b > 99) throw new ArgumentOutOfRangeException(nameof(a), "引数は 0〜99。");
            return code * 10000 + a * 100 + b;
        }

        public static (int code, int a, int b) Decode(int op) => (op / 10000, op / 100 % 100, op % 100);

        public static StructureOp Find(IStructureAlgorithm s, int code) =>
            s.Operations.FirstOrDefault(o => o.Code == code) ?? throw new ArgumentException("操作の種類 " + code + " は無い。");

        /// <summary>1 つの操作を文字にする（push 3、insert_at 2, 7、pop）。</summary>
        public static string Format(IStructureAlgorithm s, int op)
        {
            var (code, a, b) = Decode(op);
            var o = Find(s, code);
            var args = new[] { a, b }.Take(o.ArgNames.Count).Select(v => v.ToString(CultureInfo.InvariantCulture));
            return o.Name + (o.ArgNames.Count > 0 ? " " + string.Join(", ", args) : "");
        }

        public static string FormatAll(IStructureAlgorithm s, IEnumerable<int> ops) => string.Join("、", ops.Select(o => Format(s, o)));

        /// <summary>文字（"push 3"、"insert_at 2, 7"）から操作へ。知らない操作・引数の数の違いは例外。</summary>
        public static int Parse(IStructureAlgorithm s, string text)
        {
            var parts = text.Trim().Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
            var o = s.Operations.FirstOrDefault(x => x.Name == parts[0]) ?? throw new FormatException("操作 " + parts[0] + " は無い（" + text + "）。");
            if (parts.Length - 1 != o.ArgNames.Count) throw new FormatException("操作 " + o.Name + " の引数は " + o.ArgNames.Count + " 個（" + text + "）。");
            var args = parts.Skip(1).Select(p => int.Parse(p, CultureInfo.InvariantCulture)).ToArray();
            return Encode(o.Code, args.Length > 0 ? args[0] : 0, args.Length > 1 ? args[1] : 0);
        }
    }

    /// <summary>データ構造の教材の共通部分（探す値・範囲・最後に返す値は使わない。予測の問題は操作ごとの区切りで作る）。</summary>
    public abstract class StructureBase
    {
        public bool UsesTarget => false;
        public bool NeedsSortedInput => false;
        public bool ReturnsValue => false;
        public bool UsesRange => false;

        public IReadOnlyList<(int value, string textKey, IReadOnlyDictionary<string, string> args)> WrongReturns(Trace trace, int target) =>
            new (int, string, IReadOnlyDictionary<string, string>)[0];

        protected static string S(int v) => v.ToString(CultureInfo.InvariantCulture);

        /// <summary>空いているマスのうち、いちばん小さい番号（malloc の代わり：どこに作られるかは決まっていない）。</summary>
        protected static int FreeSlot(bool[] used)
        {
            for (var k = 0; k < used.Length; k++) if (!used[k]) return k;
            throw new InvalidOperationException("ノードを置ける数（" + used.Length + " 個）を超えた。");
        }
    }
}

namespace ILW.Algo.Core
{
    /// <summary>
    /// 木の教材（Phase 5 第 4 段階）。データ構造と同じ「操作の並び」の形で、表示を木の形にする。
    /// ノードで作る木（left・right のつながり）は RootPointer、配列で作る木（ヒープ：位置 i の子は 2i+1・2i+2）は SizePointer を使う。
    /// </summary>
    public interface ITreeAlgorithm : IStructureAlgorithm
    {
        /// <summary>根を持つポインタの名前（ノードで作る木）。配列で作る木では null。</summary>
        string RootPointer(string variantId);

        /// <summary>配列で作る木の、要素の数を持つ名前の付いた位置（ヒープの n）。ノードで作る木では null。</summary>
        string SizePointer(string variantId);

        /// <summary>画面に出す並び（キュー・訪れた順）の名前と表示の名前。無ければ空。</summary>
        IReadOnlyList<(string list, string label)> ShownLists(string variantId);
    }

    /// <summary>ノードで作る木の読み方（表示・C との突き合わせ・テストで共通）。</summary>
    public static class TreeShape
    {
        /// <summary>行きがけ順に、ノードは " 値"、NULL は " ." で書く（C のテスト用の main と同じ形。形まで一意に決まる）。</summary>
        public static string Dump(ArrayState s, int root)
        {
            var sb = new System.Text.StringBuilder();
            Walk(s, root, sb, 0);
            return sb.ToString();
        }

        private static void Walk(ArrayState s, int t, System.Text.StringBuilder sb, int depth)
        {
            if (depth > s.Count) throw new InvalidOperationException("木のつながりが輪になっている（記録の誤り）。");
            if (t < 0) { sb.Append(" ."); return; }
            sb.Append(' ').Append(s[t].ToString(CultureInfo.InvariantCulture));
            Walk(s, s.Left[t], sb, depth + 1);
            Walk(s, s.Right[t], sb, depth + 1);
        }

        /// <summary>木を文字で：葉は値だけ、子があれば 値(左, 右)、無い子は「・」。空の木は「空」。</summary>
        public static string Show(ArrayState s, int root) => root < 0 ? "空" : Text(s, root, 0);

        private static string Text(ArrayState s, int t, int depth)
        {
            if (depth > s.Count) throw new InvalidOperationException("木のつながりが輪になっている（記録の誤り）。");
            if (t < 0) return "・";
            var v = s[t].ToString(CultureInfo.InvariantCulture);
            if (s.Left[t] < 0 && s.Right[t] < 0) return v;
            return v + "(" + Text(s, s.Left[t], depth + 1) + ", " + Text(s, s.Right[t], depth + 1) + ")";
        }

        /// <summary>根からたどれるノード（行きがけ順）。</summary>
        public static List<int> Nodes(ArrayState s, int root)
        {
            var list = new List<int>();
            void Go(int t) { if (t < 0) return; if (list.Count > s.Count) throw new InvalidOperationException("木のつながりが輪になっている。"); list.Add(t); Go(s.Left[t]); Go(s.Right[t]); }
            Go(root);
            return list;
        }

        /// <summary>配列で作る木（ヒープ）を文字で：位置 0 から n−1 を木の形に。</summary>
        public static string ShowHeap(ArrayState s, int n)
        {
            if (n <= 0) return "空";
            string Go(int i)
            {
                var v = s[i].ToString(CultureInfo.InvariantCulture);
                int l = 2 * i + 1, r = 2 * i + 2;
                if (l >= n) return v;
                return v + "(" + Go(l) + ", " + (r < n ? Go(r) : "・") + ")";
            }
            return Go(0);
        }
    }
}
