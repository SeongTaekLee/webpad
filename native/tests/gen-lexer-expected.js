// 렉서 비교 시험의 기대값 만들기: index.html 안의 원본 JS 색칠 코드를 그대로 꺼내 말뭉치를 돌리고,
// 글자마다의 토큰 클래스와 줄 상태를 native\tests\out\lexer-expected 에 적는다. C# 쪽(LexerTest.cs)이 이것과 100% 같아야 한다.
//   node native\tests\gen-lexer-expected.js           기대값 만들기
//   node native\tests\gen-lexer-expected.js --words   src\Lexer.cs 의 <words> 구역(문법별 단어 목록)을 index.html 에서 다시 뽑아 넣기
'use strict';
const fs = require('fs');
const path = require('path');

const root = path.join(__dirname, '..', '..');
const html = fs.readFileSync(path.join(root, 'index.html'), 'utf8');

function between(startMark, endMark) {
  const s = html.indexOf(startMark);
  if (s < 0) throw new Error('index.html 에서 찾지 못함: ' + startMark);
  const e = html.indexOf(endMark, s);
  if (e < 0) throw new Error('index.html 에서 찾지 못함: ' + endMark);
  return html.slice(s, e);
}
function line(mark) {
  const s = html.indexOf(mark);
  if (s < 0) throw new Error('index.html 에서 찾지 못함: ' + mark);
  return html.slice(s, html.indexOf('\n', s));
}

// ---- 아주 작은 XML 파서 (importUdl 이 쓰는 DOMParser 대역) ----
function decodeEnt(s) {
  return s.replace(/&(#x[0-9a-fA-F]+|#\d+|amp|lt|gt|quot|apos);/g, function (m, e) {
    if (e[0] === '#') return String.fromCodePoint(e[1] === 'x' ? parseInt(e.slice(2), 16) : parseInt(e.slice(1), 10));
    return { amp: '&', lt: '<', gt: '>', quot: '"', apos: "'" }[e];
  });
}
function El(tag) { this.tag = tag; this.attrs = {}; this.kids = []; }
El.prototype.getAttribute = function (n) { return Object.prototype.hasOwnProperty.call(this.attrs, n) ? this.attrs[n] : null; };
El.prototype.querySelectorAll = function (tag) {
  const out = [];
  (function walk(e) { e.kids.forEach(function (k) { if (k instanceof El) { if (k.tag === tag) out.push(k); walk(k); } }); })(this);
  return out;
};
El.prototype.querySelector = function (tag) { return this.querySelectorAll(tag)[0] || null; };
Object.defineProperty(El.prototype, 'textContent', { get: function () { return this.kids.map(function (k) { return k instanceof El ? k.textContent : k; }).join(''); } });
function parseXml(xml) {
  const doc = new El('#document'), stack = [doc];
  let i = 0;
  try {
    while (i < xml.length) {
      if (xml.startsWith('<!--', i)) { const e = xml.indexOf('-->', i); if (e < 0) throw 0; i = e + 3; continue; }
      if (xml.startsWith('<?', i)) { const e = xml.indexOf('?>', i); if (e < 0) throw 0; i = e + 2; continue; }
      if (xml.startsWith('<![CDATA[', i)) { const e = xml.indexOf(']]>', i); if (e < 0) throw 0; stack[stack.length - 1].kids.push(xml.slice(i + 9, e)); i = e + 3; continue; }
      if (xml.startsWith('<!', i)) { const e = xml.indexOf('>', i); if (e < 0) throw 0; i = e + 1; continue; }
      if (xml.startsWith('</', i)) {
        const e = xml.indexOf('>', i); if (e < 0) throw 0;
        const t = xml.slice(i + 2, e).trim();
        if (stack.length < 2 || stack[stack.length - 1].tag !== t) throw 0;
        stack.pop(); i = e + 1; continue;
      }
      if (xml[i] === '<') {
        const m = /^<([^\s\/>]+)((?:\s+[^\s=\/>]+\s*=\s*(?:"[^"]*"|'[^']*'))*)\s*(\/?)>/.exec(xml.slice(i));
        if (!m) throw 0;
        const el = new El(m[1]);
        const re = /([^\s=\/>]+)\s*=\s*(?:"([^"]*)"|'([^']*)')/g; let a;
        while ((a = re.exec(m[2]))) el.attrs[a[1]] = decodeEnt(a[2] !== undefined ? a[2] : a[3]);
        stack[stack.length - 1].kids.push(el);
        if (!m[3]) stack.push(el);
        i += m[0].length; continue;
      }
      const e = xml.indexOf('<', i), t = xml.slice(i, e < 0 ? xml.length : e);
      if (stack.length === 1 && t.trim()) throw 0;
      stack[stack.length - 1].kids.push(decodeEnt(t)); i += t.length;
    }
    if (stack.length !== 1 || !doc.kids.some(function (k) { return k instanceof El; })) throw 0;
  } catch (e) { return new El('#document'); } // 브라우저는 parsererror 문서를 준다 → UserLang 이 없다
  return doc;
}
function DOMParser() {}
DOMParser.prototype.parseFromString = function (xml) { return parseXml(xml); };
const store = {};
const localStorage = {
  getItem: function (k) { return Object.prototype.hasOwnProperty.call(store, k) ? store[k] : null; },
  setItem: function (k, v) { store[k] = String(v); },
  removeItem: function (k) { delete store[k]; },
};

// ---- 원본 코드 꺼내기 ----
const src = [
  line('var HL_LIMIT='),
  between('function wordSet(', 'function buildLangs('),
  'function buildLangs(){ LANGS={}; loadUdlSpecs().forEach(function(s){ LANGS[s.id]=compileLang(s.id, s); }); Object.keys(SPECS).forEach(function(id){ LANGS[id]=compileLang(id, SPECS[id]); }); }',
  between('function langForName(', '// ================= 색칠'),
  between('var NOHTML=false', '// ================= 인코딩'),
  line('function escRe('),
  between('function detectDelim(', 'function findOpenDoc('),
  between('function importUdl(', "$('udlInput')"),
  'buildLangs();',
  'return { SPECS: SPECS, langs: function(){ return LANGS; }, buildLangs: buildLangs, langForName: langForName, tokenize: tokenize, fastState: fastState, stateEq: stateEq, importUdl: importUdl, detectDelim: detectDelim, HL_LIMIT: HL_LIMIT };',
].join('\n');
const J = new Function('DOMParser', 'localStorage', src)(DOMParser, localStorage);

// ---- --words: Lexer.cs 의 단어 목록 구역 다시 쓰기 ----
if (process.argv.includes('--words')) {
  const csPath = path.join(__dirname, '..', 'src', 'Lexer.cs');
  let cs = fs.readFileSync(csPath, 'utf8');
  const out = [];
  Object.keys(J.SPECS).forEach(function (id) {
    ['kw', 'ty', 'bi'].forEach(function (k) {
      const v = J.SPECS[id][k];
      if (typeof v === 'string') out.push('  const string W_' + id + '_' + k + ' = "' + v.replace(/\\/g, '\\\\').replace(/"/g, '\\"') + '";');
    });
  });
  const a = cs.indexOf('// <words>'), b = cs.indexOf('// </words>');
  if (a < 0 || b < 0) throw new Error('Lexer.cs 에 <words> 구역이 없어요');
  const a2 = cs.indexOf('\n', a) + 1, nl = cs.indexOf('\r\n') >= 0 ? '\r\n' : '\n';
  cs = cs.slice(0, a2) + out.join(nl) + nl + '  ' + cs.slice(b);
  fs.writeFileSync(csPath, cs);
  console.log('Lexer.cs 단어 목록 ' + out.length + '개를 다시 썼어요');
  process.exit(0);
}

// ---- 기대값 ----
const outDir = path.join(__dirname, 'out', 'lexer-expected');
fs.rmSync(outDir, { recursive: true, force: true });
fs.mkdirSync(outDir, { recursive: true });
const manifest = [];
const CLS = { k: 'k', t: 't', b: 'b', s: 's', c: 'c', n: 'n', f: 'f', o: 'o', p: 'p', g: 'g', a: 'a', err: 'E', warn: 'W', h: 'h', v0: '0', v1: '1', v2: '2', v3: '3', v4: '4', v5: '5' };

// 색칠 결과(HTML 문자열)를 글자마다의 클래스 글자로 푼다
function classesOf(h) {
  let text = '', cls = '', cur = '.', i = 0;
  while (i < h.length) {
    if (h.startsWith('<span class="t-', i)) {
      const q = h.indexOf('"', i + 15), c = h.slice(i + 15, q);
      if (!CLS[c] || h[q + 1] !== '>') throw new Error('모르는 클래스: ' + h.slice(i, i + 40));
      cur = CLS[c]; i = q + 2; continue;
    }
    if (h.startsWith('</span>', i)) { cur = '.'; i += 7; continue; }
    let ch = h[i];
    if (ch === '&') {
      if (h.startsWith('&amp;', i)) { ch = '&'; i += 5; } else if (h.startsWith('&lt;', i)) { ch = '<'; i += 4; } else if (h.startsWith('&gt;', i)) { ch = '>'; i += 4; } else throw new Error('모르는 엔티티');
    } else { if (ch === '<') throw new Error('날 < 가 나옴'); i++; }
    text += ch; cls += cur;
  }
  return { text: text, cls: cls };
}
function stateNum(L, st) {
  if (!st) return 0;
  if (st.b != null) return 1 + st.b;
  if (st.q) return 1000 + L.strings.indexOf(st.q);
  if (st.cm || st.code) return 1;
  throw new Error('모르는 상태 ' + JSON.stringify(st));
}
let nCase = 0, nIn = 0, totalLines = 0, totalChars = 0, bugLines = 0, fastDiff = 0;
const inputs = [];
function addInput(name, text) {
  const file = 'in_' + (nIn++) + '.u16';
  fs.writeFileSync(path.join(outDir, file), Buffer.from(text, 'utf16le'));
  const it = { name: name, text: text, file: file };
  inputs.push(it);
  return it;
}
function runCase(it, lang, delim) {
  const L = J.langs()[lang], d = { lang: lang, delim: delim || null }, lines = it.text.split(/\r\n|\r|\n/), out = [];
  let st = null;
  const lim = J.HL_LIMIT;
  for (let k = 0; k < lines.length; k++) {
    const ln = lines[k];
    if (!L.tok && !L.plain) { const fs2 = J.fastState(L, ln, st); const r0 = J.tokenize(d, ln, st); if (!J.stateEq(fs2, r0[1])) fastDiff++; }
    const r = J.tokenize(d, ln, st), c = classesOf(r[0]);
    st = r[1];
    let cls = c.cls;
    if (c.text !== ln) {
      // 긴 줄에서 토큰이 HL_LIMIT 을 넘어가면 JS 는 넘어간 부분을 한 번 더 붙인다(글이 겹쳐 보이는 오류). 앞쪽 것만 본다.
      const tail = ln.length - lim, head = c.text.length - tail;
      if (ln.length > lim && c.text.length > ln.length && c.text.slice(head) === ln.slice(lim) && ln.startsWith(c.text.slice(0, head))) cls = c.cls.slice(0, ln.length);
      else { cls = '!'; bugLines++; } // JS 가 글자를 빠뜨린 줄 (CSV 에서 4000번째 글자가 따옴표일 때) — 비교하지 않는다
    }
    totalLines++; totalChars += ln.length;
    out.push(cls + '\t' + stateNum(L, st));
  }
  const exp = 'c' + (nCase++) + '.exp';
  fs.writeFileSync(path.join(outDir, exp), out.join('\n'));
  manifest.push(['CASE', it.name, lang, delim ? delim.charCodeAt(0) : 0, it.file, exp].join('\t'));
}
function dumpLangs(file) {
  const LANGS = J.langs(), rows = [];
  Object.keys(LANGS).forEach(function (id) {
    const L = LANGS[id], w = function (s) { return s instanceof Set ? Array.from(s).join(' ') : ''; };
    rows.push([id, L.name, (L.exts || []).join(' '), L.comment || '', L.ci ? 1 : 0, w(L.kw), w(L.ty), w(L.bi)].join('\t'));
  });
  fs.writeFileSync(path.join(outDir, file), rows.join('\n'));
  manifest.push('LANGS\t' + file);
}
function forName(names) { names.forEach(function (n) { manifest.push(['FORNAME', n, J.langForName(n)].join('\t')); }); }

// ---- 말뭉치 ----
const read = function (p) { return fs.readFileSync(path.join(root, p), 'utf8'); };
const fmtDir = path.join(root, 'tests', 'format');
fs.readdirSync(fmtDir).sort().forEach(function (f) { addInput('format/' + f, fs.readFileSync(path.join(fmtDir, f), 'utf8')); });
['index.html', 'launcher/WebPad.cs', 'README.md', 'sw.js', 'manifest.webmanifest', 'launcher/build.cmd', '.github/workflows/build.yml', 'tools/test-format.js'].forEach(function (f) {
  if (fs.existsSync(path.join(root, f))) addInput(f, read(f));
});

const LONG = function (ch, n) { return new Array(n + 1).join(ch); };
const edge = [
  '', ' ', '\t', '   \t  ',
  '// 줄 주석 한글', 'int a = 1; // 꼬리 주석', '/* 블록 */ int x; /* 또 */', '/* 안 닫힌 블록', '아직 주석 "문자열 아님"', '끝 */ return x; /* 다시', '*/x', '/**/', '/*/', '*/',
  'String s = "닫힌 \\" 따옴표"; char c = \'\\\'\';', 'var s = "안 닫힌 문자열', 'var t = \'안 닫힌', 'x = "a" + \'b\' + `c`;', 'const t = `여러 줄', '템플릿 ${x} 계속 \\` 아직', '끝` + 1;', '`', '``', '`a``b`',
  's = """삼중', '따옴표 \'\'\' 안', '끝""" + \'\'\'또', "'''", '"""a"""\'\'\'b\'\'\'', 'def f(x): # 주석', 'x = \'it\'\'s\' "a""b"', "print('한글', 0x1F, 1_000.5e+3, 12ab, 3.14, 1e5, 50%, .5, 1.e, 0x, 0xG, 1e+, 9z9)",
  'a1 1a _1 $1 한1 1한 x.1 1.x 1..2 1.2.3 0b101 1E-5 7% 100%% 0XFFh',
  '* ABAP 별 주석', ' * 별이 첫 칸이 아님', 'DATA lv_text TYPE string. " 꼬리 주석', "lv = 'it''s' && `백틱 ``둘`` ` && |파이프 { lv } ||둘|| |.", 'SELECT * FROM /bic/table INTO TABLE @DATA(lt_tab) WHERE a~b = c-d AND sy-subrc = 0.',
  'field-symbols <fs> type any. move-corresponding a to b. Data(x) = abap_true. lv-comp~x _a-b -a a- a-1 a~ ~a', 'CLASS zcl_한글 DEFINITION. METHOD do( ). ENDMETHOD. IF sy-subrc EQ 0. ENDIF.',
  'select a, COUNT(*) as cnt -- 주석', "from T where x = 'a''b' and y = \"col\" /* 블록", '계속 */ group by a having sum(v) > 10.5;', 'INSERT INTO t VALUES (1, \'x\', NULL); --',
  '{ "키": "값", "n": -1.5e3, "t": true, "f": false, "z": null, "arr": [1, 2], "o": {"k" : 1}, "s":"a\\"b" }', '  "혼자 있는 문자열"  ', '"key"\t:\t1', '"k":', '"안 닫힌: ', '// json 주석', '{"a": /* 블록 */ 1}',
  '<!DOCTYPE html>', '<html lang="ko"><head><meta charset=utf-8 /></head>', '<a href="x.html" class=\'c\' data-x=1 disabled>한글 &amp; 텍스트</a>', '<!-- 주석 --> <b>굵게</b> <!-- 안 닫힌', '주석 계속 <b>', '끝 --> <i>기울임</i>', '<?xml version="1.0"?>', '<ns:tag attr.x="1"/>',
  '<div title="안 닫힌', '<div a=b c = "d" / e>', '< b > <1> </> <//a> <a<b> <a b="1"c=\'2\'>', 'a < b && c > d', '<', '<a', '<a ', '</a', '<a x="', '<a x=', '<a\u00a0b>', '<br/><hr />x<!---->y<!--->z', '-->', '<script>var x = "<b>";</script>',
  '# 제목', '## 둘째 제목', '####### 일곱 개는 제목 아님', '#제목 아님', '#\t탭 제목', '> 인용', '   > 들여쓴 인용', '- 목록 `코드` **굵게** __굵게__ [링크](http://x) 끝', '  * 별 목록', '+ 더하기', '12. 번호 목록 **a**', '12.번호 아님', '-목록 아님',
  '`a` ``b`` `c', '**a*b** ***c*** **** ** ** **x**y**', '__a_b__ ___ ____ __x__', '[a](b) [a] (b) [a]( [](): [[x]](y) [x](y)(z) ](', '```js', 'var 코드 = 1; // 울타리 안', '# 제목 아님', '  ~~~', '```', '~~~', '안쪽', '   ```   ', '뒤쪽 `x`',
  'a,b,c', '이름,"따옴표, 쉼표",값', '"a""b",c,,d,', ',,,', '"안 닫힌, 따옴표', 'a\tb\tc', 'a;b;"c;d";e', 'a|b|c', '1,2,3,4,5,6,7,8,9', '"a"b,c"d",e', '""', '","', 'x,"y"z",w',
  '; ini 주석', '# 해시 주석', '  ; 들여쓴 주석', '[section]', '  [들여쓴 구역] ; x', 'key=value', 'key = 값 = 둘 : 셋', 'name: value', '=값만', ':x', 'novalue', ' k=', 'k = "v" ; c',
  'key: value # 주석', '  nested.key-x: "문자열"', 'list:', '  - item: true', '  - yes: no', 'a::b: c', 'url: http://x.y/z', "s: 'it''s'", 'on: off # null',
  'echo "hello $x" # 주석', 'REM 배치 주석', 'rem 소문자 주석', '  Rem 들여쓴 주석', 'echo rem 주석 아님', 'theorem x', 'rem', 'remx y', ':: 콜론 주석', 'echo a :: 꼬리', 'IF EXIST x.txt (ECHO yes) ELSE GOTO end', 'set X=1 & call :sub', 'if [ "$a" = \'b\' ]; then exit 1; fi',
  '2024-01-02 10:20:30.123 ERROR [main] 실패: "따옴표 안" code=500 took 12.5ms', '2024/01/02T10:20 warn Warning WARNING warned', '10:20:30 INFO started', '10:20:30,5 info 1.2.3.4 port 8080', '10:20:300 1x x1 1_ 1.5x 12:34:56.78a 12:34:56.78 99:99:99', 'DEBUG debug Trace VERBOSE verbose2',
  'FATAL Fail failed FAILURE failure1 FAILS ERR error ERRORS severe Critical EXCEPTION exceptions NOTICE notice', '2024.12.31', '20240-01-02 x2024-01-02 2024-1-2 2024-01-02t11:22:33,444z 2024-01-02 11:22:3', '"a" "b', 'ERROR한글 한글ERROR _ERROR ERROR_ (ERROR) error.', '1 22 333 4.5 6. .7 8.9.10 1,5 0x1f a1 1a',
  'body { color: #fff; margin: 0 auto !important; }', '.cls-a > #id-b:hover, a::before { content: "x"; }', '@media (max-width: 600px) { /* 주석 */ }', '--var-x: calc(1px + 2em); width: 50%; -webkit-x: none;', 'a.b#c@d - -x . .. # @', '/* 여러 줄', ' 주석 */ p{inherit:initial}',
  '가나다 abc 한글word word한글 😀 emoji😀x 🇰🇷 "😀" /* 😀 */ // 😀', 'é ñ ü ı İ ſ K µ ß Ω ω', '\u00a0nbsp\u3000전각 공백\ufeffBOM', 'tab\there\t\t끝\t', 'a+b-c*d/e=f<g>h!i&j|k%l^m~n?o:p', '()[]{},.;@#$\\', 'x :: y : z', 'f (x) g(y) h  (z) i\t(w) 함수(x) $f(1) _f ()',
  'int Integer string String null Null TRUE true True SELECT Select data DATA', 'function f() { return typeof x === "undefined" ? void 0 : new Map(); }', 'class A extends B implements C { private static final int X = 0x10; }',
  'unterminated \\', '"\\', "'\\\\'", '"a\\\\"b"', '\\"x"',
];
// 긴 줄 (HL_LIMIT 앞뒤)
const lim = J.HL_LIMIT;
[lim - 1, lim, lim + 1, lim + 50].forEach(function (n) { edge.push(LONG('a', n)); edge.push(LONG('가', n)); edge.push(LONG('x ', n / 2 | 0) + 'y'); });
edge.push(LONG('x', lim - 3) + ' "문자열이 한도를 넘어간다" var y = 1; // 뒤');
edge.push(LONG('x', lim - 2) + ' /* 한도를 넘는 블록 */ int z = 2;');
edge.push(LONG('x', lim - 2) + ' /* 한도에서 열리고 안 닫힘');
edge.push('아직 블록인가 */ int w;');
edge.push(LONG(' ', lim - 3) + 'keyword_over_limit(1) "x"');
edge.push(LONG(' ', lim + 5) + '/* 한도 밖에서 열림');
edge.push('여기는 주석이 아니다 */ x');
edge.push(LONG('1,', lim / 2 - 2) + '"따옴표,필드",끝,"x');
edge.push(LONG('a', lim - 1) + ',b,c');
edge.push(LONG('a', lim) + ',b,c');
edge.push(LONG('a', lim - 2) + ',"q",c');
edge.push(LONG('a', lim - 5) + ' <b class="한도를 넘는 속성 값" id=x>tail</b>');
edge.push(LONG('a', lim - 1) + '<b>');
edge.push(LONG('a', lim) + '<b>');
edge.push(LONG('a', lim - 4) + '<!-- 한도를 넘는 주석 --> <i>');
edge.push(LONG('a ', lim / 2 - 6) + ' 2024-01-02 10:20:30 ERROR "끝"');
edge.push(LONG('a ', lim / 2 - 2) + ' ERROR');
edge.push(LONG('a ', lim / 2 - 1) + 'ERRORS 12');
edge.push(LONG('a ', lim / 2 - 1) + '1234567');
edge.push(LONG('# ', 1) + LONG('제목 ', lim / 2));
edge.push(LONG('a ', lim / 2 + 10) + '`code` **bold** [l](u)');
edge.push(LONG('k', lim + 10) + '=v');
edge.push(LONG('[', 300) + LONG(']', 3) + LONG('`', 9) + LONG('*', 9));
edge.push(LONG('x', lim - 1) + '"""삼중 따옴표가 한도에 걸림');
edge.push('삼중 따옴표 안인가""" 끝');
const edgeText = edge.join('\n') + '\n';
addInput('edge', edgeText);
addInput('edge-crlf', edge.join('\r\n') + '\r\n');
addInput('edge-mixed', edge.map(function (l, i) { return l + (i % 3 === 0 ? '\r\n' : i % 3 === 1 ? '\r' : '\n'); }).join('') + '끝줄에 줄바꿈 없음 /* x');
addInput('empty', '');
addInput('only-newlines', '\n\r\n\r\r\n\n');

// 아무렇게나 섞은 조각들 (씨앗이 정해진 난수)
let seed = 20261228;
function rnd() { seed |= 0; seed = seed + 0x6D2B79F5 | 0; let t = Math.imul(seed ^ seed >>> 15, 1 | seed); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }
const TOK = ['/*', '*/', '//', '--', '#', '"', "'", '`', '"""', "'''", '\\', '\\"', "\\'", '<!--', '-->', '<', '>', '</', '/>', '<div', '<a href=', '=', ':', '::', '(', ')', '{', '}', '[', ']', ',', ';', '|', '\t', ' ', '  ',
  'rem ', 'REM ', 'Rem', '*', '**', '__', '_', '```', '~~~', '- ', '1. ', '# ', '## ', '> ', 'select', 'SELECT', 'from', 'if', 'else', 'function', 'class', 'int', 'true', 'null', 'DATA', 'data:', 'sy-subrc', 'lv_a-b~c', '/ns/name',
  '0x1F', '123', '1_000.5e+3', '12ab', '3.14', '1e5', '50%', '.5', 'ERROR', 'error', 'WARN', 'warning', 'INFO', 'DEBUG', 'FAILED', 'FAILURE', 'FAIL', 'ERR', '2024-01-02', '2024/01/02 10:20:30.123', '2024-01-02T10:20', '10:20:30,5', '10:20:30',
  '한글', '가나다', '😀', 'é', 'ı', '\u00a0', '\u3000', 'foo', 'bar_baz', '$x', '@media', '#id', '.cls', 'color', 'key:', 'key :', 'a(', 'b (', '[link](url)', '[x]', '`code`', '**bold**', '__b__', 'k=v', '; c', '"a""b"', "'it''s'",
  '|pipe|', '?>', '<?xml', '<!DOCTYPE', '&amp;', '&', '%', '^', '~', '!', '?', '+', '-', '/', '0', '9', '.', 'T', 't', 'x', 'e', 'E', '_', '$', '@', '\\\\', '--[[', ']]', '[[', '{-', '-}', 'end', 'local', 'print', 'nil', 'method', 'ENDMETHOD', 'abap_true'];
function soup(nTok) { let s = ''; for (let i = 0; i < nTok; i++) { s += TOK[rnd() * TOK.length | 0]; if (rnd() < 0.35) s += ' '; } return s; }
const fuzz = [];
for (let i = 0; i < 8000; i++) fuzz.push(soup(rnd() * 14 | 0));
addInput('fuzz', fuzz.join('\n'));
const fuzzLong = [];
for (let i = 0; i < 160; i++) {
  let s = '';
  const target = lim - 30 + (rnd() * 40 | 0);
  if (i % 4 === 0) s = LONG(i % 8 === 0 ? 'a' : ' ', target - 40);
  while (s.length < target) s += soup(3);
  s += soup(rnd() * 12 | 0);
  fuzzLong.push(s);
  if (i % 5 === 0) fuzzLong.push(soup(4));
}
addInput('fuzz-long', fuzzLong.join('\n'));
// 정확히 한도 근처에 특정 글자가 오도록 맞춘 줄들
const exact = [];
['"', "'", '`', ',', '<', '>', '/', '*', '#', '-', ' ', '\t', '1', 'a', '=', ':', '\\', '가'].forEach(function (c) {
  [lim - 2, lim - 1, lim, lim + 1].forEach(function (pos) {
    ['a', ' ', '"', ','].forEach(function (fill) {
      exact.push(LONG(fill, pos) + c + ' tail "q" /* c */ <b> 1,2');
      exact.push('"' + LONG(fill, pos - 1) + c + c + ',x "y');
    });
  });
});
addInput('limit-exact', exact.join('\n'));
addInput('lone-surrogates', 'a\ud800b "x\udc00" // \ud83d\n\ude00 /* \udfff */ 한\ud800');

// ---- 기본 문법: 모든 입력 × 모든 문법 ----
dumpLangs('langs-builtin.txt');
forName(['a.txt', 'A.TXT', 'x.abap', 'q.SQL', 'a.b.js', 'main.ts', 'App.java', 'x.cs', 'x.py', 'p.json', 'i.html', 'i.xml', 's.css', 'R.md', 'd.csv', 'd.tsv', 'c.ini', 'c.toml', '.env', 'c.yml', 'r.sh', 'r.cmd', 'app.log', 'noext', '', 'dot.', 'a.unknown', 'C:\\dir.js\\file', 'x.lua', 'x.zabap', 'x.Prog', '가나다.md', 'a.js ']);
const builtinIds = Object.keys(J.langs());
inputs.forEach(function (it) {
  builtinIds.forEach(function (lang) { runCase(it, lang, null); });
});
// CSV 구분자
['\t', ';', '|'].forEach(function (d) {
  ['edge', 'fuzz', 'limit-exact'].forEach(function (n) { runCase(inputs.filter(function (x) { return x.name === n; })[0], 'csv', d); });
});
[['a,b;c\n1,2;3', 'x.csv'], ['a\tb\tc,d', 'x.csv'], ['a;b;c,d\n1;2', 'x.csv'], ['a|b|c|d', 'x.txt'], ['a,b,c', 'x.TSV'], ['', null], ['a;b\n\n\n\n\n\nc,d,e,f,g,h', 'x.csv'], ['a,b\tc;d|e', 'q']].forEach(function (p) {
  manifest.push(['DELIM', JSON.stringify(p[0]), p[1] === null ? '' : p[1], J.detectDelim(p[0], p[1]).charCodeAt(0)].join('\t'));
});

// ---- Notepad++ 사용자 언어 ----
['', 'xml 이 아님', '<NotepadPlus></NotepadPlus>', '<NotepadPlus><UserLang name="x">'].forEach(function (bad) {
  let msg = '';
  try { J.importUdl(bad); } catch (e) { msg = e.message; }
  manifest.push(['UDLBAD', JSON.stringify(bad), msg].join('\t'));
});
const udlXml = fs.readFileSync(path.join(__dirname, 'udl-test.xml'), 'utf8');
J.importUdl(udlXml); J.buildLangs();
manifest.push('UDL\tudl-test.xml');
dumpLangs('langs-udl.txt');
forName(['x.lua', 'x.MLUA', 'x.zabap', 'x.zinc', 'x.abap', 'x.js', 'noext', 'x.']);
const udlIds = Object.keys(J.langs()).filter(function (id) { return id.indexOf('udl_') === 0; });
const luaText = [
  '-- 줄 주석', 'local function f(x) return x + 1 end -- 꼬리', '--[[ 블록 주석', '아직 블록인가? (JS 는 -- 를 먼저 본다)', ']] print("hi")', 's = "a""b" .. \'c\'\'d\' .. [[긴', '문자열]] .. nil', 'x = [[한 줄]] y = {- 블록 -} z',
  'if a ~= b then print(type(_G), _VERSION, 한글키워드) end', 'rem 주석? REM x', '  rem 들여쓴', 'x = 0x1F + 1e3 -- c', '{- 여러 줄', '블록 -} alpha beta Alpha', '/* c */ // 줄',
  '* 별 주석', 'DATA lv TYPE i. " 꼬리', 'data: lv-comp type String, sy-subrc SY-TABIX. Method x. endmethod.', "WRITE 'it''s' && `b``c` && |p||q|.", 'field-symbols <fs>. move-corresponding a to b.', '(괄호 구분자)',
].join('\n');
const luaIn = addInput('udl-sample', luaText);
udlIds.forEach(function (id) {
  runCase(luaIn, id, null);
  ['edge', 'fuzz', 'fuzz-long', 'limit-exact', 'index.html', 'launcher/WebPad.cs'].forEach(function (n) {
    const it = inputs.filter(function (x) { return x.name === n; })[0];
    if (it) runCase(it, id, null);
  });
});
// 같은 이름을 다시 불러오면 바뀌고 맨 앞으로 온다
const udl2 = '<NotepadPlus><UserLang name="My Lua+" ext="lua2"><Settings><Global caseIgnored="yes"/></Settings><KeywordLists><Keywords name="Comments">00;; 03(* 04*)</Keywords><Keywords name="Keywords1">ONE Two</Keywords><Keywords name="Keywords3">three</Keywords><Keywords name="Delimiters">00&lt; 01 02&gt; 03$ 04 05$</Keywords></KeywordLists></UserLang></NotepadPlus>';
fs.writeFileSync(path.join(outDir, 'udl2.xml'), udl2);
J.importUdl(udl2); J.buildLangs();
manifest.push('UDL\tout/lexer-expected/udl2.xml');
dumpLangs('langs-udl2.txt');
forName(['x.lua', 'x.lua2', 'x.zabap']);
runCase(addInput('udl2-sample', ';; 주석\none TWO Three three (* 블록\n계속 *) $문자열$ <꺾쇠> $안 닫힘\nx'), 'udl_my_lua_', null);
runCase(inputs.filter(function (x) { return x.name === 'fuzz'; })[0], 'udl_my_lua_', null);
localStorage.removeItem('webpad_udl'); J.buildLangs();
manifest.push('UDLCLEAR');
dumpLangs('langs-cleared.txt');
forName(['x.lua', 'x.zabap', 'x.sql']);

fs.writeFileSync(path.join(outDir, 'manifest.txt'), manifest.join('\n'));
console.log('입력 ' + inputs.length + '개, 사례 ' + manifest.filter(function (m) { return m.indexOf('CASE') === 0; }).length + '개, 줄 ' + totalLines + ', 글자 ' + totalChars);
console.log('JS 가 글자를 빠뜨려 비교하지 않는 줄: ' + bugLines + ' / tokenize 와 fastState 의 줄 상태가 다른 줄: ' + fastDiff);
