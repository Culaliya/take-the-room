#!/bin/bash
# 建置：Tools/build.sh webgl|mac|win|ios|iossim [...]（iossim＝模擬器用 Xcode 專案）   成品在 Builds/<平台>（可用 MO_BUILD_ROOT 指定）
set -eu
P="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${MO_BUILD_ROOT:-$P/Builds}"
if [ -L "$OUT" ] && [ ! -d "$OUT" ]; then echo "build volume missing" >&2; exit 3; fi
for T in "$@"; do
  SIM=""; UT="$T"
  # -buildTarget：讓 Unity 以目標平台啟動。否則 URP 會用「上一個平台」的品質設定決定剝除哪些資源
  # （2026-11-25：iOS 之後直接建 Mac，SSAO／後製著色器被剝掉，畫面全黑）
  case "$T" in webgl) D=WebGL; BT=WebGL;; mac) D=macOS; BT=OSXUniversal;; win) D=Windows; BT=Win64;; ios) D=iOS; BT=iOS;; iossim) D=iOS_Sim; UT=ios; BT=iOS; SIM="-moSim 1";; *) echo "unknown $T"; exit 2;; esac
  "$P/Tools/unity_batch.sh" "build_$T" -buildTarget "$BT" -executeMethod MoveOut.EditorTools.BuildPipe.Cli -moTarget "$UT" -moOut "$OUT/$D" -quit ${MO_EXTRA:-} $SIM
  grep -q "MO_BUILD target=$UT result=Succeeded" "$P/Logs/build_$T.log" || { echo "BUILD_FAILED $T"; exit 1; }
done
