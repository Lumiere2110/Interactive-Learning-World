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
| Phase 2 集合と二項関係 | 14ステップデータ・採点Pure 1315件合格、Unity未接続 | [#6](https://github.com/Lumiere2110/Interactive-Learning-World/pull/6) |
| Phase 3-A バブルソート | 独立Pure識別追跡1300件合格、教材/UI未接続 | [#8](https://github.com/Lumiere2110/Interactive-Learning-World/pull/8) |
| Phase 3-B クーロンの法則 | 独立Pure倍率比較1305件合格、教材/UI未接続 | [#9](https://github.com/Lumiere2110/Interactive-Learning-World/pull/9) |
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
- Phase 1-Cの最終実装CIで旧教材・保存・履歴を含むPure 1294件全件成功。追加回帰：`Assets/ILW/Tests/Pure/Architecture/ArchitectureRulesTests.cs` に共通LearningUI/Saveから教材固有実装やGame Coreへの禁止依存を明示。追加後のCI [Run 52956645246](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52956645246) 1295/1295合格・失敗0・約3.08分。
- 静的確認：既存 asmdef の Learning.Core は参照なし、Save は Learning.Core のみ、LearningUI は共通層のみ、Tests/Play は必要なLearningUI/Save/Studyを参照。Pure側にはUnity依存を加えていない。
- Unity 6000.6.3f1 のプロジェクト。現環境はUnity Editor・dotnet CLIなし。純C# CIはGitHub Actionsで実行。Unityのインストール・有料サービス・ライセンス追加は行わない。
- **Unity側の未実施検証（実行環境が利用可能になったら）**：既存 `tools/run-tests.ps1` でPure・EditMode・PlayModeを実施し、Logs内のXMLとEditorログで実測件数・失敗・未実行・コンパイルエラーを確認。
  - `GuidedLessonPresenterTests` 6ケース：操作/アニメーション・旧通知・形式・履歴・自由実験・最終マスク・保存復元/中断。加えて旧ExercisePanel、LessonPanel、BinaryRelationView、GraphMapperなど全既存テストの回帰。
  - 最終確認はいずれの形式/モードでも必要な入力表示を残して答え/ヒント/判定を隠す。Esc・AI質問・通常画面への戻りも実際の教材入口で確認。
  - 失敗時は該当工程の修正を優先。Windows/WebGLビルドと保存の実機検証はPhase 4で実施。既存のWindows/WebGLビルド方法を維持。
- 次工程：独立したPhase 2のPure部分のみ（教材固有シナリオと採点）。Unityのコンパイル・実機依存の統合は未検証と区別し、旧教材入口には無断で適用しない。

- Phase 1-D 実装コミット `a449d6f80f5322dfc264fa0065a9d4d847d4ad54`、Draft PR [#5](https://github.com/Lumiere2110/Interactive-Learning-World/pull/5)。

## Phase 2（独立したPure部分から開始）

- ブランチ：`feature/guided-learning-phase2`、base Phase 1-D。Unityに依存する工程の完了扱いはしない。
- `Assets/ILW/Pure/Lessons/Math.Sets/GuidedRelationScenario.cs`：教材固有JSONの入力検査、1始まりラベル（pairsは0始まりindex）、既存BinaryRelationResultによる計算、LessonSession.Restoreに一括適用、対集合の指紋。
- `Assets/ILW/Pure/Lessons/Math.Sets/GuidedRelationAssessment.cs`：四性質の完全一致採点、既存PropertyCheckの反例、WarshallStep.Addedの集合で採点、EquivalenceAnalysis.FromPartitionで分割の妥当性を採点。既存6性質演習、半順序、ハッセ図、計算エンジンは変更しない。
- `Assets/ILW/Tests/Pure/Learning/GuidedRelationTests.cs`：1始まりの同期・正しい同値類、0始まり例の検証専用テスト、対称と反対称の両立/両方不成立、非同値の類、推移閉包、入力不正、指紋。新規.csは.meta同梱。
- 設計判断：シナリオの labels は省略可、指定時は既存Universeと一致。ガイドの入力はcustomの対または既存プリセットのどちらか。採点に新アルゴリズムを追加しない。単なる誤答を心理的原因に分類しない。
- 実測未確認：このコードのCIは実行後に追記。旧教材JSON・保存・通常表示は未変更。
- 残作業：14安定ステップをJSONに実装、同等問題プール・ヒントと復習・Adapterでの出題と既存成績接続、順序対/行列/有向グラフの同期・Warshallの論理再生、Unity・PlayMode・実機回帰。旧教材入口を有効化する前にNo-Hintと保存復帰の実動作を確認。

- 初回コミット `77354521e8e97fc643158aed4386a743f2aa157a`、Draft PR [#6](https://github.com/Lumiere2110/Interactive-Learning-World/pull/6)。[Run 52956678570](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52956678570) はCS0234でコンパイル失敗（既存Math名前空間による名前解決）。`System.Math.Truncate` と完全修飾して修正。純C#の再実行結果は確認後に追記。
- 追加：`GuidedRelationQuestionPool.cs` と.meta、同等問題候補の重複・参照・機械的難度条件・既出除外・候補枯渇を検証するテスト。generatorId と scenarioRefs を使い、教育的な同等難度は教材レビュー時に別途確認する。候補が尽きた場合は再挑戦の合格を仮定しない。

- 修正・同等候補プール実装コミット `d9073d89826f8ab11ebd7040703e1a0966ba984f`。[Run 52956915582](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52956915582) 1313/1313合格、失敗0、約2.93分。
- 教材データ追加：`Assets/ILW/Resources/Lessons/math.sets.binary-relation.json` に guidedLearning（14ステップ、18シナリオ、19評価、14復習、3最終プール）と参照される短文・詳細説明を追記。既存JSONの全内容は追記部分を除いて同一と検査済み（通常のID・本文・既存演習・保存は維持）。`GuidedRelationContent.cs` と.metaで評価器/形式/プール/操作定義の教材固有検証、GuidedRelationAssessmentに真偽・要素数・対称反対称の採点を追加。データ読み込み・通常教材動作のPure回帰テストを追加。
- 判断：問題プールは有限。最終同値類の候補は既習例を除いた2種類から選ぶ（枯渇時には再出題を停止）。同値/非同値の判定・分割の採点はPureで対応するが、最終問題の非同値候補や追加同難度候補、難度の教育的レビューは残作業。短文・詳細は必要に応じて展開。実際の操作、履歴、最終マスク、出題・ヒント・予測の確認・保存のUnity統合は未実装。
- 最新データ追加コミットのCIは確認後に追記。

### Phase 2統合前の採点・保存境界の補強（Phase 1-Cの追加要件）

- 既存GameBootstrap.LessonExerciseProgress.Record/RecordPredictionは、実際のSaveProgress/SaveStudyがfalse（保存エラー）を返しても呼出元に通知しない。ガイドの記録意図をCompletedと誤認する可能性があった。
- 変更：`Runtime/LearningUI/Guided/GuidedProgressBridge.cs` に任意のIGuidedExerciseProgressを追加し、成否付き経路を要求（UnsavedExerciseProgressは明示されたメモリ用）。`Runtime/Game/{GameBootstrap,GameBootstrap.Study}.cs` のガイド専用メソッドから既存の保存/履歴機能を呼び、両方の成功を確認する。従来のIExerciseProgress経路とその動作は維持。旧データの形式・ID・ロードは変更なし。
- `Pure/Save/GuidedProgressRecord.cs`：既存APIが一部書込み後に例外/失敗を通知した場合、同じJournal内の追加保存を停止する。既存成績の自動再送なし。 `Tests/Pure/Save/GuidedProgressTests.cs` に停止とPendingの検証を追加。 `Tests/Play/GuidedLessonPresenterTests.cs` に成否付きFake失敗時の停止・二重記録なしのテストを追加（合計7件、Unity未実行）。
- この補強はPhase 2の実教材の接続前に必要なため、Phase 2ブランチ内の独立コミットとして記録。実教材の有効化はまだ行わない。Unityコンパイル・ゲーム内実保存の部分成功時の動作は確認必須。真の原子的な複数ファイル保存や自動再送は実装していない。

- データ追加コミット `bf15b83da7c03ced3bfd3a51f54f0d0498f84f2c`、[Run 52957545410](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52957545410) は1315件中1313成功、失敗2。失敗は旧テストの破損データ合成でコピーしたtextsに対しGuidedLearning参照を渡さず、参照済みガイド文章が未知キー扱いになったため。教材の14ステップ読み込みテスト自体は成功。既存の意図したエラー個数2/3と未知キー拒否を維持し、`Tests/Pure/Learning/{BinaryRelationLessonTests,RelationExplanationTests}.cs` のテスト用LessonDefinitionコピーに元ガイドを引き継ぐ。製品側の検証条件は変更しない。
- 保存成否補強コミット `d651b9153555e1d4425ac67a8f29260b32c2075b`、[Run 52958102295](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52958102295) は修正前の旧テスト2件を含むため、最新コミットで再実行する。Unityは未実行。

### Phase 2 最新Pure実測

- 修正コミット `a6b827f155f6f1903b60e9f28efd345cc87cf1c5`、[Run 52958210831](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52958210831) 1315/1315件合格、失敗0、約3.13分。教材14ステップ読み込み・既存授業と演習・破損データの検証・保存意図の障害注入を含む。前コミットの [Run 52958102295](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52958102295) 1313/1315成功、同じ旧テスト2件失敗。その後解消した。
- Phase 2のUnity Adapter、画面入口、全表示経路のNo-Hint、復元順序は未実装/未検証。既存のRelationGraphMapperとLessonSessionを接続する際、問題プールの既出指紋をController/復元状態から読める契約が必要。Warshallの処理済み個数を位置に使い、0は元の関係、k>0はTransitiveSteps[k-1].After。以後の段階でシナリオを再適用して操作結果を消さないこと。実教材のUI有効化前にUnity 6000.6.3f1の検証必須。
- 他AIのDraft PR [#7](https://github.com/Lumiere2110/Interactive-Learning-World/pull/7)（fix/claude-save-and-answers）を確認。SafeFile/SaveStores/StudyStores/ExercisePanelの修正を含む。ブランチ・PRは変更していない。ガイド保存と既存演習の統合検証ではこの変更を取り込む際の相互影響・競合を確認する。勝手なマージはしない。

## 独立Pure部分の先行（Phase 3）

Unityの実行不能によりPhase 2全体を完了扱いしない。依存しない既存エンジンの参照部分をPhase 1-Dの検証済みブランチをbaseとする別のDraft PRへ保存した。Phase 2/3のUnity統合を順次実装し、共通検証・他AI修正の取り込み後に統合する。
- Phase 3-A: [#8](https://github.com/Lumiere2110/Interactive-Learning-World/pull/8) `2634184cfe1dd80d9f1c71fec78e572b405e3f8a`、feature/guided-learning-phase3a。BubbleOriginTrace.cs/BubbleOriginTraceTests.csと.meta。既存TraceのSwapだけから元IDを追跡、比較数/交換数・基本形/早期終了回数を確認。[Run 52958746047](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52958746047) 1300/1300成功・失敗0（約4.56分）。進捗更新 `ead3945d01442650c78d49cc6fcc7d52e044fa0d`。
- Phase 3-B: [#9](https://github.com/Lumiere2110/Interactive-Learning-World/pull/9) `e6cccb0bdd6f430f0ee3b039f0c0e8e06b4b0eb2`、feature/guided-learning-phase3b。CoulombForceComparison.cs/CoulombForceComparisonTests.csと.meta。既存力の倍率参照、ゼロ基準、方向と大きさの区別。対数矢印は維持。[Run 52958787662](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52958787662) 1305/1305成功・失敗0（約2.38分）。進捗更新 `9663cc8535c4d11257d7c02782d65f2f003b7565`。

## 再開時の優先順序（Phase 1-DのUnity未検証を解消）

- Phase 3のPure成果はそれぞれ独立した枝であり、Phase 2の実教材統合や3教材への一括導入を済ませたものではない。両ブランチの合格件数は個別の実測で、合計や統合済みテスト件数ではない。
- Unity 6000.6.3f1 の環境で、Phase 1-DのUnityコンパイル・既存EditMode/PlayModeと共通Fakeテストを実行し、エラーを解消する。次にPhase 2のチェック付き保存経路のコンパイル・障害テストを確認する。
- 既存Progress/Studyのロードが失敗して空の記録にフォールバックする場合は、それを正常なガイド復元として扱わないことを検証する（他AIのPR #7との互換性・破損保護確認も含む）。判定できない場合は保存機能を有効化しない。
- Phase 2の関係教材Adapterを任意の入口として接続し、同期表示・操作/予測/検証・ヒント/復習・最終No-Hint・保存復元・既存半順序/ハッセ図を実機で確認。次にPhase 3-A/B の個別成果を非破壊で統合し、残る教材データ・評価・UIを実装し検証する。
- Windows/WebGLビルド、3教材総合評価、移植計画はPhase 4で行う。現時点ではPhase 4未着手。全教材移植とmainへのマージ・公開は行わない。
