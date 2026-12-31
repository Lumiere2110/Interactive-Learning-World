# テスト報告（Claude Code）

実施日：2026-12-31。環境：Windows 11、Unity 6000.6.3f1、.NET 10。見つけた問題は [CLAUDE_QUALITY_AUDIT.md](CLAUDE_QUALITY_AUDIT.md) にまとめています。

## 1. 対象のコミット

| 呼び名 | ブランチ | コミット |
|---|---|---|
| 基準 | `feature/guided-learning-phase1b` | `50c0ee6ce46abefb07bed20a6cec6f873018a9e6` |
| 1-C | `feature/guided-learning-phase1c` | `728128090f50ef77a46c957472966b487bdd4c82` |
| 1-D | `feature/guided-learning-phase1d` | `a449d6f80f5322dfc264fa0065a9d4d847d4ad54`（純 C#）、`aeb4474a67c016647a27e3ba6a83b3283240ca91`（Unity。違いは文書だけ） |
| 2 | `feature/guided-learning-phase2` | `a6b827f155f6f1903b60e9f28efd345cc87cf1c5` |
| 修正 | `fix/claude-save-and-answers`（`main` の `e522b1e` から） | `eee69db`（PR 7） |
| 3-A・3-B | `feature/guided-learning-phase3a`・`3b` | `2634184`・`e6cccb0`（PR 8・9） |

## 2. 結果

| 対象 | テスト | 実行 | 合格 | 失敗 | 補足 |
|---|---|--:|--:|--:|---|
| 基準 | 純 C#（既存） | 1282 | 1281 | 1 | 失敗は改行の違い（※1） |
| 基準 | Unity EditMode（既存） | 1282 | 1281 | 1 | 同上。407 秒 |
| 基準 | Unity PlayMode（既存） | 384 | 380 | 4 | 同上（コード実験室）。172 秒 |
| 基準 | 追加した純 C# | 76 | 76 | 0 | Unity EditMode でも同じ |
| 基準 | 追加した PlayMode | 12 | 12 | 0 | |
| 1-C・1-D | 追加した純 C# | 76 | 76 | 0 | |
| 2 | 純 C#（既存） | 1315 | 1314 | 1 | ※1 |
| 2 | 追加した純 C# | 76 | 76 | 0 | |
| 修正 | 純 C#（全件） | 1256 | 1256 | 0 | |
| 修正 | Unity PlayMode（全件） | 381 | 381 | 0 | 206 秒 |
| 修正 | Unity EditMode（全件） | 1256 | 1256 | 0 | 366 秒 |
| 1-D | Unity EditMode（既存） | 1295 | 1294 | 1 | ※1。333 秒 |
| 1-D | Unity PlayMode（既存） | 386 | 382 | 4 | ※1（コード実験室）。ガイド画面の 7 件は合格。201 秒 |
| 監査ブランチ（基準＋追加テスト） | Unity EditMode（全件） | 1365 | 1357 | 1 | ※1。`[Explicit]` 7 件は飛ばされる。331 秒 |
| 監査ブランチ（基準＋追加テスト） | Unity PlayMode（全件） | 398 | 392 | 4 | ※1。`[Explicit]` 2 件は飛ばされる。173 秒 |

PR 8・9 は、追加された部分だけを別の計算で総当たりしました（既存の全件は実行していません）。並べ替え 2186 通りで、値と元の位置の対応・同じ値の順序が、すべての段階で正しいことを確認。力の倍率 44100 通りで、式から計算した値との相対差は 9×10^−16 以下です。

※1 `CodeSamples.cs` が Windows で CRLF になるための失敗です。LF に変えると、同じコミットで合格することを確かめました。`main` の時点からあり、Phase 1〜2 の変更とは関係ありません。Linux の CI では出ません。

### 既知の不具合を再現するテスト（`[Explicit]`）

9 件（純 C# 7、PlayMode 2）です。**今のコードでは失敗するのが正しく**、上の「失敗」には数えていません。直したら `[Explicit]` を外してください。

| テスト | 監査の番号 | 直る場所 |
|---|---|---|
| 一時的に読めなかった進捗を_次の保存で失わない | QA-01 | PR 7 |
| 1行にした式でも分数のまとまりが分かる（3 例） | QA-04 | PR 7 |
| 未選択の答え合わせ（PlayMode） | QA-02 | PR 7 |
| 復元後に授業へ戻る（PlayMode） | QA-09 | ガイド基盤 |
| 最終確認に正解した後の演出中に戻っても復習へ送らない | QA-10 | ガイド基盤 |
| 回答前の演出完了通知を_回答後に受理しない | QA-11 | ガイド基盤 |
| 通常の段階にremedyは書けない | QA-13 | ガイド基盤 |

## 3. ビルドと画面

| 項目 | 結果 |
|---|---|
| コンパイル | エラー 0 |
| Windows 版のビルド（基準＋追加テスト） | 成功、108,980,382 バイト、エラー 0、63 秒 |
| 自動撮影：電磁気 | 66 枚、例外 0 |
| 自動撮影：数学 | 415 枚、例外 0 |
| 自動撮影：全体 | 212 枚、例外 0 |
| 自動撮影：タッチ表示 | 212 枚、例外 0 |
| Web 版のビルド（基準＋追加テスト） | 成功、エラー 0、出力 18 MB。出力までは約 4 分 |
| Web 版の起動（Chromium、1024×768） | タイトル・ロビー・メニュー・設定を表示。コンソールのエラー 0 |
| Web 版の保存 | 設定（音量・感度）を変えて再読み込みし、残ることを確認 |

Web 版のビルドで、テスト環境の問題が 2 つありました。1 回目はシェーダーの取り込み中に CPU を使わないまま止まったため、中断してやり直しました。2 回目は、成功のログが出てから Unity が終わるまで約 1 時間かかりました。どちらも原因は特定できていません。自動化するときは、成功のログ（`[ILW] Build WebGL: Succeeded`）で終わりを判断すると安全です。

## 4. 追加したテスト

| ファイル | 確かめること |
|---|---|
| `Tests/Pure/Quality/ExerciseRecalculationTests.cs` | 約 60 種類の問題を、問題文の値から別の式で解き直し、正解と一致するか |
| `Tests/Pure/Quality/ExerciseFairnessTests.cs` | 正解が 1 つか、いつも同じ正解・同じ位置にならないか、同じ番号で同じ問題になるか |
| `Tests/Pure/Quality/SaveFaultTests.cs` | 壊れたファイル、書き込み途中の停止、読めないファイル |
| `Tests/Pure/Quality/GuidedFlowRobustnessTests.cs` | ガイドの乱数の操作、壊した JSON、古い・重複した通知 |
| `Tests/Play/QualityStabilityTests.cs` | 教材の開け閉めと表示の切り替えで部品が残らないか、連打 |
| `tools/qa/lesson-inventory.mjs` | 全教材の一覧、文章データの点検（`--check`） |

`ExerciseFairnessTests` には、今ある例外を 2 種類だけ名前で許しています（クーロンの `reaction`：QA-05、最短経路の `next`：同じ長さの道が複数あるときは、どれも正解）。新しい例外が増えると失敗します。

## 5. 実行方法

純 C#（Unity は要りません）：

```
dotnet test Tests.DotNet/ILW.PureTests.csproj
dotnet test Tests.DotNet/ILW.PureTests.csproj --filter "FullyQualifiedName~.Quality."
dotnet test Tests.DotNet/ILW.PureTests.csproj --filter "FullyQualifiedName~既知の不具合" -- NUnit.ExplicitMode=None
```

Unity（見えない画面で動かす。`<フォルダー>` は絶対パス）：

```
powershell -File tools/run-hidden.ps1 2400 "<Unity.exe>" -batchmode -projectPath "<フォルダー>" -runTests -testPlatform PlayMode -testResults "<フォルダー>/Logs/PlayMode.xml" -logFile "<フォルダー>/Logs/PlayMode.log"
```

EditMode には `-nographics` を足します。Unity の `-testFilter` でクラスを指定すると、`[Explicit]` のテストも実行されます。

## 6. 確かめていないこと

- まだ公開していないローカルのブランチ（S10〜S15、3D の図）にある教材。調査の対象は、基準コミットにある 75 教材だけ
- PR 6・8・9 の、上の表より後のコミット
- Phase 2 の Unity での動作（純 C# だけ確認）
- Web 版の教材の画面、成績・履歴の保存、速さ（確かめたのは起動・メニュー・設定の保存だけ）
- Firefox・Safari での動作
- 実機のタッチ端末（Windows 版のタッチ表示で代用）
- フレーム時間、メモリの使用量、長時間の連続使用
- 教材の出典との 1 件ずつの照合
