// Lexer.cs 시험.
//   LexerTest.exe diff   원본 JS 가 낸 기대값(out\lexer-expected, gen-lexer-expected.js 가 만든다)과 글자 단위 비교
//   LexerTest.exe live   진짜 Scintilla 컨트롤에 붙여서 칠한 결과를 순수 함수와 비교 (바이트/글자 위치 오류를 잡는다) + 편집 후 다시 칠하기
//   LexerTest.exe perf   20만 줄 파일을 칠하는 시간
//   (인자 없음)          셋 다
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using ScintillaNET;

static class LexerTest {
  const string CLS = ".ktbscnfopgaEWh012345";
  static int fails = 0;
  static string baseDir, expDir;

  static void Fail(string msg) { fails++; if (fails <= 40) Console.WriteLine("FAIL " + msg); }
  static void Check(bool ok, string msg) { if (!ok) Fail(msg); }

  [STAThread]
  static int Main(string[] args) {
    Console.OutputEncoding = new UTF8Encoding(false);
    baseDir = AppDomain.CurrentDomain.BaseDirectory;        // native\tests\out
    expDir = Path.Combine(baseDir, "lexer-expected");
    string mode = args.Length > 0 ? args[0] : "all";
    try {
      if (mode == "all" || mode == "diff") RunDiff();
      if (mode == "all" || mode == "live") RunLive();
      if (mode == "all" || mode == "perf") RunPerf();
    } catch (Exception e) { Console.WriteLine("FAIL 예외: " + e); fails++; }
    Console.WriteLine(fails == 0 ? "모두 통과" : "실패 " + fails + "건");
    return fails == 0 ? 0 : 1;
  }

  static string ReadU16(string file) {
    byte[] b = File.ReadAllBytes(Path.Combine(expDir, file));
    var ch = new char[b.Length / 2];
    Buffer.BlockCopy(b, 0, ch, 0, ch.Length * 2); // 짝 없는 대리 글자도 그대로 살린다
    return new string(ch);
  }
  static List<string> SplitLines(string t) { // JS 의 split(/\r\n|\r|\n/)
    var r = new List<string>();
    int pos = 0, n = t.Length;
    while (true) {
      int le = pos;
      while (le < n && t[le] != '\n' && t[le] != '\r') le++;
      r.Add(t.Substring(pos, le - pos));
      if (le >= n) break;
      pos = (t[le] == '\r' && le + 1 < n && t[le + 1] == '\n') ? le + 2 : le + 1;
    }
    return r;
  }
  static string JsonStr(string s) {
    var sb = new StringBuilder();
    for (int i = 1; i < s.Length - 1; i++) {
      char c = s[i];
      if (c != '\\') { sb.Append(c); continue; }
      c = s[++i];
      if (c == 'n') sb.Append('\n'); else if (c == 't') sb.Append('\t'); else if (c == 'r') sb.Append('\r');
      else if (c == 'u') { sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; }
      else sb.Append(c);
    }
    return sb.ToString();
  }
  static string ClassString(int[] st) {
    var ch = new char[st.Length];
    for (int i = 0; i < st.Length; i++) ch[i] = (st[i] >= 0 && st[i] < CLS.Length) ? CLS[st[i]] : '?';
    return new string(ch);
  }

  // =============================== 원본 JS 와 비교 ===============================
  static void RunDiff() {
    string[] man = File.ReadAllText(Path.Combine(expDir, "manifest.txt"), Encoding.UTF8).Split('\n');
    long chars = 0, lines = 0; int cases = 0, skipped = 0, langChecks = 0, other = 0;
    var skipBy = new Dictionary<string, int>();
    var texts = new Dictionary<string, string>();
    var sw = Stopwatch.StartNew();
    foreach (string row in man) {
      string[] f = row.Split('\t');
      if (f[0] == "CASE") {
        string name = f[1], lang = f[2]; char delim = (char)int.Parse(f[3]);
        string text;
        if (!texts.TryGetValue(f[4], out text)) { text = ReadU16(f[4]); texts[f[4]] = text; }
        string[] exp = File.ReadAllText(Path.Combine(expDir, f[5]), Encoding.UTF8).Split('\n');
        List<string> ls = SplitLines(text);
        Check(Langs.Get(lang).Id == lang, "문법이 없음: " + lang);
        if (ls.Count != exp.Length) { Fail(name + " [" + lang + "] 줄 수 " + ls.Count + " != " + exp.Length); continue; }
        int[] whole = delim == 0 ? Highlighter.StylesForText(lang, text) : Highlighter.StylesForText(lang, text, delim);
        Check(whole.Length == text.Length, name + " StylesForText 길이");
        int state = 0, off = 0, bad = 0;
        for (int k = 0; k < ls.Count; k++) {
          string ln = ls[k];
          int tab = exp[k].LastIndexOf('\t');
          string ecls = exp[k].Substring(0, tab); int est = int.Parse(exp[k].Substring(tab + 1));
          int[] st = delim == 0 ? Highlighter.StylesForLine(lang, ln, ref state) : Highlighter.StylesForLine(lang, ln, ref state, delim);
          // StylesForText 가 같은 값을 내는지
          for (int i = 0; i < ln.Length; i++) if (whole[off + i] != st[i]) { if (bad++ < 3) Fail(name + " [" + lang + "] StylesForText 가 줄 단위 결과와 다름: 줄 " + (k + 1) + " 칸 " + i); break; }
          off += ln.Length;
          while (off < text.Length && (text[off] == '\r' || text[off] == '\n')) { if (whole[off] != 0) Fail(name + " 줄바꿈 글자의 스타일이 0 이 아님"); off++; if (text[off - 1] == '\n' || (off < text.Length && text[off] != '\n')) break; }
          if (state != est && bad++ < 3) Fail(name + " [" + lang + "] 줄 " + (k + 1) + " 상태 " + state + " != JS " + est + " : " + Cut(ln));
          state = est; // 한 줄이 틀려도 뒤 줄은 따로 본다
          lines++;
          if (ecls == "!") { skipped++; int v; skipBy.TryGetValue(lang, out v); skipBy[lang] = v + 1; continue; }
          string got = ClassString(st);
          chars += ln.Length;
          if (got != ecls && bad++ < 3) {
            int d = 0; while (d < got.Length && d < ecls.Length && got[d] == ecls[d]) d++;
            Fail(name + " [" + lang + "] 줄 " + (k + 1) + " 칸 " + d + "\n   글: " + Cut(ln.Substring(Math.Max(0, d - 30))) + "\n   JS: " + Cut(ecls.Substring(Math.Max(0, Math.Min(ecls.Length, d) - 30))) + "\n   C#: " + Cut(got.Substring(Math.Max(0, Math.Min(got.Length, d) - 30))));
          }
        }
        cases++;
      } else if (f[0] == "LANGS") {
        string[] rows = File.ReadAllText(Path.Combine(expDir, f[1]), Encoding.UTF8).Split('\n');
        List<LangDef> all = Langs.All;
        if (rows.Length != all.Count) { Fail(f[1] + ": 문법 수 " + all.Count + " != JS " + rows.Length); continue; }
        for (int i = 0; i < rows.Length; i++) {
          string[] r = rows[i].Split('\t'); LangDef d = all[i];
          string comment = d.LineComment ?? (d.BlockStart != null ? d.BlockStart + "|" + d.BlockEnd : "");
          string what = f[1] + " #" + i + " " + r[0] + ": ";
          Check(d.Id == r[0], what + "id " + d.Id);
          Check(d.Name == r[1], what + "name " + d.Name);
          Check(string.Join(" ", d.Extensions) == r[2], what + "exts " + string.Join(" ", d.Extensions));
          Check(comment == r[3], what + "comment [" + comment + "] != [" + r[3] + "]");
          Check((d.IgnoreCase ? "1" : "0") == r[4], what + "ci");
          Check(string.Join(" ", d.Keywords) == r[5], what + "kw");
          Check(string.Join(" ", d.Types) == r[6], what + "ty");
          Check(string.Join(" ", d.Builtins) == r[7], what + "bi");
          Check(d.Words.SequenceEqual(d.Keywords.Concat(d.Types).Concat(d.Builtins).Distinct()), what + "Words");
          Check(object.ReferenceEquals(Langs.Get(d.Id), d), what + "Get");
          langChecks++;
        }
      } else if (f[0] == "FORNAME") { other++; Check(Langs.ForFileName(f[1]) == f[2], "ForFileName(" + f[1] + ") = " + Langs.ForFileName(f[1]) + " != " + f[2]); }
      else if (f[0] == "DELIM") { other++; char c = Langs.DetectDelimiter(JsonStr(f[1]), f[2] == "" ? null : f[2]); Check(c == (char)int.Parse(f[3]), "DetectDelimiter " + f[1] + " " + f[2] + " = " + (int)c + " != " + f[3]); }
      else if (f[0] == "UDLBAD") {
        other++;
        string msg = null;
        try { Langs.ImportUdl(JsonStr(f[1])); } catch (FormatException e) { msg = e.Message; }
        Check(msg == f[2] && f[2].Length > 0, "잘못된 UDL " + f[1] + " → [" + msg + "] != [" + f[2] + "]");
      } else if (f[0] == "UDL") {
        other++;
        string id = Langs.ImportUdl(File.ReadAllText(Path.Combine(baseDir, "..", f[1].Replace('/', '\\')), Encoding.UTF8));
        Check(id.StartsWith("udl_") && Langs.Get(id).Id == id && Langs.Get(id).IsUserDefined, "ImportUdl 이 돌려준 id " + id);
      } else if (f[0] == "UDLCLEAR") { other++; Langs.ClearUdl(); }
    }
    Check(Langs.Get("없는 문법").Id == "text" && Langs.Get(null).Id == "text", "Get 은 모르는 id 에 일반 텍스트를 줘야 한다");
    Check(cases > 600, "사례가 너무 적다: " + cases);
    Console.WriteLine("[diff] 사례 " + cases + "개, 줄 " + lines + ", 글자 " + chars + " 비교 (" + sw.ElapsedMilliseconds + " ms). 문법 정의 " + langChecks + "건, 그 밖 " + other + "건.");
    Console.WriteLine("[diff] JS 가 글자를 빠뜨려 비교하지 않은 줄 " + skipped + "개 (" + string.Join(", ", skipBy.Select(p => p.Key + " " + p.Value)) + ")");
  }
  static string Cut(string s) { s = s.Replace('\t', '→'); return s.Length > 70 ? s.Substring(0, 70) + "…" : s; }

  // =============================== 진짜 Scintilla ===============================
  const int SCI_GETENDSTYLED = 2028, SCI_GETLINESTATE = 2093, SCI_POSITIONFROMLINE = 2167, SCI_COLOURISE = 4003, SCI_GETLENGTH = 2006, SCI_GETSTYLEAT = 2010, SCI_GETLEXER = 4002;
  static int M(Scintilla sci, int msg, int w, int l) { return sci.DirectMessage(msg, new IntPtr(w), new IntPtr(l)).ToInt32(); }

  static Form form; static Scintilla sci;
  static void MakeControl() {
    if (sci != null) return;
    form = new Form(); form.ShowInTaskbar = false; form.Size = new System.Drawing.Size(900, 600);
    sci = new Scintilla(); sci.Dock = DockStyle.Fill;
    form.Controls.Add(sci);
    IntPtr h = form.Handle; h = sci.Handle; // 창은 보이지 않게 두고 핸들만 만든다
  }
  // Scintilla 가 칠한 것(글자 위치로 읽음) == 순수 함수
  static long CompareControl(string what, string lang, string text, char delim, bool viaWrapper) {
    int[] want = delim == 0 ? Highlighter.StylesForText(lang, text) : Highlighter.StylesForText(lang, text, delim);
    int docLen = M(sci, SCI_GETLENGTH, 0, 0);
    Check(M(sci, SCI_GETENDSTYLED, 0, 0) == docLen, what + ": 끝까지 칠하지 않음 " + M(sci, SCI_GETENDSTYLED, 0, 0) + "/" + docLen);
    int bad = 0;
    if (viaWrapper) {
      for (int i = 0; i < text.Length; i++) {
        if (char.IsLowSurrogate(text[i]) && i > 0 && char.IsHighSurrogate(text[i - 1])) continue; // 대리쌍의 뒤쪽은 앞쪽과 같은 바이트들
        int got = sci.GetStyleAt(i);
        if (got != want[i] && bad++ < 3) Fail(what + ": 글자 " + i + " 스타일 " + got + " != " + want[i] + " 근처 [" + Cut(text.Substring(Math.Max(0, i - 15), Math.Min(30, text.Length - Math.Max(0, i - 15)))) + "]");
      }
    } else {
      // 바이트 위치로 읽는다: 글자마다의 UTF-8 길이는 .NET 의 인코더에게 묻는다 (렉서의 디코더와 다른 길)
      int b = 0; var enc = new UTF8Encoding(false);
      for (int i = 0; i < text.Length; i++) {
        int n;
        if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) { n = 4; }
        else if (char.IsLowSurrogate(text[i]) && i > 0 && char.IsHighSurrogate(text[i - 1])) { n = 0; }
        else n = enc.GetByteCount(text.Substring(i, 1));
        for (int k = 0; k < n; k++) {
          int got = M(sci, SCI_GETSTYLEAT, b + k, 0);
          if (got != want[i] && bad++ < 3) Fail(what + ": 글자 " + i + " 바이트 " + (b + k) + " 스타일 " + got + " != " + want[i]);
        }
        b += n;
      }
      Check(b == docLen, what + ": 바이트 수 " + b + " != " + docLen);
    }
    // 줄 상태
    List<string> ls = SplitLines(text); int state = 0;
    for (int k = 0; k < ls.Count; k++) {
      if (delim == 0) Highlighter.StylesForLine(lang, ls[k], ref state); else Highlighter.StylesForLine(lang, ls[k], ref state, delim);
      int got = M(sci, SCI_GETLINESTATE, k, 0);
      if (got != state && Langs.Get(lang).Id != "text" && IsMultiline(lang) && bad++ < 3) Fail(what + ": 줄 " + (k + 1) + " 상태 " + got + " != " + state);
    }
    return text.Length;
  }
  // 여러 줄 상태를 쓰는 문법만 줄 상태를 적는다
  static bool IsMultiline(string lang) {
    LangDef d = Langs.Get(lang);
    return d.IsUserDefined || lang == "sql" || lang == "javascript" || lang == "java" || lang == "python" || lang == "json" || lang == "html" || lang == "css" || lang == "markdown";
  }
  static void Load(string text, string lang) {
    sci.Text = text;
    sci.EmptyUndoBuffer();
    Highlighter.Attach(sci, lang);
    Highlighter.StyleAll(sci);
  }

  static void RunLive() {
    MakeControl();
    Console.WriteLine("[live] Scintilla " + sci.ScintillaVersion + ", 래퍼 " + typeof(Scintilla).Assembly.GetName().Version);
    Langs.ClearUdl();
    string udlId = Langs.ImportUdl(File.ReadAllText(Path.Combine(baseDir, "..", "udl-test.xml"), Encoding.UTF8));
    var inputs = new Dictionary<string, string>();
    foreach (string row in File.ReadAllText(Path.Combine(expDir, "manifest.txt"), Encoding.UTF8).Split('\n')) {
      string[] f = row.Split('\t');
      if (f[0] == "CASE" && !inputs.ContainsKey(f[1])) inputs[f[1]] = ReadU16(f[4]);
    }
    var sw = Stopwatch.StartNew(); long chars = 0; int n = 0;
    foreach (var kv in inputs) {
      string name = kv.Key, text = kv.Value;
      if (name == "lone-surrogates" || name == "limit-exact") continue; // 앞의 것은 UTF-8 로 못 담고, 뒤의 것은 너무 크다(같은 꼴이 fuzz-long 에 있다)
      bool big = text.Length > 60000;
      foreach (LangDef d in Langs.All) {
        if (big && !(d.Id == "html" || d.Id == "javascript" || d.Id == "java" || d.Id == "css" || d.Id == "log" || d.Id == "markdown" || d.Id == udlId)) continue;
        Load(text, d.Id);
        if (sci.Text != text) { Fail(name + ": 컨트롤에 넣은 글이 달라짐"); break; }
        Check(M(sci, SCI_GETLEXER, 0, 0) == 0, "컨테이너 렉서가 아님");
        chars += CompareControl(name + " [" + d.Id + "]", d.Id, text, (char)0, !big);
        n++;
      }
    }
    // CSV 구분자
    foreach (char del in new[] { '\t', ';', '|' }) {
      Highlighter.SetCsvDelimiter(sci, del);
      Load(inputs["edge"], "csv");
      Check(Highlighter.GetCsvDelimiter(sci) == del, "구분자 기억");
      chars += CompareControl("edge [csv " + (int)del + "]", "csv", inputs["edge"], del, true); n++;
    }
    Console.WriteLine("[live] " + n + "개 (글 × 문법) 를 컨트롤에서 칠해 순수 함수와 비교, 글자 " + chars + " (" + sw.ElapsedMilliseconds + " ms)");

    // ---- 편집 후 다시 칠하기 ----
    var sb = new StringBuilder();
    for (int i = 0; i < 3000; i++) sb.Append(i % 7 == 3 ? "  // 한글 주석 " + i + "\n" : "  int v" + i + " = call(" + i + ", \"문자열\"); /* 짧은 블록 */\n");
    string doc = sb.ToString();
    Load(doc, "java");
    CompareControl("편집 전", "java", doc, (char)0, true);
    // 1) 블록 주석을 열어서 여러 줄을 주석으로 만든다
    int at = sci.Lines[1000].Position;
    sci.InsertText(at, "/* 여는 주석 한글\n");
    string doc2 = doc.Insert(at, "/* 여는 주석 한글\n"); // 이 문서는 줄 1000 앞까지 글자 위치로 넣어도 된다 (InsertText 가 글자 위치를 받는다)
    Check(sci.Text == doc2, "편집 1 글");
    int es = M(sci, SCI_GETENDSTYLED, 0, 0);
    Check(es <= M(sci, SCI_POSITIONFROMLINE, 1000, 0), "편집하면 칠한 끝이 그 줄 앞으로 물러나야 한다: " + es);
    // 보이는 만큼만(60줄) 칠해 달라고 한다 → 그 범위가 맞아야 한다
    M(sci, SCI_COLOURISE, es, M(sci, SCI_POSITIONFROMLINE, 1060, 0));
    int[] want2 = Highlighter.StylesForText("java", doc2);
    int vis0 = sci.Lines[1000].Position, vis1 = sci.Lines[1060].Position, badv = 0;
    for (int i = vis0; i < vis1; i++) if (sci.GetStyleAt(i) != want2[i] && badv++ < 3) Fail("편집 1: 보이는 범위 글자 " + i + " 스타일 " + sci.GetStyleAt(i) + " != " + want2[i]);
    Check(want2[sci.Lines[1001].Position + 3] == Highlighter.Comment && want2[sci.Lines[999].Position + 3] != Highlighter.Comment, "편집 1: 아래 줄이 주석이 되어야 한다");
    Check(M(sci, SCI_GETENDSTYLED, 0, 0) < M(sci, SCI_GETLENGTH, 0, 0), "편집 1: 보이는 만큼만 칠해야 한다");
    M(sci, SCI_COLOURISE, M(sci, SCI_GETENDSTYLED, 0, 0), -1);
    CompareControl("편집 1 (블록 열기)", "java", doc2, (char)0, true);
    // 2) 주석 한가운데에 닫는 기호를 넣는다
    int at2 = sci.Lines[1001].Position + 5;
    sci.InsertText(at2, "*/ x = \"닫음\"; ");
    string doc3 = doc2.Insert(at2, "*/ x = \"닫음\"; ");
    M(sci, SCI_COLOURISE, M(sci, SCI_GETENDSTYLED, 0, 0), -1);
    CompareControl("편집 2 (주석 가운데서 닫기)", "java", doc3, (char)0, true);
    // 3) 되돌리기 두 번
    sci.Undo(); M(sci, SCI_COLOURISE, M(sci, SCI_GETENDSTYLED, 0, 0), -1);
    CompareControl("되돌리기 1", "java", doc2, (char)0, true);
    sci.Undo(); M(sci, SCI_COLOURISE, M(sci, SCI_GETENDSTYLED, 0, 0), -1);
    CompareControl("되돌리기 2", "java", doc, (char)0, true);
    // 4) 줄 지우기·붙이기
    sci.DeleteRange(sci.Lines[10].Position, sci.Lines[500].Position - sci.Lines[10].Position);
    string doc4 = doc.Remove(sci.Lines[10].Position, 0); // 아래에서 컨트롤의 글로 다시 잡는다
    doc4 = sci.Text;
    sci.AppendText("/* 끝에 연 주석\n한글 줄\n");
    doc4 += "/* 끝에 연 주석\n한글 줄\n";
    M(sci, SCI_COLOURISE, M(sci, SCI_GETENDSTYLED, 0, 0), -1);
    CompareControl("줄 지우기·덧붙이기", "java", doc4, (char)0, true);
    // 5) 문법 바꾸기
    Highlighter.Attach(sci, "python");
    Check(M(sci, SCI_GETENDSTYLED, 0, 0) == 0, "문법을 바꾸면 처음부터 다시 칠해야 한다");
    M(sci, SCI_COLOURISE, M(sci, SCI_GETENDSTYLED, 0, 0), -1);
    CompareControl("문법 바꾸기", "python", doc4, (char)0, true);
    Check(Highlighter.LanguageOf(sci) == "python", "LanguageOf");
    // 6) 붙어 있는 사용자 언어를 다시 불러오면 저절로 다시 칠한다
    string luaText = inputs["udl-sample"];
    Load(luaText, udlId);
    CompareControl("UDL", udlId, luaText, (char)0, true);
    Langs.ImportUdl(File.ReadAllText(Path.Combine(expDir, "udl2.xml"), Encoding.UTF8));
    Check(M(sci, SCI_GETENDSTYLED, 0, 0) == 0, "UDL 을 다시 불러오면 처음부터 다시 칠해야 한다");
    M(sci, SCI_COLOURISE, 0, -1);
    CompareControl("UDL 다시 불러오기", udlId, luaText, (char)0, true);
    Langs.ClearUdl();
    M(sci, SCI_COLOURISE, M(sci, SCI_GETENDSTYLED, 0, 0), -1);
    CompareControl("UDL 지우기", "text", luaText, (char)0, true);
    Check(Highlighter.LanguageOf(sci) == "text", "UDL 을 지우면 일반 텍스트로");
    // 7) 색
    sci.StyleClearAll();
    Highlighter.ApplyColors(sci, false);
    Check(sci.Styles[Highlighter.Keyword].ForeColor.ToArgb() == System.Drawing.Color.FromArgb(0x0b, 0x5c, 0xad).ToArgb() && sci.Styles[Highlighter.Keyword].Bold, "밝은 테마 키워드 색");
    Check(sci.Styles[Highlighter.String].ForeColor.ToArgb() == System.Drawing.Color.FromArgb(0xa3, 0x15, 0x15).ToArgb() && !sci.Styles[Highlighter.String].Bold, "밝은 테마 문자열 색");
    Highlighter.ApplyColors(sci, true);
    Check(sci.Styles[Highlighter.Csv5].ForeColor.ToArgb() == System.Drawing.Color.FromArgb(0xce, 0x91, 0x78).ToArgb(), "어두운 테마 CSV 색");
    Check(sci.Styles[Highlighter.Heading].Bold && sci.Styles[Highlighter.Error].Bold && sci.Styles[Highlighter.Warning].Bold && !sci.Styles[Highlighter.Comment].Italic, "굵기");
    Console.WriteLine("[live] 편집·되돌리기·문법 바꾸기·UDL 다시 불러오기·색 확인 끝");
  }

  // =============================== 속도 ===============================
  static string MakeBig(string kind, int lines) {
    var sb = new StringBuilder(lines * 48);
    for (int i = 0; i < lines; i++) {
      switch (kind) {
        case "javascript":
          if (i % 50 == 10) sb.Append("/* 여러 줄 주석 ").Append(i).Append('\n');
          else if (i % 50 == 11) sb.Append("   한글 설명이 이어진다 */\n");
          else if (i % 9 == 0) sb.Append("  // 한글 주석 ").Append(i).Append('\n');
          else sb.Append("  const value").Append(i).Append(" = compute(items[").Append(i % 100).Append("], \"문자열 ").Append(i).Append("\") + 0x1F;\n");
          break;
        case "log":
          sb.Append("2026-12-28 10:").Append((i / 60 % 60).ToString("00")).Append(':').Append((i % 60).ToString("00")).Append('.').Append((i % 1000).ToString("000"))
            .Append(i % 17 == 0 ? " ERROR " : i % 5 == 0 ? " WARN  " : " INFO  ").Append("[worker-").Append(i % 8).Append("] 요청 처리 \"GET /api/items/").Append(i).Append("\" 200 ").Append(i % 977).Append("ms\n");
          break;
        case "html":
          sb.Append(i % 40 == 0 ? "<!-- 구역 " + i + " -->\n" : "  <div class=\"row\" data-id=" + i + "><span>항목 " + i + "</span><a href='/x/" + i + "'>열기</a></div>\n");
          break;
        case "csv":
          sb.Append(i).Append(",\"이름, ").Append(i).Append("\",").Append(i * 3 % 1000).Append(",2026-12-28,서울,").Append(i % 2 == 0 ? "Y" : "N").Append(",메모 ").Append(i).Append('\n');
          break;
        case "abap":
          sb.Append(i % 11 == 0 ? "* 별 주석 " + i + "\n" : "  SELECT SINGLE matnr FROM mara INTO @DATA(lv_" + i + ") WHERE matnr = '" + i + "'. \" 꼬리 주석\n");
          break;
        default:
          sb.Append("그냥 글 한 줄 ").Append(i).Append(" the quick brown fox jumps over the lazy dog\n");
          break;
      }
    }
    return sb.ToString();
  }
  static void RunPerf() {
    MakeControl();
    const int N = 200000;
    Console.WriteLine("[perf] 20만 줄 문서 (Scintilla 컨트롤에서 처음부터 끝까지 칠하기 / 한 줄 고친 뒤 화면 60줄 다시 칠하기 / 순수 함수)");
    foreach (string lang in new[] { "javascript", "log", "html", "csv", "abap", "text", "markdown" }) {
      string text = MakeBig(lang == "markdown" ? "text" : lang, N);
      sci.Text = text; sci.EmptyUndoBuffer();
      Highlighter.Attach(sci, lang);
      var sw = Stopwatch.StartNew();
      Highlighter.StyleAll(sci);
      double full = sw.Elapsed.TotalMilliseconds;
      Check(M(sci, SCI_GETENDSTYLED, 0, 0) == M(sci, SCI_GETLENGTH, 0, 0), "perf: 끝까지 칠하지 않음");
      // 다시 한 번 (버퍼가 이미 잡힌 상태)
      sw.Restart(); Highlighter.StyleAll(sci); double full2 = sw.Elapsed.TotalMilliseconds;
      // 가운데 한 줄을 고치고 보이는 60줄만
      double edit = 0; int reps = 50;
      for (int r = 0; r < reps; r++) {
        int ln = N / 2 + r * 3;
        sci.InsertText(sci.Lines[ln].Position + 2, "x");
        int es = M(sci, SCI_GETENDSTYLED, 0, 0);
        sw.Restart();
        M(sci, SCI_COLOURISE, es, M(sci, SCI_POSITIONFROMLINE, ln + 60, 0));
        edit += sw.Elapsed.TotalMilliseconds;
      }
      sw.Restart();
      int[] pure = Highlighter.StylesForText(lang, text);
      double pureMs = sw.Elapsed.TotalMilliseconds;
      Console.WriteLine(string.Format("[perf] {0,-10} {1,5:0.0} MB  전체 {2,6:0} ms (두 번째 {3,6:0} ms)  한 줄 편집 {4,6:0.000} ms  순수 {5,6:0} ms",
        lang, Encoding.UTF8.GetByteCount(text) / 1048576.0, full, full2, edit / reps, pureMs));
      if (lang == "javascript") {
        // 맨 위에서 블록 주석을 열고 문서 끝으로 간 경우 (가장 나쁜 경우 = 전체 다시 칠하기)
        sci.InsertText(0, "/* ");
        sw.Restart();
        M(sci, SCI_COLOURISE, M(sci, SCI_GETENDSTYLED, 0, 0), -1);
        Console.WriteLine(string.Format("[perf] {0,-10} 맨 위에 /* 를 넣고 끝까지 다시 칠하기 {1:0} ms", lang, sw.Elapsed.TotalMilliseconds));
        string t2 = sci.Text;
        CompareControl("perf 뒤 검증", lang, t2, (char)0, false);
      }
    }
    // 아주 긴 한 줄
    string longLine = new string('x', 50) + string.Concat(Enumerable.Repeat(" word \"str\" 123 /* c */", 100000));
    sci.Text = longLine; Highlighter.Attach(sci, "java");
    var sw2 = Stopwatch.StartNew(); Highlighter.StyleAll(sci);
    Console.WriteLine(string.Format("[perf] 한 줄짜리 {0:0.0} MB (HL_LIMIT 뒤는 칠하지 않음) {1:0} ms", longLine.Length / 1048576.0, sw2.Elapsed.TotalMilliseconds));
    CompareControl("긴 한 줄", "java", longLine, (char)0, false);
  }
}
