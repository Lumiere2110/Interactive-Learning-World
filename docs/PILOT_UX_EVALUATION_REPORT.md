# 試験教材 3 本の学習体験評価・UI 改善・検証レポート（Phase A〜D）

- 作成日：2027-01-01
- 対象リポジトリ：`https://github.com/Lumiere2110/Interactive-Learning-World`
- 基準統合ブランチ：`integration/guided-learning-pilot`（`c1b617f`）
- 関連文書：
  - 学習効果の評価手順書（Phase C）：[LEARNING_EFFECTIVENESS_EVALUATION.md](LEARNING_EFFECTIVENESS_EVALUATION.md)
  - 全 75 教材展開設計書（Phase D）：[ALL_75_LESSONS_UX_BLUEPRINT.md](ALL_75_LESSONS_UX_BLUEPRINT.md)
  - 共通 UI 変更計画：[GUIDED_COMMON_UI_PLAN.md](GUIDED_COMMON_UI_PLAN.md)

---

## 1. Phase A：PR #15・#16 の統合支援（競合解消と Claude Code 改善の維持）

- **PR #15（`feature/antigravity-guided-ux`）**：最新の `integration/guided-learning-pilot`（`c1b617f`）を履歴を壊さずマージし、Claude Code が導入した共通基盤改善（`628d214`・`795d956`：`ILearningFocusSource`・演出中 `RestoreFocus`・`ScrollRect` の段階遷移先頭戻し・履歴表示中の書きかけ保持・保存失敗時の 2 回閉じ・中断教材再開）を **100% 維持** したうえで、Phase B の共通 UI 改善（進捗ヘッダー・操作ガイド・`0.5x/1x/2x` 速度調節・黒板差別化・`ShouldMaskSolution`・共通回答部品）と両立させました（コミット `ae55a9e`、GitHub 上 `MERGEABLE` / `CLEAN`）。
- **PR #16（`feature/antigravity-relation-learning`）**：更新後の PR #15 を競合 0 件で取り込み（コミット `9aa2fb7`）、クーロン・バブルソート・集合と二項関係の 3 教材すべてで操作性と全自動テストを維持していることを確認しました。

---

## 2. Phase B：3 教材の実操作による 8 観点評価と追加修正

| 評価観点 | 集合と二項関係 | バブルソート | クーロンの法則 |
|---|---|---|---|
| **1. 長文を読まず理解できるか** | 順序対カラーチップ・行列・有向グラフの 3 表現同期と論理式チップで、1 行解説のみで要点が伝わる。 | 棒グラフすれ違い・条件文・C コード行・比較の地図が同期し視覚主導で理解できる。 | 円形電荷・距離定規・幾何学矢印・逆 2 乗グラフ・倍率バーで直感的に現象をつかめる。 |
| **2. 現在の処理内容と理由が分かるか** | 四性質の反例赤破線・2 ホップ経路バナー・Warshall 中継点ハロー・同値類島ハローで理由を可視化。 | `a[0] > a[1] : 3 > 1 は真 → 入れ替える` と実行行ハイライトが同期。 | 符号→向き、電荷積→比例、距離→$1/r^2$ の対応が数式チップ焦点枠で明確。 |
| **3. 次に何を操作すべきか分かるか** | 共通ヘッダー `ステップ X/14` と `いまやること` ガイドで迷わない。 | 共通ヘッダー `ステップ X/10` と `いまやること` ガイド＋「入れ替える／そのまま」ボタンで明確。 | 共通ヘッダー `ステップ X/10` と `いまやること` ガイドに統一（重複ヘッダーを本 PR で除去）。 |
| **4. 数式・モデル・計算過程が対応しているか** | 論理式チップと行列セル・グラフ辺・順序対チップが同一色で連動。 | 配列棒・添字 `i/j`・C コード行・比較交換カウンタが完全同期。 | `F = k|q1 q2|/r²` の各項チップ・図・逆 2 乗グラフ・SI 3 段階カードが連動。 |
| **5. 自分で考える機会が十分にあるか** | 予測・4 性質選択・推移閉包候補対クリック・同値類分割・自由実験の 5 形態で能動判断あり。 | 予測・毎比較の自力判断・安定性・計算量比較・自由実験あり。 | 予測・向き・倍率・作用反作用・SI 計算・自由実験の 6 形態あり。 |
| **6. 誤答時に誤解を解消できるか** | 復習フェーズで反例図解を表示。本 PR で `relation.not-symmetric` に対称律と反対称律の反例を並記し混同を解消。 | 6 種の原因別復習へ分岐。 | 9 種の誤答分類で対応する反例実験・焦点枠付き復習へ分岐。 |
| **7. 未知の問題を自力で解ける構成か** | 等価プールから未出題の関係を出題。実ユーザーによる転移力は未実測（Phase C で測定予定）。 | 等価プールから別配列・別変種を出題。実ユーザー評価は未実測。 | 等価プールから別電荷・別距離を出題。実ユーザー評価は未実測。 |
| **8. 最終確認で前提を残し答え・ヒントを隠しているか** | `SetLabels`・元行列・元グラフのみ表示し、`ResultSummary`・`MissingEdge`・`Hint`・焦点枠を完全非表示。 | 入力配列・注目位置のみ残し、コード行・カウンタ・確定色・`Hint` を完全非表示。 | 設定値・円形電荷・距離定規のみ残し、矢印・`|F|`・倍率・SI 換算値・`Hint` を完全非表示。 |

### 本ブランチ（Phase B）で実施した追加修正
1. **クーロンの法則の `F1`/`F2` ラベルと焦点枠の微小接触を解消（`GuidedCoulombAdapter.cs`）**：実ブラウザ検証および統合画像（`coulomb_pc.png`）で確認された `F1`/`F2` テキストと `GuideFocus_q1`/`q2` オレンジ枠の重なりを、焦点枠外幅から 12px 外側へ左右寄せ配置することで完全解消（PC・小画面ともに確認）。
2. **クーロンの法則の重複ステップ帯を整理（`GuidedCoulombAdapter.cs`）**：PR #15 の共通進捗ヘッダー・操作ガイド導入に伴い重複していた内部の `ステップ X/10`＋行動ガイド表示をスリムな `テーマ：...` 帯に統一し、グラフと回答欄の縦余白を拡大。
3. **`relation.not-symmetric` の誤解解消強化（`GuidedRelationAdapter.cs`）**：「対称でない ⇒ 反対称」という典型誤解を確実に解くため、反対称律の反例に加えて対称律の反例理由も併記。

---

## 3. 改善前後の画面比較（GitHub 保存済み画像）

### 3.1 クーロンの法則
| 改善前（初期ガイド版） | 改善後（シミュレーター・逆 2 乗グラフ・焦点同期） | 改善後（黒板授業・SI 手順展開） |
|---|---|---|
| ![クーロン改善前](screenshots/ux_comparison/coulomb_before_distance.png) | ![クーロン改善後シミュレーター](screenshots/ux_comparison/coulomb_after_distance_sim.png) | ![クーロン改善後黒板](screenshots/ux_comparison/coulomb_after_distance_board.png) |

| 改善後（最終確認ノーヒント） | 改善後（小画面 844×390） |
|---|---|
| ![クーロン最終確認](screenshots/ux_comparison/coulomb_after_final_no_hint.png) | ![クーロン小画面](screenshots/ux_comparison/coulomb_after_mobile.png) |

### 3.2 集合と二項関係
| 改善前（統合版 `relation_pc.png`：頂点が式枠に重畳） | 改善後（対称律反例・3 表現赤同期＋破線） | 改善後（推移律 2 ホップ経路） |
|---|---|---|
| ![集合改善前](screenshots/ux_comparison/relation_before_integration.png) | ![集合改善後対称](screenshots/ux_comparison/relation_after_symmetric.png) | ![集合改善後推移](screenshots/ux_comparison/relation_after_twohop.png) |

| 改善後（同値類島・シミュレーター） | 改善後（同値類島・黒板授業） | 改善後（最終確認ノーヒント・クリック選択） |
|---|---|---|
| ![同値類シミュレーター](screenshots/ux_comparison/relation_after_equivalence_sim.png) | ![同値類黒板](screenshots/ux_comparison/relation_after_equivalence_board.png) | ![集合最終確認](screenshots/ux_comparison/relation_after_final_no_hint.png) |

### 3.3 バブルソート × 共通黒板フレーム（実ブラウザ WebGL 検証）
![バブルソート黒板WebGL](screenshots/ux_comparison/bubble_after_webgl_blackboard.png)

---

## 4. 実測検証結果（一時変更なし）

| 検証種別 | 対象ブランチ / 構成 | 結果 |
|---|---|---|
| **asmdef 境界検査**（`node tools/qa/asmdef-check.mjs`） | PR #15 / PR #16 / 本ブランチ | **37 アセンブリ：問題なし** |
| **Pure + FontCoverage + Architecture**（`dotnet test`） | PR #15 (`ae55a9e`) / PR #16 (`9aa2fb7`) / 本ブランチ | **229 / 229 合格**（未収録フォント文字 0 件） |
| **Unity PlayMode（全基盤＋3 教材＋400 回乱数操作）** | PR #15 (`ae55a9e`) | **66 / 66 合格**（`GuidedFoundationTests` 含む） |
| **Unity PlayMode（全基盤＋3 教材＋集合 14 ステップ）** | PR #16 (`9aa2fb7`) | **68 / 68 合格**（`GuidedFoundationTests` 含む） |
| **Unity PlayMode（Phase B 修正後＋比較撮影）** | `feature/antigravity-pilot-ux-and-eval` | **23 / 23 合格**（本 PR 修正後の再確認・比較画像 16 枚確認済み） |
| **実 WebGL ビルド＋実ブラウザ検証** | 3 教材＋共通 UI 結合版（`http://127.0.0.1:8765/`） | ビルド成功・全 3 教材の起動/黒板切替/速度切替/操作確認・コンソールエラー 0 件・文字欠落 0 件・`1280×720`/`900×500`/`844×390` 表示確認 |

### 未検証項目（正直な明記）
- **人間（初学者・利用者）による実際の学習効果・理解度ゲイン測定**：未実施（[LEARNING_EFFECTIVENESS_EVALUATION.md](LEARNING_EFFECTIVENESS_EVALUATION.md) の手順に従い今後実施）。
- **実機スマートフォン端末（iOS / Android）でのタッチ操作**：未実施（PC 上での `UiKit.SmallScreen = true` 844×390 およびブラウザビューポート縮小検証まで実施）。
- **残り 72 教材の実装**：未着手（ルールどおり設計のみ完了）。
