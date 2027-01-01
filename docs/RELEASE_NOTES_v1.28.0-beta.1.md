**3 つの教材に「ガイド授業」を付けた、試験公開版（ベータ版）です。**

> **学習効果の検証は終わっていません。** この授業で本当に理解が深まるかは、これから確かめます。安定版は [v1.27.0](https://github.com/Lumiere2110/Interactive-Learning-World/releases/tag/v1.27.0) です。

## 新しくなったこと

- **ガイド授業（3 教材・34 ステップ）**：予測 → 操作・実験 → 結果 → 確認問題の順に、1 段階ずつ進みます。
  - 集合と二項関係（14 ステップ）
  - バブルソート（10 ステップ）
  - クーロンの法則（10 ステップ）
- 手動と自動の進行、速さ 0.5x・1x・2x、シミュレーター形式と黒板形式、自由実験、演習を選べます。
- 間違えると復習をはさみ、もう一度挑戦できます。途中で閉じても、次は続きから始まります。

## 直したこと

- 読めなかった進捗や学習の記録を、次の保存で上書きしないようにしました（元のファイルの控えを残します）。
- 1 つ選ぶ問題で、何も選ばずに答え合わせをしても、間違いとして記録しないようにしました。
- 1 行で書いた分数の式に、まとまりを示すかっこを付けました。

## 遊び方

- **Windows**：下の `InteractiveLearningWorld-Windows.zip` を展開し、`InteractiveLearningWorld.exe` を開きます。v1.27.0 の進捗をそのまま使えます。試す前に残しておきたいときは、`%USERPROFILE%\AppData\LocalLow\DefaultCompany\Interactive Learning World` の `.json` ファイルを写してください。
- **ブラウザ**：https://lumiere2110.github.io/Interactive-Learning-World/beta/ 。安定版（https://lumiere2110.github.io/Interactive-Learning-World/ ）とは別の場所に保存するので、安定版の進捗は引き継がず、変わりもしません。
- 教材までの行き方と、学習効果の確かめ方：[TRIAL_GUIDE.md](https://github.com/Lumiere2110/Interactive-Learning-World/blob/main/docs/TRIAL_GUIDE.md)

## 分かっている問題

- 実物のスマホ、Firefox、Safari では確かめていません。スマホの大きさの画面では、予測や確認問題の選択肢を見るのにスクロールが要ります。縦長の画面では、ガイド授業の外（ロビーや通常の教材の画面）で文字が重なることがあります。
- 集合の授業の復習は、間違い方を問わず同じです。行列と図は小さめです。
- 最後の確認問題に正解したあと、その問題の解説は出ません。
- ほかの 72 教材には、まだガイド授業がありません。
