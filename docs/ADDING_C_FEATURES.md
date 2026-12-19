# コード実験室の C に機能を足す手順

コード実験室（Phase 6、設計書 docs/CODE_LAB_DESIGN.md）の C は、`Assets/ILW/Pure/CLang` の自作の処理系で動く。
機能を足すときは、**正確さ（gcc と同じ結果）を先に確かめてから**画面で使えるようにする。

## 置き場所

| ファイル | 役目 |
|---|---|
| `Diagnostics.cs` | 誤りの種類（CErrorKind）・誤り（CDiagnostic）・上限（CLimits）・使えるキーワードと使えないキーワードの一覧 |
| `Lexer.cs` | 字句に分ける。#include（stdio.h・stdlib.h・string.h だけ）と #define（名前 字句の並び）を処理する |
| `Types.cs` | 型（int 4・char 1・ポインタ 8 バイト、struct の並べ方は gcc の x86-64 と同じ） |
| `Ast.cs`・`Parser.cs` | 構文木と、それを作る再帰下降の構文解析 |
| `Program.cs` | 仮想機械の命令（Op）と、翻訳の結果（CompiledProgram） |
| `Compiler.cs` | 型・宣言の検査と命令づくり。組み込みの関数の一覧（Builtins）もここ |
| `Machine.cs` | 仮想機械。記憶の管理、未定義動作と上限の検査、組み込みの関数の中身 |
| `CRunner.cs` | 入口（Compile・Run） |

## 手順

1. **使えない一覧から外す**：キーワードなら `Names.Unsupported` から `Names.Keywords` へ。今は使うと「対応していない機能」で止まる。
2. **Lexer / Parser**：字句と構文を足す。構文木の節が要るなら `Ast.cs` に足す。
3. **Compiler**：型の決まりを C99 どおりに書き、命令を作る。合わない型は `Stop(…)`（日本語で、何がなぜいけないか）。
4. **Machine**：新しい命令が要るなら `Op` に足して実行を書く。**C で結果が決まらない場合（未定義動作）は、値を作らずに `Fail(…)` で止める**。処理系で決まる動き（char への代入の折り返しなど）は gcc（x86-64）に合わせ、そのことをコメントに書く。
5. **テスト**（`Assets/ILW/Tests/Pure/CodeLab`）：
   - `CLangPrograms.cs` に、その機能を使う小さなプログラムを足す（gcc と出力・終了コードを比べる）。未定義動作や、評価の順で結果が変わる書き方は入れない。
   - 止める場合があるなら `CLangStopTests.cs` に、止まる行・種類・説明の言葉を確かめるテストを足す。
   - 乱数のプログラム（`CLangRandomTests.cs`）で作れる形なら、作る式・文に足す。
   - 教材の C の検査（`Tests/Pure/Lab/Gcc.cs` の AlsoVm）は、教材の C をすべて仮想機械でも動かして gcc と比べている。教材の C を変えたときもここで確かめられる。
6. **記録**：設計書 3.1 の表（対応する）・3.2（対応しない）と、`docs/ALGORITHM_LAB_STATUS.md` を直す。

## 組み込みの関数を足すとき

`Compiler.cs` の `Builtins`（名前・ヘッダー・返す型）と `BuiltinArgs`（引数の数と型の検査）、`Program.cs` の `BuiltinFn`、`Machine.cs` の `CallBuiltin` に足す。
引数が範囲の外・NULL などのときにどうなるかを C の規格で調べ、決まっていなければ止める。`KnownLibrary` にある名前は「対応していない」と案内するための一覧なので、足したら外す。
