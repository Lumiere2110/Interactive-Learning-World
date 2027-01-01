# 統合版 Windows・WebGL 実機検証レポートおよび重要度別課題一覧

- 検証日：2027-01-01
- 検証対象構成：`integration/guided-learning-pilot`（`c1b617f`）＋ PR #15（`ae55a9e`）＋ PR #16（`9aa2fb7`）＋ PR #17（`c1b675e` 統合ツリー）
- 検証環境：
  - **Windows 実ビルド**：Unity 6000.6.3f1 `Win64`（`ProjectSetup.SetupAndBuildWindows`）、PC 1280×720（37 画面）およびスマホ想定 `-ilw-touch` 844×390（37 画面）、計 74 画面をエラー 0・警告 0 で実機撮影・目視確認。
  - **WebGL 実ビルド**：Unity 6000.6.3f1 `WebGL`（`ProjectSetup.SetupAndBuildWebGL`）、ローカル配信（`http://127.0.0.1:8766/`）上の実ブラウザにて PC 1280×720 および 844×390 で全 3 教材を起動・操作確認（コンソールエラー・例外 0 件、文字欠落 0 件）。

---

## 1. 3 教材の実機確認結果（Windows ＋ WebGL）

| 検証項目 | クーロンの法則 | 集合と二項関係 | バブルソート |
|---|---|---|---|
| **画面表示・日本語フォント** | 合格（Windows PC/Phone・WebGL ともに文字切れ・豆腐なし） | 合格（Windows PC/Phone・WebGL ともに文字切れ・豆腐なし） | 合格（Windows PC/Phone・WebGL ともに文字切れ・豆腐なし） |
| **操作誘導・進捗ヘッダー** | 合格（重複ヘッダー解消済み、`ステップ X/10`＋`いまやること`＋`テーマ：`帯） | 合格（`ステップ X/14`＋`いまやること`＋`速度 0.5x/1x/2x`） | 合格（`ステップ X/10`＋`いまやること`＋判断ボタン） |
| **数式・コード・モデルの同期** | 合格（`F1`/`F2` が焦点枠に接触しないことを Windows/WebGL 両方で確認、黒板 SI カード展開確認） | 合格（順序対チップ・行列 `R 1 2 3`・円形有向グラフの 3 表現同期を Step 2 で確認） | 合格（棒すれ違いアニメ・C コード 8〜11 行強調・比較の地図・カウンタ同期を確認） |
| **最終確認の答え露出・操作不能** | 合格（答え矢印・数値・ヒント・焦点枠の露出なし、全 10 ステップ完走確認） | 合格（`ResultSummary`・`MissingEdge`・ヒントの露出なし、全 14 ステップ完走確認） | 合格（`g17_final_next` / `g19_final_stable` / `g21_final_cost` でコード行・カウンタ・ヒント露出なし） |
| **中断教材の再開導線** | 合格（`r_coulomb_offer` → `r_coulomb_resumed` 確認） | 合格（`r_relation_offer` → `r_relation_resumed` 確認） | 合格（`r_bubble_offer` → `r_bubble_resumed` 確認） |

### 実機検証スクリーンショット（GitHub 保存済み）
| Windows PC（1280×720） | Windows Phone（844×390 `-ilw-touch`） | 実ブラウザ WebGL（1280×720） |
|---|---|---|
| ![Win PC クーロン](screenshots/qa_integrated/win_pc_coulomb_2.png) | ![Win Phone クーロン](screenshots/qa_integrated/win_phone_coulomb_2.png) | ![WebGL 集合 Step2](screenshots/qa_integrated/webgl_relation_step2.png) |
| ![Win PC バブル](screenshots/qa_integrated/win_pc_bubble_swap.png) | ![Win Phone バブル最終](screenshots/qa_integrated/win_phone_bubble_final.png) | ![Win PC 中断再開](screenshots/qa_integrated/win_phone_coulomb_resume.png) |

---

## 2. 発見した問題の重要度別整理と連携対応

| ID | 重要度 | 対象・環境 | 発見した問題 | 対応状況・Claude Code との連携方針 |
|---|---|---|---|---|
| **QA-INT-01** | **S** | 全 3 教材（Windows / WebGL） | 重大な答え露出・操作不能・ランタイム例外・文字欠落 | **0 件**（全件合格） |
| **QA-INT-02** | **A** | `844×390` 横長小画面（WebGL バブルソート `ステップ 2/10 ・ 操作・実験`／Windows Phone クーロン `ステップ 1/10`） | `GuidedContent` のスクロール領域上部をモデルと解説が占めるため、小画面（高さ 390px）では下の実行ボタン（`入れ替える` 等）や予測選択肢が初期表示の下端外（スクロール下）に入り、初学者が「ボタンが無い」と誤認しやすい。 | **共通 UI 側を本 PR で修正済み**：`ILearningPresenter.cs` の `SmallScreen` 行動ガイドに「下へスクロール」の明示案内を追加し、`ModelContent` 既定高さ（230→195px）およびクーロン `ChargeStageCard` 高さ（162→142px）を圧縮。<br>**Claude Code 連携依頼**：`GuidedBubbleAdapter.cs` 側で `UiKit.SmallScreen` 時のボード高さ（現在 `Model` 固定高）を少し詰めるか、操作ボタンを上部近傍へ寄せると `844×390` でもスクロールなしで `入れ替える` が見えるようになる。 |
| **QA-INT-03** | **B** | クーロンの法則 `ステップ 1/10 ・ 予測する`（予測提出直後・`次へ` 押下前） | 予測提出直後に `ShouldMaskSolution` が `false` に戻るため、`次へ` で実験に入る前に一瞬だけ変更前（`+3 nC` 斥力）の矢印が表示され、問いかけ文（`-3 nC` 反転）との見た目の連続性がやや紛らわしい（答え漏れではない）。 | **本 PR で修正済み**：`GuidedCoulombAdapter.cs` で `LearningPhase.Predict` 中は提出後もマスクを維持し、バッジを「予測を記録しました →『次へ』で実験へ」と表示するよう改善。 |
| **QA-INT-04** | **B** | WebGL 集合と二項関係 `ステップ 1/14 ・ 理解度確認` | `回答を確定` ボタンの文字がボタン下端に近い。 | **本 PR で修正済み**：`GuidedPilotAdapter.cs` の `SubmitRow` 高さを `46/38px` に広げ、`VerticalWrapMode.Overflow` を設定して上下中央視認性を改善。 |
| **QA-INT-05** | **B** | 極端な縦長 `447×841`（WebGL 初期起動時、`unity-mobile` 適用下） | 既存の 3D ロビー下部ヒント・キャンパスミニマップ部屋名・非ガイド版集合パネルで重なりが発生（ガイド授業画面自体は重なりなし）。 | **Claude Code 連携メモ**：ガイド授業外（ロビー／通常教材パネル）の縦長対応として既存バックログへ記録。 |
| **QA-INT-06** | **C** | 実機スマホ端末・学習効果実測 | 実機 iOS/Android タッチ操作および複数名の利用者による学習効果測定は未実施。 | 改訂版の [LEARNING_EFFECTIVENESS_EVALUATION.md](LEARNING_EFFECTIVENESS_EVALUATION.md)（学習者用／採点者用分離済み）を用いて次段階で実施。 |
