using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Formulas
{
    /// <summary>数式の構造（木）。並べ方は <see cref="MathLayout"/>、書き方は <see cref="MathParser"/>。</summary>
    public abstract class MathNode
    {
        /// <summary>1 行の文字にした形（AI への質問文・読み上げなど、図にできない所で使う）。</summary>
        public abstract string ToPlain();
        /// <summary>1 行の文字にしたとき、かっこで囲まないと意味が変わるか。</summary>
        internal virtual bool NeedsParens => false;
        internal string Grouped => NeedsParens ? "(" + ToPlain() + ")" : ToPlain();
    }

    /// <summary>横に並べる。</summary>
    public sealed class MathRow : MathNode
    {
        public MathRow(IEnumerable<MathNode> items) { Items = items.ToList().AsReadOnly(); }
        public IReadOnlyList<MathNode> Items { get; }
        public override string ToPlain() => string.Concat(Items.Select(i => i.ToPlain()));
        internal override bool NeedsParens => Items.Count > 1 || (Items.Count == 1 && Items[0].NeedsParens);
    }

    /// <summary>そのまま出す文字。</summary>
    public sealed class MathSymbol : MathNode
    {
        public MathSymbol(string text) { Text = text; }
        public string Text { get; }
        public override string ToPlain() => Text;
        internal override bool NeedsParens => Text.Length > 1 && !Text.All(char.IsDigit);
    }

    /// <summary>すき間（行を折り返せる所）。</summary>
    public sealed class MathSpace : MathNode
    {
        public override string ToPlain() => " ";
    }

    /// <summary>上付き・下付き。Limits なら真上・真下に置く（Σ の範囲）。</summary>
    public sealed class MathScripts : MathNode
    {
        public MathScripts(MathNode body, MathNode sub, MathNode sup, bool limits) { Body = body; Sub = sub; Sup = sup; Limits = limits; }
        public MathNode Body { get; }
        public MathNode Sub { get; }
        public MathNode Sup { get; }
        public bool Limits { get; }

        public override string ToPlain()
        {
            if (Limits || Body.ToPlain() == "∫") return Body.ToPlain() + "[" + (Sub == null ? "" : Sub.ToPlain()) + (Sup == null ? "" : " 〜 " + Sup.ToPlain()) + "] ";
            return Body.Grouped + (Sub == null ? "" : "_" + Sub.Grouped) + (Sup == null ? "" : "^" + Sup.Grouped);
        }
    }

    /// <summary>分数。Bar が無ければ、上下に並べてかっこで囲む（組合せの数）。</summary>
    public sealed class MathFraction : MathNode
    {
        public MathFraction(MathNode top, MathNode bottom, bool bar) { Top = top; Bottom = bottom; Bar = bar; }
        public MathNode Top { get; }
        public MathNode Bottom { get; }
        public bool Bar { get; }
        /// <summary>1 行にすると横棒のまとまりが消えるので、指数・根号・分母の中ではかっこで囲む（2^(n/2) と 2^n/2 は違う値）。</summary>
        internal override bool NeedsParens => Bar;
        public override string ToPlain() => Bar ? Top.Grouped + "/" + Bottom.Grouped : "C(" + Top.ToPlain() + ", " + Bottom.ToPlain() + ")";
    }

    /// <summary>平方根。</summary>
    public sealed class MathRoot : MathNode
    {
        public MathRoot(MathNode body) { Body = body; }
        public MathNode Body { get; }
        public override string ToPlain() => "√" + Body.Grouped;
    }

    public enum FenceKind { Paren, Square, Floor, Ceiling, Bar }

    /// <summary>中身の高さに合わせて伸びるかっこ。</summary>
    public sealed class MathFence : MathNode
    {
        public MathFence(FenceKind kind, MathNode body) { Kind = kind; Body = body; }
        public FenceKind Kind { get; }
        public MathNode Body { get; }

        public override string ToPlain()
        {
            var b = Body.ToPlain();
            switch (Kind)
            {
                case FenceKind.Paren: return "(" + b + ")";
                case FenceKind.Square: return "[" + b + "]";
                case FenceKind.Floor: return "切り捨て(" + b + ")";
                case FenceKind.Ceiling: return "切り上げ(" + b + ")";
                default: return "|" + b + "|";
            }
        }
    }

    /// <summary>縦横に並べる（行列）。</summary>
    public sealed class MathGrid : MathNode
    {
        public MathGrid(IReadOnlyList<IReadOnlyList<MathNode>> rows)
        {
            if (rows.Count == 0 || rows.Any(r => r.Count != rows[0].Count)) throw new ArgumentException("行列の列の数がそろっていない。");
            Rows = rows;
        }

        public IReadOnlyList<IReadOnlyList<MathNode>> Rows { get; }
        public override string ToPlain() => "[" + string.Join("; ", Rows.Select(r => string.Join(", ", r.Select(c => c.ToPlain())))) + "]";
    }

    /// <summary>同梱フォントに無いので線で描く記号。</summary>
    public enum DrawnSymbol { Compose }

    public sealed class MathDrawn : MathNode
    {
        public MathDrawn(DrawnSymbol symbol) { Symbol = symbol; }
        public DrawnSymbol Symbol { get; }
        public override string ToPlain() => "○";
    }
}
