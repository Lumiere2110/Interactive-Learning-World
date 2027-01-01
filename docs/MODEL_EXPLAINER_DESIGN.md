# モデル解説の再生システム：設計とインターフェース

教材のモデルを、字幕・演出・場面の移り変わりで説明する仕組み。計算・再生・土台は Claude Code、字幕と操作の画面は Antigravity が受け持つ。
いま入っている画面（`DefaultExplainerView`）は、仕組みを動かして確かめるための簡素なもの。**差し替えてよい。**

## 1. 全体の流れ

```
教材データ                       計算（純C#）                       再生（純C#）              画面（Unity）
Resources/Explainers/教材ID.json → ExplainerTimeline.Build ────────→ ExplainerPlayer ─Changed→ ExplainerHost ─┬→ IExplainerView（字幕・操作）★差し替え可
                                   └ IExplainerModelSource                  ↑                                  └→ IExplainerStage（3D。教材ごと）
                                      （既存の計算エンジン）           IExplainerControls ←──────── 操作 ──────────┘
```

- **時刻は 1 つだけ。** 字幕・演出・場面は、すべて `Position`（秒）から決まる。前後に飛んでも、速さを変えても、ずれない
- **答えは教材データに書かない。** 字幕の `{missing}` などは計算エンジンの結果が入る。その状態に無い値や対象を使うと、再生を始める前に誤りになる
- **成績・履歴・保存とは別。** `ILW.Explainer` は `ILW.Learning.Core` だけを参照する。画面側にも成績や教材の状態を渡さない。構造テストと PlayMode テストで確かめている
- 解説を開いている間、教材画面と図は隠すだけで変えない。閉じる（Esc・「解説を閉じる」）と元の続きになる。解説の途中の位置は保存しない

## 2. 画面を作る人（Antigravity）が使うもの

名前空間 `ILW.Explainer`（純C#）と `ILW.LearningUI.Explainers`（Unity）。**変えてよいのは画面だけ**で、下の型の変更が要るときは先に相談する。

### 2.1 差し替え方

`IExplainerView` を実装し、`ExplainerHost.ViewFactory` に作り方を入れる。既定を置き換えるときは `ExplainerHost.Open` の `new DefaultExplainerView()` を変える。

| `IExplainerView` | 意味 |
|---|---|
| `Build(ExplainerViewContext)` | 部品を作る（1 回だけ）。`Root`（Canvas）・`Controls`（操作）・`Initial`（始まる前の様子）・`Close`（閉じる）が使える |
| `Render(ExplainerSnapshot)` | 今の様子を描く。**再生中は毎フレーム呼ばれる**ので、変わった所だけ書き換える |
| `StageArea` | 3D を映す範囲。カメラの描く範囲がここに合う。**外側は不透明な部品で覆う**（カメラが描かないため）。null なら画面全体 |
| `Dispose()` | 片付け。Canvas ごと消えるので、ふつうは何もしない |

### 2.2 見るもの：`ExplainerSnapshot`（不変）

| 名前 | 意味 |
|---|---|
| `Title`・`SceneTitle`・`SceneTitles`・`Scene` | 題名、今の場面、全場面の名前、場面の番号（0 始まり） |
| `Caption` | 今の字幕（値は入っている） |
| `Position`・`Duration` | 全体の中の時刻と長さ（秒）。速さを変えても長さは変わらない |
| `StepTime`・`Step.Duration`・`Step.Index`・`StepCount` | 今の字幕の中の時刻と長さ、何番目か。字幕を出し入れする動きは `StepTime` から決める |
| `Status` | `Paused`・`Playing`・`Finished` |
| `Repeat`・`Speed` | 繰り返し（`None`・`Scene`・`All`）と速さ |
| `CanNext`・`CanPrevious` | ボタンを押せるか |
| `ActiveEffects`・`PendingReveals` | いま効いている演出と、まだ隠している対象（ふつうは舞台だけが使う） |

### 2.3 動かすもの：`IExplainerControls`

| 操作 | 動き |
|---|---|
| `Play()` | 再生。終わっていれば最初から |
| `Pause()` | 一時停止 |
| `Next()`・`Previous()` | 次・前の字幕の頭へ。再生中なら続ける。端では動かない |
| `GoToScene(i)` | 場面の頭へ |
| `Seek(秒)` | 時刻へ（範囲の外は端に寄せる） |
| `SetRepeat(…)` | 繰り返し。`Scene` は今いる場面を繰り返し、場面を移ればその場面になる |
| `SetSpeed(倍)` | `ExplainerPlayer.Speeds`（0.5・0.75・1・1.25・1.5・2）のどれか |

### 2.4 守ること

- 再生の状態を画面側で持たない（タイマーや「再生中」の変数を作らない）。見るのは `Snapshot`、動かすのは `Controls` だけ
- 数学の判定や値の計算をしない。字幕の文を変えるときは教材データを直す
- 成績・学習履歴・教材の状態に触る型を使わない（`ExplainerTests` が `Explainer` フォルダーを調べる）
- 文字は同梱フォントにあるものだけ（再生・停止の記号は無いことがある。`FontCoverageTests` が知らせる）
- スマホ（基準 1000×560）で文字は 20 以上。字幕が枠に収まることを `ExplainerViewTests` が調べる

### 2.5 いまの画面で足りないもの（担当：Antigravity）

- 字幕と場面の切り替わりの動き（今はすぐに切り替わる）
- 記号を使った操作ボタン、速さを一覧から選ぶ形、時刻の帯に場面の区切りを出す
- キーボードの操作（今は Esc で閉じるだけ）

## 3. 教材データ

`Assets/ILW/Resources/Explainers/<教材ID>.json`。知らないキー・値の無い名前・使えない対象は、場所を付けてまとめて報告する。

```json
{
  "lesson": "math.sets.binary-relation",
  "title": "関係を図で読む",
  "scenes": [{
    "id": "closure", "title": "足りない矢印を足す",
    "state": { "size": "4", "pairs": "1-2,2-3,3-4", "show": "closure" },
    "cues": [{
      "caption": "中継点 {via}：{added} を足します。",
      "seconds": 6,
      "state": { "step": "2" },
      "effects": [{ "kind": "highlight", "target": "via" }, { "kind": "reveal", "target": "added", "at": 2 }]
    }]
  }]
}
```

- `state`：モデルの状態。場面の指定に字幕の指定を重ねる。空文字 `""` は、場面の指定をやめる
- `seconds`：省くと字幕の長さから決める（1 秒に 7 字、3 秒以上）
- `effects`：`highlight`（目立たせる。`seconds` で短くできる）と `reveal`（`at` 秒まで隠しておいて現す）

「集合と二項関係」の `state`・値・対象の一覧は `RelationExplainerSource` の説明にある。

## 4. ほかの教材に足す手順

1. 教材の純C# アセンブリに `IExplainerModelSource` を実装する。教材と同じ計算を使い、字幕の値と演出の対象を取り出すだけにする
2. 教材画面のアセンブリに `IExplainerStage` を実装する。前の状態に頼らず、渡された時点の様子だけで描く
3. 教材画面に `IExplainerLessonView` を付ける
4. 教材データを置く（データがあるときだけ「モデル解説を見る」が出る）
5. 字幕に出る値と演出の対象が計算と一致することを、テストで確かめる

## 5. 分かっている制限

- 図の動き（元の移動・線の伸び・点滅）は `GraphView` の実時間で動く。速さを変えても、この動きの長さ（約 0.35 秒）は変わらず、一時停止しても最後まで動く
- 音声は無い
- 解説があるのは「集合と二項関係」だけ
- 字幕の分かりやすさと速さは、学習者では未確認
