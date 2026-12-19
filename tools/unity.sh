#!/usr/bin/env bash
# 사용법: tools/unity.sh <메서드 이름>   예) tools/unity.sh ProjectSetup.Apply
#         tools/unity.sh test           EditMode 테스트 실행
#         tools/unity.sh playtest       PlayMode 테스트 실행(장면을 실제로 재생)
#         tools/unity.sh Capture.Scene  화면 저장(그래픽 장치를 켜고 실행)
set -u
UNITY="${UNITY_PATH:-/Applications/Unity/Hub/Editor/6000.4.3f1/Unity.app/Contents/MacOS/Unity}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
LOG="$ROOT/Logs/unity-batch.log"
platform=EditMode
[ "${1:-}" = "playtest" ] && platform=PlayMode
RESULT="$ROOT/Logs/$(echo "$platform" | tr '[:upper:]' '[:lower:]')-results.xml"

if [ $# -lt 1 ]; then
  echo "사용법: tools/unity.sh <메서드 이름 | test | playtest>"
  exit 2
fi
if [ ! -x "$UNITY" ]; then
  echo "Unity 실행 파일을 찾을 수 없습니다: $UNITY"
  exit 2
fi

# 다른 Unity 프로세스가 이 프로젝트를 열고 있는지 확인한다. 프로세스는 절대 종료하지 않는다.
if pgrep -f "Unity.app/Contents/MacOS/Unity .*-projectPath $ROOT" >/dev/null 2>&1 \
   || pgrep -f "Unity.app/Contents/MacOS/Unity .*-projectpath $ROOT" >/dev/null 2>&1 \
   || { [ -f "$ROOT/Temp/UnityLockfile" ] && lsof "$ROOT/Temp/UnityLockfile" >/dev/null 2>&1; }; then
  echo "이 프로젝트가 이미 다른 Unity에서 열려 있습니다. Unity를 닫은 뒤 다시 실행하세요."
  exit 3
fi

mkdir -p "$ROOT/Logs"
rm -f "$LOG" "$RESULT"

if [ "$1" = "test" ] || [ "$1" = "playtest" ]; then
  "$UNITY" -batchmode -nographics -projectPath "$ROOT" -runTests -testPlatform "$platform" \
    -testResults "$RESULT" -logFile "$LOG"
  code=$?
  grep -E "error CS|Exception|\[MK\]" "$LOG" | grep -v "Exceptions\.json" || true
  if [ -f "$RESULT" ]; then
    passed=$(grep -o '<test-run [^>]*' "$RESULT" | grep -o ' passed="[0-9]*"' | grep -o '[0-9]*')
    failed=$(grep -o '<test-run [^>]*' "$RESULT" | grep -o ' failed="[0-9]*"' | grep -o '[0-9]*')
    echo "테스트 통과: ${passed:-0}, 실패: ${failed:-0}"
    [ "${failed:-0}" -gt 0 ] && exit 1
  else
    echo "테스트 결과 파일이 만들어지지 않았습니다. 로그: $LOG"
    [ "$code" -eq 0 ] && code=1
  fi
  exit "$code"
fi

# 화면을 그려야 하는 Capture 메서드만 그래픽 장치를 켠다.
graphics="-nographics"
case "$1" in Capture.*) graphics="" ;; esac

"$UNITY" -batchmode $graphics -quit -projectPath "$ROOT" -executeMethod "MiniKingdom.EditorTools.$1" -logFile "$LOG"
code=$?
grep -E "error CS|Exception|\[MK\]" "$LOG" | grep -v "Exceptions\.json" || true
exit "$code"
