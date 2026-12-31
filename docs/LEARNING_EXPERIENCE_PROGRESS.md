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
| Phase 1-B 学習画面 | 共通UI実装・純C#合格、Unityコンパイル/実機未検証 | [#3](https://github.com/Lumiere2110/Interactive-Learning-World/pull/3) |
| Phase 1-C 採点・保存 | Pure・任意Runtimeブリッジ実装、純C#合格、実教材・Unity未検証 | [#4](https://github.com/Lumiere2110/Interactive-Learning-World/pull/4) |
| Phase 1-D 共通検証 | Pure回帰1295件合格、Unity検証待ち | [#5](https://github.com/Lumiere2110/Interactive-Learning-World/pull/5) |
| Phase 2 集合と二項関係 | 別ブランチで開発中、Unity統合未完了 | [#6](https://github.com/Lumiere2110/Interactive-Learning-World/pull/6) |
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

## Phase 1-B
- ブランチ：`feature/guided-learning-phase1b`、baseはPhase 1-A。Draft PR [#3](https://github.com/Lumiere2110/Interactive-Learning-World/pull/3)。
- 実装コミット：`db01ca577a06481d52f660d5eab065f77fe5c7e0`。
- 実装：ILearningSourceAdapter、GuidedLessonCoordinator、ILearningPresenter、シミュレーター・黒板形式、状態と操作・同期解説・確認パネル、焦点枠、モード・ペース変更・停止・履歴・自由実験復帰の明示的選択。形式変更でシナリオ再適用をしない契約。No-Hint表示マスクが安全でない場合は停止。
- 変更：`Assets/ILW/Runtime/LearningUI/Guided/{ILearningSourceAdapter,ILearningPresenter,GuidedLessonCoordinator,LearningFocusOverlay}.cs` と.meta、`Pure/LearningCore/Guided/LearningFlowController.cs`（CanBack）、`Tests/Pure/Learning/GuidedLearningTests.cs`（1ケース追加）、`Tests/Play/GuidedLessonPresenterTests.cs` と.meta（4ケース）。
- 実測：GitHub Actions [Run 52937819144](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52937819144) 1282/1282成功、失敗0、約3.03分。既存計算・旧教材・保存は変更していない。Node.jsの非推奨警告あり。
- 未検証：UnityエディターがないためPlayMode 4件、Unity側のコンパイルと実機レイアウトは未実行。Fakeアダプター以外の実際の教材接続は未実装。Phase 1-BのUnity検証を完了とは扱わない。
- 判断：自動の説明待ちは1.5秒、実際の演出完了はAdapter通知のみ。黒板はモデル背景と説明配置を変え、実教材固有の図や式の投影はAdapter側で実装。従来の表示を破壊する全教材改修は行っていない。
- 次工程：Unityに依存しないPhase 1-Cの保存、評価単位、書込み意図、障害注入テストを独立して進める。Unity依存の評価/保存接続の実機検証は保留。Phase 1-Dで再検証。

## Phase 1-C

- ブランチ：`feature/guided-learning-phase1c`、baseはPhase 1-B。Draft PR [#4](https://github.com/Lumiere2110/Interactive-Learning-World/pull/4)。
- Pure実装：`6c6eba94f0b7f6e08b6f678fc33ba3ebd4db98fa`。
- Runtime接続・最終問題中断対策：`e06698fcc16e709207f8e02fc6ac1815854510e9`。
- 実装：LearningCheckpoint、確定位置と入力指紋による復元、run/初回答/再挑戦/ヒント数/出題指紋の永続化。復元後は一時停止し旧通知を無効化。GuidedProgressRecord/Serializer/Store/Journal、GuidedAssessmentBridge、任意のGuidedProgressBridgeとILearningCheckpointSource。既存IExerciseProgressへの初回答記録、実験で検証された予測のみの記録。最終問題の表示マスク・中断時に復習へ移動し旧問題の再出題を拒否。
- 変更ファイル（Assets/ILW/配下）：`Pure/LearningCore/Guided/{LearningCheckpoint,LearningFlowController}.cs`、`Pure/Save/{GuidedProgressRecord,GuidedProgressSerializer,GuidedProgressStore,GuidedAssessmentBridge}.cs`、`Runtime/LearningUI/Guided/{GuidedLessonCoordinator,ILearningSourceAdapter,GuidedProgressBridge}.cs`、`Tests/Pure/Save/GuidedProgressTests.cs`、`Tests/Play/GuidedLessonPresenterTests.cs`、新規.csの.meta。
- 実測：同じCIコマンドで [Run 52954747123](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52954747123) 1293/1293成功、失敗0、約3.45分。[Run 52955782931](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52955782931) 1294/1294成功、失敗0、約2.91分。既存保存・履歴の互換性テスト、障害注入、復元・旧通知拒否、初回と再挑戦区別を含む。
- 設計判断：従来の保存ファイルを変更せず、別ファイル guided-progress.json（format 1）に確定位置と書込み意図を保存する。意図を保存してから既存成績APIを呼び、完了意図を確定。書込み結果が曖昧な場合は二重計上を防ぐため再送しない。障害発生時には記録の取りこぼしが残り得る（既存の異なる保存先への完全な原子性は保証しない）。ガイド保存の破損/競合時には上書きしない。従来教材の保存と進捗は直接変更しない。
- 未検証：Unityコンパイル、EditMode、PlayMode（共通Fakeテスト6件）、実際の既存Game Coreの保存API・起動時の復元順序・実教材の出題/ヒント/反例UI・No-Hintの全表示経路、WebGL永続化。復元には教材Adapterが同じ入力状態と位置を復元済みであることが必要。互換性検証前に全教材へ適用しない。
- 次工程：Phase 1-D。Unityが無い環境ではPure回帰・asmdef依存関係を確認し、Unityの実測は保留。影響のないPhase 2のシナリオ/採点Pure層を独立して実装する。

## Phase 1-D

- ブランチ：`feature/guided-learning-phase1d`（Phase 1-Cをbase）。Unityの実測がないため工程全体の完了とはしない。
- Phase 1-Cの最終実装CIで旧教材・保存・履歴を含むPure 1294件全件成功。追加回帰：`Assets/ILW/Tests/Pure/Architecture/ArchitectureRulesTests.cs` に共通LearningUI/Saveから教材固有実装やGame Coreへの禁止依存を明示。実測：追加後のCI [Run 52956557482](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52956557482) 1295/1295合格・失敗0・2.30分、[Run 52956645246](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52956645246) 1295/1295合格・失敗0・3.08分。実装コミット `a449d6f80f5322dfc264fa0065a9d4d847d4ad54`。
- 静的確認：既存 asmdef の Learning.Core は参照なし、Save は Learning.Core のみ、LearningUI は共通層のみ、Tests/Play は必要なLearningUI/Save/Studyを参照。Pure側にはUnity依存を加えていない。
- Unity 6000.6.3f1 のプロジェクト。現環境はUnity Editor・dotnet CLIなし。純C# CIはGitHub Actionsで実行。Unityのインストール・有料サービス・ライセンス追加は行わない。
- **Unity側の未実施検証（実行環境が利用可能になったら）**：既存 `tools/run-tests.ps1` でPure・EditMode・PlayModeを実施し、Logs内のXMLとEditorログで実測件数・失敗・未実行・コンパイルエラーを確認。
  - `GuidedLessonPresenterTests` 6ケース：操作/アニメーション・旧通知・形式・履歴・自由実験・最終マスク・保存復元/中断。加えて旧ExercisePanel、LessonPanel、BinaryRelationView、GraphMapperなど全既存テストの回帰。
  - 最終確認はいずれの形式/モードでも必要な入力表示を残して答え/ヒント/判定を隠す。Esc・AI質問・通常画面への戻りも実際の教材入口で確認。
  - 失敗時は該当工程の修正を優先。Windows/WebGLビルドと保存の実機検証はPhase 4で実施。既存のWindows/WebGLビルド方法を維持。
- 次工程：独立したPhase 2のPure部分のみ（教材固有シナリオと採点）。Unityのコンパイル・実機依存の統合は未検証と区別し、旧教材入口には無断で適用しない。

## Phase 3-B: クーロンの法則の力の倍率比較（Pure先行）

- ブランチ：`feature/guided-learning-phase3b`（Phase 1-DのPure回帰確認済みHEAD `aeb4474a67c016647a27e3ba6a83b3283240ca91` がbase）。Phase 2は別ブランチで未完了。Unity依存工程が完了したとは扱わず、影響を受けないPure計算結果の参照・回帰テストを独立して保存する。mainにマージしない。
- 新規ファイル（Assets/ILW起点）：Pure/Lessons/Physics.Electrostatics/CoulombForceComparison.cs, Tests/Pure/Learning/CoulombForceComparisonTests.cs と.meta。
- 既存CoulombResultの大きさを比較し、既存CoulombPredictionの倍率選択肢で一致時の分数表示、その他の比は丸めを明示。基準力0なら未定義、現在力0なら0倍。向き・SI換算・距離範囲の既存仕様と対数矢印は変更せず、比の教育例を純C#テスト。
- 実装コミット `e6cccb0bdd6f430f0ee3b039f0c0e8e06b4b0eb2`、Draft PR [#9](https://github.com/Lumiere2110/Interactive-Learning-World/pull/9)。[Run 52958787662](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52958787662) 1305/1305件合格、失敗0、約2.38分。
-Unityの実機・各教材のアダプター・実際の授業/演習UI・学習状態の復元・問題データは未検証/未実装。Phase 2の統合が済む前に全体を完了とは扱わない。
- 次：独立CIとレビュー。共通基盤・Phase 2の実教材統合を済ませた後に本ブランチのPure成果を接続・統合する。全教材展開は行わない。
