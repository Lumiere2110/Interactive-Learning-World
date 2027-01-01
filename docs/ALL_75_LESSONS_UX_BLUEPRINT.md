# 全 75 教材へのガイド学習展開設計書（Phase D：分類・視覚表現・アニメーション・操作設計）

- 作成日：2027-01-01
- 対象：リポジトリ内の全 75 教材（`Assets/ILW/Resources/Lessons/*.json` 47 教材 ＋ `Assets/ILW/Resources/Lab/**/content.json` 28 教材 ＝ **計 75 教材**）
- ステータス：**設計・展開準備のみ（現段階では残り 72 教材への実装は一切開始しません）**
- 参照：`docs/LESSON_MIGRATION_PLAN.md`（難易度・優先度一覧）、`docs/GUIDED_COMMON_UI_PLAN.md`（共通 UI 基盤）

---

## 1. 全 75 教材の 8 分類サマリー

視覚構造・アニメーションの性質・回答操作の共通性から、全 75 教材を以下の **8 アーキタイプ（合計 75 教材・漏れ重複なし）** に分類します。同じアーキタイプの教材を連続して移植することで、共通図形部品・操作部品・受け入れテストを最大限に再利用できます。

| 分類 | アーキタイプ名 | 教材数 | 試験済み代表教材 | 主な再利用部品 |
|---|---|---:|---|---|
| **A** | 配列・探索・ソート・線形データ構造型 | 14 | `info.sort.bubble` | `GuidedBubbleBoard` 系棒グラフ＋コード行同期＋比較地図 |
| **B** | 離散構造・グラフ・木・オートマトン型 | 13 | `math.sets.binary-relation` | `RelationDiagramGraphic` 系高精細グラフ＋行列/状態表同期 |
| **C** | 分岐・再帰・探索木・動的計画法型 | 5 | （未着手） | コールツリー／DP 表＋実行行同期＋ステップ巻き戻し |
| **D** | 物理場・ベクトル・波・空間モデル型 | 10 | `physics.electrostatics.coulomb` | `CoulombDiagramGraphic` 系ベクトル図＋`PlotView`＋数式チップ |
| **E** | 電気回路・半導体・過渡/周波数応答型 | 9 | （未着手） | 回路図電流/電位オーバーレイ＋波形/ボード線図 `PlotView` |
| **F** | 連続数学・関数グラフ・微積分・数値解析型 | 9 | （未着手） | 対話 `PlotView`（接線・面積・収束反復）＋数式チップ同期 |
| **G** | 論理・確率・組合せ・数論・符号型 | 6 | （未着手） | 真理値表・樹形図・合同時計・符号木＋クリック選択 UI |
| **H** | ネットワーク・情報セキュリティフロー型 | 9 | （未着手） | パケット/鍵/攻撃経路シーケンス図＋防御ルール選択 UI |
| **合計** | | **75** | **3 教材完了** | **残り 72 教材（展開待機）** |

---

## 2. 各分類の詳細設計（図・アニメーション・操作・誤答復習・最終マスク）

### 分類 A：配列・探索・ソート・線形データ構造型（14 教材）
- **対象教材（14）**：
  - ソート（5）：`info.sort.bubble`（済）、`info.sort.insertion`、`info.sort.selection`、`info.sort.merge`、`info.sort.quick`
  - 探索（3）：`info.search.linear`、`info.search.binary`、`info.search.kmp`
  - 線形データ構造・基本ループ（6）：`info.ds.array`、`info.ds.stack`、`info.ds.queue`、`info.ds.list`、`info.ds.hash`、`info.basics.loop`
- **適した図**：値の高さを棒グラフまたはスロット列で表し、添字ポインタ（`i`, `j`, `low/mid/high`, `top/head/tail`）・探索範囲バー・C コード実行行・比較/操作回数カウンタを 1 画面で同期表示。
- **アニメーション**：要素のすれ違い移動（交換・シフト・分割/併合）、範囲の半減（二分探索）、ハッシュ衝突のチェイン/オープンアドレス遷移を `0.5x/1x/2x` で再生。
- **操作・回答 UI**：次の 1 手判断ボタン（交換する/しない、左半分/右半分、push/pop 結果）、順序チップ並べ替え、回数 1 クリック選択（スマホ文字入力を回避）。
- **誤答・反例復習**：境界 1 つずれ（off-by-one）、同値交換（安定性破壊）、比較回数と交換回数の混同を `Submit(c, ok, mistakeId)` で原因別復習へ分岐。
- **最終確認マスク**：初期配列・対象キー・注目添字のみ残し、コード実行行・比較結果・確定色・カウンタを隠す。

### 分類 B：離散構造・グラフ・木・オートマトン型（13 教材）
- **対象教材（13）**：
  - 離散・形式言語（3）：`math.sets.binary-relation`（済）、`math.graph.basics`、`math.language.automata`
  - グラフ探索・最短路・MST（6）：`info.graph.bfs`、`info.graph.dfs`、`info.graph.dijkstra`、`info.graph.astar`、`info.graph.mst`、`info.graph.shortest-path`
  - 木・ヒープ（4）：`info.tree.binary`、`info.tree.bst`、`info.tree.heap`、`info.tree.traverse`
- **適した図**：`RelationDiagramGraphic` 系の高精細有向/無向グラフ＋補助表（隣接行列／距離・優先度付きキュー表／遷移表／走査順列）を左右並列で同一カラー同期。
- **アニメーション**：頂点の発見→確定（BFS キュー・DFS スタック・Dijkstra の距離緩和 `d[v] > d[u]+w`・A* の `f=g+h`）、ヒープの sift-up/sift-down、オートマトンの入力 1 文字ごとの状態遷移。
- **操作・回答 UI**：頂点／辺／候補対の直接クリック選択、`MultiSelectChoices` による性質・訪問順選択、自由実験ステッパー（頂点数・プリセット切替）。
- **誤答・反例復習**：BFS と DFS の訪問順混同、負辺/未確定緩和ミス、閉路を選んでしまう MST 誤答、推移律 2 ホップ見落としを該当辺の赤破線＋反例経路で可視化。
- **最終確認マスク**：元のグラフ構造・辺重み・開始頂点のみ表示し、距離表の答え・最短経路ハイライト・受理判定・走査結果列を隠す。

### 分類 C：分岐・再帰・探索木・動的計画法型（5 教材）
- **対象教材（5）**：`info.basics.branch`、`info.basics.recursion`、`info.opt.dp`、`info.opt.greedy`、`info.opt.queens`
- **適した図**：実行コード＋コールツリー（再帰の展開と戻り値）／DP テーブル（遷移元セルから矢印）／盤面（N-Queens の利き筋）を並列同期。
- **アニメーション**：関数の呼び出し（下降）と返却（上昇）、DP マス `(i,j)` が参照する 2〜3 個の既計算セルからの矢印ハイライト、バックトラックの配置→衝突赤表示→巻き戻し。
- **操作・回答 UI**：次に埋める DP マスの値選択チップ、貪欲法で選ぶ次のアイテムクリック、条件分岐の真偽 2 択、再帰の基底条件選択。
- **誤答・反例復習**：貪欲法が最適にならない反例、DP の漸化式参照元取り違え、再帰の基底忘れをコールツリー／表の矢印ハイライトで反証。
- **最終確認マスク**：入力条件・空の遷移先マス・コード構造のみ残し、計算済みテーブル値・最適解パス・戻り値メモを隠す。

### 分類 D：物理場・ベクトル・波・空間モデル型（10 教材）
- **対象教材（10）**：
  - 静電気（6）：`physics.electrostatics.coulomb`（済）、`physics.electrostatics.superposition`、`physics.electrostatics.field`、`physics.electrostatics.potential`、`physics.electrostatics.gauss`、`physics.electrostatics.capacitor`
  - 磁気・電磁波（4）：`physics.magnetism.field`、`physics.magnetism.force`、`physics.magnetism.induction`、`physics.emwave.maxwell`
- **適した図**：`CoulombDiagramGraphic` 系 2D ベクトル図（電荷・電流・磁場・力・電場線・等電位線）＋`GuidedAnswerWidgets.FormulaChipBar`（数式各項と図の連動強調）＋`PlotView`（距離・時間依存曲線）＋黒板形式の SI 換算手順カード。
- **アニメーション**：電荷・距離・磁束の変化に応じたベクトル合成（平行四辺形則）、ファラデー誘導の磁束変化→誘導電流の向き（レンツの法則）、電磁波の $E$・$B$ 直交振動の位相進行。
- **操作・回答 UI**：向き 3〜4 択（引力/斥力、紙面表/裏、時計/反時計）、倍率 9 択グリッド、SI 単位の分離 4 欄入力、自由実験 `StepperRow`＋プリセット。
- **誤答・反例復習**：逆 1 乗と逆 2 乗の混同、ベクトル合成をスカラー和にする誤り、レンツの法則の向き逆転、単位未換算を物理法則ベースの反例実験で復習。
- **最終確認マスク**：配置図と条件数値のみ残し、合成ベクトル・電場/磁場強度・SI 換算済み値・向きバッジ・グラフ上の答え点をすべて隠す。

### 分類 E：電気回路・半導体・過渡/周波数応答型（9 教材）
- **対象教材（9）**：
  - 直流・過渡（3）：`eng.circuit.dc`、`eng.circuit.theorems`、`eng.circuit.transient`
  - 交流（2）：`eng.ac.impedance`、`eng.ac.response`
  - 半導体・デジタル（4）：`eng.semiconductor.diode`、`eng.semiconductor.transistor`、`eng.semiconductor.opamp`、`eng.digital.logic`
- **適した図**：回路トポロジー図（各枝の電流矢印・節点電位カラー・素子状態 ON/OFF）＋`PlotView`（RC/RL 過渡応答 $v(t)$、ゲイン/位相ボード線図、I-V 特性曲線、フェーザ図）＋数式チップ（オーム・キルヒホッフ・テブナン・伝達関数）。
- **アニメーション**：スイッチ切替直後 $t=0^+$ から定常 $t\to\infty$ までの充電/放電波形と電流減衰の同期、入力周波数掃引に連動する出力振幅・位相差、論理ゲート入力切替の信号伝播。
- **操作・回答 UI**：スイッチ/入力ビットのトグルボタン、直列/並列・増幅率の選択グリッド、素子値 `StepperRow`、節点電位・出力電圧のラベル付き分離入力。
- **誤答・反例復習**：直列と並列の合成抵抗取り違え、ダイオード逆バイアス導通誤認、時定数 $\tau=RC$ の大小逆転、位相進み/遅れの混同を波形比較で反証。
- **最終確認マスク**：回路図と素子定数・入力条件のみ表示し、電流矢印・節点電位・動作点・出力波形・真理値出力を隠す。

### 分類 F：連続数学・関数グラフ・微積分・数値解析型（9 教材）
- **対象教材（9）**：
  - 1 変数微積（6）：`math.calculus.limits`、`math.calculus.derivative`、`math.calculus.extrema`、`math.calculus.integral`、`math.calculus.taylor`、`math.calculus.numerical`
  - 多変数・微分方程式（3）：`math.calculus.partial`、`math.calculus.double`、`math.calculus.ode`
- **適した図**：高解像度 `PlotView`（関数曲線・割線→接線・リーマン和の長方形分割・テイラー多項式近似重ね描き・方向場と解曲線・等高線と勾配ベクトル）＋数式チップ（$\Delta x \to 0$, $f'(x)=0$, 誤差評価）。
- **アニメーション**：$h \to 0$ で割線が接線に収束する動き、分割数 $n$ 増加で面積が定積分に近づく動き、ニュートン法/オイラー法の反復点移動、テイラー次数増加による近似一致域の拡大。
- **操作・回答 UI**：パラメータ（$x_0$, $h$, 分割数 $n$, 次数 $k$, 刻み幅 $\Delta t$）の `StepperRow`、符号/増減/凹凸/収束性の選択ボタン、極値・近似値の数値入力。
- **誤答・反例復習**：$f'(x)=0$ だが極値でない例（$x^3$）、収束しないニュートン法初期値、刻み幅過大によるオイラー法発散をグラフ上で直接観察させる。
- **最終確認マスク**：関数式と指定点・区間のみ残し、接線・面積塗り・極値マーク・近似曲線・数値解軌跡を隠す。

### 分類 G：論理・確率・組合せ・数論・符号型（6 教材）
- **対象教材（6）**：`math.logic.propositional`、`math.logic.quantifiers-functions`、`math.counting.basics`、`math.probability.bayes`、`math.number.modular`、`math.information.codes`
- **適した図**：
  - 論理：真理値表（該当行ハイライト）＋ベン図／写像の矢印図（単射・全射・全単射）
  - 確率・組合せ：樹形図・面積分割図（ベイズの事前→尤度→事後比）
  - 数論・符号：合同円環（$\bmod m$ 時計）・ハフマン木／ハミング符号パリティ検査行列
- **アニメーション**：条件付き確率で対象外の枝が薄くなり正規化される過程、合同時計上の乗算ジャンプ、ハフマン木の最小頻度 2 節点統合ステップ。
- **操作・回答 UI**：真理値 T/F クリック切替、`MultiSelectChoices`（単射/全射/恒真式）、剰余/確率比の選択チップ、符号語ビットトグル。
- **誤答・反例復習**：逆・裏・対偶の混同、基準率の無視（ベイズの罠）、順列と組合せの重複カウント、$\gcd(a,m)\neq 1$ で逆元が存在しない反例を視覚表示。
- **最終確認マスク**：命題式・事前確率表・法 $m$・頻度表のみ表示し、真理値答え列・事後確率比・生成符号木を隠す。

### 分類 H：ネットワーク・情報セキュリティフロー型（9 教材）
- **対象教材（9）**：`info.network.basics`、`info.security.access`、`info.security.firewall`、`info.security.incident`、`info.security.memory`、`info.security.publickey`、`info.security.risk`、`info.security.symmetric`、`info.security.web`
- **適した図**：送信者→経路/防御層→受信者のシーケンス／階層図（パケットヘッダ、ACL/ファイアウォール規則表、メモリスタック配置、暗号化/署名鍵アイコン、リスクマトリクス）。
- **アニメーション**：パケットのカプセル化・ルーティング通過/遮断（規則番号順に上から照合し最初のヒットで許可/拒否）、公開鍵/秘密鍵での暗号化と署名の鍵一致、SQLi/XSS/バッファオーバーフローの悪意ある入力が防御あり/なしでどこへ届くかの比較。
- **操作・回答 UI**：ファイアウォール/アクセス規則の許可・拒否判定ボタン、鍵の選択（送信者公開鍵／秘密鍵／受信者公開鍵／秘密鍵の 4 択）、対策チェックの `MultiSelectChoices`、インシデント初動手順の選択。
- **誤答・反例復習**：暗号化とデジタル署名で使う鍵の取り違え、ファイアウォール規則の評価順序ミス、認証と認可の混同をアニメーション反例で示す。
- **最終確認マスク**：通信要件・規則表・攻撃シナリオのみ残し、通過/遮断結果・選択鍵の正否・脆弱性箇所ハイライトを隠す。

---

## 3. 全 75 教材 ID 厳密照合表（漏れ・重複 0 件確認）

| 分類 | 本数 | 正確な教材 ID 一覧 |
|---|---:|---|
| **A（配列・探索・ソート・線形）** | 14 | `info.basics.loop`, `info.ds.array`, `info.ds.hash`, `info.ds.list`, `info.ds.queue`, `info.ds.stack`, `info.search.binary`, `info.search.kmp`, `info.search.linear`, `info.sort.bubble` *(済)*, `info.sort.insertion`, `info.sort.merge`, `info.sort.quick`, `info.sort.selection` |
| **B（離散・グラフ・木・オートマトン）** | 13 | `info.graph.astar`, `info.graph.bfs`, `info.graph.dfs`, `info.graph.dijkstra`, `info.graph.mst`, `info.graph.shortest-path`, `info.tree.binary`, `info.tree.bst`, `info.tree.heap`, `info.tree.traverse`, `math.graph.basics`, `math.language.automata`, `math.sets.binary-relation` *(済)* |
| **C（分岐・再帰・DP・探索木）** | 5 | `info.basics.branch`, `info.basics.recursion`, `info.opt.dp`, `info.opt.greedy`, `info.opt.queens` |
| **D（物理場・ベクトル・波）** | 10 | `physics.electrostatics.capacitor`, `physics.electrostatics.coulomb` *(済)*, `physics.electrostatics.field`, `physics.electrostatics.gauss`, `physics.electrostatics.potential`, `physics.electrostatics.superposition`, `physics.emwave.maxwell`, `physics.magnetism.field`, `physics.magnetism.force`, `physics.magnetism.induction` |
| **E（回路・半導体・応答波形）** | 9 | `eng.ac.impedance`, `eng.ac.response`, `eng.circuit.dc`, `eng.circuit.theorems`, `eng.circuit.transient`, `eng.digital.logic`, `eng.semiconductor.diode`, `eng.semiconductor.opamp`, `eng.semiconductor.transistor` |
| **F（連続数学・微積・数値解析）** | 9 | `math.calculus.derivative`, `math.calculus.double`, `math.calculus.extrema`, `math.calculus.integral`, `math.calculus.limits`, `math.calculus.numerical`, `math.calculus.ode`, `math.calculus.partial`, `math.calculus.taylor` |
| **G（論理・確率・組合せ・数論・符号）** | 6 | `math.counting.basics`, `math.information.codes`, `math.logic.propositional`, `math.logic.quantifiers-functions`, `math.number.modular`, `math.probability.bayes` |
| **H（ネットワーク・セキュリティ）** | 9 | `info.network.basics`, `info.security.access`, `info.security.firewall`, `info.security.incident`, `info.security.memory`, `info.security.publickey`, `info.security.risk`, `info.security.symmetric`, `info.security.web` |
| **合計** | **75** | **14 + 13 + 5 + 10 + 9 + 9 + 6 + 9 = 75 教材（全量一致・重複 0）** |

---

## 4. 展開手順（学習効果評価後のロードマップ）

1. **ゲート条件**：`docs/LEARNING_EFFECTIVENESS_EVALUATION.md` による利用者評価を完了し、重要度 S の課題が 0 件であること。
2. **第 1 波（共通図の横展開・難易度小×優先 A から 5 教材）**：
   - `info.sort.insertion` / `info.sort.selection` / `info.search.binary`（分類 A：`GuidedBubbleBoard` 基盤の横展開）
   - `physics.electrostatics.superposition`（分類 D：`CoulombDiagramGraphic`＋`FormulaChipBar` の横展開）
   - `math.logic.propositional`（分類 G：真理値表＋`MultiSelectChoices` の最初の基準教材）
3. **第 2 波以降**：1 PR = 1 教材の原則で、同一アーキタイプごとに連続展開し、各 PR で `GuidedFoundationTests`（400 回乱数操作含む）＋受け入れテスト＋`FontCoverageTests`＋`asmdef-check.mjs` を必須通過条件とする。
