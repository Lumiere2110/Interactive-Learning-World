# 2. 既存作品との比較（設計思想の参考だけ。模倣しない）

## 調べ方と限界
- 4 作品とも**実際には遊んでいない**。ストアの紹介・レビュー・Wikipedia・プレイヤーの書き込みを Web 検索で読んだ（2026-12-19）。
- 次の 3 つは、資料から確かめられないので `未確認` と書く。
  - 遊んで分かる操作感
  - チュートリアルの細部
  - 難易度の曲線
- 資料どうしで食い違う点（ステージ数・版の番号など）は、食い違うとそのまま書く。
- 名前・キャラクター・見た目・仕組みをそのまま使うことはしない。下の「取り入れ案」は、ILW の教材の形に置き換えた案。

## 作品ごとの要点（根拠のあるものだけ）

### Human Resource Machine（Tomorrow Corporation）
- **基本設計**：事務員に命令を並べて、受け取り箱（inbox）から送り出し箱（outbox）へ物を運ばせる。床に一時置き場がある。全体で「動くコンピュータ」になっている（開発者のインタビュー）
- **学習導線**：ステージはエレベーターの「階」で選ぶ。命令は少しずつ増える（足し算・引き算は後で出る）
- **継続意欲**：ステージごとに任意の最適化の課題がある（プログラムの短さ・実行の速さ）。本筋から外れる脇道のステージもある
- **評価**：教育的なゲームとして技術的に優れているという評価がある。一方で、数学好き以外には地味だという評価もある
- ステージ数は資料によって 38〜41 と食い違う。チュートリアル・難易度の細部は `未確認`

### while True: learn()（Luden.io）
- **基本設計**：ノードをつないで機械学習の仕組みを作り、流れてくるデータを正しい箱へ振り分けるパズル。エキスパートシステムから再帰型ニューラルネットワーク（RNN）まで、歴史の順に進む。コードを書かなくてよい
- **拡張性・継続意欲**：前のステージの答えを、後のステージで 1 つのノードとして使える（レビュー）
- **正確性**：「本当の技術をおおまかにもとにした」と自ら書いている。正確な道具ではなくシミュレーターなので、ある程度の不正確さを許してクリアできる（プレビュー記事）
- **課題**：難易度と始めの部分に「つまずきがある」というレビュー、基礎知識が要るという指摘がある
- 評価は Steam で「非常に好評」（約 3,164 件。調べた時点）。細部は `未確認`

### Hacknet（Team Fractal Alligator）
- **基本設計**：Unix に似た模擬 OS の端末で、本物のコマンドをもとにした操作をする。各部品が別の窓になっている（Wikipedia）
- **正確性**：ストアの紹介は「実際の UNIX コマンドに基づく」「映画の中のハッキングではない」と書いている。一方、プレイヤーは評価が分かれる。
  - 本物のコマンドは 10〜20 個ほどで、nmap など実在の道具も出てくる（プレイヤーの書き込み）
  - 実際の作業より映画に近く、単純にしてある（プレイヤーの書き込み）
- **導線**：端末の経験が無くても学べる（ストアの紹介）。ただし、必要な道具の入手先をチュートリアルがはっきり説明していなかった、というレビューがある。繰り返しに感じるという指摘もある
- 細部は `未確認`

### Grey Hack（Loading Studio）
- **基本設計**：手続き的に作られた多数のコンピュータの網で自由に行動するハッカーのサンドボックス。多人数で遊ぶ世界は、ログアウトしても動き続ける
- **拡張性**：端末のコマンドは GreyScript で書かれていて、元のコードを見て書き換えられる。シェル自体も同じ言語で、自分で作れる
- **状態**：早期アクセス。資料によって版の番号が違う（0.7〜0.9）。将来の更新で保存データが消える場合があると開発者が書いている
- **評価**：Steam のプレイヤーの評価は高い（ある時点の記録で「非常に好評」約 1,697 件）。「気軽に遊ぶ人には勧めない」というレビューもある。専門誌のレビューは見つからなかった

## 12 の軸での比較
◎ 強い ○ ある △ 弱い ― 当てはまらない。4 作品の欄は資料で確かめられた範囲だけを書き、分からないものは `未確認` とした。ILW の欄は、監査で確かめた事実。

| 軸 | HRM | while True | Hacknet | Grey Hack | ILW（今） |
|---|---|---|---|---|---|
| 基本設計 | 命令を並べる（アセンブリ風） | ノードをつなぐ | 端末の操作 | 自由なサンドボックス | 3D の施設で、理論→装置→実験→C→テストの 5 段階 |
| 学習の正確性 | `未確認`（命令の意味は一貫していると見られる） | おおまか（自ら明記） | 単純化（評価が分かれる） | `未確認` | ◎ エンジン・gcc・模型の 3 つで照合（テスト 767） |
| 学習導線 | ○ 命令を少しずつ解放 | ○ 歴史の順 | △ 入手先の説明不足の指摘 | `未確認` | ○ 研究室と段階。ただし「次に何をするか」の案内は無い |
| 操作方法 | `未確認` | `未確認` | 端末に打つ | 端末＋スクリプト | 歩いて端末、教材はボタン |
| UI の明快さ | `未確認` | `未確認` | `未確認` | `未確認` | △ 文字が多く、切れる所がある（04 を参照） |
| UX・快適さ | `未確認` | 始めのつまずきの指摘 | 繰り返しの指摘 | 気軽向きでない | △ LAB の途中状態が残らない |
| 視覚表現 | ○ 事務所で動く人 | ○ データの流れ | ○ 窓に分かれた模擬 OS | `未確認` | ○ 3D の装置（棒・グラフ・木・表・地図） |
| チュートリアル | `未確認` | `未確認` | △ 説明不足の指摘 | `未確認` | △ 専用の案内は無い（各画面の説明文だけ） |
| 難易度調整 | ○ 任意の最適化の課題 | △ 難易度の指摘 | `未確認` | `未確認` | △ 理解度テストは 1 段階。任意の上級の課題は無い |
| 継続意欲 | ◎ 最適化の課題・脇道 | ○ 前の答えを再利用 | ○ 物語 | ○ 多人数の世界 | △ 成績の数字だけ（LAB では一覧で見えない） |
| 拡張性 | `未確認` | ○ 再利用 | `未確認` | ◎ コードを書き換えられる | ◎ 教材をデータで足せる。C のコードを書き換えられる |
| ゲームとしての面白さ | 評価が分かれる（地味） | 好評 | 好評 | 好評（層が狭い） | 未評価（遊んだ人の声が無い：`未確認`） |

## ILW に置き換えた取り入れ案
| 参考にした考え方 | ILW での形（案） | 正確性への影響 |
|---|---|---|
| 任意の最適化の課題（HRM） | 理解度テストの後に「挑戦」を加える。例：比較の回数が最も多くなる並びを作る、A* の調べるマスを最大にする壁の置き方。正解はエンジンで確かめる | 無い（エンジンの数を使う） |
| 前の答えを部品として使う（while True） | コード実験室で、前に書き換えた関数を別の題材の main から呼べるようにする | 無い。ただし設計が要る |
| 道具を少しずつ解放する（HRM） | 研究室の扉は全部開けたまま、「おすすめの順」を案内板に出す（閉じ込めない） | 無い |
| 自分で中身を見て書き換える（Grey Hack） | すでにある（教材のコードを書き換えて試す）。3D の装置を書き換えたコードで動かすのは未設計 | 装置をコードと結ぶ所で誤りが出やすい。別に設計が要る |
| 単純化をはっきり書く（while True・Hacknet への批判） | 教材ごとに「この教材で単純にしたこと」を 1 か所にまとめる（例：ダイクストラ法はヒープを使わない） | 正確さが増す |

## 出典
- [Human Resource Machine（Tomorrow Corporation）](https://tomorrowcorporation.com/humanresourcemachine)
- [Why a World of Goo dev made a puzzle game about programming humans（Game Developer）](https://gamedeveloper.com/design/why-a-i-world-of-goo-i-dev-made-a-puzzle-game-about-programming-humans)
- [Human Resource Machine（Wikiwand）](https://www.wikiwand.com/en/articles/Human_Resource_Machine)
- [Review: Human Resource Machine（Destructoid）](https://destructoid.com/reviews/review-human-resource-machine)
- [Human Resource Machine review（GameGrin）](https://gamegrin.com/mobile/human-resource-machine-review)
- [while True: learn()（Steam）](https://store.steampowered.com/app/619150/while_True_learn)
- [while True: learn() Indie Game Review（Geeky Hobbies）](https://www.geekyhobbies.com/while-true-learn-indie-game-review/)
- [while True: learn() preview（GameGrin）](https://www.gamegrin.com/previews/while-true-learn-preview/)
- [while True: learn()（Zapier blog）](https://zapier.com/blog/while-true-learn/)
- [Hacknet（Wikipedia）](https://en.wikipedia.com/wiki/Hacknet)
- [Hacknet（itch.io）](https://fellowtraveller.itch.io/hacknet)
- [Hacknet reviews（ModDB）](https://www.moddb.com/games/hacknet/reviews)
- [Steam discussion（Hacknet の現実性）1](https://steamcommunity.com/app/365450/discussions/0/2963890181171914689)
- [Steam discussion（Hacknet の現実性）2](https://steamcommunity.com/app/365450/discussions/0/1733210552683189756)
- [Grey Hack（Steam）](https://store.steampowered.com/app/605230/Grey_Hack/)
- [Grey Hack（RAWG）](https://rawg.io/games/grey-hack)
- [Grey Hack reviews（ModDB）](https://www.moddb.com/games/grey-hack/reviews)
