# Interactive Learning World：AI エージェント向けの作業ルール

Unity 6（6000.6.3f1）製の 3D 学習ゲーム。返答・文書・コミットの説明は日本語で書く。

## 優先順位
正確さ > わかりやすさ > 拡張性 > 使いやすさ > 演出 > 性能

## 必ず守ること
- 大きな機能は、先に `docs/` に設計案と質問を書き、ユーザーの承認を得てから実装する
- 計算は `Assets/ILW/Pure/`（UnityEngine に依存しない純 C#）に置き、テストを付ける。画面側で計算しない。見た目に合わせて計算結果を変えない
- 問題の正解は計算から決める。手で書き込まない
- エラーや未実装を隠さない。確かめていないことは「未確認」と書く。実行していないテストを「合格」と書かない
- テストを通すために期待値やテストを弱めない。テストのほうが誤りなら、理由を報告する
- 頼まれた範囲の外は変えない。見つけた問題は報告だけする
- `git commit`・`git push`・リリース・gh-pages の公開はしない（人の確認後に行う）
- 既存のゲームや教材の素材・文章を写さない

## 場所
- `Assets/ILW/Pure/`：計算・教材の状態・問題（テストは `Assets/ILW/Tests/Pure/`）
- `Assets/ILW/Runtime/`：画面・3D・ゲームの進行（PlayMode テストは `Assets/ILW/Tests/Play/`）
- `Assets/ILW/Resources/Lessons/<id>.json`：教材の文章
- `docs/DESIGN.md`：全体の設計、`docs/ADDING_LESSONS.md`：教材の足し方
- `docs/ALGORITHM_LAB_DESIGN.md`・`docs/CODE_LAB_DESIGN.md`・`docs/EM_BUILDING_DESIGN.md`・`docs/MOBILE_DESIGN.md`：各施設の設計

## テスト
- 純 C#（まずこれ）：`dotnet test Tests.DotNet/ILW.PureTests.csproj`（一部だけなら `--filter "FullyQualifiedName~名前"`）
- 全部（純 C#・EditMode・PlayMode）：`tools/run-tests.ps1`。Unity エディタでこのプロジェクトを開いていると動かない
- 見た目の確認（自動撮影）：`tools/play-check.sh`（撮影だけなら `--skip-build`、一部だけなら `-ilw-autoshot-part em` など）
- Unity 本体（`-batchmode` でも）とゲームの exe は人の画面とマウスを奪うので、直接起動せず `tools/run-hidden.ps1 制限秒数 exe 引数…` を通す
- Unity はリポジトリの直下で起動する

## つまずきやすい点
- `ILW.Lessons.*` の中では `System.Math` と書く（`Math` は名前空間とぶつかる）
- 静電気の教材では `using ES = ILW.Models.Physics.Electrostatics.Electrostatics;`。`Compass` は `UnityEngine.Compass` とぶつかるので別名を付ける
- Unity の `Vector3.normalized` は 1e-5 より短いと 0 になる。小さな物理量は double のまま正規化する（`BoardStage.Dir`）
- 使えるのは同梱フォントにある文字だけ（下付き数字などは無い）。`FontCoverageTests` で確かめる
- テストのメソッド名は数字で始められない
- 文字コードは UTF-8。日本語を壊さない

## 作業の終わりに報告すること
変えたファイルと理由／実行したコマンドと結果の数／未確認のこと／残った問題
