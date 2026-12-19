using System.Collections.Generic;
using System.Linq;
using System.Text;
using ILW.Algo.Core;
using NUnit.Framework;

namespace ILW.Tests.Pure.CodeLab
{
    /// <summary>
    /// 乱数で作ったプログラムを gcc と仮想機械で動かして比べる（設計書 docs/CODE_LAB_DESIGN.md 8 章の 1）。
    /// 作るプログラムは未定義動作にならないように作る：変数はいつも −10006〜10006（代入のたびに % 10007）、
    /// かけ算は 2 つの「葉」どうしだけ、割る数は (x % 7 + 8) で 2〜14、ずらす数は 0〜7、配列の添字は 0〜7、
    /// 関数は副作用が無い（評価の順で結果が変わらない）。
    /// </summary>
    public class CLangRandomTests
    {
        private sealed class Gen
        {
            private readonly SplitMix64 rng;
            private readonly string p;
            private readonly StringBuilder sb = new StringBuilder();
            private List<string> readable;
            private List<string> writable;
            private int loopDepth;
            private int budget;

            public Gen(SplitMix64 r, string prefix) { rng = r; p = prefix; }

            private int R(int lo, int hi) => rng.NextInt(lo, hi);
            private T Pick<T>(IList<T> list) => list[R(0, list.Count - 1)];

            private string Leaf()
            {
                switch (R(0, 7))
                {
                    case 0: return R(-100, 100).ToString();
                    case 1: return R(0, 9).ToString();
                    case 2: return p + "arr[" + Index() + "]";
                    case 3: return p + "f(" + Pick(readable) + ", " + R(-9, 9) + ")";
                    case 4: return p + "s." + (R(0, 1) == 0 ? "a" : "b");
                    default: return Pick(readable);
                }
            }

            private string Index() => "((" + Pick(readable) + ") % 8 + 8) % 8";

            private string Div() => "((" + Leaf() + ") % 7 + 8)";

            private string Term()
            {
                switch (R(0, 17))
                {
                    case 0: return "(" + Leaf() + ") * (" + Leaf() + ")";
                    case 1: return "(" + Leaf() + ") / " + Div();
                    case 2: return "(" + Leaf() + ") % " + Div();
                    case 3: return "((" + Leaf() + ") & (" + Leaf() + "))";
                    case 4: return "((" + Leaf() + ") | (" + Leaf() + "))";
                    case 5: return "((" + Leaf() + ") ^ (" + Leaf() + "))";
                    case 6: return "(((" + Leaf() + ") & 255) << ((" + Leaf() + ") & 7))";
                    case 7: return "(((" + Leaf() + ") & 32767) >> ((" + Leaf() + ") & 7))";
                    case 8: return "((" + Leaf() + ") < (" + Leaf() + "))";
                    case 9: return "((" + Leaf() + ") == (" + Leaf() + "))";
                    case 10: return "((" + Leaf() + ") ? (" + Leaf() + ") : (" + Leaf() + "))";
                    case 11: return "(-(" + Leaf() + "))";
                    case 12: return "(!(" + Leaf() + "))";
                    case 13: return "((" + Leaf() + ") && (" + Leaf() + "))";
                    case 14: return "((" + Leaf() + ") || (" + Leaf() + "))";
                    case 15: return "(~(" + Leaf() + "))";
                    default: return Leaf();
                }
            }

            private string Expr()
            {
                var s = Term();
                var n = R(0, 3);
                for (var i = 0; i < n; i++) s += (R(0, 1) == 0 ? " + " : " - ") + Term();
                return s;
            }

            private void Line(int indent, string s) => sb.Append(' ', indent * 4).Append(s).Append('\n');

            private void Statements(int indent, int count)
            {
                for (var i = 0; i < count && budget > 0; i++, budget--)
                {
                    var k = R(0, 11);
                    if (k <= 4) Line(indent, Pick(writable) + " = (" + Expr() + ") % 10007;");
                    else if (k == 5) Line(indent, p + "arr[" + Index() + "] = (" + Expr() + ") % 10007;");
                    else if (k == 6) Line(indent, p + "s." + (R(0, 1) == 0 ? "a" : "b") + " = (" + Expr() + ") % 10007;");
                    else if (k == 7) Line(indent, "printf(\"" + p + "%d\\n\", " + Expr() + ");");
                    else if (k == 8)
                    {
                        Line(indent, "if (" + Term() + ") {");
                        Statements(indent + 1, R(1, 3));
                        if (R(0, 1) == 0) { Line(indent, "} else {"); Statements(indent + 1, R(1, 3)); }
                        Line(indent, "}");
                    }
                    else if (k == 9 && loopDepth < 2)
                    {
                        var v = p + "i" + loopDepth;
                        Line(indent, "for (" + v + " = 0; " + v + " < " + R(0, 5) + "; " + v + "++) {");
                        loopDepth++;
                        readable.Add(v);
                        Statements(indent + 1, R(1, 4));
                        readable.Remove(v);
                        loopDepth--;
                        Line(indent, "}");
                    }
                    else if (k == 10) Line(indent, p + "h(" + p + "arr, " + Pick(readable) + ");");
                    else Line(indent, "printf(\"" + p + "%d %d\\n\", " + Pick(readable) + ", " + p + "arr[" + Index() + "]);");
                }
            }

            public string Program()
            {
                var globals = new List<string> { p + "g0", p + "g1", p + "g2" };
                sb.Append("int " + string.Join(", ", globals) + " = " + R(-50, 50) + ";\n");
                sb.Append("int " + p + "arr[8] = {" + string.Join(", ", Enumerable.Range(0, R(1, 8)).Select(_ => R(-99, 99))) + "};\n");
                sb.Append("struct " + p + "pair { int a; int b; } " + p + "s;\n");
                readable = new List<string> { "a", "b" }.Concat(globals).ToList();
                writable = new List<string>();
                sb.Append("int " + p + "f(int a, int b)\n{\n");
                sb.Append("    return (" + ExprNoCall() + ") % 10007;\n}\n");
                sb.Append("void " + p + "h(int *q, int k)\n{\n    q[((k) % 8 + 8) % 8] = (q[0] + k * 3) % 10007;\n}\n");
                sb.Append("void " + p + "main(void)\n{\n");
                var locals = new List<string> { p + "v0", p + "v1", p + "v2", p + "v3" };
                Line(1, "int " + string.Join(", ", locals.Select(v => v + " = " + R(-20, 20))) + ";");
                Line(1, "int " + p + "i0, " + p + "i1;");
                readable = locals.Concat(globals).ToList();
                writable = locals.Concat(globals).ToList();
                budget = 40;
                Statements(1, R(8, 20));
                Line(1, "printf(\"" + p + "end %d %d %d %d %d %d %d %d %d\\n\", " + string.Join(", ", locals.Concat(globals)) + ", " + p + "s.a, " + p + "s.b);");
                Line(1, "printf(\"" + p + "arr" + string.Concat(Enumerable.Repeat(" %d", 8)) + "\\n\", " + string.Join(", ", Enumerable.Range(0, 8).Select(i => p + "arr[" + i + "]")) + ");");
                sb.Append("}\n");
                return sb.ToString();
            }

            private string ExprNoCall()
            {
                // f の中では f を呼ばない（再帰で終わらなくなるのを避ける）
                var saved = readable;
                var s = Expr();
                while (s.Contains(p + "f(")) s = Expr();
                readable = saved;
                return s;
            }
        }

        /// <summary>count 個のプログラムを 1 つのファイルにまとめる（gcc の呼び出しを減らすため）。</summary>
        internal static string Bundle(ulong seed, int count)
        {
            var rng = new SplitMix64(seed);
            var sb = new StringBuilder("#include <stdio.h>\n");
            for (var k = 0; k < count; k++) sb.Append(new Gen(rng, "p" + k + "_").Program());
            sb.Append("int main(void)\n{\n");
            for (var k = 0; k < count; k++) sb.Append("    p" + k + "_main();\n");
            sb.Append("    return 0;\n}\n");
            return sb.ToString();
        }

        [Test]
        public void RandomProgramsMatchGcc()
        {
            // 8 個のファイル × 50 個 = 400 個のプログラム
            var files = Enumerable.Range(0, 8).Select(i => new CLangCheck.Program("乱数のプログラム（種 " + (9000 + i) + "）", Bundle(9000UL + (ulong)i, 50))).ToList();
            CLangCheck.AllSame(files);
        }

        [Test]
        public void GeneratorIsDeterministic() => Assert.That(Bundle(1, 3), Is.EqualTo(Bundle(1, 3)));
    }
}
