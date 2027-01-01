# ガイド授業 試験版の使い方と、確かめてほしいこと

対象は 3 教材・34 ステップ。ほかの教材には、まだガイド授業が無い。

## 1. 入手と起動

版は `v1.28.0-beta.2`（タイトル画面に出る）。

- **Windows 版**：[Release のページ](https://github.com/Lumiere2110/Interactive-Learning-World/releases/tag/v1.28.0-beta.2) から `InteractiveLearningWorld-Windows.zip` をダウンロードして展開し、`InteractiveLearningWorld.exe` を開く。成績は v1.27.0 と同じ場所に保存し、前の成績をそのまま使う。
- **ブラウザ版**：https://lumiere2110.github.io/Interactive-Learning-World/beta/ を開く（PC のブラウザ。最初の読み込みに少し時間がかかる）。安定版のブラウザ版とは別に保存する。
- **安定版に戻すとき**：[v1.27.0](https://github.com/Lumiere2110/Interactive-Learning-World/releases/tag/v1.27.0) か https://lumiere2110.github.io/Interactive-Learning-World/ を使う。

自分でビルドするときは、Unity 6000.6.3f1 で `ILW.EditorTools.ProjectSetup.SetupAndBuildWindows`（WebGL は `SetupAndBuildWebGL`）を実行する。手元の WebGL 版は `node tools/serve-webgl.mjs` で開ける。

## 2. 授業の開き方

「はじめる」→ G キー（ゲームパッド）→「マップ」で行き先を押す。部屋の端末で E キーを押し、教材を選ぶ。左上の「ガイド授業（試験）」で始まる。

| 教材 | 行き先 | ステップ |
|---|---|---|
| 集合と二項関係 | キャンパス「集合と関係室」 | 14 |
| クーロンの法則 | 電磁気学研究棟 1 階 | 10 |
| バブルソート | ALGORITHM LAB「ソート研究室」の理論の画面 | 10 |

- 「ガイド授業（試験）」は続きから、「最初から（進捗を更新）」は初めから始まる。
- 途中で閉じてもよい。次に開くと、一時停止の状態で続きから始まる。「再開」を押す。

## 3. 学習効果の確かめ方

進め方と合格の目安は [LEARNING_EFFECTIVENESS_EVALUATION.md](LEARNING_EFFECTIVENESS_EVALUATION.md) にある。1 教材ずつ行う。

1. [学習者用の問題冊子](EVALUATION_LEARNER_WORKBOOK.md) の「学習前テスト」に、何も見ないで答える。答え合わせはしない。
2. 教材を最後まで進める。シミュレーター形式・黒板形式・自由実験を 1 回ずつ使う。
3. 「学習後テスト」と「応用問題」に答える。
4. ここで初めて [採点者用の正解](EVALUATION_GRADER_KEY.md) を開き、採点する。**先に開くと、正しく測れない。**
5. 操作性の表を付ける。迷った所は、ステップ番号と一緒に書く。

## 4. 特に見てほしい点

1. 「次に何をすればよいか」で止まった所は無いか。
2. 間違えたあとの復習は、自分の間違い方に合っていたか。集合の教材は、間違いの種類を問わず同じ復習を出す。
3. 自動進行の速さ。結果の表示は 1x で 1.5 秒、2x で 0.75 秒で次へ進む。短くないか。
4. 最後の問題に正解したあと、解説が無くて困らないか。
5. 実機のスマホで、文字の大きさとスクロールの量は許せるか（パソコン上の小画面でしか確かめていない）。

この結果が出るまで、ほかの教材への移植は始めない。
