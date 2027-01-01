# Interactive Learning World

数学・物理・情報・工学の教材を、3D の大学のキャンパスを歩き回りながら **操作・観察して学ぶ** Unity 製の学習シミュレーターです。

- エンジン：Unity 6（6000.6.3f1）
- 方針：教材提供型（教材の内容・計算・解説は開発者が設計し、プレイヤーはパラメータを操作して学ぶ）
- 教材：物理「クーロンの法則」「電場と試験電荷」「電場の重ね合わせと電気力線」（電磁気学研究棟 1 階）、数学「集合と二項関係」「命題論理と真理値表」「述語論理と写像」「剰余算と合同式」「場合の数と数え上げ」「離散確率とベイズの定理」「グラフ理論の基礎」「情報量と符号理論」「オートマトンと形式言語」「極限と連続性」「微分と導関数」「関数の増減・極値と最適化」「テイラー展開と近似」「定積分と微積分学の基本定理」「広義積分と数値積分」「常微分方程式」「多変数関数と偏微分」「重積分と変数変換」、情報「ネットワークの基礎」「情報セキュリティの3要素とリスク管理」「認証とアクセス制御」「共通鍵暗号とハッシュ関数」「公開鍵暗号とデジタル署名」「ネットワーク防御と通信の保護」「Web アプリケーションの防御原理」「ソフトウェアとメモリの安全設計」「インシデント対応とログ分析」「最短経路（ダイクストラ法）」（ALGORITHM LAB のグラフ理論研究室へ移した。情報棟の端末は LAB へ案内する）、工学「直流回路（オームの法則とキルヒホッフの法則）」「回路網解析の定理」「過渡現象」「交流回路とインピーダンス」「周波数応答とフィルタ」「半導体とダイオード」「トランジスタと基本増幅回路」「オペアンプ回路」「論理回路」

## 状態

設計書の S1〜S8 が完了しました（研究施設・教材画面・3D 表示・解説・練習問題・保存・演出）。教材を足す手順は [docs/ADDING_LESSONS.md](docs/ADDING_LESSONS.md)。設計書は [docs/DESIGN.md](docs/DESIGN.md) を参照してください。2つ目の教材「最短経路（ダイクストラ法）」の設計は [docs/LESSON2_DESIGN.md](docs/LESSON2_DESIGN.md)。3つ目の教材「直流回路」の設計は [docs/LESSON3_DESIGN.md](docs/LESSON3_DESIGN.md)。

![研究施設](docs/screenshots/02_running.png)
![教材画面](docs/screenshots/06_counterexample.png)
![練習問題](docs/screenshots/11_exercise_equivalence.png)
![最短経路](docs/screenshots/17_dijkstra_step.png)
![直流回路](docs/screenshots/22_circuit_mixed.png)

## 遊び方

### 試験公開版 v1.28.0-beta.1

集合と二項関係・バブルソート・クーロンの法則の 3 教材に、1 段階ずつ進む「ガイド授業」を付けた版。**学習効果の検証は終わっていない。**

- **ブラウザ**：https://lumiere2110.github.io/Interactive-Learning-World/beta/ （安定版とは別に保存する）
- **Windows**：[v1.28.0-beta.1](https://github.com/Lumiere2110/Interactive-Learning-World/releases/tag/v1.28.0-beta.1) の `InteractiveLearningWorld-Windows.zip`
- 教材までの行き方と、学習効果の確かめ方：[docs/TRIAL_GUIDE.md](docs/TRIAL_GUIDE.md)

### 安定版 v1.27.0

- **ブラウザ**：https://lumiere2110.github.io/Interactive-Learning-World/ （PC のブラウザ。最初の読み込みに少し時間がかかる。進捗はブラウザの中に保存される）
- **Windows**：[Release](https://github.com/Lumiere2110/Interactive-Learning-World/releases/latest) から `InteractiveLearningWorld-Windows.zip` をダウンロードして展開し、`InteractiveLearningWorld.exe` を開く（自分でビルドするときは下の手順）

1. Unity 6000.6.3f1 でプロジェクトを開き、メニュー **ILW → Build Windows**（`Builds/Windows/InteractiveLearningWorld.exe` ができる）。Web 版は **ILW → Build WebGL**（`Builds/WebGL`）。エディタで遊ぶときは **ILW → Setup Project** のあと `Assets/Scenes/Main.unity` を再生
2. タイトル画面で「はじめる」→ ロビーから各棟（数学棟・情報棟・工学棟）の廊下へ行き、「〇〇室」のドアを E で開けて部屋に入り、端末を E で調べて教材を選ぶ。ロビーの出口に近づくと「タイトル画面に戻りますか？」
   操作：WASD 移動／Shift 走る／Space ジャンプ／マウス 視点／V 一人称・三人称／E 調べる（ドアは開け閉め）／G ゲームパッド（マップ：3 つの施設の模型の部屋をクリックすると、その部屋の前へテレポート）／Esc メニュー（再開・設定・ゲームを終了。教材中は「教材を閉じる」も）
   **ALGORITHM LAB**：情報棟の廊下の突き当たりの「ALGORITHM LAB 連絡通路」から入るアルゴリズムの研究施設（中央ロビーと 10 の施設。教材は基礎アルゴリズム研究室（条件分岐・繰り返し・再帰）・ソート研究室（バブル・選択・挿入・マージ・クイック）・探索研究室（線形探索・二分探索・KMP法）・データ構造研究室（配列・スタック・キュー・連結リスト・ハッシュテーブル）・木構造研究室（二分木・二分探索木・ヒープ・木の探索）・グラフ理論研究室（幅優先探索・深さ優先探索・ダイクストラ法・最小全域木・A*探索）・最適化研究室（貪欲法・動的計画法・バックトラッキング）の 28 個：理論・3D アニメーション・操作実験・C 言語・理解度テストの 5 段階。プログラミング研究室には、C のコードを書いてゲームの中で実行する「コード実験室」（未定義の動作は理由と行を出して止める。1 歩ずつ進める・戻る・記憶の図（変数・配列・malloc・ポインタの矢印・呼び出しの積み重ね）で動きを見られる。教材の STEP 4 から、その C のコードを開いて書き換えて試せる（行ごとの実行した回数が見える）。設計：docs/CODE_LAB_DESIGN.md）。設計：docs/ALGORITHM_LAB_DESIGN.md、進捗：docs/ALGORITHM_LAB_STATUS.md）
   **電磁気学研究棟**：ロビーの北の壁の「電磁気学研究棟 連絡通路」から入る 5 階建ての研究棟（エレベーターで階を移る）。5 つの階すべてに実験室がある。1 階は静電気・電場で、実験台の装置を E で調べると、実験 1「クーロンの法則」・実験 2「電場と試験電荷（E = F/q）」・実験 3「電場の重ね合わせと電気力線」を選べる。どの実験も 理論 → 予測 → 実験 → 比較 → 確認問題（練習問題のタブ）の順に進め、計算は CODATA 2022 の ε0 から求めた値で行う（点電荷・真空・静止の理想化と、現実とのずれも書く）。2 階は電位・ガウスの法則・コンデンサ、3 階は電流がつくる磁場と磁場の力、4 階は電磁誘導、5 階はマクスウェル方程式と電磁波。設計：docs/EM_BUILDING_DESIGN.md
   設定：音量・マウスの感度・全画面／ウィンドウ・視点（保存される）。Windows 版は画面いっぱいで起動し、Web 版はブラウザの表示領域いっぱいに広がる
3. 教材中：左の関係行列のマスや「関係の例」で関係を変える。右の性質を押すと理由と反例が出る。「閉包 → 推移閉包 → ▶ 再生」で Warshall 法のステップを順に見られる。右ドラッグで図の周りを回り、ホイールで近づく
4. 右上のタブ「練習問題」で問題を解く（性質を選ぶ／同値関係にする／ハッセ図→関係行列）。成績と教材の状態は自動で保存され、次に開くと続きから

## テスト

```powershell
.\tools\run-tests.ps1             # dotnet test（純C#層）＋ Unity EditMode ＋ PlayMode
.\tools\run-tests.ps1 -DotNetOnly # Unity を起動せず純C#層だけ
```

開発状況と未解決の問題は [docs/STATUS.md](docs/STATUS.md)。
