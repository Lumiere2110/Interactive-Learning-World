# 開発状況

指示書 §9「開発状況や未解決の問題を文書化する」に基づく記録。

## 進捗（設計書 §4.7）

| # | 内容 | 状態 |
|---|---|---|
| S1 | Unity プロジェクト・asmdef 骨組み・テスト基盤 | **一部完了**（dotnet 側は通過、Unity 側は未実行 — 下記） |
| S2 | 集合・二項関係・性質判定（Model Engine） | **完了**（dotnet test 59/59。Unity 側は S1 と同じ理由で未実行） |
| S3〜S8 | | 未着手 |

## S2 の内容（2026-12-13）

`Assets/ILW/Pure/Models.Math/Sets/`（純C#、Unity 非参照）

| クラス | 内容 |
|---|---|
| `Universe` | 全体集合（ラベル付き、0〜64要素。空集合も可）。重複・空ラベル・上限超えは例外 |
| `FiniteSet` | 部分集合（不変）。∪ ∩ \ △ 補集合、⊆ ⊊、直積（辞書式）、冪集合（16要素まで） |
| `OrderedPair` | 順序対 (a,b)。辞書式比較 |
| `BinaryRelation` | A 上の関係（行ごとのビット集合＝関係行列）。空・恒等・全関係、対の追加/削除/反転、∪ ∩ ⊆、逆関係、合成 |
| `RelationProperties` | 反射・非反射・対称・反対称・非対称・推移の判定。成り立たないときは**辞書式で最初の反例**（R にある対／足りない対）を返す |

- 計算上の上限（64要素）と教材画面の上限（1〜8、S4で教材側が決める）は別。
- 合成は `R.Then(S)` = 「R のあとに S」= 数学の記法では S∘R。記号の向きの取り違えを防ぐため名前で区別した。
- 空集合上の関係は全性質が真（空虚な真）として扱い、テストで固定。

### テスト（51件追加、合計59件）
- 手計算：集合演算、≤・<・=・≠・法3の合同・整除の性質、反例の中身
- 境界：要素数 0・1・64、空関係、全関係、冪集合の上限
- 不正入力：範囲外インデックス、別の全体集合どうしの演算、null、未知の性質
- 基準実装との総当たり：n=0〜3 の全関係（n=3 で512通り）で、**定義をそのまま書いた素朴な判定**と結果・反例が完全一致
- 既知の値：n=0〜4（n=4 は65536通り）の性質ごとの関係の個数が、組合せの公式と OEIS（推移的 A006905、反対称 A083667、同値関係=ベル数 A000110、半順序 A001035）に一致
- 代数法則：ド・モルガン・包除原理（16×16組）、(R⁻¹)⁻¹=R、(R;S)⁻¹=S⁻¹;R⁻¹、合成の結合律（16³組）
- 変異チェック：推移律・反対称律・合成にわざとバグを入れると、それぞれ 6・13・2 件失敗することを確認（その後元に戻した）
- 記録：反対称な関係の個数（n=4）のテスト期待値を最初 10368 と書いたが、これは期待値側の計算ミス（正しくは 2⁴·3⁶ = 11664、OEIS A083667 と一致）。**実装ではなくテストの期待値を修正した。**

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
