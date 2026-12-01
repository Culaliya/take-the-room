#!/bin/bash
# 自動通關＋截圖：Tools/run_qa.sh [輪次名]
# 截圖寫進受管 QA 根目錄（HelionQAGuard id taketheroom），
# 每輪前後 prune、begin/finish，不 rm -rf 同名輸出。需要先有 QA 版（MO_EXTRA="-moQA 1" Tools/build.sh mac）。
set -u
P="$(cd "$(dirname "$0")/.." && pwd)"
RUN="$(basename "${1:-auto-$(date +%m%d-%H%M)}")"
GUARD="${HELION_QA_GUARD:-$HOME/Developer/HelionQAGuard/qa_retention.py}"
GUARD_ID="${QA_GUARD_ID:-taketheroom}"
BUILD_DIR="${MO_BUILD_ROOT:-$P/Builds}"
APP="$BUILD_DIR/macOS/TakeTheRoom.app/Contents/MacOS/退租時請把房間帶走"
[ -x "$APP" ] || APP="$(ls "$BUILD_DIR"/macOS/TakeTheRoom.app/Contents/MacOS/* 2>/dev/null | head -1)"
[ -x "$APP" ] || { echo "build missing" >&2; exit 3; }
python3 "$GUARD" prune --project "$GUARD_ID" --apply >/dev/null || echo "QA pruning deferred; protected outputs retained" >&2
OUT="$(python3 "$GUARD" begin --project "$GUARD_ID" --run "$RUN" --owner-pid "$$")" || { echo "QA run refused by retention guard" >&2; exit 3; }
echo "QA output: $OUT"
LOG="$OUT/player.log"
"$APP" -screen-fullscreen 0 -screen-width 1600 -screen-height 900 --qa-auto --qa-shots "$OUT" -logFile "$LOG" &
PID=$!
for i in $(seq 1 ${QA_LIMIT:-420}); do sleep 1; grep -q "MO_QA_DONE" "$LOG" 2>/dev/null && break; kill -0 $PID 2>/dev/null || break; done
sleep 2; kill $PID 2>/dev/null
grep -q "MO_QA_DONE fails=0" "$LOG" 2>/dev/null; CODE=$?
EXC=$(grep -c -E "Exception|required resources" "$LOG" 2>/dev/null)
[ "$CODE" -eq 0 ] && [ "${EXC:-0}" -gt 0 ] && CODE=4
python3 "$GUARD" finish --project "$GUARD_ID" --run "$(basename "$OUT")" --owner-pid "$$" --exit-code "$CODE" >/dev/null || echo "could not close the QA run" >&2
python3 "$GUARD" prune --project "$GUARD_ID" --apply >/dev/null || echo "QA pruning deferred; protected outputs retained" >&2
grep -E "MO_QA|MO_SAY|Exception|NullReference|MO_RECEIPT" -A0 "$LOG" | grep -v "MO_QA ok" | tail -n 80
echo "--- ok: $(grep -c 'MO_QA ok' "$LOG")  exceptions: ${EXC:-0}  shots: $(ls "$OUT" | grep -c png)  (exit $CODE, $OUT)"
exit $CODE
