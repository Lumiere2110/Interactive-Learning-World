# Interactive Learning World

数学・物理・情報・工学の教材を、3D の研究施設を歩き回りながら **操作・観察して学ぶ** Unity 製の学習シミュレーターです。

- エンジン：Unity 6（6000.6.3f1）
- 方針：教材提供型（教材の内容・計算・解説は開発者が設計し、プレイヤーはパラメータを操作して学ぶ）
- 最初の教材：集合と二項関係

## 状態

S3（集合・二項関係・性質判定・閉包・同値類・半順序の計算エンジン）まで。設計書は [docs/DESIGN.md](docs/DESIGN.md) を参照してください。

## テスト

```powershell
.\tools\run-tests.ps1             # dotnet test（純C#層）＋ Unity EditMode
.\tools\run-tests.ps1 -DotNetOnly # Unity を起動せず純C#層だけ
```

開発状況と未解決の問題は [docs/STATUS.md](docs/STATUS.md)。
