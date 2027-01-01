# 共通ガイド学習 UI 改善計画（Phase B：Claude Code との競合回避仕様）

- 作成日：2027-01-01
- 作業ブランチ：`feature/antigravity-guided-ux`（基準：`integration/guided-learning-pilot` @ `9425db7`）
- 担当：Antigravity（教材改善・UI/UX 開発責任者）
- 連携先：Claude Code（統合管理・バブルソート `GuidedBubble*` 担当）

---

## 1. ファイル担当境界（競合回避ルール）

| 領域 | 担当 | 本ブランチ（Phase B）での変更 |
|---|---|---|
| `Assets/ILW/Runtime/LearningUI/Guided/*` | Antigravity | **変更対象**（共通 Presenter・Coordinator・FocusOverlay・Adapter 基盤・共通入力部品） |
| `Assets/ILW/Tests/Play/GuidedCommonUxTests.cs` | Antigravity | **新規追加**（共通 UI の受け入れテスト） |
| `Assets/ILW/Runtime/Lab/GuidedBubble*` / `Assets/ILW/Pure/Lab/Quiz/*` / `info.sort.bubble/content.json` | Claude Code | **触れない** |
| `Assets/ILW/Runtime/Game/AutoShot*` / `Assets/ILW/Tests/Pure/Learning/GuidedPilotSourceTests.cs` | Claude Code（PR #14） | **触れない** |
| `Assets/ILW/Runtime/LessonViews/Physics.Electrostatics/*` / `physics.electrostatics.coulomb.json` | Antigravity（PR #13） | Phase B では **触れない**（PR #13 と競合させない） |
| `Assets/ILW/Runtime/LessonViews/Math.Sets/*` | Antigravity（Phase C） | Phase B では **触れない**（Phase C ブランチで対応） |

---

## 2. 既存 Adapter（バブルソート・クーロン・集合）への後方互換契約

Claude Code の PR #14（バブルソート）や PR #13（クーロン）がマージ順序にかかわらずコンパイルエラー・テスト失敗を起こさないよう、以下の契約を厳守します。

1. **`ILearningSourceAdapter` に破壊的な必須メソッドを追加しない**
   - 既存テスト内のモック実装（`GuidedLessonPresenterTests.Fake`、`GuidedRestoreTests.VersionedSource` 等）がそのままコンパイルできる。
2. **`GuidedPilotAdapter<TScenario, TState>.DrawQuestion(..., Action<bool> submit)` を維持する**
   - 新設する誤答分類対応版 `protected virtual void DrawQuestion(..., Action<bool, string> submitWithMistake)` は既定実装で従来の 4 引数 `DrawQuestion` を呼び出す。
3. **既存 UI オブジェクト名を一切変更・削除しない**
   - `GuideSimulator`, `GuideBlackboard`, `GuideManual`, `GuideAuto`, `GuideClose`, `GuideGuidedMode`, `GuideFreeMode`, `GuideExerciseMode`, `StepHeading`, `WaitStatus`, `ModelCanvas`, `SynchronizedNarration`, `Narration`, `GuideDetail`, `DetailText`, `OperationPanel`, `AssessmentPanel`, `GuidedError`, `GuideBack`, `GuideNext`, `GuidePauseResume`, `GuideRetry`, `GuideRestore`, `GuideRestart`, `GuideFocus_<id>`, `ApplyOperation`, `AnswerInput`, `SubmitAnswer`, `Hint` をすべて維持する。
4. **アニメーション速度の既定値は `1.0x`**
   - 既存の `Tick(delta)` 駆動テストおよび自動進行ディレイ（`1.5s`）の挙動を既定値では一切変えない。

---

## 3. Phase B 実装項目一覧

1. **進捗ヘッダーの標準化**：全ガイド教材で `ステップ X/N ・ フェーズ名` と進捗バー（`StepProgressTrack` / `StepProgressFill`）を自動表示。
2. **操作ガイドの標準化**：初学者が次の一手を直感的に理解できる `ActionGuideCard`（`いまやること：...`）を標準表示（`WaitStatus` も併存維持）。
3. **折りたたみ式詳細解説の視認性改善**：同期解説エリアをカード化し、シミュレーター（`観察ポイント`）／黒板（`板書メモ`）の役割表示と分かりやすい開閉トグル（`▼ 詳しい解説を見る` / `▲ 解説を閉じる`）を整備。
4. **誤答分類に対応した回答送信機能**：`GuidedPilotAdapter.EmitAnswer(c, correct, mistakeId)` および `DrawQuestion(..., Action<bool, string> submitWithMistake)` を共通提供。
5. **中間確認問題の答え非表示機能**：`LearningRenderContext.ShouldMaskSolution` を追加し、`Final`・`Predict` 待機中だけでなく中間 `Check` の回答待機中も答え要素を共通でマスク。
6. **選択式・図形操作式・複数欄・ステッパー回答 UI の部品化**：`GuidedAnswerWidgets.cs` および `GuidedPilotAdapter` ヘルパー（`FormulaChips`, `MultiSelectChoices`, `ChipChoices`, `Stepper`, `InputWithMistake`, 形式切替時ドラフト保持）を整備。
7. **数式とシミュレーターの同期強調**：`LearningFocusOverlay` に半透明ハイライト面＋視認性の高い 4 辺枠を追加し、`FormulaChips` の各要素を `focus["formula.<key>"]` として統一登録可能にする。
8. **小画面レイアウト改善**：`UiKit.SmallScreen == true` 時のツールバー高さ・余白・文字サイズ・短縮ラベル（`シミュ`/`黒板` 等）を最適化し、モデルと回答欄の縦スペースを確保。
9. **黒板形式とシミュレーター形式の差別化**：黒板形式は深緑チョークボード＋木目調チョーク受けライン＋クリーム文字＋上段板書配置、シミュレーター形式は濃紺ラボフレーム＋シアン境界線＋上段モデル配置で役割を明確化。
10. **アニメーション速度調節機能**：`GuidedLessonCoordinator.SetAnimationSpeed(float)`（`0.5x` ゆっくり／`1x` 標準／`2x` 速い）とヘッダー UI（`GuideSpeedSlow` / `GuideSpeedNormal` / `GuideSpeedFast`、小画面時は `GuideSpeed` 切替ボタン）を追加。
