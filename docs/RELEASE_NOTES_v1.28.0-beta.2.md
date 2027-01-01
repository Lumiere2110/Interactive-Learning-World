**順序集合の部分集合と、図で見る「モデル解説」を加えた、試験公開版（ベータ版）です。** v1.28.0-beta.1 のガイド授業もそのまま使えます。

> **学習効果の検証は終わっていません。** 安定版は [v1.27.0](https://github.com/Lumiere2110/Interactive-Learning-World/releases/tag/v1.27.0) です。

## 新しくなったこと

- **部分集合の上限・下限など**（集合と二項関係 → ハッセ図）：好きな元を選んで部分集合を作り、最大元・最小元・極大元・極小元・上界・下界・上限・下限を見られます。無いときは、その理由を表示します。ハッセ図と関係行列は、同じ意味の色でそろえています。
- **モデル解説**（集合と二項関係 →「モデル解説を見る」）：字幕と図の動きで、関係の図・推移律の反例・推移閉包・ハッセ図を順に説明します。一時停止、前後移動、場面の移動、繰り返し、速さ 0.5〜2 倍を選べます。見るだけでは、成績にも学習の記録にも入りません。
- **版の表示**：ページの題名・読み込み画面・タイトル画面・設定画面に、同じ版を表示します。

## 遊び方

- **Windows**：下の `InteractiveLearningWorld-Windows.zip` を展開し、`InteractiveLearningWorld.exe` を開きます。これまでの進捗をそのまま使えます。試す前に残しておきたいときは、`%USERPROFILE%\AppData\LocalLow\DefaultCompany\Interactive Learning World` の `.json` ファイルを写してください。
- **ブラウザ**：https://lumiere2110.github.io/Interactive-Learning-World/beta/ 。安定版（https://lumiere2110.github.io/Interactive-Learning-World/ ）とは別の場所に保存します。
- 教材までの行き方：[TRIAL_GUIDE.md](https://github.com/Lumiere2110/Interactive-Learning-World/blob/main/docs/TRIAL_GUIDE.md)

## 分かっている問題

- 実物のスマホ、Firefox、Safari では確かめていません。縦長の画面では、ロビーや通常の教材の画面で文字が重なることがあります。
- モデル解説があるのは「集合と二項関係」だけです。音声はありません。速さを変えても、線が伸びるなどの短い動きの速さは変わりません。
- 選んだ部分集合と、解説の途中の位置は保存しません。
- ガイド授業があるのは 3 教材だけです。v1.28.0-beta.1 の「分かっている問題」も残っています。
