#!/bin/bash
# 사고 상황 각본: 강제 종료, 깨진 임시 저장 목록, 여러 개를 한꺼번에 실행, 잠긴 데이터 폴더, 예전 구성 파일.
# 앱을 실제로 켜고 끄면서 바깥에서 결과를 확인한다.
#   bash native/tests/scenarios.sh <WebPad.exe 경로> <작업 폴더(비어 있어도 되는 임시 폴더)>
EXE="$1"; WORK="$2"
[ -x "$EXE" ] || { echo "exe 가 없어요: $EXE"; exit 2; }
mkdir -p "$WORK"; WW=$(cygpath -w "$WORK")
# 같은 작업 폴더로 다시 돌려도 앞 실행의 탭이 섞이지 않게, 이 각본이 만드는 것만 지운다
for k in k1 k2 k3 k4 k5 m1 o1 l1; do rm -rf "$WORK/$k" "$WORK/$k"-*.txt; done; rm -rf "$WORK/m1f"
PASS=0; FAIL=0
ok()   { PASS=$((PASS+1)); echo "통과  $1"; }
bad()  { FAIL=$((FAIL+1)); echo "실패  $1  →  $2"; }
chk()  { if [ "$2" = "1" ]; then ok "$1"; else bad "$1" "$3"; fi; }
has()  { grep -qF -- "$2" "$1" && echo 1 || echo 0; }
fresh() { rm -rf "$WORK/$1"; mkdir -p "$WORK/$1"; printf '{"updAuto":false}' > "$WORK/$1/settings.json"; }
dump()  { WEBPAD_SCENARIO=dump timeout 60 "$EXE" --data "$WW\\$1" --selftest "$WW\\$1-$2.txt"; }
pidof_data() { powershell -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='WebPad.exe'\" | Where-Object { \$_.CommandLine -like '*\\$1*' } | ForEach-Object { \$_.ProcessId }" | tr -d '\r'; }
killdata() { for p in $(pidof_data "$1"); do taskkill //F //PID $p >/dev/null 2>&1; done; }

echo "[1] 글을 치고 2.5초 뒤 강제 종료 → 다시 켜기"
fresh k1
WEBPAD_SCENARIO=hold "$EXE" --data "$WW\\k1" --selftest "$WW\\k1-hold.txt" &
for i in $(seq 1 100); do [ -f "$WORK/k1/hold.ready" ] && break; sleep 0.2; done
chk "글을 친 상태까지 감" "$([ -f "$WORK/k1/hold.ready" ] && echo 1 || echo 0)" "준비 안 됨"
sleep 2.5
killdata k1; sleep 0.7
dump k1 after
chk "강제 종료 뒤: 저장 안 한 새 문서의 글이 돌아옴" "$(has "$WORK/k1-after.txt" 'TAB|메모|file=0|dirty=1|utf-8|강제 종료 전에 친 글 😀\r\n둘째 줄')" "$(cat "$WORK/k1-after.txt" 2>/dev/null)"
chk "강제 종료 뒤: 파일 탭의 저장 안 한 글이 돌아옴" "$(has "$WORK/k1-after.txt" 'TAB|hold-file.txt|file=1|dirty=1|utf-8|디스크 내용\r\n저장 안 한 추가분')" "$(cat "$WORK/k1-after.txt" 2>/dev/null)"
chk "디스크의 파일은 그대로" "$([ "$(cat "$WORK/k1/hold-file.txt")" = "$(printf '디스크 내용\r\n')" ] && echo 1 || echo 0)" "$(cat "$WORK/k1/hold-file.txt")"
chk "오류 기록 없음" "$(has "$WORK/k1-after.txt" 'LOG|0')" "$(grep LOG "$WORK/k1-after.txt")"

echo "[2] 임시 저장 목록(index.json)이 0바이트가 됨 → 바로 전 목록으로"
cp -r "$WORK/k1" "$WORK/k2"; : > "$WORK/k2/session/index.json"
dump k2 after
chk "목록이 0바이트여도 새 문서 글이 돌아옴" "$(has "$WORK/k2-after.txt" '강제 종료 전에 친 글 😀\r\n둘째 줄')" "$(cat "$WORK/k2-after.txt" 2>/dev/null)"
chk "목록이 0바이트여도 파일 탭의 저장 안 한 글이 돌아옴" "$(has "$WORK/k2-after.txt" '디스크 내용\r\n저장 안 한 추가분')" "$(cat "$WORK/k2-after.txt" 2>/dev/null)"

echo "[3] 목록과 예비 목록이 모두 깨짐 → 남은 글 파일만으로 복구"
cp -r "$WORK/k1" "$WORK/k3"; printf '{"active":1,"docs":[{"id":1,"pa' > "$WORK/k3/session/index.json"; printf 'xx' > "$WORK/k3/session/index.json.bak"
dump k3 after
chk "목록이 다 깨져도 새 문서 글이 \"복구된 글\" 탭으로 돌아옴" "$(grep -F '복구된 글' "$WORK/k3-after.txt" | grep -qF '강제 종료 전에 친 글 😀\r\n둘째 줄' && echo 1 || echo 0)" "$(cat "$WORK/k3-after.txt" 2>/dev/null)"
chk "목록이 다 깨져도 파일 탭의 저장 안 한 글이 돌아옴" "$(has "$WORK/k3-after.txt" '디스크 내용\r\n저장 안 한 추가분')" "$(cat "$WORK/k3-after.txt" 2>/dev/null)"
dump k3 again
chk "복구한 탭은 다음에 켜도 그대로 (글이 두 번 생기지 않음)" "$([ "$(grep -c '강제 종료 전에 친 글' "$WORK/k3-again.txt")" = "1" ] && echo 1 || echo 0)" "$(cat "$WORK/k3-again.txt" 2>/dev/null)"

echo "[4] 목록 파일이 아예 없음 → 남은 글 파일로 복구"
cp -r "$WORK/k1" "$WORK/k4"; rm -f "$WORK/k4/session/index.json" "$WORK/k4/session/index.json.bak"
dump k4 after
chk "목록이 없어도 남은 글이 돌아옴" "$(has "$WORK/k4-after.txt" '강제 종료 전에 친 글 😀\r\n둘째 줄')" "$(cat "$WORK/k4-after.txt" 2>/dev/null)"

echo "[5] 글 파일 하나가 사라짐 → 나머지 탭은 그대로"
cp -r "$WORK/k1" "$WORK/k5"; rm -f "$WORK/k5/session/1.txt"
dump k5 after
chk "글 파일 하나가 없어도 다른 탭은 돌아오고 죽지 않음" "$(has "$WORK/k5-after.txt" '디스크 내용\r\n저장 안 한 추가분')" "$(cat "$WORK/k5-after.txt" 2>/dev/null)"

echo "[6] 파일 4개를 한꺼번에 실행 (탐색기에서 여러 개 골라 열기)"
fresh m1; mkdir -p "$WORK/m1f"
for n in a b c d; do printf "파일 $n" > "$WORK/m1f/$n.txt"; done
for n in a b c d; do "$EXE" --data "$WW\\m1" "$WW\\m1f\\$n.txt" & done
sleep 7
N=$(pidof_data m1 | wc -w)
chk "창은 하나만 남음" "$([ "$N" = "1" ] && echo 1 || echo 0)" "프로세스 $N 개"
IDX="$WORK/m1/session/index.json"
ALL=1; for n in a b c d; do grep -qF "m1f\\\\$n.txt" "$IDX" 2>/dev/null || ALL=0; done
chk "네 파일이 모두 탭으로 열림" "$ALL" "$(cat "$IDX" 2>/dev/null | cut -c1-600)"
chk "넘겨받은 쪽지가 남아 있지 않음" "$([ -z "$(ls "$WORK/m1/inbox" 2>/dev/null)" ] && echo 1 || echo 0)" "$(ls "$WORK/m1/inbox" 2>/dev/null)"
# 켜진 뒤에 하나 더
printf "파일 e" > "$WORK/m1f/e.txt"; "$EXE" --data "$WW\\m1" "$WW\\m1f\\e.txt"; sleep 2.5
chk "켜진 뒤에 넘긴 파일도 열림" "$(grep -qF 'm1f\\e.txt' "$IDX" && echo 1 || echo 0)" "$(cat "$IDX" | cut -c1-600)"
# 정상 종료(창 닫기)
for p in $(pidof_data m1); do taskkill //PID $p >/dev/null 2>&1; done
for i in $(seq 1 40); do [ -z "$(pidof_data m1)" ] && break; sleep 0.25; done
chk "창을 닫으면 프로세스가 끝남" "$([ -z "$(pidof_data m1)" ] && echo 1 || echo 0)" "아직 떠 있음"
killdata m1
chk "끝난 뒤 잠금 파일이 남지 않음" "$([ ! -e "$WORK/m1/lock" ] && echo 1 || echo 0)" "lock 남음"
dump m1 after
chk "다시 켜면 다섯 탭이 그대로" "$([ "$(grep -c '^TAB|' "$WORK/m1-after.txt")" = "5" ] && echo 1 || echo 0)" "$(cat "$WORK/m1-after.txt" 2>/dev/null)"

echo "[7] 예전 방식으로 풀려 있던 구성 파일(깨진 DLL) → 무시하고 새로 풀어 씀"
fresh o1; mkdir -p "$WORK/o1/lib/runtimes/win-x64/native"
printf 'garbage' > "$WORK/o1/lib/Scintilla.NET.dll"; printf 'garbage' > "$WORK/o1/lib/runtimes/win-x64/native/Scintilla.dll"
dump o1 after
chk "깨진 예전 구성 파일이 있어도 켜짐" "$(has "$WORK/o1-after.txt" 'TAB|')" "$(cat "$WORK/o1-after.txt" 2>/dev/null)"
chk "예전 구성 파일은 치워짐" "$([ ! -e "$WORK/o1/lib/Scintilla.NET.dll" ] && echo 1 || echo 0)" "$(ls "$WORK/o1/lib")"

echo "[8] 구성 파일을 누가 바꿔 놓음(같은 버전 폴더) → 켤 때 원래 것으로 되돌림"
V=$(ls "$WORK/o1/lib" | head -1)
SZ0=$(stat -c %s "$WORK/o1/lib/$V/Scintilla.NET.dll")
printf 'tampered' > "$WORK/o1/lib/$V/Scintilla.NET.dll"
dump o1 again
SZ1=$(stat -c %s "$WORK/o1/lib/$V/Scintilla.NET.dll")
chk "바뀐 구성 파일을 원래 내용으로 다시 씀" "$([ "$SZ0" = "$SZ1" ] && [ "$(has "$WORK/o1-again.txt" 'TAB|')" = "1" ] && echo 1 || echo 0)" "$SZ0 / $SZ1"

echo "[9] 데이터 폴더를 다른 곳에서 쥐고 있음 → 조용히 같이 쓰지 않고 묻는다"
fresh l1
powershell -NoProfile -Command "\$f=[IO.File]::Open('$WW\\l1\\lock','OpenOrCreate','ReadWrite','None'); Start-Sleep 14; \$f.Close()" &
sleep 2
"$EXE" --data "$WW\\l1" &
sleep 6
T=$(powershell -NoProfile -Command "Get-CimInstance Win32_Process -Filter \"Name='WebPad.exe'\" | Where-Object { \$_.CommandLine -like '*\\l1*' } | ForEach-Object { (Get-Process -Id \$_.ProcessId).MainWindowTitle }" | tr -d '\r')
chk "잠긴 폴더에서는 편집 창 대신 확인 창이 뜸 (목록 파일을 만들지 않음)" "$([ ! -e "$WORK/l1/session/index.json" ] && [ -n "$(pidof_data l1)" ] && echo 1 || echo 0)" "창 제목 [$T] index $(ls "$WORK/l1/session" 2>/dev/null)"
killdata l1
wait 2>/dev/null

echo
echo "결과: 통과 $PASS · 실패 $FAIL"
[ "$FAIL" = "0" ]
