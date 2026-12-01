#!/bin/bash
# 跑一次 Unity 批次指令並摘出錯誤：Tools/unity_batch.sh 日誌名 [Unity 參數…]
P="$(cd "$(dirname "$0")/.." && pwd)"
VERSION=$(awk '/^m_EditorVersion:/ {print $2}' "$P/ProjectSettings/ProjectVersion.txt")
UNITY=${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/$VERSION/Unity.app/Contents/MacOS/Unity}
LOG="$P/Logs/$1.log"; shift
mkdir -p "$P/Logs"
"$UNITY" -batchmode -projectPath "$P" -logFile "$LOG" "$@"
CODE=$?
grep -E "error CS|warning CS0(108|114|162|168|219|414)|MO_|Exception|Shader error" "$LOG" | grep -v "^UnityEngine\." | head -80
echo "exit $CODE"
exit $CODE
