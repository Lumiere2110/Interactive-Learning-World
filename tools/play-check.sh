#!/usr/bin/env bash
# Windows版をビルドし、自動撮影で見た目を確認する（Git Bash 用）。画像は Logs/shots（変えるなら SHOTS=フォルダ）。--skip-build で撮影だけ。
# 残りの引数はゲームへ渡す。例：tools/play-check.sh --skip-build -ilw-autoshot-part em
# ビルドもゲームも見えないデスクトップで動く（run-hidden.ps1）ので、画面もマウスも奪わない。
set -u; cd "$(dirname "$0")/.."; ROOT="$(pwd -W)"; mkdir -p Logs
U="${UNITY:-/c/Program Files/Unity/Hub/Editor/6000.6.3f1/Editor/Unity.exe}"; SHOTS="${SHOTS:-$ROOT/Logs/shots}"
if [ "${1:-}" = "--skip-build" ]; then shift; else
  powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-hidden.ps1 1800 "$U" -batchmode -quit -projectPath "$ROOT" -logFile "$ROOT/Logs/build.log" -executeMethod ILW.EditorTools.ProjectSetup.SetupAndBuildWindows >/dev/null; code=$?
  grep -E "error CS|Shader error|^\[ILW\]" Logs/build.log | sort -u | head -40; echo "build exit $code"; [ $code = 0 ] || exit $code
fi
mkdir -p "$SHOTS"; rm -f "$SHOTS"/*.png
powershell -NoProfile -ExecutionPolicy Bypass -File tools/run-hidden.ps1 "${LIMIT:-900}" Builds/Windows/InteractiveLearningWorld.exe -screen-width 1600 -screen-height 900 -screen-fullscreen 0 -logFile "$SHOTS/play.log" -ilw-autoshot "$SHOTS" "$@" >/dev/null; code=$?
grep -E "Exception|^\[ILW\] AutoShot: [^/]*(無い|なかった|ない|開けない)" "$SHOTS/play.log" | sort -u | head -20; echo "play exit $code / 画像 $(ls "$SHOTS" | grep -c '\.png$') 枚"; exit $code
