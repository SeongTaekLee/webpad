// 자동 검증: WebPad.exe --data <빈 폴더> --selftest <결과 파일>
// 진짜 창을 띄우고 편집기에 글자·키를 보내 가며 기능을 확인한다. 같은 --data 폴더로 두 번 돌리면 두 번째는 "껐다 켠 뒤 복원"을 확인한다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using ScintillaNET;

public static class SelfTest
{
    public static void Run(MainForm f) { f.RunSelfTest(); }
}

public partial class MainForm
{
    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    static extern IntPtr SendMsg(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern bool GetKeyboardState(byte[] state);
    [DllImport("user32.dll")] static extern bool SetKeyboardState(byte[] state);

    StringBuilder stOut = new StringBuilder();
    int stPass, stFail;
    DialogResult stAnswer = DialogResult.None;      // 검증 중에 묻는 창 대신 쓸 답
    bool stAsk;      // 검증 중에도 "저장할까요?" 를 묻게 한다 (묻는 창 자체를 확인할 때)
    string stDir;

    void Chk(string name, bool ok, string detail = "")
    {
        if (ok) stPass++; else stFail++;
        stOut.AppendLine((ok ? "통과  " : "실패  ") + name + (ok || detail == "" ? "" : "  →  " + detail.Replace("\r", "\\r").Replace("\n", "\\n")));
    }
    void Eq(string name, string got, string want) { Chk(name, got == want, "기대 [" + Short(want) + "] 실제 [" + Short(got) + "]"); }
    void Eq(string name, int got, int want) { Chk(name, got == want, "기대 " + want + " 실제 " + got); }
    static string Short(string s) { if (s == null) return "(null)"; return s.Length > 300 ? s.Substring(0, 300) + "…" : s; }
    void Note(string s) { stOut.AppendLine("      " + s); }
    void Section(string s) { stOut.AppendLine(); stOut.AppendLine("[" + s + "]"); }

    void Pump(int ms)
    {
        Stopwatch sw = Stopwatch.StartNew();
        do { Application.DoEvents(); System.Threading.Thread.Sleep(5); } while (sw.ElapsedMilliseconds < ms);
    }
    bool WaitFor(Func<bool> cond, int ms)
    {
        Stopwatch sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms) { Application.DoEvents(); if (cond()) return true; System.Threading.Thread.Sleep(10); }
        return cond();
    }

    // 진짜 키보드 입력처럼: 글자는 WM_CHAR, 기능 키는 WM_KEYDOWN
    void TypeText(Scintilla s, string text)
    {
        foreach (char c in text)
        {
            if (c == '\n') Key(s, Keys.Enter);
            else SendMsg(s.Handle, 0x0102, new IntPtr(c), IntPtr.Zero);
        }
        Application.DoEvents();
    }
    void Key(Scintilla s, Keys k)
    {
        // 창의 단축키 처리(ProcessCmdKey)를 거친 뒤 편집기로 간다
        // Shift·Ctrl·Alt 는 이 스레드의 키 상태만 잠깐 바꿔서 흉내 낸다 (다른 프로그램에는 영향이 없다)
        byte[] st = new byte[256], old = new byte[256];
        GetKeyboardState(old);
        Array.Copy(old, st, 256);
        st[0x10] = (byte)((k & Keys.Shift) != 0 ? 0x80 : 0); st[0x11] = (byte)((k & Keys.Control) != 0 ? 0x80 : 0); st[0x12] = (byte)((k & Keys.Alt) != 0 ? 0x80 : 0);
        st[0xA0] = st[0xA1] = st[0x10]; st[0xA2] = st[0xA3] = st[0x11]; st[0xA4] = st[0xA5] = st[0x12];
        SetKeyboardState(st);
        try
        {
            Message m = Message.Create(s.Handle, 0x0100, new IntPtr((int)(k & Keys.KeyCode)), IntPtr.Zero);
            if (!ProcessCmdKey(ref m, k)) SendMsg(s.Handle, 0x0100, new IntPtr((int)(k & Keys.KeyCode)), IntPtr.Zero);
        }
        finally { SetKeyboardState(old); }
        Application.DoEvents();
    }

    Doc TDoc(string text, string name = null)
    {
        Doc d = NewDoc("", name);
        Activate(d);
        d.Sci.Text = text;
        d.Sci.EmptyUndoBuffer();
        d.Sci.GotoPosition(0);
        Application.DoEvents();
        return d;
    }
    string TFile(string name, byte[] bytes) { string p = Path.Combine(stDir, name); File.WriteAllBytes(p, bytes); return p; }
    string TFile(string name, string text) { return TFile(name, new UTF8Encoding(false).GetBytes(text)); }
    void Find(string q, bool cs = false, bool word = false, string mode = "normal")
    {
        if (!findBar.Visible) OpenFind(true);
        fCase.Checked = cs; fWord.Checked = word; fExt.Checked = mode == "ext"; fRe.Checked = mode == "regex";
        findInput.Text = q + " "; findInput.Text = q;
        Application.DoEvents();
    }

    public void RunSelfTest()
    {
        string outPath = Program.SelfTestOut ?? Path.Combine(Program.Data, "selftest.txt");
        stDir = Path.Combine(Program.Data, "t");
        string marker = Path.Combine(Program.Data, "phase1.done");
        bool phase2 = File.Exists(marker);
        try
        {
            Directory.CreateDirectory(stDir);
            stOut.AppendLine("웹패드 " + Program.Version + " 자동 검증 · " + (phase2 ? "2단계 (껐다 켠 뒤 복원)" : "1단계") + " · " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            Pump(300);
            string scen = Environment.GetEnvironmentVariable("WEBPAD_SCENARIO");
            if (scen == "dump") { Dump(outPath); Environment.ExitCode = 0; Close(); return; }
            if (scen == "hold") { Hold(); return; }
            if (Environment.GetEnvironmentVariable("WEBPAD_TEST_UPDATE") != null) { T_Update(); phase2 = true; }
            else if (phase2) Phase2(); else { Phase1(); File.WriteAllText(marker, "1"); }
        }
        catch (Exception ex)
        {
            stFail++;
            stOut.AppendLine("실패  검증 도중 예외  →  " + ex);
        }
        stOut.AppendLine();
        if (Log.Count > 0)
        {
            stFail++;
            stOut.AppendLine("실패  오류 기록이 " + Log.Count + "건 남았어요");
            stOut.AppendLine(Dialogs.LogReport(this));
        }
        stOut.AppendLine("결과: 통과 " + stPass + " · 실패 " + stFail);
        File.WriteAllText(outPath, stOut.ToString(), new UTF8Encoding(true));
        if (!phase2) SaveSession(true);
        Environment.ExitCode = stFail == 0 ? 0 : 1;
        Close();
    }

    // ---------- 바깥 각본용 ----------
    // dump: 지금 열려 있는 탭을 파일로 적고 끝낸다 (껐다 켠 뒤 무엇이 돌아왔는지 바깥에서 확인)
    void Dump(string outPath)
    {
        StringBuilder sb = new StringBuilder();
        foreach (Doc d in Docs)
            sb.Append("TAB|").Append(d.Title).Append("|file=").Append(d.Path != null ? 1 : 0).Append("|dirty=").Append(d.Dirty ? 1 : 0).Append("|").Append(d.Enc).Append("|")
              .Append(d.Text.Replace("\\", "\\\\").Replace("\r", "\\r").Replace("\n", "\\n")).Append("\n");
        sb.Append("LOG|").Append(Log.Count).Append("\n");
        File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
    }

    // hold: 글을 쳐 넣고 그대로 떠 있는다. 바깥에서 강제로 끝낸 뒤 다시 켜서 글이 남았는지 본다
    void Hold()
    {
        Doc a = TDoc("", "메모");
        TypeText(a.Sci, "강제 종료 전에 친 글 😀\n둘째 줄");
        string p = Path.Combine(Program.Data, "hold-file.txt");
        File.WriteAllText(p, "디스크 내용\r\n", new UTF8Encoding(false));
        Doc b = OpenPath(p, true);
        b.Sci.GotoPosition(b.Sci.TextLength); TypeText(b.Sci, "저장 안 한 추가분");
        File.WriteAllText(Path.Combine(Program.Data, "hold.ready"), "1");
        Pump(600000);
    }

    // 시험 자료가 있는 저장소 폴더: WEBPAD_REPO, 없으면 exe 위 두 단계
    static string RepoDir()
    {
        string e = Environment.GetEnvironmentVariable("WEBPAD_REPO");
        return !string.IsNullOrEmpty(e) ? e : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "..", ".."));
    }

    void Phase1()
    {
        // WEBPAD_ONLY=T_FuzzKeys 처럼 주면 그 검증 하나만 돈다 (고치면서 빨리 다시 돌릴 때)
        string only = Environment.GetEnvironmentVariable("WEBPAD_ONLY");
        if (!string.IsNullOrEmpty(only))
        {
            System.Reflection.MethodInfo mi = typeof(MainForm).GetMethod(only, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
            SeedDeep();
            if (mi == null) Chk("검증 " + only + " 를 찾지 못함", false);
            else { try { mi.Invoke(this, null); } catch (System.Reflection.TargetInvocationException ex) { throw ex.InnerException; } }
            return;
        }
        T_Basic(); T_Typing(); T_Files(); T_LineOps(); T_Block(); T_Find(); T_Results(); T_Marks(); T_Format(); T_Csv(); T_Compare(); T_Lang(); T_Menu(); T_Tabs(); T_Settings(); T_Perf(); T_Privacy();
        if (Environment.GetEnvironmentVariable("WEBPAD_SHOTS") != null) T_Shots();
        Phase1Deep();
        PrepareRestore();
    }

    // ---------- 화면 사진 (WEBPAD_SHOTS=폴더 일 때만): 사람이 눈으로 확인할 자료 ----------
    void Shot(string name)
    {
        string dir = Environment.GetEnvironmentVariable("WEBPAD_SHOTS");
        Directory.CreateDirectory(dir);
        TopMost = true; Activate(); Pump(350);
        Rectangle r = Bounds;
        using (Bitmap bmp = new Bitmap(r.Width, r.Height))
        {
            using (Graphics g = Graphics.FromImage(bmp)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
            bmp.Save(Path.Combine(dir, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
        }
        TopMost = false;
    }

    void T_Shots()
    {
        WindowState = FormWindowState.Normal; Bounds = new Rectangle(60, 40, 1180, 760);
        string repo = RepoDir();
        Doc a = OpenPath(Path.Combine(repo, "tests", "format", "report.abap"), true);
        Doc k = TDoc("한글 입력 시험: 가나다라마바사 아자차카타파하\r\nABC abc 123 — 한글과 영문 폭 맞춤\r\n|가|나|다|\r\n|ab|cd|ef|\r\n\t탭 뒤 글자\r\n😀 이모지와 漢字", "한글.txt");
        Shot("01-korean");
        if (a != null)
        {
            Activate(a);
            Run("fmtAbap");
            OpenFind(true); Find("write"); Run("findAll");
            Shot("02-abap-find-results");
            Run("closeResults"); CloseFind();
            a.Sci.RectangularSelectionAnchor = a.Sci.Lines[3].Position + 2; a.Sci.RectangularSelectionCaret = a.Sci.Lines[9].Position + 8;
            Shot("03-block-select");
            GotoLine(a, 4); Run("foldAll");
            Shot("04-folded");
            Run("unfoldAll");
        }
        Doc c = OpenPath(TFile("shot.csv", "이름,부서,입사일,메모\r\n홍길동,영업,2021-03-02,\"쉼표, 있음\"\r\n김철수,개발,2019-11-18,\r\n이영희,인사,2023-01-09,한글 메모\r\n"), true);
        Shot("05-csv-text");
        Run("toggleGrid"); c.Grid.SetCurrentCell(2, 1);
        Shot("06-csv-grid");
        Run("toggleGrid");
        Doc l = TDoc("REPORT z.\r\nDATA a TYPE i.\r\nWRITE a.\r\n* 끝", "왼쪽.abap"); SetLang(l, "abap");
        Doc r2 = TDoc("REPORT z.\r\nDATA a TYPE string.\r\nDATA b TYPE i.\r\nWRITE a.", "오른쪽.abap"); SetLang(r2, "abap");
        StartCompare(l, r2);
        Shot("07-compare");
        Run("closeCompare");
        string old = S.theme;
        S.theme = T.Dark ? "light" : "dark"; T = Theme.For(S.theme); ApplyTheme();
        if (a != null) { Activate(a); OpenFind(true); Find("data"); }
        Shot("08-other-theme");
        Run("toggleGrid");
        Activate(c); Run("toggleGrid"); Shot("09-other-theme-grid"); Run("toggleGrid");
        StartCompare(l, r2); Shot("10-other-theme-compare"); Run("closeCompare");
        CloseFind();
        S.theme = old; T = Theme.For(S.theme); ApplyTheme();
        Doc j = TDoc("{\"이름\":\"웹패드\",\"버전\":[2,0,0],\"옵션\":{\"a\":true,\"b\":null}}", "x.json");
        Run("jsonFormat");
        Shot("11-json");
        foreach (Doc x in new[] { a, k, c, l, r2, j }) if (x != null) CloseDoc(x, false);
    }

    // ---------- 기본 ----------
    void T_Basic()
    {
        Section("기본");
        Chk("처음에 빈 탭 하나", Docs.Count == 1 && Active != null && Active.Sci != null && Active.Text == "");
        Chk("편집기가 보이고 크기가 잡힘", Active.Sci.Visible && Active.Sci.Width > 200 && Active.Sci.Height > 200, Active.Sci.Size.ToString());
        Chk("편집기 글꼴이 고정폭", TextRenderer.MeasureText("iiii", EditorFont()).Width == TextRenderer.MeasureText("WWWW", EditorFont()).Width, EditorFontName());
        if (Program.BundledFont != null)
        {
            Chk("글꼴을 고르지 않으면 내장 글꼴", S.font != "" || EditorFontName() == Program.BundledFont, EditorFontName());
            for (int i = 0; i < 60 && Program.FontPending; i++) Pump(100);
            Scintilla fs0 = Active.Sci;
            Chk("편집기가 내장 글꼴로 그림 (영문 고정폭, 한글은 영문 두 칸)", !Program.FontPending && fs0.TextWidth(Style.Default, "iiii") == fs0.TextWidth(Style.Default, "WWWW") && fs0.TextWidth(Style.Default, "한글") == fs0.TextWidth(Style.Default, "WWWW"),
                fs0.TextWidth(Style.Default, "iiii") + "/" + fs0.TextWidth(Style.Default, "WWWW") + "/" + fs0.TextWidth(Style.Default, "한글") + (Program.FontLoaded ? " 올림" : " 설치됨"));
            Chk("표·목록에 쓰는 글꼴도 같은 글꼴", EditorFont().Name == Program.BundledFont, EditorFont().Name);
        }
        Note("글꼴 " + EditorFontName() + " · " + (Environment.Is64BitProcess ? "64비트" : "32비트"));
        Chk("버전 표시", stVer.Text.Contains(Program.Version), stVer.Text);
        string t = "가나다 ABC\r\n둘째 줄 😀 漢字\r\n\t탭";
        Doc d = TDoc(t);
        Eq("한글·이모지·한자를 넣고 그대로 읽기", d.Text, t);
        Eq("글자 수(UTF-16)", d.Sci.TextLength, t.Length);
        Eq("줄 수", d.Sci.Lines.Count, 3);
        d.Sci.GotoPosition(t.IndexOf("😀") + 2);
        Application.DoEvents(); UpdateStatus();
        Chk("상태 표시줄 줄·칸", stPos.Text.Contains("줄 2") , stPos.Text);
        CloseDoc(d, false);
    }

    // ---------- 타이핑 ----------
    void T_Typing()
    {
        Section("입력");
        Doc d = TDoc("");
        Scintilla s = d.Sci;
        TypeText(s, "한글 입력 abc");
        Eq("글자 입력(WM_CHAR)", d.Text, "한글 입력 abc");
        Chk("입력하면 수정됨 표시", d.Dirty);
        s.Text = "    들여쓴 줄"; s.EmptyUndoBuffer(); s.GotoPosition(s.TextLength);
        TypeText(s, "\n");
        TypeText(s, "x");
        Eq("Enter 자동 들여쓰기", d.Text, "    들여쓴 줄\r\n    x");
        s.Undo(); s.Undo();
        Chk("실행 취소", d.Text.StartsWith("    들여쓴 줄") && !d.Text.EndsWith("x"), d.Text);
        s.Redo(); s.Redo();
        Eq("다시 실행", d.Text, "    들여쓴 줄\r\n    x");
        // Enter 로 줄을 늘리면 화면이 커서를 따라간다
        s.Text = ""; 
        for (int i = 0; i < 120; i++) TypeText(s, "줄" + i + "\n");
        Pump(50);
        int vis = s.Lines[s.CurrentLine].DisplayIndex;
        Chk("Enter 로 줄을 늘리면 화면이 커서를 따라감", vis >= s.FirstVisibleLine && vis < s.FirstVisibleLine + s.LinesOnScreen, "커서 줄 " + vis + " 첫 줄 " + s.FirstVisibleLine + " 화면 " + s.LinesOnScreen);
        // 괄호 짝
        s.Text = "a (b [c] d) e"; s.GotoPosition(2);
        Run("matchBrace");
        Eq("짝 괄호로 이동", s.CurrentPosition, 10);
        // 탭 키
        s.Text = "a\r\nb\r\nc"; s.SetSel(0, s.TextLength);
        Key(s, Keys.Tab);
        Chk("여러 줄 선택 후 Tab 들여쓰기", d.Text.Split('\n').All(x => x.StartsWith("\t") || x.StartsWith("    ")), d.Text);
        Key(s, Keys.Shift | Keys.Tab);
        Eq("Shift+Tab 내어쓰기", d.Text, "a\r\nb\r\nc");
        // 단축키가 창을 거쳐 명령으로 간다
        s.Text = "한 줄"; s.GotoPosition(0);
        Key(s, Keys.Control | Keys.D);
        Eq("Ctrl+D 줄 복제 (단축키 경로)", d.Text, "한 줄\r\n한 줄");
        // 자동 완성
        SetLang(d, "abap");
        s.Text = "DATA lv_customer_name TYPE string.\r\nlv_cu"; s.GotoPosition(s.TextLength);
        Run("autocomplete");
        Application.DoEvents();
        Chk("자동 완성 (문서 안 단어)", s.AutoCActive || d.Text.EndsWith("lv_customer_name"), d.Text);
        if (s.AutoCActive) s.AutoCCancel();
        CloseDoc(d, false);
    }

    // ---------- 파일·인코딩 ----------
    void T_Files()
    {
        Section("파일 열기·저장");
        string body = "첫 줄 가나다\r\nsecond line\r\n끝";
        Encoding e949 = Encoding.GetEncoding(949);
        string[,] cases = {
            { "u8.txt", "utf-8" }, { "u8bom.txt", "utf-8-bom" }, { "cp949.txt", "euc-kr" }, { "u16.txt", "utf-16le" } };
        byte[][] raw = {
            new UTF8Encoding(false).GetBytes(body),
            new byte[] { 0xEF, 0xBB, 0xBF }.Concat(new UTF8Encoding(false).GetBytes(body)).ToArray(),
            e949.GetBytes(body),
            new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes(body)).ToArray() };
        for (int i = 0; i < 4; i++)
        {
            string p = TFile(cases[i, 0], raw[i]);
            Doc d = OpenPath(p, true);
            Chk(cases[i, 1] + " 파일 열기", d != null && d.Text == body && d.Enc == cases[i, 1], d == null ? "못 엶" : d.Enc + " / " + d.Text);
            if (d == null) continue;
            Chk(cases[i, 1] + " 열자마자는 수정 안 됨", !d.Dirty);
            d.Sci.GotoPosition(d.Sci.TextLength); TypeText(d.Sci, "!추가");
            Chk(cases[i, 1] + " 저장", Save(d) && !d.Dirty);
            string enc;
            byte[] nb = File.ReadAllBytes(p);
            string back = FileIO.Decode(nb, out enc);
            Chk(cases[i, 1] + " 저장한 파일이 같은 인코딩·내용", back == body + "!추가" && enc == cases[i, 1], enc + " / " + back);
            if (i == 1) Chk("utf-8-bom BOM 유지", nb.Length > 3 && nb[0] == 0xEF && nb[1] == 0xBB && nb[2] == 0xBF);
            if (i == 3) Chk("utf-16le BOM 유지", nb.Length > 2 && nb[0] == 0xFF && nb[1] == 0xFE);
            CloseDoc(d, false);
        }
        // 줄바꿈
        string lfp = TFile("lf.txt", "a\nb\nc\n");
        Doc dl = OpenPath(lfp, true);
        Chk("LF 파일 인식", dl.Eol == "\n" && stEol.Text == "LF", dl.Eol.Length + " " + stEol.Text);
        dl.Sci.GotoPosition(1); TypeText(dl.Sci, "\nX");
        Save(dl);
        Eq("LF 파일은 LF 로 저장", File.ReadAllText(lfp), "a\nX\nb\nc\n");
        ToggleEol();
        Chk("줄바꿈을 CRLF 로 바꾸면 수정됨", dl.Eol == "\r\n" && dl.Dirty && dl.Text == "a\r\nX\r\nb\r\nc\r\n", dl.Text);
        Save(dl);
        Eq("CRLF 로 저장", File.ReadAllText(lfp), "a\r\nX\r\nb\r\nc\r\n");
        CloseDoc(dl, false);
        // 섞인 줄바꿈은 한 가지로 맞춘다
        Doc dm = OpenPath(TFile("mixed.txt", "a\r\nb\nc\r\nd"), true);
        Eq("섞인 줄바꿈은 많은 쪽으로 맞춤", dm.Text, "a\r\nb\r\nc\r\nd");
        CloseDoc(dm, false);
        // 인코딩 바꿔 저장
        string ep = TFile("enc.txt", "한글 abc");
        Doc de = OpenPath(ep, true);
        SetEncoding("euc-kr");
        Chk("인코딩을 바꾸면 수정됨", de.Dirty && de.Enc == "euc-kr");
        Save(de);
        Chk("EUC-KR 로 저장됨", File.ReadAllBytes(ep).SequenceEqual(e949.GetBytes("한글 abc")));
        int bad; FileIO.Encode("한글 😀 x", "euc-kr", out bad);
        Chk("EUC-KR 로 못 쓰는 글자 수 세기", bad >= 1, bad.ToString());
        CloseDoc(de, false);
        // 같은 파일을 두 번 열면 같은 탭
        Doc a1 = OpenPath(lfp, true), a2 = OpenPath(lfp.ToUpperInvariant(), true);
        Chk("같은 파일은 같은 탭으로", a1 == a2);
        // 다른 이름으로 저장
        string np = Path.Combine(stDir, "saved.abap");
        Chk("다른 이름으로 저장", SaveTo(a1, np) && a1.Path == np && File.Exists(np));
        Eq("저장한 이름에 맞춰 문법이 바뀜", a1.Lang, "abap");
        // 저장 옵션
        S.trimSave = true; S.finalNl = true;
        a1.Sci.Text = "x  \r\ny\t\r\nz"; Save(a1);
        Eq("저장할 때 줄 끝 공백 제거 + 마지막 줄바꿈", File.ReadAllText(np), "x\r\ny\r\nz\r\n");
        S.trimSave = false; S.finalNl = false;
        // 바깥에서 바뀐 파일
        File.WriteAllText(np, "바깥에서 바꿈\r\n둘째");
        File.SetLastWriteTimeUtc(np, DateTime.UtcNow.AddSeconds(5));
        CheckExternalChanges();
        Eq("바깥에서 바뀐 파일을 다시 불러옴", a1.Text, "바깥에서 바꿈\r\n둘째");
        Chk("다시 불러온 뒤 수정 안 됨", !a1.Dirty);
        File.Delete(np);
        CheckExternalChanges();
        Chk("파일이 지워져도 내용은 탭에 남고 수정됨으로 표시", a1.Missing && a1.Dirty && a1.Text == "바깥에서 바꿈\r\n둘째");
        CloseDoc(a1, false);
        // 글이 아닌 파일
        string bin = TFile("bin.dat", new byte[] { 0, 1, 2, 0, 0, 5, 0, 0, 9, 0 });
        int before = Docs.Count;
        OpenPath(bin, true);
        Eq("글이 아닌 파일은 (자동 검증에서는) 열지 않음", Docs.Count, before);
        // 빈 파일, 없는 파일
        Doc em = OpenPath(TFile("empty.txt", ""), true);
        Chk("빈 파일 열기", em != null && em.Text == "" && !em.Dirty);
        CloseDoc(em, false);
        before = Docs.Count;
        OpenPath(Path.Combine(stDir, "없는파일.txt"), true);
        Eq("없는 파일은 탭을 만들지 않음", Docs.Count, before);
        Log.Clear();
    }

    // ---------- 줄 편집 ----------
    void T_LineOps()
    {
        Section("줄 편집");
        Doc d = TDoc("b\r\na\r\nc");
        Scintilla s = d.Sci;
        Action<string, int, int> set = delegate(string t, int a, int b) { s.Text = t; s.SetSel(a, b); };
        set("b\r\na\r\nc", 0, 0); Run("dupLine"); Eq("줄 복제", d.Text, "b\r\nb\r\na\r\nc");
        Run("delLine"); Eq("줄 삭제", d.Text, "b\r\na\r\nc");
        set("b\r\na\r\nc", 0, 0); Run("moveDown"); Eq("줄 아래로 이동", d.Text, "a\r\nb\r\nc");
        Run("moveUp"); Eq("줄 위로 이동", d.Text, "b\r\na\r\nc");
        set("b\r\na\r\nc", 4, 4); Run("lineAbove"); Eq("위에 줄 추가", d.Text, "b\r\n\r\na\r\nc");
        set("b\r\na\r\nc", 4, 4); Run("lineBelow"); Eq("아래에 줄 추가", d.Text, "b\r\na\r\n\r\nc");
        set("b\r\na\r\nc\r\na", 0, 0); Run("sortAsc"); Eq("줄 정렬 오름차순 (선택 없으면 전체)", d.Text, "a\r\na\r\nb\r\nc");
        Run("sortDesc"); Eq("줄 정렬 내림차순", d.Text, "c\r\nb\r\na\r\na");
        Run("dedupe"); Eq("중복 줄 제거", d.Text, "c\r\nb\r\na");
        set("a\r\n\r\n  \r\nb", 0, 0); Run("removeBlank"); Eq("빈 줄 제거", d.Text, "a\r\nb");
        set("  a  \r\n\tb\t", 0, 0); Run("trimTrailing"); Eq("끝 공백 삭제", d.Text, "  a\r\n\tb");
        set("  a  \r\n\tb\t", 0, 0); Run("trimLeading"); Eq("시작 공백 삭제", d.Text, "a  \r\nb\t");
        set("  a  \r\n\tb\t", 0, 0); Run("trimBoth"); Eq("시작과 끝 공백 삭제", d.Text, "a\r\nb");
        set("\ta\tb", 0, 0); Run("tabsToSpaces"); Eq("탭 → 공백", d.Text, new string(' ', S.tab) + "a" + new string(' ', S.tab) + "b");
        set("abc 가나 def", 0, 3); Run("upper"); Eq("대문자로 (선택만)", d.Text, "ABC 가나 def");
        s.SetSel(0, 3); Run("lower"); Eq("소문자로", d.Text, "abc 가나 def");
        set("3\r\n1\r\n2\r\n9", 0, 7); Run("sortAsc"); Eq("선택한 줄만 정렬", d.Text, "1\r\n2\r\n3\r\n9");
        // 한 번에 되돌려지는지
        s.Undo(); Eq("줄 정렬은 한 번에 실행 취소", d.Text, "3\r\n1\r\n2\r\n9");
        // 주석
        SetLang(d, "abap");
        set("  DATA a.\r\nWRITE a.", 0, 12); Run("toggleComment");
        Eq("ABAP 주석 켜기 (* 는 줄 맨 앞)", d.Text, "*  DATA a.\r\n*WRITE a.");
        s.SetSel(0, s.TextLength); Run("toggleComment"); Eq("ABAP 주석 끄기", d.Text, "  DATA a.\r\nWRITE a.");
        SetLang(d, "javascript");
        set("  let a;\r\n    let b;", 0, s.TextLength); s.SetSel(0, s.TextLength); Run("toggleComment");
        Eq("JS 주석 켜기 (들여쓰기 뒤)", d.Text, "  // let a;\r\n  //   let b;");
        s.SetSel(0, s.TextLength); Run("toggleComment"); Eq("JS 주석 끄기", d.Text, "  let a;\r\n    let b;");
        SetLang(d, "html");
        set("<p>x</p>", 0, 8); Run("toggleComment"); Eq("HTML 주석 켜기", d.Text, "<!-- <p>x</p> -->");
        s.SetSel(0, s.TextLength); Run("toggleComment"); Eq("HTML 주석 끄기", d.Text, "<p>x</p>");
        // 줄로 이동
        s.Text = "1\r\n2\r\n3\r\n4"; GotoLine(d, 2, 0);
        Eq("줄로 이동", s.CurrentLine, 2);
        CloseDoc(d, false);
    }

    // ---------- 블록(열) 편집 ----------
    void T_Block()
    {
        Section("블록(열) 편집");
        Doc d = TDoc("abcdef\r\nab\r\nabcdefgh\r\nabcd");
        Scintilla s = d.Sci;
        Action rect = delegate
        {
            s.Text = "abcdef\r\nab\r\nabcdefgh\r\nabcd";
            s.RectangularSelectionAnchor = s.Lines[0].Position + 1; s.RectangularSelectionCaret = s.Lines[3].Position + 1;
            Application.DoEvents();
        };
        rect();
        Eq("Alt+드래그 블록: 줄마다 커서", s.Selections.Count, 4);
        TypeText(s, "X");
        Eq("블록에 글자 입력 → 모든 줄에", d.Text, "aXbcdef\r\naXb\r\naXbcdefgh\r\naXbcd");
        TypeText(s, "한");
        Eq("블록에 한글 입력", d.Text, "aX한bcdef\r\naX한b\r\naX한bcdefgh\r\naX한bcd");
        Key(s, Keys.Back);
        Eq("블록에서 Backspace", d.Text, "aXbcdef\r\naXb\r\naXbcdefgh\r\naXbcd");
        s.Undo();
        rect();
        Key(s, Keys.End);
        Chk("블록에서 End → 줄마다 자기 줄 끝", s.Selections.Count == 4 && Enumerable.Range(0, 4).All(i => s.Selections.Cast<Selection>().Any(x => x.Caret == LineEndNoEol(s, i) && x.Anchor == x.Caret)),
            string.Join(",", s.Selections.Cast<Selection>().Select(x => x.Caret.ToString()).ToArray()));
        TypeText(s, ";");
        Eq("줄 끝마다 글자 붙이기", d.Text, "abcdef;\r\nab;\r\nabcdefgh;\r\nabcd;");
        rect();
        Key(s, Keys.Shift | Keys.End);
        Chk("블록에서 Shift+End → 줄마다 끝까지 선택", s.Selections.Count == 4 && Enumerable.Range(0, 4).All(i => s.Selections.Cast<Selection>().Any(x => x.End == LineEndNoEol(s, i) && x.Start == s.Lines[i].Position + 1)));
        Key(s, Keys.Delete);
        Eq("선택한 블록 지우기", d.Text, "a\r\na\r\na\r\na");
        rect();
        s.RectangularSelectionAnchor = s.Lines[0].Position + 3; s.RectangularSelectionCaret = s.Lines[3].Position + 3;
        Key(s, Keys.Home);
        Chk("블록에서 Home → 줄마다 줄 시작", Enumerable.Range(0, 4).All(i => s.Selections.Cast<Selection>().Any(x => x.Caret == s.Lines[i].Position)));
        // 줄이 짧은 곳(가상 칸)에 입력
        s.Text = "abcdef\r\nab\r\nabcdef";
        s.RectangularSelectionAnchor = s.Lines[0].Position + 4; s.RectangularSelectionCaret = s.Lines[2].Position + 4;
        s.RectangularSelectionAnchorVirtualSpace = 0; s.RectangularSelectionCaretVirtualSpace = 0;
        Application.DoEvents();
        TypeText(s, "|");
        Eq("짧은 줄은 공백으로 채워서 같은 칸에 입력", d.Text, "abcd|ef\r\nab  |\r\nabcd|ef");
        // 열 편집: 숫자
        s.Text = "x\r\nx\r\nx";
        s.RectangularSelectionAnchor = 0; s.RectangularSelectionCaret = s.Lines[2].Position;
        Application.DoEvents();
        Dialogs.ApplyColumn(d, true, "", 8, 1, true);
        Eq("열 편집: 숫자 + 0 채우기", d.Text, "08x\r\n09x\r\n10x");
        s.Undo();
        Eq("열 편집은 한 번에 실행 취소", d.Text, "x\r\nx\r\nx");
        s.SetSel(0, s.TextLength);
        Dialogs.ApplyColumn(d, false, "- ", 0, 0, false);
        Eq("열 편집: 여러 줄 선택에 글자 넣기", d.Text, "- x\r\n- x\r\n- x");
        // 블록 복사·붙여넣기
        IDataObject clip = null; try { clip = Clipboard.GetDataObject(); if (clip != null) { DataObject keep = new DataObject(); foreach (string f in clip.GetFormats(false)) { try { object o = clip.GetData(f, false); if (o is string || o is System.Collections.Specialized.StringCollection) keep.SetData(f, o); } catch (Exception) { } } clip = keep; } } catch (Exception) { }
        s.Text = "12\r\n34\r\n\r\nab\r\ncd";
        s.RectangularSelectionAnchor = 0; s.RectangularSelectionCaret = s.Lines[1].Position + 2;
        Application.DoEvents();
        s.Copy();
        s.RectangularSelectionAnchor = s.Lines[3].Position; s.RectangularSelectionCaret = s.Lines[4].Position;
        Application.DoEvents();
        s.Paste();
        Eq("블록 복사 → 블록 붙여넣기", d.Text, "12\r\n34\r\n\r\n12ab\r\n34cd");
        try { if (clip != null && clip.GetFormats().Length > 0) Clipboard.SetDataObject(clip, true); else Clipboard.Clear(); } catch (Exception) { }   // 쓰던 클립보드(글)를 돌려놓는다
        CloseDoc(d, false);
    }

    // ---------- 찾기·바꾸기 ----------
    void T_Find()
    {
        Section("찾기·바꾸기");
        string t = "Foo foo FOO\r\nfood 가나다 foo\r\n탭\t끝 a.b a+b\r\nfoo";
        Doc d = TDoc(t);
        Scintilla s = d.Sci;
        OpenFind(true);
        Find("foo"); Eq("찾기: 대소문자 무시", matches.Count, 6);
        Find("foo", cs: true); Eq("찾기: 대소문자 구분", matches.Count, 4);
        Find("foo", word: true); Eq("찾기: 단어 단위", matches.Count, 5);
        Find("a.b"); Eq("찾기: 일반 모드에서 . 은 글자 그대로", matches.Count, 1);
        Find("a.b", mode: "regex"); Eq("찾기: 정규식", matches.Count, 2);
        Find("가나다"); Eq("찾기: 한글", matches.Count, 1);
        Chk("찾은 위치가 CRLF 문서에서도 정확", matches.Count == 1 && s.GetTextRange(matches[0][0], matches[0][1]) == "가나다");
        Find(@"\t끝", mode: "ext"); Eq("찾기: 확장 모드 \\t", matches.Count, 1);
        Find(@"foo\nfood", mode: "ext"); Eq("찾기: 확장 모드 \\n 이 줄바꿈(CRLF)과 일치", matches.Count, 1);
        Find(@"foo\nfood", cs: true, mode: "ext"); Eq("찾기: 확장 모드 + 대소문자 구분", matches.Count, 0);
        Find(@"FOO\nfood", mode: "ext"); Eq("찾기: 확장 모드 줄을 넘는 일치", matches.Count, 1);
        Chk("줄을 넘는 일치의 범위", matches.Count == 1 && s.GetTextRange(matches[0][0], matches[0][1]) == "FOO\r\nfood");
        Find(@"^foo", mode: "regex"); Eq("찾기: 정규식 ^ 는 줄마다", matches.Count, 3);
        Find(@"foo$", mode: "regex"); Eq("찾기: 정규식 $ 는 줄마다 (CRLF)", matches.Count, 3);
        Find(@"(", mode: "regex"); Chk("잘못된 정규식은 오류 표시만", matches.Count == 0 && findCount.Text.Contains("잘못"), findCount.Text);
        Find("없는글자"); Chk("결과 없음 표시", findCount.Text == "결과 없음", findCount.Text);
        // 다음·이전
        Find("foo", cs: true);
        s.GotoPosition(0);
        FindStep(1); Eq("다음 찾기 1", s.SelectionStart, 4);
        FindStep(1); Eq("다음 찾기 2", s.SelectionStart, t.IndexOf("food"));
        FindStep(-1); Eq("이전 찾기", s.SelectionStart, 4);
        FindStep(-1); Eq("이전 찾기: 처음에서 끝으로 돌아감", s.SelectionStart, t.LastIndexOf("foo"));
        FindStep(1); Eq("다음 찾기: 끝에서 처음으로 돌아감", s.SelectionStart, 4);
        Chk("몇 번째인지 표시", findCount.Text.StartsWith("1/4"), findCount.Text);
        // 바꾸기
        replaceInput.Text = "BAR";
        Run("replaceOne");
        Eq("하나 바꾸기", d.Text, "Foo BAR FOO\r\nfood 가나다 foo\r\n탭\t끝 a.b a+b\r\nfoo");
        Eq("바꾼 뒤 다음 일치로 이동", s.SelectionStart, d.Text.IndexOf("food"));
        Run("replaceAll");
        Eq("모두 바꾸기", d.Text, "Foo BAR FOO\r\nBARd 가나다 BAR\r\n탭\t끝 a.b a+b\r\nBAR");
        s.Undo();
        Eq("모두 바꾸기는 한 번에 실행 취소", d.Text, "Foo BAR FOO\r\nfood 가나다 foo\r\n탭\t끝 a.b a+b\r\nfoo");
        Find(@"(\w)\.(\w)", mode: "regex"); replaceInput.Text = @"$2.$1\n";
        Run("replaceAll");
        Chk("정규식 바꾸기: $1 $2 그룹과 \\n", d.Text.Contains("끝 b.a\r\n a+b"), d.Text);
        s.Undo();
        Find(@"\t", mode: "ext"); replaceInput.Text = @"\x41\u00A0";
        Run("replaceAll");
        Chk("확장 모드 바꾸기: \\x41 \\u00A0", d.Text.Contains("탭A\u00A0끝"), d.Text);
        s.Undo();
        string b4 = d.Text;
        Find("$", mode: "regex"); replaceInput.Text = ";";
        Run("replaceAll");
        Eq("정규식 $ 로 줄마다 끝에 붙이기 (길이 0 일치)", d.Text, b4.Replace("\r\n", ";\r\n") + ";");
        s.Undo();
        Find("^", mode: "regex"); replaceInput.Text = "> ";
        Run("replaceAll");
        Eq("정규식 ^ 로 줄마다 앞에 붙이기", d.Text, "> " + b4.Replace("\r\n", "\r\n> "));
        s.Undo();
        Eq("되돌리면 원래 글", d.Text, b4);
        // 찾기 창을 열 때 선택한 글이 들어감
        CloseFind();
        s.SetSel(0, 3);
        OpenFind(false);
        Eq("찾기를 열면 선택한 글이 들어감", findInput.Text, "Foo");
        Chk("찾기만 열면 바꾸기 줄은 숨김", !replaceRow.Visible);
        // 글이 바뀌면 일치 표시가 따라감
        Find("foo");
        int n0 = matches.Count;
        s.GotoPosition(s.TextLength); TypeText(s, " foo");
        WaitFor(delegate { return matches.Count == n0 + 1; }, 1500);
        Eq("글을 고치면 일치 개수가 따라감", matches.Count, n0 + 1);
        Key(s, Keys.Escape);
        Chk("Esc 로 찾기 닫기", !findBar.Visible);
        // LF 문서
        Doc l = TDoc("");
        l.Eol = "\n"; l.Sci.EolMode = Eol.Lf; l.Sci.Text = "a1\nb2\na3";
        OpenFind(true);
        Find(@"^a(\d)$", mode: "regex"); replaceInput.Text = "<$1>";
        Run("replaceAll");
        Eq("LF 문서에서 정규식 모두 바꾸기", l.Text, "<1>\nb2\n<3>");
        CloseFind();
        CloseDoc(l, false);
        CloseDoc(d, false);
    }

    // ---------- 결과 목록 · 폴더에서 찾기 ----------
    void T_Results()
    {
        Section("모두 찾기 · 폴더에서 찾기 · 탐색기");
        Doc d = TDoc("alpha\r\nbeta alpha\r\ngamma\r\nALPHA alpha");
        OpenFind(false);
        Find("alpha");
        Run("findAll");
        Eq("모두 찾기 결과 수", hits.Count, 4);
        Chk("결과 목록이 보임", resultsPanel.Visible && resultsList.VirtualListSize == 4);
        Run("nextResult"); Run("nextResult");
        Chk("F4 다음 결과로 이동", d.Sci.CurrentLine == 1 && d.Sci.SelectedText == "alpha", d.Sci.CurrentLine + " " + d.Sci.SelectedText);
        Run("prevResult");
        Eq("Shift+F4 이전 결과", d.Sci.CurrentLine, 0);
        Run("bookmarkResults");
        Eq("일치 줄 북마크", Bookmarks(d).Count, 3);
        CloseFind();
        // 폴더
        string root = Path.Combine(stDir, "tree");
        Directory.CreateDirectory(Path.Combine(root, "sub", "deep"));
        Directory.CreateDirectory(Path.Combine(root, "node_modules"));
        File.WriteAllText(Path.Combine(root, "a.txt"), "needle 하나\r\n없음\r\nneedle 둘 needle");
        File.WriteAllText(Path.Combine(root, "sub", "b.abap"), "* needle in abap\r\nWRITE 'x'.");
        File.WriteAllBytes(Path.Combine(root, "sub", "deep", "c.txt"), Encoding.GetEncoding(949).GetBytes("한글 needle 완성형"));
        File.WriteAllText(Path.Combine(root, "node_modules", "skip.txt"), "needle");
        File.WriteAllBytes(Path.Combine(root, "pic.png"), new byte[] { 1, 2, 3 });
        File.WriteAllBytes(Path.Combine(root, "data.bin"), Encoding.ASCII.GetBytes("needle\0\0\0\0needle"));
        SetRoot(root);
        Application.DoEvents();
        Chk("탐색기에 폴더가 열림", tree.Nodes.Count == 1 && tree.Nodes[0].Nodes.Count >= 2, tree.Nodes.Count.ToString());
        List<string> names = TreeFileNames().Select(Path.GetFileName).ToList();
        Chk("탐색기: 텍스트만 켜면 그림 파일 숨김", names.Contains("a.txt") && !names.Contains("pic.png"), string.Join(",", names.ToArray()));
        treeTextOnly.Checked = false; Application.DoEvents();
        Chk("탐색기: 텍스트만 끄면 그림 파일 보임", TreeFileNames().Any(x => x.EndsWith("pic.png")));
        treeTextOnly.Checked = true;
        treeExt.Text = "abap"; WaitFor(delegate { return S.treeExt == "abap"; }, 1500); Pump(50);
        foreach (TreeNode n in tree.Nodes[0].Nodes) if (n.Name == "dir") n.Expand();
        names = TreeFileNames().Select(Path.GetFileName).ToList();
        Chk("탐색기: 확장자 필터", names.Count == 1 && names[0] == "b.abap", string.Join(",", names.ToArray()));
        treeExt.Text = ""; WaitFor(delegate { return S.treeExt == ""; }, 1500); Pump(50);
        treeSearch.Text = "C.TX";
        Chk("탐색기: 파일 이름 검색 (하위 폴더까지)", WaitFor(delegate { return tree.Nodes.Count == 1 && tree.Nodes[0].Name == "file" && ((string)tree.Nodes[0].Tag).EndsWith("c.txt"); }, 3000));
        treeSearch.Text = ""; Pump(450);
        // 폴더에서 찾기
        fopt.Case = false; fopt.Word = false; fopt.Re = false; fopt.Ext = false;
        bool done = false;
        RunFindInFiles("needle", "", delegate { done = true; });
        Chk("폴더에서 찾기 끝남", WaitFor(delegate { return done; }, 10000));
        Eq("폴더에서 찾기: 결과 수 (node_modules·바이너리 제외, CP949 포함)", hits.Count, 5);
        Chk("폴더에서 찾기: CP949 파일의 한글 줄", hits.Any(h => h.Text == "한글 needle 완성형"));
        done = false; RunFindInFiles("needle", "*.abap", delegate { done = true; });
        WaitFor(delegate { return done; }, 10000);
        Eq("폴더에서 찾기: 파일 형식 필터", hits.Count, 1);
        int docs = Docs.Count;
        Run("nextResult");
        Chk("결과를 누르면 그 파일이 열리고 그 자리로", Docs.Count == docs + 1 && Active.Title == "b.abap" && Active.Sci.SelectedText == "needle", Active.Title + " / " + Active.Sci.SelectedText);
        Doc opened = Active;
        Run("closeResults");
        Chk("결과 목록 닫기", !resultsPanel.Visible);
        CloseDoc(opened, false);
        CloseDoc(d, false);
    }

    // ---------- 북마크·접기·구조 ----------
    void T_Marks()
    {
        Section("북마크 · 접기 · 구조 목록");
        string src = "REPORT z.\r\nFORM a.\r\n  IF x = 1.\r\n    WRITE 'a'.\r\n  ENDIF.\r\nENDFORM.\r\nFORM b.\r\n  WRITE 'b'.\r\nENDFORM.\r\n";
        Doc d = TDoc(src, "z.abap");
        SetLang(d, "abap");
        Scintilla s = d.Sci;
        GotoLine(d, 1); Run("toggleBookmark"); GotoLine(d, 6); Run("toggleBookmark");
        Eq("북마크 두 개", Bookmarks(d).Count, 2);
        GotoLine(d, 0); Run("nextBookmark"); Eq("다음 북마크", s.CurrentLine, 1);
        Run("nextBookmark"); Eq("다음 북마크 2", s.CurrentLine, 6);
        Run("nextBookmark"); Eq("다음 북마크: 처음으로 돌아감", s.CurrentLine, 1);
        Run("prevBookmark"); Eq("이전 북마크: 끝으로 돌아감", s.CurrentLine, 6);
        s.GotoPosition(0); TypeText(s, "\n");
        Chk("줄이 늘면 북마크가 따라 내려감", Bookmarks(d).SequenceEqual(new[] { 2, 7 }), string.Join(",", Bookmarks(d).Select(x => x.ToString()).ToArray()));
        s.Undo();
        Run("clearBookmarks"); Eq("북마크 모두 지우기", Bookmarks(d).Count, 0);
        // 접기
        IdleTick(); ComputeFolds(d);
        Chk("들여쓰기로 접는 자리 계산", (s.Lines[1].FoldLevelFlags & FoldLevelFlags.Header) != 0 && (s.Lines[2].FoldLevelFlags & FoldLevelFlags.Header) != 0);
        GotoLine(d, 2); Run("foldToggle");
        Chk("블록 접기", !s.Lines[3].Visible && s.Lines[4].Visible, s.Lines[3].Visible + " " + s.Lines[4].Visible);
        Run("foldToggle"); Chk("블록 펴기", s.Lines[3].Visible);
        Run("foldAll"); Chk("모두 접기", !s.Lines[2].Visible && !s.Lines[7].Visible);
        Run("unfoldAll"); Chk("모두 펴기", s.Lines.All(l => l.Visible));
        // 구조
        List<OutlineItem> items = OutlineTools.Outline(OutlineLang(d), LfText(d));
        Chk("ABAP 구조 목록: FORM 두 개", items != null && items.Count(x => x.Name.ToLower().StartsWith("a") || x.Name.ToLower().StartsWith("b")) >= 2, items == null ? "null" : string.Join("|", items.Select(x => x.Kind + " " + x.Name).ToArray()));
        // 블록 짝
        GotoLine(d, 2); Run("matchBrace"); Eq("ABAP IF → ENDIF 로 이동", s.CurrentLine, 4);
        Run("matchBrace"); Eq("ENDIF → IF 로 이동", s.CurrentLine, 2);
        GotoLine(d, 1); Run("matchBrace"); Eq("FORM → ENDFORM", s.CurrentLine, 5);
        // 같은 단어 강조
        s.SetSel(s.Lines[1].Position, s.Lines[1].Position + 4);
        smartStale = true; IdleTick(); Application.DoEvents();
        int marked = 0;
        for (int p = 0; p < s.TextLength; p++) if ((s.IndicatorAllOnFor(p) & (1u << IND_SMART)) != 0) marked++;
        Eq("선택한 단어와 같은 단어 강조 (단어 단위, 선택한 곳 제외)", marked, 4);
        CloseDoc(d, false);
    }

    // ---------- 포맷터·JSON·변환 ----------
    void T_Format()
    {
        Section("정리(포맷) · JSON · 변환");
        Doc d = TDoc("", "f.abap");
        Scintilla s = d.Sci;
        SetLang(d, "abap");
        string abap = "report z.\r\nif a = 1.\r\nwrite 'x'.\r\nendif.";
        s.Text = abap; s.GotoPosition(0);
        Run("autoFormat");
        Eq("ABAP Pretty Printer (CRLF 유지)", d.Text, Fmt.AbapFormat(abap.Replace("\r\n", "\n")).Replace("\n", "\r\n"));
        Chk("ABAP: 키워드 대문자 + 들여쓰기", d.Text.Contains("IF a = 1.") && d.Text.Contains("\r\n  WRITE 'x'."), d.Text);
        string once = d.Text;
        Run("autoFormat");
        Eq("이미 정리된 글은 그대로", d.Text, once);
        s.Undo(); Eq("포맷은 한 번에 실행 취소", d.Text, abap);
        // 선택한 줄만
        s.SetSel(s.Lines[2].Position, s.Lines[2].Position + 3);
        Run("fmtAbap");
        Eq("ABAP: 선택한 줄만 정리", d.Text, "report z.\r\nif a = 1.\r\n  WRITE 'x'.\r\nendif.");
        // SQL
        SetLang(d, "sql");
        string sql = "select a, b from t where a = 1 and b = 2 order by a";
        s.Text = sql; s.GotoPosition(0);
        Run("autoFormat");
        Eq("SQL 정리", d.Text, Fmt.SqlFormat(sql).Replace("\n", "\r\n"));
        Chk("SQL: 여러 줄로 나뉨", d.Sci.Lines.Count >= 4, d.Text);
        // XML
        SetLang(d, "html");
        s.Text = "<a><b x=\"1\">t</b><c/></a>"; s.GotoPosition(0);
        Run("autoFormat");
        Eq("XML 정리", d.Text, Fmt.XmlFormat("<a><b x=\"1\">t</b><c/></a>", FmtIndent()).Replace("\n", "\r\n"));
        Run("xmlMinify");
        Eq("XML 한 줄로 압축", d.Text, "<a><b x=\"1\">t</b><c/></a>");
        s.Text = "<a>\r\n  <b>\r\n</a>"; s.GotoPosition(0);
        Run("xmlValidate");
        Chk("XML 검사: 오류 위치로 커서 이동 + 알림", toastLabel.Visible && toastLabel.Text.Contains("정리하지 못했어요") && s.CurrentPosition > 0, toastLabel.Text + " @" + s.CurrentPosition);
        // JSON
        SetLang(d, "text");
        s.Text = "{\"b\":1,\"a\":[1,2,{\"z\":null}],\"한\":\"글\"}"; s.GotoPosition(0);
        Run("jsonFormat");
        string ind = FmtIndent();
        Eq("JSON 정리", d.Text, ("{\n" + ind + "\"b\": 1,\n" + ind + "\"a\": [\n" + ind + ind + "1,\n" + ind + ind + "2,\n" + ind + ind + "{\n" + ind + ind + ind + "\"z\": null\n" + ind + ind + "}\n" + ind + "],\n" + ind + "\"한\": \"글\"\n}").Replace("\n", "\r\n"));
        Eq("JSON 을 정리하면 문법이 JSON 으로", d.Lang, "json");
        Run("jsonSort");
        Chk("JSON 키 정렬", d.Text.IndexOf("\"a\"") < d.Text.IndexOf("\"b\""), d.Text);
        Chk("JSON 키 정렬: 한글이 영문보다 앞 (원래 동작과 같음)", d.Text.IndexOf("\"한\"") < d.Text.IndexOf("\"a\""), d.Text);
        Run("jsonMinify");
        Eq("JSON 압축", d.Text, "{\"한\":\"글\",\"a\":[1,2,{\"z\":null}],\"b\":1}");
        s.Text = "{\r\n  \"a\": 1,\r\n  \"b\": oops\r\n}"; s.GotoPosition(0);
        Run("jsonValidate");
        Chk("JSON 오류: 줄·칸을 알려주고 그 자리를 선택", toastLabel.Text.Contains("줄 3") && s.CurrentLine == 2 && s.SelectedText == "o", toastLabel.Text + " / 줄 " + s.CurrentLine + " [" + s.SelectedText + "]");
        // 변환
        s.Text = "한글 abc"; s.SetSel(0, 0);
        Run("b64Enc"); Eq("Base64 인코딩 (문서 전체)", d.Text, "7ZWc6riAIGFiYw==");
        Run("b64Dec"); Eq("Base64 디코딩", d.Text, "한글 abc");
        s.SetSel(0, 2); Run("urlEnc"); Eq("URL 인코딩 (선택만)", d.Text, "%ED%95%9C%EA%B8%80 abc");
        s.SetSel(0, 18); Run("urlDec"); Eq("URL 디코딩", d.Text, "한글 abc");
        s.Text = "<a href=\"x\">&</a>"; s.SetSel(0, 0); Run("htmlEsc"); Eq("HTML 이스케이프", d.Text, "&lt;a href=&quot;x&quot;&gt;&amp;&lt;/a&gt;");
        Run("htmlUnesc"); Eq("HTML 이스케이프 풀기", d.Text, "<a href=\"x\">&</a>");
        s.Text = "가a"; s.SetSel(0, 0); Run("uniEsc"); Eq("유니코드 이스케이프", d.Text, "\\uac00a");
        Run("uniUnesc"); Eq("유니코드 이스케이프 풀기", d.Text, "가a");
        s.Text = "a\"b\r\nc"; s.SetSel(0, 0); Run("jsonStr"); Eq("JSON 문자열로 감싸기 (줄바꿈은 \\n)", d.Text, "\"a\\\"b\\nc\"");
        Run("jsonUnstr"); Eq("JSON 문자열 풀기 (문서 줄바꿈으로)", d.Text, "a\"b\r\nc");
        s.Text = "%zz"; s.SetSel(0, 0); Run("urlDec");
        Chk("변환 실패는 알림만, 글은 그대로", d.Text == "%zz" && toastLabel.Text.Contains("변환하지 못했어요"), toastLabel.Text);
        s.Text = "1700000000"; s.SetSel(0, 0); Run("epochDate");
        Chk("유닉스 시간 → 날짜", d.Text.Contains("2023-11-1"), d.Text);
        CloseDoc(d, false);
    }

    // ---------- CSV 표 ----------
    void T_Csv()
    {
        Section("CSV 표 편집");
        string p = TFile("t.csv", "이름,나이,메모\r\n홍길동,30,\"쉼표, 있음\"\r\n김철수,25,\"줄\r\n바꿈\"\r\n");
        Doc d = OpenPath(p, true);
        Eq("CSV 파일은 CSV 문법", d.Lang, "csv");
        Run("toggleGrid");
        Chk("표로 편집 켜기", d.GridOn && d.Grid != null && d.Grid.Visible && !d.Sci.Visible);
        if (d.Grid == null) return;
        Eq("표: 칸 읽기 (따옴표 안 쉼표)", d.Grid.GetCell(1, 2), "쉼표, 있음");
        Eq("표: 칸 읽기 (칸 안 줄바꿈)", d.Grid.GetCell(2, 2).Replace("\r\n", "\n"), "줄\n바꿈");
        Chk("표: 고치기 전에는 수정 안 됨", !d.Dirty);
        d.Grid.SetCell(1, 1, "31");
        Chk("표: 칸을 고치면 수정됨", d.Dirty);
        Chk("표 상태에서 문서 내용이 표를 따라감", d.Text.Contains("홍길동,31,"), d.Text);
        Run("toggleGrid");
        Chk("글로 돌아오기", !d.GridOn && d.Sci.Visible);
        Eq("표에서 고친 내용이 글에 반영 (줄바꿈·따옴표 유지)", d.Text, "이름,나이,메모\r\n홍길동,31,\"쉼표, 있음\"\r\n김철수,25,\"줄\r\n바꿈\"\r\n");
        d.Sci.Undo();
        Chk("글에서 실행 취소하면 표 편집 전으로", d.Text.Contains("홍길동,30,"), d.Text);
        Run("toggleGrid"); d.Grid.SetCell(2, 1, "26");
        Chk("표 상태에서 바로 저장", Save(d) && File.ReadAllText(p).Contains("김철수,26,"), File.ReadAllText(p));
        Run("toggleGrid");
        // 탭으로 나눈 파일
        Doc tsv = OpenPath(TFile("t.tsv", "a\tb\r\n1\t2\r\n"), true);
        Run("toggleGrid");
        Chk("TSV 는 탭으로 나눔", tsv.Grid != null && tsv.Grid.ColCount == 2 && tsv.Grid.GetCell(1, 1) == "2");
        Run("toggleGrid");
        Eq("TSV: 고치지 않고 돌아오면 글이 그대로", tsv.Text, "a\tb\r\n1\t2\r\n");
        Chk("TSV: 고치지 않았으면 수정 안 됨", !tsv.Dirty);
        CloseDoc(tsv, false);
        // CSV 가 아닌 문서
        Doc x = TDoc("a,b");
        Run("toggleGrid");
        Chk("CSV 문법이 아니면 표로 안 바뀜", !x.GridOn);
        CloseDoc(x, false);
        CloseDoc(d, false);
    }

    // ---------- 비교 ----------
    void T_Compare()
    {
        Section("두 탭 비교");
        Doc a = TDoc("같은 줄\r\n지울 줄\r\n바뀔 줄 A\r\n끝", "왼쪽");
        Doc b = TDoc("같은 줄\r\n바뀔 줄 B\r\n더한 줄\r\n끝", "오른쪽");
        StartCompare(a, b);
        Chk("비교 화면이 열림", diffView != null && diffView.Visible);
        Chk("다른 곳을 찾음", diffView.DiffCount >= 1, diffView.DiffCount.ToString());
        Run("nextDiff"); Run("prevDiff");
        Run("closeCompare");
        Chk("비교 닫기 → 편집기로", diffView == null && Active.Sci.Visible);
        StartCompare(a, a == b ? b : a);
        Eq("같은 내용이면 다른 곳 0", diffView.DiffCount, 0);
        Run("closeCompare");
        CloseDoc(a, false); CloseDoc(b, false);
    }

    // ---------- 문법 색 ----------
    void T_Lang()
    {
        Section("문법 색 · 사용자 언어");
        Doc d = TDoc("* 주석 줄\r\nDATA lv TYPE string. \" 꼬리 주석\r\nWRITE 'text'.", "c.abap");
        SetLang(d, "abap");
        Scintilla s = d.Sci;
        Highlighter.StyleAll(s); Application.DoEvents();
        int def = s.GetStyleAt(s.Lines[1].Position + 5);
        int cm = s.GetStyleAt(1), kw = s.GetStyleAt(s.Lines[1].Position), str = s.GetStyleAt(s.Lines[2].Position + 8);
        Chk("ABAP: 주석·키워드·문자열이 서로 다른 색", cm != def && kw != def && str != def && cm != kw && kw != str, cm + " " + kw + " " + str + " " + def);
        Chk("한글이 든 줄 뒤에서도 색 위치가 맞음", s.GetStyleAt(s.Lines[1].Position + 22) == cm, s.GetStyleAt(s.Lines[1].Position + 22).ToString());
        Eq("확장자로 문법 고르기", Langs.ForFileName("x.SQL") + "," + Langs.ForFileName("a.json") + "," + Langs.ForFileName("noext"), "sql,json,text");
        // 언어 고르기: 오른쪽 위 메뉴와 상태 표시줄
        foreach (ToolStripDropDownItem pick in new ToolStripDropDownItem[] { mLang, stLang })
        {
            string where = pick == mLang ? "오른쪽 위 언어 메뉴" : "상태 표시줄 언어";
            SetLang(d, "abap");
            Chk(where + ": 지금 언어가 보임", pick.Available && pick.Text.Contains(Langs.Get("abap").Name), pick.Text);
            pick.ShowDropDown(); Application.DoEvents();
            if (pick == mLang) Chk("언어 목록이 창 오른쪽 밖으로 넘치지 않음", pick.DropDown.Bounds.Right <= Bounds.Right, pick.DropDown.Bounds + " / " + Bounds);
            Eq(where + ": 모든 언어가 나옴", pick.DropDownItems.Count, Langs.All.Count());
            Eq(where + ": 지금 언어에만 체크", string.Join(",", pick.DropDownItems.OfType<ToolStripMenuItem>().Where(x => x.Checked).Select(x => x.Text)), Langs.Get("abap").Name);
            ToolStripItem sql = pick.DropDownItems.OfType<ToolStripMenuItem>().First(x => x.Text == Langs.Get("sql").Name);
            sql.PerformClick(); pick.HideDropDown(); Application.DoEvents();
            Eq(where + ": 고르면 문서 언어가 바뀜", d.Lang, "sql");
            Chk(where + ": 두 곳 표시가 함께 바뀜", mLang.Text == "언어: " + Langs.Get("sql").Name + " ▾" && stLang.Text == Langs.Get("sql").Name, mLang.Text + " / " + stLang.Text);
        }
        Doc other = TDoc("x", "other.txt");
        Chk("탭을 바꾸면 언어 표시도 바뀜", mLang.Text.Contains(Langs.Get("text").Name), mLang.Text);
        CloseDoc(other, false); Activate(d); SetLang(d, "abap"); Highlighter.StyleAll(s); Application.DoEvents();
        Chk("언어 메뉴가 창 오른쪽 끝에 보임", mLang.Placement == ToolStripItemPlacement.Main && mLang.Bounds.Right <= menu.Width && mLang.Bounds.Right > menu.Width - 40, mLang.Bounds + " / " + menu.Width);
        // 테마를 바꾸면 색이 바뀐다
        Color c1 = s.Styles[kw].ForeColor;
        string old = S.theme;
        S.theme = T.Dark ? "light" : "dark"; T = Theme.For(S.theme); ApplyTheme(); Application.DoEvents();
        Chk("테마를 바꾸면 편집기 색이 바뀜", s.Styles[kw].ForeColor.ToArgb() != c1.ToArgb() && s.Styles[Style.Default].BackColor.ToArgb() == T.Bg.ToArgb(), s.Styles[Style.Default].BackColor + " / " + T.Bg);
        S.theme = old; T = Theme.For(S.theme); ApplyTheme();
        // 사용자 언어
        string udl = Path.Combine(RepoDir(), "native", "tests", "udl-test.xml");
        if (File.Exists(udl))
        {
            string enc;
            List<string> ids = Langs.ImportUdlAll(FileIO.Decode(File.ReadAllBytes(udl), out enc));
            Chk("Notepad++ 사용자 언어 불러오기", ids.Count >= 1 && Langs.Get(ids[0]).IsUserDefined, ids.Count.ToString());
            SetLang(d, ids[0]);
            Eq("사용자 언어를 문서에 적용", d.Lang, ids[0]);
            Langs.ClearUdl(); AfterLangsChanged();
            Chk("사용자 언어를 지우면 문서는 기본 문법으로", d.Lang != ids[0], d.Lang);
        }
        else Note("사용자 언어 시험 파일이 없어 건너뜀: " + udl);
        CloseDoc(d, false);
    }

    // ---------- 메뉴 줄: 바로가기 버튼, 좁은 창, 화면 배율 ----------
    void T_Menu()
    {
        Section("메뉴 줄 · 화면 배율");
        FormWindowState ws = WindowState; WindowState = FormWindowState.Normal;
        Rectangle old = Bounds;
        Rectangle wa = Screen.FromControl(this).WorkingArea;
        Func<string, ToolStripButton> btn = cmd => quick.OfType<ToolStripButton>().First(b => (string)b.Tag == cmd);
        Func<bool> langOk = () => mLang.Placement == ToolStripItemPlacement.Main && mLang.Bounds.Left >= 0 && mLang.Bounds.Right <= menu.Width && mLang.Text.EndsWith("▾") &&
            menu.Items.Cast<ToolStripItem>().Where(x => x.Available && x != mLang).All(x => x.Placement == ToolStripItemPlacement.Main && x.Bounds.Right <= mLang.Bounds.Left);
        Doc d = TDoc("a b", "m.abap"); SetLang(d, "abap");
        Bounds = new Rectangle(wa.X, wa.Y, Math.Min(Ui.X(1100), wa.Width), Math.Min(Ui.X(600), wa.Height)); Application.DoEvents();
        Chk("넓은 창: 바로가기 버튼과 언어가 다 보임", langOk() && quick.All(x => x.Available) && mLang.Text == "언어: ABAP ▾", mLang.Text + " " + mLang.Bounds + " / " + menu.Width);
        int n = Docs.Count; btn("newDoc").PerformClick(); Application.DoEvents();
        Chk("바로가기: 새 문서", Docs.Count == n + 1, Docs.Count.ToString());
        CloseDoc(Active, false); Activate(d);
        bool side = sidePanel.Visible; btn("toggleSidebar").PerformClick();
        Chk("바로가기: 탐색기 보이기/숨기기", sidePanel.Visible != side); btn("toggleSidebar").PerformClick();
        btn("find").PerformClick(); Chk("바로가기: 찾기", findBar.Visible); CloseFind();
        string f = TFile("quick.txt", "1"); Doc fd = OpenPath(f, true); fd.Sci.Text = "바로가기 저장"; btn("save").PerformClick(); Application.DoEvents();
        Eq("바로가기: 저장", File.ReadAllText(f), "바로가기 저장"); CloseDoc(fd, false); Activate(d);
        Chk("바로가기 설명에 단축키가 보임", btn("save").ToolTipText.Contains("Ctrl+S"), btn("save").ToolTipText);
        // 가장 좁은 창에서 모든 언어 이름
        Width = MinimumSize.Width; Application.DoEvents();
        List<string> bad = new List<string>();
        foreach (LangDef l in Langs.All) { SetLang(d, l.Id); Application.DoEvents(); if (!langOk() || mLang.Text.StartsWith("▾")) bad.Add(l.Name + " " + mLang.Text + " " + mLang.Bounds); }
        Chk("가장 좁은 창에서도 언어 메뉴가 메뉴와 겹치지 않고 보임 (모든 언어)", bad.Count == 0, string.Join(" | ", bad) + " / " + menu.Width);
        Chk("좁은 창에서는 바로가기 버튼이 숨음", quick.All(x => !x.Available));
        SetLang(d, "abap");
        bool all = true;
        for (int w = MinimumSize.Width; w <= Math.Min(Ui.X(1100), wa.Width); w += 13) { Width = w; Application.DoEvents(); if (!langOk()) { all = false; Note("너비 " + w + ": " + mLang.Text + " " + mLang.Bounds + " / " + menu.Width); } }
        Chk("창 너비를 조금씩 바꿔도 언어 메뉴가 늘 보임", all);
        Chk("다시 넓히면 바로가기 버튼이 돌아옴", quick.All(x => x.Available) && mLang.Text == "언어: ABAP ▾", mLang.Text);
        // 배율: 글자가 칸보다 크지 않은지
        OpenFind(true); Application.DoEvents();
        List<string> cut = new List<string>();
        foreach (Control c in All(sidePanel).Concat(All(findBar)))
        {
            if (!c.Visible || c is TreeView || (c is Label && c.Text == "")) continue;
            int th = TextRenderer.MeasureText("가Ag", c.Font).Height;      // 실제로 그려지는 글자 높이
            if (th > c.Height) cut.Add(c.GetType().Name + " " + c.Text + " " + c.Height + "<" + th);
            if ((c is Button || c is CheckBox) && TextRenderer.MeasureText(c.Text, c.Font).Width > c.Width) cut.Add("너비 " + c.Text);
        }
        Chk("탐색기·찾기 막대의 글자가 잘리지 않음", cut.Count == 0, string.Join(" | ", cut));
        Chk("탭 높이가 글자보다 큼", tabs.Height > tabs.Font.Height);
        CloseFind();
        int sw = S.side; Chk("탐색기 너비는 배율에 맞춤", Math.Abs(sidePanel.Width - Ui.X(Math.Max(120, sw))) <= 1, sidePanel.Width + " / " + sw + " × " + Ui.Scale);
        CloseDoc(d, false); Bounds = old; WindowState = ws; Application.DoEvents();
    }

    // ---------- 탭 ----------
    void T_Tabs()
    {
        Section("탭");
        foreach (Doc x in Docs.ToList()) CloseDoc(x, false);
        Chk("마지막 탭을 닫으면 빈 탭이 생김", Docs.Count == 1 && Active.Text == "");
        Doc a = TDoc("A 내용", "가"), b = TDoc("B 내용", "나"), c = TDoc("", "다");
        int n = Docs.Count;
        Activate(a); Run("nextTab"); Chk("다음 탭", Active == b);
        Run("prevTab"); Chk("이전 탭", Active == a);
        Activate(b); Run("closeTab");
        Eq("탭 닫기", Docs.Count, n - 1);
        Run("reopenTab");
        Chk("닫은 탭 다시 열기 (저장 안 한 내용까지)", Docs.Count == n && Active.Text == "B 내용" && Active.Title == "나", Active.Title + "/" + Active.Text);
        Doc b2 = Active;
        Run("closeOthers");
        Chk("다른 탭 모두 닫기", Docs.Count == 1 && Docs[0] == b2);
        Chk("탭 제목과 창 제목", Text.Contains("나"), Text);
        CloseDoc(b2, false);
    }

    // ---------- 설정 ----------
    void T_Settings()
    {
        Section("설정 · 단축키");
        Doc d = TDoc("\tx");
        int fs = S.fs;
        Run("fontUp"); Chk("글꼴 크게", S.fs == fs + 1 && Math.Abs(d.Sci.Styles[Style.Default].SizeF - (fs + 1) * Ui.Sim) < 0.01f, d.Sci.Styles[Style.Default].SizeF.ToString());
        Run("fontDown"); Eq("글꼴 작게", S.fs, fs);
        S.fs = 20; Run("fontReset"); Eq("글꼴 기본 크기", S.fs, 11);
        S.fs = fs; ApplyEditorSettingsAll();
        int tab = S.tab; bool sp = S.spaces;
        S.tab = 2; S.spaces = true; ApplyEditorSettingsAll();
        d.Sci.Text = ""; Key(d.Sci, Keys.Tab);
        Eq("탭 크기 2 + 공백으로 넣기", d.Text, "  ");
        S.tab = tab; S.spaces = sp; ApplyEditorSettingsAll();
        // 단축키 바꾸기
        S.keys["dupLine"] = new[] { "Ctrl+Alt+Y" }; ReloadKeys();
        d.Sci.Text = "k"; d.Sci.Focus();
        Key(d.Sci, Keys.Control | Keys.Alt | Keys.Y);
        Eq("바꾼 단축키가 동작", d.Text, "k\r\nk");
        S.keys.Remove("dupLine"); ReloadKeys();
        Eq("단축키 글자 ↔ 키 변환", Keymap.Format(Keymap.Parse("Ctrl+Shift+F4")), "Ctrl+Shift+F4");
        // 설정 저장·읽기
        S.Save();
        Settings again = Settings.Load();
        Chk("설정 파일에 저장되고 다시 읽힘", again.fs == S.fs && again.root == S.root && again.tab == S.tab);
        Chk("탐색기 보이기/숨기기", S.sideOpen == sidePanel.Visible);
        Run("toggleSidebar"); Chk("탐색기 숨김", !sidePanel.Visible); Run("toggleSidebar");
        Eq("버전 비교", (Program.VerCmp("1.4.10", "1.4.9") > 0) + "," + (Program.VerCmp("2.0.0", "2.0.0") == 0) + "," + (Program.VerCmp("1.9.9", "2.0.0") < 0), "True,True,True");
        CloseDoc(d, false);
    }

    // ---------- 큰 파일 ----------
    void T_Perf()
    {
        Section("큰 파일 (속도)");
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < 300000; i++) sb.Append("  DATA lv_field_").Append(i).Append(" TYPE string VALUE '한글 값 ").Append(i).Append("'. \" 주석\r\n");
        string p = TFile("big.abap", sb.ToString());
        long size = new FileInfo(p).Length;
        Stopwatch sw = Stopwatch.StartNew();
        Doc d = OpenPath(p, true);
        Application.DoEvents();
        long tOpen = sw.ElapsedMilliseconds;
        Note("파일 " + (size / 1024 / 1024) + "MB · 30만 줄");
        Chk("큰 파일 열기 3초 안", tOpen < 3000, tOpen + "ms"); Note("열기 " + tOpen + "ms");
        sw.Restart(); d.Sci.GotoPosition(d.Sci.TextLength); d.Sci.ScrollCaret(); Application.DoEvents(); Pump(30);
        long tEnd = sw.ElapsedMilliseconds;
        Chk("문서 끝으로 이동 1.5초 안", tEnd < 1500, tEnd + "ms"); Note("끝으로 이동 " + tEnd + "ms");
        sw.Restart(); TypeText(d.Sci, "가나다라마바사"); long tType = sw.ElapsedMilliseconds;
        Chk("큰 파일 끝에서 입력 0.3초 안", tType < 300, tType + "ms"); Note("7글자 입력 " + tType + "ms");
        d.Sci.GotoPosition(0);
        sw.Restart(); TypeText(d.Sci, "가나다라마바사"); tType = sw.ElapsedMilliseconds;
        Chk("큰 파일 처음에서 입력 0.3초 안", tType < 300, tType + "ms"); Note("처음에서 7글자 입력 " + tType + "ms");
        OpenFind(true);
        sw.Restart(); Find("lv_field_29999"); long tFind = sw.ElapsedMilliseconds;
        Eq("큰 파일 찾기 결과 수", matches.Count, 11);
        Chk("큰 파일 찾기 1.5초 안", tFind < 1500, tFind + "ms"); Note("찾기 " + tFind + "ms");
        Find("TYPE string"); replaceInput.Text = "TYPE c";
        sw.Restart(); Run("replaceAll"); Application.DoEvents(); long tRep = sw.ElapsedMilliseconds;
        Chk("30만 곳 모두 바꾸기 4초 안", tRep < 4000, tRep + "ms"); Note("30만 곳 모두 바꾸기 " + tRep + "ms");
        Chk("모두 바꾸기 결과", d.Sci.Lines[1000].Text.Contains("TYPE c VALUE") );
        sw.Restart(); d.Sci.Undo(); Application.DoEvents(); long tUndo = sw.ElapsedMilliseconds;
        Chk("모두 바꾸기 실행 취소 3초 안", tUndo < 3000 && d.Sci.Lines[1000].Text.Contains("TYPE string"), tUndo + "ms"); Note("실행 취소 " + tUndo + "ms");
        CloseFind();
        sw.Restart(); ComputeFolds(d); long tFold = sw.ElapsedMilliseconds; Note("접기 계산 " + tFold + "ms");
        Chk("접기 계산 1.5초 안", tFold < 1500, tFold + "ms");
        sw.Restart(); SaveSession(false); Note("임시 저장 " + sw.ElapsedMilliseconds + "ms");
        Process pr = Process.GetCurrentProcess(); pr.Refresh();
        Note("이때 메모리(전용) " + (pr.PrivateMemorySize64 / 1024 / 1024) + "MB");
        CloseDoc(d, false);
        GC.Collect();
    }

    // ---------- 오류 기록에 문서 내용이 안 들어감 ----------
    void T_Privacy()
    {
        Section("오류 기록");
        Doc d = TDoc("비밀번호=hunter2-SECRET", "계정정보-비밀.txt");
        Log.Error("자동 검증", new InvalidOperationException("시험용 오류"));
        string rep = Dialogs.LogReport(this);
        Chk("오류가 기록됨", Log.Count == 1 && rep.Contains("시험용 오류"));
        Chk("오류 기록에 문서 내용이 없음", !rep.Contains("hunter2") && !rep.Contains("SECRET"));
        Chk("오류 기록에 파일·탭 이름이 없음", !rep.Contains("계정정보"));
        Chk("오류 기록 파일이 생김", File.Exists(Path.Combine(Program.Data, "errors.log")) && !File.ReadAllText(Path.Combine(Program.Data, "errors.log")).Contains("hunter2"));
        Log.Clear();
        Eq("기록 지우기", Log.Count, 0);
        CloseDoc(d, false);
    }

    // ---------- 업데이트 (WEBPAD_TEST_UPDATE 일 때만, 옛 버전으로 표시한 시험용 exe 에서): 받기 → 확인 → 교체 ----------
    void T_Update()
    {
        Section("업데이트");
        string latest = Program.LatestVersion();
        Note("지금 " + Program.Version + " · 최신 " + latest);
        Chk("최신 버전 번호를 읽음", System.Text.RegularExpressions.Regex.IsMatch(latest ?? "", @"^\d+\.\d+\.\d+$"), latest ?? "(null)");
        Chk("지금보다 새 버전", Program.VerCmp(latest, Program.Version) > 0);
        if (latest == null || Program.VerCmp(latest, Program.Version) <= 0) return;
        Program.ApplyUpdate(latest);
        string exe = Application.ExecutablePath;
        // 실행 중인 exe 와 같은 경로는 예전 버전 정보가 읽히므로 사본으로 확인한다
        string copy = Path.Combine(stDir, "new-copy.exe");
        File.Copy(exe, copy, true);
        Chk("exe 가 새 버전으로 바뀜", FileVersionInfo.GetVersionInfo(copy).FileVersion.StartsWith(latest + "."), FileVersionInfo.GetVersionInfo(copy).FileVersion);
        Chk("쓰던 exe 는 .old 로 남음 (다시 켜면 지움)", File.Exists(exe + ".old"));
        Chk("받은 파일 폴더 정리", !Directory.Exists(Path.Combine(Program.Data, "update")) || Directory.GetFiles(Path.Combine(Program.Data, "update")).Length == 0);
    }

    // ---------- 2단계 준비: 껐다 켜면 돌아와야 할 상태를 만든다 ----------
    void PrepareRestore()
    {
        Section("복원 준비");
        foreach (Doc x in Docs.ToList()) CloseDoc(x, false);
        Doc empty = Docs[0];
        string saved = TFile("restore-saved.abap", "REPORT z.\r\n* 저장된 파일\r\nWRITE 'a'.\r\n");
        string dirty = TFile("restore-dirty.txt", "원래 내용\n둘째 줄\n");
        Doc a = OpenPath(saved, true);
        GotoLine(a, 2, 3); ToggleBookmarkAt(a, 1);
        Doc b = OpenPath(dirty, true);
        b.Sci.GotoPosition(b.Sci.TextLength); TypeText(b.Sci, "저장 안 한 줄 😀");
        Doc c = TDoc("새 문서에 쓴 글\r\n한글 저장 전", "메모");
        c.Sci.SetSel(3, 6);
        TypeText(c.Sci, "X");
        Doc e = OpenPath(TFile("restore-cp949.txt", Encoding.GetEncoding(949).GetBytes("완성형 파일")), true);
        CloseDoc(empty, false);
        Activate(b);
        S.fs = 13; S.Save();
        Chk("복원 준비: 탭 4개", Docs.Count == 4, Docs.Count.ToString());
    }

    void Phase2()
    {
        Section("껐다 켠 뒤 복원");
        Eq("탭 4개가 돌아옴", Docs.Count, 4);
        if (Docs.Count != 4) { Note(string.Join(" | ", Docs.Select(x => x.Title).ToArray())); return; }
        Doc a = Docs[0], b = Docs[1], c = Docs[2], e = Docs[3];
        Chk("탭 순서와 이름", a.Title == "restore-saved.abap" && b.Title == "restore-dirty.txt" && c.Title == "메모" && e.Title == "restore-cp949.txt", string.Join(" | ", Docs.Select(x => x.Title).ToArray()));
        Chk("보고 있던 탭이 그대로", Active == b, Active.Title);
        Eq("저장 안 한 내용이 돌아옴 (파일 있는 탭, LF 유지)", b.Text, "원래 내용\n둘째 줄\n저장 안 한 줄 😀");
        Chk("그 탭은 수정됨 표시", b.Dirty);
        Eq("디스크의 파일은 그대로", File.ReadAllText(b.Path), "원래 내용\n둘째 줄\n");
        Eq("커서 위치가 돌아옴", b.Sci.CurrentPosition, b.Sci.TextLength);
        Chk("아직 안 본 탭은 편집기를 만들지 않음 (빠른 시작)", a.Sci == null && c.Sci == null);
        Eq("새 문서의 글이 돌아옴", c.Text, "새 문X쓴 글\r\n한글 저장 전");
        Activate(c);
        Chk("새 문서는 수정됨 표시", c.Dirty);
        Eq("새 문서 커서", c.Sci.CurrentPosition, 4);
        Activate(a);
        Chk("저장된 파일 탭: 수정 안 됨, 문법 ABAP", !a.Dirty && a.Lang == "abap");
        Chk("북마크가 돌아옴", Bookmarks(a).SequenceEqual(new[] { 1 }));
        Chk("저장된 파일 탭의 커서", a.Sci.CurrentLine == 2 && a.Sci.CurrentPosition - a.Sci.Lines[2].Position == 3, a.Sci.CurrentLine.ToString());
        Activate(e);
        Chk("CP949 파일 탭: 인코딩과 내용", e.Enc == "euc-kr" && e.Text == "완성형 파일" && !e.Dirty, e.Enc + " " + e.Text);
        Eq("설정(글꼴 크기)이 돌아옴", S.fs, 13);
        Chk("탐색기 폴더가 돌아옴", S.root.EndsWith("tree") && tree.Nodes.Count == 1, S.root);
        // 저장 전 탭을 저장하면 임시 파일이 정리된다
        Activate(b);
        Chk("복원한 내용을 저장", Save(b) && !b.Dirty && File.ReadAllText(b.Path) == "원래 내용\n둘째 줄\n저장 안 한 줄 😀");
        SaveSession(false);
        Chk("저장하면 임시 사본이 지워짐", !File.Exists(SnapFile(b.Id)) && File.Exists(SnapFile(c.Id)));
        // 실행 취소로 저장 시점까지 돌아가도 수정됨 표시가 맞는지
        TypeText(b.Sci, "z"); Chk("다시 고치면 수정됨", b.Dirty);
        b.Sci.Undo(); Chk("실행 취소로 저장 시점에 오면 수정 안 됨", !b.Dirty);
    }
}
