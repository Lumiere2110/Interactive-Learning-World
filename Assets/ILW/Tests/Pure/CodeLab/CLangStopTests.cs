using System.Diagnostics;
using System.Linq;
using ILW.CLang;
using NUnit.Framework;

namespace ILW.Tests.Pure.CodeLab
{
    /// <summary>
    /// 止めるべきところで止まり、行と種類が正しいこと（設計書 docs/CODE_LAB_DESIGN.md 4・5 章、8 章の 2・3）。
    /// 実行の誤りは、上限を設計書の値（CLimits.Default）にして調べる。
    /// </summary>
    public class CLangStopTests
    {
        private const string H = "#include <stdio.h>\n#include <stdlib.h>\n";

        /// <summary>実行して止まること：種類・行（H の 2 行を除いて、本文の何行目か）・説明に含む言葉。</summary>
        private static void Stops(string body, CErrorKind kind, int line, string words, string input = "")
        {
            var r = CRunner.Run(H + body, input, CLimits.Default);
            Assert.That(r.CompileErrors, Is.Empty, "翻訳で止まった：" + string.Join(" / ", r.CompileErrors));
            Assert.That(r.RuntimeError, Is.Not.Null, "止まらなかった。出力：" + r.Output);
            Assert.That(r.RuntimeError.Kind, Is.EqualTo(kind), r.RuntimeError.ToString());
            Assert.That(r.RuntimeError.Line - 2, Is.EqualTo(line), r.RuntimeError.ToString());
            Assert.That(r.RuntimeError.Message, Does.Contain(words), r.RuntimeError.ToString());
        }

        /// <summary>翻訳で止まること（最初の誤り）。</summary>
        private static void Rejects(string body, CErrorKind kind, int line, string words)
        {
            var r = CRunner.Compile(H + body);
            Assert.That(r.Errors, Is.Not.Empty, "翻訳できてしまった。");
            var e = r.Errors[0];
            Assert.That(e.Kind, Is.EqualTo(kind), e.ToString());
            Assert.That(e.Line - 2, Is.EqualTo(line), e.ToString());
            Assert.That(e.Message, Does.Contain(words), e.ToString());
        }

        // ---- 未定義動作（4 章）----

        [Test] public void ReadPastArrayEnd() =>
            Stops("int main(void)\n{\n int a[8], i, s = 0;\n for (i = 0; i < 8; i++) a[i] = i;\n for (i = 0; i <= 8; i++) s += a[i];\n return s;\n}", CErrorKind.Undefined, 5, "a[8]");

        [Test] public void WriteBeforeArrayStart() =>
            Stops("int a[4];\nint main(void)\n{\n int i = 0;\n a[i - 1] = 5;\n return 0;\n}", CErrorKind.Undefined, 5, "配列 a（要素 4 個");

        [Test] public void ReadUninitializedLocal() =>
            Stops("int main(void)\n{\n int x, y = 1;\n y = y + x;\n return y;\n}", CErrorKind.Undefined, 4, "x は、値を入れる前に読まれた");

        [Test] public void ReadUninitializedArrayElement() =>
            Stops("int main(void)\n{\n int a[3];\n a[0] = 1; a[2] = 3;\n printf(\"%d\\n\", a[0] + a[1]);\n return 0;\n}", CErrorKind.Undefined, 5, "a[1]");

        [Test] public void LoopVariableIsFreshEachTime() =>
            Stops("int main(void)\n{\n int i;\n for (i = 0; i < 2; i++) {\n  int t;\n  if (i == 0) t = 5;\n  printf(\"%d\\n\", t);\n }\n return 0;\n}", CErrorKind.Undefined, 7, "t は、値を入れる前に");

        [Test] public void GlobalsStartAtZero()
        {
            var r = CRunner.Run(H + "int g; int a[3]; int *p;\nint main(void) { printf(\"%d %d %d\\n\", g, a[2], p == NULL); return 0; }");
            Assert.That(r.Finished, Is.True, CLangCheck.Describe(r));
            Assert.That(r.Output, Is.EqualTo("0 0 1\n"));
        }

        [Test] public void NullDereference() =>
            Stops("struct node { int v; struct node *next; };\nint main(void)\n{\n struct node *p = NULL;\n return p->v;\n}", CErrorKind.Undefined, 5, "NULL ポインタのメンバー");

        [Test] public void NullStar() =>
            Stops("int main(void)\n{\n int *p = NULL;\n *p = 3;\n return 0;\n}", CErrorKind.Undefined, 4, "NULL ポインタの指す先を書こう");

        [Test] public void UseAfterFree() =>
            Stops("int main(void)\n{\n int *p = malloc(sizeof(int));\n *p = 1;\n free(p);\n return *p;\n}", CErrorKind.Undefined, 6, "free した記憶");

        [Test] public void DoubleFree() =>
            Stops("int main(void)\n{\n int *p = malloc(8);\n free(p);\n free(p);\n return 0;\n}", CErrorKind.Undefined, 5, "2 回 free");

        [Test] public void FreeNotFromMalloc() =>
            Stops("int main(void)\n{\n int x = 1;\n free(&x);\n return 0;\n}", CErrorKind.Undefined, 4, "malloc で確保したものではない");

        [Test] public void FreeMiddleOfBlock() =>
            Stops("int main(void)\n{\n int *p = malloc(16);\n free(p + 1);\n return 0;\n}", CErrorKind.Undefined, 4, "先頭");

        [Test] public void MallocBlockOverrun() =>
            Stops("int main(void)\n{\n int *p = malloc(3 * sizeof(int));\n p[3] = 1;\n return 0;\n}", CErrorKind.Undefined, 4, "malloc で確保した記憶（12 バイト）");

        [Test] public void DanglingLocalPointer() =>
            Stops("int *f(void) { int x = 5; return &x; }\nint main(void)\n{\n int *p = f();\n return *p;\n}", CErrorKind.Undefined, 5, "もう無くなったローカル変数");

        [Test] public void IntOverflowAdd() =>
            Stops("int main(void)\n{\n int x = 2147483647;\n x = x + 1;\n return 0;\n}", CErrorKind.Undefined, 4, "あふれ");

        [Test] public void IntOverflowMul() =>
            Stops("int main(void)\n{\n int i, x = 1;\n for (i = 0; i < 40; i++) x *= 3;\n return 0;\n}", CErrorKind.Undefined, 4, "あふれ");

        [Test] public void IntOverflowIncrement() =>
            Stops("int main(void)\n{\n int x = 2147483647;\n x++;\n return 0;\n}", CErrorKind.Undefined, 4, "あふれ");

        [Test] public void DivideByZero() =>
            Stops("int main(void)\n{\n int a = 5, b = 0;\n printf(\"%d\\n\", a / b);\n return 0;\n}", CErrorKind.Undefined, 4, "0 で割った");

        [Test] public void ModByZero() =>
            Stops("int main(void)\n{\n int a = 5, b = 0;\n return a % b;\n}", CErrorKind.Undefined, 4, "0 で割った余り");

        [Test] public void ShiftTooFar() =>
            Stops("int main(void)\n{\n int s = 32;\n return 1 << s;\n}", CErrorKind.Undefined, 4, "0〜31");

        [Test] public void MissingReturnValueUsed() =>
            Stops("int f(int x) { if (x > 0) return 1; }\nint main(void)\n{\n int y = f(-1);\n return y;\n}", CErrorKind.Undefined, 1, "return をせずに終わった");

        [Test] public void MissingReturnValueUnusedIsFine()
        {
            var r = CRunner.Run(H + "int f(int x) { if (x > 0) return 1; }\nint main(void) { f(-1); printf(\"ok\\n\"); return 0; }");
            Assert.That(r.Finished, Is.True, CLangCheck.Describe(r));
        }

        [Test] public void WriteStringLiteral() =>
            Stops("int main(void)\n{\n char *s = \"abc\";\n s[0] = 'x';\n return 0;\n}", CErrorKind.Undefined, 4, "文字列リテラル");

        [Test] public void PointerCompareDifferentArrays() =>
            Stops("int a[3], b[3];\nint main(void)\n{\n int *p = a, *q = b;\n return p < q;\n}", CErrorKind.Undefined, 5, "別々の配列");

        [Test] public void PointerOutsideArray() =>
            Stops("int a[3];\nint main(void)\n{\n int *p = a + 4;\n return 0;\n}", CErrorKind.Undefined, 4, "外を指す");

        [Test] public void UnsequencedModification() =>
            Rejects("int main(void)\n{\n int i = 1;\n i = i++;\n return i;\n}", CErrorKind.Undefined, 4, "2 回変えている");

        [Test] public void UnsequencedReadAndWrite() =>
            Rejects("int main(void)\n{\n int a[4], i = 1;\n a[i] = i++;\n return 0;\n}", CErrorKind.Undefined, 4, "同じ式の別の場所");

        [Test] public void SequencedForms()
        {
            var r = CRunner.Run(H + "int main(void)\n{\n int i = 1, a[5] = {0};\n i = i + 1;\n i += i;\n a[i] = i;\n i++ && i;\n i = (i++, i + 1);\n printf(\"%d %d\\n\", i, a[4]);\n return 0;\n}");
            Assert.That(r.Finished, Is.True, CLangCheck.Describe(r));
            Assert.That(r.Output, Is.EqualTo("7 4\n"));
        }

        [Test] public void MemoryLeakIsANoteNotAStop()
        {
            var r = CRunner.Run(H + "int main(void)\n{\n int *p = malloc(40);\n p[0] = 1;\n return 0;\n}");
            Assert.That(r.Finished, Is.True, CLangCheck.Describe(r));
            Assert.That(r.Notes.Single(), Does.Contain("free していない記憶が 1 個（合わせて 40 バイト）"));
        }

        // ---- 上限（5 章）----

        [Test] public void InfiniteLoopStopsQuickly()
        {
            var sw = Stopwatch.StartNew();
            Stops("int main(void)\n{\n int x = 0;\n while (1) {\n  x = 1 - x;\n }\n return 0;\n}", CErrorKind.Limit, 4, "無限ループかもしれない");
            Assert.That(sw.Elapsed.TotalSeconds, Is.LessThan(5), "止まるまでの時間（この PC の目安は 1 秒以内）");
        }

        [Test] public void DeepRecursionStops() =>
            Stops("int f(int n) { return f(n + 1) + 1; }\nint main(void)\n{\n return f(0);\n}", CErrorKind.Limit, 1, "呼び出しが深すぎる");

        [Test] public void HugeMallocStops() =>
            Stops("int main(void)\n{\n char *p = malloc(100000);\n return 0;\n}", CErrorKind.Limit, 3, "大きすぎる");

        [Test] public void TotalMemoryStops() =>
            Stops("int main(void)\n{\n int i;\n for (i = 0; i < 100; i++) malloc(60000);\n return 0;\n}", CErrorKind.Limit, 4, "記憶の合計");

        [Test] public void HugeArrayRejected() =>
            Rejects("int big[100000];\nint main(void) { return 0; }", CErrorKind.Limit, 1, "大きすぎる");

        [Test] public void OutputLimitStops() =>
            Stops("int main(void)\n{\n while (1) printf(\"0123456789\");\n return 0;\n}", CErrorKind.Limit, 3, "出力が上限");

        [Test] public void LongSourceRejected()
        {
            var r = CRunner.Compile(string.Concat(Enumerable.Repeat("\n", 500)) + "int main(void) { return 0; }");
            Assert.That(r.Errors.Single().Kind, Is.EqualTo(CErrorKind.Limit));
        }

        // ---- 文法・書き方の誤り（8 章の 3）----

        [Test] public void MissingSemicolonPointsAtLine() =>
            Rejects("int main(void)\n{\n int x = 1\n return x;\n}", CErrorKind.Syntax, 3, "「;」が無い");

        [Test] public void UnclosedBrace() =>
            Rejects("int main(void)\n{\n if (1) {\n return 0;\n}", CErrorKind.Syntax, 2, "閉じていない");

        [Test] public void UndeclaredVariable() =>
            Rejects("int main(void)\n{\n int x = 1;\n return x + y;\n}", CErrorKind.Semantic, 4, "y は宣言されていない");

        [Test] public void PointerFromInt() =>
            Rejects("int main(void)\n{\n int x = 3;\n int *p = x;\n return 0;\n}", CErrorKind.Semantic, 4, "ポインタ int * に数は入れられない");

        [Test] public void WrongArgumentCount() =>
            Rejects("int f(int a, int b) { return a + b; }\nint main(void)\n{\n return f(1);\n}", CErrorKind.Semantic, 4, "引数は 2 個");

        [Test] public void UnsupportedDouble() =>
            Rejects("int main(void)\n{\n double x = 1;\n return 0;\n}", CErrorKind.Unsupported, 3, "double");

        [Test] public void UnsupportedSwitch() =>
            Rejects("int main(void)\n{\n int x = 1;\n switch (x) { }\n return 0;\n}", CErrorKind.Unsupported, 4, "switch");

        [Test] public void FullWidthCharacter() =>
            Rejects("int main(void)\n{\n int x　= 1;\n return 0;\n}", CErrorKind.Syntax, 3, "全角");

        [Test] public void PrintfNeedsInclude()
        {
            var r = CRunner.Compile("int main(void) { printf(\"x\"); return 0; }");
            Assert.That(r.Errors.Single().Message, Does.Contain("#include <stdio.h>"));
        }

        [Test] public void PrintfFormatCountChecked() =>
            Rejects("int main(void)\n{\n printf(\"%d %d\\n\", 1);\n return 0;\n}", CErrorKind.Semantic, 3, "合わない");

        [Test] public void MissingMain()
        {
            var r = CRunner.Compile(H + "int f(void) { return 0; }");
            Assert.That(r.Errors.Single().Message, Does.Contain("main 関数が無い"));
        }

        [Test] public void SeveralErrorsAreCollected()
        {
            var r = CRunner.Compile(H + "int main(void)\n{\n int x = a;\n int y = b;\n return 0;\n}");
            Assert.That(r.Errors.Select(e => e.Line - 2), Is.EqualTo(new[] { 3, 4 }));
        }
    }
}
