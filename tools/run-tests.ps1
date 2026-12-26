# テストをまとめて実行する。
#   .\tools\run-tests.ps1            … dotnet test（純C#層）＋ Unity EditMode ＋ PlayMode
#   .\tools\run-tests.ps1 -DotNetOnly … dotnet test だけ（Unity ライセンス不要）
param(
    [switch]$DotNetOnly,
    [string]$UnityExe = "C:\Program Files\Unity\Hub\Editor\6000.6.3f1\Editor\Unity.exe"
)
$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

Write-Host "== dotnet test (Pure) ==" -ForegroundColor Cyan
dotnet test (Join-Path $root "Tests.DotNet\ILW.PureTests.csproj")
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

if ($DotNetOnly) { exit 0 }

New-Item -ItemType Directory -Force (Join-Path $root "Logs") | Out-Null
foreach ($platform in @("EditMode", "PlayMode")) {
    Write-Host "== Unity $platform ==" -ForegroundColor Cyan
    $results = Join-Path $root "Logs\$platform-results.xml"
    $log = Join-Path $root "Logs\$platform.log"
    # Unity は -batchmode でも前面を奪うので、見えないデスクトップで動かす。PlayMode は描画を確かめるテストがあるので -nographics を付けない
    $unityArgs = @("-batchmode", "-projectPath", $root, "-runTests", "-testPlatform", $platform, "-testResults", $results, "-logFile", $log)
    if ($platform -eq "EditMode") { $unityArgs += "-nographics" }
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot "run-hidden.ps1") 3600 $UnityExe @unityArgs
    $code = $LASTEXITCODE
    if ($code -ne 0) {
        Write-Host "Unity $platform テスト失敗 (exit $code)。ログ: $log / 結果: $results" -ForegroundColor Red
        exit $code
    }
    Write-Host "Unity $platform 成功。結果: $results" -ForegroundColor Green
}
