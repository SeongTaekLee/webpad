// 차등(differential) 테스트의 기대값 만들기: index.html 안의 원본 JS 함수를 그대로 꺼내(tools/test-format.js 와 같은 방법)
// 많은 입력을 돌리고, 입력과 결과를 한 줄에 하나씩 적는다. C# 쪽(TextToolsTest.exe)이 같은 입력으로 같은 결과가 나오는지 본다.
//   node gen-expected.js [출력 파일]        기본: out/expected.txt
// 줄 형식: 함수 \t 인자 수 \t 인자... \t 상태 \t 결과     (각 칸은 enc() 로 이스케이프)
// 상태: ok | err (결과 = 오류 메시지) | errany (메시지는 V8 고유라 비교 안 함) | jerr (JSON 오류, 결과 = V8 이 알려 준 위치 또는 -1) | null
'use strict';
const fs = require('fs');
const path = require('path');

const root = path.join(__dirname, '..', '..');
const html = fs.readFileSync(path.join(root, 'index.html'), 'utf8');
const outFile = process.argv[2] || path.join(__dirname, 'out', 'expected.txt');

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

// ---- 1) 포맷터: tools/test-format.js 와 똑같이 꺼낸다 ----
const F = new Function([
  line('function wordSet('),
  between('var OPS=', 'function loadUdlSpecs('),
  'Object.keys(SPECS).forEach(function(id){ LANGS[id]=compileLang(id, SPECS[id]); });',
  line('function isWideCode('),
  between('// ---------- SQL: 강(river) 정렬', '// 포맷 적용:'),
  'return { sqlFormat: sqlFormat, xmlFormat: xmlFormat, xmlMinifyText: xmlMinifyText, abapFormat: abapFormat };',
].join('\n'))();

// ---- 2) 나머지 순수 함수 (포맷터와 다른 범위: 블록 짝 구역이 ABAP_CLOSE 를 다시 정의하므로) ----
const inlineSrc = (function () {
  const s = between('function inlineDiff(', 'var diffQueued');
  const k = s.indexOf('var f=function');
  if (k < 0) throw new Error('inlineDiff 모양이 바뀌었어요');
  return s.slice(0, k) + 'return [p, sa, sb]; }';
})();
const cmpSrc = 'function compareRows(A, B, ws){ var ' +
  between("ids=new Map(), norm=function(l){", 'cmp={') + ' return { rows:rows, blocks:blocks, add:add, del:del, chg:chg, rough:r.rough }; }';
const state = { toast: null, sel: null };
const G = new Function('sA', 'setSel', 'revealPos', 'requestRender', 'updateStatus', 'toast', [
  line('function wordSet('),
  between('var OPS=', 'function loadUdlSpecs('),
  'Object.keys(SPECS).forEach(function(id){ LANGS[id]=compileLang(id, SPECS[id]); });',
  line('var HL_LIMIT='),
  line('function buildLs('), line('function lineOf('), line('function lineEnd('), line('function lineText('), line('function textSlice('),
  line('var collator='),
  between('function sortKeys(', 'function jsonApply('),
  between('function parseCsv(', 'var grid='),
  between('function detectDelim(', 'function findOpenDoc('),
  between('function diffLines(', 'var cmp=null'),
  cmpSrc, inlineSrc,
  between('// ================= 블록 짝 (ABAP)', 'function openOutline('),
  between('function b64Decode(', '// ================= 찾기 결과 목록'),
  line('function b64ToBytes('), line('function bytesToB64('),
  'return { sortKeys:sortKeys, collator:collator, parseCsv:parseCsv, serializeCsv:serializeCsv, detectDelim:detectDelim, compareRows:compareRows, inlineDiff:inlineDiff,' +
  ' matchBlock:matchBlock, buildOutline:buildOutline, CONVERTERS:CONVERTERS, buildLs:buildLs, lineOf:lineOf };',
].join('\n'))(
  function (d) { return d.pos; },
  function (d, p) { state.sel = p; },
  function () {}, function () {}, function () {},
  function (m) { state.toast = m; }
);

// ---- 출력 ----
function enc(s) {
  s = String(s);
  let o = '';
  for (let i = 0; i < s.length; i++) {
    const c = s.charCodeAt(i);
    if (c === 92) o += '\\\\';
    else if (c === 9) o += '\\t';
    else if (c === 10) o += '\\n';
    else if (c === 13) o += '\\r';
    else if (c < 32 || c === 127 || c === 0x85 || (c >= 0xD800 && c <= 0xDFFF) || c === 0x2028 || c === 0x2029 || c === 0xFEFF || c === 0xFFFE || c === 0xFFFF) o += '\\u' + c.toString(16).padStart(4, '0');
    else o += s[i];
  }
  return o;
}
const out = [];
const counts = {};
function emit(fn, args, status, result) {
  out.push([fn, args.length].concat(args, [status, result]).map(enc).join('\t'));
  const k = fn === 'conv' ? 'conv:' + args[0] : fn;
  counts[k] = (counts[k] || 0) + 1;
}
function run(fn, args, f, anyErr) {
  let r;
  try { r = f(); }
  catch (e) {
    const msg = e && e.message || String(e);
    const native = e instanceof SyntaxError || e instanceof TypeError || e instanceof RangeError;
    emit(fn, args, anyErr || native ? 'errany' : 'err', msg + (e && e.pos != null ? ' @' + e.pos : ''));
    return;
  }
  if (r === null) emit(fn, args, 'null', ''); else emit(fn, args, 'ok', r);
}

// ---- 난수 (씨앗 고정: 돌릴 때마다 같은 입력) ----
let seed = 20261228;
function rnd() { seed |= 0; seed = seed + 0x6D2B79F5 | 0; let t = Math.imul(seed ^ seed >>> 15, 1 | seed); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }
function ri(n) { return Math.floor(rnd() * n); }
function pick(a) { return a[ri(a.length)]; }
function chance(p) { return rnd() < p; }

const ODD = ['\t', '  ', '\u00a0', '\u3000', '\r', '\r\n', '\n', '\n\n', '한글', '가나다', '값', '😀', 'é', 'ß', 'İ', '\u212a', 'ǆ', 'ﬁ', '\u2028', '\ud800', '\udc00', '\u0000', '\u0001',
  '\'', '"', '`', '|', '\\', '/', '*', '--', '/*', '*/', '<', '>', '<!--', '-->', '&', ';', '.', ',', ':', '(', ')', '[', ']', '{', '}', '=', '-', '~', '->', '=>', '@', '#', '$', '%', '!', '?', '_',
  '0', '1', '42', '3.14', 'constructor', '__proto__', 'toString', 'x'.repeat(40)];
function mutate(text, vocab) {
  const k = ri(11), n = text.length;
  const a = ri(n + 1), b = Math.min(n, a + ri(30));
  const lines = text.split('\n');
  switch (k) {
    case 0: return text.slice(0, a) + text.slice(b);                         // 지우기
    case 1: return text.slice(0, b) + text.slice(a, b) + text.slice(b);      // 겹치기
    case 2: return text.slice(0, a) + pick(vocab) + text.slice(a);           // 낱말 끼우기
    case 3: return text.slice(0, a) + pick(ODD) + text.slice(a);             // 이상한 글자 끼우기
    case 4: { const i = ri(lines.length), j = ri(lines.length); const t = lines[i]; lines[i] = lines[j]; lines[j] = t; return lines.join('\n'); }
    case 5: return text.slice(0, a) + (chance(0.5) ? text.slice(a, b).toUpperCase() : text.slice(a, b).toLowerCase()) + text.slice(b);
    case 6: return text.replace(/\n/g, '\r\n');
    case 7: return text.replace(/ {2}/g, function () { return chance(0.3) ? '\t' : chance(0.1) ? '\u00a0 ' : chance(0.1) ? '\u3000' : '  '; });
    case 8: return text.slice(0, a);                                          // 자르기
    case 9: return text.slice(0, a) + ' ' + pick(vocab) + ' ' + pick(ODD) + ' ' + pick(vocab) + text.slice(a);
    default: { const i = ri(lines.length); lines.splice(i, 0, lines[ri(lines.length)]); return lines.join('\n'); }
  }
}
function mutateN(text, vocab) { let t = text; for (let i = 1 + ri(3); i > 0; i--) t = mutate(t, vocab); return t; }
function soup(vocab, n) {
  let s = '';
  for (let i = 0; i < n; i++) s += (chance(0.08) ? pick(ODD) : pick(vocab)) + (chance(0.15) ? '\n' : chance(0.05) ? '' : chance(0.05) ? '\n  ' : ' ');
  return s;
}
function rstr(maxLen) {
  const n = ri(maxLen + 1); let s = '';
  for (let i = 0; i < n; i++) {
    const k = ri(20);
    if (k < 9) s += String.fromCharCode(32 + ri(95));
    else if (k < 12) s += String.fromCharCode(0xAC00 + ri(11172));
    else if (k < 13) s += pick(ODD);
    else if (k < 14) s += String.fromCodePoint(0x1F600 + ri(60));
    else if (k < 15) s += String.fromCharCode(ri(0x250));
    else if (k < 16) s += String.fromCharCode(ri(0xD800));
    else if (k < 17) s += pick(['&', '<', '>', '"', '\'', '%', '\\', '\\u', '+', '=', ' ']);
    else s += pick('abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789'.split(''));
  }
  return s;
}

function testInputs(ext) {
  const dir = path.join(root, 'tests', 'format');
  return fs.readdirSync(dir).filter(function (f) { return !/\.expected\./.test(f) && f.endsWith(ext); }).map(function (f) {
    let t = fs.readFileSync(path.join(dir, f), 'utf8').replace(/\r\n?/g, '\n');
    if (t.startsWith('#error')) t = t.slice(t.indexOf('\n') + 1);
    return t;
  });
}

// ================= SQL =================
const SQL_BASE = testInputs('.sql').concat([
  '', ' ', '\n\n', 'select', 'select 1', 'select * from t', 'SELECT a,b,c FROM t WHERE a=1 AND b=2 OR c=3',
  'select a, b from t1 inner join t2 on t1.id = t2.id left outer join t3 on t3.id = t1.id where t1.x between 1 and 10 and t2.y in (1,2,3) order by a desc, b',
  'select count(*), sum(x) as total, case when a > 0 then \'양수\' when a = 0 then \'영\' else \'음수\' end as kind from 매출 group by kind having count(*) > 1',
  'insert into t (a, b, c) values (1, \'x\', null);\nupdate t set a = 1, b = b + 1 where id = 3;\ndelete from t where id in (select id from old);',
  'with x as (select a from t), y as (select b from u) select * from x, y where x.a = y.b union all select 1, 2 from dual',
  'select a -- 첫 주석\n, b -- 둘째\n, c /* 블록 */\nfrom t -- 끝\nwhere a = 1 -- 조건\n  and b = 2',
  '-- 머리 주석\nselect *\n-- 중간\nfrom t\n/* 여러\n줄 */ where 1=1',
  'SELECT matnr werks FROM marc INTO TABLE @DATA(lt_marc) UP TO 10 ROWS WHERE werks = @p_werks AND matnr IN @s_matnr.',
  'select single * from mara into @data(ls) where matnr = @lv_matnr.\nselect a~matnr, b~werks from mara as a inner join marc as b on a~matnr = b~matnr for all entries in @lt where a~matnr = @lt-matnr into table @data(lt2).',
  'select * from t where name = \'it\'\'s\' and x = "col""name" and y = `tick` and z = \'unterminated',
  'select * from t where a <> 1 and b <= 2 and c >= 3 and d != 4 and e || f = g and h := 5 and i => 6 and j -> k',
  'select a.b.c, x.*, y->z, k-l, :host, @var, @select, :from, #tmp, $1, 1.5, 1., .5, 1e5 from t',
  'select (select max(x) from (select x from t where y in (select y from u)) q) m, (a+b)*(c-d) from dual',
  'select constructor, __proto__, toString from t where constructor (1) = __proto__ (2)',
  'create table t (id int primary key, name varchar(100) not null, 값 decimal(10,2) default 0);',
  'select * from t limit 10 offset 5; select top 5 * from t; merge into t using s on (t.id = s.id) when matched then update set t.a = s.a',
  'select distinct a from t where exists (select 1 from u where u.a = t.a) and not exists(select 1 from v) and a like \'%x%\' escape \'\\\'',
  'SELECT a FROM t WHERE x = CASE WHEN y THEN 1 ELSE 2 END AND z BETWEEN CASE WHEN a THEN 1 END AND 5 GROUP BY a ORDER BY 1',
  'select a, row_number() over (partition by b order by c desc) rn from t',
  'update t set a = (select max(b) from u), c = 3 where d on e',
  'select ' + 'col_' + 'x'.repeat(600) + ', ' + Array.from({ length: 300 }, function (_, i) { return 'c' + i; }).join(', ') + ' from very_wide',
  'select ' + '('.repeat(150) + '1' + ')'.repeat(150) + ' from dual',
  'select ' + '(select '.repeat(40) + '1' + ')'.repeat(40),
  'select a from t where b = 1 /* 닫히지 않은 주석',
  'select a,\n\n\n b\n\n from t;;;\n\n\nselect 2.',
  'SELECT 한글열, "한 글" FROM 테이블 WHERE 이름 = \'홍길동\' -- 한글 주석이 길게 이어집니다\n AND 나이 > 20 -- 짧음',
  'select straße, İd, Kelvin\u212a from größe where ﬁeld = 1 and (\u212aey) in (x)',
]);
const SQL_VOCAB = ('select from where and or not in on join left right full inner outer cross natural group order by having union all except intersect insert into values update set delete ' +
  'limit up to rows with for entries returning distinct single case when then else end between like is null as exists using over partition constructor __proto__ ' +
  'a b c t1 t2 x.y a~b @p :h @data ( ) ( ) , , ; . = <> <= >= + - * / 1 2.5 \'s\' \'it\'\'s\' "q" `b` -- c\n /* d */ ( select 한글 count( sum( coalesce( t.* -> =>').split(' ');

// ================= XML =================
const XML_BASE = testInputs('.xml').concat([
  '', '  ', 'text only', '<a/>', '<a></a>', '<a>1</a>', '<a><b>1</b><c/></a>', '<?xml version="1.0" encoding="UTF-8"?>\n<root><item id="1">값</item><item id="2"/></root>',
  '<root>\n  <!-- 주석\n     여러 줄 -->\n  <![CDATA[ <날것> & ]]>\n  <a   b = "1"   c=\'2\'  >  글  </a>\n  <d\n   e="x\n y"\n  />\n</root>',
  '<!DOCTYPE note SYSTEM "Note.dtd"><note><to>Tove</to><from>Jani</from><body>줄1\n줄2\n  줄3</body></note>',
  '<a><b></a></b>', '</a>', '<a>', '<a><b></b>', '<a', '<a b="<">', '<a <b>', '<!-- 안 닫힘', '<![CDATA[ 안 닫힘', '<? 안 닫힘', '<! 안 닫힘', '<>', '< >', '</>', '< a>x</ a>', '<a/ >', '<a / >',
  '<a>mixed <b>bold</b> tail</a>', '<a> <b> </b> </a>', '<a>\n\n</a>', '<ns:a xmlns:ns="urn:x"><ns:b ns:c="d"/></ns:a>', '<a b="1>2" c=\'3<4\'>x</a>',
  '<soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/"><soap:Header/><soap:Body><m:Get xmlns:m="urn:m"><m:Id>7</m:Id><m:이름>홍 길동</m:이름></m:Get></soap:Body></soap:Envelope>',
  '<a>' + '<b>'.repeat(120) + 'x' + '</b>'.repeat(120) + '</a>',
  '<a>' + 'x'.repeat(5000) + '</a>', '<a>1</a><b>2</b>', 'before<a/>after', '<a>\u00a0x\u3000</a>', '<a>l1\r\nl2\r\n</a>\r\n', '<A></a>', '<a>x</a >', '<a\t\tb="1"\n/>',
  '<?xml version="1.0"?><!-- c --><r><?pi data?><x><![CDATA[a]]></x></r>', '<a>t1<!--c-->t2</a>', '<a><b>x</b>\n\n\n<b>y\nz</b></a>',
]);
const XML_VOCAB = ['<a>', '</a>', '<b>', '</b>', '<c/>', '<d e="f">', '</d>', '<!-- c -->', '<![CDATA[x]]>', '<?pi?>', '<!DOCTYPE x>', 'text', '한글 글', '<', '>', '"', '\'', '<e\n f="g">', '</e>', '<ns:x>', '</ns:x>', '&amp;', '\n', '  '];

// ================= ABAP =================
const ABAP_BASE = testInputs('.abap').concat([
  '', '\n', '* 주석만', '" 주석만', 'report ztest.', 'REPORT ztest.\nDATA lv_a TYPE i.\nlv_a = 1.',
  'report z.\ndata: a type i,\n      b type string value \'x\',\n      c like a.\nconstants c_x type c length 1 value \'X\'.\nfield-symbols <fs> type any.\nstart-of-selection.\n  perform main.\nform main.\n  if a = 1.\n    write \'one\'.\n  elseif a = 2.\n    write \'two\'.\n  else.\n    write \'other\'.\n  endif.\nendform.',
  'class lcl_a definition.\n  public section.\n    methods constructor importing iv_x type i.\n    methods get returning value(rv) type i.\n    class-methods create returning value(ro) type ref to lcl_a.\n  protected section.\n  private section.\n    data mv_x type i.\nendclass.\nclass lcl_a implementation.\n  method constructor.\n    mv_x = iv_x.\n  endmethod.\n  method get.\n    rv = mv_x.\n  endmethod.\n  method create.\n    ro = new #( 1 ).\n  endmethod.\nendclass.',
  'class lcl_b definition deferred.\nclass lcl_c definition load.\nclass lcl_d definition local friends lcl_e.\ninterface lif_a deferred.\ninterface lif_b.\n  methods m.\nendinterface.',
  'loop at lt into ls.\n  at new f1.\n    write ls-f1.\n  endat.\n  at end of f1.\n    sum.\n  endat.\n  case ls-k.\n    when 1.\n      continue.\n    when 2 or 3.\n      exit.\n    when others.\n  endcase.\nendloop.',
  'select * from mara into ls where matnr = p.\n  write ls-matnr.\nendselect.\nselect single * from marc into ls2.\nselect a b\n  from t\n  into table lt\n  where x = 1.',
  'try.\n    lo->run( ).\n  catch cx_a into lx.\n    message lx type \'E\'.\n  catch cx_b cx_c.\n  cleanup.\n    clear lo.\nendtry.',
  'do 3 times.\nwhile a < 3.\na = a + 1.\nendwhile.\nenddo.\nif a = 1. b = 2. endif.\nif x. if y. z = 1. endif. endif.',
  'data(lv) = |Hello { name } \\| end|.\nwrite: / \'it\'\'s\', `back``tick`, |pipe|. "끝 주석\nlv = \'unterminated.\nlv2 = 1.',
  'exec sql.\n  SELECT * FROM t WHERE a = :b\nendexec.\nwrite 1.',
  'module status_0100 output.\n  set pf-status \'S100\'.\nendmodule.\nmodule user_command input.\nendmodule.\nmodule abc.\nprocess before output.\n  module status_0100.',
  'at selection-screen.\n  check 1 = 1.\nat selection-screen on p_a.\nat line-selection.\nat user-command.\ntop-of-page.\n  write \'t\'.\nend-of-selection.\ninitialization.\nget pernr.',
  'function z_fm.\n*"----\n*" importing\n  data x.\n  on change of a.\n  endon.\n  catch system-exceptions others = 1.\n  endcatch.\nendfunction.',
  'define my_macro.\n  write &1.\nend-of-definition.\nmy_macro 1.\nprovide * from a between b and c.\nendprovide.',
  'DATA: lt TYPE STANDARD TABLE OF ty WITH DEFAULT KEY,\n      ls LIKE LINE OF lt.\nlt = VALUE #( ( a = 1 b = \'x\' ) ( a = 2 ) ).\nls-a = lt[ 1 ]-a.\nlo->meth( )->other( iv = 1 ).\nzcl_a=>static( ).\nls-data = 1. lv = sy-subrc. x = y-data-type.',
  'constructor.\nwrite 1.\ncase x.\nwhen 1.\nconstructor = 2.\nendcase.',
  'methods: a importing b type c,\n         d exporting e type f\n           raising cx_g.\ndata: begin of s,\n        f1 type i,\n      end of s.\ntypes: begin of ty, f type i, end of ty.',
  '  if a = 1.\n\t\twrite 1.\n\tendif.\nwrite 1.5.\nwrite a.b.\nx = 1 . y = 2.3.',
  'endif.\nendloop.\nelse.\nwhen 1.\nendclass.\nendmethod.\nendform.\npublic section.\nmethod x.',
  'enhancement 1 zx.\nenhancement-section a spots b.\nend-enhancement-section.\nendenhancement.\ntest-seam a.\nend-test-seam.\ntest-injection a.\nend-test-injection.',
  'if a = 1.\n  " 들여쓴 주석\n* 별 주석\n    write: \'한글\',   "주석\n           \'둘\'.\nendif.',
  'IF lv_very_long_condition = abap_true AND ' + Array.from({ length: 200 }, function (_, i) { return 'lv_' + i + ' = ' + i; }).join(' AND ') + '.\nENDIF.',
  Array.from({ length: 60 }, function (_, i) { return 'if a' + i + ' = 1.'; }).join('\n') + '\nwrite 1.\n' + 'endif.\n'.repeat(60),
]);
const ABAP_VOCAB = ('if endif else elseif case when endcase loop endloop do enddo while endwhile form endform function endfunction method endmethod class endclass interface endinterface ' +
  'try catch cleanup endtry select endselect at endat new end first last public protected private section definition implementation deferred data types constants methods class-methods ' +
  'write perform report start-of-selection module endmodule output input exec sql endexec define end-of-definition on change endon constructor others system-exceptions selection-screen ' +
  'lv_a ls-b lo->c( zcl=>d( <fs> sy-subrc = = . . . . , : : \' \' ` | " * 1 2.5 ( ) type of into table from where and').split(' ');

function addFormat(fn, base, vocab, n, f, argsOf) {
  const seen = new Set();
  function one(t) {
    const sets = argsOf(t);
    for (const args of sets) {
      const key = args.join('\u0001');
      if (seen.has(key)) continue;
      seen.add(key);
      run(fn, args, function () { return f.apply(null, args); });
    }
  }
  base.forEach(one);
  base.forEach(function (t) { one(t.replace(/\n/g, '\r\n')); one(t + '\n'); });
  for (let i = 0; i < n; i++) {
    const k = ri(10);
    if (k < 7) one(mutateN(pick(base), vocab));
    else if (k < 9) one(soup(vocab, 5 + ri(60)));
    else one(pick(base) + (chance(0.5) ? '\n' : ' ') + mutateN(pick(base), vocab));
  }
}
addFormat('sql', SQL_BASE, SQL_VOCAB, 700, F.sqlFormat, function (t) { return [[t]]; });
const INDENTS = ['  ', '    ', '\t', ''];
addFormat('xml', XML_BASE, XML_VOCAB, 600, F.xmlFormat, function (t) { return [[t, '  '], [t, pick(INDENTS)]]; });
addFormat('xmlmin', XML_BASE, XML_VOCAB, 500, F.xmlMinifyText, function (t) { return [[t]]; });
addFormat('abap', ABAP_BASE, ABAP_VOCAB, 800, F.abapFormat, function (t) { return [[t]]; });

// ================= JSON =================
function jsonRun(kind, text, indent) {
  let val;
  try { val = JSON.parse(text); }
  catch (err) {
    // V8 이 알려 주는 글자 위치. (parseJson 은 "line N column M" 을 먼저 보고 '\n' 만 세는데, 글에 \r 이 있으면 V8 은 \r 도 줄바꿈으로 세어서
    //  어긋난다. 편집기 안의 글에는 \r 이 없어 결과가 같으므로 여기서는 정확한 position 을 기준으로 삼는다)
    const msg = err.message; let pos = null, m;
    if ((m = /position (\d+)/.exec(msg))) pos = +m[1];
    return { status: 'jerr', result: pos == null ? -1 : pos };
  }
  if (kind === 'jval') return { status: 'ok', result: '' };
  if (kind === 'jsort') val = G.sortKeys(val);
  return { status: 'ok', result: kind === 'jmin' ? JSON.stringify(val) : JSON.stringify(val, null, indent) };
}
function addJson(kind, text, indent) {
  const args = kind === 'jmin' || kind === 'jval' ? [text] : [text, indent];
  const r = jsonRun(kind, text, indent);
  emit(kind, args, r.status, r.result);
}
const f64 = new Float64Array(1), u32 = new Uint32Array(f64.buffer);
function rdouble() {
  const k = ri(8);
  if (k === 0) return ri(2000) - 1000;
  if (k === 1) return (ri(2000000) - 1000000) / pick([10, 100, 1000, 8, 3, 7]);
  if (k === 2) return Math.pow(10, ri(80) - 40) * (rnd() + 0.1);
  if (k === 3) return pick([5e-324, 2.2250738585072014e-308, 2.225073858507201e-308, 1.7976931348623157e308, 9007199254740992, 9007199254740993, 1e21, 1e-7, 123456789012345680000, 0.000001, 1e-6, 4.35, 0.1 + 0.2, 1 / 3, 1e23, 5e-7, 1.5e300, 4294967296, 0.5, 2 ** 70, 2 ** -70, 2 ** 53 - 1, 2 ** 52 + 0.5]);
  for (;;) { u32[0] = ri(4294967296); u32[1] = ri(4294967296); if (k === 4) u32[0] = 0; if (k === 5) { u32[1] = (u32[1] & 0x800FFFFF) | ((1023 + ri(120) - 60) << 20); } if (isFinite(f64[0])) return f64[0]; }
}
function rnumText() {
  const k = ri(14);
  if (k === 0) return pick(['0', '-0', '0.0', '-0.0', '0e0', '0E+5', '-0e-3', '1e999', '-1e999', '1e-999', '1E400', '1e308', '1.8e308', '1.7976931348623159e308', '1.797693134862315807e308', '2.47e-324', '2.48e-324', '4.9e-324', '5e-324', '1e-400',
    '9007199254740993', '9007199254740995', '18014398509481986', '0.1000000000000000055511151231257827021181583404541015625', '1.00000000000000011102230246251565404236316680908203125', '1.00000000000000011102230246251565404236316680908203124', '1.00000000000000011102230246251565404236316680908203126',
    '123456789012345678901234567890', '0.' + '0'.repeat(400) + '1e400', '1' + '0'.repeat(400) + 'e-400', '1e21', '1e-7', '1.0', '100e-2', '0.000001', '0.0000001', '123e-20', '1E+2', '1e+21', '999999999999999900000', '1e99999999999', '1e-99999999999', '4.35', '0.30000000000000004']);
  const d = rdouble();
  switch (k) {
    case 1: return String(d);
    case 2: return d.toExponential(ri(20));
    case 3: return d.toPrecision(1 + ri(21));
    case 4: return Math.abs(d) < 1e21 ? d.toFixed(ri(20)) : String(d);
    case 5: return String(d).replace('e', 'E').replace('E+', chance(0.5) ? 'E' : 'E+');
    case 6: { let s = d.toPrecision(17); if (chance(0.5)) s = s.replace(/(\d)(e|$)/, function (_, a, b) { return a + String(ri(1000000)) + b; }); return s; }
    case 7: { const digs = Array.from({ length: 1 + ri(40) }, function () { return ri(10); }).join('').replace(/^0+(?=\d)/, ''); return (chance(0.3) ? '-' : '') + digs + (chance(0.5) ? '.' + Array.from({ length: 1 + ri(30) }, function () { return ri(10); }).join('') : '') + (chance(0.4) ? 'e' + pick(['', '+', '-']) + ri(330) : ''); }
    case 8: return String(ri(100000));
    case 9: return (ri(2000000) / 1000).toString();
    default: return String(d);
  }
}
const KEYS_SAFE = ['a', 'b', 'c', 'A', 'B', 'aa', 'ab', 'Ab', 'a1', 'a2', 'a10', 'a01', 'A2', 'b1', 'x_y', 'x-y', 'x.y', 'x y', '_x', '$x', '#x', '@x', 'id', 'Id', 'ID', 'name', 'Name', 'value', 'z', 'Z',
  '0', '1', '2', '10', '9', '01', '007', '4294967294', '4294967295', '4294967296', '-1', '1.5', '1e3', '12a', 'a12b3', 'a12b10',
  '가', '나', '다', '가나', '각', '간', '한글', '한국', '값', '이름', '이름2', '이름10', 'ㄱ', 'ㅎ', 'ㅏ', '가1', '가a', 'a가', '', ' ', '  a', 'a ', '!', '~', '[0]', '{x}', '(x)', 'x/y', 'x\\y', 'x:y', 'x;y', 'x,y', 'x?y', 'x"y', 'x\'y', 'x`y', 'x^y', 'x+y', 'x=y', 'x<y', 'x>y', 'x|y', 'x&y', 'x%y', 'x*y', 'x@y',
  'é', 'É', 'e', 'ñ', 'n', 'ü', 'Ａ', '１２', 'key', 'Key', 'KEY', 'key1', 'key02', 'key2', 'key10', '__proto__', 'constructor', 'toString', 'length'];
const KEYS_ANY = KEYS_SAFE.concat(['😀', '中', '一', 'あ', 'ア', 'α', 'Я', 'ß', 'æ', '\u00a0', '\t', '\n', '\u0000', '\ud800', '²', '①', '\u0301', 'ﬁ', 'ǆ', '€']);
function rjstr(keys) {
  if (keys && chance(0.9)) return JSON.stringify(pick(keys));
  // 정렬 테스트의 키는 C# 쪽이 ICU 와 같은 순서를 보장하는 글자(영문·숫자·ASCII 기호·한글)로만 만든다
  if (keys === KEYS_SAFE) return JSON.stringify(Array.from({ length: ri(6) }, function () { return chance(0.3) ? String.fromCharCode(0xAC00 + ri(11172)) : String.fromCharCode(32 + ri(95)); }).join(''));
  const k = ri(6);
  if (k === 0) return '"' + Array.from({ length: ri(6) }, function () { return pick(['\\n', '\\t', '\\"', '\\\\', '\\/', '\\b', '\\f', '\\r', '\\u0041', '\\u00e9', '\\uD83D\\uDE00', '\\ud800', '\\udc00', '\\uAC00', '\\u0000', '\\u001f', '\\u2028', 'x', '한', ' ']); }).join('') + '"';
  if (k === 1) return JSON.stringify(rstr(20)).replace(/\\u[0-9a-f]{4}/g, function (m) { return chance(0.5) ? m.toUpperCase().replace('\\U', '\\u') : m; });
  return JSON.stringify(rstr(12));
}
function rjson(depth, keys, style) {
  const k = ri(depth <= 0 ? 6 : 10);
  const ws = function () { return style === 0 ? '' : pick(['', '', ' ', '\n', '\t', '\r\n', '  ']); };
  if (k < 2) return rnumText();
  if (k < 4) return rjstr(null);
  if (k === 4) return pick(['true', 'false', 'null']);
  if (k === 5) return pick(['[]', '{}', '[ ]', '{ }', '[\n]', '{\n}']);
  if (k < 8) { const n = ri(5); return '[' + ws() + Array.from({ length: n }, function () { return rjson(depth - 1, keys, style); }).join(ws() + ',' + ws()) + ws() + ']'; }
  const n = ri(7);
  return '{' + ws() + Array.from({ length: n }, function () { return rjstr(keys) + ws() + ':' + ws() + rjson(depth - 1, keys, style); }).join(ws() + ',' + ws()) + ws() + '}';
}
const JSON_FIXED = ['', ' ', '\n', '{', '}', '[', ']', '{"a":}', '[1,]', '[1 2]', '"abc', '"a\\x"', '01', '-', '1.', '1e', 'tru', '{a:1}', '{"a" 1}', '[1]x', '"a\nb"', 'nul', '{"a":1,}', '\u00a0 1', '["\\u12"]', '{"a":1 "b"}', '.5', '+1',
  '[1,\n2,\n x]', '-x', '\ufeff1', '1 2', '[}', '"\\ud800"', '2e+', '[1e]', '--1', '"\t"', '{"a"', '{"a":', '[1,', '"\\', '"\\u', 'tr ue', '[nulll]', "['a']", '[1.5.5]', '{"a":1}}', '{"a":1,"a":2,"b":3,"a":4}', '{"b":1,"2":1,"a":1,"1":1,"4294967294":1,"4294967295":1,"01":1,"-1":1}',
  '{"__proto__":1,"a":2}', '{"__proto__":{"x":1},"a":2}', '{"a":{"__proto__":null,"b":[{"__proto__":[1]}]}}', '"\\ud83d\\ude00 \\ude00\\ud83d"', '[[[[[[[[[[[[1]]]]]]]]]]]]', '{"a":{"b":{"c":{"d":{}}}}}', 'null', 'true', 'false', '0', '-0', '""', '"한글"',
  '[1,2,3]\n', '  {"a" : [ ] , "b" : { } }  ', '{"":""}', '{"a":1,\r\n"b":2}', '[1,2', '{"a":[1,2,{"b":', '[1,,2]', '{,}', '{"a":1,,"b":2}', '[\u000b1]', '[1]\u000c', 'NaN', 'Infinity', '-Infinity', 'undefined', '0x10', '1_000', '"\\u00zz"', '"\\uD83D"', '{"a":"\\"}',
  '['.repeat(400) + ']'.repeat(400), '['.repeat(400) + '1' + ']'.repeat(399), '{"a":'.repeat(300) + '1' + '}'.repeat(300), '[' + Array.from({ length: 2000 }, function (_, i) { return i; }).join(',') + ']',
  '{"z":1,"y":{"b":2,"a":[{"d":1,"c":2}]},"x":null,"10":"ten","9":"nine","가":1,"A":1,"a":2}', '{"a":1,"A":2,"á":3,"Á":4,"a":5}', '{"k10":1,"k9":2,"k1":3,"K2":4,"k02":5,"k2":6}'];
JSON_FIXED.forEach(function (t) { addJson('jfmt', t, '  '); addJson('jmin', t); addJson('jsort', t, '  '); addJson('jval', t); });
for (let i = 0; i < 500; i++) { const t = rjson(4, chance(0.5) ? KEYS_ANY : null, ri(2)); addJson('jfmt', t, pick(['  ', '    ', '\t', '', ' ', '        ', '            ', '-->'])); if (i % 2) addJson('jmin', t); }
for (let i = 0; i < 400; i++) addJson('jmin', '[' + Array.from({ length: 25 }, rnumText).join(',') + ']');
for (let i = 0; i < 500; i++) addJson('jsort', rjson(4, KEYS_SAFE, ri(2)), pick(['  ', '    ', '\t', '']));
for (let i = 0; i < 700; i++) { // 깨진 JSON
  let t = rjson(3, KEYS_SAFE, ri(2));
  const k = ri(6), a = ri(t.length + 1);
  if (k === 0) t = t.slice(0, a);
  else if (k === 1) t = t.slice(0, a) + t.slice(a + 1 + ri(3));
  else if (k === 2) t = t.slice(0, a) + pick([',', ':', '"', '{', '}', '[', ']', '\n', '\\', 'x', '1', '.', '-', 'e', ' ', '\t', '\u00a0', 'null', '\'', '0']) + t.slice(a);
  else if (k === 3) t = t + pick([' ', '\n', ',', 'x', '}', ']', '1', '\ufeff']);
  else if (k === 4) t = pick([' ', '\n', ',', 'x', '{', '[', '-', '\ufeff']) + t;
  else t = mutate(t, [',', ':', '"', 'true', 'null', '1e5', '{}']);
  addJson('jval', t);
  if (i % 3 === 0) addJson('jfmt', t, '  ');
}

// ================= 변환 도구 =================
function conv(key, t, anyErr) { run('conv', [key, t], function () { return G.CONVERTERS[key](t); }, anyErr); }
for (let i = 0; i < 400; i++) {
  const s = i < 5 ? ['', ' ', 'a', '한글', '\ud800'][i] : rstr(40);
  conv('b64Enc', s);
  conv('htmlEsc', s);
  conv('uniEsc', s);
  conv('jsonStr', s);
  conv('urlEnc', s);
  const b = Buffer.from(s, 'utf8').toString('base64');
  conv('b64Dec', pick([b, b.replace(/=+$/, ''), b.replace(/\+/g, '-').replace(/\//g, '_'), b.replace(/(.{7})/g, '$1\n'), ' ' + b + '\u3000\n', b + '=', b.slice(0, -1), b.slice(1), b + pick(ODD), 'A' + b]));
  let safe = ''; for (const ch of s) { const c = ch.charCodeAt(0); safe += (ch.length === 1 && c >= 0xD800 && c <= 0xDFFF) ? '?' : ch; }
  const u = encodeURIComponent(safe);
  conv('urlDec', pick([u, u, u.toLowerCase(), u.replace(/%20/g, '+'), u.slice(0, ri(u.length + 1)), u.replace(/%/, '%%'), u + '%', u + '%4', u + '%zz', u + '%E3%81', u + '%C0%80', u + '%ED%A0%80', u + '%F4%90%80%80', u + '%F0%9F%98%80', u + '%80', u + '%FF', u + '%E3%81%8', u + '%e3%81%82x', s]));
  conv('uniUnesc', pick([G.CONVERTERS.uniEsc(s), s, s + '\\u00e9\\uAC00\\ud83d\\ude00', s + '\\u12', '\\u123g' + s, '\\\\u0041' + s, s.replace(/ /g, '\\u0020'), '\\U0041\\u004' + s]));
  const j = JSON.stringify(s);
  conv('jsonUnstr', pick([j, j, ' ' + j + '\n', j.slice(1, -1), '\u3000' + j.slice(1, -1) + '\ufeff', j + 'x', j.slice(0, -1), s, '"' + s, s + '"', j + j, 'a\\nb\\t\\u0041' + s.replace(/["\\\u0000-\u001f]/g, '')]));
  const digits = Array.from({ length: 7 + ri(9) }, function () { return ri(10); }).join('');
  conv('epochDate', pick([digits, String(1000000000 + ri(900000000)), String(1000000000 + ri(900000000)) + String(1000 + ri(9000)).slice(1), ' ' + String(600000000 + ri(400000000)) + '\n', String(1700000000000 + ri(100000000000)), digits + 'x', '-' + digits, '\u3000' + String(1600000000 + ri(100000000)) + '\ufeff', String(100000000 + ri(900000000)), s]));
}
// 무작위 바이트의 Base64 (UTF-8 이 아닌 경우 포함)
for (let i = 0; i < 200; i++) {
  const n = ri(12), b = Buffer.alloc(n);
  for (let k = 0; k < n; k++) b[k] = chance(0.5) ? ri(256) : 32 + ri(95);
  if (i % 5 === 0 && n >= 3) { b[0] = 0xEF; b[1] = 0xBB; b[2] = 0xBF; }
  conv('b64Dec', b.toString('base64'));
}
['', '=', '==', '===', '====', 'A', 'AA', 'AAA', 'AAAA', 'A=', 'A==', 'AA=', 'AA==', 'AAA=', 'AAA==', 'AAAA=', 'AAAA==', 'QQ', 'QR', 'QUJD', 'QUJD=', 'Q\nU\tJ D', 'QU=JD', '7ZWc6riA', '7ZWc6riA==', '-_-_', '+/+/', 'QUI*', '한글', '7ZWc6r'].forEach(function (t) { conv('b64Dec', t); });
['', '%', '%2', '%41', '%4g', 'a+b', '%E3%81%82', '%e3%81%82', '%E3%81', '%E3%81%', '%E3%81%2', '%E3%41%82', '%C3%A9', '%C0%AF', '%E0%80%80', '%ED%9F%BF', '%ED%A0%80', '%EF%BF%BF', '%F0%90%80%80', '%F0%8F%BF%BF', '%F4%8F%BF%BF', '%F4%90%80%80', '%F8%88%80%80%80', '%80', '%BF', '%FE', '%00', '%7F', '%25', '%2541', '100%', '한글%20x'].forEach(function (t) { conv('urlDec', t); });
['', '0', '123456789', '1234567890', '12345678901', '123456789012', '1234567890123', '12345678901234', '0000000000', '9999999999', '9999999999999', ' 1700000000 ', '1700000000.5', '1e9', '١٢٣٤٥٦٧٨٩٠', '1700000000\n', '\t1700000000123\t', '170000000 0'].forEach(function (t) { conv('epochDate', t); });

// ================= 구조 목록 =================
const OUTLINE_LINES = {
  abap: ['REPORT ztest.', 'report ztest. " 주석', 'CLASS lcl_a DEFINITION.', 'class lcl_a implementation.', 'CLASS lcl_b DEFINITION DEFERRED.', 'class lcl_c definition load.', 'CLASS zcl_x DEFINITION PUBLIC FINAL CREATE PUBLIC.', 'INTERFACE lif_a.', '  METHOD do_it.', '  method lif_a~run.', 'FORM main USING p TYPE i.', 'form x.', 'FUNCTION z_fm.', 'function-pool zfg.', 'MODULE status_0100 OUTPUT.', 'START-OF-SELECTION.', 'end-of-selection.', 'INITIALIZATION.', 'AT SELECTION-SCREEN.', 'at selection-screen on p_a.', 'AT SELECTION-SCREEN ON VALUE-REQUEST FOR p_file.', 'at selection-screen on block b1.', 'at selection-screen on radiobutton group g1.', 'at selection-screen on help-request for p_x.', 'at selection-screen output.', 'TOP-OF-PAGE.', 'end-of-page.', 'load-of-program.', 'AT USER-COMMAND.', 'at line-selection.', 'INCLUDE zincl. "x', 'include zincl', 'DEFINE my_macro.', 'program zp.', '  data x.', 'endclass.', '* class in comment', 'classes x.', 'method.', 'method', 'form. x', 'class lcl_x definition inheriting from lcl_y. "한글', 'CLASS lcl_z IMPLEMENTATION. * 별', 'report\tz\twith tabs.', 'at   selection-screen   on   p_b.', 'class 한글 definition.', 'formx.', 'form-x.', 'method a. method b.'],
  clike: ['class Foo {', 'export default class Bar extends Baz {', '  public static final class Inner {', 'interface IFoo<T> {', 'enum Color { Red }', 'struct P {', 'namespace A.B.C {', 'function foo(a, b) {', 'export async function* gen() {', 'function (x) {', 'function(){', 'const f = function(a) {', 'export const g = (a, b) => {', 'let h = async x => x', 'var k = async (a) => 1;', '  foo(a, b) {', '  async bar() {', 'public static void main(String[] args) {', '  private int get() const {', 'if (x) {', '  for (i = 0; i < n; i++) {', 'while(x){', '} else if (y) {', 'switch (x) {', 'int main(int argc, char** argv) {', 'void Foo::bar() {', 'func (s *Server) Run() error {', 'fn main() -> Result<(), Error> {', 'pub fn new(x: i32) -> Self {', 'def x() {', 'fun kotlin(a: Int): Int {', 'override fun toString(): String {', '\tget value() {', 'set value(v) {', 'constructor(a) {', 'static create(): Foo {', 'foo(a) throws IOException, X {', 'record Point(int x, int y) {', 'trait T {', 'impl T for S {', 'object O {', 'module M {', 'x = function() {', 'return foo(a) {', 'catch (e) {', 'foo();', 'foo() { return 1; }', 'template<typename T> T max(T a, T b) {', '한글함수(a) {', 'data class User(val n: String)', 'declare module "x" {', 'function $jq_1(a){', '~Foo() {', 'operator+(const A& a) {', 'List<Map<String, Integer>> build(int a, String... b) {', 'a.b.c(d) {', '          deep(a) {', '\t\t\t\t\t\t\t\t\t\tvery() {'],
  python: ['def foo(a, b):', 'async def bar():', 'class Foo(Base):', '    def method(self):', '\tdef tabbed(self):', 'class Foo:', 'def 한글():', 'defx():', 'x = 1', '  class Inner:', 'def  spaced  ():', '        async   def deep():'],
  sql: ['CREATE TABLE t (', 'create or replace procedure p_x as', 'CREATE OR ALTER FUNCTION dbo.fn(@a int)', 'create global temporary table tmp (', 'create temp table t2', 'CREATE UNIQUE INDEX ix ON t(a)', 'create clustered index ix2 on t(b)', 'create view v as', 'CREATE TRIGGER trg', 'create package body pkg as', 'create package pkg', 'create type ty', 'create sequence seq', 'create schema s', 'create synonym syn for x', 'create table if not exists "My Table" (', 'create table [dbo].[t3] (', 'CREATE PROC p2', 'select 1', 'create\ttable\ttabs(', 'create table 한글테이블', '  create   or   replace   view   v2', 'create nonclustered index i3 on t(c)', 'CREATE PACKAGE   BODY big'],
  markdown: ['# 제목', '## 둘째 제목 ##', '### h3   ', '#### h4 #', '##### h5', '###### h6', '####### h7', '#no space', '#  spaced  title  #  ', ' # indented', 'text', '# #', '#\ttab', '## a # b ##'],
  json: ['"a": {', '  "b": [', '    "c": {,', '      "d": [ ,', '        "e": {', '          "f": {', '"g": 1,', '"h": "{",', '"i" : { ', '\t"j": [', '\t\t\t"k": {', '{', '"": {', '"한글": ['],
  yaml: ['key: value', 'key:', '  nested: 1', '    deep: 2', 'a.b-c d: x', '- item: 1', 'key:value', '# c: d', '한글: 1', '_x: 1', '9k: 2', ' one: 1', 'url: http://x', 'k :', 'a b c:\tz'],
  ini: ['[section]', '  [ spaced ]', '[a][b]', 'key=value', '[]', '[한글]', '[unclosed', ';[c]', '\t[tab] ; c'],
  html: ['<h1>제목</h1>', '<H2 class="x">Sub <b>bold</b> x</H2>', '<h3>a</h3><h4>b</h4>', '<h1>mismatch</h2>', '<div id="main" class="c">', '<span class=a id = \'x\'>', '<script src="a.js">', '  <style>', '<body class="x">', '<head>', '<template id="t">', '<p>text</p>', '<h7>x</h7>', '<h1></h1>', '<my-el data-id="1" id="el">', '<hr id=x>', '<H1>대문자</h1>', '<a\u212a id="k">', '<h1\u212a>x</h1>', '<input name="id" value="id=\'q\'">', '<BODY>', '<Script>'],
  css: ['body {', '.a, .b > c {', '  .nested {', '@media (max-width: 600px) {', 'a { color: red; }', '}', '#id{', 'x' + 'y'.repeat(130) + ' {', 'a:hover   {   ', '{', '한글 {', 'a {}{', 'div::after {\t'],
  shell: ['function foo {', 'function foo-bar() {', 'foo() {', 'bar ()', '  baz ( ) {  ', ':label', '  :label2  ', 'FUNCTION Upper {', 'echo hi', 'function a.b:c {', ':: comment', 'x(){', 'function', 'foo() { echo; }', ': label3', 'function 한글 {'],
};
OUTLINE_LINES.javascript = OUTLINE_LINES.clike; OUTLINE_LINES.java = OUTLINE_LINES.clike;
function outline(lang, text) {
  run('outline', [lang, text], function () {
    const items = G.buildOutline({ lang: lang, text: text, ls: G.buildLs(text) });
    if (!items) return null;
    return items.map(function (it) { return [it.ln, it.kind, it.name, it.ind].join('\u0001'); }).join('\u0002');
  });
}
Object.keys(OUTLINE_LINES).forEach(function (lang) {
  const L = OUTLINE_LINES[lang];
  outline(lang, ''); outline(lang, L.join('\n')); outline(lang, L.join('\r\n')); outline(lang, L.map(function (l) { return '  ' + l; }).join('\n')); outline(lang, L.map(function (l) { return '\t' + l.toUpperCase(); }).join('\n\n'));
  outline(lang, L.map(function (l) { return l.toLowerCase() + '  '; }).join('\n') + '\n');
  outline(lang, L[0] + ' ' + 'x'.repeat(4000) + '\n' + L[0]);
  const all = Object.keys(OUTLINE_LINES).reduce(function (a, k) { return a.concat(OUTLINE_LINES[k]); }, []);
  for (let i = 0; i < 60; i++) {
    const n = 1 + ri(25), lines = [];
    for (let k = 0; k < n; k++) { let l = chance(0.75) ? pick(L) : pick(all); if (chance(0.5)) l = mutate(l, L); if (chance(0.2)) l = ' '.repeat(ri(40)) + l; lines.push(l); }
    outline(lang, lines.join(chance(0.9) ? '\n' : '\r\n'));
  }
});
outline('text', 'x'); outline('csv', 'a,b'); outline('log', 'x'); outline('', 'x');

// ================= 블록 짝 (ABAP) =================
function block(text, ln) {
  run('block', [text, ln], function () {
    const d = { lang: 'abap', text: text, ls: G.buildLs(text) };
    d.pos = d.ls[ln];
    state.toast = null; state.sel = null;
    let r;
    try { r = G.matchBlock(d); } catch (e) { return 'none'; } // JS 는 'constructor' 줄에서 TypeError 가 난다 → 짝 없음으로 본다
    if (!r) return 'none';
    if (state.sel != null) { const l = G.lineOf(d.ls, state.sel); return 'at:' + l + ':' + (state.sel - d.ls[l]); }
    return 'toast:' + state.toast;
  });
}
(function () {
  const texts = ABAP_BASE.filter(function (t) { return t.length < 3000; }).slice();
  for (let i = 0; i < 25; i++) texts.push(mutateN(pick(ABAP_BASE.filter(function (t) { return t.length < 2000; })), ABAP_VOCAB));
  for (let i = 0; i < 25; i++) texts.push(Array.from({ length: 5 + ri(30) }, function () { return ' '.repeat(ri(5)) + pick(['if x.', 'endif.', 'loop at t.', 'endloop.', 'do.', 'enddo.', 'while x.', 'endwhile.', 'case x.', 'endcase.', 'form f.', 'endform.', 'method m.', 'endmethod.', 'function f.', 'endfunction.', 'module m.', 'endmodule.', 'class c definition.', 'class c definition deferred.', 'endclass.', 'interface i.', 'endinterface.', 'try.', 'endtry.', 'write x.', '', '* if', '" endif', 'IF y. ENDIF.', 'ENDIF', 'if-x = 1.', 'constructor.', 'else.']); }).join('\n'));
  texts.forEach(function (t) { const n = t.split('\n').length; for (let ln = 0; ln < n && ln < 45; ln++) block(t, ln); });
})();

// ================= 두 탭 비교 =================
function diff(a, b, ws) {
  run('diff', [a, b, ws ? '1' : '0'], function () {
    const A = a.split('\n'), B = b.split('\n');
    const r = G.compareRows(A, B, ws);
    return r.rows.map(function (x) {
      let d = [0, 0, 0];
      if (x.t === 'chg') d = G.inlineDiff(A[x.l], B[x.r]);
      return [x.t, x.l == null ? -1 : x.l, x.r == null ? -1 : x.r, d[0], d[1], d[2]].join(',');
    }).join(';') + '|' + r.blocks.join(',') + '|' + [r.add, r.del, r.chg, r.rough ? 1 : 0].join(',');
  });
}
function lineMutate(text) {
  const L = text.split('\n');
  for (let k = 1 + ri(6); k > 0; k--) {
    const i = ri(L.length + 1), m = ri(7);
    if (m === 0) L.splice(i, 1 + ri(3));
    else if (m === 1) L.splice(i, 0, pick(L.length ? L : ['x']), 'new line ' + ri(5));
    else if (m === 2 && i < L.length) L[i] = L[i] + ' changed';
    else if (m === 3 && i < L.length) L[i] = '  ' + L[i].replace(/ /g, '   ') + '\t';
    else if (m === 4 && i < L.length) L[i] = L[i].replace(/\s+/g, pick([' ', '\u00a0', '\u3000', '\t']));
    else if (m === 5 && i < L.length) L[i] = mutate(L[i], ['x', 'y', '한']);
    else L.splice(i, 0, '');
  }
  return L.join('\n');
}
(function () {
  const bases = ABAP_BASE.concat(SQL_BASE, XML_BASE).filter(function (t) { return t.length < 4000; });
  diff('', '', false); diff('a', 'a', false); diff('a', 'b', false); diff('', 'a\nb', false); diff('a\nb', '', true); diff('a\n\n', 'a', false); diff(' a  b ', 'a b', true); diff(' a  b ', 'a b', false); diff('\u3000a\u00a0b\t', 'a b', true);
  for (let i = 0; i < 450; i++) { const a = pick(bases); diff(a, chance(0.1) ? pick(bases) : lineMutate(a), chance(0.4)); }
  for (let i = 0; i < 60; i++) { // 낱말 수가 적은 무작위 줄: 같은 줄이 많이 겹친다
    const mk = function (n) { return Array.from({ length: n }, function () { return pick(['a', 'b', 'c', 'd', ' a', 'a ', '']); }).join('\n'); };
    diff(mk(ri(80)), mk(ri(80)), chance(0.5));
  }
  const big = Array.from({ length: 3000 }, function (_, i) { return 'line ' + (i % 700) + ' ' + (i * 7 % 13); });
  const big2 = big.slice(); for (let i = 0; i < 200; i++) { const k = ri(big2.length); if (chance(0.5)) big2.splice(k, 1); else big2.splice(k, 0, 'ins ' + i); }
  diff(big.join('\n'), big2.join('\n'), false);
  const u1 = Array.from({ length: 2500 }, function (_, i) { return 'left ' + i; }), u2 = Array.from({ length: 2500 }, function (_, i) { return 'right ' + i; });
  diff('head\n' + u1.join('\n') + '\ntail', 'head\n' + u2.join('\n') + '\ntail', false); // 계산량 상한을 넘겨 '대략적으로' 가 된다
  diff(u1.slice(0, 900).join('\n'), u2.slice(0, 900).join('\n') + '\n' + u1.slice(300, 500).join('\n'), false);
})();
for (let i = 0; i < 400; i++) {
  const a = rstr(30); let b = chance(0.1) ? rstr(30) : mutate(a, ['x', '한', ' ']);
  if (chance(0.1)) b = a;
  run('inline', [a, b], function () { return G.inlineDiff(a, b).join(','); });
}

// ================= CSV =================
function rowsEnc(rows) { return rows.map(function (r) { return [r.length].concat(r).join('\u0001'); }).join('\u0002'); }
function rfield() { const k = ri(10); return k < 4 ? pick(['a', 'b', '1', '2.5', '', '한글', 'x y']) : k < 6 ? pick(['a,b', 'a\tb', 'a;b', 'a|b', '"q"', 'l1\nl2', ' lead', 'trail ', '\u3000', '""', 'a"b', '\r', 'a\r\nb', '\u00a0x']) : rstr(8).replace(/[\u0001\u0002]/g, ''); }
function rrows() { return Array.from({ length: ri(6) }, function () { return Array.from({ length: 1 + ri(5) }, rfield); }); }
for (let i = 0; i < 400; i++) {
  const del = pick([',', ',', '\t', ';', '|', '', ',,']);
  const rows = rrows();
  run('csvser', [rowsEnc(rows), del], function () { return G.serializeCsv(rows, del); });
  let text = G.serializeCsv(rows, pick([',', '\t', ';', '|']));
  if (chance(0.4)) text = mutate(text, ['"', ',', '\n', '""', '\t', ';', '|', '"\n']);
  if (chance(0.2)) text += '\n';
  if (chance(0.1)) text = text.replace(/\n/g, '\r\n');
  text = text.replace(/[\u0001\u0002]/g, '');
  run('csvparse', [text, del], function () { return rowsEnc(G.parseCsv(text, del)); });
  const name = pick(['a.csv', 'a.tsv', 'A.TSV', 'x.tsv.txt', '', 'tsv', '.tsv', 'a.Tsv', 'a.t\u017fv']);
  run('delim', [text, name], function () { return G.detectDelim(text, name); });
}
['', '\n', 'a', 'a,b\n', '"a', '"a""', 'a"b"c', '"a"b', ',', ',\n,', '\n\n', '"\n"', 'a,"b\nc",d\ne', 'x\r\ny', '""', '"",""', ' "a"', '"a" ,b'].forEach(function (t) { run('csvparse', [t, ','], function () { return rowsEnc(G.parseCsv(t, ',')); }); });
run('delim', [Array.from({ length: 10 }, function (_, i) { return i < 5 ? 'a,b' : 'a;b;c;d;e;f'; }).join('\n'), 'x.csv'], function () { return G.detectDelim(Array.from({ length: 10 }, function (_, i) { return i < 5 ? 'a,b' : 'a;b;c;d;e;f'; }).join('\n'), 'x.csv'); });
run('delim', ['x'.repeat(4999) + ';;;;' + ',,', ''], function () { return G.detectDelim('x'.repeat(4999) + ';;;;' + ',,', ''); });

// ================= JS 문자열 동작 (보조 함수) =================
for (let base = 0; base < 0x10000; base += 128) {
  let s = '';
  for (let c = base; c < base + 128; c++) { if (c >= 0xD800 && c <= 0xDFFF) continue; s += String.fromCharCode(c) + ' '; }
  if (!s) continue;
  run('upper', [s], function () { return s.toUpperCase(); });
  run('lower', [s], function () { return s.toLowerCase(); });
}
for (let i = 0; i < 300; i++) {
  const s = pick(['', ' ', '\u00a0', '\u3000', '\ufeff', '\u2028', '\u0085', '\u200b', '\u180e', '\t\n\v\f\r', '\u1680\u2000\u200a\u202f\u205f']) + rstr(10) + pick(['', ' ', '\u00a0', '\u3000', '\ufeff', '\u2029', '\u0085', '\u200b', '\n']);
  run('trim', [s], function () { return s.trim(); });
}
// 키 정렬(collator) 직접 비교: 영문·숫자·기호·한글
for (let i = 0; i < 1500; i++) {
  const mk = function () { return chance(0.6) ? pick(KEYS_SAFE) : Array.from({ length: 1 + ri(4) }, function () { return pick(['a', 'B', 'c', '1', '2', '10', '0', '가', '나', '한', '_', '-', '.', ' ', 'x', 'Z', '9', '00']); }).join(''); };
  const a = mk(), b = mk();
  run('coll', [a, b], function () { const c = G.collator.compare(a, b); return c < 0 ? -1 : c > 0 ? 1 : 0; });
}

fs.mkdirSync(path.dirname(outFile), { recursive: true });
fs.writeFileSync(outFile, out.join('\n') + '\n');
console.log('기대값 ' + out.length + '건 → ' + outFile);
console.log(Object.keys(counts).map(function (k) { return k + ' ' + counts[k]; }).join(', '));
