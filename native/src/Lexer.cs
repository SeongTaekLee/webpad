// WebPad 문법 색칠 — index.html 의 "문법 정의"·"색칠" 부분을 Scintilla 컨테이너 렉서로 옮긴 것.
// JS 의 tokenize()/tokGeneric()/tokHtml()/tokMd()/tokCsv()/tokIni()/tokLog() 와 글자 단위로 같은 결과를 낸다
// (native\tests\run-lexer.cmd 가 원본 JS 와 비교한다).
//
// 스타일 번호 ↔ JS 토큰 클래스 (.t-*)
//    0 Default   (클래스 없음)        7 Function  t-f      14 Heading  t-h
//    1 Keyword   t-k (굵게)           8 Operator  t-o      15 Csv0     t-v0
//    2 Type      t-t                  9 Property  t-p      16 Csv1     t-v1
//    3 Builtin   t-b                 10 Tag       t-g      17 Csv2     t-v2
//    4 String    t-s                 11 Attribute t-a      18 Csv3     t-v3
//    5 Comment   t-c                 12 Error     t-err    19 Csv4     t-v4
//    6 Number    t-n                 13 Warning   t-warn   20 Csv5     t-v5
//
// 줄 상태(SCI_SETLINESTATE; 그 줄이 끝난 뒤의 상태 = 다음 줄이 물려받는 상태)
//    0            : 없음
//    1 + b        : 일반 문법의 b 번째 블록 주석 안 / HTML 의 <!-- --> 안(1) / Markdown 코드 울타리 안(1)
//    1000 + k     : 길이순으로 정렬한 문자열 따옴표 목록의 k 번째(여러 줄 문자열) 안
//
// C# 5 (csc v4.0.30319) 로 컴파일한다.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Xml;

public class LangDef {
  public string Id, Name;              // Name = 언어 고르기에 보이는 이름 (JS 와 같은 글자)
  public string LineComment;           // "주석 켜기/끄기"가 쓰는 기호 (JS 의 comment, 뒤 공백 포함). 없으면 null
  public string BlockStart, BlockEnd;  // JS 의 comment 가 "여는|닫는" 꼴일 때(HTML, CSS)만. 아니면 null
  public bool IgnoreCase;
  public string[] Words;               // 자동 완성에 내놓는 단어: 키워드 → 타입 → 내장 순서 (IgnoreCase 면 소문자)
  // ---- 덤 ----
  public string[] Keywords, Types, Builtins; // Words 를 종류별로 나눈 것 (JS 의 '키워드'·'타입'·'내장' 꼬리표)
  public string[] Extensions;          // 이 문법으로 여는 확장자 (소문자, 점 없음)
  public bool CommentAtColumnZero;     // 주석 기호를 줄 맨 앞(0열)에 두는 문법 (ABAP 의 *, UDL 의 colStart)
  public bool IsUserDefined;           // Notepad++ UDL 에서 불러온 문법
}

// ---- 안쪽에서 쓰는 문법 정의 (JS 의 SPECS 한 항목 / compileLang 결과) ----
internal class LangSpec {
  public string Id, Name, Comment, Kw, Ty, Bi;
  public string[] Exts, ColStart, Line, Strings, Multi;
  public string[][] Block;
  public bool Plain, Ci, Esc = true, Dbl, KeyStr, KeyColon, User;
  public int Tok, WordRe;
}
internal class CLang {
  public const int TokGeneric = 0, TokHtml = 1, TokMd = 2, TokCsv = 3, TokIni = 4, TokLog = 5;
  public const int WordDefault = 0, WordAbap = 1, WordCss = 2, WordYaml = 3;
  public string Id;
  public bool Plain, Ci, Esc, Dbl, KeyStr, KeyColon, IsCss, Multiline;
  public int Tok, WordRe;
  public string[] Exts, ColStart, Line, LineLower, Strings;
  public bool[] LineWordy, StrMulti;
  public string[][] Block;
  public HashSet<string> Kw, Ty, Bi;
  public LangDef Def;
}

public static class Langs {
  const string UdlError = "UserLang 정의를 찾지 못했어요";
  static readonly List<CLang> builtin = new List<CLang>();
  static readonly List<CLang> udl = new List<CLang>(); // 새로 불러온 것이 앞 (JS 의 specs.unshift)
  static List<LangDef> all = new List<LangDef>();
  static Dictionary<string, CLang> map = new Dictionary<string, CLang>();
  static CLang plain;
  internal static int Version; // 문법 목록이 바뀔 때마다 오른다 (붙어 있는 편집기가 다시 칠하게)

  // <words> index.html 의 SPECS 에서 그대로 뽑은 단어 목록 (native\tests\gen-lexer-expected.js --words)
  const string W_abap_kw = "abbreviated abs abstract abstractfinal accept accepting according acos actual add add-corresponding additions adjacent after aliases all allocate analyzer and append appending as ascending ascendingdescending asin assign assigning at atan attribute authority-check avg back backgound before begin between biglittle binary bit blank block break-point buffer by bypassing byte bytecharacter ca call case caserespecting casting catch ceil centered chain change changing character check checkbox checkboxsymboliconline class class-data class-events class-methods cleanup clear client clock close cn co code col_background col_heading col_normal col_total collect color column comment commit common communication comparing component components compute concatenate condense constants context contexts continue control controls conversion convert cos cosh count country county cp create cs currency current cursor customer-function data database dataset date deallocate decimals default defaultutf-8non-unicode deferred define defining definition delete deleting demand descending describe destination dialog directory distance distinct divide divide-corresponding do duplicate duplicates during dynamic edit editor-call else elseif encoding end end-of-definition end-of-page end-of-selection end-of_file endat endcase endcatch endchain endclass enddo endexec endform endfunction endian endif ending endinterface endloop endmethod endmodule endon endprovide endselect endtry endwhile entries eq errors event events exception exception-table exceptions exclude excluding exec exit exit-command exp export exporting extended extension extract fetch field field-groups field-symbols fieldsno filter final find first floor for form format forwardbackward found frac frame free friends from fs function function-pool ge get giving group gt handler hashed having header heading help-id hide highlow hold hotspot icon id if ignoring immediately implementation import importing in include increment index index-line inheriting init initial initialization inner innerleft insert instances intensified interface interfaces intervals into intoappending inverted-date is itab join keeping key keys kind language last le leading leave left left-justified leftright leftrightcircular legacy length like line line-count line-selection line-size lines list list-processing load load-of-program local locale log log10 loop lower lt margin mark mask match max maximum memory message message-id messages method methods min mod mode modein modif modifier modify module move move-corresponding multiply multiply-corresponding na ne new new-line new-page next no- no-display no-extension no-gap no-gaps no-headingwith-heading no-scrolling no-scrollingscrolling no-titlewith-title no-zero nodes nodetable non not np ns number object obligatory occurence occurences occurs of off offset on only onoff open option optional or order others outer output-length overlay pack package page pagelast pageof pagepage pages parameter parameter-table parameters part perform performing pf-status pfn places pos_high pos_low position positions primary print print-control private process program property protected provide public publicprotectedprivate pushbutton put quickinfo radiobutton raise raising range ranges read receive receiving redefinition ref reference refresh reject renaming replace replacement report reserve reset resolution results return returning right right-justified rollback rows run scan screen screen-group1 screen-group2 screen-group3 screen-group4 screen-group5 screen-input screen-intensified scroll scroll-boundary search section select select-options selection selection-screen selection-set selection-table selections send separated set shared shift sign sin single singledistinct sinh size skip sort sortable space specified split sql sqrt stable stamp standard start start-of-page start-of-selection starting statics step-loop stop strlen structure submit subtract subtract-corresponding suffix sum supply suppress symbols system-exceptions table tablename tables tableview tan tanh task text then time times title titlebar to top-of-page topic trailing transaction transfer transformation translate trunc try type type-pool type-pools typelike types uline union unique unit until up update upper upperlower user-command using value values vary varying version via wait when where while window with work write xstrlen zone abstract add-corresponding adjacent aliases append appending ascending assign assigning authority-check begin between binary break-point by call case casting catch changing check class class-data class-methods cleanup clear close collect commit concatenate condense constants continue corresponding create data define definition delete describe descending do else elseif end end-of-selection endcase endclass enddo endform endfunction endif endinterface endloop endmethod endmodule endselect endtry endwhile entries events exceptions exit exporting field-symbols fields final find for form free from function get group having if implementation import importing in include initial initialization inner insert interface into is join key leave left like lines loop method methods modify module move move-corresponding new not of on open optional or order others outer parameters perform private protected public raise raising range ranges read receiving redefinition refresh replace report return returning rollback select select-options selection-screen set shift single sort sorted split standard start-of-selection statics submit table tables then to transporting try type types unique unassign up update using value when where while with work write";
  const string W_abap_ty = "abap_bool c d decfloat16 decfloat34 f i int1 int2 int8 n p string t x xstring xsequence clike csequence numeric simple any ref hashed occurs";
  const string W_abap_bi = "abap_true abap_false space me super sy-subrc sy-tabix sy-index sy-datum sy-uzeit sy-uname sy-langu sy-dbcnt sy-mandt sy-tcode sy-repid sy-ucomm sy-msgid sy-msgno sy-msgty sy-msgv1 sy-msgv2 sy-msgv3 sy-msgv4 sy-cprog sy-batch sy-sysid eq ne lt gt le ge co cn ca na cs ns cp np bt cond switch conv cast exact reduce filter line_exists line_index strlen xstrlen boolc xsdbool escape shift_left shift_right substring concat_lines_of matches contains to_upper to_lower";
  const string W_sql_kw = "add all alter and any as asc begin between by case cascade check column commit constraint create cross current database declare default delete desc distinct drop else end except exec execute exists fetch for foreign from full function go grant group having if in index inner insert intersect into is join key left like limit merge not null of offset on or order outer over partition primary procedure references replace return returns revoke right rollback rownum select set table then to top transaction trigger truncate union unique update use using values view when where while with";
  const string W_sql_ty = "int integer bigint smallint tinyint decimal numeric number float real double char varchar varchar2 nvarchar nchar text clob blob date time timestamp datetime boolean bit binary varbinary";
  const string W_sql_bi = "count sum avg min max coalesce nvl ifnull isnull cast convert concat substring substr trim ltrim rtrim upper lower length len round floor ceil abs now sysdate getdate current_date current_timestamp row_number rank dense_rank lag lead decode to_char to_date to_number true false";
  const string W_javascript_kw = "async await break case catch class const continue debugger default delete do else export extends finally for from function if import in instanceof let new of return static super switch this throw try typeof var void while with yield interface type enum implements private public protected readonly declare namespace abstract as";
  const string W_javascript_ty = "string number boolean any unknown never object Array Promise Map Set Date RegExp Error";
  const string W_javascript_bi = "true false null undefined NaN Infinity console window document JSON Math Object";
  const string W_java_kw = "abstract break case catch class const continue default do else enum extends final finally for goto if implements import instanceof interface native new package private protected public return static super switch synchronized this throw throws transient try volatile while using namespace struct typedef sizeof func var let fn impl pub mod match val fun override";
  const string W_java_ty = "int long short byte char float double boolean void string bool String Integer List Map unsigned signed auto";
  const string W_java_bi = "true false null nullptr nil System";
  const string W_python_kw = "and as assert async await break class continue def del elif else except finally for from global if import in is lambda nonlocal not or pass raise return try while with yield match case";
  const string W_python_ty = "int float str bool list dict set tuple bytes object";
  const string W_python_bi = "True False None self print len range open enumerate zip map filter sorted isinstance super";
  const string W_json_bi = "true false null";
  const string W_css_bi = "important inherit initial none auto";
  const string W_yaml_bi = "true false null yes no on off";
  const string W_shell_kw = "if then else elif fi for do done while case esac function in return exit echo set goto call shift setlocal endlocal param foreach not exist errorlevel";
  const string W_shell_bi = "true false";
  // </words>

  static Langs() {
    Add(new LangSpec { Id = "text", Name = "일반 텍스트", Exts = E("txt"), Plain = true });
    Add(new LangSpec { Id = "abap", Name = "ABAP", Exts = E("abap prog clas intf fugr incl"), Ci = true, ColStart = new[] { "*" }, Line = new[] { "\"" },
      Strings = new[] { "'", "`", "|" }, Esc = false, Dbl = true, Comment = "*", WordRe = CLang.WordAbap, Kw = W_abap_kw, Ty = W_abap_ty, Bi = W_abap_bi });
    Add(new LangSpec { Id = "sql", Name = "SQL", Exts = E("sql ddl prc pks pkb hdbprocedure"), Ci = true, Line = new[] { "--" }, Block = Blk("/*", "*/"),
      Strings = new[] { "'", "\"" }, Dbl = true, Comment = "-- ", Kw = W_sql_kw, Ty = W_sql_ty, Bi = W_sql_bi });
    Add(new LangSpec { Id = "javascript", Name = "JavaScript / TS", Exts = E("js mjs cjs jsx ts tsx"), Line = new[] { "//" }, Block = Blk("/*", "*/"),
      Strings = new[] { "`", "\"", "'" }, Multi = new[] { "`" }, Comment = "// ", Kw = W_javascript_kw, Ty = W_javascript_ty, Bi = W_javascript_bi });
    Add(new LangSpec { Id = "java", Name = "Java / C 계열", Exts = E("java c h cpp hpp cc cs go kt swift rs php"), Line = new[] { "//" }, Block = Blk("/*", "*/"),
      Strings = new[] { "\"", "'" }, Comment = "// ", Kw = W_java_kw, Ty = W_java_ty, Bi = W_java_bi });
    Add(new LangSpec { Id = "python", Name = "Python", Exts = E("py pyw"), Line = new[] { "#" }, Strings = new[] { "\"\"\"", "'''", "\"", "'" },
      Multi = new[] { "\"\"\"", "'''" }, Comment = "# ", Kw = W_python_kw, Ty = W_python_ty, Bi = W_python_bi });
    Add(new LangSpec { Id = "json", Name = "JSON", Exts = E("json jsonc json5 geojson har"), Line = new[] { "//" }, Block = Blk("/*", "*/"),
      Strings = new[] { "\"" }, KeyStr = true, Bi = W_json_bi });
    Add(new LangSpec { Id = "html", Name = "HTML / XML", Exts = E("html htm xml xsd xsl xslt svg vue wsdl config xaml"), Tok = CLang.TokHtml, Comment = "<!--|-->" });
    Add(new LangSpec { Id = "css", Name = "CSS", Exts = E("css scss less"), Block = Blk("/*", "*/"), Strings = new[] { "\"", "'" }, KeyColon = true,
      Comment = "/*|*/", WordRe = CLang.WordCss, Bi = W_css_bi });
    Add(new LangSpec { Id = "markdown", Name = "Markdown", Exts = E("md markdown"), Tok = CLang.TokMd });
    Add(new LangSpec { Id = "csv", Name = "CSV", Exts = E("csv tsv"), Tok = CLang.TokCsv });
    Add(new LangSpec { Id = "ini", Name = "INI / 설정", Exts = E("ini cfg conf properties toml env inf reg"), Tok = CLang.TokIni, Comment = "; " });
    Add(new LangSpec { Id = "yaml", Name = "YAML", Exts = E("yml yaml"), Line = new[] { "#" }, Strings = new[] { "\"", "'" }, KeyColon = true,
      Comment = "# ", WordRe = CLang.WordYaml, Bi = W_yaml_bi });
    Add(new LangSpec { Id = "shell", Name = "Shell / Batch", Exts = E("sh bash bat cmd ps1 psm1"), Ci = true, Line = new[] { "#", "rem ", "::" },
      Strings = new[] { "\"", "'" }, Comment = "# ", Kw = W_shell_kw, Bi = W_shell_bi });
    Add(new LangSpec { Id = "log", Name = "로그", Exts = E("log out trc"), Tok = CLang.TokLog });
    Rebuild();
  }
  static string[] E(string s) { return s.Split(' '); }
  static string[][] Blk(string a, string b) { return new[] { new[] { a, b } }; }
  static void Add(LangSpec s) { builtin.Add(Compile(s)); }

  // JS 의 /\s/ 와 trim() 이 공백으로 보는 글자
  internal static bool IsSp(char c) {
    if (c == ' ' || (c >= '\t' && c <= '\r')) return true;
    if (c < 0xA0) return false;
    return c == 0xA0 || c == 0x1680 || (c >= 0x2000 && c <= 0x200A) || c == 0x2028 || c == 0x2029 || c == 0x202F || c == 0x205F || c == 0x3000 || c == 0xFEFF;
  }
  internal static string JsTrim(string s) {
    int a = 0, b = s.Length;
    while (a < b && IsSp(s[a])) a++;
    while (b > a && IsSp(s[b - 1])) b--;
    return s.Substring(a, b - a);
  }
  // JS 의 s.split(/\s+/) 에서 빈 조각을 뺀 것
  internal static List<string> JsWords(string s) {
    var r = new List<string>();
    int i = 0, n = s.Length;
    while (i < n) {
      while (i < n && IsSp(s[i])) i++;
      int j = i;
      while (j < n && !IsSp(s[j])) j++;
      if (j > i) r.Add(s.Substring(i, j - i));
      i = j;
    }
    return r;
  }
  // JS 의 wordSet: 넣은 순서를 지키는 집합
  static HashSet<string> WordSet(string s, bool ci, out string[] ordered) {
    var set = new HashSet<string>(StringComparer.Ordinal);
    var list = new List<string>();
    if (s != null) foreach (string w0 in JsWords(s)) {
      string w = ci ? w0.ToLowerInvariant() : w0;
      if (set.Add(w)) list.Add(w);
    }
    ordered = list.ToArray();
    return s == null ? null : set;
  }

  // JS 의 compileLang
  static CLang Compile(LangSpec s) {
    var L = new CLang();
    L.Id = s.Id; L.Plain = s.Plain; L.Ci = s.Ci; L.Esc = s.Esc; L.Dbl = s.Dbl; L.KeyStr = s.KeyStr; L.KeyColon = s.KeyColon;
    L.IsCss = s.Id == "css"; L.Tok = s.Tok; L.WordRe = s.WordRe; L.Exts = s.Exts ?? new string[0];
    L.ColStart = (s.ColStart != null && s.ColStart.Length > 0) ? s.ColStart : null;
    L.Line = (s.Line != null && s.Line.Length > 0) ? s.Line : null;
    L.Block = (s.Block != null && s.Block.Length > 0) ? s.Block : null;
    if (L.Line != null) {
      L.LineWordy = L.Line.Select(p => p.Length > 0 && ((p[0] >= 'a' && p[0] <= 'z') || (p[0] >= 'A' && p[0] <= 'Z'))).ToArray();
      if (L.Ci) L.LineLower = L.Line.Select(p => p.ToLowerInvariant()).ToArray();
    }
    if (s.Strings != null) {
      L.Strings = s.Strings.OrderByDescending(q => q.Length).ToArray(); // 안정 정렬 (JS 의 sort 와 같다)
      L.StrMulti = L.Strings.Select(q => s.Multi != null && Array.IndexOf(s.Multi, q) >= 0).ToArray();
    }
    string[] kw, ty, bi;
    L.Kw = WordSet(s.Kw, s.Ci, out kw); L.Ty = WordSet(s.Ty, s.Ci, out ty); L.Bi = WordSet(s.Bi, s.Ci, out bi);
    L.Multiline = L.Block != null || (s.Multi != null && s.Multi.Length > 0) || s.Tok == CLang.TokHtml || s.Tok == CLang.TokMd;

    var d = new LangDef();
    d.Id = s.Id; d.Name = s.Name; d.IgnoreCase = s.Ci; d.Extensions = L.Exts; d.IsUserDefined = s.User;
    d.Keywords = kw; d.Types = ty; d.Builtins = bi;
    var seen = new HashSet<string>(StringComparer.Ordinal);
    d.Words = kw.Concat(ty).Concat(bi).Where(w => seen.Add(w)).ToArray();
    string c = s.Comment;
    if (!string.IsNullOrEmpty(c)) {
      int bar = c.IndexOf('|');
      if (bar > 0) { d.BlockStart = c.Substring(0, bar); d.BlockEnd = c.Substring(bar + 1); }
      else { d.LineComment = c; d.CommentAtColumnZero = s.Id == "abap" || (s.ColStart != null && Array.IndexOf(s.ColStart, c) >= 0); }
    }
    L.Def = d;
    return L;
  }

  // JS 의 buildLangs: 사용자 언어가 먼저, 그다음 기본 문법
  static void Rebuild() {
    var m = new Dictionary<string, CLang>(StringComparer.Ordinal);
    var a = new List<LangDef>();
    foreach (CLang L in udl.Concat(builtin)) {
      if (m.ContainsKey(L.Id)) continue;
      m[L.Id] = L; a.Add(L.Def);
    }
    map = m; all = a; plain = m["text"]; Version++;
    Highlighter.LangsChanged();
  }

  /// <summary>언어 고르기에 보이는 순서 그대로 (불러온 사용자 언어 → 일반 텍스트 → ABAP → …).</summary>
  public static List<LangDef> All { get { return all; } }

  /// <summary>모르는 id 면 일반 텍스트를 돌려준다 (null 을 돌려주지 않는다).</summary>
  public static LangDef Get(string id) { return GetC(id).Def; }
  internal static CLang GetC(string id) {
    CLang L;
    if (id != null && map.TryGetValue(id, out L)) return L;
    return plain;
  }

  /// <summary>JS 의 langForName: 파일 이름의 확장자로 문법 id 를 고른다. 모르면 "text".</summary>
  public static string ForFileName(string fileName) {
    string name = fileName ?? "";
    int dot = name.LastIndexOf('.');
    if (dot < 0 || dot == name.Length - 1) return "text";
    string ext = name.Substring(dot + 1).ToLowerInvariant();
    foreach (LangDef d in all) if (Array.IndexOf(d.Extensions, ext) >= 0) return d.Id;
    return "text";
  }

  /// <summary>JS 의 detectDelim: CSV 구분자를 짐작한다 (.tsv 면 탭, 아니면 앞 다섯 줄에서 가장 많이 나오는 , 탭 ; |).</summary>
  public static char DetectDelimiter(string text, string fileName) {
    if (fileName != null && fileName.EndsWith(".tsv", StringComparison.OrdinalIgnoreCase)) return '\t';
    string t = text ?? "";
    int end = Math.Min(t.Length, 5000), lines = 0;
    for (int i = 0; i < end; i++) if (t[i] == '\n' && ++lines == 5) { end = i; break; }
    char best = ','; int bestN = 0;
    foreach (char c in new[] { ',', '\t', ';', '|' }) {
      int cnt = 1;
      for (int i = 0; i < end; i++) if (t[i] == c) cnt++;
      if (cnt > bestN) { bestN = cnt; best = c; }
    }
    return best;
  }

  /// <summary>
  /// Notepad++ 사용자 언어(UDL) XML 을 불러와 문법으로 더하거나 같은 id 를 바꾼다. 첫 UserLang 의 id 를 돌려준다.
  /// UserLang 이 없거나 XML 이 아니면 JS 와 같은 글("UserLang 정의를 찾지 못했어요")의 FormatException.
  /// </summary>
  public static string ImportUdl(string xml) { return ImportUdlAll(xml)[0]; }

  /// <summary>ImportUdl 과 같지만 파일 안의 모든 UserLang 의 id 를 돌려준다.</summary>
  public static List<string> ImportUdlAll(string xml) {
    var doc = new XmlDocument();
    doc.XmlResolver = null;
    try {
      string x = xml ?? "";
      if (x.Length > 0 && x[0] == '\uFEFF') x = x.Substring(1);
      doc.LoadXml(x);
    } catch (XmlException) { throw new FormatException(UdlError); }
    XmlNodeList list = doc.GetElementsByTagName("UserLang");
    if (list.Count == 0) throw new FormatException(UdlError);
    var ids = new List<string>();
    foreach (XmlNode node in list) {
      var ul = node as XmlElement;
      if (ul == null) continue;
      LangSpec spec = ParseUdl(ul);
      udl.RemoveAll(L => L.Id == spec.Id);
      udl.Insert(0, Compile(spec));
      ids.Add(spec.Id);
    }
    Rebuild();
    return ids;
  }

  public static void ClearUdl() { udl.Clear(); Rebuild(); }

  static string UdlKw(XmlElement ul, string n) {
    foreach (XmlNode k in ul.GetElementsByTagName("Keywords")) {
      var el = k as XmlElement;
      if (el != null && el.HasAttribute("name") && el.GetAttribute("name") == n) return JsTrim(el.InnerText.Replace('"', ' '));
    }
    return "";
  }
  // JS 의 +t.slice(0,2) (두 글자까지의 숫자 읽기)
  static double UdlCode(string t) {
    string s = t.Length > 2 ? t.Substring(0, 2) : t;
    if (s.Length == 0) return 0;
    double sign = 1; string d = s;
    if (s.Length == 2 && (s[0] == '+' || s[0] == '-')) { sign = s[0] == '-' ? -1 : 1; d = s.Substring(1); }
    foreach (char c in d) if (!(c >= '0' && c <= '9') && c != '.') return double.NaN;
    if (d == "." || d == "..") return double.NaN;
    double v;
    if (d[0] == '.') v = (d[1] - '0') / 10.0;
    else if (d.Length == 2 && d[1] == '.') v = d[0] - '0';
    else v = int.Parse(d);
    v *= sign;
    return v == 0 ? 0 : v;
  }
  static LangSpec ParseUdl(XmlElement ul) {
    string name = ul.GetAttribute("name");
    if (string.IsNullOrEmpty(name)) name = "사용자 언어";
    string[] ext = JsWords(ul.GetAttribute("ext").ToLowerInvariant()).ToArray();
    bool ci = false;
    XmlNodeList gl = ul.GetElementsByTagName("Global");
    if (gl.Count > 0) { var g = gl[0] as XmlElement; ci = g != null && g.GetAttribute("caseIgnored") == "yes"; }
    var line = new List<string>(); var block = new List<string[]>(); var colStart = new List<string>(); string bo = null;
    foreach (string t in JsWords(UdlKw(ul, "Comments"))) {
      if (t.Length <= 2) continue;
      string code = t.Substring(0, 2), v = t.Substring(2);
      if (code == "00") { if (v == "*") colStart.Add(v); else line.Add(v); }
      else if (code == "03") bo = v;
      else if (code == "04" && bo != null) { block.Add(new[] { bo, v }); bo = null; }
    }
    var strings = new List<string>(); var opens = new Dictionary<double, string>();
    foreach (string t in JsWords(UdlKw(ul, "Delimiters"))) {
      if (t.Length <= 2) continue;
      double code = UdlCode(t); string v = t.Substring(2);
      if (double.IsNaN(code)) continue;
      if (code != Math.Floor(code)) continue;
      long m = (long)code % 3;
      string o;
      if (m == 0) opens[code] = v;
      else if (m == 2 && opens.TryGetValue(code - 2, out o) && o == v) strings.Add(v);
    }
    var sb = new System.Text.StringBuilder();
    foreach (char c in name.ToLowerInvariant()) {
      bool ok = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || (c >= '가' && c <= '힣');
      if (ok) sb.Append(c); else if (sb.Length == 0 || sb[sb.Length - 1] != '\u0001') sb.Append('\u0001');
    }
    var s = new LangSpec();
    s.Id = "udl_" + sb.ToString().Replace('\u0001', '_'); s.Name = name + " (사용자)"; s.Exts = ext; s.Ci = ci; s.User = true;
    s.Line = line.ToArray(); s.Block = block.ToArray(); s.ColStart = colStart.ToArray();
    s.Strings = strings.Count > 0 ? strings.ToArray() : new[] { "'", "\"" };
    s.Esc = false; s.Dbl = true;
    s.Comment = colStart.Count > 0 ? colStart[0] : line.Count > 0 ? line[0] : "";
    s.Kw = UdlKw(ul, "Keywords1") + " " + UdlKw(ul, "Keywords2");
    s.Ty = UdlKw(ul, "Keywords3") + " " + UdlKw(ul, "Keywords4");
    s.Bi = UdlKw(ul, "Keywords5") + " " + UdlKw(ul, "Keywords6") + " " + UdlKw(ul, "Keywords7") + " " + UdlKw(ul, "Keywords8");
    if ((name + " " + string.Join(" ", ext)).IndexOf("abap", StringComparison.OrdinalIgnoreCase) >= 0) s.WordRe = CLang.WordAbap;
    return s;
  }
}

public static class Highlighter {
  // ---- 스타일 번호 (JS 토큰 클래스 하나에 하나) ----
  public const int Default = 0;    // 클래스 없음
  public const int Keyword = 1;    // t-k
  public const int Type = 2;       // t-t
  public const int Builtin = 3;    // t-b
  public const int String = 4;     // t-s
  public const int Comment = 5;    // t-c
  public const int Number = 6;     // t-n
  public const int Function = 7;   // t-f
  public const int Operator = 8;   // t-o
  public const int Property = 9;   // t-p
  public const int Tag = 10;       // t-g
  public const int Attribute = 11; // t-a
  public const int Error = 12;     // t-err
  public const int Warning = 13;   // t-warn
  public const int Heading = 14;   // t-h
  public const int Csv0 = 15;      // t-v0 … t-v5 = 15 … 20
  public const int Csv1 = 16, Csv2 = 17, Csv3 = 18, Csv4 = 19, Csv5 = 20;
  public const int StyleCount = 21;

  /// <summary>이 길이를 넘는 줄은 넘는 부분을 칠하지 않는다 (JS 의 HL_LIMIT).</summary>
  public const int HL_LIMIT = 4000;

  const byte K = 1, T = 2, B = 3, S = 4, C = 5, N = 6, F = 7, O = 8, P = 9, G = 10, A = 11, ERR = 12, WARN = 13, H = 14, V0 = 15;
  const string OPS = "+-*/=<>!&|%^~?:";

  // =====================================================================================
  //  순수 함수 (Scintilla 없이 쓸 수 있다)
  // =====================================================================================

  /// <summary>
  /// 한 줄(줄바꿈 글자 없이)의 UTF-16 글자마다 스타일 번호를 돌려준다.
  /// state: 들어올 때는 앞 줄이 남긴 상태(첫 줄은 0), 나갈 때는 이 줄이 남긴 상태.
  /// </summary>
  public static int[] StylesForLine(string langId, string lineText, ref int state) {
    return StylesForLine(langId, lineText, ref state, ',');
  }
  /// <summary>CSV 구분자를 정해서 칠한다 (다른 문법에서는 delim 을 쓰지 않는다).</summary>
  public static int[] StylesForLine(string langId, string lineText, ref int state, char csvDelimiter) {
    string line = lineText ?? "";
    var st = new byte[line.Length];
    state = TokLine(Langs.GetC(langId), line, state, st, csvDelimiter);
    var r = new int[line.Length];
    for (int i = 0; i < r.Length; i++) r[i] = st[i];
    return r;
  }

  /// <summary>글 전체의 UTF-16 글자마다 스타일 번호 (줄바꿈 글자 \r \n 은 0). 줄은 \r\n, \r, \n 에서 나눈다.</summary>
  public static int[] StylesForText(string langId, string text) { return StylesForText(langId, text, ','); }
  public static int[] StylesForText(string langId, string text, char csvDelimiter) {
    string t = text ?? "";
    CLang L = Langs.GetC(langId);
    var r = new int[t.Length];
    byte[] st = new byte[256];
    int pos = 0, n = t.Length, state = 0;
    while (pos <= n) {
      int le = pos;
      while (le < n && t[le] != '\n' && t[le] != '\r') le++;
      int len = le - pos;
      if (len > 0) {
        if (st.Length < len) st = new byte[len + len / 2];
        state = TokLine(L, t.Substring(pos, len), state, st, csvDelimiter);
        for (int i = 0; i < len; i++) r[pos + i] = st[i];
      } else state = TokLine(L, "", state, st, csvDelimiter);
      if (le >= n) break;
      pos = (t[le] == '\r' && le + 1 < n && t[le + 1] == '\n') ? le + 2 : le + 1;
    }
    return r;
  }

  // st[0 .. line.Length) 를 채우고 다음 줄이 물려받을 상태를 돌려준다 (JS 의 tokenize)
  internal static int TokLine(CLang L, string line, int state, byte[] st, char delim) {
    Array.Clear(st, 0, line.Length);
    if (L.Plain) return 0;
    switch (L.Tok) {
      case CLang.TokHtml: return TokHtml(line, state, st);
      case CLang.TokMd: return TokMd(line, state, st);
      case CLang.TokCsv: TokCsv(line, st, delim == '\0' ? ',' : delim); return 0;
      case CLang.TokIni: TokIni(line, st); return 0;
      case CLang.TokLog: TokLog(line, st); return 0;
    }
    return TokGeneric(L, line, state, st);
  }

  static void Fill(byte[] st, int from, int to, byte v) { for (int i = from; i < to; i++) st[i] = v; }
  static bool IsD(char c) { return c >= '0' && c <= '9'; }
  static bool IsAl(char c) { return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'); }
  static bool IsW(char c) { return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_'; } // JS 의 \w
  static bool IsHex(char c) { return (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'); }
  static bool At(string line, int i, string p) {
    return i + p.Length <= line.Length && string.CompareOrdinal(line, i, p, 0, p.Length) == 0;
  }
  static int StartsAny(string line, int i, string[] list) {
    for (int k = 0; k < list.Length; k++) if (At(line, i, list[k])) return k;
    return -1;
  }
  static int StartsAnyLower(string line, int i, string[] lower) {
    for (int k = 0; k < lower.Length; k++) {
      string p = lower[k];
      if (i + p.Length > line.Length) continue;
      int x = 0;
      while (x < p.Length && char.ToLowerInvariant(line[i + x]) == p[x]) x++;
      if (x == p.Length) return k;
    }
    return -1;
  }
  // JS 의 strEnd: 닫는 따옴표 바로 뒤의 위치, 없으면 -1
  static int StrEnd(CLang L, string line, int from, string q) {
    int n = line.Length, ql = q.Length;
    for (int i = from; i < n; i++) {
      if (L.Esc && line[i] == '\\') { i++; continue; }
      if (At(line, i, q)) {
        if (L.Dbl && At(line, i + ql, q)) { i += ql; continue; }
        return i + ql;
      }
    }
    return -1;
  }
  // NUM = /(?:0[xX][\da-fA-F]+|\d[\d_]*(?:\.\d+)?(?:[eE][+-]?\d+)?)[a-zA-Z%]*/y  (line[i] 는 숫자)
  static int NumEnd(string s, int i) {
    int n = s.Length, j;
    if (s[i] == '0' && i + 2 < n && (s[i + 1] == 'x' || s[i + 1] == 'X') && IsHex(s[i + 2])) {
      j = i + 3;
      while (j < n && IsHex(s[j])) j++;
    } else {
      j = i + 1;
      while (j < n && (IsD(s[j]) || s[j] == '_')) j++;
      if (j + 1 < n && s[j] == '.' && IsD(s[j + 1])) { j += 2; while (j < n && IsD(s[j])) j++; }
      if (j < n && (s[j] == 'e' || s[j] == 'E')) {
        int k = j + 1;
        if (k < n && (s[k] == '+' || s[k] == '-')) k++;
        if (k < n && IsD(s[k])) { k++; while (k < n && IsD(s[k])) k++; j = k; }
      }
    }
    while (j < n && (IsAl(s[j]) || s[j] == '%')) j++;
    return j;
  }
  // 단어 정규식 넷. 맞으면 끝 위치, 아니면 i.
  static int WordEnd(int kind, string s, int i) {
    int n = s.Length, j = i;
    char c = s[i];
    switch (kind) {
      case CLang.WordAbap: // /[A-Za-z_\/][\w\/]*(?:[-~][A-Za-z_]\w*)*/y
        if (!(IsAl(c) || c == '_' || c == '/')) return i;
        j = i + 1;
        while (j < n && (IsW(s[j]) || s[j] == '/')) j++;
        while (j + 1 < n && (s[j] == '-' || s[j] == '~') && (IsAl(s[j + 1]) || s[j + 1] == '_')) {
          j += 2;
          while (j < n && IsW(s[j])) j++;
        }
        return j;
      case CLang.WordCss: // /[A-Za-z_\-@#.][\w\-]*/y
        if (!(IsAl(c) || c == '_' || c == '-' || c == '@' || c == '#' || c == '.')) return i;
        j = i + 1;
        while (j < n && (IsW(s[j]) || s[j] == '-')) j++;
        return j;
      case CLang.WordYaml: // /[A-Za-z_][\w.\-]*/y
        if (!(IsAl(c) || c == '_')) return i;
        j = i + 1;
        while (j < n && (IsW(s[j]) || s[j] == '.' || s[j] == '-')) j++;
        return j;
      default: // WORD = /[A-Za-z_$\u00C0-\uFFFF][\w$\u00C0-\uFFFF]*/y
        if (!(IsAl(c) || c == '_' || c == '$' || c >= 0xC0)) return i;
        j = i + 1;
        while (j < n && (IsW(s[j]) || s[j] == '$' || s[j] >= 0xC0)) j++;
        return j;
    }
  }
  static bool AllSpaceBefore(string line, int i) {
    for (int k = 0; k < i; k++) if (!Langs.IsSp(line[k])) return false;
    return true;
  }

  // ---- JS 의 tokGeneric ----
  static int TokGeneric(CLang L, string line, int state, byte[] st) {
    int n = line.Length, lim = Math.Min(n, HL_LIMIT), i = 0, j;
    if (state != 0) {
      if (state < 1000) {
        int b = state - 1;
        if (L.Block != null && b < L.Block.Length) {
          string close = L.Block[b][1];
          j = line.IndexOf(close, StringComparison.Ordinal);
          if (j < 0) { Fill(st, 0, n, C); return state; }
          Fill(st, 0, j + close.Length, C); i = j + close.Length;
        }
      } else {
        int qi = state - 1000;
        if (L.Strings != null && qi < L.Strings.Length) {
          j = StrEnd(L, line, 0, L.Strings[qi]);
          if (j < 0) { Fill(st, 0, n, S); return state; }
          Fill(st, 0, j, S); i = j;
        }
      }
    }
    if (i == 0 && L.ColStart != null && StartsAny(line, 0, L.ColStart) >= 0) { Fill(st, 0, n, C); return 0; }
    while (i < lim) {
      char c = line[i];
      if (c == ' ' || c == '\t') { i++; while (i < lim && (line[i] == ' ' || line[i] == '\t')) i++; continue; }
      if (L.Line != null) {
        int p = L.LineLower != null ? StartsAnyLower(line, i, L.LineLower) : StartsAny(line, i, L.Line);
        // rem 같은 단어형 주석은 줄 맨 앞에서만 인정
        if (p >= 0 && (!L.LineWordy[p] || AllSpaceBefore(line, i))) { Fill(st, i, n, C); return 0; }
      }
      if (L.Block != null) {
        int bk = -1;
        for (int k = 0; k < L.Block.Length; k++) if (At(line, i, L.Block[k][0])) { bk = k; break; }
        if (bk >= 0) {
          string open = L.Block[bk][0], cl = L.Block[bk][1];
          int e = i + open.Length <= n ? line.IndexOf(cl, i + open.Length, StringComparison.Ordinal) : -1;
          if (e < 0) { Fill(st, i, n, C); return 1 + bk; }
          Fill(st, i, e + cl.Length, C); i = e + cl.Length; continue;
        }
      }
      if (L.Strings != null) {
        int qk = StartsAny(line, i, L.Strings);
        if (qk >= 0) {
          string q = L.Strings[qk];
          j = StrEnd(L, line, i + q.Length, q);
          if (j < 0) { Fill(st, i, n, S); return L.StrMulti[qk] ? 1000 + qk : 0; }
          byte cls = S;
          if (L.KeyStr) { int k2 = j; while (k2 < n && (line[k2] == ' ' || line[k2] == '\t')) k2++; if (k2 < n && line[k2] == ':') cls = P; }
          Fill(st, i, j, cls); i = j; continue;
        }
      }
      if (c >= '0' && c <= '9') {
        char pc = i > 0 ? line[i - 1] : ' ';
        if (!(i > 0 && (IsW(pc) || pc > 127))) { j = NumEnd(line, i); Fill(st, i, j, N); i = j; continue; }
      }
      j = WordEnd(L.WordRe, line, i);
      if (j > i) {
        string w = line.Substring(i, j - i);
        string key = L.Ci ? w.ToLowerInvariant() : w;
        byte wc = 0;
        if (L.Ty != null && L.Ty.Contains(key)) wc = T;
        else if (L.Bi != null && L.Bi.Contains(key)) wc = B;
        else if (L.Kw != null && L.Kw.Contains(key)) wc = K;
        else {
          int k3 = j;
          while (k3 < n && line[k3] == ' ') k3++;
          char nc = k3 < n ? line[k3] : '\0';
          if (L.KeyColon && nc == ':' && !(k3 + 1 < n && line[k3 + 1] == ':')) wc = P;
          else if (nc == '(') wc = F;
          else if (L.IsCss && (w[0] == '#' || w[0] == '.' || w[0] == '@')) wc = w[0] == '@' ? K : T;
        }
        if (wc != 0) Fill(st, i, j, wc);
        i = j; continue;
      }
      if (OPS.IndexOf(c) >= 0) st[i] = O;
      i++;
    }
    return 0;
  }

  // ---- JS 의 tokHtml ----
  // TAG = /<\/?[A-Za-z!?][\w:.\-]*/y
  static int TagEnd(string s, int lt) {
    int n = s.Length, i = lt + 1;
    if (i < n && s[i] == '/') i++;
    if (i >= n) return -1;
    char c = s[i];
    if (!(IsAl(c) || c == '!' || c == '?')) return -1;
    i++;
    while (i < n && (IsW(s[i]) || s[i] == ':' || s[i] == '.' || s[i] == '-')) i++;
    return i;
  }
  static int TokHtml(string line, int state, byte[] st) {
    int len = line.Length, n = Math.Min(len, HL_LIMIT), i = 0;
    if (state != 0) {
      int j0 = line.IndexOf("-->", StringComparison.Ordinal);
      if (j0 < 0) { Fill(st, 0, len, C); return state; }
      Fill(st, 0, j0 + 3, C); i = j0 + 3;
    }
    while (i < n) {
      int lt = line.IndexOf('<', i);
      if (lt < 0 || lt >= n) break;
      if (At(line, lt, "<!--")) {
        int e = line.IndexOf("-->", lt + 4, StringComparison.Ordinal);
        if (e < 0) { Fill(st, lt, len, C); return 1; }
        Fill(st, lt, e + 3, C); i = e + 3; continue;
      }
      int te = TagEnd(line, lt);
      if (te < 0) { i = lt + 1; continue; }
      Fill(st, lt, te, G); i = te;
      while (i < n) {
        char c = line[i];
        if (c == '>') { st[i] = G; i++; break; }
        if ((c == '/' || c == '?') && i + 1 < len && line[i + 1] == '>') { st[i] = G; st[i + 1] = G; i += 2; break; }
        if (c == '"' || c == '\'') { int q = line.IndexOf(c, i + 1); if (q < 0) q = len - 1; Fill(st, i, q + 1, S); i = q + 1; continue; }
        if (c == '=') { st[i] = O; i++; continue; }
        if (c == ' ' || c == '\t') { i++; continue; }
        int ae = i; // ATTR = /[^\s=>\/"']+/y
        while (ae < len) { char a = line[ae]; if (a == '=' || a == '>' || a == '/' || a == '"' || a == '\'' || Langs.IsSp(a)) break; ae++; }
        if (ae > i) { Fill(st, i, ae, A); i = ae; } else i++;
      }
    }
    return 0;
  }

  // ---- JS 의 tokMd (HL_LIMIT 을 보지 않는다) ----
  static int TokMd(string line, int state, byte[] st) {
    int n = line.Length, a = 0;
    while (a < n && Langs.IsSp(line[a])) a++;
    bool fence = a + 3 <= n && ((line[a] == '`' && line[a + 1] == '`' && line[a + 2] == '`') || (line[a] == '~' && line[a + 1] == '~' && line[a + 2] == '~'));
    if (state != 0) {
      if (fence) { Fill(st, 0, n, T); return 0; }
      Fill(st, 0, n, S); return state;
    }
    if (fence) { Fill(st, 0, n, T); return 1; }
    int h = 0;
    while (h < n && line[h] == '#') h++;
    if (h >= 1 && h <= 6 && h < n && Langs.IsSp(line[h])) { Fill(st, 0, n, H); return 0; } // /^#{1,6}\s/
    if (a < n && line[a] == '>') { Fill(st, 0, n, C); return 0; }                          // /^\s*>/
    int last = 0;
    if (a < n) { // /^(\s*)([-*+]|\d+\.)\s/
      char c = line[a]; int me = -1;
      if (c == '-' || c == '*' || c == '+') me = a + 1;
      else if (IsD(c)) { int d = a; while (d < n && IsD(line[d])) d++; if (d < n && line[d] == '.') me = d + 1; }
      if (me > 0 && me < n && Langs.IsSp(line[me])) { Fill(st, a, me, O); last = me; }
    }
    // /(`[^`]+`)|(\*\*[^*]+\*\*|__[^_]+__)|(\[[^\]]*\]\([^)]*\))/g
    int p = last; bool noTick = false, noBracket = false, noParen = false;
    while (p < n) {
      char c = line[p]; int e = -1; byte cls = 0;
      if (c == '`') {
        if (!noTick) {
          int q = p + 1 < n ? line.IndexOf('`', p + 1) : -1;
          if (q < 0) noTick = true; else if (q > p + 1) { e = q + 1; cls = S; }
        }
      } else if (c == '*' || c == '_') {
        if (p + 1 < n && line[p + 1] == c) {
          int q = p + 2;
          while (q < n && line[q] != c) q++;
          if (q > p + 2 && q + 1 < n && line[q + 1] == c) { e = q + 2; cls = K; }
        }
      } else if (c == '[') {
        if (!noBracket && !noParen) {
          int q = line.IndexOf(']', p + 1);
          if (q < 0) noBracket = true;
          else if (q + 1 < n && line[q + 1] == '(') {
            int r = line.IndexOf(')', q + 2);
            if (r < 0) noParen = true; else { e = r + 1; cls = P; }
          }
        }
      }
      if (e > 0) { Fill(st, p, e, cls); p = e; } else p++;
    }
    return 0;
  }

  // ---- JS 의 tokCsv ----
  static void TokCsv(string line, byte[] st, char del) {
    int len = line.Length, n = Math.Min(len, HL_LIMIT), col = 0, start = 0;
    bool inq = false;
    for (int i = 0; i <= n; i++) {
      int c = i < len ? line[i] : -1;
      if (inq) {
        if (c == '"') { if (i + 1 < len && line[i + 1] == '"') { i++; continue; } inq = false; }
        if (i < n) continue;
      }
      if (c == '"') { inq = true; continue; }
      if (i == n || c == del) {
        Fill(st, start, i, (byte)(V0 + col % 6));
        if (i < n) st[i] = O;
        col++; start = i + 1;
      }
    }
  }

  // ---- JS 의 tokIni (HL_LIMIT 을 보지 않는다) ----
  static void TokIni(string line, byte[] st) {
    int n = line.Length, a = 0;
    while (a < n && Langs.IsSp(line[a])) a++;
    if (a < n && (line[a] == ';' || line[a] == '#')) { Fill(st, 0, n, C); return; }
    if (a < n && line[a] == '[') { Fill(st, 0, n, K); return; }
    int eq = -1;
    for (int i = 0; i < n; i++) if (line[i] == '=' || line[i] == ':') { eq = i; break; }
    if (eq > 0) { Fill(st, 0, eq, P); st[eq] = O; Fill(st, eq + 1, n, S); }
  }

  // ---- JS 의 tokLog (LOG_RE 를 손으로 풀어 쓴 것) ----
  static bool Sep(char c) { return c == '-' || c == '/' || c == '.'; }
  // \d{4}[-\/.]\d{2}[-\/.]\d{2}(?:[ T]\d{2}:\d{2}(?::\d{2})?(?:[.,]\d+)?)?
  static int LogDate(string s, int p, int n) {
    if (p + 10 > n) return -1;
    if (!(IsD(s[p + 1]) && IsD(s[p + 2]) && IsD(s[p + 3]) && Sep(s[p + 4]) && IsD(s[p + 5]) && IsD(s[p + 6]) && Sep(s[p + 7]) && IsD(s[p + 8]) && IsD(s[p + 9]))) return -1;
    int e = p + 10;
    if (e + 6 <= n && (s[e] == ' ' || s[e] == 'T' || s[e] == 't') && IsD(s[e + 1]) && IsD(s[e + 2]) && s[e + 3] == ':' && IsD(s[e + 4]) && IsD(s[e + 5])) {
      e += 6;
      if (e + 3 <= n && s[e] == ':' && IsD(s[e + 1]) && IsD(s[e + 2])) e += 3;
      if (e + 2 <= n && (s[e] == '.' || s[e] == ',') && IsD(s[e + 1])) { e += 2; while (e < n && IsD(s[e])) e++; }
    }
    return e;
  }
  // \b\d{2}:\d{2}:\d{2}(?:[.,]\d+)?\b   (앞쪽 \b 는 부른 쪽에서 본다)
  static int LogTime(string s, int p, int n) {
    if (p + 8 > n) return -1;
    if (!(IsD(s[p + 1]) && s[p + 2] == ':' && IsD(s[p + 3]) && IsD(s[p + 4]) && s[p + 5] == ':' && IsD(s[p + 6]) && IsD(s[p + 7]))) return -1;
    int e = p + 8;
    if (e + 1 < n && (s[e] == '.' || s[e] == ',') && IsD(s[e + 1])) {
      int f = e + 2;
      while (f < n && IsD(s[f])) f++;
      return (f == n || !IsW(s[f])) ? f : e;
    }
    return (e == n || !IsW(s[e])) ? e : -1;
  }
  // \b\d+(?:\.\d+)?\b
  static int LogNum(string s, int p, int n) {
    int e = p;
    while (e < n && IsD(s[e])) e++;
    if (e + 1 < n && s[e] == '.' && IsD(s[e + 1])) {
      int f = e + 2;
      while (f < n && IsD(s[f])) f++;
      return (f == n || !IsW(s[f])) ? f : e;
    }
    return (e == n || !IsW(s[e])) ? e : -1;
  }
  static bool WordIs(string s, int p, int len, string upper) {
    if (len != upper.Length) return false;
    for (int i = 0; i < len; i++) { char c = s[p + i]; if (c >= 'a' && c <= 'z') c = (char)(c - 32); if (c != upper[i]) return false; }
    return true;
  }
  static byte LogWord(string s, int p, int len) {
    if (len < 3 || len > 9) return 0;
    char c = s[p]; if (c >= 'a' && c <= 'z') c = (char)(c - 32);
    switch (c) {
      case 'F': if (WordIs(s, p, len, "FATAL") || WordIs(s, p, len, "FAIL") || WordIs(s, p, len, "FAILED") || WordIs(s, p, len, "FAILURE")) return ERR; break;
      case 'E': if (WordIs(s, p, len, "ERROR") || WordIs(s, p, len, "ERR") || WordIs(s, p, len, "EXCEPTION")) return ERR; break;
      case 'S': if (WordIs(s, p, len, "SEVERE")) return ERR; break;
      case 'C': if (WordIs(s, p, len, "CRITICAL")) return ERR; break;
      case 'W': if (WordIs(s, p, len, "WARN") || WordIs(s, p, len, "WARNING")) return WARN; break;
      case 'I': if (WordIs(s, p, len, "INFO")) return B; break;
      case 'N': if (WordIs(s, p, len, "NOTICE")) return B; break;
      case 'D': if (WordIs(s, p, len, "DEBUG")) return C; break;
      case 'T': if (WordIs(s, p, len, "TRACE")) return C; break;
      case 'V': if (WordIs(s, p, len, "VERBOSE")) return C; break;
    }
    return 0;
  }
  static void TokLog(string line, byte[] st) {
    int n = Math.Min(line.Length, HL_LIMIT), p = 0;
    bool noQuote = false;
    while (p < n) {
      char c = line[p]; int e = -1; byte cls = 0;
      if (c >= '0' && c <= '9') {
        cls = N;
        e = LogDate(line, p, n);
        if (e < 0 && (p == 0 || !IsW(line[p - 1]))) { e = LogTime(line, p, n); if (e < 0) e = LogNum(line, p, n); }
      } else if (c == '"') {
        if (!noQuote) {
          int q = p + 1 < n ? line.IndexOf('"', p + 1, n - p - 1) : -1;
          if (q < 0) noQuote = true; else { e = q + 1; cls = S; }
        }
      } else if (IsAl(c) && (p == 0 || !IsW(line[p - 1]))) {
        int w = p + 1;
        while (w < n && IsW(line[w])) w++;
        cls = LogWord(line, p, w - p);
        if (cls != 0) e = w;
      }
      if (e > 0) { Fill(st, p, e, cls); p = e; } else p++;
    }
  }

  // =====================================================================================
  //  Scintilla 컨테이너 렉서
  // =====================================================================================
  const int SCI_CLEARDOCUMENTSTYLE = 2005, SCI_GETLENGTH = 2006, SCI_GETENDSTYLED = 2028, SCI_STARTSTYLING = 2032, SCI_SETSTYLING = 2033,
    SCI_SETSTYLINGEX = 2073, SCI_SETLINESTATE = 2092, SCI_GETLINESTATE = 2093, SCI_GETLINECOUNT = 2154, SCI_LINEFROMPOSITION = 2166,
    SCI_POSITIONFROMLINE = 2167, SCI_GETRANGEPOINTER = 2643, SCI_COLOURISE = 4003, SCI_SETILEXER = 4033;
  const int Chunk = 1 << 18; // 한 번에 읽어서 칠하는 바이트 수 (줄 경계까지 늘린다)

  class Info {
    public bool Hooked;
    public string LangId = "text";
    public CLang Lang;
    public int Version;
    public char Delim; // '\0' = 아직 정하지 않음
  }
  static readonly ConditionalWeakTable<ScintillaNET.Scintilla, Info> infos = new ConditionalWeakTable<ScintillaNET.Scintilla, Info>();
  // 화면 스레드 하나에서만 쓰는 작업용 버퍼
  static byte[] bufText = new byte[0], bufStyle = new byte[0], bufTok = new byte[256], bufLen = new byte[256];
  static char[] bufChars = new char[256];

  static readonly List<WeakReference> attached = new List<WeakReference>();
  // 사용자 언어를 불러오거나 지웠을 때: 붙어 있는 편집기 가운데 문법 정의가 바뀐 것을 다시 칠한다 (화면 스레드에서 불린다고 본다)
  internal static void LangsChanged() {
    for (int i = attached.Count - 1; i >= 0; i--) {
      var sci = attached[i].Target as ScintillaNET.Scintilla;
      Info info;
      if (sci == null || sci.IsDisposed) { attached.RemoveAt(i); continue; }
      if (!sci.IsHandleCreated || !infos.TryGetValue(sci, out info) || info.Lang == null) continue;
      CLang now = Langs.GetC(info.LangId);
      info.Version = Langs.Version;
      if (object.ReferenceEquals(now, info.Lang)) continue;
      info.Lang = now; info.LangId = now.Id;
      Restyle(sci);
    }
  }

  static int Msg(ScintillaNET.Scintilla sci, int msg) { return sci.DirectMessage(msg, IntPtr.Zero, IntPtr.Zero).ToInt32(); }
  static int Msg(ScintillaNET.Scintilla sci, int msg, int w) { return sci.DirectMessage(msg, new IntPtr(w), IntPtr.Zero).ToInt32(); }
  static int Msg(ScintillaNET.Scintilla sci, int msg, int w, int l) { return sci.DirectMessage(msg, new IntPtr(w), new IntPtr(l)).ToInt32(); }

  /// <summary>
  /// 편집기에 문법을 붙인다. 처음 부를 때 컨테이너 렉서로 바꾸고 StyleNeeded 를 한 번만 건다.
  /// 문법이 바뀌면 처음부터 다시 칠한다. CSV 인데 구분자를 정한 적이 없으면 글에서 짐작한다.
  /// </summary>
  public static void Attach(ScintillaNET.Scintilla sci, string langId) {
    if (sci == null) throw new ArgumentNullException("sci");
    Info info = infos.GetOrCreateValue(sci);
    // 컨테이너 렉서: Lexilla 렉서를 떼어 낸다 (SCI_SETILEXER 0). 이 래퍼에서는 LexerName 에 빈 값을 넣는 것과 같다.
    sci.DirectMessage(SCI_SETILEXER, IntPtr.Zero, IntPtr.Zero);
    if (!info.Hooked) { info.Hooked = true; sci.StyleNeeded += OnStyleNeeded; attached.Add(new WeakReference(sci)); }
    CLang L = Langs.GetC(langId);
    info.LangId = L.Id; info.Lang = L; info.Version = Langs.Version;
    if (L.Tok == CLang.TokCsv && info.Delim == '\0') {
      int n = Math.Min(sci.TextLength, 5000);
      info.Delim = Langs.DetectDelimiter(n > 0 ? sci.GetTextRange(0, n) : "", null);
    }
    Restyle(sci);
  }

  /// <summary>이 편집기에 붙어 있는 문법 id (붙인 적이 없으면 "text").</summary>
  public static string LanguageOf(ScintillaNET.Scintilla sci) {
    Info info;
    return (sci != null && infos.TryGetValue(sci, out info)) ? info.LangId : "text";
  }

  /// <summary>CSV 구분자를 정한다 (JS 의 d.delim). 문서마다 따로 기억하고, CSV 로 칠하는 중이면 다시 칠한다.</summary>
  public static void SetCsvDelimiter(ScintillaNET.Scintilla sci, char delimiter) {
    Info info = infos.GetOrCreateValue(sci);
    if (info.Delim == delimiter) return;
    info.Delim = delimiter;
    if (info.Lang != null && info.Lang.Tok == CLang.TokCsv) Restyle(sci);
  }
  public static char GetCsvDelimiter(ScintillaNET.Scintilla sci) {
    Info info;
    return (sci != null && infos.TryGetValue(sci, out info) && info.Delim != '\0') ? info.Delim : ',';
  }

  /// <summary>처음부터 다시 칠하게 한다 (보이는 부분은 다음에 그릴 때 칠해진다).</summary>
  public static void Restyle(ScintillaNET.Scintilla sci) {
    Msg(sci, SCI_STARTSTYLING, 0); // 칠한 끝을 0 으로 되돌린다 → 다음에 그릴 때 StyleNeeded 가 온다
    sci.Invalidate();
  }

  /// <summary>글 전체를 지금 바로 칠한다 (시험·내보내기용. 평소에는 Scintilla 가 보이는 만큼만 부른다).</summary>
  public static void StyleAll(ScintillaNET.Scintilla sci) { sci.DirectMessage(SCI_COLOURISE, IntPtr.Zero, new IntPtr(-1)); }

  static void OnStyleNeeded(object sender, ScintillaNET.StyleNeededEventArgs e) {
    var sci = sender as ScintillaNET.Scintilla;
    Info info;
    if (sci == null || !infos.TryGetValue(sci, out info) || info.Lang == null) return;
    StyleTo(sci, info, sci.LineFromPosition(e.Position));
  }

  // 칠한 끝이 있는 줄부터 endLine 줄까지 칠한다
  static void StyleTo(ScintillaNET.Scintilla sci, Info info, int endLine) {
    if (info.Version != Langs.Version) { // 사용자 언어를 불러오거나 지웠다
      CLang now = Langs.GetC(info.LangId);
      info.Version = Langs.Version;
      if (!object.ReferenceEquals(now, info.Lang)) { info.Lang = now; info.LangId = now.Id; Msg(sci, SCI_STARTSTYLING, 0); }
    }
    CLang L = info.Lang;
    int docLen = Msg(sci, SCI_GETLENGTH), lineCount = Msg(sci, SCI_GETLINECOUNT);
    int line = Msg(sci, SCI_LINEFROMPOSITION, Msg(sci, SCI_GETENDSTYLED));
    int pos = Msg(sci, SCI_POSITIONFROMLINE, line);
    int endPos = endLine + 1 >= lineCount ? docLen : Msg(sci, SCI_POSITIONFROMLINE, endLine + 1);
    if (pos < 0 || endPos <= pos) return;
    if (L.Plain) { Msg(sci, SCI_STARTSTYLING, pos); Msg(sci, SCI_SETSTYLING, endPos - pos, 0); return; }

    int state = (L.Multiline && line > 0) ? Msg(sci, SCI_GETLINESTATE, line - 1) : 0;
    char delim = info.Delim == '\0' ? ',' : info.Delim;
    while (pos < endPos) {
      int chunkEnd = endPos;
      if (endPos - pos > Chunk) {
        int cl = Msg(sci, SCI_LINEFROMPOSITION, pos + Chunk);
        chunkEnd = cl + 1 >= lineCount ? docLen : Msg(sci, SCI_POSITIONFROMLINE, cl + 1);
        if (chunkEnd > endPos || chunkEnd <= pos) chunkEnd = endPos;
      }
      int clen = chunkEnd - pos;
      if (bufText.Length < clen) { bufText = new byte[clen + clen / 4]; bufStyle = new byte[bufText.Length]; }
      IntPtr ptr = sci.DirectMessage(SCI_GETRANGEPOINTER, new IntPtr(pos), new IntPtr(clen));
      if (ptr == IntPtr.Zero) return;
      Marshal.Copy(ptr, bufText, 0, clen);
      line = Msg(sci, SCI_LINEFROMPOSITION, pos);
      state = StyleChunk(sci, L, bufText, bufStyle, clen, line, state, delim);
      GCHandle h = GCHandle.Alloc(bufStyle, GCHandleType.Pinned);
      try {
        Msg(sci, SCI_STARTSTYLING, pos);
        sci.DirectMessage(SCI_SETSTYLINGEX, new IntPtr(clen), h.AddrOfPinnedObject());
      } finally { h.Free(); }
      pos = chunkEnd;
    }
    // 글이 줄바꿈으로 끝나면 마지막 빈 줄은 위에서 돌지 않는다 — 그 줄의 상태도 맞춰 둔다
    if (L.Multiline && endPos == docLen && Msg(sci, SCI_POSITIONFROMLINE, lineCount - 1) == docLen)
      Msg(sci, SCI_SETLINESTATE, lineCount - 1, TokLine(L, "", state, bufTok, delim));
  }

  // UTF-8 바이트 덩어리(줄 경계에서 시작)를 줄마다 칠해서 바이트마다의 스타일을 sty 에 적는다. 마지막 줄의 상태를 돌려준다.
  static int StyleChunk(ScintillaNET.Scintilla sci, CLang L, byte[] txt, byte[] sty, int clen, int line, int state, char delim) {
    int pos = 0;
    while (pos < clen) {
      int le = pos; bool ascii = true;
      while (le < clen) { byte b = txt[le]; if (b == 10 || b == 13) break; if (b >= 0x80) ascii = false; le++; }
      int eol = le;
      if (eol < clen) eol += (txt[eol] == 13 && eol + 1 < clen && txt[eol + 1] == 10) ? 2 : 1;
      int blen = le - pos;
      if (bufChars.Length < blen) { bufChars = new char[blen + blen / 2]; bufTok = new byte[bufChars.Length]; bufLen = new byte[bufChars.Length]; }
      if (ascii) {
        for (int i = 0; i < blen; i++) bufChars[i] = (char)txt[pos + i];
        state = TokLine(L, new string(bufChars, 0, blen), state, bufTok, delim);
        Buffer.BlockCopy(bufTok, 0, sty, pos, blen);
      } else {
        int nch = DecodeUtf8(txt, pos, le, bufChars, bufLen);
        state = TokLine(L, new string(bufChars, 0, nch), state, bufTok, delim);
        int o = pos;
        for (int i = 0; i < nch; i++) { byte s = bufTok[i]; for (int k = bufLen[i]; k > 0; k--) sty[o++] = s; }
      }
      for (int i = le; i < eol; i++) sty[i] = 0;
      if (L.Multiline) sci.DirectMessage(SCI_SETLINESTATE, new IntPtr(line), new IntPtr(state));
      line++; pos = eol;
    }
    return state;
  }

  // UTF-8 → UTF-16. len[i] = i 번째 UTF-16 글자가 차지하는 바이트 수 (대리쌍은 앞 글자에 4, 뒤 글자에 0).
  // 잘못된 바이트는 한 바이트를 U+FFFD 하나로 본다 — 어떤 경우에도 바이트 수의 합이 맞는다.
  internal static int DecodeUtf8(byte[] b, int s, int e, char[] ch, byte[] len) {
    int n = 0, i = s;
    while (i < e) {
      int c = b[i];
      if (c < 0x80) { ch[n] = (char)c; len[n++] = 1; i++; continue; }
      if (c >= 0xC2 && c <= 0xDF && i + 1 < e && (b[i + 1] & 0xC0) == 0x80) {
        ch[n] = (char)(((c & 0x1F) << 6) | (b[i + 1] & 0x3F)); len[n++] = 2; i += 2; continue;
      }
      if (c >= 0xE0 && c <= 0xEF && i + 2 < e && (b[i + 1] & 0xC0) == 0x80 && (b[i + 2] & 0xC0) == 0x80) {
        int cp = ((c & 0x0F) << 12) | ((b[i + 1] & 0x3F) << 6) | (b[i + 2] & 0x3F);
        if (cp >= 0x800) { ch[n] = (char)cp; len[n++] = 3; i += 3; continue; }
      }
      if (c >= 0xF0 && c <= 0xF4 && i + 3 < e && (b[i + 1] & 0xC0) == 0x80 && (b[i + 2] & 0xC0) == 0x80 && (b[i + 3] & 0xC0) == 0x80) {
        int cp = ((c & 0x07) << 18) | ((b[i + 1] & 0x3F) << 12) | ((b[i + 2] & 0x3F) << 6) | (b[i + 3] & 0x3F);
        if (cp >= 0x10000 && cp <= 0x10FFFF) {
          cp -= 0x10000;
          ch[n] = (char)(0xD800 + (cp >> 10)); len[n++] = 4;
          ch[n] = (char)(0xDC00 + (cp & 0x3FF)); len[n++] = 0;
          i += 4; continue;
        }
      }
      ch[n] = '\uFFFD'; len[n++] = 1; i++;
    }
    return n;
  }

  // =====================================================================================
  //  색 (index.html 의 :root 변수와 .t-* 규칙)
  // =====================================================================================
  //                                  -     k         t         b         s         c         n         f         o         p         g         a         err       warn      h         v0        v1        v2        v3        v4        v5
  static readonly int[] Light = { 0, 0x0b5cad, 0x7a3e9d, 0x0f7b6c, 0xa31515, 0x2f7d32, 0xb35900, 0x795e26, 0x5c6370, 0x0451a5, 0x22863a, 0xb35900, 0xd14343, 0xb7791f, 0x0b5cad, 0x1f2328, 0xb35900, 0x0b5cad, 0x2f7d32, 0x7a3e9d, 0xa31515 };
  static readonly int[] Dark  = { 0, 0x569cd6, 0xc586c0, 0x4ec9b0, 0xce9178, 0x6a9955, 0xb5cea8, 0xdcdcaa, 0xa0a6b0, 0x9cdcfe, 0x4ec9b0, 0xd7ba7d, 0xf47171, 0xe5c07b, 0x569cd6, 0xd7dae0, 0xd7ba7d, 0x569cd6, 0x6a9955, 0xc586c0, 0xce9178 };

  /// <summary>스타일 번호의 글자색 (CSS 와 같은 값). Default(0) 는 Color.Empty.</summary>
  public static Color ColorOf(int style, bool dark) {
    if (style <= 0 || style >= StyleCount) return Color.Empty;
    int v = (dark ? Dark : Light)[style];
    return Color.FromArgb((v >> 16) & 255, (v >> 8) & 255, v & 255);
  }
  /// <summary>굵게 쓰는 스타일: t-k, t-err, t-warn, t-h.</summary>
  public static bool IsBold(int style) { return style == Keyword || style == Error || style == Warning || style == Heading; }

  /// <summary>
  /// 토큰 스타일 1~20 의 글자색·굵기·기울임을 CSS 와 같게 정한다.
  /// 글꼴과 기본 글자색·바탕색은 건드리지 않는다 (셸이 기본 스타일을 정하고 StyleClearAll 을 부른 뒤에 부른다).
  /// </summary>
  public static void ApplyColors(ScintillaNET.Scintilla sci, bool dark) {
    for (int i = 1; i < StyleCount; i++) {
      ScintillaNET.Style s = sci.Styles[i];
      s.ForeColor = ColorOf(i, dark);
      s.Bold = IsBold(i);
      s.Italic = false;
    }
  }
}
