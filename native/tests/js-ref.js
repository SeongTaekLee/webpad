// 원본(index.html)의 CSV·정렬·비교 함수를 그대로 꺼내 무작위 입력에 돌린 결과를 tests/out/js-ref.json 에 쓴다.
// C# 시험(CsvGridTest / DiffViewTest)이 이 파일을 읽어 같은 결과가 나오는지 견준다.
//   node native/tests/js-ref.js
'use strict';
const fs = require('fs');
const path = require('path');
const html = fs.readFileSync(path.join(__dirname, '..', '..', 'index.html'), 'utf8');
function between(a, b) { const s = html.indexOf(a); if (s < 0) throw new Error('못 찾음: ' + a); const e = html.indexOf(b, s); if (e < 0) throw new Error('못 찾음: ' + b); return html.slice(s, e); }
function line(m) { const s = html.indexOf(m); if (s < 0) throw new Error('못 찾음: ' + m); return html.slice(s, html.indexOf('\n', s)); }

const src = [
  between('function parseCsv(', 'var grid='),
  between('function detectDelim(', 'function findOpenDoc('),
  line('function tsvField('),
  line('function colName('),
  line('var collator='),
  between('function diffLines(', 'var cmp=null;'),
  'function docLines(d){ return d.text.split("\\n"); }',
  'function compareRows(a, b, WS){ var $=function(){ return { checked:WS }; };',
  between('var A=docLines(a), B=docLines(b)', 'cmp={'),
  '  return { rows:rows, blocks:blocks, add:add, del:del, chg:chg, rough:r.rough }; }',
  'return { parseCsv:parseCsv, serializeCsv:serializeCsv, detectDelim:detectDelim, tsvField:tsvField, colName:colName, collator:collator, compareRows:compareRows };',
].join('\n');
const F = new Function(src)();

// 씨앗이 정해진 난수 (mulberry32)
let seed = 20261228;
function rnd() { seed |= 0; seed = seed + 0x6D2B79F5 | 0; let t = Math.imul(seed ^ seed >>> 15, 1 | seed); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }
function ri(n) { return Math.floor(rnd() * n); }
function pick(a) { return a[ri(a.length)]; }

// ---- CSV ----
const DELS = [',', '\t', ';', '|'];
const BITS = ['a', 'b', 'cd', '1', '23', '가', '나다', ' ', '"', '""', ',', ';', '\t', '|', '\n', '\r', 'x y', '', '', '\u00a0', '\u3000', "'", '한글 값', '0.5', '-'];
function rndText() {
  let n = ri(40), s = '';
  for (let i = 0; i < n; i++) s += pick(BITS);
  return s;
}
function rndCell() { let n = ri(4), s = ''; for (let i = 0; i < n; i++) s += pick(BITS); return s; }
const csv = [];
function addCsv(text, del) {
  const rows = F.parseCsv(text, del);
  csv.push({ text, del, rows, ser: F.serializeCsv(rows, del), detect: F.detectDelim(text, ''), detectTsv: F.detectDelim(text, 'x.TSV') });
}
['', 'a', 'a,b\n1,2', 'a,b\n1,2\n', '"a,b",c\n"x""y","line1\nline2"', '""', 'a,""', '"a"b,c', 'a"b,c', ' a, b ', 'a;b;c\n1;2;3', 'a\tb\n1\t2', '이름,값\n홍길동,10\n', 'a,b,c\n1\n1,2,3,4\n', '\n\n', ',\n,', 'a|b|c', '"열린 따옴표,b\nc,d']
  .forEach(t => DELS.forEach(d => addCsv(t, d)));
for (let i = 0; i < 400; i++) addCsv(rndText(), pick(DELS));
// 행렬 → 글 → 행렬 (쓰기 쪽 검사)
const ser = [];
for (let i = 0; i < 300; i++) {
  const rows = [], nr = 1 + ri(5), del = pick(DELS);
  for (let r = 0; r < nr; r++) { const row = [], nc = 1 + ri(5); for (let c = 0; c < nc; c++) row.push(rndCell()); rows.push(row); }
  const text = F.serializeCsv(rows, del);
  ser.push({ rows, del, text, tsv: rows.map(r => r.map(F.tsvField).join('\t')).join('\n') });
}
const colNames = [0, 1, 25, 26, 27, 51, 52, 701, 702, 703, 18277, 18278].map(i => [i, F.colName(i)]);

// ---- 정렬 (collator) ----
const SORT_BITS = ['a', 'A', 'b', 'B', 'z', 'ab', '1', '2', '10', '9', '02', '007', '100', ' ', '가', '나', '다', '한', '힣', '강', 'x', 'Y', 'k', '0'];
const sort = [];
for (let i = 0; i < 300; i++) {
  const items = [], n = 2 + ri(14);
  for (let k = 0; k < n; k++) { let s = '', m = ri(5); for (let q = 0; q < m; q++) s += pick(SORT_BITS); items.push(s); }
  sort.push({ items, asc: items.slice().sort(F.collator.compare), desc: items.slice().sort(F.collator.compare).reverse() });
}
sort.push((function () { const items = ['item10', 'item9', 'Item1', 'item01', '', 'apple', 'Apple', '사과', '배', '10', '9', '1a', 'a1', 'a 1', 'ab', '가a', '가나', 'a가', 'ab ', ' b']; return { items, asc: items.slice().sort(F.collator.compare), desc: items.slice().sort(F.collator.compare).reverse() }; })());

// ---- 비교 ----
const LINES = ['alpha', 'beta', 'gamma', '  indent', 'indent', 'a  b', 'a b', '', ' ', 'x', 'y', '한글 줄', '한글  줄 ', 'end'];
function rndDoc() { const n = ri(14), l = []; for (let i = 0; i < n; i++) l.push(pick(LINES)); return l.join('\n'); }
function mutate(t) {
  const l = t.split('\n'), k = ri(4);
  for (let i = 0; i < k; i++) { const at = ri(l.length + 1), op = ri(3); if (op === 0) l.splice(at, 0, pick(LINES)); else if (op === 1 && l.length > 1) l.splice(Math.min(at, l.length - 1), 1); else l[Math.min(at, l.length - 1)] = pick(LINES); }
  return l.join('\n');
}
const diff = [];
function addDiff(a, b, ws) {
  const r = F.compareRows({ text: a }, { text: b }, ws);
  diff.push({ a, b, ws, rows: r.rows.map(x => x.t[0] + ':' + (x.l == null ? -1 : x.l) + ':' + (x.r == null ? -1 : x.r)).join('|'), blocks: r.blocks, add: r.add, del: r.del, chg: r.chg, rough: r.rough });
}
addDiff('', '', false); addDiff('a', 'a', false); addDiff('a', 'b', false); addDiff('a\nb\nc', 'a\nc', false); addDiff('a\nc', 'a\nb\nc', false);
addDiff('a\nb\nc\nd', 'a\nB\nc\nx\ny\nd', false); addDiff('  a\nb', 'a\nb  ', true); addDiff('  a\nb', 'a\nb  ', false);
for (let i = 0; i < 300; i++) { const a = rndDoc(); addDiff(a, rnd() < 0.7 ? mutate(a) : rndDoc(), rnd() < 0.4); }
// 차이가 아주 많은 경우(대략 표시로 넘어가는지)
(function () { const a = [], b = []; for (let i = 0; i < 40000; i++) { a.push('L' + i); b.push('R' + i); } addDiff(a.join('\n'), b.join('\n'), false); })();

const out = path.join(__dirname, 'out');
fs.mkdirSync(out, { recursive: true });
fs.writeFileSync(path.join(out, 'js-ref.json'), JSON.stringify({ csv, ser, colNames, sort, diff }));
console.log('js-ref.json: csv ' + csv.length + ', ser ' + ser.length + ', sort ' + sort.length + ', diff ' + diff.length);
