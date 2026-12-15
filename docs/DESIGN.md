# Interactive Learning World — 設計書 v0.2

> 状態：**設計段階（技術選択は決定済み、実装開始の承認待ち）**。指示書 §9・§10 に従い、承認を得るまで大規模な実装は行わない。
> 作成日：2026-12-13

---

## 0. 統合について（指示書 §10 の前提）

指示書は「既存の開発基本設計書と統合する」としているが、調査の結果、以下が判明した。

| 調査対象 | 結果 |
|---|---|
| 既存 Unity プロジェクト（Desktop / 自作mod/modリポジトリ / ユーザーフォルダ配下） | **存在しない** |
| 「開発基本設計書」に相当するファイル | **見つからない** |
| GitHub 上の同名・類似リポジトリ | なし（`learning-notes` は無関係のノート） |
| Unity Editor | **6000.6.3f1（Unity 6）がインストール済み** |
| .NET SDK / Node / gh | あり（純C#部分を Unity 外で `dotnet test` 可能） |

したがって本書は **「追加開発指示書」＋ 依頼文（アニメーション・モデルを使ったゲーム）を基本設計として新規に起こしたもの** とする。
既存設計書が別の場所にある場合は、そのファイルを渡してもらえれば差分を洗い出して統合する。

**既存設計との矛盾**：比較対象がないため現時点では無し。ただし依頼文と指示書の間に次の緊張関係がある。
- 依頼文「アニメーションやモデルを使ってゲームを」→ 演出重視に読める
- 指示書 §2 → 3D表現・演出は優先度5位
- **解決方針**：計算（Model Engine）と表示（Visualization）を完全分離するので両立可能。演出は計算結果を「読むだけ」にする。

---

## 1. 最終アーキテクチャ

### 1.1 アセンブリ（asmdef）構成と依存方向

依存は上から下へのみ。下位は上位を知らない。

```
 ┌──────────────────────── Unity 依存 ───────────────────────────┐
 │ ILW.Game          Game Core（起動・シーン遷移・状態機械）        │
 │   ├─ ILW.Player       Player System（移動・インタラクト）         │
 │   ├─ ILW.Camera       Camera System（一人称/三人称切替）          │
 │   ├─ ILW.World        World System（研究施設・教材ブース配置）     │
 │   ├─ ILW.LearningUI   Learning UI（数式・解説・パラメータ入力）     │
 │   ├─ ILW.Visualization 3Dモデル・グラフ・表・アニメーション         │
 │   （ILW.Save は S7 で純C#層へ移動。保存場所だけ Game が渡す）     │
 │                                                                │
 │ ILW.Lessons.<分野>.<単元>.View   教材ごとの表示クラス（任意）      │
 └────────────────────────────┬───────────────────────────────────┘
                              │ 参照のみ
 ┌──────────────── 純C#（noEngineReferences: true）─────────────────┐
 │ ILW.Learning.Core   Learning Core（教材の契約・レジストリ・状態）   │
 │ ILW.Assessment      Assessment System（問題・正誤判定）            │
 │ ILW.Save            Save System（進捗の JSON 化・保存。S7 で移動）   │
 │ ILW.Models.Math     Model Engine：数学（集合・関係・線形代数…）     │
 │ ILW.Models.Physics  Model Engine：物理（後日）                      │
 │ ILW.Models.Info     Model Engine：情報（後日）                      │
 │ ILW.Models.Eng      Model Engine：工学（後日）                      │
 │ ILW.Lessons.<分野>.<単元>  教材モジュール本体（純C#）               │
 └────────────────────────────────────────────────────────────────┘
```

- **純C#層は `UnityEngine` を参照できない設定（`noEngineReferences: true`）にする**。
  → 指示書 §5「Transform/GameObject に依存させない」をコンパイラで強制できる。
- 純C#層は Unity 外でも `dotnet test` で実行できるため、Unity を起動せずに計算の正確性を検証できる（CIにも載せやすい）。

### 1.2 各システムの責務（1クラス1責務の目安）

| システム | 主なクラス | 責務 | やらないこと |
|---|---|---|---|
| Game Core | `GameBootstrap`, `GameStateMachine` | 起動・状態（探索中/教材中/ポーズ）遷移 | 教材の中身を知らない |
| Player | `PlayerMotor`, `PlayerInteractor`, `PlayerAnimatorBridge` | 移動、近くのブースを調べる、アニメ連動 | 教材の起動判断 |
| Camera | `CameraRig`, `FirstPersonMode`, `ThirdPersonMode` | 視点切替、教材中は観察用カメラへ | 入力の解釈以外 |
| World | `Facility`, `LessonBooth` | 施設の部屋・ブース配置。ブースは教材IDだけ持つ | 教材ロジック |
| Learning Core | `ILessonModule`, `LessonRegistry`, `LessonSession` | 教材の登録・生成・ライフサイクル管理 | 表示 |
| Model Engine | `FiniteSet`, `BinaryRelation` 等 | 正確な計算と計算過程の生成 | 丸め・表示 |
| Visualization | `IViewRenderer<T>`, `VennRenderer`, `MatrixTableRenderer`, `GraphRenderer` | 計算結果→3D/グラフ/表 | 計算の再実装 |
| Learning UI | `LessonPanel`, `ParameterWidgetFactory`, `FormulaView` | 教材画面の共通部品 | 計算 |
| Assessment | `IExercise`, `ExerciseEvaluator` | 問題生成・採点 | UI |
| Save | `ISaveStore`, `ProgressRecord` | 進捗の保存・読込 | ゲーム状態の判断 |

### 1.3 1フレームのデータの流れ（教材中）

```
プレイヤー操作 ─► LearningUI ─(ParameterChange)─► LessonSession ─► ILessonModule.SetParameter
                                                                         │
                                                       Model Engine で再計算（純C#）
                                                                         │
                                                         LessonSnapshot（不変オブジェクト）
                                                                         │
                     ┌──────────────────────┬────────────────────────┬───┘
              Visualization            LearningUI(結果・過程)      Explanation（解説の連動）
```

- 教材は **「状態 → 計算 → 不変スナップショット」** を返すだけ。表示側はスナップショットを描くだけ。
- 計算は「パラメータ変更時に1回」。毎フレーム計算しない（アニメーションは表示側の補間のみ）。

---

## 2. 教材モジュールの共通仕様（指示書 §4）

### 2.1 必須インターフェース（全教材が実装）

```csharp
namespace ILW.Learning.Core
{
    /// 全教材が必ず実装する最小の契約。
    public interface ILessonModule
    {
        LessonId Id { get; }
        void Initialize(LessonContext context);      // 初期化（依存の受け取り）
        void Load(LessonDefinition definition);       // 教材データの読み込み
        LessonSnapshot CurrentSnapshot { get; }       // 現在の計算結果（不変）
        void ResetToInitial();                        // 初期状態へリセット
        void Shutdown();                              // 終了処理
    }
}
```

### 2.2 機能別インターフェース（必要な教材だけ実装 — §4「強制しない」）

| インターフェース | 用途 | 例 |
|---|---|---|
| `IParameterizable` | パラメータ一覧の公開と変更（検証付き） | 集合の要素を増減 |
| `IStepwise` | 計算過程を1ステップずつ進める | 推移閉包の反復 |
| `ITimeEvolving` | 時間発展（物理シミュ） | 放物運動（後日） |
| `IExplainable` | 現在の状態に応じた解説を返す | 「(2,1)が無いので対称でない」 |
| `IAssessable` | 練習問題の提供 | 性質判定クイズ |

教材管理側は `module is IParameterizable p` のように **機能の有無で UI を出し分ける**。

### 2.3 パラメータ変更は必ず検証を通す

```csharp
public interface IParameterizable
{
    IReadOnlyList<ParameterSpec> Parameters { get; }
    ParameterChangeResult TrySetParameter(string parameterId, ParameterValue value);
}
// ParameterChangeResult = Accepted | Rejected(理由メッセージ)
```
不正入力は **例外で落とさず、理由付きで拒否** し、UI に理由を表示する（§9「エラーを隠さない」）。

### 2.4 LessonSnapshot

```csharp
public sealed class LessonSnapshot
{
    public IReadOnlyDictionary<string, ParameterValue> Parameters { get; }
    public object Result { get; }                       // 教材固有の計算結果（不変）
    public IReadOnlyList<CalculationStep> Steps { get; } // 計算過程
    public IReadOnlyList<Diagnostic> Diagnostics { get; }// 警告・未実装の明示
}
```

---

## 3. 教材データと計算ロジックの管理（指示書 §5・§7）

### 3.1 3つに分ける

| 種類 | 置き場所 | 形式 | 誰が書く |
|---|---|---|---|
| **計算ロジック** | `ILW.Models.<分野>` | 純C#クラス | 開発者（テスト必須） |
| **教材の振る舞い**（パラメータ定義・計算の呼び出し・解説の選択） | `ILW.Lessons.<分野>.<単元>` | 純C#クラス | 開発者 |
| **教材データ**（名前・学習目標・用語・公式・解説文・例題・初期値・分類） | `Assets/ILW/Resources/Lessons/<教材ID>.json`（S4 で決定。Web 版対応で StreamingAssets から Resources へ移した。ファイル名＝教材ID） | データファイル | 開発者（コード変更不要で文章修正可） |

### 3.2 教材の登録

```csharp
[Lesson("math.sets.binary-relation")]   // 属性で自動登録 → LessonRegistry がリフレクションで収集
public sealed class BinaryRelationLesson : ILessonModule, IParameterizable, IExplainable, IAssessable { ... }
```
新しい教材の追加 = **(1) 計算クラス (2) 教材クラス (3) データファイル (4) テスト (5) 必要なら表示クラス** を追加するだけ。
ゲーム本体・他教材のコードは変更しない（ワールドのブース配置もデータ側の `category` から自動生成）。

### 3.3 分類 ID 規約

`<分野>.<単元>.<教材>` — 例：`math.sets.binary-relation`, `physics.mechanics.projectile`, `info.algorithms.sort`, `eng.circuits.rc`
分野・単元は指示書 §7 のツリーをそのまま採用。

### 3.4 数値の扱い

- 離散数学（集合・関係・論理・グラフ）：**整数・ビット集合のみ。浮動小数点を使わない**（誤差ゼロ）。
- 連続量（物理など、後日）：`double` で計算し、テストは基準値と **明示した許容誤差** で比較。
- 表示用の丸めは Visualization/UI 側のみで行い、画面上に「表示は小数第n位で丸め」と区別して示す。

---

## 4. 最初の教材「集合と二項関係」実装計画

### 4.1 学習目標
1. 集合 A と直積 A×A を理解する
2. 二項関係 R ⊆ A×A を「対の集合」「関係行列」「有向グラフ」の3表現で行き来できる
3. 反射律・対称律・反対称律・推移律を判定し、**なぜ成り立つ/成り立たないかを反例で説明できる**
4. 同値関係と同値類、半順序とハッセ図を理解する
5. 閉包（反射・対称・推移）を求められる

### 4.2 Model Engine（純C#、`ILW.Models.Math.Sets`）

| クラス | 内容 |
|---|---|
| `FiniteSet` | 要素は 0..n-1 の整数インデックス＋ラベル。和・積・差・補・直積・冪集合（n≤8 制限を明示） |
| `BinaryRelation` | n×n ブール行列（ビット集合）。対の追加/削除、合成、逆関係 |
| `RelationProperties` | 反射・非反射・対称・反対称・非対称・推移の判定。**判定に失敗した場合は反例（具体的な対）を返す** |
| `RelationClosures` | 反射閉包・対称閉包・推移閉包（Warshall 法、各反復を `CalculationStep` として記録） |
| `EquivalenceAnalysis` | 同値関係なら同値類（分割）を返す。でなければ理由 |
| `PartialOrderAnalysis` | 半順序ならハッセ図の辺（被覆関係）・極大/極小・最大/最小元 |

要素数の上限：**1〜8**（表示の読みやすさのため。計算上の制限ではないことを UI に明記）。

### 4.3 教材の操作（プレイヤーができること）
- 要素数 n を変更 / 関係行列のマスをクリックして対を追加・削除
- 「プリセット」選択：=, ≤, 整除, mod 3 合同, 空関係, 全関係 など
- 性質判定ボタン → 各性質に ○/× と反例のハイライト
- 閉包を「1ステップずつ」再生（Warshall の k ループをアニメーション）

### 4.4 表示（Visualization）
- **3D 有向グラフ**：要素＝球、対＝矢印、(a,a)＝ループ。性質違反の対を赤く点滅
- **関係行列**：3D 盤面 または UI 表（クリックで編集）
- **ハッセ図**：半順序のとき下から上へ自動配置
- **同値類**：同じ類の球が色分けされ、島のように集まるアニメーション
- 表示は `LessonSnapshot.Result` のみを入力とし、判定を再実装しない

### 4.5 解説（データファイル）
定義 → 記号の読み方 → 「この式は何を言っているか」 → 具体例 → 現在の関係での判定理由（動的） の順。
例：「推移律：aRb かつ bRc なら aRc。いま (1,2) と (2,3) があるのに (1,3) が無いので推移律は成り立たない」

### 4.6 練習問題（Assessment）
- 与えられた関係の性質を選ぶ（複数選択）
- 同値関係になるよう最少の対を追加する（解答は閉包計算で検証）
- ハッセ図から関係行列を答える
- 問題は乱数シードで生成し、**正解は Model Engine で計算**（手書きの正解を持たない＝ズレない）

### 4.7 実装ステップ（小さく分割、各ステップで確認）

| # | 内容 | 完了条件 |
|---|---|---|
| S1 | Unity プロジェクト作成、asmdef 骨組み、`dotnet test` 用テストプロジェクト | 空テストが Unity/ dotnet 両方で通る |
| S2 | `FiniteSet` / `BinaryRelation` / `RelationProperties` ＋テスト | 単体テスト全通過 |
| S3 | 閉包・同値類・半順序 ＋テスト | 同上 |
| S4 | Learning Core（契約・レジストリ・セッション）＋ 教材クラス | 教材が UI なしで操作・リセットできるテスト |
| S5 | 最小ワールド（研究施設1部屋）、プレイヤー、1人称/3人称カメラ、ブース | 歩いてブースを起動できる |
| S6 | Learning UI ＋ Visualization（グラフ・行列） | 操作→表示が一致（表示テスト） |
| S7 | 解説連動・練習問題・セーブ | 進捗が保存・復元される |
| S8 | 演出（アニメーション・モデル）、ドキュメント更新 | 動作確認・スクリーンショット |

---

## 5. テスト方針（指示書 §8）

| レベル | 対象 | 実行方法 |
|---|---|---|
| 単体（計算） | Model Engine 全クラス | NUnit。Unity EditMode ＋ `dotnet test`（同じソースを参照） |
| 教材 | 各 `ILessonModule` | EditMode：パラメータ変更→スナップショット、リセット、不正入力の拒否 |
| 独立性 | 複数教材 | 教材Aを操作しても教材Bの状態が変わらないこと／レジストリ経由で全教材を生成・破棄 |
| 表示整合 | Visualization | PlayMode：スナップショットの対の数＝描画された矢印の数、違反対＝赤い矢印 など |
| 回帰 | 全体 | Unity batchmode `-runTests` をコマンド1つで実行 |

**集合と二項関係で必ず入れるケース**
- 正常：`≤` on {0..3} → 反射・反対称・推移、対称でない
- 境界：n=1、空関係（空集合上では全性質が真 — 空虚な真）、全関係
- 境界：反射だが推移でない最小例、対称かつ反対称（対角のみ）
- 不正：範囲外の要素、n=0 や n>8、null
- 基準値：推移閉包は「全ペア探索による素朴実装」と Warshall を **全 2^(n²) 個の関係（n≤3 で 512 通り）で総当たり比較**
- 基準値：n≤3 の同値関係の個数 = ベル数（1, 2, 5）、半順序の個数（1, 3, 19）と一致すること
- 規則：テスト失敗時に期待値を表示に合わせて書き換えない（§8）

---

## 6. 決定事項（2026-12-13 ユーザー回答）

| 項目 | 決定 |
|---|---|
| D1 エンジン | **Unity 6（6000.6.3f1）** |
| D2 モデル・アニメ | **自作ロープリモデル＋スクリプト制御アニメ** |
| D3 教材データ | **JSON** |
| D4 数式表示 | TextMeshPro＋Unicode（推奨案のまま。微積分教材で再検討） |
| D5 リポジトリ | **Interactive-Learning-World（public）** |
| D6 対象 | Windows PC・キーボード＋マウス（推奨案のまま） |
| D7 入力 | **Input System パッケージ（1.20.0）**（2026-12-14 S5 開始時にユーザー確認）。入力装置を参照するのは Game Core だけ |

補足（S5・S6）：D4 は S6 で実施。空間の文字は TextMeshPro（OS フォントから実行時に作る。日本語フォントは同梱しない。TMP 付属の英字フォント LiberationSans（OFL）だけ入っている）、画面の文字は uGUI の Text（OS フォント）。どちらも Unicode の記号で数式を書く。
補足（Web 版、2026-12-15）：Web 版（WebGL）では PC のフォントも StreamingAssets のファイル読み込みも使えないため、(1) 日本語フォント Noto Sans JP（SIL OFL 1.1）を同梱して画面・空間の文字に使い（D4・D6 の「OS のフォント」を変更）、(2) 教材データを Resources/Lessons に移した（形式は JSON のまま）。保存はブラウザの中のファイル（IndexedDB）に行う。
補足（S8）：演出（図が現れる・伸びる・跳ねる・揺れる、効果音）は Visualization の中だけで行い、モデルと計算結果を変えない。家具の配置は FacilityProps（テストできる純粋な配置）と FacilityPropBuilder（形）に分けた。教材の追加手順は docs/ADDING_LESSONS.md。
補足（S7）：ILW.Save（進捗の JSON 化・ファイルへの保存）は Unity の機能を使わないため純C#層に置く（S7 で変更）。解説・問題文・採点の文は教材データ JSON の "texts" に置き、コードは {名前} に計算結果を入れるだけ。教材の読み込み時にコードが使う文章と照らし合わせる。
補足（S6）：教材ごとの画面は ILW.LessonViews.<分野>.<単元> アセンブリに置き、[LessonView("教材ID")] で名前から探す（Game Core は個々の教材も教材画面も参照しない）。

### 当初の選択肢（記録）

### D1. ゲームエンジン
| 案 | メリット | デメリット |
|---|---|---|
| **A. Unity 6（推奨）** | 指示書が Unity/C# 前提。6000.6.3f1 導入済み。Animator・3D・asmdef・Test Framework が揃う | 配布はビルド（exe）。Web 公開は WebGL ビルドで重い |
| B. Web（Three.js + TypeScript） | ブラウザで即遊べる・Pages 公開が容易 | 指示書の C#/Unity 前提と不一致。テストや分離は自前 |

### D2. キャラクターモデル・アニメーション
| 案 | メリット | デメリット |
|---|---|---|
| **A. 自作ロープリモデル＋スクリプト制御アニメ（推奨）** | 外部アセット不要、権利が明確、施設や教材モデルと統一感 | 人型の自然さは控えめ |
| B. Unity 公式 Starter Assets（Third Person）を導入 | 人型・歩行/走行アニメが即使える | Asset Store からのダウンロードが必要（要許可）、見た目が汎用的 |
| C. Blockbench 等でモデルを作り FBX 取り込み | 好みの見た目にできる | 制作工数大 |

### D3. 教材データの形式
| 案 | メリット | デメリット |
|---|---|---|
| **A. JSON（推奨）** | 差分が読みやすい、純C#テストから直接読める、大量追加向き | エディタ上のGUI編集は無し |
| B. ScriptableObject | Unity エディタで編集しやすい | 純C#層・dotnet test から読めない、差分が読みにくい |

### D4. 数式の表示
| 案 | メリット | デメリット |
|---|---|---|
| **A. TextMeshPro ＋ Unicode 記号（∈, ⊆, ×, ∀, ⇒）＋簡易上付き/下付き（推奨）** | 依存なし・軽い・集合論には十分 | 分数や積分など複雑な式は苦しい（微積分教材で再検討） |
| B. LaTeX をビルド時に画像化 | 見た目が正確 | 動的な式（現在の値入り）に弱い、ツール依存 |

### D5. リポジトリ
- GitHub ではスペース不可のため名前は **`Interactive-Learning-World`**（表示名は「Interactive Learning World」）。
- **公開（public）か非公開（private）か** を決めてほしい。
- 置き場所：`Desktop\自作mod\modリポジトリ\Interactive-Learning-World`（本書がある場所）。

### D6. 対象プラットフォーム
Windows PC（キーボード＋マウス）を初期対象とし、ゲームパッドは後日 — でよいか。

---

## 7. 未解決事項・リスク
- 既存の「開発基本設計書」が別に存在する場合、本書との統合が必要。
- Unity のバッチモードテストには Unity ライセンスの有効化が必要（Hub でサインイン済みなら問題なし）。
- 微積分・物理など連続量の教材では数式表示（D4）と許容誤差の基準を再設計する。
