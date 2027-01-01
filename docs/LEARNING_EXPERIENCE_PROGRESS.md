# 学習体験改善 — 開発進捗・引継ぎ記録

更新日：2027-01-01（日本時間）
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
| Phase 4 試験教材統合・移植計画 | 統合ブランチで作業中・統合時点Pure合格・最新Unity未検証 | [#11](https://github.com/Lumiere2110/Interactive-Learning-World/pull/11) |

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

## 統合試験教材 — Phase 4 の進捗（2027-01-01 JST）

統合ブランチ：`integration/guided-learning-pilot`／[Draft PR #11](https://github.com/Lumiere2110/Interactive-Learning-World/pull/11)。
mainへ反映・公開していない。以下の「実装」はUnity実機での完成宣言ではない。

### 統合履歴・検証

| 成果 | コミットSHA | CI純C#結果 |
|---|---|---|
| PR #1〜5共通基盤、#6二項関係、#8識別追跡、#9倍率、#10監査の初回統合 | `8c709c70b167078d293e452ef891d712022d23fd` / `c24fba436302823cbe92adfa950d39bcf0bd9f60` / `eeda554d9f2625e25c98a92a1789a043c4845ce6` / `e8d2e723200640b4a0a7a59f1b7109fc0e1d69b6` / `8ebb946ba61924a53818645058c84df3efba98a6` | [1418/1418](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52970701325) |
| QA09〜13、自由実験の復元、最終正答の維持、古い通知、不正remedy、一時ファイル | `f9475504cb1eab5c31d08292f24315596febb47f` | [1421/1421、Explicit7](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52971074251) |
| QA14/16、変更なしチェックポイント保存省略、出題偏り防止 | `f81df7d03e7ec84722399b5196ac98a399df1b47` | [1425/1425、Explicit7](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52971409271) |
| 修正済Pure Explicitを通常化 | `20d2f866bb37f0444921d4227dc3bff9fba96d13` | [1432/1432](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52971819345) |
| 3教材データ（14＋10＋10ステップ）・テスト名修正 | `25102fa6e5c334bcd1d6bc693c75eff2c5d29b8b` / `bf46ccb035d764d52f3927793975892173ebefb1` | [1438/1438](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/52972663325) |
| 実教材Pureソース、全ステップ手動/自動、復元、自由実験 | `9f4f486c3ab65d82d3e893ef6a4bb8712ed1b3df` / `ca77ed7fe97937db924c9bb0c665aae5a18e898a` / `6597bff43fb4d44f7a891ccf9e37488ca1a9ae92` / `d997791c9b62920cfdf6604307101c03456e233f` | [1447/1447](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/53075071087) |
| 3教材の任意授業入口と実アダプター、最終復元時の別問題、形式切替時の入力保持 | `010d9dd69b24081f41e5d0309fdc44ef687f69b5` / `30efc977d10b12b4bb804b721774c20bb47a0029` | [1446合格/1失敗](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/53075655123)：フォント未収録文字。後続コミットで修正 |
| PR #12 Claude Mesh所有・ラベル16ファイルを競合なしで統合 | `0d83ebb52b680fe416ad0d8567cc5135e790d306` | [1446合格/1失敗](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/53076216621)：同じ文字検査 |
| Claude追加検証ブランチ `qa/claude-pilot-verification`（8ファイル）を競合なしで統合 | `2b848dabcded7ed1a4c6696778697744c60285bd` | [1455合格/1失敗](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/53076277463)：同じ文字検査。Claudeの過去実測は下記 |
| 二項関係の同期表示・四性質の独立説明、Unity試験追加 | `b99b28a7cc4ca82b99a844d7e2c606651b8ca7a5` | 後続CI |
| 曖昧な成績確定が残る教材の再起動・新runでの上書き防止 | `51c6f5d983890390f063fed155aaabdc05928d32` | 後続CI |
| asmdef境界CIとGameBootstrap背景Mesh所有 | `1cc83a03a4f8014fa036554a3fd59b2c08a0b15f` | 後続CI |
| フォント互換の自己ループ図形化・SI単位文字表記 | `012dbc55f84f12f44f80058795e7e3870d37bf98` | [1457/1457・37 asmdef/328ファイル成功](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/53076702276) |
| 概念別ヒント・通常確認の全11回復経路試験 | `444771023ceac770a117c67b02b9491b265b2788` | [1458/1458・37 asmdef/328ファイル成功](https://github.com/Lumiere2110/Interactive-Learning-World/actions/runs/53076797226)（3.4303分、失敗0） |
| PR #10 の監査文書追記1ファイルをマージ | `224763e370b49fb7cf1f7e2f1893bc36198f6770` | 文書のみ |

PR #7は確認時点でmainに既に取り込まれていた（他担当者の操作）。PR #6のbase差は累積進捗文書で調整し、教材実装を失わず統合。PR #12 は `04af4752581015b7e54c180cfce5f351a02477bf`、Claude追加検証は `8fa42ab9cdde5f1ffad662401c9bc54f772b7bf1` を第二親のマージコミットで取り込んだ。PR #12自体は閉じていない。Antigravity固有の追加PR/ブランチは確認した一覧では識別できないため取り込み未実施（担当者がpushしたらbase/head・実装・テストを照合する）。

### 変更範囲と判断

- `Pure/LearningCore/Guided/GuidedPilotSource.cs`：論理状態履歴、教材データからの保存入力再構成、操作・表示世代と対象の照合。Pure教材ソースは各既存計算エンジンに委譲する。
- `Runtime/LearningUI/Guided/{GuidedPilotAdapter,GuidedPilotHost,GuidedLessonCoordinator,GuidedProgressBridge}.cs`：既存教材と任意接続、再生待ち、状態保持、最終問題の復元、段階ヒント。既存教師なし教材を維持。
- `Runtime/LessonViews/Math.Sets/{GuidedRelationAdapter,RelationGraphMapper,BinaryRelationView}.cs`：14ステップの順序対・行列・有向グラフを同一結果から表示。1始まりのラベル、既存反例マッパー共用、欠落の0と赤い破線、Warshallの中継点と新規・過去追加色、成立した同値関係のみ同値類、性質別式とヒント。確認時は元の関係を表示、最終時は正解強調・ヒント無し。
- `Pure/Save/{GuidedProgressRecord,GuidedProgressStore}.cs`：曖昧なPending意図は消さず、同一教材の新run・進捗上書きも拒絶。ほかの教材は許可。未確定教材IDをインメモリ集合に索引化し、毎回全履歴を探索しない。記録の復旧手順は手動の照合が必要で、旧データを削除・修正しない。異なる保存ファイル間の完全な原子性は未保証。
- `Runtime/Game/GameBootstrap.cs`：QA08のうち背景・フレームの動的Meshをstageの所有物にする。Claude PR #12の既存コードを再利用。
- `Tests/Pure/Learning/GuidedPilotSourceTests.cs`、`Tests/Pure/Save/GuidedProgressTests.cs`、`Tests/Play/GuidedPilotIntegrationTests.cs`：34ステップ通過、古いイベント、復元、誤答・再挑戦、未確定の保存障害、表示切替、行列・グラフ・類の表示、No-Hint試験。PlayModeは本環境未実行。
- `.github/workflows/phase1a-validation.yml`／`tools/qa/asmdef-check.mjs`：PureをUnityのasmdef境界ごとにビルドし、従来の全Pureテストも実行する。Unity本体のコンパイル検証の代わりではない。
- バブルソートとクーロンの担当教材の追加内容は担当AIに委ねる。今回のクーロン修正はCIが指摘したフォント非対応の文字のみ（10^(-9)、10^(-2)）。数値・採点・設計を変更しない。
- QA14の過去メモリ保存計測：100/1000/2000意図、各100回の同一チェックポイントで書込み0回、合計約1.91/1.59/3.69ms、変更保存1回約3.64/4.56/18.57ms。実ディスク・WebGL性能は未測定。

### Unity実測の区別・次工程

Claudeの `docs/CLAUDE_INTEGRATION_REPORT.md` は検証ブランチ当時の報告：修正前QA17（internal越境によるUnityコンパイルエラー）、修正後 `461cc3e` の EditMode 1447/1447・PlayMode 402/402、Windows/WebGLビルド成功。PR #12側も当時のEditMode 1256/1256、PlayMode 392/392、Windowsビルド成功。**いずれも今回の最新統合HEADの実測ではない。** 最新統合ブランチをUnity 6000.6.3f1で開き、全EditMode/PlayMode、特に GuidedPilotIntegrationTests、GuidedRestoreTests、QualityStabilityTests、MeshCleanupTests、画面狭幅・切り替え・実保存・実機ビルドを追加確認すること。QA18の倍率1/9厳密入力は物理担当へ確認を依頼する。Windows/WebGLのセーブ実機と性能、最終確認の情報漏洩、学習効果の評価が完了条件。全75教材の一斉移植は禁止。

最終実測：実装コミット `444771023ceac770a117c67b02b9491b265b2788` で **Pure 1458件全合格、失敗0、37 asmdef/328ファイルのコンパイル成功**。通常確認11経路の誤答→回復→同一課題の再挑戦、最終確認の別問題への再挑戦を通過。以降は文書のみ変更。GitHub比較ではmain `a3c40ed10d2fd8c4485939309ba1269d26b7ff24` が共通祖先でbehind=0。PR #11のmergeableは確認時false（原因未特定）。mainへのマージは試みない。先行の文書コミット：`077b0fd25114b81ee8ec5b30bda0483297472194`。

## 統合管理を Claude Code へ移した後の進捗（2027-01-01 JST）

統合ブランチへの書き込みは Claude Code が管理する。詳細は `docs/INTEGRATION_REPORT_2027-01-01.md`。

| 内容 | SHA |
|---|---|
| PR #14 バブルソート授業の完成を統合 | `52ef272` |
| PR #13 クーロン授業（Antigravity）を統合 | `26ba5e3`、追加分 `cc50380` |
| 共通基盤の不具合 6 件を、再現テスト付きで修正 | `628d214`、統合 `3124cfd` |
| クーロンの入力例が正解と同じだった点を修正 | `f02d533` |

実測（`cc50380`）：純 C# 1484/1484、EditMode 1484/1484、PlayMode 460/460、Windows・WebGL ビルド成功。
上の「Unity 未検証」の記録は、その時点のもの。次は、利用者による 3 教材の学習効果の確認。

追加（`795d956`）：成績の書き込みが途中で止まった教材に「記録済みとみなして再開する」ボタンを付けた。純 C# 1486/1486、EditMode 1486/1486、PlayMode 463/463、Windows・WebGL ビルド成功。

追加（`72df811`、v1.28.0-beta.1）：PR #15・#16・#17 を統合。純 C# 1489/1489、EditMode 1489/1489、PlayMode 481/481、Windows・WebGL ビルド成功。開発責任者の判断により、試験公開版として公開する。学習効果の確認は、公開後にこの版で行う。
