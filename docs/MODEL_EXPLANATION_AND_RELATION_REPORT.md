# モデル解説モード・集合と二項関係 UX 改善 実装・検証レポート

対象ブランチ：`feature/antigravity-model-explanation-and-relation-ux`（基準：`origin/main` `96ed660` / `v1.28.0-beta.1`）  
担当範囲：表示・演出・操作体験（計算・再生基盤は Claude Code との責務境界を意識し、Pure 層に独立配置）

---

## 1. 実装概要

ユーザーからの「シミュレーターの動きが分かりにくい」という評価を受け、以下 2 本柱と受け入れテストを実装しました。

### 1-1. モデル解説モード（通常シミュレーターと完全分離）

| 要件 | 実装内容 | 主なファイル |
| --- | --- | --- |
| 通常シミュレーターと分離した解説画面 | `LessonPanel` 左パネル上部の「モデル解説（動く図で学ぶ）」から独立フルスクリーン Canvas（`sortingOrder = 38`）として起動し、解説中は通常パネルと 3D ステージを非表示化 | `Assets/ILW/Runtime/LearningUI/ModelExplanation/ModelExplanationScreen.cs`, `Assets/ILW/Runtime/LearningUI/LessonPanel.cs` |
| 動くモデルを画面中央に大きく表示 | 中央ステージ（`ExpModelStage`）に 6 場面の動くグラフ・ハッセ図を大きく描画し、右側に対応定義を表示 | `Assets/ILW/Runtime/LessonViews/Math.Sets/RelationExplanationRenderer.cs`, `Assets/ILW/Runtime/LessonViews/Math.Sets/RelationDiagramGraphic.cs` |
| モデルと同期する 2 行以内の字幕 | `ModelExplanationScene` が字幕 2 行以内・改行混入禁止を不変条件として強制し、`ExpSubtitleCard` に進行度同期で表示 | `Assets/ILW/Pure/LearningCore/ModelExplanation/ModelExplanationPlayback.cs`, `Assets/ILW/Pure/Lessons/Math.Sets/RelationExplanationCatalog.cs` |
| 再生・一時停止・巻戻し・場面選択・速度変更 | 決定的な再生状態機械 `ModelExplanationPlayback` と UI 操作バー（`<< 巻戻し` / `◀ 前の場面` / `■ 一時停止・▶ 再生` / `次の場面 ▶` / `速度 0.5x・1x・2x` / 場面タブ `ExpScene_0..5`） | `ModelExplanationPlayback.cs`, `ModelExplanationScreen.cs` |
| 解説終了後に関連シミュレーターを開く機能 | 最終場面完了時に緑色の完了バナー（`ExpCompleteBanner`）と「関連シミュレーターを開く ▶」ボタン（`ExpOpenSimulator`）を表示。押下すると現在の解説場面に対応するモード・プリセット（例：ハッセ図＋割り切り関係 `n=6`＋部分集合 `S={2,3}`）で通常シミュレーターを起動 | `IModelExplanationProvider.cs`, `BinaryRelationView.cs` |
| 画面サイズに応じた字幕と操作ボタン配置 | PC（`1280×720`）と小画面（`UiKit.SmallScreen` / `844×390`）で文字サイズ・ボタン幅・短縮ラベル（語中で切れない助詞境界省略＋BestFit）を自動最適化 | `ModelExplanationScreen.cs`, `RelationExplanationRenderer.cs` |

> **Claude Code との責務境界**  
> 再生状態機械（`ModelExplanationPlayback`）およびハッセ図部分集合解析（`HasseSubsetAnalysis`）は `Assets/ILW/Pure/` に Unity 非依存で切り出しており、将来 Claude Code が共通再生基盤・他教材へ横展開する際も `IModelExplanationProvider` を実装するだけでそのまま接続できます。

---

### 1-2. 集合と二項関係の改善

| 要件 | 実装内容 | 主なファイル |
| --- | --- | --- |
| 矢印の意味の明示 | 通常シミュレーター（観察モード）とガイド授業（観察・操作・結果段階）に「矢印の意味：a → b は『a から b への関係 (a,b) ∈ R』（行列の a 行 b 列 = 1）」を常時表示。ハッセ図時は「下から上へたどれるとき a ≤ b（上下にたどれない組は比較不能）」へ自動切替 | `BinaryRelationView.cs`, `GuidedRelationAdapter.cs`, `RelationExplanationRenderer.cs` |
| 操作前と操作後の差分表示 | 通常シミュレーターの行列編集・プリセット切替時に「操作前 → 操作後：追加 +(a,b) / 削除 -(c,d)」バナー（`DiffBanner`）を表示。ガイド授業でも各ステップ初期状態からの増減（`OperationDiffStrip`）を表示 | `BinaryRelationView.cs`, `GuidedRelationAdapter.cs` |
| 推移閉包（Warshall）の原因 2 ホップ経路を段階表示 | 各中継点 `k` ステップで、新規追加辺（金・緑）だけでなく原因となった 2 ホップ経路 `a→k→b` の辺を強調し、「中継点 k：a→k→b により (a,b) を追加」を明示 | `RelationGraphMapper.cs`, `BinaryRelationView.cs`, `RelationExplanationRenderer.cs` |
| 四性質の成立・不成立の具体的な対を強調 | 反射律・対称律・反対称律・推移律の成立理由（証人対）および不成立理由（反例対・不足辺）をモデル解説（場面 2）とシミュレーター双方で具体対として強調 | `RelationExplanationCatalog.cs`, `RelationExplanationRenderer.cs`, `BinaryRelationView.cs` |
| ハッセ図で部分集合を選択し上界・下界・上限・下限・最大元・最小元を可視化 | 観察モードのハッセ図で `HasseSubsetPanel`（要素ボタン `1..n`・「例：{2, 3} を選択」・「選択解除」）を提供。`HasseSubsetAnalysis` により上界・下界・上限(sup)・下限(inf)・S 内の最大元/最小元/極大元/極小元を算出し、3D 頂点色（青=S / 金=上限 / 橙=上界 / 緑=下限 / 青緑=下界 / 紫=S と比較不能）と数値サマリーを同期表示 | `HasseSubsetAnalysis.cs`, `RelationGraphMapper.cs`, `BinaryRelationView.cs` |
| 比較不能な元の違いを明確化 | 2D モデル解説では比較不能な組（例 `(2,3)`）を紫の破線＋中央 `×` で結び、比較可能な鎖（青緑 `1 ≤ 2 ≤ 6`）と対比表示。3D ハッセ図でも S 内の比較不能な組と S 全体と比較不能な元（例 `{5}`）を紫色および文言で明示 | `RelationDiagramGraphic.cs`, `RelationExplanationRenderer.cs`, `BinaryRelationView.cs` |
| **最終問題・練習問題での答え／解法強調の完全非表示** | ガイド授業の最終問題（`mask == true`）および中間確認（`Check`）では `ArrowLegend`・`OperationDiffStrip`・`PairChipBar`・`ResultSummary`・`MissingEdge`・`Hint`・`GuideFocus_*` をすべて非表示。通常シミュレーターの練習問題タブでも `HasseSubsetPanel` と `DiffBanner` を完全に非表示化 | `GuidedRelationAdapter.cs`, `BinaryRelationView.cs`, `ModelExplanationAndRelationAcceptanceTests.cs` |

---

## 2. 改善前後の比較（Windows 版・WebGL 版）

### 2-1. 通常シミュレーター入口（矢印の意味・モデル解説ボタン・前後差分）

| 改善前（既存ベースライン） | 改善後（Windows PC 1280×720） |
| --- | --- |
| ![Before Lesson Open](screenshots/05_lesson_open.png) | ![After Lesson Open Win](screenshots/model_explanation/win_pc_01_lesson_open.png) |

### 2-2. 推移閉包（原因 2 ホップ経路の可視化）

| 改善前（既存ベースライン） | 改善後（Windows PC 1280×720：中継点 3 の原因経路） |
| --- | --- |
| ![Before Closure](screenshots/07_closure_step.png) | ![After Closure Win](screenshots/model_explanation/win_pc_08_sim_closure_2hop.png) |

### 2-3. ハッセ図（部分集合選択・上界/下界・上限/下限・比較不能な元）

| 改善前（既存ベースライン） | 改善後（Windows PC 1280×720：解説完了バナーから起動） |
| --- | --- |
| ![Before Hasse](screenshots/09_hasse.png) | ![After Hasse Win](screenshots/model_explanation/win_pc_07_sim_hasse_from_exp.png) |

### 2-4. モデル解説モード（PC 1280×720 / モバイル横 844×390・Windows & WebGL）

| Windows PC：場面 1（矢印の意味と前後差分） | Windows PC：場面 3（推移閉包 2 ホップ原因経路） |
| --- | --- |
| ![Win Exp Arrow](screenshots/model_explanation/win_pc_02_exp_arrow.png) | ![Win Exp Closure](screenshots/model_explanation/win_pc_03_exp_closure.png) |

| Windows PC：場面 5（ハッセ図と上限・下限） | Windows PC：場面 6 完了バナー（関連シミュレーター起動 CTA） |
| --- | --- |
| ![Win Exp Hasse](screenshots/model_explanation/win_pc_04_exp_hasse_bounds.png) | ![Win Exp Complete](screenshots/model_explanation/win_pc_06_exp_completed_cta.png) |

| Windows モバイル横（844×390 / `-ilw-touch`） | WebGL モバイル横（844×390 / ホスト検証済み最新撮影） |
| --- | --- |
| ![Win Mobile Hasse](screenshots/model_explanation/win_phone_04_exp_hasse_bounds.png) | ![WebGL Mobile Exp](screenshots/model_explanation/webgl_mobile_exp_host_verified.png) |

### 2-5. 操作前後差分・練習問題での強調非表示確認

| Windows PC：行列操作の前後差分バナー | Windows PC：練習問題（部分集合パネル・前後差分を非表示） |
| --- | --- |
| ![Win Diff Banner](screenshots/model_explanation/win_pc_09_sim_diff_banner.png) | ![Win Exercise Hidden](screenshots/model_explanation/win_pc_10_sim_exercise_hidden.png) |

---

## 3. 自動テスト・ビルド・実機検証結果

| 検証項目 | 対象・コマンド | 結果 |
| --- | --- | --- |
| Pure 単体テスト（.NET） | `dotnet test Tests.DotNet/ILW.PureTests.csproj --no-restore --filter "FullyQualifiedName~ModelExplanationAndHasseTests\|FullyQualifiedName~Guided\|FullyQualifiedName~FontCoverage\|FullyQualifiedName~ArchitectureRules"` | **149 / 149 合格**（不足グリフ 0 件） |
| asmdef 境界チェック | `node tools/qa/asmdef-check.mjs` | **37 アセンブリ、338 ファイル：問題なし** |
| Unity EditMode テスト | `-testPlatform EditMode -testFilter "ModelExplanationAndHasseTests\|Guided\|FontCoverage\|ArchitectureRules"` | **149 / 149 合格**（3.96s） |
| Unity PlayMode 受け入れ＋回帰テスト | `-testPlatform PlayMode -testFilter "ModelExplanationAndRelationAcceptanceTests\|GuidedFoundationTests\|GuidedRelationAcceptanceTests\|GuidedPilotIntegrationTests\|BinaryRelationViewTests\|RelationGraphMapperTests"` | **68 / 68 合格**（40.95s） |
| Windows スタンドアロンビルド＆実行検証 | `ProjectSetup.SetupAndBuildWindows` → `InteractiveLearningWorld.exe`（PC `1280×720`・モバイル `844×390 -ilw-touch`・ガイド回帰 `-ilw-autoshot-part guide`） | **ビルド成功・全終了コード 0・例外/欠落ボタン 0 件** |
| WebGL ビルド＆実ブラウザ検証 | `ProjectSetup.SetupAndBuildWebGL` → `http://127.0.0.1:8767/`（PC `1280×720`＋モバイル横 `844×390`） | **ビルド成功・コンソールエラー 0 件・モデル解説 6 場面／再生操作／完了バナーからハッセ図 `S={2,3}` 遷移／行列前後差分／練習問題非表示／モバイル配置を確認** |

> **WebGL 検証時の補足（ネットワークログ）**  
> 起動直後に 1 件 `Build/*.wasm.unityweb -> net::ERR_ABORTED` がブラウザのネットワークログに出ましたが、Unity WebGL インスタンス自体は正常起動・描画され、全操作を通じて JavaScript / Unity コンソールエラーは 0 件でした。

---

## 4. 未検証の項目・残課題

- **実機の物理スマートフォン（iOS Safari / Android Chrome）での実タッチ操作**：Windows `-ilw-touch`（`844×390`）とデスクトップブラウザのモバイルビューポート（`844×390`）では検証済みですが、物理スマホ実機でのピンチ・スクロール感触は未検証です。
- **実際の初学者による学習効果測定**：画面・演出・操作体験の実装と自動受け入れテストは完了していますが、実際の学習者による理解度改善の検証は未実施です。
- **他教材（クーロンの法則・バブルソート等）へのモデル解説モード展開**：今回は集合と二項関係への導入と共通インターフェース（`IModelExplanationProvider` / `ModelExplanationScreen` / `ModelExplanationPlayback`）の構築までをスコープとしています。
