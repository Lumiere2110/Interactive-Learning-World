# 教材の追加手順（開発者向け）

Interactive Learning World は **教材提供型** です。教材（計算・解説・練習問題）は開発者がコードと教材データで用意し、
ゲーム本体（Game Core）を変えずに追加できます。ここでは「集合と二項関係」と同じ作りで新しい教材を足す手順をまとめます。

> 守ること（指示書より）：正確性 → 分かりやすさ → 拡張性 → 操作性 → 演出 → 性能 の順に優先する。
> 計算は純C#に置いて単体テストを付ける。テストに合わせて計算結果を変えない。未実装は隠さず `Diagnostics` で知らせる。

## 0. 全体の流れ

| # | 置き場所 | 中身 | 必須 |
|---|---|---|---|
| 1 | `Assets/ILW/Pure/Models.<分野>/` | 計算（Model Engine） | ○ |
| 2 | `Assets/ILW/Pure/Lessons/<分野>.<単元>/` | 教材クラス（パラメータ・解説・練習問題） | ○ |
| 3 | `Assets/ILW/Resources/Lessons/<教材ID>.json` | 教材データ（名前・目標・用語・数式・解説の文章） | ○ |
| 4 | `Assets/ILW/Runtime/LessonViews/<分野>.<単元>/` | 教材画面（操作部品と 3D 表示） | 任意 |
| 5 | `Assets/ILW/Tests/Pure/…` ほか | テスト | ○ |

**実験の教材**（理論 → 予測 → 実験 → 比較）は共通部品を使える：教材クラスは `ILW.Experiments`（`IntegerLessonBase`・`SingleChoice`・`ValueChoices`）、画面は `ILW.ExperimentUI`（`ExperimentFlowView`）、盤の上の電荷・矢印・曲線は `ILW.PhysicsBoard`（`BoardStage`）、その大きさの約束は `ILW.Models.Physics.Display`。例は `FieldLesson`・`FieldView`。

**電磁気学研究棟の教材**は、`EMBuildingLayout.FloorLessons` で階に割り当てる（割り当てた階の実験室が開き、マップと案内板の「準備中」も消える）。新しい単元なら `LessonUnits` にも ID の始まりを足す。割り当てを忘れると画面左上に警告が出て、テストも失敗する。

ブース・区画・保存・カメラは自動で対応します（コードの変更は不要）。

## 1. 教材ID を決める

形式は `分野.単元.教材`（英小文字・数字・ハイフン）。分野は `math` / `physics` / `info` / `eng` のどれか。
例：`physics.motion.projectile`。ID はファイル名・ブース・保存データのキーになるので、公開後は変えない。

## 2. 計算（Model Engine）

- `Assets/ILW/Pure/Models.<分野>/`（例：`Models.Physics`）。asmdef は `noEngineReferences: true`（UnityEngine を使えない）
- 計算結果は不変オブジェクトにする。丸め・表示用の整形はしない
- 計算過程（ステップ）が教材で要るなら、ここで作って返す（例：`RelationClosures.TransitiveSteps`）
- 単体テストを `Assets/ILW/Tests/Pure/<分野>/` に置く。期待値は **手計算した例** と **別の素朴な計算**（定義どおり・総当たり）で確かめる

## 3. 教材クラス

`Assets/ILW/Pure/Lessons/<分野>.<単元>/ILW.Lessons.<分野>.<単元>.asmdef`（`noEngineReferences: true`、参照は `ILW.Learning.Core`・`ILW.Assessment`・`ILW.Models.<分野>`）。

```csharp
[Lesson("physics.motion.projectile")]
public sealed class ProjectileLesson : ILessonModule, IParameterizable   // 必要な機能だけ足す
{
    // Initialize → Load（教材データの検査）→ 操作／ResetToInitial → Shutdown の順で呼ばれる
}
```

| 機能 | インターフェース | すること |
|---|---|---|
| 必須 | `ILessonModule` | 初期化・教材データの読み込みと検査・現在の `LessonSnapshot`・リセット・終了 |
| パラメータ | `IParameterizable` | 不正な値は例外ではなく **理由付きで拒否**（`ParameterChangeResult.Reject`）し、状態を変えない |
| 解説 | `IExplainable` | いまの状態での「なぜそうなるか」の文を返す |
| 保存・復元 | `IRestorable` | 保存したパラメータから戻す。1つでもおかしければ何も変えずに拒否 |
| 練習問題 | `IAssessable`（ILW.Assessment） | 種から問題を作り（同じ種なら同じ問題）、正解は Model Engine で求め、採点と理由を返す |

- 文章は **教材データの `texts` に置く**。コードは `TextTemplate.Fill(definition.Text("キー"), "名前", 値)` で計算結果を入れるだけ
- コードが使う文章は `TextRequirement`（キーと使える `{名前}`）で列挙し、`Load` で `TextRequirement.Check` を呼んで欠け・打ち間違いを **すべて** 報告する
- 乱数は `SeededRandom`（System.Random は .NET の版で結果が変わりうるため使わない）
- 教材のアセンブリ名を `Assets/ILW/Tests/Pure/Learning/LessonRegistryAndSessionTests.cs` の `LessonAssemblies` に足し、同じファイルの `AllLessons()` にも教材クラスの型を1つ足す（足し忘れは構造テスト・データとコードの対応テストが知らせる）
- テストの asmdef（`ILW.Tests.Pure`・`ILW.Tests.Play`）の参照にも、新しい Model Engine・教材・教材画面のアセンブリを足す
- 名前空間 `ILW.Lessons.<分野>` の中では `Math.Min` が `ILW.Lessons.Math` と解釈されることがあるので、`System.Math.Min` と書く

ゲームは起動時に `ILW.Lessons.*` アセンブリの `[Lesson]` を探して登録し、教材データと突き合わせます。
データだけ・コードだけの教材は、画面左上に警告が出ます（黙って無視しない）。

## 4. 教材データ（JSON）

`Assets/ILW/Resources/Lessons/<教材ID>.json`。知らないキーは誤りとして報告されます。

**部屋**：教材は分野の棟の、単元（`unit`）ごとの部屋に置かれます（部屋の名前は「単元名＋室」。例：`"unit": "運動"` → 物理棟の「運動室」）。同じ単元の教材は同じ部屋の端末の一覧に並び、新しい単元・分野なら部屋・棟が自動で増えます（配置：`Assets/ILW/Pure/Campus/CampusLayout.cs`）。

```json
{
  "id": "physics.motion.projectile",
  "unit": "運動",
  "title": "放物運動",
  "summary": "一行の説明",
  "goals": ["学習目標"],
  "terms": [{ "term": "用語", "definition": "定義" }],
  "formulas": [{ "name": "用語と同じ名前", "expression": "x = v₀t cos θ", "meaning": "この式が言っていること" }],
  "sections": [{ "heading": "見出し", "body": "本文" }],
  "parameters": { "angle": { "label": "表示名", "help": "説明", "choices": { "id": "選択肢の表示名" } } },
  "texts": { "キー": "文章（{名前} に計算結果が入る）" },
  "about": {
    "updated": "2026-12-25",
    "as_of": "2026-12-25",
    "sources": [{ "name": "資料の名前", "url": "https://…", "checked": "2026-12-25" }],
    "prerequisites": ["先に学ぶ教材のID"],
    "related": ["関係する教材のID"],
    "simplifications": ["現実より簡単にした点"]
  }
}
```

- **`about` は新しい教材では必ず書く**（無いとテストが失敗する。2026-12-25 より前からある 3 教材だけが例外）。`sources` は 1 つ以上で、`checked` は自分で中身を確かめた日。確かめていない資料は書かない
- `prerequisites`・`related`・`simplifications` は、無いときも空の配列で書く。`url` は本などで無ければ省ける。`as_of`（いつの時点の内容か）は **法令・規格を扱う教材では必ず書く**（これは機械では見分けられないので、人が確かめる）
- 実験の教材では「1 理論」の終わりに、更新日・簡略化した点・出典が出る

- 数式は Unicode の記号で書く（∀ ∈ ⇒ ⊆ ² など）。画面は同梱の日本語フォント Noto Sans JP で表示するので、**このフォントに無い文字（下付き数字 ₀₁₂ など）は Web 版で表示されない**。`FontCoverageTests` が教材データとコードの文字列を調べて知らせる
- **分数・上付き・下付き・根号・Σ・行列**などの形で見せたい式には `layout` を足す（例：`"layout": "\\binom{n}{r} = \\frac{n!}{r! (n − r)!}"`）。書ける命令は `Assets/ILW/Pure/Formulas/MathParser.cs` の先頭にある。`expression` は `layout` を文字だけにした形と同じでなければならない（`FormulaTests` が調べ、正しい形を知らせる）
- 解説の順番は「定義 → 数式 → 数式の意味 → いまの状態での理由」（設計書 §4.5）。用語の `term` と数式の `name` をそろえると、画面が定義と数式を並べて出す

## 5. 教材画面（任意）

画面が無い教材は、概要と学習目標だけの暫定画面で開きます（「開発中」と表示）。

- `Assets/ILW/Runtime/LessonViews/<分野>.<単元>/ILW.LessonViews.<分野>.<単元>.asmdef`
- `[LessonView("教材ID")]` を付けて `ILessonView` を実装する。`Build` で部品を作り、`Render(snapshot)` で描く
- 画面は **計算も採点もしない**。操作は `context.Change(パラメータ, 値)`（拒否の理由は自動で画面下に出る）、
  解説は `context.Session.Explanations`、練習問題は `context.Session.Feature<IAssessable>()`、成績は `context.Progress`
- タブは `LessonTabs`、練習問題の画面は `ExercisePanel` をそのまま使う。教材ごとに書くのは `ExerciseHooks`（表の名前・マスの塗り方・押せるマス・図の描き方・見方の一言・演出）だけ。例は `BinaryRelationView`・`ShortestPathView`
- 部品は `UiKit`（列・ボタン・表）、日本語の長い文は `UiKit.SetWrapped`（禁則処理つき）
- 3D は `ILW.Visualization` の部品を使う（例：`GraphView`、`GraphLayouts`）。表示は計算結果を写すだけにする
- カメラを上から見下ろしたいとき（机の上のものなど）は、画面に `IObservePreference` を実装して角度を返す（例：`CircuitView`）
- 練習問題の図には、答えになるもの（例：電位・電流）を出さない。`ExerciseHooks.Draw` で見せ方を変える。答えがいつも数なら `ShowNoNumber = false`
- 教材画面どうし・Game Core は参照しない（構造テストが確かめる）

## 6. テストと確認

```powershell
.\tools\run-tests.ps1             # dotnet test（純C#）＋ Unity EditMode ＋ PlayMode
.\tools\run-tests.ps1 -DotNetOnly # Unity を起動せず純C#だけ
```

- 純C#：計算・教材の操作（拒否を含む）・解説の文が計算結果と一致・練習問題の正解（別の計算で照合）・復元
- PlayMode：画面のボタンを押して「操作 → 計算 → 表示」が一致すること
- できればテストがバグを見つけられるか、わざと計算を壊して失敗することを確かめる（変異チェック）
- 見た目は Windows ビルドの自動撮影で確認する：`tools/play-check.sh`（Git Bash。撮影だけなら `--skip-build`）。見えないデスクトップで動き、画面もマウスも奪わない。exe を直接起動しない

## 7. 配置について

- ブースは分野の区画に教材ID順で並ぶ（1区画に6個まで。超えると起動時に例外で知らせる）
- 教材が1つでも入った区画からは「準備中」の木箱・コーンが消える
- 家具は壁ぎわだけに置いてあり、ブースの場所はふさがない（`FacilityPropsTests` が確かめる）

## 8. 予測と実験の教材を足す（LabLesson・LabView）

値を変えて確かめる教材（電磁気の 2 階から上）は、共通の部品で作る。1 理論・2 予測・3 実験・4 比較、グラフ、ヒント、練習問題は共通側が用意する。

1. 計算を `ILW.Models.*` に書き、手計算の例でテストする
2. `LabLesson` を継いだ教材クラスを書く：入力の欄、`Presets`（よく使う設定）、`CombinationProblem`（扱えない組み合わせの説明）、`Compute`、`ResultText`、`Plots`、`ChangeList`（予測の問題）、`ExerciseList` と `Make`（練習問題）
3. 教材データ（JSON）を書く。文章はすべて JSON に置く。練習問題は 1 種類につきヒント 3 つと、間違い方ごとの解説が要る。足りない・余分な文は `LabLessonTests` が知らせる
4. `LabView` を継いだ画面を書く：`Draw`（3D の絵。`answers` が false の間は、答えになるものを描かない）と、必要なら `DrawExercise`
5. 階に割り当てる（`EMBuildingLayout.FloorLessons`）。2 階から上の教材は、画面のテストと自動撮影の対象に自動で入る

キャンパスの部屋に置く教材（情報数学）は、階に割り当てる代わりに単元の部屋へ自動で入る。平らな図は `DiagramStage`（四角・線・矢印・丸・輪・文字。座標は黒板の中心が原点）で描く。例：`Runtime/LessonViews/Math.Discrete`。

入力の欄は 4 種類：数（`new LabField`）、選ぶ（`LabField.Option`）、押すたびに次の記号（`LabField.Cycle`。同じまとまりで続くものは 1 行に並ぶ）、表のマス（`LabField.Bits`。予測に使うなら `ChangeText` で「何をどう変えるか」の文を決める）。

グラフは `PlotData` を返すだけでよい（無ければ空の配列。グラフの欄は出ない）。線は 3 本まで、y 軸は 1 つ。桁の違う値は対数軸にする。

## モデル解説を付ける（任意）

字幕と演出で説明する再生を付けられます。手順は [MODEL_EXPLAINER_DESIGN.md](MODEL_EXPLAINER_DESIGN.md) の 4 章。
