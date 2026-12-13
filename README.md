# Interactive Learning World

数学・物理・情報・工学の教材を、3D の研究施設を歩き回りながら **操作・観察して学ぶ** Unity 製の学習シミュレーターです。

- エンジン：Unity 6（6000.6.3f1）
- 方針：教材提供型（教材の内容・計算・解説は開発者が設計し、プレイヤーはパラメータを操作して学ぶ）
- 最初の教材：集合と二項関係

## 状態

S6（教材画面：関係行列の編集・性質の判定と反例・3D の矢印の図／閉包／同値類／ハッセ図）まで。解説の連動・練習問題・保存は S7 で作ります。設計書は [docs/DESIGN.md](docs/DESIGN.md) を参照してください。

![研究施設](docs/screenshots/02_running.png)
![教材画面](docs/screenshots/06_counterexample.png)

## 遊び方（Windows）

1. Unity 6000.6.3f1 でプロジェクトを開き、メニュー **ILW → Build Windows**（`Builds/Windows/InteractiveLearningWorld.exe` ができる）。エディタで遊ぶときは **ILW → Setup Project** のあと `Assets/Scenes/Main.unity` を再生
2. 操作：WASD 移動／Shift 走る／マウス 視点／V 一人称・三人称／E 調べる／Esc 教材を閉じる
3. 教材中：左の関係行列のマスや「関係の例」で関係を変える。右の性質を押すと反例が図に出る。右ドラッグで図の周りを回り、ホイールで近づく

## テスト

```powershell
.\tools\run-tests.ps1             # dotnet test（純C#層）＋ Unity EditMode ＋ PlayMode
.\tools\run-tests.ps1 -DotNetOnly # Unity を起動せず純C#層だけ
```

開発状況と未解決の問題は [docs/STATUS.md](docs/STATUS.md)。
