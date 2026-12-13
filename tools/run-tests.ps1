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
    $p = Start-Process -FilePath $UnityExe -Wait -PassThru -ArgumentList @(
        "-batchmode", "-nographics", "-projectPath", "`"$root`"",
        "-runTests", "-testPlatform", $platform,
        "-testResults", "`"$results`"", "-logFile", "`"$log`"")
    if ($p.ExitCode -ne 0) {
        Write-Host "Unity $platform テスト失敗 (exit $($p.ExitCode))。ログ: $log / 結果: $results" -ForegroundColor Red
        exit $p.ExitCode
    }
    Write-Host "Unity $platform 成功。結果: $results" -ForegroundColor Green
}
