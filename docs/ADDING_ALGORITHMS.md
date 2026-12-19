# ALGORITHM LAB にアルゴリズムの教材を足す

設計：docs/ALGORITHM_LAB_DESIGN.md。最初の例はバブルソート（`info.sort.bubble`）。

1. **エンジン**（`Assets/ILW/Pure/Algo/<分野>`）：`IArrayAlgorithm` を実装し、`Pure/Lab/Quiz/Narration.cs` の `AlgorithmCatalog.All` に足す（選択ソート `SelectionSort.cs` が短い例）。入力 → 記録（`Trace`）の関数を書く。処理には説明の文の鍵（TextKey）と値（TextArgs）も付ける。処理（`AlgoEvent`）には、表示する C のコードの行の印（LineId）と、その行を実行する時点の変数の値（Vars）を付ける。状態を変える処理は `ArrayState.Apply` で表す
2. **エンジンのテスト**（`Assets/ILW/Tests/Pure/Algo`）：結果を別の方法で確かめる（標準の並べ替え・公式・数え上げなど）。各状態が「最初の状態に処理を順に当てたもの」と一致すること、回数の定義どおりに数えていること
3. **C のコード**（教材データの変種の `entry` に関数名を書く。条件を調べるたびに記録したいときは `/*@名前:変数?*/`）（`Resources/Lab/Algorithms/<id>/code-<変種>.c.txt`）：行の終わりに印 `/*@名前:変数,変数*/`（その文の前で記録）か `/*@名前:変数>*/`（「{」の直後で記録）。`CVerifyTests` と同じ形のテストで、gcc の実行結果とエンジンの処理の列が完全に一致することを確かめる
4. **教材データ**（`Resources/Lab/Algorithms/<id>/content.json`）：理論のすべての項目、変種ごとの計算量、処理の説明の文（{名前} は渡す値だけ）、変数の役割、コードの全行の説明、問題（選択肢ごとに理由と確かめ方 verify）。`status` は検証が終わるまで `draft`
5. **研究室データ**（`Resources/Lab/Rooms/<研究室>.json`）：題材の `status` を `verified`、`algorithm` に ID を書くと、研究室の端末に出る
**データ構造（操作を並べる形）**：入力が操作の並び（push 3、pop など）のときは `IStructureAlgorithm` を実装する（`Pure/Algo/Structures/DataStructures.cs`）。操作は「種類 × 10000 ＋ 引数1 × 100 ＋ 引数2」の数で表し、どの操作も Pass（文の鍵 op）で始めて Return（文の鍵 ret）で終える。マスを空にするのは Erase、ノードをつなぐのは Link。C の検証には、テスト用の main（`harness-<変種>.c.txt`：操作を読んで関数を呼び、各操作の「ret 値」と最後の「end | 中身」を出す。変数名は ilw_ で始める）を変種の `harness` に書く。中身の出し方（`Dump`）はこの main と同じ形にする。理論の例は `opExamples`（操作の文字の並び）、問題の確かめ方は `ops`・`returns`・`dump`。ノードで作る書き方は `UsesLinks` と `Chains`（行の名前と先頭のポインタ）で連結装置に出る

**木（ITreeAlgorithm）**：`IStructureAlgorithm` に、根のポインタ（`RootPointer`。配列で作るヒープは null）・要素の数（`SizePointer`。ヒープの n）・下に出す並び（`ShownLists`）を足した形（`Pure/Algo/Core/Structures.cs`）。実装すると木の装置に出る。子は Link の名前 "left"・"right" でつなぐ。再帰の関数は、入るときに Call（名前が関数、A が引数のノード、NULL は −1）、戻るときに Leave（Result が戻り値）を記録する（呼び出しの積み重ねに出る）。キューなどの並びは Push・Shift・Clear（名前が並びの名前）。中身の出し方は `TreeShape.Dump`（行きがけ順、NULL は「.」）を使い、テスト用の main も同じ形で出す。C の記録の印の変数には `t->value` のように `->` を書ける

**グラフ（IGraphAlgorithm）**：`Pure/Algo/Graphs/GraphBase.cs` を継ぐ（init・add_edge と調べる操作。操作の引数は 3 つまで：種類 × 1000000 ＋ 種類内 × 10000 ＋ a × 100 ＋ b、3 つ目は `StructureOps.Third`）。書き方の ID を「持ち方.方法」（matrix.rec など）にすると、教材画面で 2 列のボタンになる（名前は「持ち方・方法」）。`View` で装置への読み方（頂点の値・印・木の辺・並び・行）を返すと、グラフの装置（`GraphDevice`）に出る。配列のマスに書くのは Assign（A が位置、Result が値）、まとめて埋めるのは Fill、スタックの一番上を取り出すのは Pop、並びの塊を入れ替えるのは SwapItems。C の検証は 3 つの引数を読む main（`Gcc.RunProgram` の threeArgs）。問題の確かめ方の dump を「…」で始めると、中身の出し方の後ろだけを比べる。問題の出し方は `Pure/Lab/Quiz/GraphQuiz.cs`（正解はエンジン、誤りの選択肢はほかのエンジンや、よくある誤解の計算）

**再帰（IRecursionAlgorithm）・文字列の探索（IStringSearchAlgorithm）**：`Pure/Algo/Applied/` に置く（アセンブリ `ILW.Algo.Applied`）。記録は `OpRecorder` の Call（関数と引数）・Leave（返す値）で呼び出しを残すと、`CallTree.Build` が呼び出しの木を作り、呼び出しの木の装置（`CallTreeDevice`）に出る。書き方ごとに呼ぶ操作が違ってよい（`RunCode`・`MaxArg`・`Function`）。文字列の教材は `StringSpec`（T と P ⇔ 操作の並び）と `View`（`StringView`：ずれ・j・fail・見つかった位置）を返すと、文字列の装置（`StringDevice`）に出る。比べる処理（Compare）の A・B は T の位置と P の位置（fail を作る間は P の位置 j と k）。問題の出し方は `Pure/Lab/Quiz/AppliedQuiz.cs`。テストは `Tests/Pure/Algo/StageSixTests.cs`（別に書いた模型は `AppliedModels`）

**表で見せる教材（IGridAlgorithm：最適化研究室）**：`Pure/Algo/Applied/Optimization.cs`。書き方ごとに使う操作の種類（`OpCodes`）が違ってよく、最後の操作（`RunCode`）が答えを求める。`View(状態, 今の処理, 書き方)` が `GridView`（マスの文字と役割 `GridRole`・行と列の名前・下の行）を作ると、表の装置（`GridDevice`）に出る。状態は**今の処理の後**（`Trace.StateAt(k)` と `EventAt(k)`）なので、書いた値はもう状態にある。操作実験は値の欄（`Params`・`ParamsOf`・`OpsOf`。名前 count の欄より後ろの品物の欄は出さない）。C の行の印の名前は英小文字だけ（数字は印として読まれない）。問題の出し方は `Pure/Lab/Quiz/OptimizationQuiz.cs`、テストは `Tests/Pure/Algo/OptimizationTests.cs`（総当たりの模型は `OptimizationModels`）

**地図で見せる教材（IMapAlgorithm：A*探索）**：`IGridAlgorithm` に地図の行き来（`MapOf`・`OpsOfMap`、地図は `MapSpec`）と調べたマスの数（`Examined`）を足した形。書き方（A* と h = 0）が同じ操作を使うので、例や予測の問題で書き方を変えない（予測の問題の書き方は問題の文の書き方の名前から決める）。操作実験は値の欄ではなく、地図のマスのボタン（`Map_x_y`）と置くもの（`MapMode_wall`・`MapMode_start`・`MapMode_goal`）。テストは `Tests/Pure/Algo/AStarTests.cs`（別に書いた模型は `AStarModels`）

6. **確認**：純C#・EditMode・PlayMode のテスト、自動撮影（`-ilw-autoshot`）で 5 段階の画面を見る
