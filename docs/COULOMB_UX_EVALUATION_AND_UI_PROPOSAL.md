# クーロンの法則 改善記録・3教材の学習効果評価・共通UI改善案

- 作成日：2027-01-01
- 作業ブランチ：`feature/antigravity-coulomb-learning`（基準：`integration/guided-learning-pilot`）
- 対象：物理教材「クーロンの法則」実装改善、3 試験教材（集合と二項関係・バブルソート・クーロンの法則）の初学者視点評価、共通 UI の独立改善案・受け入れテスト基準

---

## 1. クーロンの法則（`physics.electrostatics.coulomb`）の実装・UI改善内容

### 1.1 改善前の課題（実機スクリーンショットおよびコード精査で確認）
1. **図が小さく情報が不足**：`ChargePlane` 上に 36×36 px の四角形が 2 つ並ぶだけで、NotoSansJP の文字高さ不足により `q1`/`q2` ラベルや矢印先端（`▶`/`◀`）が切れて非表示になっていた。距離 `r` の定規線も無かった。
2. **数式とシミュレーターの対応・逆2乗グラフの欠如**：`F = k |q1 q2| / r²` が固定 1 行テキストのみで、どの項を学んでいるか視覚的に分からず、距離と力の $1/r^2$ 関係を示すグラフや線形の倍率バーも無かった。
3. **中間確認（`reaction`・`si`）での答え露出**：`coulomb.reaction` と `coulomb.si` の `Check` 段階で、力の矢印や `|F| = 21.6 µN` が画面上に残ったまま出題されていた。
4. **初学者に厳しいカンマ区切りテキスト入力**：自由実験（`q1,q2,r`）、作用反作用（`-1,1,1`）、SI 計算（4 値をカンマ区切り）がすべて 1 本のテキスト欄だった。
5. **誤答時の反例分岐・焦点強調が未活用**：`focusIds` が `["model"]` のみ、`recoveryRefs` も `unknown` のみだった。
6. **WebGL フォント欠落**：`GuidedCoulombAdapter.cs` に同梱フォント未収録の `⁻` (`U+207B`)・`⁹` (`U+2079`) が含まれ `FontCoverageTests` が失敗していた。また従来画面 `CoulombView.cs` で `def.Sections.Take(2)` により 3・4 番目の理論節が非表示だった。

### 1.2 実施した改善（すべて既存計算エンジンを正本として再利用）
- **Pure 層（[GuidedCoulombVisuals.cs](../Assets/ILW/Pure/Lessons/Physics.Electrostatics/GuidedCoulombVisuals.cs)）**：
  - `GuidedCoulombStepInfo`：全 10 ステップの進捗番号・見出し・数式の強調対象項（`CoulombFormulaTerm`）を定義。
  - `GuidedCoulombMistake`：符号取り違え（`opposite-sign`）、ゼロ電荷（`zero-nonzero`）、逆1乗誤答（`inverse-linear`）、増減反転（`inverted-ratio`）、変化無視（`ignored-change`）、作用反作用の大きさ誤認（`unequal-magnitude`）、向き誤り（`wrong-direction`）、単位未換算（`unit-not-converted`）、距離の2乗忘れ（`forgot-square`）を数式・物理法則から一意に判定。曖昧な値は `null`（`unknown` 復習）へ安全にフォールバック。
  - `GuidedCoulombPlot`：既存の `Electrostatics.ForceMagnitude` と `ILW.Plots` を使い、逆2乗則 $F(r)$ 曲線と「基準」「現在」マーカーを生成。
  - `GuidedCoulombBreakdown`：`CoulombResult` から SI 単位換算・代入式・作用反作用の比較文を組み立て。
- **Runtime 視覚・UI 層（[CoulombDiagramGraphic.cs](../Assets/ILW/Runtime/LessonViews/Physics.Electrostatics/CoulombDiagramGraphic.cs)、[GuidedCoulombAdapter.cs](../Assets/ILW/Runtime/LessonViews/Physics.Electrostatics/GuidedCoulombAdapter.cs)、[CoulombView.cs](../Assets/ILW/Runtime/LessonViews/Physics.Electrostatics/CoulombView.cs)）**：
  - `MaskableGraphic` による高精細な円形電荷（`|q|` に応じたサイズ・正赤／負青／0 灰＋縁取り）、幾何学的な力の矢印（引力＝シアン緑、斥力＝アンバー、色＋矢印向き＋ラベル併用）、距離定規（`|← r →|`）を実装。
  - ステップ進捗バー（`ステップ X/10`）＋「いまやること」行動ガイドバッジを追加。
  - 数式バー `F ＝ k × |q1 · q2| ÷ r²` を各項チップに分解し、`LearningFocusOverlay` の `focusIds`（`q1`, `q2`, `distance`, `arrows`, `formula.charges`, `formula.distance`, `ratio.compare`, `graph.inverse-square`, `reaction.panel`, `si.breakdown`）と連動強調。
  - 逆2乗則の `PlotView`、線形倍率バー、作用反作用比較カード、SI 換算 3 段階カードを段階に応じて表示（予測前・確認問題回答中・最終確認では答えとなる要素を厳格に非表示）。
  - 自由実験を `±5 / ±1` ステッパー＋5 種のクイック例ボタンに変更（リアルタイムに図・グラフ・倍率バーを更新、範囲外は安全に拒否）。
  - 回答 UI を初学者向けに刷新（向き＝3 択、倍率＝1 クリック 9 択＋直接入力、作用反作用＝左右向き＋大きさの 3 段ボタン選択、SI 計算＝4 欄個別入力＋形式切替時の下書き保持）。
  - `FontCoverageTests` の欠落文字（`⁻`, `⁹`）を解消し、`CoulombView.cs` の `.Take(2)` 制限も撤廃。
- **教材データ（[physics.electrostatics.coulomb.json](../Assets/ILW/Resources/Lessons/physics.electrostatics.coulomb.json)）**：
  - 短文の同期解説＋展開式 `detailKey`（6 導入ステップ）に整理し、画面の文章過多を抑制。
  - 9 種の誤答原因別反例復習（`coulomb.mistake.*`）と意味的 `focusIds` を接続。

---

## 2. 初学者視点での 3 試験教材の学習効果・操作性評価

| 観点 | 集合と二項関係（`GuidedRelationAdapter`） | バブルソート（`GuidedBubbleAdapter`） | クーロンの法則（`GuidedCoulombAdapter` 改善後） |
|---|---|---|---|
| **説明なしで操作できるか** | 自由実験の行列クリックは直感的。一方、確認問題の複数性質選択（番号を空白区切り入力）・推移閉包（`;` と `,` 区切り）・同値類分割（`;` 区切り）は書式記憶が必要で初学者にはハードルが高い。 | 隣接比較の 2 択と自由実験の 1 歩進む／戻るは分かりやすい。一方、交換後の配列・比較交換数・元 ID 順がすべてカンマ区切りテキスト入力で、入力ミスの余地が大きい。 | 向き・倍率・作用反作用はボタン選択、自由実験は `±5 / ±1` ステッパーとプリセットで説明なしでも操作可能。SI 計算のみ数値入力だが 4 欄分離＋単位明示により迷いにくい。 |
| **理論・数式・モデル・操作のつながり** | 順序対・行列・有向グラフが同時更新され、反例（赤/黄ハイライト）との対応が明確。ただしグラフの自己ループ `↻` (`U+21BB`) が同梱フォントに無く WebGL で欠落する。 | 配列要素と `#元ID`・比較/交換カウンタ・C の該当行が同期しており流れが追いやすい。ただし `focusIds` の個別セル連動は未活用。 | 円形電荷・距離定規・矢印・数式チップ・逆2乗グラフ・倍率バー・SI 手順が同一フレームで同期し、各項の意味と現象の変化が一目で結びつく。 |
| **黒板形式 vs シミュレーター形式** | 現在は共通 Presenter の背景色と解説位置の入替のみで、黒板特有の「段階的な板書構成」はまだ薄い。 | 同上（モデル表示は同一で背景色と解説位置のみ変化）。 | シミュレーター形式では実験図とグラフを中心に、黒板形式ではチョーク配色＋SI 計算手順カードの自動展開により「実験観察」と「板書による式の整理」の役割差が明確。 |
| **誤答時の立ち直りやすさ** | 反例対のハイライトが有効だが、入力形式エラーと誤答の切り分けは引き続き重要。 | 具体的な誤答原因別の反例復習（同値交換の誤認、basic/early 混同など）へ拡張すると学習効果がさらに高まる。 | 9 種の典型誤答（逆1乗・単位未換算・作用反作用の大きさ誤認など）を自動分類し、反例シナリオと焦点枠付きで復習できる。 |

---

## 3. 他教材にも適用できる共通 UI 改善案（Codex と競合しない独立提案）

共通ファイル（`GuidedLessonPresenter.cs`、`GuidedPilotAdapter.cs`、`UiKit.cs`）は他担当（Codex）との競合を避けるため本ブランチでは変更していません。統合後に独立 PR として以下を適用することを提案します。

1. **共通 `GuidedLessonPresenter` へのステップ進捗バー・行動ガイドの標準化**
   - 今回クーロン側で実装した「`ステップ X/N`＋`いまやること` バッジ」を共通ヘッダーへ昇格させ、全ガイド教材で一貫した現在地表示を提供する。
2. **`GuidedPilotAdapter` の `DrawQuestion` へ `mistakeId` 付き送信コールバックを追加**
   - 現在の `Action<bool> submit` に加え `Action<bool, string> submitWithMistake`（またはオーバーロード）を標準提供すると、集合・バブルソートを含む全教材で誤答原因別復習を簡潔に実装できる。
3. **共通の「複数選択ボタン」「数値ステッパー」「区切り不要の複数欄入力」ヘルパーを `GuidedPilotAdapter` へ追加**
   - 集合（性質チェックボックス・行列クリック回答）やバブルソート（比較・交換 2 欄入力、元 ID 並べ替えボタン）からカンマ／セミコロン区切りテキスト入力を無くし、初学者の書式エラーを根本解消する。
4. **中間 `Check` フェーズでの答え非表示ルールを共通フラグ化**
   - 現在は `HideAnswerAids` が `Final` 専用のため、中間 `Check` で答えが露出しないよう各 Adapter が個別判定する必要がある。共通 `LearningRenderContext.ShouldMaskSolution` のようなプロパティを設けると漏れを防げる。
5. **他教材の既存不具合（本検証で検出した要対応事項）**
   - `Assets/ILW/Runtime/LessonViews/Math.Sets/GuidedRelationAdapter.cs`：`U+21BB ↻` が `NotoSansJP-Regular.otf` に無く `FontCoverageTests` が失敗する（幾何学描画または収録済み記号へ置換が必要）。
   - `Assets/ILW/Tests/Pure/Learning/GuidedRelationTests.cs:220`：`new BinaryRelationResult(...)`（`internal` コンストラクタ）が Unity 6 の asmdef 分離下で `CS1729` コンパイルエラーになる。

---

## 4. 他教材にも適用可能な受け入れテスト基準

| テスト項目 | 合格条件 | クーロンでの自動テスト実装先 |
|---|---|---|
| **AT-01 全ステップ完走（実 UI 操作）** | 信号注入ではなく画面上のボタン・入力欄操作のみで全導入ステップを完走できる | `GuidedCoulombAcceptanceTests` |
| **AT-02 焦点強調と数式連動** | 各ステップの `focusIds` がすべて欠落エラーなく解決され、`GuideFocus_*` が表示される | `GuidedCoulombAcceptanceTests` |
| **AT-03 答え非表示（予測・確認・最終）** | 予測前・確認回答中・最終確認で、答えとなる矢印・数値・換算済み値・ヒントが一切描画されない | `GuidedCoulombAcceptanceTests` + `GuidedPilotIntegrationTests` |
| **AT-04 誤答分類と反例復習** | 典型誤答（逆1乗・単位未換算・大きさ誤認等）で対応する `recoveryRef` へ遷移し、復習後に再挑戦できる | `GuidedCoulombVisualAndMistakeTests` + `GuidedCoulombAcceptanceTests` |
| **AT-05 形式切替とドラフト保持** | シミュレーター⇔黒板切替で問題 ID・未確定入力（選択／テキスト）が失われず、黒板固有の板書補助が表示される | `GuidedCoulombAcceptanceTests` |
| **AT-06 自由実験と安全復元** | ステッパー操作で図・グラフがリアルタイム更新され、範囲外入力は拒否され、復元ボタンで元の授業位置へ安全に戻れる | `GuidedCoulombAcceptanceTests` |
| **AT-07 計算の正本一致** | グラフ上の点・倍率・SI 値が既存 `Pure` 物理エンジン（`Electrostatics`・`CoulombResult`）と一致する | `GuidedCoulombVisualAndMistakeTests` |
| **AT-08 フォント収録と小画面対応** | `FontCoverageTests` で未収録文字 0 件、かつ `UiKit.SmallScreen = true`（844×390）でもエラーなく全操作できる | `FontCoverageTests` + `GuidedCoulombAcceptanceTests` |
