#!/bin/bash
# 앱 자동 검증: 앱을 띄워 기능 전체와 무작위 입력을 확인하고(1단계), 같은 데이터 폴더로 다시 켜서 복원을 확인한다(2단계).
#   bash native/tests/selftest.sh <WebPad.exe 경로> <작업 폴더(비어 있어도 되는 임시 폴더)>
# 씨앗·횟수는 WEBPAD_SEED, WEBPAD_FUZZ 로 바꾼다. 결과 글은 <작업 폴더>/selftest-1.txt, selftest-2.txt
EXE="$1"; WORK="$2"
[ -x "$EXE" ] || { echo "exe 가 없어요: $EXE"; exit 2; }
HERE=$(cd "$(dirname "$0")" && pwd)
export WEBPAD_REPO=$(cygpath -w "$HERE/../..")
rm -rf "$WORK/st"; mkdir -p "$WORK/st"; WW=$(cygpath -w "$WORK")
RC=0
run() {  # run <단계> <제한 시간(초)>
  timeout "$2" "$EXE" --data "$WW\\st" --selftest "$WW\\selftest-$1.txt"; local rc=$?
  local out="$WORK/selftest-$1.txt"
  if [ ! -f "$out" ]; then echo "$1단계: 결과 파일이 없어요 (종료 코드 $rc)"; RC=1; return; fi
  grep -a "^실패" "$out" | cut -c1-1500
  local res; res=$(grep -a "^결과" "$out" | tail -1)
  echo "$1단계 (종료 코드 $rc): ${res:-결과 줄 없음}"
  [ "$rc" = "0" ] && echo "$res" | grep -q "실패 0$" || RC=1
}
run 1 900
run 2 300
exit $RC
