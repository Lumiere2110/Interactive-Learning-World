# 開発状況

指示書 §9「開発状況や未解決の問題を文書化する」に基づく記録。

## 進捗（設計書 §4.7）

| # | 内容 | 状態 |
|---|---|---|
| S1 | Unity プロジェクト・asmdef 骨組み・テスト基盤 | **一部完了**（dotnet 側は通過、Unity 側は未実行 — 下記） |
| S2〜S8 | | 未着手 |

## S1 の内容（2026-12-13）

- Unity 6（6000.6.3f1）プロジェクトの最小構成：`ProjectSettings/ProjectVersion.txt`、`Packages/manifest.json`（Test Framework 1.8.0・uGUI 2.6.0・必要な組み込みモジュール）
- asmdef（中身のコードはまだ無い）

  | 層 | アセンブリ | 置き場所 |
  |---|---|---|
  | 純C#（`noEngineReferences: true`） | ILW.Learning.Core / ILW.Assessment / ILW.Models.Math | `Assets/ILW/Pure/` |
  | Unity 依存 | ILW.Game / Player / Camera / World / Visualization / LearningUI / Save | `Assets/ILW/Runtime/` |
  | テスト | ILW.Tests.Pure（EditMode） | `Assets/ILW/Tests/Pure/` |

  物理・情報・工学の Model Engine（ILW.Models.Physics など）は、最初の教材を作るときに追加する（空の器を先に増やさない）。
- 構造テスト `ArchitectureRulesTests`（8件）：システムが揃っている／純C#層が Unity 非参照／純C#層は純C#層のみ参照／名前参照／Game を下位から参照しない／本番→テスト参照なし／循環なし
  - 規則を破った asmdef に書き換えると失敗することを確認済み（noEngineReferences を false＋Visualization 参照 → 2件失敗）。
- `Tests.DotNet/ILW.PureTests.csproj`：Unity と同じソースファイルを参照して `dotnet test` で実行。C# 9 に固定。
- `tools/run-tests.ps1`：dotnet test と Unity EditMode をまとめて実行。

### テスト結果
- `dotnet test`：**8/8 合格**
- Unity EditMode：**未実行**

## 未解決の問題

1. **Unity ライセンスが未アクティベート**：batchmode でプロジェクトを開くと「No valid Unity Editor license found」（exit 198）。
   Unity Hub にサインインして Personal ライセンスを有効化すれば解消する。これが済むまで次ができない：
   - Unity でのテスト実行（S1 の完了条件の残り）
   - `.meta` ファイル・`ProjectSettings` の残りのファイルの生成とコミット（Unity が初回に作る）
2. 入力方式（旧 Input Manager か Input System パッケージか）は S5 で決める。
