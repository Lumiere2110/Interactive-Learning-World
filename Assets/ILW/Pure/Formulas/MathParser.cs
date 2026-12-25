using System;
using System.Collections.Generic;
using System.Linq;

namespace ILW.Formulas
{
    /// <summary>
    /// 数式の書き方（TeX に似た小さな書き方）を木にする。記号は Unicode でそのまま書く。
    /// ^{} _{}（上付き・下付き）、\frac{}{}、\binom{}{}、\sqrt{}、\sum \prod \int（_{} ^{} で範囲）、
    /// \matrix{a & b \\ c & d}、\paren{} \square{} \floor{} \ceil{} \abs{}（伸びるかっこ）、\comp（写像の合成）。
    /// 半角の空白は、すき間（折り返せる所）。
    /// </summary>
    public sealed class MathParser
    {
        private readonly string s;
        private int at;

        private MathParser(string source) { s = source; }

        public static MathNode Parse(string source)
        {
            if (string.IsNullOrWhiteSpace(source)) throw new FormatException("数式が空。");
            var p = new MathParser(source.Trim());
            var row = p.Row();
            if (p.at < p.s.Length) throw p.Error("閉じる } が多い");
            return row;
        }

        private FormatException Error(string why) => new FormatException("数式「" + s + "」の " + (at + 1) + " 文字目：" + why + "。");
        private bool Looking(string x) => string.CompareOrdinal(s, at, x, 0, x.Length) == 0;

        private MathRow Row()
        {
            var items = new List<MathNode>();
            while (at < s.Length && s[at] != '}' && s[at] != '&' && !Looking("\\\\"))
            {
                if (s[at] == ' ')
                {
                    while (at < s.Length && s[at] == ' ') at++;
                    items.Add(new MathSpace());
                    continue;
                }
                items.Add(Scripted());
            }
            // 続いた文字は 1 つにまとめる（部品の数を減らす）
            var merged = new List<MathNode>();
            foreach (var i in items)
            {
                if (i is MathSymbol b && merged.Count > 0 && merged[merged.Count - 1] is MathSymbol a) merged[merged.Count - 1] = new MathSymbol(a.Text + b.Text);
                else merged.Add(i);
            }
            return new MathRow(merged);
        }

        private MathNode Scripted()
        {
            var body = Atom();
            MathNode sub = null, sup = null;
            while (at < s.Length && (s[at] == '_' || s[at] == '^'))
            {
                var isSub = s[at] == '_';
                if ((isSub ? sub : sup) != null) throw Error("上付き・下付きが 2 つある");
                at++;
                var x = Atom();
                if (isSub) sub = x; else sup = x;
            }
            if (sub == null && sup == null) return body;
            var big = body is MathSymbol m && (m.Text == "Σ" || m.Text == "Π");
            return new MathScripts(body, sub, sup, big);
        }

        private MathNode Group()
        {
            if (at >= s.Length || s[at] != '{') throw Error("{ が要る");
            at++;
            var r = Row();
            if (at >= s.Length || s[at] != '}') throw Error("閉じる } が無い");
            at++;
            return r.Items.Count == 1 ? r.Items[0] : r;
        }

        private MathNode Atom()
        {
            if (at >= s.Length) throw Error("続きが無い");
            var c = s[at];
            if (c == '{') return Group();
            if (c == '^' || c == '_') throw Error("付ける相手が無い");
            if (c != '\\')
            {
                at++;
                return new MathSymbol(c.ToString());
            }
            var start = ++at;
            while (at < s.Length && s[at] >= 'a' && s[at] <= 'z') at++;
            var name = s.Substring(start, at - start);
            switch (name)
            {
                case "frac": { var a = Group(); return new MathFraction(a, Group(), true); }
                case "binom": { var a = Group(); return new MathFraction(a, Group(), false); }
                case "sqrt": return new MathRoot(Group());
                case "sum": return new MathSymbol("Σ");
                case "prod": return new MathSymbol("Π");
                case "int": return new MathSymbol("∫");
                case "paren": return new MathFence(FenceKind.Paren, Group());
                case "square": return new MathFence(FenceKind.Square, Group());
                case "floor": return new MathFence(FenceKind.Floor, Group());
                case "ceil": return new MathFence(FenceKind.Ceiling, Group());
                case "abs": return new MathFence(FenceKind.Bar, Group());
                case "comp": return new MathDrawn(DrawnSymbol.Compose);
                case "matrix": return Matrix();
                default: at = start; throw Error("\\" + name + " という命令は無い");
            }
        }

        private MathNode Matrix()
        {
            if (at >= s.Length || s[at] != '{') throw Error("{ が要る");
            at++;
            var rows = new List<List<MathNode>> { new List<MathNode>() };
            while (true)
            {
                var cell = Row().Items.ToList();
                while (cell.Count > 0 && cell[0] is MathSpace) cell.RemoveAt(0);
                while (cell.Count > 0 && cell[cell.Count - 1] is MathSpace) cell.RemoveAt(cell.Count - 1);
                rows[rows.Count - 1].Add(new MathRow(cell));
                if (at >= s.Length) throw Error("閉じる } が無い");
                if (s[at] == '}') { at++; break; }
                if (s[at] == '&') at++;
                else { at += 2; rows.Add(new List<MathNode>()); }
            }
            try { return new MathGrid(rows.Select(r => (IReadOnlyList<MathNode>)r).ToList()); }
            catch (ArgumentException e) { throw Error(e.Message.TrimEnd('。')); }
        }
    }
}
