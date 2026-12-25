# 微分積分の 9 教材の設計

- 作成：2026-12-26、Claude Code。範囲は [CURRICULUM.md](CURRICULUM.md)（Gemini の作成）。
- 分担：学ぶ内容・公式・問題の案・手計算の例の原稿は Gemini（`docs/content/calc-s9/`）。計算・画面・問題の生成・テスト・文章の仕上げ・出典の確認は Claude Code。
- 部屋：数学棟に、微分室・積分室・多変数室の 3 部屋。
- 形はほかの教材と同じ（理論 → 予測 → 実験 → 比較 → 確認問題、黒板に平らな図）。確認問題は 9 教材で 45 種類。

## 教材と出典（出典は 2026-12-26 に本文を開いて確かめた）

| 教材 | 部屋 | 学ぶこと | 出典 | 簡単にした所 |
|---|---|---|---|---|
| 極限と連続性 | 微分室 | 「近づく」とはどういうことかを、左右からの値、ε と δ の幅、半分ずつにせばめる方法で確かめる。 | [OpenStax Calculus Volume 1：2.4 Continuity](https://openstax.org/books/calculus-volume-1/pages/2-4-continuity)、[OpenStax Calculus Volume 1：2.5 The Precise Definition of a Limit](https://openstax.org/books/calculus-volume-1/pages/2-5-the-precise-definition-of-a-limit) | 関数は、選べるものだけを扱う。ε と δ は、a から左右に同じ幅をとるときの値。二分法は、解を 1 つだけはさむ区間から始める |
| 微分と導関数 | 微分室 | 2 点を結ぶ直線が、1 点での接線に近づいていく様子から微分をとらえ、積・商・合成の公式と、平均値の定理を確かめる。 | [OpenStax Calculus Volume 1：3.1 Defining the Derivative](https://openstax.org/books/calculus-volume-1/pages/3-1-defining-the-derivative)、[OpenStax Calculus Volume 1：3.3 Differentiation Rules](https://openstax.org/books/calculus-volume-1/pages/3-3-differentiation-rules)、[OpenStax Calculus Volume 1：3.6 The Chain Rule](https://openstax.org/books/calculus-volume-1/pages/3-6-the-chain-rule)、[OpenStax Calculus Volume 1：4.4 The Mean Value Theorem](https://openstax.org/books/calculus-volume-1/pages/4-4-the-mean-value-theorem) | 関数は、選べるものだけを扱う。角のある関数は |x| だけ。誤差の様子は、この計算機の数の表し方によるもの |
| 関数の増減・極値と最適化 | 微分室 | 導関数の符号から増減表を作り、閉区間での最大・最小を比べる。箱と囲いの設計、ニュートン法で、微分を問題を解く道具として使う。 | [OpenStax Calculus Volume 1：4.3 Maxima and Minima](https://openstax.org/books/calculus-volume-1/pages/4-3-maxima-and-minima)、[OpenStax Calculus Volume 1：4.5 Derivatives and the Shape of a Graph](https://openstax.org/books/calculus-volume-1/pages/4-5-derivatives-and-the-shape-of-a-graph)、[OpenStax Calculus Volume 1：4.7 Applied Optimization Problems](https://openstax.org/books/calculus-volume-1/pages/4-7-applied-optimization-problems)、[OpenStax Calculus Volume 1：4.9 Newton’s Method](https://openstax.org/books/calculus-volume-1/pages/4-9-newtons-method) | 3 次までの整数の係数だけを扱う。紙の厚みやのりしろは考えない。ニュートン法は 8 回まで |
| テイラー展開と近似 | 微分室 | sin x や e^x を、足し算と掛け算だけの式で近似する。次数と誤差の関係、誤差の上限、うまくいく範囲を確かめる。 | [OpenStax Calculus Volume 2：6.3 Taylor and Maclaurin Series](https://openstax.org/books/calculus-volume-2/pages/6-3-taylor-and-maclaurin-series)、[OpenStax Calculus Volume 2：5.5 Alternating Series](https://openstax.org/books/calculus-volume-2/pages/5-5-alternating-series) | 展開の中心は x = 0 だけ。関数は 5 種類、次数は 10 まで。収束の証明そのものは扱わない |
| 定積分と微積分学の基本定理 | 積分室 | 細い長方形を足して面積に近づけ、その面積を微分すると元の関数に戻ることを確かめる。置換積分と部分積分の、間違えやすい所も比べる。 | [OpenStax Calculus Volume 1：5.1 Approximating Areas](https://openstax.org/books/calculus-volume-1/pages/5-1-approximating-areas)、[OpenStax Calculus Volume 1：5.2 The Definite Integral](https://openstax.org/books/calculus-volume-1/pages/5-2-the-definite-integral)、[OpenStax Calculus Volume 1：5.3 The Fundamental Theorem of Calculus](https://openstax.org/books/calculus-volume-1/pages/5-3-the-fundamental-theorem-of-calculus)、[OpenStax Calculus Volume 1：5.5 Substitution](https://openstax.org/books/calculus-volume-1/pages/5-5-substitution)、[OpenStax Calculus Volume 2：3.1 Integration by Parts](https://openstax.org/books/calculus-volume-2/pages/3-1-integration-by-parts) | 連続な関数だけを扱う。長方形は同じ幅で、100 個まで。置換積分と部分積分は、決まった 4 題だけを図にする |
| 広義積分と数値積分 | 積分室 | どこまでも続く区間や、値が無限に大きくなる点を含む積分が、決まった値になるかを調べる。式で解けない積分を、数値で求める方法の正確さも比べる。 | [OpenStax Calculus Volume 2：3.7 Improper Integrals](https://openstax.org/books/calculus-volume-2/pages/3-7-improper-integrals)、[OpenStax Calculus Volume 2：3.6 Numerical Integration](https://openstax.org/books/calculus-volume-2/pages/3-6-numerical-integration) | 広義積分は 1/x^p だけを扱う。区間は、同じ幅に分ける。誤差は、式で分かる本当の値と比べている |
| 常微分方程式 | 積分室 | 「今の値から、変わる速さが決まる」という式を、傾きの地図でたどる。減衰する振動と、計算機で 1 歩ずつ解く方法まで確かめる。 | [OpenStax Calculus Volume 2：4.2 Direction Fields and Numerical Methods](https://openstax.org/books/calculus-volume-2/pages/4-2-direction-fields-and-numerical-methods)、[OpenStax Calculus Volume 2：4.4 The Logistic Equation](https://openstax.org/books/calculus-volume-2/pages/4-4-the-logistic-equation)、[OpenStax Calculus Volume 2：4.5 First-order Linear Equations](https://openstax.org/books/calculus-volume-2/pages/4-5-first-order-linear-equations)、[OpenStax Calculus Volume 3：7.1 Second-Order Linear Equations](https://openstax.org/books/calculus-volume-3/pages/7-1-second-order-linear-equations)、[OpenStax Calculus Volume 3：7.3 Applications](https://openstax.org/books/calculus-volume-3/pages/7-3-applications) | 落ち着く値と、環境の限界は 10 に固定。係数は、時間がたっても変わらない。振動は、1 だけ引いて、そっと放した場合だけ |
| 多変数関数と偏微分 | 多変数室 | 2 つの変数で高さが決まる曲面を、地図の等高線と並べて見る。最も急な向き、接する平面、山・谷・峠の見分け方を確かめる。 | [OpenStax Calculus Volume 3：4.3 Partial Derivatives](https://openstax.org/books/calculus-volume-3/pages/4-3-partial-derivatives)、[OpenStax Calculus Volume 3：4.4 Tangent Planes and Linear Approximations](https://openstax.org/books/calculus-volume-3/pages/4-4-tangent-planes-and-linear-approximations)、[OpenStax Calculus Volume 3：4.6 Directional Derivatives and the Gradient](https://openstax.org/books/calculus-volume-3/pages/4-6-directional-derivatives-and-the-gradient)、[OpenStax Calculus Volume 3：4.7 Maxima/Minima Problems](https://openstax.org/books/calculus-volume-3/pages/4-7-maxima-minima-problems) | 変数は 2 つだけ。曲面は、選べるものだけを扱う。端のある範囲での最大・最小は扱わない |
| 重積分と変数変換 | 多変数室 | たくさんの柱を足して体積に近づける。積分の順序を入れ替えるときの範囲の直し方と、極座標で r を掛ける理由を、図で確かめる。 | [OpenStax Calculus Volume 3：5.1 Double Integrals over Rectangular Regions](https://openstax.org/books/calculus-volume-3/pages/5-1-double-integrals-over-rectangular-regions)、[OpenStax Calculus Volume 3：5.2 Double Integrals over General Regions](https://openstax.org/books/calculus-volume-3/pages/5-2-double-integrals-over-general-regions)、[OpenStax Calculus Volume 3：5.3 Double Integrals in Polar Coordinates](https://openstax.org/books/calculus-volume-3/pages/5-3-double-integrals-in-polar-coordinates)、[OpenStax Calculus Volume 3：5.7 Change of Variables in Multiple Integrals](https://openstax.org/books/calculus-volume-3/pages/5-7-change-of-variables-in-multiple-integrals) | 範囲は、長方形・三角形・円だけ。変数変換は、極座標だけを図にする。一切れの角度は π/6 に固定 |

## 計算（`ILW.Models.Math` の `Calculus`）

| 部品 | 内容 | 別の方法での確かめ |
|---|---|---|
| `RealFunction`・`Bracket`・`Cubic`・`Newton` | 選べる関数と導関数、二分法、3 次までの増減表、ニュートン法 | 導関数・原始関数を差分と比べる。手計算の例 |
| `Taylor` | 5 種類の関数の展開と、誤差の上限 | 本当の誤差が上限をこえない |
| `Quadrature`・`PowerIntegral`・`Ode` | 数値積分 3 種、1/x^p の広義積分、微分方程式の式の解と 1 歩ずつの解 | 解がもとの式を満たすか。手計算の例 |
| `Surface`・`DoubleIntegral` | 偏微分・接平面・停留点の種類・等高線・重積分 | 差分・数値の積分と比べる。等高線の点の高さがそろい、線が途中で切れない |

## 約束（画面にも書く）

- 「差」は、式で分かる本当の値と比べたもの。幅 h を小さくしすぎると、計算機の数の表し方のせいで、かえって誤差が増えることも見せる。
- 曲面は、鞍型がつぶれて見えないよう、45° からずらした向きで描く。
- 塗りつぶし（長方形・帯・柱）は、曲線の後ろに置く。
