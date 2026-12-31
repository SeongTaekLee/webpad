// DiffView 시험. run-controls.cmd 가 빌드해서 돌린다. (먼저 node tests\js-ref.js 로 원본 JS 의 기준 결과를 만들어 둔다.)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using ScintillaNET;

static class DiffViewTest
{
    static int pass, fail;
    static void Ok(bool cond, string name) { if (cond) pass++; else { fail++; Console.WriteLine("  FAIL: " + name); } }
    static void Eq(string got, string want, string name)
    {
        if (got == want) pass++;
        else { fail++; Console.WriteLine("  FAIL: " + name + "\n    got:  " + Show(got) + "\n    want: " + Show(want)); }
    }
    static void Eq(int got, int want, string name) { Eq(got.ToString(), want.ToString(), name); }
    static string Show(string s) { if (s == null) return "(null)"; if (s.Length > 300) s = s.Substring(0, 300) + "…"; return "\"" + s.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t") + "\""; }

    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);

    static string outDir; static Form form; static DiffView v;
    static int closeReq, swapReq;

    [STAThread]
    static int Main()
    {
        Console.OutputEncoding = Encoding.UTF8;
        outDir = AppDomain.CurrentDomain.BaseDirectory;
        // 창 안에서 난 오류가 대화 상자로 멈추지 않고 시험 실패로 드러나게
        Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e) { Console.WriteLine("창 오류: " + e.Exception); Console.Out.Flush(); Environment.Exit(2); };
        Application.EnableVisualStyles();
        try
        {
            Run("DiffCore: 원본 JS 와 같은 결과", TestCoreAgainstJs);
            form = new Form(); form.Text = "DiffView 시험"; form.StartPosition = FormStartPosition.Manual; form.Location = new Point(40, 40); form.ClientSize = new Size(1000, 520);
            form.ShowInTaskbar = false; form.Opacity = 0;
            v = new DiffView(); v.Dock = DockStyle.Fill; form.Controls.Add(v);
            form.Show(); Application.DoEvents();
            Run("알려진 입력", TestKnown);
            Run("공백 무시", TestWhitespace);
            Run("다음·이전 차이", TestNav);
            Run("같이 굴리기", TestScrollSync);
            Run("닫기·바꾸기", TestEvents);
            Run("10만 줄", TestBig);
            Run("좁은 창·큰 배율", TestNarrow);
            Run("화면 찍기", TestScreenshot);
            form.Close();
        }
        catch (Exception ex) { fail++; Console.WriteLine("예외: " + ex); }
        Console.WriteLine("DiffViewTest: 통과 " + pass + ", 실패 " + fail);
        return fail == 0 ? 0 : 1;
    }
    static void Run(string name, Action a)
    {
        int f0 = fail; Stopwatch sw = Stopwatch.StartNew(); if (Environment.GetEnvironmentVariable("TEST_TRACE") != null) Console.WriteLine("시작: " + name);
        a();
        Console.WriteLine((fail == f0 ? "[통과] " : "[실패] ") + name + " (" + sw.ElapsedMilliseconds + "ms)");
    }
    static void Pump() { for (int i = 0; i < 4; i++) { form.Update(); Application.DoEvents(); } }

    static string RowsStr(DiffCore.Result r)
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < r.Rows.Length; i++) { if (i > 0) sb.Append('|'); sb.Append(r.Rows[i].Type).Append(':').Append(r.Rows[i].L).Append(':').Append(r.Rows[i].R); }
        return sb.ToString();
    }
    static string ViewRows()
    {
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < v.RowCount; i++) { if (i > 0) sb.Append('|'); sb.Append(v.GetRowType(i)).Append(':').Append(v.GetRowLeft(i)).Append(':').Append(v.GetRowRight(i)); }
        return sb.ToString();
    }

    static void TestCoreAgainstJs()
    {
        JavaScriptSerializer ser = new JavaScriptSerializer(); ser.MaxJsonLength = int.MaxValue;
        Dictionary<string, object> js = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(outDir, "js-ref.json"), Encoding.UTF8));
        int n = 0, rough = 0;
        foreach (object o in (IEnumerable)js["diff"])
        {
            Dictionary<string, object> c = (Dictionary<string, object>)o;
            string a = (string)c["a"], b = (string)c["b"]; bool ws = (bool)c["ws"];
            DiffCore.Result r = DiffCore.Compare(a, b, ws);
            string tag = "diff #" + n + (a.Length < 200 ? " " + Show(a) + " / " + Show(b) + (ws ? " (공백 무시)" : "") : "");
            Eq(RowsStr(r), (string)c["rows"], tag);
            StringBuilder bl = new StringBuilder(); foreach (object x in (IEnumerable)c["blocks"]) bl.Append(Convert.ToInt32(x)).Append(',');
            StringBuilder bl2 = new StringBuilder(); foreach (int x in r.Blocks) bl2.Append(x).Append(',');
            Eq(bl2.ToString(), bl.ToString(), tag + " blocks");
            Eq(r.Added + "/" + r.Deleted + "/" + r.Changed + "/" + r.Rough, Convert.ToInt32(c["add"]) + "/" + Convert.ToInt32(c["del"]) + "/" + Convert.ToInt32(c["chg"]) + "/" + (bool)c["rough"], tag + " 개수");
            if (r.Rough) rough++;
            n++;
        }
        Ok(n > 300, "diff 사례 수 " + n); Ok(rough >= 1, "대략 표시 사례 포함");
        // 줄 안 비교
        int p, ea, eb;
        DiffCore.Inline("hello world", "hello brave world", out p, out ea, out eb); Eq(p + "," + ea + "," + eb, "6,6,12", "inline 끼워 넣기");
        DiffCore.Inline("abcXYZdef", "abc123def", out p, out ea, out eb); Eq(p + "," + ea + "," + eb, "3,6,6", "inline 가운데");
        DiffCore.Inline("same", "same", out p, out ea, out eb); Eq(p + "," + ea + "," + eb, "4,4,4", "inline 같음");
        Eq(DiffCore.Normalize("  a \t b\u3000c  "), "a b c", "normalize");
    }

    static string Markers(Scintilla sc)
    {
        // 줄마다: d 왼쪽에만, a 오른쪽에만, c 바뀜, g 채움 줄, . 없음 / 지금 차이 표시는 대문자
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < sc.Lines.Count; i++)
        {
            uint m = sc.Lines[i].MarkerGet();
            char ch = (m & 1) != 0 ? 'd' : (m & 2) != 0 ? 'a' : (m & 4) != 0 ? 'c' : (m & 8) != 0 ? 'g' : '.';
            if ((m & 16) != 0) ch = char.ToUpper(ch);
            sb.Append(ch);
        }
        return sb.ToString();
    }
    static string Marked(Scintilla sc, int line)
    {
        // 그 줄에서 표시(indicator 8)가 칠해진 글자들
        string t = sc.Lines[line].Text.TrimEnd('\n'); int start = sc.Lines[line].Position;
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < t.Length; i++) if (sc.Indicators[8].ValueAt(start + i) != 0) sb.Append(t[i]);
        return sb.ToString();
    }

    static void TestKnown()
    {
        v.IgnoreWhitespace = false;
        v.Compare("왼쪽.txt", "a\nb\nc\nd\ne", "오른쪽.txt", "a\nB수정\nc\nx\ny\nd");
        Pump();
        Eq(ViewRows(), "s:0:0|c:1:1|s:2:2|a:-1:3|a:-1:4|s:3:5|d:4:-1", "줄 맞춤");
        Eq(v.DiffCount, 3, "DiffCount"); Eq(v.RowCount, 7, "RowCount");
        Eq(v.TitleText, "왼쪽.txt  ↔  오른쪽.txt", "제목");
        Eq(v.StatusText, "차이 3곳 · 바뀜 1 · 왼쪽에만 1 · 오른쪽에만 2", "상태 글");
        Eq(v.LeftEditor.Text, "a\nb\nc\n\n\nd\ne", "왼쪽 글(채움 줄 포함)");
        Eq(v.RightEditor.Text, "a\nB수정\nc\nx\ny\nd\n", "오른쪽 글(채움 줄 포함)");
        Eq(v.LeftEditor.Lines.Count, v.RightEditor.Lines.Count, "두 쪽 줄 수 같음");
        Eq(Markers(v.LeftEditor), ".C.gg.d", "왼쪽 줄 배경"); Eq(Markers(v.RightEditor), ".C.aa.g", "오른쪽 줄 배경");
        Eq(v.CurrentDiff, 0, "비교하면 첫 차이로"); Eq(v.PositionText, "1 / 3", "위치 글");
        Eq(Marked(v.LeftEditor, 1), "b", "왼쪽 바뀐 글자"); Eq(Marked(v.RightEditor, 1), "B수정", "오른쪽 바뀐 글자");
        Eq(Marked(v.LeftEditor, 0) + Marked(v.RightEditor, 3), "", "다른 줄에는 표시 없음");
        // 줄 번호(원래 문서 번호): 채움 줄은 비어 있다
        Eq(v.LeftEditor.Lines[5].MarginText, "4", "왼쪽 여백 줄 번호"); Eq(v.LeftEditor.Lines[3].MarginText, "", "채움 줄 번호 없음"); Eq(v.RightEditor.Lines[5].MarginText, "6", "오른쪽 여백 줄 번호");
        Ok(v.LeftEditor.ReadOnly && v.RightEditor.ReadOnly, "읽기 전용");
        // 줄 안 표시: 한글·이모지 사이
        v.Compare("l", "값: 사과🍎 끝", "r", "값: 배🍐 끝"); Pump();
        Eq(Marked(v.LeftEditor, 0), "사과🍎", "한글·이모지 표시(왼쪽)"); Eq(Marked(v.RightEditor, 0), "배🍐", "한글·이모지 표시(오른쪽)");
        // 같은 문서
        v.Compare("a", "x\ny\n", "b", "x\ny\n"); Pump();
        Eq(v.DiffCount, 0, "같은 문서 DiffCount"); Eq(v.StatusText, "두 문서가 같아요 ✓", "같은 문서 상태 글"); Eq(v.CurrentDiff, -1, "같으면 지금 차이 없음"); Eq(Markers(v.LeftEditor), "...", "같으면 배경 없음");
        v.NextDiff(); v.PrevDiff(); Eq(v.CurrentDiff, -1, "차이 없으면 이동 안 함");
        // CRLF 문서
        v.Compare("a", "x\r\ny\r\nz", "b", "x\ny2\nz"); Pump(); Eq(ViewRows(), "s:0:0|c:1:1|s:2:2", "CRLF 와 LF 섞여도 줄 단위"); Eq(Marked(v.RightEditor, 1), "2", "CRLF 줄 안 표시");
        // 빈 문서
        v.Compare("a", "", "b", "새 줄\n둘"); Pump(); Eq(ViewRows(), "c:0:0|a:-1:1", "빈 문서와 비교"); Eq(v.LeftEditor.Text, "\n", "빈 문서 쪽 채움");
        // 맨 앞에 끼어든 줄(왼쪽 맨 위가 채움 줄)
        v.Compare("a", "b\nc", "b", "new\nb\nc"); Pump(); Eq(ViewRows(), "a:-1:0|s:0:1|s:1:2", "맨 앞 추가"); Eq(Markers(v.LeftEditor), "G..", "맨 위 채움 줄"); Eq(v.LeftEditor.Lines[0].MarginText, "", "맨 위 채움 줄 번호 없음"); Eq(v.LeftEditor.Lines[1].MarginText, "1", "그 다음 줄이 1번");
    }

    static void TestWhitespace()
    {
        v.IgnoreWhitespace = false;
        v.Compare("l", "if (a) {\n    x = 1;\n}\nend", "r", "if (a)  {\n\tx = 1;\n}\nEND");
        Pump();
        Eq(v.DiffCount, 2, "공백 차이도 차이"); Eq(ViewRows(), "c:0:0|c:1:1|s:2:2|c:3:3", "공백 포함 비교");
        v.IgnoreWhitespace = true; Pump();
        Eq(v.DiffCount, 1, "공백 무시하면 한 곳"); Eq(ViewRows(), "s:0:0|s:1:1|s:2:2|c:3:3", "공백 무시 비교");
        Eq(v.StatusText, "차이 1곳 · 바뀜 1 · 왼쪽에만 0 · 오른쪽에만 0", "공백 무시 상태 글");
        Eq(v.RightEditor.Lines[1].Text, "\tx = 1;\n", "글은 원래대로 보여줌");
        v.IgnoreWhitespace = false; Pump(); Eq(v.DiffCount, 2, "다시 끄면 원래대로");
    }

    static void TestNav()
    {
        StringBuilder a = new StringBuilder(), b = new StringBuilder();
        for (int i = 0; i < 600; i++)
        {
            a.Append("줄 ").Append(i).Append('\n');
            if (i == 100) b.Append("줄 100 고침\n"); else if (i == 300) { } else b.Append("줄 ").Append(i).Append('\n');
            if (i == 450) b.Append("끼워 넣은 줄 1\n끼워 넣은 줄 2\n");
        }
        v.Compare("왼", a.ToString(), "오", b.ToString()); Pump();
        Eq(v.DiffCount, 3, "차이 세 곳"); Eq(v.CurrentDiff, 0, "처음엔 첫 차이");
        Eq(v.GetDiffRow(0) + "," + v.GetDiffRow(1) + "," + v.GetDiffRow(2), "100,300,451", "차이 자리");
        int third = Math.Max(1, v.RightEditor.LinesOnScreen) / 3;
        Eq(v.FirstVisibleRow, 100 - third, "첫 차이가 화면 1/3 자리에"); Eq(v.LeftEditor.FirstVisibleLine, v.RightEditor.FirstVisibleLine, "두 쪽 같은 줄");
        v.NextDiff(); Pump(); Eq(v.CurrentDiff, 1, "다음"); Eq(v.FirstVisibleRow, 300 - third, "둘째 차이로 굴림"); Eq(v.LeftEditor.FirstVisibleLine, 300 - third, "왼쪽도 굴림"); Eq(v.PositionText, "2 / 3", "위치 2/3");
        v.NextDiff(); Pump(); Eq(v.CurrentDiff, 2, "다음 2"); Eq(v.FirstVisibleRow, 451 - third, "셋째 차이로 굴림");
        Ok((v.RightEditor.Lines[451].MarkerGet() & 16) != 0 && (v.RightEditor.Lines[452].MarkerGet() & 16) != 0 && (v.RightEditor.Lines[453].MarkerGet() & 16) == 0, "지금 차이 표시는 그 덩어리만");
        Ok((v.RightEditor.Lines[300].MarkerGet() & 16) == 0, "앞 덩어리 표시는 지워짐");
        v.NextDiff(); Pump(); Eq(v.CurrentDiff, 0, "끝에서 다음은 처음으로"); Eq(v.FirstVisibleRow, 100 - third, "처음으로 굴림");
        v.PrevDiff(); Pump(); Eq(v.CurrentDiff, 2, "처음에서 이전은 끝으로");
        v.PrevDiff(); Pump(); Eq(v.CurrentDiff, 1, "이전");
    }

    static void TestScrollSync()
    {
        StringBuilder a = new StringBuilder(), b = new StringBuilder();
        for (int i = 0; i < 400; i++) { a.Append("왼쪽 줄 ").Append(i).Append(new string('-', i % 7 == 0 ? 300 : 3)).Append('\n'); b.Append(i % 50 == 0 ? "오른쪽만 다른 줄 " : "왼쪽 줄 ").Append(i).Append(new string('-', i % 7 == 0 ? 300 : 3)).Append('\n'); }
        v.Compare("a", a.ToString(), "b", b.ToString()); Pump();
        v.RightEditor.LineScroll(57, 0); Pump();
        Eq(v.LeftEditor.FirstVisibleLine, v.RightEditor.FirstVisibleLine, "오른쪽을 굴리면 왼쪽도"); Ok(v.RightEditor.FirstVisibleLine > 50, "실제로 굴렀음: " + v.RightEditor.FirstVisibleLine);
        v.LeftEditor.LineScroll(-20, 0); Pump();
        Eq(v.RightEditor.FirstVisibleLine, v.LeftEditor.FirstVisibleLine, "왼쪽을 굴리면 오른쪽도");
        v.LeftEditor.XOffset = 120; Pump(); v.LeftEditor.LineScroll(0, 5); Pump();
        Eq(v.RightEditor.XOffset, v.LeftEditor.XOffset, "가로로도 같이"); Ok(v.LeftEditor.XOffset > 0, "가로로 실제로 굴렀음: " + v.LeftEditor.XOffset);
    }

    static void TestEvents()
    {
        v.Compare("가.txt", "1\n2", "나.txt", "1\n3\n4"); Pump();
        Eq(ViewRows(), "s:0:0|c:1:1|a:-1:2", "바꾸기 전");
        // 구독자가 없으면 스스로 바꾼다
        ClickButton("좌우 바꾸기"); Pump();
        Eq(v.TitleText, "나.txt  ↔  가.txt", "좌우 바꾸기 제목"); Eq(ViewRows(), "s:0:0|c:1:1|d:2:-1", "좌우 바꾸기 결과");
        EventHandler onSwap = delegate { swapReq++; }; v.SwapRequested += onSwap; v.CloseRequested += delegate { closeReq++; };
        ClickButton("좌우 바꾸기"); Eq(swapReq, 1, "SwapRequested"); Eq(v.TitleText, "나.txt  ↔  가.txt", "구독자가 있으면 맡긴다");
        ClickButton("비교 닫기"); Eq(closeReq, 1, "CloseRequested");
        int d0 = v.CurrentDiff; ClickButton("↓ 다음 차이"); Ok(v.CurrentDiff != d0 || v.DiffCount == 1, "다음 차이 단추"); ClickButton("↑ 이전 차이");
        CheckBox ws = Find<CheckBox>(v, "공백 무시"); Ok(ws != null, "공백 무시 체크 상자");
        v.Compare("a", "x  y", "b", "x y"); Eq(v.DiffCount, 1, "체크 전"); ws.Checked = true; Eq(v.DiffCount, 0, "체크하면 다시 비교"); Ok(v.IgnoreWhitespace, "속성도 따라감"); ws.Checked = false;
        v.SwapRequested -= onSwap;
    }
    static void ClickButton(string text) { Button b = Find<Button>(v, text); if (b == null) { Ok(false, "단추 없음: " + text); return; } b.PerformClick(); }
    static T Find<T>(Control root, string text) where T : Control
    {
        foreach (Control c in root.Controls)
        {
            T t = c as T; if (t != null && c.Text == text) return t;
            T r = Find<T>(c, text); if (r != null) return r;
        }
        return null;
    }

    static void TestBig()
    {
        // 10만 줄, 여기저기 고침·삭제·추가 약 1%
        Random rnd = new Random(3);
        StringBuilder a = new StringBuilder(), b = new StringBuilder();
        int edits = 0;
        for (int i = 0; i < 100000; i++)
        {
            string line = "    DATA lv_" + i + " TYPE string. \" 줄 " + i + " " + rnd.Next(1000000);
            a.Append(line).Append('\n');
            int k = rnd.Next(300);
            if (k == 0) { b.Append(line).Append(" 고침\n"); edits++; }
            else if (k == 1) { edits++; }
            else if (k == 2) { b.Append(line).Append('\n').Append("    \" 새로 넣은 줄 ").Append(i).Append('\n'); edits++; }
            else b.Append(line).Append('\n');
        }
        string A = a.ToString(), B = b.ToString();
        Stopwatch sw = Stopwatch.StartNew();
        DiffCore.Result r = DiffCore.Compare(A, B, false); long tCore = sw.ElapsedMilliseconds;
        Ok(!r.Rough, "1% 고침은 정확히 맞춤"); Ok(r.Blocks.Length > 500 && r.Blocks.Length <= edits, "차이 덩어리 수 " + r.Blocks.Length + " / 고친 곳 " + edits);
        sw.Restart(); v.Compare("큰 왼쪽", A, "큰 오른쪽", B); long tView = sw.ElapsedMilliseconds;
        sw.Restart(); Pump(); long tPaint = sw.ElapsedMilliseconds;
        Eq(v.DiffCount, r.Blocks.Length, "10만 줄 DiffCount"); Eq(v.LeftEditor.Lines.Count, v.RightEditor.Lines.Count, "10만 줄 두 쪽 줄 수");
        sw.Restart(); for (int i = 0; i < 50; i++) v.NextDiff(); Pump(); long tNav = sw.ElapsedMilliseconds;
        Eq(v.LeftEditor.FirstVisibleLine, v.RightEditor.FirstVisibleLine, "10만 줄 같이 굴림");
        sw.Restart(); v.IgnoreWhitespace = true; long tWs = sw.ElapsedMilliseconds; v.IgnoreWhitespace = false;
        // 완전히 다른 두 문서(대략 표시)
        StringBuilder c = new StringBuilder(), d = new StringBuilder();
        for (int i = 0; i < 100000; i++) { c.Append("left only ").Append(i).Append('\n'); d.Append("right only ").Append(i * 7).Append('\n'); }
        sw.Restart(); v.Compare("c", c.ToString(), "d", d.ToString()); long tRough = sw.ElapsedMilliseconds; Pump();
        Ok(v.Rough, "완전히 다르면 대략 표시"); Ok(v.StatusText.EndsWith("차이가 많아 대략적으로 표시"), "대략 표시 글: " + v.StatusText); Eq(v.DiffCount, 1, "대략 표시 덩어리 하나");
        // 같은 10만 줄
        sw.Restart(); v.Compare("a", A, "a2", A); long tSame = sw.ElapsedMilliseconds; Eq(v.DiffCount, 0, "같은 10만 줄");
        Console.WriteLine("  10만 줄: 비교 계산 " + tCore + "ms, 화면까지 " + tView + "ms, 첫 그리기 " + tPaint + "ms, 다음 차이 50번 " + tNav + "ms, 공백 무시 다시 비교 " + tWs + "ms, 완전히 다른 문서 " + tRough + "ms, 같은 문서 " + tSame + "ms");
        Ok(tCore < 1500, "비교 계산 1.5초 안: " + tCore); Ok(tView < 4000, "화면까지 4초 안: " + tView); Ok(tRough < 6000, "완전히 다른 문서 6초 안: " + tRough); Ok(tNav < 1500, "이동 50번: " + tNav); Ok(tWs < 5000, "공백 무시: " + tWs);
    }

    static void TestScreenshot()
    {
        string a = "REPORT zdemo.\n\nDATA lv_name TYPE string.\nDATA lv_count TYPE i.\n\nSTART-OF-SELECTION.\n  lv_name = '홍길동'.\n  lv_count = 10.\n  WRITE: / lv_name, lv_count.\n  PERFORM old_form.\n\nFORM old_form.\n  WRITE / '예전 루틴'.\nENDFORM.\n";
        string b = "REPORT zdemo.\n\nDATA lv_name TYPE string.\nDATA lv_total TYPE p DECIMALS 2.\nDATA lv_count TYPE i.\n\nSTART-OF-SELECTION.\n  lv_name = '김철수'.\n  lv_count = 25.\n  lv_total = lv_count * '1.1'.\n  WRITE: / lv_name, lv_count, lv_total.\n\nFORM new_form.\n  WRITE / '새 루틴'.\n  WRITE / '한 줄 더'.\nENDFORM.\n";
        v.IgnoreWhitespace = false;
        v.Compare("zdemo_old.abap", a, "zdemo_new.abap", b); Pump();
        Shot("diffview-light.png");
        v.NextDiff(); v.NextDiff(); Pump();
        v.ApplyTheme(ColorTranslator.FromHtml("#1e1f22"), ColorTranslator.FromHtml("#d7dae0"), ColorTranslator.FromHtml("#3a3d43"), ColorTranslator.FromHtml("#5b9bff"), Color.FromArgb(82, 91, 155, 255), ColorTranslator.FromHtml("#8b919b"), new Font("Consolas", 10f));
        Pump();
        Shot("diffview-dark.png");
        Ok(File.Exists(Path.Combine(outDir, "diffview-light.png")), "화면 파일");
    }
    static void Shot(string name)
    {
        form.Refresh(); Application.DoEvents();
        using (Bitmap bmp = new Bitmap(form.ClientSize.Width, form.ClientSize.Height))
        {
            using (Graphics gr = Graphics.FromImage(bmp)) { IntPtr hdc = gr.GetHdc(); PrintWindow(form.Handle, hdc, 3); gr.ReleaseHdc(hdc); }
            bmp.Save(Path.Combine(outDir, name), ImageFormat.Png);
        }
    }
    // 창이 좁고 배율이 클 때: 위쪽 줄의 단추·글이 하나도 잘리거나 겹치지 않아야 한다
    static void TestNarrow()
    {
        float s0 = DiffView.UiScale;
        try
        {
            foreach (float sc in new float[] { 1f, 1.25f, 1.5f, 2f })
            {
                DiffView.UiScale = sc;
                using (Form f = new Form())
                {
                    f.StartPosition = FormStartPosition.Manual; f.Location = new Point(40, 40); f.ShowInTaskbar = false; f.Opacity = 0; f.FormBorderStyle = FormBorderStyle.None;
                    f.Font = new Font("맑은 고딕", 9f * sc); f.ClientSize = new Size(600, 400);
                    // 창은 화면보다 크게 만들 수 없어서(CI 화면은 작다) 너비는 창이 아니라 안쪽 판으로 바꾼다
                    Panel h = new Panel(); h.Size = new Size((int)(1100 * sc), (int)(400 * sc)); f.Controls.Add(h);
                    DiffView n = new DiffView(); n.Dock = DockStyle.Fill; h.Controls.Add(n); f.Show();
                    n.Compare("zdemo_old.abap", "a\nb\nc", "zdemo_new.abap", "a\nB\nc\nd");
                    Application.DoEvents();
                    Panel bar = null; foreach (Control c in n.Controls) if (c is Panel && c.Dock == DockStyle.Top) bar = (Panel)c;
                    Eq(bar.Width, (int)(1100 * sc), "시험 너비 (배율 " + sc + ")"); int wide = bar.Height; Ok(wide < 34 * sc * 1.5, "넓으면 한 줄 (배율 " + sc + "): " + wide); Eq(Clipped(bar), "", "넓을 때 (배율 " + sc + ")");
                    string bad = "";
                    for (int w = (int)(1100 * sc); w >= (int)(290 * sc) && bad == ""; w -= 13) { h.Size = new Size(w, h.Height); Application.DoEvents(); bad = Clipped(bar); if (bad != "") bad = "너비 " + w + ": " + bad; }
                    Eq(bad, "", "좁혀도 가려지지 않음 (배율 " + sc + ")");
                    Ok(bar.Height < n.Height / 2, "내용 자리가 남음 (배율 " + sc + "): " + bar.Height + " / " + n.Height);
                    n.Compare(new string('가', 120) + ".txt", "a", "나.txt", "b"); Application.DoEvents(); Eq(Clipped(bar), "", "긴 파일 이름 (배율 " + sc + ")"); n.Compare("a", "1", "b", "2");
                    h.Size = new Size((int)(1100 * sc), h.Height); Application.DoEvents();
                    Eq(bar.Height, wide, "다시 넓히면 한 줄 (배율 " + sc + ")");
                }
            }
        }
        finally { DiffView.UiScale = s0; }
    }
    static void Leaves(Control c, List<Control> o) { foreach (Control k in c.Controls) { if (!k.Visible) continue; if (k is Panel) Leaves(k, o); else if (k.Text != "") o.Add(k); } }
    static string Clipped(Panel bar)
    {
        List<Control> l = new List<Control>(); Leaves(bar, l); List<Rectangle> rs = new List<Rectangle>();
        foreach (Control c in l)
        {
            Rectangle r = bar.RectangleToClient(c.RectangleToScreen(new Rectangle(Point.Empty, c.Size)));
            for (Control p = c.Parent; ; p = p.Parent) { if (!bar.RectangleToClient(p.RectangleToScreen(p.ClientRectangle)).Contains(r)) return "'" + c.Text + "' 잘림 " + r + " / " + bar.Size; if (p == bar) break; }
            foreach (Rectangle q in rs) if (q.IntersectsWith(r)) return "'" + c.Text + "' 겹침 " + r;
            rs.Add(r);
        }
        return "";
    }
}
