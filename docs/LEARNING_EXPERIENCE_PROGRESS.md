# 学習体験改善 — 開発進捗・引継ぎ記録

更新日：2026-12-31（日本時間）
対象：Lumiere2110/Interactive-Learning-World
設計：`docs/LEARNING_EXPERIENCE_DESIGN.md`
運用：mainに直接コミット・マージ・公開しない。工程ごとに非強制push・Draft PR。全教材への一斉移植はPhase 4評価・承認後。テスト未実行は成功扱いにしない。

## 工程一覧

| 工程 | 状態 | PR |
|---|---|---|
| Phase 0 詳細設計 | 条件付き承認済・設計PR未マージ | [#1](https://github.com/Lumiere2110/Interactive-Learning-World/pull/1) |
| Phase 1-A 学習共通基盤 | 実装済・純C#全件合格・レビュー用Draft | [#2](https://github.com/Lumiere2110/Interactive-Learning-World/pull/2) |
| Phase 1-B 学習画面 | 次工程・未実装 | — |
| Phase 1-C 採点・保存 | 未実装 | — |
| Phase 1-D 共通検証 | 未実施 | — |
| Phase 2 集合と二項関係 | 未実装 | — |
| Phase 3-A バブルソート | 未実装 | — |
| Phase 3-B クーロンの法則 | 未実装 | — |
| Phase 4 試験教材統合・移植計画 | 未実施 | — |

## Phase 0

- 設計コミット：`8c3a2b052a2b5b8515716f0f7a62d8a4e8261f12`（`design/learning-experience-phase0`）。
- main確認時：`e522b1e025503743734a8fcd694d7d1df39ff3ea`。mainは変更していない。
- 3教材の教育設計を統合。追加決定としてPhase 1の工程分割、集合の試験教材は1始まり・0始まりはPure検証用、Phase 4までの自律開発、工程ごとの記録とDraft PRを設計に反映。

## Phase 1-A

- ブランチ：`feature/guided-learning-phase1a`。設計PRが未マージなのでPR #2は `design/learning-experience-phase0` をbase。
- 実装コミット：`f9b80411eef687649c122bd7bd38a95367630794`
- 互換性修正コミット：`737fde0cf4a1492c6ea5661f8d329cb89300d07c`
- 実装：不変GuidedLessonDefinition/LearningStepDefinition/LearningFrame/LearningRunState、LearningFlowController、LearningFlowSignal、学習モード・形式・進行方式、厳格パーサー。
- 手動/自動・待機AND・予測・確認・復習・同等問題再挑戦・表示切替・一時停止・表示履歴・世代と計算位置による古い通知拒否・同じ評価単位の初回答識別・No-Hint表示マスク。
- 既存教材のオプションキー以外は互換維持。既存計算エンジン・教材JSON・保存データは変更なし。既存文章検証でガイド参照済みの追加キーだけ許可。
- スキーマ具体化：recoveries、equivalentPools、unknown復習参照、answer-submitted待機、問題入力指紋。教材固有の意味検証・出題・採点は後続アダプター。

### 変更ファイル
`Assets/ILW/` 起点。
- 新規：`Pure/LearningCore/Guided/{GuidedLessonDefinition,LearningStepDefinition,LearningFlowController,LearningRunState,LearningFlowSignal,LearningFrame,GuidedLessonParser}.cs` と .meta、Guidedフォルダーの.meta。
- 変更：`Pure/LearningCore/{LessonDefinition,TextTemplate}.cs`、`Pure/LearningCore/Data/LessonDefinitionParser.cs`、`Pure/Lab/Content/AlgorithmContent.cs`。
- テスト：`Tests/Pure/Learning/GuidedLearningTests.cs` と .meta（37ケース追加）。
- 検証：`.github/workflows/phase1a-validation.yml`。開発ブランチのpushのみ実行。後続Phaseにも適用できるようブランチパターンを限定拡張。
- 設計・進捗文書の更新（本記録のコミットSHAはGitHubの履歴を参照；自己参照SHAの埋め込みはしない）。

### 実測テスト

| 実行対象コミット | CI | 結果 |
|---|---|---|
| f9b8041 | [Run 52935519077](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52935519077) | 1281/1281 成功、失敗0、約3.50分 |
| 737fde0 | [Run 52936039167](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52936039167) | 1281/1281 成功、失敗0、約2.35分 |

コマンド：`dotnet test Tests.DotNet/ILW.PureTests.csproj --logger "console;verbosity=normal"`。Ubuntu GitHub Actions、.NET 10。ローカルはdotnetがなく終了127。Unity非参照の.NETコンパイルとArchitectureRulesTests合格。旧通常教材/LAB読み込み・既存保存/学習履歴テストも合格。Actions v4のNode.js非推奨警告あり、テストは成功。Unity実機/PlayMode/EditMode、実際の教材アダプター、黒板表示、保存・採点連携は未実装・未検証。

### 判断と未解決
- Backは論理履歴の読み取り専用表示。計算を無断で巻き戻さない。自由実験からの復帰にはモデル位置一致が必要。
- フレームのbefore/afterは計算結果の論理参照。アニメーション実装と実際の値、問題入力、未確定回答の投影はPhase 1-B/1-Cで接続。
- 最終確認の別問題は指紋と出題IDの重複を拒否するが、同等難度の生成器、必要な問題データの可視性、ヒントの実際の内容は後続で実装・検証する。
- 初回答の識別は同一run内のみ。永続化と既存Progress/StudyLogへの接続はPhase 1-C。
- 次工程：Phase 1-B。RuntimeのILearningSourceAdapter、GuidedLessonCoordinator、ILearningPresenter、両形式、操作バー、焦点とFake教材の同期・検証。既存ゲーム入口は任意導入とし旧教材を壊さない。
