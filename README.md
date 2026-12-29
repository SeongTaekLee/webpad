# 웹패드 (WebPad)

Notepad++를 쓸 수 없는 보안 환경을 위한 가벼운 코드 편집기예요. 설치가 필요 없어요.

세 가지 형태가 있어요. [Releases](https://github.com/SeongTaekLee/webpad/releases/latest)에서 받으세요.

| 형태 | 쓰는 법 | 이럴 때 |
|---|---|---|
| **`WebPad.zip`** (안에 WebPad.exe 하나) | 압축을 풀고 `WebPad.exe`를 아무 폴더에 두고 실행해요. 데이터는 exe 옆 `WebPad_data`에 저장돼요. | 기본. 2.0부터 브라우저 엔진 없이 도는 네이티브 프로그램이라 가볍고 빨라요 |
| **`webpad.html`** (파일 하나, 1.5MB) | 더블클릭하면 엣지/크롬에서 열려요. 인터넷이 필요 없어요. | exe 실행이 막힌 PC. 1.4.7에서 멈춘 판이에요 (새 기능은 exe에만 들어가요) |
| **웹** https://seongtaeklee.github.io/webpad/ | 접속하거나 "앱으로 설치" | 인터넷이 되는 PC. 마찬가지로 1.4.7이에요 |

### 1.x exe에서 2.0으로 올릴 때

2.0은 편집기를 통째로 새로 만든 판이에요(C# + Scintilla, Notepad++와 같은 편집 엔진). 1.x에서 **열어 두었던 탭, 저장하지 않은 글, 설정(테마·글꼴·단축키)은 2.0으로 넘어오지 않아요.** 디스크에 저장한 파일은 그대로예요.

- 올리기 전에 저장하지 않은 탭을 파일로 저장해 두세요.
- 이미 올렸다면: [1.4.7](https://github.com/SeongTaekLee/webpad/releases/tag/v1.4.7)의 exe를 받아 `WebPad147.exe`처럼 다른 이름으로 같은 폴더에 두고 실행하면 예전 탭이 그대로 보여요. 저장한 뒤 지우면 돼요.

### 받을 때 "위험한 파일" 경고가 뜨면

exe에 코드 서명이 없어서 브라우저와 윈도우가 처음 보는 파일로 취급해요. 바이러스가 아니고, 아래 "빌드"대로 소스를 그대로 빌드한 파일이에요. 그래서 exe를 zip으로 싸서 배포해요.

| 어디서 | 어떻게 |
|---|---|
| **크롬** 다운로드 표시줄에 "일반적으로 다운로드되지 않는 파일" | 다운로드 목록(Ctrl+J)에서 해당 항목의 **⋯ → 보관** (또는 "위험한 파일 보관") |
| **엣지** "안전하지 않은 다운로드" | 다운로드 항목에 마우스를 올리고 **⋯ → 유지 → 그래도 유지** |
| **실행할 때** "Windows의 PC 보호" (SmartScreen) | **추가 정보 → 실행**. 한 번만 누르면 다음부터 안 떠요 |
| 회사 정책으로 exe 자체가 막힘 | `webpad.html`을 쓰세요. 1.4.7에서 멈춘 판이라 그 뒤에 exe에 들어간 기능과 고친 점은 없어요 |

경고가 아예 안 뜨게 하려면 코드 서명 인증서가 필요해요. 오픈소스용 무료 서명(SignPath) 신청을 검토 중이에요.

### 보안

- 웹 판과 `webpad.html`은 외부로 나가는 통신이 없어요. CSP(`connect-src`)를 넣어서 브라우저가 외부 요청을 막아요. `webpad.html`은 `default-src 'none'`이라 파일 밖의 어떤 것도 불러오지 않아요.
- exe만 하루에 한 번 GitHub에서 최신 버전 번호를 확인해요 (`github.com/SeongTaekLee/webpad/releases/latest` 주소 하나만 열고, 문서 내용·파일 이름은 보내지 않아요). 설정의 "새 버전 자동 확인"을 끄면 이것도 하지 않아요.
- 문서 내용과 임시 저장은 그 PC 안에만 있어요. exe는 `WebPad_data` 폴더에, 웹 판과 `webpad.html`은 브라우저 저장소에 둬요.
- exe(2.0)는 브라우저 엔진을 쓰지 않아요. 통신은 위의 버전 확인과, 업데이트 버튼을 눌렀을 때 GitHub에서 새 exe를 받는 것뿐이에요. 소스(`native/src`)를 그대로 다시 빌드할 수 있어요.
- 오류 기록(`WebPad_data\errors.log`)에는 문서 내용, 파일 이름, 경로를 남기지 않아요.
- 저장할 때 원본을 먼저 지우지 않아요(임시 파일에 쓴 뒤 바꿔치기). 다른 프로그램이 그사이 고친 파일, 인코딩으로 쓸 수 없는 글자, 깨진 채로 읽힌 파일은 덮어쓰기 전에 물어봐요.
- 브라우저(html/웹)에서는 `C:\`나 사용자 폴더 전체처럼 시스템 파일이 있는 폴더를 브라우저가 열지 못하게 막아요. 그 안의 작업 폴더를 고르세요. exe는 윈도우가 직접 열어서 어디든 열 수 있어요.

## 기능

exe(2.0) 기준이에요. `webpad.html`과 웹 판은 1.4.7이라 일부가 다를 수 있어요.

- 탭 여러 개, 폴더 탐색기(파일 이름 검색, "텍스트만" 필터로 엑셀·PDF·그림처럼 열 수 없는 파일 숨기기, 확장자 필터), 끌어다 놓아 열기
- 문법 색칠: ABAP, SQL, JavaScript/TS, Java/C 계열, Python, JSON, HTML/XML, CSS, Markdown, CSV(열마다 색), INI, YAML, Shell/Batch, 로그
  - 파일 확장자로 자동으로 정해지고, 오른쪽 위 "언어" 메뉴에서 바꿀 수 있어요. Notepad++ 사용자 정의 언어(XML)를 불러올 수 있어요 (설정 → 사용자 언어 불러오기)
- 줄 복제, 삭제, 이동, 추가, 주석 켜기/끄기, 대소문자 변환, 짝 괄호 이동(ABAP은 IF/LOOP/FORM/METHOD 줄에서 짝 END로)
- 북마크(Ctrl+F2, F2/Shift+F2, 줄 번호 Ctrl+클릭), 구조 목록(Ctrl+Shift+O: 함수·메서드·클래스로 바로 이동), 닫은 탭 다시 열기(Ctrl+Shift+T)
- 코드 접기: 줄 번호 옆 ▾ 를 누르거나 Ctrl+Alt+F(현재 블록), Alt+0(모두 접기), Alt+Shift+0(모두 펴기). 들여쓰기 기준이라 ABAP·SQL·XML·JSON·코드 어디서나 돼요. 접힌 줄은 찾기로 가면 저절로 펴지고, 접힌 채 복사하면 숨은 줄까지 복사돼요
- 탭 오른쪽 클릭: 다른 탭·오른쪽 탭·왼쪽 탭·변경 없는 탭 모두 닫기, 경로 복사. 편집기 오른쪽 클릭: 잘라내기·복사·붙여넣기와 줄 편집·공백 삭제·대소문자·정렬 메뉴
- 공백 삭제·대소문자·정렬·변환은 선택한 부분에만 적용돼요. 블록(Alt+드래그)을 잡으면 각 줄의 그 칸에만, 선택이 없으면 문서 전체에 적용돼요
- 열어 둔 파일을 다른 프로그램이 고치면 자동으로 다시 불러와요. 편집 중이던 탭이면 어떻게 할지 물어봐요.
- 변환 도구: Base64, URL, HTML 이스케이프, 유니코드 이스케이프(\uXXXX), JSON 문자열, 유닉스 시간 → 날짜 (선택한 부분 또는 문서 전체)
- 블록(세로) 편집: Alt+드래그, Alt+Shift+방향키. 블록을 잡은 채 End를 누르면 커서들이 줄마다 자기 줄 끝으로, Home은 줄 시작으로 가요. Shift+End·Shift+Home은 거기까지 선택해요 (Alt를 누른 채여도 동작)
- 시작/끝/양쪽 공백 삭제, 줄 정렬, 중복 줄 제거, 빈 줄 제거, 탭→공백
- 찾기/바꾸기: 대소문자, 단어 단위, 확장 모드(`\n` `\t` `\0` `\x41` ` `), 정규식(`$1` 그룹). 입력하는 대로 첫 일치로 이동하고, 스크롤 막대 옆에 일치 위치 눈금이 찍혀요
  - 모두 찾기(결과 목록, F4/Shift+F4로 이동, 일치 줄 북마크), 폴더에서 찾기(Ctrl+Shift+F: 열어 둔 폴더의 모든 파일, 파일 형식 필터)
- 자동 완성(Ctrl+Space를 눌렀을 때만: 문서 단어 + 문법 키워드), 짝 괄호 강조, 열 편집(Alt+C: 숫자·글자 채우기), 공백·탭·줄 끝 표시, 최근 파일
- 저장 옵션: 줄 끝 공백 제거, 마지막 줄 바꿈 넣기
- 두 탭 비교: 나란히 보기, 줄 안의 바뀐 글자 표시, 공백 무시
- 자동 포맷(Ctrl+Alt+Shift+F, 문법에 맞게): ABAP Pretty Printer(블록 들여쓰기 2칸, 키워드 대문자·나머지 소문자, 이어지는 줄은 상대 위치 유지), SQL 강 정렬(SELECT 끝에 절 키워드 오른쪽 맞춤, 열마다 줄 앞 쉼표, 하위 질의 들여쓰기, 줄 끝 주석 정렬), XML 정리·압축·검사. 선택한 부분만 정리할 수도 있어요
- exe는 새 버전이 나오면 오른쪽 아래에 "새 버전 x.y.z · 업데이트"가 떠요. 누르면 새 exe를 받아 바꾸고 다시 켜요 (열어 둔 탭과 저장하지 않은 글은 그대로 돌아와요). 설정의 "업데이트 확인"으로 바로 확인할 수도 있어요. exe를 바꿀 수 없는 폴더에 있으면 받기 페이지에서 직접 받으세요.
- 오른쪽 아래에 버전이 보여요. 누르면 지금 화면 상태와 오류 기록을 볼 수 있어요 (화면이 이상할 때 복사해서 보내 주세요. 문서 내용과 파일 이름은 들어가지 않아요)
- JSON 정리, 압축, 키 정렬, 검사(오류 위치로 이동), CSV 표 편집(칸을 끌거나 Shift+클릭, 행 번호·열 머리글 클릭, Ctrl+A 로 범위를 골라 복사·잘라내기·Delete. 엑셀과 범위째 복사·붙여넣기가 돼요)
- 상태 표시줄: 줄·칸, 선택 글자 수, 줄바꿈(CRLF/LF), 인코딩(UTF-8, UTF-8 BOM, EUC-KR, UTF-16), 문법(언어). 문법은 오른쪽 위 "언어" 메뉴에서도 골라요
- 메뉴 옆 바로가기 버튼: 탐색기(📁), 새 문서, 저장, 찾기. 창이 좁으면 숨어요
- 임시 저장: 저장하지 않은 내용도 1초마다 보관해요. 다시 열면 탭이 그대로 돌아와요. 파일 자동 저장도 켤 수 있어요.
- 대용량 파일: Notepad++와 같은 편집 엔진이 파일 전체를 다뤄요. 수천 줄 파일에서도 한글이 바로 쳐지고, 20만 줄 로그도 편집할 수 있어요.
- 화면 배율(125%·150% 등)에 맞춰 버튼과 창 크기가 커져요. 배율이 서로 다른 모니터를 함께 쓰면 주 모니터가 아닌 쪽에서는 글자가 조금 흐릴 수 있어요.
- Ctrl+휠로 글꼴 크기를 바꿔요. 단축키는 설정 → 단축키에서 바꿀 수 있어요(기본값은 Notepad++와 같아요).

## 빌드

exe(2.0)는 `native/src`에 있고, 윈도우에 기본으로 있는 C# 컴파일러로 만들어요 (별도 SDK 없음).

```
native\get-scintilla.cmd    (Scintilla5.NET 받기, 한 번만)
native\get-d2coding.cmd     (D2Coding 글꼴 받기, 한 번만)
native\build.cmd            (dist\WebPad.exe 와 배포용 dist\WebPad.zip 생성)
```

검증:

```
native\tests\run-texttools.cmd   (변환·포맷터: 원본 JS 결과와 비교)
native\tests\run-lexer.cmd       (문법 색칠: 원본 JS 와 글자 단위 비교)
native\tests\run-controls.cmd    (CSV 표, 비교 화면)
bash native/tests/selftest.sh <exe> <임시 폴더>             (앱을 띄워 기능 전체 + 무작위 입력, 이어서 껐다 켠 뒤 복원. WEBPAD_SEED, WEBPAD_FUZZ 로 씨앗·횟수, WEBPAD_DPI=144 로 화면 배율 150% 흉내)
bash native/tests/scenarios.sh <exe> <임시 폴더>            (강제 종료, 깨진 임시 저장 목록, 여러 개 동시에 실행)
powershell -File native\tests\realinput.ps1 <exe> <임시 폴더>   (진짜 키보드·마우스: 한글 조합, Alt+끌기)
```

웹 판(1.4.7)은 `index.html` 파일 하나와 `fonts/`로 되어 있어요. 네이티브 판의 검증이 이 파일의 동작을 기준으로 삼아요. 예전 WebView2 exe 소스는 `launcher/`에 남아 있어요. CI는 네이티브 exe만 만들고 위 검증을 돌려요(진짜 키보드·마우스 검증은 빼고). `launcher\build.cmd`는 예전 exe를 `dist\WebPad.exe`에 만들어 네이티브 exe를 덮어쓰니, 예전 판이 필요할 때만 쓰세요.

```
node tools\test-format.js   (ABAP·SQL·XML 포맷터 회귀 테스트: tests\format 의 입력과 기대 출력 비교. index.html 과 WebPad.cs 의 버전이 같은지도 확인)
node tools\build-single.js  (dist\webpad.html: 글꼴까지 넣은 파일 하나)
launcher\get-webview2.cmd   (WebView2 SDK 받기, 한 번만)
launcher\build.cmd          (dist\WebPad.exe 와 배포용 dist\WebPad.zip 생성)
```

## 사용한 것

- 글꼴(2.0 실행 파일): [D2Coding](https://github.com/naver/d2-coding-font) 1.4.0 보통 굵기 (NAVER, SIL Open Font License 1.1). exe 안에 들어 있고, 라이선스 글은 글꼴과 함께 `WebPad_data\lib\<버전>\fonts`에 풀려요. PC에 D2Coding이 없으면 웹패드가 켜져 있는 동안만 올려서 쓰고(그동안 다른 프로그램의 글꼴 목록에도 보일 수 있어요), 끄면 내려요. PC에 설치하지는 않아요.
- 글꼴(웹 판): [나눔고딕코딩](https://github.com/google/fonts/tree/main/ofl/nanumgothiccoding) (SIL Open Font License, `fonts/OFL.txt`)
- ABAP 키워드: [Notepad++ userDefinedLanguages](https://github.com/notepad-plus-plus/userDefinedLanguages)의 ABAP 정의 3종을 합쳤어요
- 실행 파일(2.0): [Scintilla5.NET](https://www.nuget.org/packages/Scintilla5.NET) (MIT) 와 그 안의 [Scintilla·Lexilla](https://www.scintilla.org/) (Historical Permission Notice and Disclaimer)
- 실행 파일(1.x): [Microsoft WebView2 SDK](https://www.nuget.org/packages/Microsoft.Web.WebView2)
