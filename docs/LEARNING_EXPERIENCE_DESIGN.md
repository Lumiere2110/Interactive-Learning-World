# Interactive Learning World — Phase 0 詳細技術設計

- 作成日：2026-12-31
- 対象：`Lumiere2110/Interactive-Learning-World`
- 基準：`main` commit `e522b1e025503743734a8fcd694d7d1df39ff3ea`
- 状態：開発責任者による条件付き承認、Phase 1-A〜1-Dの分割および長期自律開発指示を反映。実装・検証状況は `docs/LEARNING_EXPERIENCE_PROGRESS.md` を正本とする。
- 配置先：`docs/LEARNING_EXPERIENCE_DESIGN.md`（前回Phase 0成果物を統合更新。別の設計書を作らない）

## 1. 目的、対象、非対象

既存Unityゲームの「説明を読む→操作する」体験を「短い概念→予測→観察・操作→検証→確認」に変える。シミュレーター形式／黒板授業形式の表示切替、手動／自動進行、授業／自由実験／演習モードを実装可能にする。

計算アルゴリズム、数値精度、既存教材ID、既存の保存・履歴JSON形式を変更しない。全教材への移植はPhase 4承認まで行わない。授業用解説からUnityで計算を再実装しない。

## 2. 既存構造との対応

| 既存機構 | 観察結果 | 再利用方針 |
|---|---|---|
| `Pure/LearningCore/LessonSession.cs` | パラメータ変更／RestoreとSnapshotChanged | 通常教材の計算を駆動。変更通知を購読 |
| `Pure/LearningCore/LessonSnapshot.cs` | 不変結果、Version、CalculationStep(Title,Detail) | 数値結果の正本。表示焦点・指導ステップは別定義 |
| `Pure/Algo/Core/Trace.cs` | AlgoEvent、Trace、TracePlayer、Moved/Position/Play/Pause | LAB計算と前後ステップを保持。二重のTickは禁止 |
| `Runtime/LearningUI/ExercisePanel.cs` | `recorded`で同一出題の最初の採点のみ記録 | 既存問題の採点と記録経路を活用 |
| `Runtime/Lab/AlgoLessonPanel.cs` | 5段階タブ、TracePlayer、独自Quiz | 既存UIに薄いアダプターを接続 |
| `Runtime/ExperimentUI/ExperimentFlowView.cs`、`Runtime/LessonViews/Physics.Electrostatics/CoulombView.cs` | 理論／予測／実験／比較、値変更と採点 | 既存実験フローをアダプターで観察 |
| `Pure/Save/ProgressRecord.cs`、`ProgressSerializer.cs` | format=1、教材状態と初回答成績 | 形式維持、新規ガイド状態は別枠 |
| `Pure/Study/StudyLog.cs`、`StudySerializer.cs` | format=1、Exercise/Prediction/Experiment、ヒント数 | 既存学習履歴を維持、記録済みの追試は再計上しない |
| `Pure/Study/StudyReport.cs` | StudyLogから復習と理解の目安を導出 | 現行集計ルールを変更せず利用 |

**注意点**：`StudyEvent.Clean` は「正答かつヒント0」であり、「初回正解」そのものを区別する専用フィールドではない。既存の最初の回答のみを記録する仕組みと組み合わせて保持する。再挑戦後の正解は同じ出題の成績として二重計上しない。

## 3. アーキテクチャと依存方向

以降、コード・教材・テストのパスは特記がない限り `Assets/ILW/` を起点とする。設計中の新規型と既存型を区別する。

```text
教材JSON（既存＋任意のguidedLearning）
        |
        v
Pure/LearningCore: GuidedLessonDefinition / LearningFlowController / LearningRunState
        ^                                      |
        |                                      v
Runtime/LearningUI: GuidedLessonCoordinator -> ILearningSourceAdapter
                                 |         |           |
                                 v         v           v
                          LessonSession  LAB Trace   Coulomb flow
                                 |
                          既存計算エンジン

Runtime/LearningUI: BlackboardPresenter / SimulatorPresenter / FocusOverlay
                        (表示の実装。計算・採点はしない)
```

`ILW.Learning.Core` は他のILWアセンブリを参照しない既存の依存規則を守る。`LearningFlowController` はUnity非依存で、学習ステップと待機条件の有限状態機械だけを持つ。実際の計算データとScene GameObjectの紐付けはUnity側のアダプターが担う。

通常教材・LAB・電磁気学の間で `ILessonView` や `LessonSession` の形を無理に統一しない。薄いアダプターでイベント・表示対象・完了通知を収集する。Phase 1でまずFake adapterを通した共通契約を検証し、教材特有の移植はPhase 2以降。

## 4. 新規クラス・インターフェース案

| 追加先 | 型 | 責務 |
|---|---|---|
| `Pure/LearningCore/Guided/` | `GuidedLessonDefinition` | 教材IDと安定stepId付きステップの不変定義 |
| 同 | `LearningStepDefinition` | id, phases, explanationKey, detailKey, focusIds, scenarioRef, assessmentRef, next, recovery |
| 同 | `LearningFlowController` | ステップ状態、開始・進行・待機・解答後分岐、戻る、停止 |
| 同 | `LearningRunState` | stepId、phase、再生位置、snapshot/trace識別子、進行方式、形式、モード、出題状態・試行状態 |
| 同 | `LearningFlowSignal` | 操作受理、予測確定、採点完了、アニメーション完了等のイベント |
| 同 | `LearningMode` / `PresentationStyle` / `PacingMode` | 授業・自由実験・演習／シミュレーター・黒板／手動・自動 |
| 同 | `GuidedLessonParser` | 任意のガイドスキーマの検証と既存定義との結合 |
| `Runtime/LearningUI/Guided/` | `ILearningSourceAdapter` | 対象IDの解決、モデルイベントの提供、待機操作の検証・完了通知 |
| 同 | `GuidedLessonCoordinator` | ControllerとAdapter、Presenterを結ぶ。MonoBehaviour側の唯一の自動Tick所有者 |
| 同 | `ILearningPresenter` | 同じLearningRunStateをシミュレーター／黒板として描画 |
| 同 | `SimulatorLessonPresenter` / `BlackboardLessonPresenter` | 各形式の表示。黒板は要点を段階的に開示 |
| 同 | `LearningFocusOverlay` | 指定対象と更新差分の強調。対象識別に失敗した場合は明示通知 |
| 同 | `LearningAssessmentBridge` | 既存ExercisePanel/Quizから初回採点・再試行判定を受け取る |
| 同 | `LearningProgressBridge` | ガイド状態を既存Progress/Study保存と競合させず同期 |
| Phase 2以降 | `LessonSessionLearningAdapter`, `AlgoTraceLearningAdapter`, `ExperimentLearningAdapter` | 3系統固有の橋渡し |

ここに挙げた型・ファイルは各工程の設計。実装済みかどうかは進捗記録を参照する。Phase 1のAPI詳細はテスト駆動で微調整する。

## 5. 教材データと互換性

### 5.1 推奨データ形式（通常教材）

既存 `Assets/ILW/Resources/Lessons/<id>.json` に、**任意**の `guidedLearning` を追記する。既存の `goals/terms/formulas/sections/parameters/texts/about` は残す。未知のトップレベルキーを拒否する `LessonDefinitionParser.TopKeys` に明示的に追加し、定義の検証を行う。ガイド記述がないときは従来画面にフォールバック。

以下は `guidedLearning` 部分だけの完全な最小例（既存教材の他のキーは省略）。実装時のfixtureであり既存教材への追加はまだ行わない。教材固有のシナリオ・評価器の名前もPhase 2以降に登録する。

```json
{
  "format": 1,
  "startStepId": "relation.pair",
  "scenarios": {
    "pair-empty": {"adapter": "relation", "size": 3, "preset": "custom", "pairs": []}
  },
  "assessments": {},
  "steps": [
    {
      "id": "relation.pair",
      "scenarioRef": "pair-empty",
      "phases": [
        {"phase": "act", "explanationKey": "guide.relation.pair.act", "focusIds": ["relation.cell.0.1"], "waitFor": ["accepted-operation"]},
        {"phase": "reveal", "explanationKey": "guide.relation.pair.reveal", "focusIds": ["relation.edge.0.1"], "waitFor": ["animation-completed"]}
      ],
      "next": null
    }
  ]
}
```

`explanationKey`・任意の`detailKey`は既存textsへ追加するキー。例では該当2キーを用意する。`next:null`は終端、実教材では最後のステップに最終確認を必須とする（上は共通基盤の最小fixture）。対象IDは意味的な識別子であってGameObject名ではない。ガイド記述のない教材を変更しない。既存教材ID・公開済みstepIdは維持し、削除・改名には移行表を用意する。詳細なスキーマ・事例は§14～17。

### 5.2 LAB

`Assets/ILW/Resources/Lab/Algorithms/<id>/content.json` は既存 `format:1` を維持。案は同様の任意 `guidedLearning` キーだが、`AlgorithmContent.Parse` の既存 `Known(...)` とモデル追加が必要。Phase 1-Aでは共通パーサーを独立作成し、既存の `AlgorithmContent` 読込に最小限の接続を実装する。既存 `quiz` や `texts` を複製・移動しない。

### 5.3 読込と欠損時

ガイドキー自体がない場合は既存授業画面を使う。キーが存在するが不正・矛盾の場合は「準備中／データ不正」を明示してガイド進行を停止し、既存通常表示への安全な切替を提供する。黙って学習順序を変えたり計算し直したりしない。学習形式を切り替えたために同じ採点を再送信しない。

### 5.4 後方互換性テスト

ガイドなし既存JSONの全件読込、ガイドありJSONの読込、未知キーのエラー、欠損stepId・重複stepId・未定義next/scenarioRef/assessmentRef/recovery、到達不能ステップと無限自動循環（明示的ユーザー再挑戦ループ以外）の検出、既存 `ProgressSerializer.Format=1` と `StudySerializer.Format=1` のラウンドトリップを検証する。

## 6. 授業の状態遷移

`LearningMode=Guided | FreeExperiment | Exercise`、`PresentationStyle=Simulator | Blackboard`、`PacingMode=Manual | Auto` は独立した軸とする。初期値は `Guided + Simulator + Manual`。画面形式とペースを変えても学習セッション、計算Snapshot、問題状態は維持する。

```mermaid
flowchart TD
  A[教材を開く] --> B{有効なガイド?}
  B -->|なし| L[従来画面]
  B -->|あり| C[ステップと処理段階を提示]
  C --> D{現在の段階の全待機条件成立?}
  D -->|未成立| D
  D -->|成立| E{採点結果}
  E -->|誤答| F[原因に応じた復習または一般解説]
  F --> G[再挑戦の準備]
  G --> C
  E -->|正答・採点なし| H{手動/自動}
  H -->|手動| I[次へ待ち]
  H -->|自動| J[次の処理段階またはステップ]
  I --> J
  J --> K{単元末の最終確認を通過?}
  K -->|未完了| C
  K -->|完了| M[結果・復習候補を提示]
```

各ステップは `Ready -> Presented -> AwaitingCondition -> Completed -> Next/Finished`。処理段階 `predict | act | reveal | check | remedy` は必要なものだけ順に配置する。`predict` は予測を確定させ、誤予測でも観察・検証に進める（正解を要求して実験を禁止しない）。`check` の誤答は復習と再挑戦へ分岐。`remedy` は復習であり成績の追加計上ではない。最終確認は明示的なcheck段階で、全必須小問が正答した時のみ単元修了とする。詳細は§14。

**機械的遷移規則**：待機条件はAND。操作・予測・回答・アニメーション完了を待つ必要があれば自動でも待つ。時間経過だけをアニメーション完了としない。Pauseは自動遷移と再生を停止し、回答・許可済み操作は受け付ける。Backは表示履歴に戻る。モデル操作の取消は既存の可逆API/Restoreで可能な範囲に限定し、取り消せない変更を隠さない。逆方向・表示再構築だけで採点・学習イベントを発行しない。

## 7. モード・画面切替と状態の保持

単一の `LearningRunState` をControllerが持ち、Presenterは破棄・再構築可能なステートレス投影とする。黒板／シミュレーター切替時は同じ `stepId`, Snapshot.Version, 選択中の問題ID・seed, 未確定解答、ヒント段階、誤答回数、論理再生位置を共有する（補間途中は再生停止して同じ論理フレームへ再投影）。ゲームオブジェクト・Canvas/Presenterのインスタンスは状態の正本にしない。

- **形式切替**：Controllerを維持しPresenterだけ交換。操作待ち・自動停止理由は保持。アニメーションは一時停止し、再生可能な位置から再投影する。
- **ペース切替**：Manual/Autoのフラグ変更。待機条件が未完了なら自動進行しない。
- **モード切替**：GuidedからFreeExperimentに移ると進行チェックポイントを保持し、自由な値変更を許す。Guidedへ戻る際は元のStepが前提としていたSnapshot/Traceと現在の状態の差を検出し、「実験状態を維持して再開始」か「安全に元の教材状態へ復元」を選べるようにする。無断のリセットは禁止。
- **Exercise切替**：同じ問題ID・seed・試行状態を再利用。`ExercisePanel` を作り直す際に未確定回答・ヒント段階が消えない設計が必要。Phase 1では契約を定義、実際の各教材UI接続は段階的に実装。
- **計算操作の重複防止**：`LessonSession` は状態変更通知の唯一の経路とし、LAB再生のTickの所有権を1つに絞る。

## 8. 保存と学習履歴

### 8.1 正本と記録内容

- **計算状態**：現行 `ProgressRecord`（既存`progress.json`）を正本として保つ。既存教材ID・ExerciseScoreの意味は不変。
- **学習イベント**：現行 `StudyLog`（既存`study-log.json`）のみが学習履歴の正本。`StudyReport`はその集計結果であり、直接編集しない。
- **ガイドの画面・進行状態**：既存シリアライザのformat 1を変更しないよう、新規の `guided-progress.json`（format 1、lessonIdごと）で管理することを提案。フェイル時は既存計算状態を壊さずガイド先頭へ安全に復帰できる。具体的な保存APIの導入はPhase 1末に小さく行う。

### 8.2 保存モデル提案

`GuidedProgressRecord { format:1, lessons:{ lessonId:{ runId, stepId, phase, mode, presentation, pacing, scenarioFingerprint?, tracePosition?, questionId?, seed?, firstAnswerRecorded?, attemptCount?, hintsShown?, assessmentRecords? }}}`

`stepId`のみが安定参照。データ改訂による不一致時は移行ルールに沿い、該当教材のガイド状態だけ安全に初期化する。既存 `ProgressRecord` と `StudyLog` は削除・変更しない。JSON保存は一時ファイル経由の安全な置換など既存`SafeFile`を再利用する。

### 8.3 採点と二重計上

出題インスタンスの識別は **(lessonId, runId, stepId, assessmentRef, questionSeed/instanceId)**、初回成績の記録単位は§14.3のquestionGroupId/assessmentRefとする。各評価単位の最初の有効な確定回答のみ既存 `IExerciseProgress.Record(...)` / LAB既存 `progress.Record` に通す。同じ問題の再解答は学習画面内の `firstTryCorrect`, `eventuallyCorrect`, `attemptCount`, `hintsShown` を更新するが、既存 `ExerciseScore` と `StudyLog` に二重計上しない。既存 `ExercisePanel.Check()` の `recorded` とLABの `answered` を保持する。`StudyEvent.Clean`の意味は変えない。同一最終関門の復習後の同等問題はseedが変わっても同じ評価単位の再挑戦として扱う。独立した新規学習（別run）のみ新しい評価として記録する。予測と確認は別評価単位とし、既存の予測イベントと演習イベントを同じ回答から重複発行しない。

**重要な境界**：初回回答が誤答、その後正答した場合、過去の `StudyEvent` の `correct` をtrueに書き換えない。再挑戦の達成情報はガイド進行ファイルに保持する。`StudyReport`は既存の初回答による傾向を継続表示する。Phase 1で一時ファイル/プロセス終了の境界をまたぐ重複防止トークンの復元テストを追加する。

### 8.4 データ整合性の未解決

進捗、学習履歴、ガイド進行が別ファイルのため、電源断や保存失敗で部分的な更新が発生しうる。Phase 1では記録意図を先に永続化してから既存経路で初回成績を記録し、ガイド側の完了保存に失敗したときはデータ不一致を通知する。厳密なトランザクション保存は範囲外とし、不一致時の再記録禁止を優先する。既存2ファイルとガイド側で共通イベントIDによる原子的照合がないため、先行する永続化済みの記録意図（pending token）を保存し、再起動時に成否不明のtokenは自動再送しない。取りこぼしの可能性も通知し、既存成績を無断補正しない。この扱いを障害注入テストで検証し、厳密な原子性が必要なら別設計で承認を得る。

## 9. テスト計画

**Pure C#**: Controllerの全遷移、auto/手動、全waitFor種類、正誤分岐、無効イベント拒否、戻り、複数回通知の冪等性、二重イベント受理防止、JSONスキーマ異常・参照先欠損・後方互換性、同じseedの再現性、ガイド保存のラウンドトリップ、旧データ読込、初回誤答→再挑戦成功、ヒント加算、学習ログと成績の不変性、ArchitectureRulesTests。

**Unity EditMode/PlayMode**: シミュレーター／黒板切替時のSnapshotと問題状態の一致、焦点が該当する要素に付くこと、古い焦点の消去、animation-completeを受ける前の自動停止、操作待機、無効な対象のエラー表示、演習の先頭採点のみ記録、ガイドなし教材の従来動作、LABのTrace単一Tick、既存教材UIの挙動。

**実機**: 1600×900と1280×720、Windows/WebGLでスクロール・文字切れ・操作可能性を確認する。学習者に「今何が起き、なぜ起こり、どこが変わったか」を説明してもらい、画面要素の視認性と操作で詰まる場所を記録する。

基準コマンド：`dotnet test Tests.DotNet/ILW.PureTests.csproj`、`tools/run-tests.ps1`。テストを実行していない現段階では合格とは報告しない。

## 10. Phase 1 実装順序（最小リファクタリング）

開発責任者の追加決定により、Phase 1を次の独立した工程に分ける。各工程は先行工程の承認済み設計・変更を基準とし、実装・検証・コミット・進捗記録を行う。重大な不具合が残れば依存工程は停止する。環境に起因する未検証は明記し、影響しない作業を続ける。

| 工程 | 主な実装 | 工程の完了条件 |
|---|---|---|
| 1-A 学習共通基盤 | Pureの定義・状態・進行・フレーム・イベント・任意JSONパーサー | 待機・正誤・復習・再挑戦・停止・戻り・旧イベント拒否・旧データ互換の純C#テスト成功 |
| 1-B 学習画面 | RuntimeのAdapter/Coordinator/Presenter契約、Fake教材、シミュレーター・黒板、焦点、進行バー・同期解説、画面・モード切替 | Fake教材で同一フレームの両画面、待機と通知同期、履歴、制御を確認。Unity環境がない場合は未検証を区別し、影響を受けない1-C作業のみ続行 |
| 1-C 採点・保存 | 予測と確認、ヒント・復習・同等問題、No-Hint Gate、初回答記録、保存復元、障害時保護 | Pureの採点・復元・障害注入・既存成績の非重複テスト成功、Unity接続の未検証を明記 |
| 1-D 共通基盤の検証 | 純C#・Unity EditMode/PlayMode・既存機能回帰 | 実行できる各テストの実測結果。Unity未検証がある場合は明記して、依存する実機検証・リリースは完了扱いにしない |
| 2 / 3-A / 3-B / 4 | 集合・二項関係 / バブルソート / クーロンの法則 / 3試験教材の統合と移植計画 | §15〜17と§18に準拠。全教材の一斉移植・公開は別途ユーザー評価と承認が必要 |

全工程共通で、mainへの直接変更・マージ・公開・強制push・他AIの変更の上書きは禁止。Phaseごとの開発ブランチと依存関係が明示されたDraft PRを作成する。純C# CIは対象開発ブランチに限定する。各工程の記録は `docs/LEARNING_EXPERIENCE_PROGRESS.md` に集約し、判断理由・実測値・未検証事項も記載する。

## 11. Phase 1 完了条件

- Pure C#とUnity表示層の依存規則を満たし、既存の計算処理への意味的変更ゼロ。
- 同じFake教材の授業ステップが、手動／自動、シミュレーター／黒板の両表示で動く。
- 操作・予測・回答・アニメーション完了それぞれの待機条件がスキップされない。
- 重要ステップと単元末の確認問題、特定できる誤答理由→反例・ヒント→再挑戦、分類不能時の一般復習、最終確認失敗→別の同等問題への再挑戦が共通の流れで表現可能。最終確認中は必要な問題データを残し、答えの漏洩を防ぐ。
- ガイドを持たない教材が従来と同じ動作をする。
- 同じ問題の誤答後正解、画面切替・再開で成績・StudyLogを二重計上しない。
- 既存`progress.json`と`study-log.json`のformat 1読み書き互換を確認し、ガイド進行状態の再開ができる。
- 変更箇所に自動テストを追加し、Pure C#/Unityテストの合否を実測値で報告。実行不能な環境では未検証と報告する。
- 対象教材の個別改修を実施しない。公開・mainへのmergeを行わない。

## 12. 残る検討事項と採用した暫定値

1. **画面定義**：黒板の「文字を段階的に描く」速度・レイアウトの最適値は未確定。Phase 1では行単位で開示し、タイプライター効果は追加しない。
2. **自由実験から授業復帰**：計算状態が変化した場合はユーザーに明示選択させる。黙ってリセットしない。
3. **学習データの耐障害性**：複数ファイル間の完全な原子更新は未解決。既存データの保持と重複記録防止を優先する。
4. **保存内容の粒度**：未確定回答やアニメーションの補間途中は永続化対象外。再開は確定済みステップ/論理位置から行う。途中の入力保持は同一セッション内のみ。
5. **既存パーサー統合**：通常教材の`LessonDefinitionParser`とLABの`AlgorithmContent.Parse`のパーサー差分はアダプターが吸収。既存フォーマット番号は変更しない。
6. **自律開発**：ユーザーは各工程の完了条件を満たした場合に次工程への自律移行を許可済み。軽微な実装判断は記録し、既存データの破壊リスク・基本方針変更・解決不能な重大不具合・追加費用・認証や環境による継続不能では停止する。

## 13. Phase 0 調査・検証状況

- 調査対象：`main` (e522b1e)、既存 `docs/`、`LearningCore`、`TracePlayer`、`ExercisePanel`、`ProgressRecord`、`StudyLog`、`StudyReport`、`StudySerializer`、教材JSONとテスト。
- 実装変更：なし。
- テスト実行：なし（未確認）。
- 再調査：2026-12-31時点の `main` は同じ `e522b1e025503743734a8fcd694d7d1df39ff3ea`。確認したブランチは main / gh-pages、PRなし。docs配下に学習体験改善専用の既存設計書なし。書込権限は未付与と表示された。
- 今回の変更：設計書のみにレビュー条件を統合する。計算コード・Unity・教材JSON・保存形式は変更しない。
- 当時の次作業：設計をレビューする。現在は条件付き承認済みで、最新の工程・CI結果は進捗記録を参照。

## 14. 共通教育設計（開発責任者レビュー反映）

### 14.1 表示・同期契約

基本画面はキャンバス（図・モデルまたは黒板）、操作バー、同期解説、予測・確認パネルの4領域。小画面では既存 SmallLessonLayout を利用し、必要な操作・解答欄を隠さない。原則1ステップ1概念。同期解説は「今何をするか／なぜ／何が変わったか」を短文（目標2行、画面幅に合わせ折返し）で伝え、詳細・定義・式の導出は展開式。色だけで意味を伝えず、枠線・ラベルを併用する。

- 共通の不変表示フレーム（新規 LearningFrame 案）: runId, stepId, phase, generation, sourceRevision, position, before/afterへの論理参照, focusIds, narrationKey/args, pendingConditions, assessmentVisibility。通常教材の position は論理ステップ/アニメーション位置、LABはTracePlayer.Position、Warshallは段階番号。Snapshot.Versionはセッション内版で永続的同一性ではない。
- 入力は Coordinator → Adapter → 既存エンジン → 受理されたSnapshot/Trace → Controller → Presenter の一方向。文章・強調・モデルは同一フレームで反映。過去版のフレームを受け取った描画・完了通知は破棄。再生中は処理前、処理中、処理後を区別し、処理前の画面に処理後の答えを混ぜない。
- phaseの開始ごとにgenerationを増やし、操作受理とアニメーション終了は同一 (runId, stepId, phase, generation, sourceRevision, position) に結びつく。二重click、連打、Back、リセット、形式切替、Trace再生成で古い通知が届いても無視。アニメーションがない場合だけ明示的no-animation完了。アニメーション失敗は停止し再投影/再試行を示す。
- 自動進行は教材のtraceを一括消費しない。待機段階では TracePlayer.Pause、ガイドの再生はCoordinatorから一イベントずつ StepForward/JumpTo 等を呼ぶ。既存通常タブのTickはガイド有効中停止。関係の独自TickPlaybackと電磁気の既存ステップ更新にも同じ所有権規則を適用。比較→交換等の順序は変更しない。
- Guidedは現在の操作だけ誘導（必要以外のモデル変更を確認/禁止）。FreeExperimentでは制約のある学習進行を解除し全既存操作を許す。Exerciseは問題に必要な入力だけを許す。シミュレーターと黒板は同一の4領域、論理フレーム、操作・採点契約を共有。黒板は式・行・図を段階的に開示するだけで独立した計算器にしない。

### 14.2 データ契約と採点

通常教材とLABの既存ID・ファイル・formatを保持し、任意の guidedLearning.format=1 を利用。共通パーサーは型と参照のみを検証、固有の scenario/assessment 検証は各アダプターと対応するPure教材層が担う。未登録adapter/evaluator、未知のfocusId、無効な範囲やseed生成不能はガイドを停止して通知（従来表示へ戻せる）。テキストの必須キー・プレースホルダーも検証。新しいトップレベルキーは厳格パーサーへ明示登録する。旧データを一括変換しない。

| フィールド | 型と意味 |
|---|---|
| format / startStepId | 整数1 / 安定ID |
| scenarios | ID→入力条件のみ（関係の対、配列と変種、電荷・距離等）。計算結果を正解として保持しない |
| steps[].id / scenarioRef / next | 安定ID / シナリオ参照（省略時同一入力を維持） / 次のIDまたはnull |
| phases[] | predict, act, reveal, check, remedyのいずれか、explanationKey, detailKey?, focusIds[], waitFor[]（AND）。phaseの順序は配列順 |
| phases[].operation / eventSelector | 操作対象・期待する受理済み操作 / Trace.Kind・LineId・TextKeyなど、数値の固定positionに依存しないセレクター。複数一致は順序と範囲を明示 |
| phases[].assessmentRef | 評価ID。predict/checkに必要。checkでは初回回答成績を記録、predictは既存Prediction経路があれば利用 |
| assessments | ID→ evaluatorId, scenarioRef?, kindId, questionGroupId, inputFormat, seedPolicy, visibility（guided/final）, recoveryRefs, equivalentPoolRef? |
| recoveryRefs / recoveries | 誤答原因ID→復習ID。`unknown` の共通復習を必須。`guidedLearning.recoveries` は復習ID→scenarioRef?, explanationKey, detailKey?, focusIds, waitFor, operation?, eventSelector? |
| equivalentPoolRef / equivalentPools | `guidedLearning.equivalentPools` のIDへの参照。最終関門に必須。同一の学習目標・難易度・入力形式・採点規則を満たす別問題生成器/入力集合の意味検証はアダプターで行う |

詳細なJSON例は各教材節に示す。いずれも設計例であり、既存コードのAPIはまだ拡張していない。教材別の追加scenarios/assessmentsは新規Pure評価器に入力を渡す。UIは正誤・分類・seed抽選を行わず、既存の IExercise.Grade / QuizQuestion.Grade または教材固有の純C#評価器に委譲する。既存の問題の種類を再利用できない場合のみ、既存kindIdを上書きせず安定したguided用kindIdを追加し、IExerciseProgress・StudyInfoの種類一覧にも登録する。選択肢の誤り理由は検証済みの特定の選択肢、明示された誤答パターン、構造的な差分に限って紐付ける。同じ答えから複数の原因が考えられる場合は原因不明（null）。未入力や形式不正は提出前に拒否し誤答扱い・記録しない。

### 14.3 最終確認（No-Hint Gate）と復習

1. 各教材は中間checkを配置し、最後に必須の最終確認セットを置く。採点中の評価対象は固定された入力・問題ID・seedとそのモデルスナップショット。画面切替で再生成しない。
2. 出題中は答えに結びつく解説、結論ラベル、該当箇所の強調、補助線、ヒント、解答済みTrace位置、結果の数値・矢印等を両形式で隠す。問題の前提となる数値・符号・距離・集合・順序対・頂点ラベル・比較対象配列・コード断片（問題が要求する場合）や解答入力の可視性は保持する。詳細解説、戻る操作、モード/タブ変更による答え漏洩は、問題を中断して復習に移る操作として扱い、同じ最終問題へ無条件に復帰しない。
3. 初回誤答はその時点の成績、復習後の正答は到達状況として別に保持。全小問を正答するまで修了にしない。誤答後に同じ最終問題の答えを見せて再採点するのではなく、復習用反例→必要に応じヒント→別の同等問題へ。再挑戦先を確定した後は再びヒントなし。別問題は入力指紋（教材固有の入力・出題内容）も比較し、seedだけ違う同一入力を避ける。候補枯渇時は準備不足を表示し修了扱いにしない。
4. 評価の永続的な単位は (lessonId, runId, stepId, assessmentRef / questionGroupId)。各出題には別instanceId・seed・attemptIdを持たせ、最終同等問題にも同一評価単位の初回記録済みフラグを継承。小問ごとに記録するかセット全体に記録するかは一貫して選ぶ（ここでは既存kindに対応する小問ごと）。部分点の表示は可とするが、最終合格は全必須小問正解。新規runだけが新しい初回評価となる。過去の記録は更新しない。§8.4のpending tokenも評価単位に合わせる。
5. 復習中の自由実験は成績の追加記録にしない。既存のExperiment学習イベントは通常の自由実験の記録経路に限り、再描画や再挑戦によって増えないようにする。

## 15. Phase 2 — 集合と二項関係

### 15.1 既存接続とスコープ

教材ID math.sets.binary-relation、Resources/Lessons/math.sets.binary-relation.json。
既存の Pure/Lessons/Math.Sets/{BinaryRelationLesson,BinaryRelationResult,RelationExercises,RelationPresets,RelationTexts}.cs、Pure/Models.Math/Sets/{BinaryRelation,Universe,OrderedPair,RelationProperties,RelationClosures,EquivalenceAnalysis,PartialOrderAnalysis}.cs、Runtime/LessonViews/Math.Sets/{BinaryRelationView,RelationGraphMapper}.cs、LessonSession、ExercisePanelを再利用する。

- size(1～8)、preset、relation（BooleanMatrix）と保存状態を変更しない。ペア操作は既存行列を編集し LessonSession.SetParameter を経由。順序対一覧・有向グラフ・行列は同一 BinaryRelationResult.Relation から描画。行＝出発点、列＝到着点。関係の差は受理済み結果やWarshallStep.Addedを表示する。
- 開発責任者の追加決定：試験教材のラベルは既存 RelationPresets.NumberSet(n) の1～n（内部index 0～n-1）を使用する。divides/mod2等の意味も変えず、別のラベル付き結果やガイド専用0始まりUniverseを作らない。入力pairsは内部index、画面・解説・回答は既存Universeのラベルを読む。数学検証用として A={0,1,2} と R={(0,0),(1,1),(2,2),(0,1),(1,0)}、同値類{0,1}と{2}の例はPureテストに残す。試験画面上の対応例は A={1,2,3}、R={(1,1),(2,2),(3,3),(1,2),(2,1)}、同値類{1,2}と{3}。既存エンジンの結果をそのまま利用する。
- 新規 RelationLearningAdapter（LessonSessionLearningAdapterの薄い拡張）、GuidedRelationScenario、GuidedRelationAssessment（既存のproperty選択、matrix採点、同値閉包を利用して単一性質、推移閉包の追加対、分割解答を補う）。最終問題の際は既存 exercise dataを使い、Property結果・同値類・閉包差分はいったん非表示。
- BinaryRelationViewの独自playbackはguide中Coordinatorに制御を渡す。WarshallのBefore/Via/Added/Afterを同じ論理frameで表示し、エンジンが供給した追加対をすべて列挙。反射・非反射・対称・反対称・非対称・推移の既存説明、半順序・ハッセ図、閉包・既存演習は従来通り残す（ガイドでは追加の復習リンクを提供し、半順序を今回の合格必須にはしない）。

### 15.2 学習ステップ（安定stepId、順番）

以下の例は既存の1始まりラベルを使用する試験教材用custom。各行の「予測」は確定→act/revealで検証、checkは表示が止まって採点待ちとなる。Rの仕様は入力例、答え欄はテストの独立した数学的オラクルであり、本番の正解値の直書きではない。

| stepId | 学習概念 | 予測・操作・検証、強調対象 | 確認・正解を得るAPI |
|---|---|---|---|
| relation.set | 集合・要素 | Aの3要素、A×Aの格子を確認。頂点/行列ラベルを残す | 要素を選ぶ（Universe.Labels/Size、FiniteSet） |
| relation.pair | 順序対と方向 | 空関係→(1,2)を追加。1行2列・1→2・一覧が同時更新。逆向きは別の対 | (2,1)は存在するか BinaryRelation.Contains |
| relation.reflexive | 反射律 | A全要素の自己ループが必要。R={(1,1),(2,2)}から不足セルを探し追加 | RelationProperties.Check(Reflexive)のHolds/Counterexample |
| relation.symmetric | 対称律 | (1,2)を追加した後、逆の(2,1)が必要か予測。逆方向の差分を表示 | Check(Symmetric) |
| relation.antisymmetric | 反対称律 | 異なる頂点間の相互矢印(1,2),(2,1)が反例。自己ループは違反ではない | Check(Antisymmetric) |
| relation.identity | 対称律と反対称律は両立 | I_A={(1,1),(2,2),(3,3)}で両方を独立に判定する | 2性質がともにtrueとエンジンから判定 |
| relation.not-symmetric | 非対称性との区別 | R={(1,2),(2,1),(2,3)}。3→2欠如で対称でない、1↔2で反対称でもない | 両性質がfalse。該当反例を個別に表示 |
| relation.transitive | 推移律 | R={(1,2),(2,3)}→必要な(1,3)を予測、2本の経路と不足セルを表示 | Check(Transitive)のCounterexample、追加操作後Holds |
| relation.closure | 推移閉包 | 連鎖の例の各WarshallStepを進める。追加なしの段階も「変化なし」と表示 | 全追加対はResult.TransitiveSteps.SelectMany(Added)、最終TransitiveClosureとの差 |
| relation.equivalence | 同値関係の定義 | 指定R={(1,1),(2,2),(3,3),(1,2),(2,1)}で反射・対称・推移を独立検証（反対称はfalse） | Equivalence.IsEquivalence=true |
| relation.classes | 同値類は分割 | 上と同じRで[1]と[3]を予測しグループを表示。非同値の例へ変更すると表示消去 | Equivalence.Classes={{1,2},{3}}。入力は類の順番/要素順を問わない |
| relation.final.properties | 最終：四性質 | 未学習の同難度custom例で四性質を個別選択。判定表示なし | CheckAllから対象4性質の集合完全一致 |
| relation.final.closure | 最終：追加対 | 別の連鎖/循環のRについて不足対を入力（問題の元のRは表示） | TransitiveClosureと元のRとの差と集合一致 |
| relation.final.classes | 最終：同値関係・同値類 | 同値かどうか→同値の場合のみ分割を回答。半順序・ハッセ図の既存教材へリンク | Equivalence.IsEquivalence/Classes、非同値なら類選択不要 |

### 15.3 データ例・復習・採点

シナリオの入力、評価参照の例（guidedLearning内のscenarios/assessmentsの要素）:

```json
{
  "scenario": {
    "adapter": "relation", "size": 3, "preset": "custom",
    "labels": ["1","2","3"],
    "pairs": [[0,0],[1,1],[2,2],[0,1],[1,0]]
  },
  "assessment": {
    "evaluatorId": "relation.partition",
    "scenarioRef": "equiv-pair",
    "kindId": "guided-classes",
    "questionGroupId": "relation.final.classes",
    "inputFormat": "partition",
    "seedPolicy": "distinct-equivalent",
    "visibility": "final",
    "recoveryRefs": {"unknown":"relation.classes.review"},
    "equivalentPoolRef": "relation.partition.3-elements"
  }
}
```

pairs は内部0始まりindex、labels は既存Universeの1始まり表示ラベル（省略可・指定時は一致すること）。シナリオID equiv-pairを登録。partitionは既存Answerの選択/行列を再利用できる場合「各要素の同値類をマーク」するmatrix入力に写像し、分割としての整合性（各要素1所属、欠落・重複なし）とClassesとの一致をPure側で検証。既存properties（6性質）を4性質に無断変更しない。ガイド専用評価器は対象4性質のみ比較し「不足・余分」を提示。既存equivalence（同値閉包完成）と新規transitive-additions（推移閉包との差）は別の問題種別。部分正解は説明のみ、合格は完全一致。

| 誤答の観察 | 復習の例（特定できる場合のみ） |
|---|---|
| 逆順の順序対を選ぶ | 1→2と2→1を並べ、別のセルであることを表示 |
| 自己ループが一部だけで反射律を選ぶ | 不足する自己ループ・必要な全要素を確認 |
| 対称でないことのみで反対称と判断、または対称と反対称は両立しないと主張した選択肢 | identityとnot-symmetricを対比 |
| 2段経路に必要な対が不足/余分 | WarshallStep.Addedの経路と差分を復習。推移律を満たすことと最小の閉包を混同しない |
| 同値でないRで類を選ぶ、または分割が一致しない | FailedPropertiesまたはClassesを提示して別のRで再試行。単なる誤答に心理的な原因を割り当てない |

最終再出題：性質問題は同じ要素数・同程度の対数/性質の組合せ、閉包問題は追加対の個数範囲と経路長を揃える。同値類は3要素（またはレビュー承認済みの同難度範囲）・同値/非同値の判定と分割の回答形式を維持し、ラベル・対集合が前問と同一でない候補を生成する。反例や復習用の結果は最終問題パネルから分離。

### 15.4 テストケースと対象ファイル

既存 PureTests: Tests/Pure/Math/Sets/{BinaryRelationTests,RelationPropertiesTests,RelationClosuresTests,EquivalenceAnalysisTests,PartialOrderAnalysisTests}.cs、Tests/Pure/Learning/{BinaryRelationLessonTests,RelationExerciseTests,RelationExplanationTests}.cs。追加案 GuidedRelationTests.cs（同Learning配下）、Play/GuidedRelationViewTests.cs。既存 Play/{BinaryRelationViewTests,RelationGraphMapperTests}.cs を回帰。

- Pure検証用の0始まり例で、反射・対称・推移true、反対称false、IsEquivalence true、Classes {{0,1},{2}}。試験教材の1始まり版は {{1,2},{3}}。既存presetと保存・復元は従来値を維持。
- identity は対称かつ反対称、not-symmetric例は両方false。非同値関係でClasses空。性質の結果は空関係の場合の空故に真も扱い、反射・非反射等を混同しない。
- 試験教材では連鎖(1,2),(2,3)の追加は(1,3)のみ、循環(1,2),(2,1)は自己ループ(1,1),(2,2)も必要（内部indexは0始まり）。Addedの集合一致、既に推移的なら追加0。行列/対/グラフ/解説は全位置で照合。
- 行列トグルが一回だけ受理、同じフレームの辺とセル更新。WaitFor停止、形式切替、閉包再生のBack/リセット、古い通知拒否、最終時にラベルと元のRが残り答え色・判定・類は見えないこと。半順序/ハッセ/既存演習も動くこと。

## 16. Phase 3-A — バブルソート

### 16.1 既存接続

教材ID info.sort.bubble。Resources/Lab/Algorithms/info.sort.bubble/{content.json,code-basic.c.txt,code-early.c.txt} を維持。
Pure/Algo/Sorting/BubbleSort.cs の BubbleSort.Run(input, variant)、Count、BubbleVariant.Basic/EarlyExit、Pure/Algo/Core/Trace.cs の AlgoEvent, EventKind, ArrayState, Counters, Trace, TracePlayer、Pure/Lab/Quiz/Quiz.cs の AlgorithmQuiz, QuizQuestion, QuizGrade、Runtime/Lab/AlgoLessonPanel.cs と ArrayDevice.cs を再利用。

- Trace.Position=k はkイベント適用後。0は初期、EventAt(k)は適用済み最後、NextEventはk+1。CompareでA/BとResult（符号）、LineId=cmp、TextKey=compare_swap/keepを取得。Swapは交換時だけ、Fixはパスの確定位置、CheckSwapped.Result=0で早期終了、Doneで終了。Pass（開始）とFix（終了）を混同しない。基本形にはCheckSwappedがない。
- CompareとSwapは別イベント、CountsをTrace.CountersAt(k).Comparisons/Swapsから表示する。実験全体は既存CountとTrace.Totalsを利用。入力配列の値の変化、確定位置、変数、Cの行強調は同じイベントから取得。探索・判定をUnityで再計算しない。
- 現TraceのArrayState.Valuesはintのみで元の位置IDを公開しない。追加 Pure/Algo/Sorting/BubbleOriginTrace.cs（案）はTrace.Initialの各indexをoriginIdとして、EventKind.Swap(A,B)だけを適用して各位置のoriginId列を構築、任意positionから読み出す。既存BubbleSortTestsの安定性テストもこの考え方で検証。値や比較条件・ソート自体は再実装しない。UIは同じvalueの 2a/2b 等のラベルをoriginIdから表示し、Reset/Back/Jumpで一致させる。既存TraceやArrayStateを全アルゴリズム向けに大改造しない。
- 追加 BubbleLearningAdapter（AlgoTraceLearningAdapterの薄い拡張）、BubbleOriginTrace、GuidedBubbleAssessment。既存basic/earlyとコードに変更不要。>= の不安定性を説明する場合、既存のverify mode=c/stableの検証済み反例と区別し、もし動的に実行するなら既存純C#または実行器により記録を取得する（新規ソート変種の追加は今回の範囲外）。

### 16.2 学習ステップ

| stepId | 概念 | 学習操作と同期表示 | 評価の正本 |
|---|---|---|---|
| bubble.compare | 隣接比較 | basic [3,1,2] の最初のCompare前に左右の交換有無を予測。比較値・cmp行を強調 | NextEvent.Kind/Result、次のSwap有無 |
| bubble.swap | 交換 | Swapイベントを1つ進め、該当2位置のみ交換。比較数と交換数を別表示 | StateAt(k-1/k)、CountersAt(k) |
| bubble.keep | 交換しない場合 | 隣が昇順または同値ならCompare後にSwapが無いことを観察 | Compare.Result、直後イベント列 |
| bubble.pass | パス終了 | PassからFixまで観察し末尾確定。次パスでは比較範囲が狭まる | EventKind.Fix、ArrayState.FixedFlags |
| bubble.early | 早期終了 | 整列済み[1,2,3,4]でbasic/earlyを同一入力から実行。CheckSwapped=0で終了 | Trace.Totals、CheckSwapped.Result |
| bubble.stable | 安定性 | [2a,1a,2b,1b]など同値にoriginIdを付け、等しい値の順序を予測/確認。比較条件は> | BubbleOriginTraceとTrace.Final、既存stable検証 |
| bubble.cost | 計算量 | 同じnの整列済み/逆順/混合を比較。比較と交換を別々に数える。nを変えて観察 | Count/Trace.Totals。既存variants.complexityの説明（basic最良O(n²)、early最良O(n)） |
| bubble.final.next | 最終：次の操作 | 与えられた途中配列・比較位置・変種から次の交換/配列を入力 | Traceの対象Compare/SwapとStateAt |
| bubble.final.stable | 最終：同値の順序 | ラベル付き配列、昇順条件を示し最終順序を確定入力 | originId列の完全一致 |
| bubble.final.cost | 最終：回数・計算量 | 別入力のbasic/earlyの比較/交換数、最良計算量を問う | Count、変種の検証済み計算量定義（新しい正解定数をUIに書かない） |

n>=2の基本形比較数 n(n-1)/2、earlyの整列済みn-1、交換数は両変種とも転倒数。基本形で交換が0でも比較を続ける、早期形で交換がないパスを検出して終える違いを示す。時間計測は実行環境依存であり理論計算量の判定には使わない。

### 16.3 データ・評価・復習

```json
{
  "scenario": {"adapter":"bubble", "variant":"early", "input":[1,2,3,4]},
  "selector": {"kind":"CheckSwapped","lineId":"stop","textKey":"check_none","occurrence":1},
  "assessment": {
    "evaluatorId":"bubble.counts","scenarioRef":"sorted-early",
    "kindId":"guided-counts","questionGroupId":"bubble.final.cost",
    "inputFormat":"integer-pair","seedPolicy":"distinct-equivalent","visibility":"final",
    "recoveryRefs":{"unknown":"bubble.cost.review"},"equivalentPoolRef":"bubble.counts.sorted"
  }
}
```

scenario ID sorted-early。既存quizのpredict/next（番号から再現）、choose（例: choose-stable/choose-early-wins）を再利用できる範囲は維持。新規 guided-counts（整数2個）、guided-origin-order（originIdの並び）、guided-next-stateは新規Pure採点器。既存のQuizQuestionが選択形式なので、確定数値・順序入力は共通回答DTO/既存Assessmentを使う小さな追加UIで受け付ける。配列は値だけでなく識別情報も一致判定する。整数値が同じでも異なるoriginId順は正解にしない。比較回数と交換回数は完全一致、計算量は同値な表記を正規化/選択肢で検証。既存authored quizの検証を変更しない。

- 左右の値の大小を取り違えた選択、等しい値も交換するという選択、比較と交換の数を明示的に取り違えた選択、整列済みのbasic/earlyを混同する選択にはそれぞれ隣接比較・同値ラベル・カウンター・2変種同時比較の復習。曖昧な数値から原因を断定しない。
- 最終問題の同等再出題は同じ変種、長さ、重複の有無、初期整列条件、対象イベント種類を揃えつつ別の入力を生成（整列済みの入力も異なる値などで指紋を変える）。答えの値・既に適用済みの交換結果を問題中の強調・コード行・ナレーションから漏らさない。コードの行は必要な問題情報のときだけ中立表示。

### 16.4 テスト

Tests/Pure/Algo/BubbleSortTests.cs（TracePlayerTestsも同ファイル）、Tests/Play/BubbleLessonTests.cs と既存コード・Quiz検証を回帰。追加 Tests/Pure/Algo/GuidedBubbleTests.cs、Tests/Play/GuidedBubbleViewTests.cs（案）。

- [1,2,3,4] basic比較6・交換0、early比較3・交換0；[4,3,2,1] 両変種比較6・交換6。CountとTrace結果一致、空/1要素入力はエンジン境界回帰。
- [3,1,2] の最初のCompareで比較+1/交換+0、Swapで交換+1/比較は不変。Fixで両カウンター不変。CheckSwapped=0の直後Done。位置0、最後、Back/Jump/ResetのState/Counters/ナレーション一致。
- [2a,1a,2b,1b]（origin 0,1,2,3）は最終origin [1,3,0,2]で安定。basic/early、重複多・全同値・ランダム入力、各positionの表示タグが交換列に一致。UI表示値に影響されず純C#で採点。
- 変種を切り替えてTrace再生成した時に古い完了通知を拒否。自動Tickの長いdtでも待機中にCompare→Swap→Fixを一括通過しない。形式切替と最終問題の再挑戦後、既存LAB score/logは初回1件のみ。No-Hintで入力配列・タグは表示、完成順・正解カウンターなし。

## 17. Phase 3-B — クーロンの法則

### 17.1 既存接続とスコープ

教材ID physics.electrostatics.coulomb。Resources/Lessons/physics.electrostatics.coulomb.json。
Pure/Lessons/Physics.Electrostatics/{CoulombLesson,CoulombResult,CoulombPrediction,CoulombExercises,CoulombTexts}.cs、Pure/Models.Physics/Electrostatics/Electrostatics.cs、既存CoulombDisplay、Runtime/LessonViews/Physics.Electrostatics/{CoulombView,CoulombStage}.cs、Runtime/ExperimentUI/ExperimentFlowView.cs、LessonSession、ExercisePanel を再利用。

- 真空中の2点電荷、既存モデルの位置（q1左、q2右）、q1/q2=-10～10 nC、距離1～50 cmの整数、SI変換は CoulombResult.Q1/Q2/Distance。0距離はCoulombSetting.IsValidと既存操作/Restoreで拒否し結果を変えない。電荷0ではMagnitude=0、Kind=None、両力ベクトル0。
- 力の向きはCoulombResult.Kind/ForceOn1/ForceOn2、力の大きさはMagnitude。既存Electrostatics.ForceMagnitude/Forceを正とする。符号は向き、大きさは絶対値の積を区別。
- CoulombStage.Show は既存CoulombDisplay.ForceScale.Lengthによる対数スケール、ForceLabelsを維持。「対数表示・長さの比は力の比ではない」を明記。授業中の基準比較は新規PureのGuidedCoulombComparison（案）にBeforeResult/AfterResultを渡し、既存PredictionTask.MeasuredRatioを再利用可能なら利用、そうでなければdoubleの実測比を返す。表示は原則正確な倍率（分数表示は既存MatchRatio、該当なしは明示した精度で数値）を採用。追加の線形バーは範囲内（例0～4倍、上限超過時は切り捨てず数値表示）だけ任意。基準F=0の倍率は未定義と表示、割らない。変更後F=0・基準F>0では倍率0。既存CoulombPrediction.Feasibleはゼロの基準を除外するのでゼロ問題はdirection/valueの別評価。SIと比の演算はPure、UIでFを再計算しない。
- 追加 CoulombLearningAdapter（ExperimentLearningAdapterの薄い拡張）、GuidedCoulombComparison、GuidedCoulombAssessment（既存CoulombExercisesの4kind: ratio, direction, value, reactionを優先）。既存CoulombView.Task/Committed/Applied/Comparisonを活用しCommit/ApplyPrediction/SyncPredictionStateの二重記録を防ぐ。ガイドの固定変更種別指定はCoulombPrediction.TryApplyとPureのPredictionTask生成を利用する新規入口（範囲外なら拒否）。3電荷、媒質の誘電率、電場重ね合わせの変更は保留。SuperpositionLesson/FieldLessonとの重複は作らない。

### 17.2 学習ステップ

| stepId | 概念 | 学習操作・同期表示 | 評価の正本 |
|---|---|---|---|
| coulomb.sign | 電荷の符号 | (3,2,5)→(3,-2,5) nC,cm。予測: 斥力か引力か。符号・向きだけ比較 | Kind / ForceOn1,ForceOn2 |
| coulomb.zero | 電荷0 | 片方を0へ変更、矢印が消えMagnitude=0。無限遠と混同しない | Kind=None, Magnitude |
| coulomb.charge | 片方の電荷量への比例 | (2,-2,10)→(4,-2,10)。倍率予測→数値＋対数矢印、実測比 | PredictionChange.Charge1Double、MeasuredRatio≈2 |
| coulomb.distance | 距離の逆2乗 | (2,-2,10)→(2,-2,20)。距離を2倍、力1/4を検証。距離3倍/半分も範囲内で復習 | DistanceDouble/Triple/Half、実測比 |
| coulomb.reaction | 作用・反作用 | (3,-2,5)など電荷量が異なっても両力が等大・逆向き。矢印と数値を同時表示 | ForceOn1/ForceOn2、Magnitude |
| coulomb.si | SIへの変換 | nC→C、cm→mを変換し式に代入。各値を一行ずつ開示 | CoulombResult.Q1/Q2/Distance、Magnitude |
| coulomb.final.direction | 最終：力の向き/0 | 別の符号・ゼロ例、q1/q2/rの入力値だけ表示 | CoulombResult.Kind、direction |
| coulomb.final.ratio | 最終：倍率 | q量または距離を1種類だけ変更した別の入力、before/afterの設定を表示 | PredictionTask.MeasuredRatio/CorrectRatio またはPure比較 |
| coulomb.final.reaction | 最終：両力の関係 | 異なる電荷量の別例、左右位置と電荷/距離を表示 | reaction / ForceOn1/ForceOn2 |
| coulomb.final.si | 最終：単位/数値 | SIに換算したq1,q2,rと力の大きさを入力（問題文に定数kと単位は明示） | CoulombResult値、CoulombPrediction.WithinTolerance |

### 17.3 データ・評価・復習

```json
{
  "scenario": {"adapter":"coulomb","setting":{"q1":2,"q2":-2,"r":10},"change":"DistanceDouble"},
  "assessment": {
    "evaluatorId":"coulomb.ratio","scenarioRef":"distance-double",
    "kindId":"ratio","questionGroupId":"coulomb.final.ratio","inputFormat":"ratio",
    "seedPolicy":"distinct-equivalent","visibility":"final",
    "recoveryRefs":{"unknown":"coulomb.distance.review"},"equivalentPoolRef":"coulomb.distance.ratio"
  }
}
```

scenario ID distance-double。settingは既存nC/cm整数。PredictionChangeは既存enumに対応。固定入力・有効な変更だけをPureで予測問題として生成。2電荷の向き、作用反作用は既存direction/reaction選択を使用し、数値は既存value評価またはPure評価器。最終確認では単位入力を明示（N、C、m）し、SI変換自体は換算後の値と許容浮動誤差を比較（相対1e-9、ゼロは正確な0）。力の数値は既存の予測数値の有効数字2桁・±5%を採用（actual>0に限る）。actual=0は0の確定入力のみ正解、NaN/Infinity/未入力/負の力の大きさは拒否。比の分数/小数は数学的同値の数値として評価、既存比の選択肢は通常教材で維持（例1/4と0.25は同値）。任意のUI文字列から勝手に推定しない。

| 誤答の根拠が得られた場合 | 復習例 |
|---|---|
| 同符号と異符号の引力・斥力を逆に選ぶ | 電荷の一方の符号のみ反転し、両ベクトルの向きを比較 |
| 距離2倍で1/2を選ぶなど明確な逆1乗選択 | 距離10→20cm、力の比1/4を基準比較。矢印長の比を正解にしない |
| 片方の電荷倍増と両方倍増を混同した選択 | 一方だけ変える比較を再生、必要なら両方変える既存予測で区別 |
| nC/cmを未変換のまま使った明示選択 | SI値を段階表示し、既存CoulombExercisesの誤答理由を利用 |
| 大電荷の受ける力が大きいとした選択 | 異なる電荷量でも等大逆向きの結果を出す |
| 判別不能 | 該当概念の定義・結果・別入力で再計算しヒント。原因ID=null |

同等再出題は同じ学習目標ごと（距離変更と電荷量変更を分ける、符号かゼロかを区別、SIの桁数・作用反作用の形式を揃える）に既存seed生成/Feasible又は制約付き入力集合を使う。入力が前問と同じなら引き直す。最終中CoulombStageOptions.ShowArrows/ShowForceLabels=false、結果/倍率/単位変換済み値/色による正誤・詳細解説を必要に応じ非表示。ただし電荷の符号、値、距離、基準条件、定数は問題から削らない。

### 17.4 テスト

Tests/Pure/Learning/CoulombLessonTests.cs（CoulombPredictionTests/CoulombExerciseTestsを含む）、Tests/Pure/Physics/ElectrostaticsTests.cs と既存Play・EM教材を回帰。追加 Tests/Pure/Learning/GuidedCoulombTests.cs、Tests/Play/GuidedCoulombViewTests.cs（案）。

- 同符号は斥力、異符号は引力、両力の等大逆向き（double、許容誤差を明記）。q1=0又はq2=0、両方0ならMagnitude/両力0、矢印なし。基準F=0で倍率未定義、基準F>0から0は倍率0、分母を0にしない。距離0・負・範囲外・不正Restoreの拒否と旧snapshot保持。
- 片方の|q|を2倍・3倍→力も2倍・3倍、両方2倍→4倍、距離を2倍・3倍→1/4・1/9、半分→4倍、符号反転でMagnitude不変。既存の1～50cm/±10nC境界、失敗した設定を適用しない。
- 3nC,-2nC,5cm→3e-9 C,-2e-9 C,0.05m、約2.16e-5 N（既存定数使用）。既存±5%境界を維持、ゼロ専用採点、不正数値を拒否。入力範囲・既存JSON・別seedの再現性。
- 既存対数矢印の長さを変更しないこと、正確な比と矢印スケール注記、0で矢印消失、形式切替で同じTask/Committed/Applied/Comparisonを保持、古い予測や完了通知は拒否。最終問題ではq1/q2/r/定数が読め、結果・力の矢印・倍率は非表示。Field/Superposition教材の動作維持。

## 18. ファイル単位の実装計画とレビューゲート

この文書だけがPhase 0の変更。以下は予定であり新規型名は仮名。参照している既存ファイルの内容は基準commitで確認し、Phase開始時に改めて差分を確認する。Unityの追加ファイルには既存規則に従い.meta、必要最低限のasmdef参照、dotnetテストプロジェクトへの含有を確認する。

| Phase | 既存変更候補（最小限） | 新規ファイル候補 |
|---|---|---|
| 1 Pure | Pure/LearningCore/LessonDefinition.cs、Pure/LearningCore/Data/LessonDefinitionParser.cs、Pure/Lab/Content/AlgorithmContent.cs（任意ガイド読込のみ） | Pure/LearningCore/Guided/{GuidedLessonDefinition,LearningStepDefinition,GuidedLessonParser,LearningFlowController,LearningRunState,LearningFrame,LearningFlowSignal}.cs；Pure/Save/GuidedProgressRecord.cs（別ファイル保存）；各Pureテスト |
| 1 UI・保存 | Runtime/LearningUI/{LessonPanel,ExercisePanel,ILessonView}.cs（既存ILessonView実装を一斉変更しない）、Runtime/Game/GameBootstrap.Study.cs と既存Progress接続箇所（任意導入・記録ゲート） | Runtime/LearningUI/Guided/{ILearningSourceAdapter,GuidedLessonCoordinator,ILearningPresenter,SimulatorLessonPresenter,BlackboardLessonPresenter,LearningFocusOverlay,LearningAssessmentBridge,LearningProgressBridge}.cs、Fakeアダプター・表示/保存テスト |
| 2 | BinaryRelationLesson/BinaryRelationResult/RelationExercises（必要な入口のみ）、BinaryRelationView/RelationGraphMapper、math.sets.binary-relation.json | RelationLearningAdapter, GuidedRelationScenario, GuidedRelationAssessment、§15テスト |
| 3-A | AlgoLessonPanel/ArrayDevice、info.sort.bubble/content.json（既存variant/code/quiz維持） | BubbleLearningAdapter, BubbleOriginTrace, GuidedBubbleAssessment、§16テスト |
| 3-B | CoulombView/CoulombStage、CoulombPrediction/CoulombExercises（必要な入口のみ）、physics.electrostatics.coulomb.json | CoulombLearningAdapter, GuidedCoulombComparison, GuidedCoulombAssessment、§17テスト |
| 4 | 上記の不具合修正のみ。全教材展開は評価・人の承認後 | 回帰テスト、評価結果（設計書の該当節と既存STATUSを更新） |

Phase 1の着手順と合格条件は§10～11に加え、§14のフレーム整合（遅延・重複通知、再生位置）、全待機条件、No-Hintマスク、誤答・原因不明・同等再出題、同一評価単位の記録ゲートをFake教材でテストする。旧セーブ互換・破損/保存失敗時の安全な復帰・ガイド無し教材の画面回帰を必須。共通基盤のPhase 1で3教材をいきなり移植しない。Phase 2では§15を実装・回帰してからPhase 3-A、3-Bへ。Phase 4ではWindows/WebGL/小画面で学習者が自力で操作・説明・最終問題に回答できるか、誤答後の改善・初回正答率/再挑戦到達、操作迷い、読みやすさを評価する。既存学習データから無理に理解度を推定しない。

### 未決・レビュー確認点

- 既存BinaryRelationResult/説明・GraphMapperの最小接続。1始まりの表示とモデルのラベルが一致することをPhase 2で確認。0始まりの例はPure検証用のみ。
- Phase 1で確定する質問/評価の共通DTO・問題形式、ガイドsidecarと既存複数ファイルの障害時整合性（厳密なトランザクションなし、成否不明tokenの自動再計上禁止）、旧履歴のkind一覧登録。
- 同等問題の難易度の構成条件、最終確認セット・小問の数、説明の長さ、バーの可視範囲は上記を初期設計値とし、実機・教材レビューによって調整。新規の問題種別・図の見せ方は教育レビュー対象。
- GitHub commit/PRおよびテストの実測値は進捗記録で更新する。Phase 4まで自律開発可能だが、mainへのmerge・公開・全教材の一斉改修は行わない。
