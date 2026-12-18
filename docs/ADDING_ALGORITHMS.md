# ALGORITHM LAB にアルゴリズムの教材を足す

設計：docs/ALGORITHM_LAB_DESIGN.md。最初の例はバブルソート（`info.sort.bubble`）。

1. **エンジン**（`Assets/ILW/Pure/Algo/<分野>`）：`IArrayAlgorithm` を実装し、`Pure/Lab/Quiz/Narration.cs` の `AlgorithmCatalog.All` に足す（選択ソート `SelectionSort.cs` が短い例）。入力 → 記録（`Trace`）の関数を書く。処理には説明の文の鍵（TextKey）と値（TextArgs）も付ける。処理（`AlgoEvent`）には、表示する C のコードの行の印（LineId）と、その行を実行する時点の変数の値（Vars）を付ける。状態を変える処理は `ArrayState.Apply` で表す
2. **エンジンのテスト**（`Assets/ILW/Tests/Pure/Algo`）：結果を別の方法で確かめる（標準の並べ替え・公式・数え上げなど）。各状態が「最初の状態に処理を順に当てたもの」と一致すること、回数の定義どおりに数えていること
3. **C のコード**（教材データの変種の `entry` に関数名を書く。条件を調べるたびに記録したいときは `/*@名前:変数?*/`）（`Resources/Lab/Algorithms/<id>/code-<変種>.c.txt`）：行の終わりに印 `/*@名前:変数,変数*/`（その文の前で記録）か `/*@名前:変数>*/`（「{」の直後で記録）。`CVerifyTests` と同じ形のテストで、gcc の実行結果とエンジンの処理の列が完全に一致することを確かめる
4. **教材データ**（`Resources/Lab/Algorithms/<id>/content.json`）：理論のすべての項目、変種ごとの計算量、処理の説明の文（{名前} は渡す値だけ）、変数の役割、コードの全行の説明、問題（選択肢ごとに理由と確かめ方 verify）。`status` は検証が終わるまで `draft`
5. **研究室データ**（`Resources/Lab/Rooms/<研究室>.json`）：題材の `status` を `verified`、`algorithm` に ID を書くと、研究室の端末に出る
6. **確認**：純C#・EditMode・PlayMode のテスト、自動撮影（`-ilw-autoshot`）で 5 段階の画面を見る
