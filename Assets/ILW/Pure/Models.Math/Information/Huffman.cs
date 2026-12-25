using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using ILW.Models.Math.Numbers;

namespace ILW.Models.Math.Information
{
    /// <summary>情報量（単位はビット。確率は「重み ÷ 重みの合計」で渡す）。</summary>
    public static class Entropy
    {
        /// <summary>自己情報量 −log2 p。起きない事象（p = 0）では決まらない。</summary>
        public static double SelfInformation(Ratio p)
        {
            if (!(p > Ratio.Zero) || p > Ratio.One) throw new ArgumentOutOfRangeException(nameof(p), "確率は 0 より大きく 1 以下。");
            return p == Ratio.One ? 0 : -System.Math.Log(p.ToDouble(), 2);
        }

        /// <summary>エントロピー H = Σ −p log2 p（p = 0 の項は 0 とする）。</summary>
        public static double Of(IReadOnlyList<int> weights)
        {
            var total = Total(weights);
            return weights.Where(w => w > 0).Sum(w => (double)w / total * SelfInformation(new Ratio(w, total)));
        }

        internal static int Total(IReadOnlyList<int> weights)
        {
            if (weights.Any(w => w < 0)) throw new ArgumentException("重みは 0 以上。");
            var total = weights.Sum();
            if (total == 0) throw new ArgumentException("重みがすべて 0。");
            return total;
        }
    }

    /// <summary>ハフマン木の節。葉なら Symbol が記号の番号、枝なら −1。</summary>
    public sealed class HuffmanNode
    {
        internal HuffmanNode(int symbol, int weight, int order) { Symbol = symbol; Weight = weight; Order = order; }
        internal HuffmanNode(HuffmanNode zero, HuffmanNode one, int order) : this(-1, zero.Weight + one.Weight, order) { Zero = zero; One = one; }
        public int Symbol { get; }
        public int Weight { get; }
        public HuffmanNode Zero { get; }
        public HuffmanNode One { get; }
        public bool IsLeaf => Symbol >= 0;

        /// <summary>できた順（葉は記号の番号、枝はそのあと）。同じ重みのときの選び方を 1 通りに決める。</summary>
        public int Order { get; }
    }

    /// <summary>
    /// ハフマン符号。いちばん軽い 2 つをくり返しまとめる。重みが同じときは先にできた節を選び、先に選んだほうを 0 にする
    /// （別の決め方だと符号は変わるが、平均の長さは変わらない）。重み 0 の記号には符号を付けない。
    /// 記号が 1 種類だけのときは、長さ 1 の「0」とする（長さ 0 では何個送ったか分からないため）。
    /// </summary>
    public sealed class HuffmanCode
    {
        private readonly string[] codes;
        private readonly int[] weights;

        public HuffmanCode(IReadOnlyList<int> weights)
        {
            Entropy.Total(weights);
            this.weights = weights.ToArray();
            codes = new string[weights.Count];
            var nodes = Enumerable.Range(0, weights.Count).Where(i => weights[i] > 0).Select(i => new HuffmanNode(i, weights[i], i)).ToList();
            var order = weights.Count;
            var merges = new List<HuffmanNode>();
            while (nodes.Count > 1)
            {
                var two = nodes.OrderBy(n => n.Weight).ThenBy(n => n.Order).Take(2).ToList();
                var joined = new HuffmanNode(two[0], two[1], order++);
                nodes.Remove(two[0]);
                nodes.Remove(two[1]);
                nodes.Add(joined);
                merges.Add(joined);
            }
            Root = nodes[0];
            Merges = merges;
            if (Root.IsLeaf) codes[Root.Symbol] = "0"; else Assign(Root, "");
        }

        private void Assign(HuffmanNode n, string code)
        {
            if (n.IsLeaf) { codes[n.Symbol] = code; return; }
            Assign(n.Zero, code + "0");
            Assign(n.One, code + "1");
        }

        public HuffmanNode Root { get; }

        /// <summary>まとめた順。</summary>
        public IReadOnlyList<HuffmanNode> Merges { get; }

        /// <summary>記号ごとの符号（重み 0 の記号は null）。</summary>
        public IReadOnlyList<string> Codes => codes;

        /// <summary>1 記号あたりの平均の長さ。</summary>
        public Ratio AverageLength => new Ratio(Enumerable.Range(0, codes.Length).Where(i => codes[i] != null).Sum(i => weights[i] * codes[i].Length), weights.Sum());

        public string Encode(IEnumerable<int> symbols)
        {
            var text = new StringBuilder();
            foreach (var s in symbols) text.Append(codes[s] ?? throw new ArgumentException("符号の無い記号 " + s));
            return text.ToString();
        }

        /// <summary>0 と 1 の列を記号に戻す。途中で終わる列や、木に無い列は false。</summary>
        public bool TryDecode(string bits, out IReadOnlyList<int> symbols)
        {
            var list = new List<int>();
            symbols = list;
            var at = Root;
            foreach (var c in bits)
            {
                if (c != '0' && c != '1') return false;
                if (Root.IsLeaf) { if (c == '1') return false; list.Add(Root.Symbol); continue; }
                at = c == '0' ? at.Zero : at.One;
                if (at.IsLeaf) { list.Add(at.Symbol); at = Root; }
            }
            return at == Root;
        }

        /// <summary>どの符号も、ほかの符号の先頭になっていないか（区切りなしで読める条件）。</summary>
        public static bool IsPrefixFree(IReadOnlyList<string> codes) =>
            !Enumerable.Range(0, codes.Count).Any(i => Enumerable.Range(0, codes.Count).Any(j => i != j && codes[j].StartsWith(codes[i], StringComparison.Ordinal)));

        /// <summary>クラフトの和 Σ 2^(−長さ)。1 以下なら、その長さの語頭符号が作れる。</summary>
        public static Ratio KraftSum(IEnumerable<int> lengths) => lengths.Aggregate(Ratio.Zero, (a, n) => a + new Ratio(1, 2).Pow(n));
    }
}
