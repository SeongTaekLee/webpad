// 자동 검증 2: 무작위 입력, 대화상자, 끌어다 놓기, 경계 상황.
// 무작위 횟수는 WEBPAD_FUZZ(기본 300), 씨앗은 WEBPAD_SEED(기본 20261228) 로 바꾼다. 실패하면 씨앗과 회차가 결과에 남아 다시 돌릴 수 있다.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using ScintillaNET;

public partial class MainForm
{
    Random rnd;
    int fuzzN;

    int SeedDeep()
    {
        int seed = 20261228; fuzzN = 300;
        int v;
        if (int.TryParse(Environment.GetEnvironmentVariable("WEBPAD_SEED"), out v)) seed = v;
        if (int.TryParse(Environment.GetEnvironmentVariable("WEBPAD_FUZZ"), out v)) fuzzN = v;
        rnd = new Random(seed);
        return seed;
    }

    void Phase1Deep()
    {
        int seed = SeedDeep();
        Section("무작위·경계 검증 (씨앗 " + seed + ", 횟수 " + fuzzN + ")");
        string root0 = S.root;
        T_Edge(); T_Dialogs(); T_Drop(); T_Fixes(); T_Safety();
        // 무작위 검증은 저마다 씨앗에서 새로 시작한다: 앞의 검증을 고쳐도 뒤의 무작위 입력이 달라지지 않는다
        rnd = new Random(seed + 1); T_FuzzCommands();
        rnd = new Random(seed + 2); T_FuzzKeys();
        rnd = new Random(seed + 3); T_FuzzFind();
        rnd = new Random(seed + 4); T_FuzzFiles();
        rnd = new Random(seed + 5); T_FuzzCsv();
        if (root0 != "" && Directory.Exists(root0)) SetRoot(root0); else { S.root = ""; S.Save(); RefreshTree(); }
    }

    static readonly string[] Pool = {
        "", "", " ", "\t", "abc", "가나다", "DATA lv TYPE string.", "  들여쓴 줄  ", "\t탭\t사이", "😀 이모지 👨‍👩‍👧", "漢字 mixed 한글", "* 주석", "\" 꼬리", "a,b,\"c,d\",e",
        "{\"k\": [1, 2, {\"x\": null}]}", "<a b=\"c\">텍스트</a>", "SELECT * FROM t WHERE a = 'x'", "IF a = b.", "ENDIF.", "    ", "끝 공백   ", "Zebra", "apple", "Apple", "10", "9", "é e\u0301 ñ", "a\u00A0b", "\u200B", "http://x.y/?q=가 나&z=1",
        "%EA%B0%80", "&lt;&amp;&#44032;", "\\uAC00\\n", "aGVsbG8=", "(a [b {c} d] e)", "////", "--", "# x", "<!-- c -->", "FORM f.", "ENDFORM.", "METHOD m.", "ENDMETHOD." };

    string RandLine()
    {
        if (rnd.Next(6) == 0)
        {
            StringBuilder sb = new StringBuilder();
            int n = rnd.Next(1, 40);
            for (int i = 0; i < n; i++)
            {
                int k = rnd.Next(10);
                if (k < 5) sb.Append((char)rnd.Next(32, 127));
                else if (k < 8) sb.Append((char)rnd.Next(0xAC00, 0xD7A4));
                else if (k == 8) sb.Append(char.ConvertFromUtf32(rnd.Next(0x1F600, 0x1F640)));
                else sb.Append('\t');
            }
            return sb.ToString();
        }
        return Pool[rnd.Next(Pool.Length)];
    }
    string RandText(string eol, int maxLines = 14)
    {
        int n = rnd.Next(0, maxLines);
        List<string> ls = new List<string>();
        for (int i = 0; i < n; i++) ls.Add(RandLine());
        string t = string.Join(eol, ls.ToArray());
        if (n > 0 && rnd.Next(2) == 0) t += eol;
        return t;
    }
    static bool ValidUtf16(string s)
    {
        for (int i = 0; i < s.Length; i++)
        {
            if (char.IsHighSurrogate(s[i])) { if (i + 1 >= s.Length || !char.IsLowSurrogate(s[i + 1])) return false; i++; }
            else if (char.IsLowSurrogate(s[i])) return false;
        }
        return true;
    }
    static bool EolConsistent(string s, string eol)
    {
        if (eol == "\n") return s.IndexOf('\r') < 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '\n' && (i == 0 || s[i - 1] != '\r')) return false;
            if (s[i] == '\r' && (i + 1 >= s.Length || s[i + 1] != '\n')) return false;
        }
        return true;
    }
    static string Vis(string s) { return s.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t"); }

    void RandSelect(Scintilla s)
    {
        int len = s.TextLength;
        int k = rnd.Next(6);
        if (k == 0) { s.GotoPosition(SafePos(s, rnd.Next(len + 1))); }
        else if (k <= 3) { int a = SafePos(s, rnd.Next(len + 1)), b = SafePos(s, rnd.Next(len + 1)); s.SetSel(a, b); }
        else if (k == 4 && s.Lines.Count > 1)
        {
            int la = rnd.Next(s.Lines.Count), lb = rnd.Next(s.Lines.Count);
            int ca = rnd.Next(0, 8), cb = rnd.Next(0, 8);
            s.RectangularSelectionAnchor = SafePos(s, Math.Min(s.Lines[la].Position + ca, LineEndNoEol(s, la)));
            s.RectangularSelectionCaret = SafePos(s, Math.Min(s.Lines[lb].Position + cb, LineEndNoEol(s, lb)));
        }
        else s.SelectAll();
        Application.DoEvents();
    }
    // 대리 쌍 한가운데, \r\n 한가운데를 피한다 (진짜 편집기에서는 커서가 거기에 설 수 없다)
    static int SafePos(Scintilla s, int p)
    {
        string t = s.Text;
        if (p > 0 && p < t.Length && (char.IsLowSurrogate(t[p]) || (t[p] == '\n' && t[p - 1] == '\r'))) p--;
        return p;
    }

    // ---------- 경계 상황 ----------
    void T_Edge()
    {
        Section("경계 상황");
        bool tr0 = S.trimSave, fn0 = S.finalNl, as0 = S.autoSave; S.trimSave = false; S.finalNl = false; S.autoSave = false;
        // 빈 문서에서 모든 편집 명령: 죽지 않고, 오류 기록이 없어야 한다
        string[] cmds = LineCmds.Concat(ConvCmds).Concat(new[] { "undo", "redo", "selectAll", "matchBrace", "foldToggle", "foldAll", "unfoldAll", "toggleBookmark", "nextBookmark", "prevBookmark", "clearBookmarks", "findNext", "findPrev" }).ToArray();
        Doc d = TDoc("");
        int before = Log.Count;
        foreach (string c in cmds) { Run(c); Application.DoEvents(); }
        Chk("빈 문서에서 편집 명령 " + cmds.Length + "개: 오류 없음", Log.Count == before, Log.Count > before ? Log.Items[Log.Items.Count - 1].Where + " " + Log.Items[Log.Items.Count - 1].Msg : "");
        CloseDoc(d, false);
        // 줄바꿈 없는 한 줄 문서
        d = TDoc("한 줄");
        d.Sci.GotoPosition(1);
        Run("dupLine"); Eq("마지막 줄(줄바꿈 없음) 복제", d.Text, "한 줄\r\n한 줄");
        d.Sci.Undo(); Eq("복제 실행 취소 한 번", d.Text, "한 줄");
        Run("moveDown"); Eq("한 줄짜리에서 아래로 이동: 그대로", d.Text, "한 줄");
        Run("moveUp"); Eq("한 줄짜리에서 위로 이동: 그대로", d.Text, "한 줄");
        Run("delLine"); Eq("한 줄짜리에서 줄 삭제", d.Text, "");
        CloseDoc(d, false);
        // NUL 이 든 파일, 빈 파일, BOM 만 있는 파일
        string p0 = TFile("empty.txt", new byte[0]);
        d = OpenPath(p0, true);
        Chk("0바이트 파일 열기", d != null && d.Text == "" && !d.Dirty);
        if (d != null) { TypeText(d.Sci, "가"); Chk("0바이트 파일에 쓰고 저장", Save(d) && File.ReadAllBytes(p0).SequenceEqual(new UTF8Encoding(false).GetBytes("가")), BitConverter.ToString(File.ReadAllBytes(p0))); CloseDoc(d, false); }
        string pb = TFile("bomonly.txt", new byte[] { 0xEF, 0xBB, 0xBF });
        d = OpenPath(pb, true);
        Chk("BOM 만 있는 파일 열기", d != null && d.Text == "" && d.Enc == "utf-8-bom", d == null ? "못 엶" : d.Enc + "/" + d.Text.Length);
        if (d != null) CloseDoc(d, false);
        // 긴 한 줄 (2MB)
        string big = new string('가', 1000000) + "끝";
        string pl = TFile("longline.txt", big);
        System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
        d = OpenPath(pl, true); Application.DoEvents();
        Chk("100만 글자 한 줄 열기 (" + sw.ElapsedMilliseconds + "ms)", d != null && d.Sci.TextLength == big.Length && sw.ElapsedMilliseconds < 5000);
        if (d != null)
        {
            sw.Restart(); d.Sci.GotoPosition(d.Sci.TextLength); TypeText(d.Sci, "x"); Application.DoEvents();
            Chk("긴 줄 끝에 입력 (" + sw.ElapsedMilliseconds + "ms)", d.Text.EndsWith("끝x") && sw.ElapsedMilliseconds < 3000);
            CloseDoc(d, false);
        }
        // 한글·공백이 든 긴 경로
        string deep = Path.Combine(stDir, "한글 폴더", "하위 폴더 (2)", "아주 긴 이름의 폴더 " + new string('가', 40));
        Directory.CreateDirectory(deep);
        string pk = Path.Combine(deep, "한글 파일 이름 #1 & 기호.txt");
        File.WriteAllText(pk, "내용", new UTF8Encoding(false));
        d = OpenPath(pk, true);
        Chk("한글·공백·기호가 든 경로 열기", d != null && d.Text == "내용");
        if (d != null) { TypeText(d.Sci, "+"); Chk("그 경로에 저장", Save(d) && File.ReadAllText(pk, Encoding.UTF8) == "+내용"); CloseDoc(d, false); }
        // 읽기 전용 파일: 저장이 실패해도 글은 남고 수정됨 표시가 유지된다
        string pr = TFile("readonly.txt", "원본");
        File.SetAttributes(pr, FileAttributes.ReadOnly);
        d = OpenPath(pr, true);
        if (d != null)
        {
            d.Sci.GotoPosition(d.Sci.TextLength); TypeText(d.Sci, "수정");
            int lb = Log.Count;
            bool ok = WriteDocQuiet(d);
            Chk("읽기 전용 파일 저장: 실패를 알리고 글·수정됨 표시 유지", !ok && d.Dirty && d.Text == "원본수정" && File.ReadAllText(pr, Encoding.UTF8) == "원본", "ok=" + ok + " dirty=" + d.Dirty);
            TrimLog(lb);
            File.SetAttributes(pr, FileAttributes.Normal);
            Chk("읽기 전용을 풀면 저장됨", Save(d) && File.ReadAllText(pr, Encoding.UTF8) == "원본수정");
            CloseDoc(d, false);
        }
        // 다른 프로그램이 잠근 파일
        string plk = TFile("locked.txt", "잠김");
        d = OpenPath(plk, true);
        if (d != null)
        {
            TypeText(d.Sci, "x");
            using (FileStream fs = new FileStream(plk, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                int lb = Log.Count;
                bool ok = WriteDocQuiet(d);
                Chk("잠긴 파일 저장: 실패해도 글 유지", !ok && d.Dirty && d.Text == "x잠김", "ok=" + ok);
                TrimLog(lb);
            }
            Chk("잠금이 풀리면 저장됨", Save(d) && File.ReadAllText(plk, Encoding.UTF8) == "x잠김");
            CloseDoc(d, false);
        }
        // EUC-KR 문서에 그 인코딩에 없는 글자(이모지)를 넣고 저장: 조용히 ? 로 바뀌면 안 된다
        string pe = TFile("euckr.txt", Encoding.GetEncoding(949).GetBytes("한글 문서"));
        d = OpenPath(pe, true);
        if (d != null && d.Enc == "euc-kr")
        {
            d.Sci.GotoPosition(d.Sci.TextLength); d.Sci.AddText("😀");
            int bad; FileIO.Encode(d.Text, d.Enc, out bad);
            Chk("EUC-KR 로 못 쓰는 글자를 센다", bad == 1, bad.ToString());
            CloseDoc(d, false);
        }
        // 임시 저장 색인이 깨져 있어도 시작이 죽지 않는다 (함수만 따로 확인)
        Chk("깨진 JSON 설정 읽기: 기본값으로", SettingsFromJson("{ 깨진") != null && SettingsFromJson("[]") != null && SettingsFromJson("") != null && SettingsFromJson("{\"fs\":\"큰\",\"tab\":-5,\"keys\":7}") != null);
        S.trimSave = tr0; S.finalNl = fn0; S.autoSave = as0;
    }

    // 저장 실패 대화상자를 띄우지 않는 저장 (시험용)
    bool WriteDocQuiet(Doc d)
    {
        return Save(d);
    }
    void TrimLog(int count) { Log.Truncate(count); }

    static Settings SettingsFromJson(string json)
    {
        try { return Settings.FromJson(json); } catch (Exception) { return null; }
    }

    // ---------- 대화상자 ----------
    // 대화상자가 뜨면 act 를 부르고, 아직 열려 있으면 닫는다. 창이 실제로 떴는지 돌려준다.
    bool WithDialog(Action open, Action<Form> act)
    {
        bool seen = false;
        System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
        t.Interval = 150;
        int ticks = 0;
        t.Tick += delegate
        {
            Form f = Application.OpenForms.Cast<Form>().LastOrDefault(x => x != this && x.Visible && x.Modal);
            if (f == null)
            {
                // 시스템 메시지 상자는 Form 이 아니다: 이 스레드의 다른 최상위 창을 찾아 닫는다
                if (++ticks > 3) CloseNativeDialogs();
                return;
            }
            t.Stop(); seen = true;
            try { act(f); }
            catch (Exception ex) { Chk("대화상자 조작 중 예외", false, ex.ToString()); }
            if (f.Visible) f.Close();
        };
        t.Start();
        try { open(); } finally { t.Stop(); t.Dispose(); }
        return seen || nativeClosed;
    }
    bool nativeClosed;
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EnumThreadWindows(int id, EnumProc cb, IntPtr lp);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern int GetCurrentThreadId();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "PostMessageW")] static extern bool PostMsg(IntPtr h, int msg, IntPtr w, IntPtr l);
    delegate bool EnumProc(IntPtr h, IntPtr lp);
    void CloseNativeDialogs()
    {
        EnumThreadWindows(GetCurrentThreadId(), delegate(IntPtr h, IntPtr lp)
        {
            StringBuilder sb = new StringBuilder(64); GetClassName(h, sb, 64);
            if (IsWindowVisible(h) && sb.ToString() == "#32770") { nativeClosed = true; PostMsg(h, 0x0010, IntPtr.Zero, IntPtr.Zero); }
            return true;
        }, IntPtr.Zero);
    }
    static IEnumerable<Control> All(Control c)
    {
        foreach (Control x in c.Controls) { yield return x; foreach (Control y in All(x)) yield return y; }
    }
    static T First<T>(Form f, int index = 0) where T : Control { return All(f).OfType<T>().OrderBy(x => x.TabIndex).ElementAtOrDefault(index); }
    void DlgShot(Form f, string name)
    {
        if (Environment.GetEnvironmentVariable("WEBPAD_SHOTS") == null) return;
        string dir = Environment.GetEnvironmentVariable("WEBPAD_SHOTS");
        Directory.CreateDirectory(dir);
        Application.DoEvents(); System.Threading.Thread.Sleep(200); Application.DoEvents();
        using (Bitmap bmp = new Bitmap(f.Width, f.Height))
        {
            f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
            bmp.Save(Path.Combine(dir, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    static bool FitsInside(Form f)
    {
        // 글자가 잘리거나 창 밖으로 나간 컨트롤이 없는지
        foreach (Control c in All(f))
        {
            if (!c.Visible || c.Parent == null) continue;
            Rectangle r = f.RectangleToClient(c.Parent.RectangleToScreen(c.Bounds));
            if (r.Right > f.ClientSize.Width + 1 || r.Bottom > f.ClientSize.Height + 1 || r.Left < -1 || r.Top < -1) return false;
            if ((c is Label || c is CheckBox || c is RadioButton || c is Button) && c.Text != "" && !(c is Label && ((Label)c).AutoSize))
            {
                Size need = TextRenderer.MeasureText(c.Text, c.Font);
                int extra = c is Label ? c.Padding.Horizontal : (c is Button ? 8 : 20);
                if (need.Width + extra > c.Width + 2) return false;
            }
        }
        return true;
    }

    void T_Dialogs()
    {
        Section("대화상자");
        // 줄로 이동
        Doc d = TDoc(string.Join("\r\n", Enumerable.Range(1, 60).Select(i => "줄 " + i + " abcdef").ToArray()));
        bool fit = false;
        bool seen = WithDialog(delegate { Run("gotoLine"); }, delegate(Form f)
        {
            fit = FitsInside(f); DlgShot(f, "d1-goto");
            First<TextBox>(f).Text = "30:4"; f.AcceptButton.PerformClick();
        });
        Chk("줄로 이동 창이 뜨고 30:4 로 감", seen && d.Sci.CurrentLine == 29 && d.Sci.CurrentPosition - d.Sci.Lines[29].Position == 3, "seen=" + seen + " 줄 " + d.Sci.CurrentLine);
        Chk("줄로 이동 창: 글자가 잘리지 않음", fit);
        seen = WithDialog(delegate { Run("gotoLine"); }, delegate(Form f) { First<TextBox>(f).Text = "99999"; f.AcceptButton.PerformClick(); });
        Chk("줄로 이동: 범위를 넘으면 마지막 줄", seen && d.Sci.CurrentLine == 59, d.Sci.CurrentLine.ToString());
        int lineBefore = d.Sci.CurrentLine;
        foreach (string bad in new[] { "abc", "", "-3", "0", "5:", ":5", "1e3", "９" })
        {
            string b = bad;
            WithDialog(delegate { Run("gotoLine"); }, delegate(Form f) { First<TextBox>(f).Text = b; f.AcceptButton.PerformClick(); });
        }
        Chk("줄로 이동: 이상한 입력 8가지에도 오류 없음", Log.Count == 0 && d.Sci.CurrentLine >= 0);
        seen = WithDialog(delegate { Run("gotoLine"); }, delegate(Form f) { First<TextBox>(f).Text = "7"; f.DialogResult = DialogResult.Cancel; f.Close(); });
        CloseDoc(d, false);

        // 열 편집
        d = TDoc("aaaa\r\nbb\r\ncccc\r\ndddd");
        Scintilla s = d.Sci;
        s.RectangularSelectionAnchor = s.Lines[0].Position + 2; s.RectangularSelectionCaret = s.Lines[3].Position + 2; Application.DoEvents();
        seen = WithDialog(delegate { Run("colEditor"); }, delegate(Form f)
        {
            fit = FitsInside(f); DlgShot(f, "d2-column");
            TextBox[] tb = All(f).OfType<TextBox>().ToArray();
            All(f).OfType<RadioButton>().First(x => x.Text.Contains("숫자")).Checked = true;
            tb.First(x => x.Text == "1").Text = "8";
            All(f).OfType<CheckBox>().First().Checked = true;
            f.AcceptButton.PerformClick();
        });
        Eq("열 편집 창: 숫자 8부터, 0 채우기", d.Text, "aa08aa\r\nbb09\r\ncc10cc\r\ndd11dd");
        Chk("열 편집 창: 글자가 잘리지 않음", seen && fit);
        s.Undo(); Eq("열 편집은 실행 취소 한 번", d.Text, "aaaa\r\nbb\r\ncccc\r\ndddd");
        s.RectangularSelectionAnchor = s.Lines[0].Position + 4; s.RectangularSelectionCaret = s.Lines[3].Position + 4; Application.DoEvents();
        WithDialog(delegate { Run("colEditor"); }, delegate(Form f) { All(f).OfType<TextBox>().OrderBy(x => x.Top).First().Text = "│한"; f.AcceptButton.PerformClick(); });
        Eq("열 편집 창: 짧은 줄은 공백으로 채워 같은 칸에 글자", d.Text, "aaaa│한\r\nbb  │한\r\ncccc│한\r\ndddd│한");
        CloseDoc(d, false);

        // 구조 목록
        d = TDoc("REPORT z.\r\nFORM first.\r\nENDFORM.\r\nFORM second.\r\n  WRITE 1.\r\nENDFORM.\r\nFORM 셋째.\r\nENDFORM.", "o.abap"); SetLang(d, "abap");
        int items = 0;
        seen = WithDialog(delegate { Run("outline"); }, delegate(Form f)
        {
            DlgShot(f, "d3-outline");
            ListBox lb = All(f).OfType<ListBox>().First(); items = lb.Items.Count;
            TextBox filter = All(f).OfType<TextBox>().First();
            filter.Text = "second"; Application.DoEvents();
            if (lb.Items.Count == 1) { lb.SelectedIndex = 0; SendMsg(filter.Handle, 0x0100, new IntPtr(13), IntPtr.Zero); }
        });
        Chk("구조 목록 창: 목록이 보이고, 걸러서 고르면 그 줄로", seen && items >= 3 && d.Sci.CurrentLine == 3, "items=" + items + " 줄 " + d.Sci.CurrentLine);
        CloseDoc(d, false);

        // 단축키 창
        int rows = 0; bool anyEmpty = false;
        seen = WithDialog(delegate { Run("help"); }, delegate(Form f)
        {
            DlgShot(f, "d4-keys");
            ListView lv = All(f).OfType<ListView>().First(); rows = lv.Items.Count;
            foreach (ListViewItem it in lv.Items) if (it.Text.Trim() == "") anyEmpty = true;
        });
        Chk("단축키 창: 명령 " + rows + "줄, 빈 이름 없음", seen && rows > 40 && !anyEmpty);
        // 표에 있는 명령은 모두 실제 명령이어야 한다
        List<string> missing = Keymap.Rows.Where(r => !r.Header && !Cmds.ContainsKey(r.Id)).Select(r => r.Id).ToList();
        Chk("단축키 표의 명령이 모두 실제로 있음", missing.Count == 0, string.Join(",", missing.ToArray()));
        // 같은 키가 두 명령에 걸려 있지 않아야 한다
        Dictionary<string, string> used = new Dictionary<string, string>(); List<string> dup = new List<string>();
        foreach (Keymap.Row r in Keymap.Rows.Where(r => !r.Header))
            foreach (string k in Keymap.KeysOf(S, r.Id)) { if (used.ContainsKey(k) && used[k] != r.Id) dup.Add(k + "=" + used[k] + "/" + r.Id); else used[k] = r.Id; }
        Chk("기본 단축키에 겹치는 키 없음", dup.Count == 0, string.Join(" ", dup.ToArray()));
        // 메뉴의 모든 항목이 실제 명령에 이어져 있어야 한다
        List<string> badMenu = new List<string>();
        Action<ToolStripItemCollection> walk = null;
        walk = delegate(ToolStripItemCollection col)
        {
            foreach (ToolStripItem it in col)
            {
                ToolStripMenuItem mi = it as ToolStripMenuItem; if (mi == null) continue;
                MenuTag tag = mi.Tag as MenuTag;
                if (tag != null && !Cmds.ContainsKey(tag.Cmd)) badMenu.Add(mi.Text + "→" + tag.Cmd);
                walk(mi.DropDownItems);
            }
        };
        walk(MainMenuStrip.Items);
        Chk("메뉴 항목이 모두 실제 명령에 이어짐", badMenu.Count == 0, string.Join(" ", badMenu.ToArray()));

        // 오류 기록 창
        seen = WithDialog(delegate { Run("errLog"); }, delegate(Form f) { DlgShot(f, "d5-errlog"); });
        Chk("오류 기록 창이 뜸", seen);
        // 폴더에서 찾기 창
        string dir = Path.Combine(stDir, "fif"); Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "a.txt"), "needle 하나\r\n둘째 needle", new UTF8Encoding(false));
        File.WriteAllBytes(Path.Combine(dir, "b.txt"), Encoding.GetEncoding(949).GetBytes("한글 needle 셋"));
        File.WriteAllBytes(Path.Combine(dir, "bin.dat"), new byte[] { 0, 1, 2, (byte)'n', (byte)'e', (byte)'e', (byte)'d', (byte)'l', (byte)'e', 0, 0 });
        SetRoot(dir); Application.DoEvents();
        seen = WithDialog(delegate { Run("findInFiles"); }, delegate(Form f)
        {
            fit = FitsInside(f); DlgShot(f, "d6-findinfiles");
            All(f).OfType<TextBox>().OrderBy(x => x.Top).First().Text = "needle";
            f.AcceptButton.PerformClick();
        });
        WaitFor(() => !resultsTitle.Text.StartsWith("찾는 중"), 8000);
        Chk("폴더에서 찾기 창 → 결과 3건 (이진 파일 제외, CP949 포함)", seen && hits.Count == 3, hits.Count + " / " + resultsTitle.Text);
        Chk("폴더에서 찾기 창: 글자가 잘리지 않음", fit);
        Run("closeResults");
        // 수정한 탭을 닫을 때 묻는 창: 취소하면 탭이 남는다
        d = TDoc("x"); TypeText(d.Sci, "수정");
        int n0 = Docs.Count; nativeClosed = false;
        stAsk = true;
        seen = WithDialog(delegate { CloseDoc(d, true); }, delegate(Form f) { DlgShot(f, "d7-closeask"); f.DialogResult = DialogResult.Cancel; f.Close(); });
        stAsk = false;
        Chk("수정한 탭 닫기: 묻는 창이 뜨고, 취소하면 탭과 글이 남음", seen && Docs.Count == n0 && Docs.Contains(d) && d.Text == "수정x", "seen=" + seen + " tabs " + Docs.Count + "/" + n0);
        if (Docs.Contains(d)) CloseDoc(d, false);
    }

    // ---------- 끌어다 놓기 ----------
    void T_Drop()
    {
        Section("파일 끌어다 놓기");
        string a = TFile("drop1.txt", "하나"), b = TFile("drop 둘.csv", "x,y\r\n1,2\r\n");
        string folder = Path.Combine(stDir, "dropdir"); Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "in.txt"), "안");
        int n0 = Docs.Count;
        DataObject data = new DataObject(DataFormats.FileDrop, new[] { a, b });
        DragEventArgs e = new DragEventArgs(data, 0, 0, 0, DragDropEffects.Copy, DragDropEffects.None);
        OnDragEnter(e);
        Chk("파일을 끌어 오면 복사 표시", e.Effect == DragDropEffects.Copy);
        OnDragDrop(e); Application.DoEvents();
        Chk("파일 2개를 놓으면 둘 다 열림", Docs.Any(x => x.Path == a) && Docs.Any(x => x.Path == b), Docs.Count + "/" + n0);
        int n1 = Docs.Count;
        OnDragDrop(e); Application.DoEvents();
        Chk("같은 파일을 다시 놓아도 탭이 늘지 않음", Docs.Count == n1);
        int lb = Log.Count;
        OnDragDrop(new DragEventArgs(new DataObject(DataFormats.FileDrop, new[] { folder }), 0, 0, 0, DragDropEffects.Copy, DragDropEffects.None)); Application.DoEvents();
        Chk("폴더를 놓으면 탐색기에 열림 (오류 없음)", Log.Count == lb && string.Equals(S.root, folder, StringComparison.OrdinalIgnoreCase), S.root);
        OnDragDrop(new DragEventArgs(new DataObject(DataFormats.FileDrop, new[] { Path.Combine(stDir, "없는 파일.txt") }), 0, 0, 0, DragDropEffects.Copy, DragDropEffects.None)); Application.DoEvents();
        OnDragDrop(new DragEventArgs(new DataObject(DataFormats.Text, "글자"), 0, 0, 0, DragDropEffects.Copy, DragDropEffects.None)); Application.DoEvents();
        Chk("없는 파일·글자 놓기: 죽지 않음", true);
        TrimLog(lb);
        foreach (Doc x in Docs.Where(x => x.Path == a || x.Path == b).ToList()) CloseDoc(x, false);
    }

    // ---------- 무작위: 편집 명령 ----------
    static readonly string[] LineCmds = { "dupLine", "delLine", "lineBelow", "lineAbove", "moveUp", "moveDown", "toggleComment", "trimLeading", "trimTrailing", "trimBoth", "tabsToSpaces",
        "upper", "lower", "sortAsc", "sortDesc", "dedupe", "removeBlank" };
    static readonly string[] ConvCmds = { "b64Enc", "b64Dec", "urlEnc", "urlDec", "htmlEsc", "htmlUnesc", "uniEsc", "uniUnesc", "jsonStr", "jsonUnstr", "epochDate",
        "fmtAbap", "fmtSql", "fmtXml", "xmlMinify", "jsonFormat", "jsonMinify", "jsonSort", "autoFormat" };

    void T_FuzzCommands()
    {
        string[] langs = { "text", "abap", "sql", "javascript", "json", "html", "python", "csv", "markdown" };
        int fails = 0, changed = 0, ran = 0;
        Doc d = TDoc("");
        Scintilla s = d.Sci;
        for (int i = 0; i < fuzzN * 4 && fails < 8; i++)
        {
            string eol = rnd.Next(4) == 0 ? "\n" : "\r\n";
            d.Eol = eol; s.EolMode = eol == "\n" ? Eol.Lf : Eol.CrLf;
            string text = RandText(eol);
            s.Text = text; s.EmptyUndoBuffer();
            SetLang(d, langs[rnd.Next(langs.Length)]);
            RandSelect(s);
            bool line = rnd.Next(3) != 0;
            string cmd = line ? LineCmds[rnd.Next(LineCmds.Length)] : ConvCmds[rnd.Next(ConvCmds.Length)];
            string selInfo = s.Selections.Count + "개 선택 " + s.SelectionStart + "~" + s.SelectionEnd;
            int lb = Log.Count;
            Run(cmd); Application.DoEvents(); ran++;
            string after = s.Text;
            string why = null;
            if (Log.Count > lb) { why = "오류 기록: " + Log.Items[Log.Items.Count - 1].Where + " " + Log.Items[Log.Items.Count - 1].Msg; TrimLog(lb); }
            else if (!ValidUtf16(after)) why = "깨진 글자(반쪽 대리 쌍)";
            else if (line && !EolConsistent(after, eol)) why = "줄바꿈이 섞임";
            else if (after != text)
            {
                changed++;
                s.Undo();
                if (s.Text != text) why = "실행 취소 한 번으로 돌아오지 않음 → [" + Vis(Short(s.Text)) + "]";
                else if (s.CanUndo) why = "실행 취소 단계가 남음";
                else { s.Redo(); if (s.Text != after) why = "다시 실행이 다름"; }
            }
            else if (s.CanUndo && s.Modified && cmd != "moveUp" && cmd != "moveDown") why = "글은 같은데 수정됨으로 바뀜";      // 줄 이동은 똑같은 줄끼리 자리를 바꾼 것일 수 있다
            if (why != null)
            {
                fails++;
                Chk("무작위 명령 #" + i + " " + cmd + " (" + d.Lang + ", " + (eol == "\n" ? "LF" : "CRLF") + ", " + selInfo + ")", false, why + "  입력 [" + Vis(Short(text)) + "]  결과 [" + Vis(Short(after)) + "]");
            }
        }
        Chk("무작위 편집 명령 " + ran + "회 (글이 바뀐 것 " + changed + "회): 오류 없음·글자 안 깨짐·줄바꿈 유지·실행 취소 한 번에 복귀", fails == 0);
        CloseDoc(d, false);
    }

    // ---------- 무작위: 키 입력 ----------
    void T_FuzzKeys()
    {
        Keys[] keys = { Keys.Enter, Keys.Back, Keys.Delete, Keys.Left, Keys.Right, Keys.Up, Keys.Down, Keys.Home, Keys.End, Keys.Tab, Keys.Shift | Keys.Tab,
            Keys.Shift | Keys.Left, Keys.Shift | Keys.Right, Keys.Shift | Keys.Down, Keys.Shift | Keys.Up, Keys.Shift | Keys.End, Keys.Shift | Keys.Home, Keys.Control | Keys.Left, Keys.Control | Keys.Right,
            Keys.Control | Keys.Back, Keys.Control | Keys.Delete, Keys.Control | Keys.D, Keys.Control | Keys.A, Keys.Alt | Keys.Shift | Keys.Down, Keys.Alt | Keys.Shift | Keys.Up, Keys.Alt | Keys.Shift | Keys.Right,
            Keys.Control | Keys.Home, Keys.Control | Keys.End, Keys.Control | Keys.Shift | Keys.End, Keys.Alt | Keys.Up, Keys.Alt | Keys.Down, Keys.Control | Keys.Z, Keys.Control | Keys.Y, Keys.Escape,
            Keys.Control | Keys.OemQuestion, Keys.Control | Keys.Shift | Keys.K, Keys.Control | Keys.Enter };
        string chars = "abc 가나다(){}[]\"'<>.,;:=+-*/\\#%\t😀";
        int fails = 0, rounds = Math.Max(4, fuzzN / 10), total = 0;
        string[] langs = { "text", "abap", "javascript", "html", "python" };
        for (int r = 0; r < rounds && fails < 5; r++)
        {
            Doc d = TDoc(RandText("\r\n", 8));
            SetLang(d, langs[rnd.Next(langs.Length)]);
            Scintilla s = d.Sci;
            string start = s.Text;
            s.EmptyUndoBuffer();
            StringBuilder trace = new StringBuilder();
            int lb = Log.Count;
            string why = null;
            for (int i = 0; i < 120 && why == null; i++)
            {
                total++;
                if (rnd.Next(3) == 0)
                {
                    Keys k = keys[rnd.Next(keys.Length)];
                    if (k == (Keys.Control | Keys.Z) || k == (Keys.Control | Keys.Y)) { if (rnd.Next(4) != 0) continue; }
                    trace.Append("<" + k + ">");
                    Key(s, k);
                }
                else
                {
                    int cp = char.ConvertToUtf32(chars, NextCharIndex(chars));
                    string c = char.ConvertFromUtf32(cp);
                    trace.Append(c);
                    if (c.Length == 1) TypeText(s, c); else { SendMsg(s.Handle, 0x0102, new IntPtr(c[0]), IntPtr.Zero); SendMsg(s.Handle, 0x0102, new IntPtr(c[1]), IntPtr.Zero); Application.DoEvents(); }
                }
                if (s.AutoCActive && rnd.Next(2) == 0) s.AutoCCancel();
                if (Log.Count > lb) { why = "오류 기록: " + Log.Items[Log.Items.Count - 1].Where + " " + Log.Items[Log.Items.Count - 1].Msg; TrimLog(lb); }
                else if (!ValidUtf16(s.Text) || s.Text.IndexOf('\uFFFD') >= 0 || s.TextLength != s.Text.Length) why = "깨진 글자 [" + Vis(Short(s.Text)) + "]";
                else if (!EolConsistent(s.Text, "\r\n")) why = "줄바꿈이 섞임";
                else if (s.CurrentPosition < 0 || s.CurrentPosition > s.TextLength) why = "커서가 문서 밖 (" + s.CurrentPosition + "/" + s.TextLength + "/" + s.Text.Length + ", 선택 " + s.Selections.Count + ") [" + Vis(Short(s.Text)) + "]";
            }
            if (why == null)
            {
                string end = s.Text;
                int guard = 0;
                while (s.CanUndo && guard++ < 5000) s.Undo();
                if (s.Text != start) why = "끝까지 실행 취소해도 처음 글이 아님";
                else { guard = 0; while (s.CanRedo && guard++ < 5000) s.Redo(); if (s.Text != end) why = "끝까지 다시 실행해도 마지막 글이 아님"; }
            }
            if (why != null) { fails++; Chk("무작위 키 입력 회차 " + r, false, why + "  처음 [" + Vis(Short(start)) + "]  입력 " + Vis(Short(trace.ToString()))); }
            CloseDoc(d, false);
        }
        Chk("무작위 키 입력 " + total + "타 (" + rounds + "회차): 오류 없음·글자 안 깨짐·실행 취소/다시 실행 왕복 일치", fails == 0);
    }
    int NextCharIndex(string chars)
    {
        int i = rnd.Next(chars.Length);
        if (char.IsLowSurrogate(chars[i])) i--;
        return i;
    }

    // ---------- 무작위: 찾기·바꾸기 ----------
    void T_FuzzFind()
    {
        string[] lits = { "a", "가", "ab", "  ", "\t", ".", "a.b", "(", "*", "foo", "나다", "😀", "x", "E", "e", " ", "$", "^", "\\", "가나다", "1" };
        string[] res = { @"\d+", @"[가-힣]+", @"\s+$", @"^\s+", @"(\w+)=(\w+)", @"a|b", @"\bfoo\b", @".", @"[^,]+", @"(a)(b)?", @"\w+", @"^", @"$", @"\b", @"x*", @"^$", @".*", @"\r?\n", @"(?=a)", @",\s*" };
        string[] reps = { "", "X", "한", "$1", "$2-$1", "[$0]", "$$", "\\n", "\\t", "$9", "a$", "$", "\\\\", "${1}", "$&" };
        int fails = 0, ran = 0;
        Doc d = TDoc("");
        Scintilla s = d.Sci;
        OpenFind(true);
        for (int i = 0; i < fuzzN * 2 && fails < 8; i++)
        {
            string eol = rnd.Next(3) == 0 ? "\n" : "\r\n";
            d.Eol = eol; s.EolMode = eol == "\n" ? Eol.Lf : Eol.CrLf;
            StringBuilder sb = new StringBuilder();
            int n = rnd.Next(0, 10);
            string[] words = { "foo", "Foo", "a", "b", "ab", "a.b", "가나다", "나다", "x=1", "k=v", "12", " ", "  ", "\t", ",", "😀", "E", "(", "*", "$", "^", "\\", "food", "" };
            for (int l = 0; l < n; l++) { int w = rnd.Next(0, 7); for (int k = 0; k < w; k++) sb.Append(words[rnd.Next(words.Length)]); if (l < n - 1 || rnd.Next(2) == 0) sb.Append(eol); }
            string text = sb.ToString();
            s.Text = text; s.EmptyUndoBuffer(); s.GotoPosition(0);
            bool re = rnd.Next(2) == 0, cs = rnd.Next(2) == 0, word = !re && rnd.Next(4) == 0;
            string q = re ? res[rnd.Next(res.Length)] : lits[rnd.Next(lits.Length)];
            string rep = reps[rnd.Next(reps.Length)];
            // 기준: LF 로 바꾼 글에서 .NET 정규식으로 직접 계산
            string lf = text.Replace("\r\n", "\n");
            string want = null; int wantCount = -1;
            try
            {
                string pat = re ? q : Regex.Escape(q);
                if (word) pat = @"(?<![A-Za-z0-9_\u00C0-\uFFFF])(?:" + pat + @")(?![A-Za-z0-9_\u00C0-\uFFFF])";     // 앱과 같은 "단어" 정의 (원본 JS 와 같다)
                Regex rx = new Regex(pat, RegexOptions.Multiline | (cs ? RegexOptions.None : RegexOptions.IgnoreCase));
                FindOptions fo = new FindOptions(); fo.Case = cs; fo.Word = word; fo.Re = re;
                int cnt = 0;
                string outLf = rx.Replace(lf, delegate(Match m)
                {
                    // 이모지 한 글자의 한가운데(대리 쌍 사이)에는 끼워 넣지 않는다
                    if (FindOptions.MidPair(lf, m.Index) || FindOptions.MidPair(lf, m.Index + m.Length)) return m.Value;
                    cnt++; return re ? fo.Replacement(m, rep) : rep;
                });
                want = outLf.Replace("\n", eol); wantCount = cnt;
            }
            catch (Exception) { continue; }
            int lb = Log.Count;
            Find(q, cs, word, re ? "regex" : "normal"); replaceInput.Text = rep; Application.DoEvents();
            Run("replaceAll"); Application.DoEvents(); ran++;
            string got = s.Text;
            string why = null;
            if (Log.Count > lb) { why = "오류 기록: " + Log.Items[Log.Items.Count - 1].Msg; TrimLog(lb); }
            else if (got != want) why = "결과가 기준과 다름  기대 [" + Vis(Short(want)) + "]  실제 [" + Vis(Short(got)) + "]";
            else if (got != text) { s.Undo(); if (s.Text != text) why = "실행 취소 한 번으로 돌아오지 않음"; }
            else if (s.Modified) why = "글은 같은데 수정됨으로 바뀜";
            if (why != null) { fails++; Chk("무작위 바꾸기 #" + i + " 찾기 [" + q + "] 바꿀 말 [" + rep + "] " + (re ? "정규식 " : "") + (cs ? "대소문자 " : "") + (word ? "단어 " : "") + (eol == "\n" ? "LF" : "CRLF"), false, why + "  글 [" + Vis(Short(text)) + "]"); }
        }
        Chk("무작위 모두 바꾸기 " + ran + "회: 따로 계산한 기준과 글자 하나까지 같음", fails == 0);
        // 다음 찾기로 끝까지 돌기: 일치 수만큼 돌고 제자리로, 멈추지 않는다
        int fails2 = 0, ran2 = 0;
        for (int i = 0; i < fuzzN && fails2 < 5; i++)
        {
            string text = RandText("\r\n", 10);
            s.Text = text; s.EmptyUndoBuffer(); s.GotoPosition(0);
            bool re = rnd.Next(2) == 0;
            string q = re ? res[rnd.Next(res.Length)] : lits[rnd.Next(lits.Length)];
            Find(q, false, false, re ? "regex" : "normal"); Application.DoEvents();
            HashSet<int> seen = new HashSet<int>();
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            int steps = 0; bool loop = false;
            while (steps < 400)
            {
                FindStep(1); steps++;
                int key = s.SelectionStart * 100003 + s.SelectionEnd;
                if (!seen.Add(key)) { loop = true; break; }
                if (s.SelectionStart == s.SelectionEnd && steps > 2) break;
            }
            ran2++;
            if (sw.ElapsedMilliseconds > 3000 || (!loop && steps >= 400)) { fails2++; Chk("무작위 다음 찾기 #" + i + " [" + q + "]", false, steps + "걸음 " + sw.ElapsedMilliseconds + "ms  글 [" + Vis(Short(text)) + "]"); }
            if (Log.Count > 0) { fails2++; Chk("무작위 다음 찾기 #" + i + " [" + q + "]", false, Log.Items[0].Msg); TrimLog(0); }
        }
        Chk("무작위 다음 찾기 " + ran2 + "회: 멈추지 않고 한 바퀴 돎", fails2 == 0);
        // 잘못된 정규식
        foreach (string bad in new[] { "(", "[a", "a{2,1}", "\\", "(?<n", "*a", "(?P<x>a)" })
        { Find(bad, mode: "regex"); Application.DoEvents(); Run("replaceAll"); Run("findAll"); FindStep(1); Application.DoEvents(); }
        Chk("잘못된 정규식 7가지: 죽지 않고 오류 기록도 없음", Log.Count == 0, Log.Count > 0 ? Log.Items[0].Msg : "");
        TrimLog(0);
        // 오래 걸리는 정규식이 창을 얼리지 않는지
        s.Text = new string('a', 40) + "!";
        Find("zz", mode: "regex"); Application.DoEvents();
        System.Diagnostics.Stopwatch sw2 = System.Diagnostics.Stopwatch.StartNew();
        findInput.Text = @"(a+)+$"; Application.DoEvents();
        long first = sw2.ElapsedMilliseconds;
        FindStep(1); Run("findAll"); Run("replaceAll"); FindStep(-1); RefreshFindMarks(); Application.DoEvents();
        Chk("끝나지 않는 정규식 (a+)+$ : 한 번만 기다리고(" + first + "ms) 그 뒤 다섯 번은 바로 알림 (" + (sw2.ElapsedMilliseconds - first) + "ms)", first < 3500 && sw2.ElapsedMilliseconds - first < 500 && findCount.Text.Contains("오래"), findCount.Text);
        TrimLog(0);
        Run("closeResults"); CloseFind();
        CloseDoc(d, false);
    }

    // ---------- 무작위: 파일 저장·열기 왕복 ----------
    void T_FuzzFiles()
    {
        string[] encs = { "utf-8", "utf-8-bom", "utf-16le", "utf-16be", "euc-kr" };
        int fails = 0, ran = 0;
        for (int i = 0; i < Math.Max(20, fuzzN / 3) && fails < 6; i++)
        {
            string eol = rnd.Next(2) == 0 ? "\n" : "\r\n";
            string enc = encs[rnd.Next(encs.Length)];
            string text = RandText(eol, 12);
            if (enc == "euc-kr")
            {
                // 그 인코딩으로 쓸 수 있는 글자만
                Encoding e949 = Encoding.GetEncoding(949, new EncoderReplacementFallback(""), new DecoderReplacementFallback(""));
                text = e949.GetString(e949.GetBytes(text));
                if (!text.Any(c => c >= 0xAC00)) text += "가";      // 영문만 있으면 UTF-8 로 읽힌다 (같은 바이트)
            }
            int bad;
            byte[] bytes = FileIO.Encode(text, enc, out bad);
            string p = TFile("fz" + i + ".txt", bytes);
            Doc d = OpenPath(p, true);
            string why = null;
            if (d == null) why = "못 엶";
            else
            {
                string wantEol = FileIO.DetectEol(text);
                if (d.Text != FileIO.NormalizeEol(text, wantEol)) why = "연 글이 다름 [" + Vis(Short(d.Text)) + "]";
                else if (enc != "utf-8" && d.Enc != enc && !(enc == "euc-kr" && d.Enc == "utf-8")) why = "인코딩을 " + d.Enc + " 로 봄";
                else if (d.Dirty) why = "열자마자 수정됨";
                else
                {
                    string add = "끝" + i;
                    d.Sci.GotoPosition(d.Sci.TextLength); TypeText(d.Sci, add);
                    string full = d.Text;
                    bool tr = S.trimSave, fn = S.finalNl; S.trimSave = false; S.finalNl = false;
                    bool ok = Save(d);
                    S.trimSave = tr; S.finalNl = fn;
                    string e2; string back = FileIO.Decode(File.ReadAllBytes(p), out e2);
                    if (!ok) why = "저장 실패";
                    else if (back != full) why = "저장한 글이 다름 [" + Vis(Short(back)) + "] 기대 [" + Vis(Short(full)) + "]";
                    else if (e2 != d.Enc) why = "저장한 인코딩이 " + e2 + " (문서는 " + d.Enc + ")";
                }
                CloseDoc(d, false);
            }
            ran++;
            if (why != null) { fails++; Chk("무작위 파일 #" + i + " " + enc + " " + (eol == "\n" ? "LF" : "CRLF"), false, why + "  글 [" + Vis(Short(text)) + "]"); }
        }
        Chk("무작위 파일 " + ran + "개 (인코딩 5종 × 줄바꿈 2종): 열기 → 고치기 → 저장 → 다시 읽기가 글자 하나까지 같음", fails == 0);
    }

    // ---------- 무작위: CSV 표 ----------
    void T_FuzzCsv()
    {
        string[] cells = { "", "a", "가나", "1,2", "따\"옴표", " 앞뒤 ", "줄\n바꿈", "😀", "0012", "=1+1", "a;b", "탭\t", "\"", ",", "끝" };
        int fails = 0, ran = 0;
        for (int i = 0; i < Math.Max(15, fuzzN / 5) && fails < 5; i++)
        {
            string eol = rnd.Next(2) == 0 ? "\n" : "\r\n";
            int rows = rnd.Next(1, 8), cols = rnd.Next(1, 6);
            StringBuilder sb = new StringBuilder();
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    string v = cells[rnd.Next(cells.Length)].Replace("\n", eol);
                    if (c > 0) sb.Append(',');
                    bool q = v.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 || rnd.Next(5) == 0;
                    sb.Append(q ? "\"" + v.Replace("\"", "\"\"") + "\"" : v);
                }
                if (r < rows - 1 || rnd.Next(2) == 0) sb.Append(eol);
            }
            string text = sb.ToString();
            Doc d = TDoc(text, "f" + i + ".csv"); SetLang(d, "csv");
            d.Eol = eol; d.Sci.EolMode = eol == "\n" ? Eol.Lf : Eol.CrLf; d.Sci.Text = text; d.Sci.EmptyUndoBuffer(); d.Sci.SetSavePoint();
            int lb = Log.Count;
            Run("toggleGrid"); Application.DoEvents();
            bool on = d.GridOn;
            Run("toggleGrid"); Application.DoEvents();
            ran++;
            string why = null;
            if (Log.Count > lb) { why = "오류 기록: " + Log.Items[Log.Items.Count - 1].Msg; TrimLog(lb); }
            else if (!on) why = "표가 켜지지 않음";
            else if (d.Text != text) why = "표를 켰다 끄기만 했는데 글이 바뀜 → [" + Vis(Short(d.Text)) + "]";
            else if (d.Dirty) why = "표를 켰다 끄기만 했는데 수정됨 표시";
            if (why != null) { fails++; Chk("무작위 CSV #" + i, false, why + "  글 [" + Vis(Short(text)) + "]"); }
            CloseDoc(d, false);
        }
        Chk("무작위 CSV " + ran + "개: 표를 켰다 꺼도 글이 한 글자도 안 바뀌고 수정됨도 안 됨", fails == 0);
    }

    // ---------- 재검증에서 찾아 고친 것들: 다시 생기지 않게 하나씩 ----------
    void T_Fixes()
    {
        Section("재검증에서 고친 것");
        Doc d = TDoc("a\r\n\r\nb\r\n\r\n\r\nc");
        Scintilla s = d.Sci;
        OpenFind(true);
        Find(@"\r?\n", mode: "regex"); replaceInput.Text = "X"; Run("replaceAll");
        Eq(@"정규식 \r?\n : 빈 줄이 이어져도 줄바꿈을 하나씩 다 바꿈", d.Text, "aXXbXXXc");
        s.Undo();
        Find(@"\r\n\r\n", mode: "regex"); Run("replaceAll");
        Eq(@"정규식 \r\n\r\n", d.Text, "aXbX\r\nc");
        s.Undo();
        Find(@"[\r\n]+", mode: "regex"); Run("replaceAll");
        Eq(@"정규식 [\r\n]+", d.Text, "aXbXc");
        s.Undo();
        s.Text = "C:\\reports\\r1 과 줄\r\n끝";
        Find(@"C:\\reports", mode: "regex"); Application.DoEvents();
        Chk(@"정규식 C:\\reports : 역슬래시 뒤의 r 을 줄바꿈으로 바꾸지 않음", matches.Count == 1, matches.Count.ToString());
        // LF 문서에 CRLF 줄이 섞인 경우
        d.Eol = "\n"; s.EolMode = Eol.Lf;
        s.Text = "a\r\nb a\nc a\r\nd"; s.EmptyUndoBuffer();
        Find(@"a$", mode: "regex"); Application.DoEvents();
        Eq("LF 문서에 CRLF 줄이 섞여 있어도 줄 끝($)을 찾음", matches.Count, 3);
        replaceInput.Text = "X"; Run("replaceAll");
        Eq("모두 바꾸기가 손대지 않은 줄바꿈은 그대로 둠", d.Text, "X\r\nb X\nc X\r\nd");
        s.Undo();
        // 혼자 있는 \r (붙여넣은 글)
        s.Text = "a\rfoo\r\nb foo";
        Find("foo"); Run("findAll"); Application.DoEvents();
        Chk("혼자 있는 \\r 이 있어도 결과 목록의 줄·칸이 맞음", hits.Count == 2 && hits[1].Line == s.LineFromPosition(s.Text.LastIndexOf("foo")) && hits[1].Col == 2, hits.Count + ":" + (hits.Count > 1 ? hits[1].Line + "/" + hits[1].Col : ""));
        if (hits.Count == 2) { GoHit(1); Eq("그 결과로 가면 그 글이 선택됨", s.SelectedText, "foo"); }
        Run("closeResults");
        d.Eol = "\r\n"; s.EolMode = Eol.CrLf;
        // 북마크가 모두 바꾸기 뒤에도 남는다
        s.Text = "l1\r\nl2\r\nl3\r\nl4\r\nl5"; s.EmptyUndoBuffer();
        ToggleBookmarkAt(d, 1); ToggleBookmarkAt(d, 3);
        Find("l4"); replaceInput.Text = "L4"; Run("replaceAll");
        Chk("모두 바꾸기 뒤에도 북마크가 남음", Bookmarks(d).SequenceEqual(new[] { 1, 3 }), string.Join(",", Bookmarks(d).Select(x => x.ToString()).ToArray()));
        s.Text = "  l1  \r\nl2  \r\nl3"; ToggleBookmarkAt(d, 2); s.GotoPosition(0);
        Run("trimTrailing");
        Chk("끝 공백 삭제(문서 전체) 뒤에도 북마크가 남음", Bookmarks(d).Contains(2), string.Join(",", Bookmarks(d).Select(x => x.ToString()).ToArray()));
        Run("clearBookmarks");
        // 찾기 줄을 닫고 다른 탭에서 F3
        s.Text = "xxx foo xxx"; Find("foo"); Application.DoEvents(); CloseFind();
        Doc d2 = TDoc("1234567890 abc foo 끝");
        FindStep(1);
        Eq("찾기 줄을 닫고 다른 탭에서 F3: 그 탭의 글에서 찾음", d2.Sci.SelectedText, "foo");
        CloseFind(); CloseDoc(d2, false); Activate(d);
        // 선택한 낱말로 찾기를 열면 그 자리에 머문다
        s.Text = "foo\r\nfoo\r\nfoo\r\nfoo";
        s.SetSel(s.Lines[2].Position, s.Lines[2].Position + 3);
        findInput.Text = ""; OpenFind(false); Application.DoEvents();
        Eq("낱말을 선택하고 찾기를 열면 그 자리의 일치에 머묾", s.SelectionStart, s.Lines[2].Position);
        CloseFind();
        // 대문자·소문자: 선택이 없으면 커서가 놓인 낱말만
        s.Text = "Hello World\r\nFoo bar"; s.EmptyUndoBuffer(); s.GotoPosition(2);
        Run("upper"); Eq("선택 없이 대문자로: 커서의 낱말만", d.Text, "HELLO World\r\nFoo bar");
        s.Undo(); Eq("실행 취소 한 번", d.Text, "Hello World\r\nFoo bar");
        s.GotoPosition(5); Run("lower"); Eq("선택 없이 소문자로: 낱말 끝에 붙은 커서", d.Text, "hello World\r\nFoo bar");
        s.Text = "가 나"; s.EmptyUndoBuffer(); s.GotoPosition(1); Run("upper");
        Chk("바뀔 게 없으면 수정됨이 안 됨", !s.Modified && d.Text == "가 나");
        // 줄 정렬: 숫자는 크기대로, 대소문자 가리지 않음
        s.Text = "item10\r\nitem9\r\nItem2\r\nitem1"; s.GotoPosition(0);
        Run("sortAsc"); Eq("줄 정렬: item1, Item2, item9, item10", d.Text, "item1\r\nItem2\r\nitem9\r\nitem10");
        Run("sortDesc"); Eq("줄 정렬 내림차순", d.Text, "item10\r\nitem9\r\nItem2\r\nitem1");
        s.Text = "나\r\n가\r\n다\r\n10\r\n9\r\n007"; s.GotoPosition(0);
        Run("sortAsc"); Eq("줄 정렬: 숫자(크기대로) 다음에 한글", d.Text, "007\r\n9\r\n10\r\n가\r\n나\r\n다");
        // 줄 복제: 커서가 새 줄로
        s.Text = "첫 줄\r\n둘째"; s.EmptyUndoBuffer(); s.GotoPosition(2);
        Run("dupLine");
        Chk("줄 복제 뒤 커서가 새로 생긴 줄의 같은 칸으로", d.Text == "첫 줄\r\n첫 줄\r\n둘째" && s.CurrentLine == 1 && s.CurrentPosition - s.Lines[1].Position == 2, d.Text + " / 줄 " + s.CurrentLine);
        Run("dupLine"); Run("dupLine");
        Eq("이어서 누르면 계속 복제", d.Text, "첫 줄\r\n첫 줄\r\n첫 줄\r\n첫 줄\r\n둘째");
        // 열 편집: 폭이 있는 블록에서 짧은 줄
        s.Text = "abcdefghij\r\nab\r\nabcdefg\r\nabcdefghij"; s.EmptyUndoBuffer();
        s.RectangularSelectionAnchor = s.Lines[0].Position + 5; s.RectangularSelectionCaret = s.Lines[3].Position + 8; Application.DoEvents();
        Dialogs.ApplyColumn(d, false, "X", 0, 0, false);
        Eq("열 편집: 폭 있는 블록의 왼쪽 칸에 맞춰 넣음 (짧은 줄은 공백으로 채움)", d.Text, "abcdeXij\r\nab   X\r\nabcdeX\r\nabcdeXij");
        // 비교 화면이 열린 채로 편집 명령
        s.Text = "one\r\nTWO\r\n"; s.EmptyUndoBuffer();
        Doc o = TDoc("one\r\ntwo\r\n");
        StartCompare(d, o);
        Chk("비교 화면이 뜸", diffView != null);
        Activate(o); StartCompare(o, d);
        Run("delLine");
        Chk("비교 중에 편집 명령을 누르면 비교를 닫고 나서 실행", diffView == null);
        StartCompare(o, d);
        CloseDoc(d, false);
        Chk("비교 중인 탭을 닫으면 비교도 닫힘", diffView == null);
        CloseDoc(o, false);
        // JSON 선택 정리: 화면이 맨 위로 튀지 않는다
        StringBuilder big = new StringBuilder();
        for (int i = 0; i < 400; i++) big.Append("줄 ").Append(i).Append("\r\n");
        big.Append("{\"a\":1,\"b\":[1,2]}");
        d = TDoc(big.ToString()); s = d.Sci;
        int p0 = d.Text.IndexOf('{');
        s.GotoPosition(p0); s.ScrollCaret(); Application.DoEvents();
        s.SetSel(p0, s.TextLength);
        int fv = s.FirstVisibleLine;
        Run("jsonFormat"); Application.DoEvents();
        Chk("JSON 선택 정리 뒤 화면이 맨 위로 튀지 않음", fv > 100 && s.FirstVisibleLine > 100 && d.Text.Contains("\"b\": ["), fv + " → " + s.FirstVisibleLine);
        CloseDoc(d, false);
        // Shift+Tab 뒤에 Backspace: 한글이 깨지지 않는다 (무작위 키 검증이 찾아낸 것)
        d = TDoc("    가}가"); s = d.Sci;
        s.GotoPosition(s.TextLength);
        Key(s, Keys.Shift | Keys.Tab);
        Chk("선택 없이 Shift+Tab: 그 줄을 내어쓰고 커서는 글자 뒤에 그대로", d.Text == "가}가" && s.CurrentPosition == 3, Vis(d.Text) + " @" + s.CurrentPosition);
        Key(s, Keys.Shift | Keys.Tab); Key(s, Keys.Back);
        Eq("이어서 Backspace 를 눌러도 한글이 깨지지 않음", d.Text, "가}");
        CloseDoc(d, false);
        // 한 줄 안의 선택에서 Shift+Tab 뒤에 치기: 이모지가 깨지지 않는다
        d = TDoc("😀*':😀나가"); s = d.Sci;
        s.SetSel(7, 8);
        Key(s, Keys.Shift | Keys.Tab); TypeText(s, "😀");
        Chk("한 줄 안에서 선택하고 Shift+Tab 뒤에 쳐도 글자가 깨지지 않음", d.Text.IndexOf('\uFFFD') < 0 && ValidUtf16(d.Text) && s.TextLength == d.Text.Length, Vis(d.Text));
        s.Text = "\tA\r\n    B\r\n  C\r\nD"; s.EmptyUndoBuffer(); s.SetSel(1, s.Lines[2].Position + 1);
        Key(s, Keys.Shift | Keys.Tab);
        Eq("여러 줄을 선택하고 Shift+Tab: 줄마다 한 단계 내어쓰기", d.Text, "A\r\nB\r\nC\r\nD");
        s.Undo(); Eq("실행 취소 한 번", d.Text, "\tA\r\n    B\r\n  C\r\nD");
        CloseDoc(d, false);
        // 정규식 . 이 이모지를 반으로 가르지 않는다
        d = TDoc("a😀b"); s = d.Sci;
        OpenFind(true); Find(".", mode: "regex"); replaceInput.Text = "[$0]"; Run("replaceAll");
        Chk("정규식 . 로 모두 바꾸기: 이모지를 반으로 갈라 깨뜨리지 않음", d.Text.Contains("😀") && d.Text.IndexOf('\uFFFD') < 0 && d.Text.StartsWith("[a]") && d.Text.EndsWith("[b]"), Vis(d.Text));
        CloseFind(); CloseDoc(d, false);
        // 인코딩에 없는 글자 수: 이모지는 한 개로
        int bad; FileIO.Encode("가😀나", "euc-kr", out bad);
        Eq("EUC-KR 로 못 쓰는 이모지 하나는 한 글자로 셈", bad, 1);
        // 오류 기록에서 경로·파일 이름이 빠진다
        string m1 = Log.ScrubMsg("'C:\\Users\\홍길동\\문서\\은행 계정.txt' 파일은 다른 프로세스에서 사용 중이므로 액세스할 수 없습니다.");
        string m2 = Log.ScrubMsg("Could not find a part of the path C:\\Users\\hong\\secret\\a.txt and \\\\server\\share\\b.txt.");
        string m3 = Log.ScrubMsg("Access to the path \"D:\\data\\세팅.txt\" is denied.");
        Chk("오류 기록: 따옴표 안의 경로와 파일 이름을 뺌", !m1.Contains("홍길동") && !m1.Contains("계정") && m1.Contains("사용 중"), m1);
        Chk("오류 기록: 따옴표 없는 경로도 뺌", !m2.Contains("hong") && !m2.Contains("secret") && !m2.Contains("server"), m2);
        Chk("오류 기록: 큰따옴표 경로도 뺌", !m3.Contains("세팅") && !m3.Contains("data"), m3);
        int lc = Log.Count;
        try { File.ReadAllBytes(Path.Combine(stDir, "없는 폴더", "비밀 파일.txt")); } catch (Exception ex) { Log.Error("시험", ex); }
        string rpt = Dialogs.LogReport(this);
        Chk("실제 파일 오류를 기록해도 보고서에 경로·이름이 없음", Log.Count == lc + 1 && !rpt.Contains("비밀") && !rpt.Contains("없는 폴더") && !rpt.Contains(stDir), rpt.Length > 400 ? rpt.Substring(rpt.Length - 400) : rpt);
        TrimLog(lc);
        // 예전 버전으로 되돌리는 업데이트는 받기 전에 막는다
        string msg = "";
        try { Program.ApplyUpdate("1.0.0"); } catch (Exception ex) { msg = ex.Message; }
        Chk("지금보다 낮은 버전으로는 업데이트하지 않음", msg.Contains("새 버전이 아니"), msg);
        try { Program.ApplyUpdate(Program.Version); msg = ""; } catch (Exception ex) { msg = ex.Message; }
        Chk("같은 버전으로도 업데이트하지 않음", msg.Contains("새 버전이 아니"), msg);
        // 큰 폴더
        string bigDir = Path.Combine(stDir, "bigdir"); Directory.CreateDirectory(bigDir);
        for (int i = 0; i < 3600; i++) File.WriteAllBytes(Path.Combine(bigDir, "f" + i.ToString("0000") + ".txt"), new byte[0]);
        string oldRoot = S.root;
        System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
        SetRoot(bigDir); Application.DoEvents();
        Chk("파일 3,600개 폴더 열기: 3,000개까지만 보이고 안내 한 줄 (" + sw.ElapsedMilliseconds + "ms)", tree.Nodes.Count == 1 && tree.Nodes[0].Nodes.Count == 3001 && sw.ElapsedMilliseconds < 3000, tree.Nodes.Count > 0 ? tree.Nodes[0].Nodes.Count.ToString() : "0");
        if (oldRoot != "") SetRoot(oldRoot);
    }

    // ---------- 글을 잃지 않는지: 표 편집, 자동 저장, 임시 저장 실패, 깨진 파일 ----------
    void T_Safety()
    {
        Section("글을 잃지 않는지");
        bool tr0 = S.trimSave, fn0 = S.finalNl, as0 = S.autoSave; S.trimSave = false; S.finalNl = false; S.autoSave = false;
        // 표에서 칸을 치는 도중에 1초 임시 저장이 돌아도 입력이 끊기지 않는다
        string pc = TFile("grid-typing.csv", "a,b\r\n1,2\r\n");
        Doc d = OpenPath(pc, true);
        Run("toggleGrid");
        Chk("표가 켜짐, 아직 수정 안 됨", d.GridOn && !d.Dirty);
        d.Grid.SetCurrentCell(1, 1); d.Grid.BeginEdit(""); d.Grid.EditText = "he";
        SaveSession(false); SnapshotTick(); Application.DoEvents();
        Chk("칸을 치는 중에 임시 저장이 돌아도 칸 편집이 끝나지 않음", d.Grid.IsEditing && d.Grid.EditText == "he");
        Chk("치는 중인 글도 임시 저장에 들어감", File.Exists(SnapFile(d.Id)) && File.ReadAllText(SnapFile(d.Id)).Contains("1,he"), File.Exists(SnapFile(d.Id)) ? File.ReadAllText(SnapFile(d.Id)) : "(없음)");
        d.Grid.EditText = "hello";
        Chk("칸을 치는 중이면 수정됨으로 봄 (닫을 때 묻는다)", d.Dirty);
        // 그 상태로 닫으려 하면 묻는다 → 취소
        stAsk = true; nativeClosed = false;
        bool asked = WithDialog(delegate { CloseDoc(d, true); }, delegate(Form f) { f.Close(); });
        stAsk = false;
        Chk("칸을 치던 탭을 닫으면 저장할지 묻고, 취소하면 글이 남음", asked && Docs.Contains(d) && d.Text.Contains("1,hello"), "asked=" + asked + " " + Vis(d.Text));
        // 표를 켠 채 저장: 문서의 줄바꿈(CRLF)으로 쓴다
        Chk("표를 켠 채 저장", Save(d) && !d.Dirty);
        Eq("표를 켠 채 저장한 파일: 줄바꿈 CRLF 유지, 고친 칸 반영", File.ReadAllText(pc, Encoding.UTF8), "a,b\r\n1,hello\r\n");
        // 표에서 고쳤다가 표의 실행 취소로 되돌리면 수정됨이 풀린다
        d.Grid.SetCell(0, 0, "zz");
        Chk("표에서 고치면 수정됨", d.Dirty);
        d.Grid.Undo();
        Chk("표에서 되돌리면 수정됨이 풀림", !d.Dirty, "touched=" + d.GridTouched);
        // 표에서 줄바꿈을 LF 로 바꾸고 저장
        d.Grid.SetCell(0, 0, "A"); ToggleEol();
        Chk("표를 켠 채 줄바꿈을 바꾸고 저장", Save(d));
        Eq("LF 로 저장됨", File.ReadAllText(pc, Encoding.UTF8), "A,b\n1,hello\n");
        Run("toggleGrid");
        Chk("표를 끄면 편집기 글이 파일과 같고 수정 안 됨", d.Sci.Text == "A,b\n1,hello\n" && !d.Dirty, Vis(d.Sci.Text));
        CloseDoc(d, false);
        // 저장 옵션(마지막 줄바꿈 넣기)이 표를 켠 채로도 파일·편집기·표에 똑같이 적용
        string pn = TFile("grid-finalnl.csv", "a,b\n1,2");
        d = OpenPath(pn, true); Run("toggleGrid");
        d.Grid.SetCell(1, 1, "끝");
        S.finalNl = true;
        Chk("표를 켠 채 저장 옵션(마지막 줄바꿈) 적용", Save(d) && !d.Dirty && File.ReadAllText(pn, Encoding.UTF8) == "a,b\n1,끝\n" && d.Sci.Text == "a,b\n1,끝\n", Vis(File.ReadAllText(pn, Encoding.UTF8)) + " dirty=" + d.Dirty);
        S.finalNl = false;
        Run("toggleGrid");
        Chk("그 뒤 표를 꺼도 수정됨이 되지 않음", !d.Dirty && d.Sci.Text == "a,b\n1,끝\n", Vis(d.Sci.Text));
        CloseDoc(d, false);

        // 자동 저장: 묻는 창을 띄우지 않고, 애매하면 쓰지 않는다
        S.autoSave = true;
        string pe = TFile("auto-euckr.txt", Encoding.GetEncoding(949).GetBytes("한글 문서"));
        d = OpenPath(pe, true);
        d.Sci.GotoPosition(d.Sci.TextLength); d.Sci.AddText("😀");
        byte[] before = File.ReadAllBytes(pe);
        stAsk = true; nativeClosed = false;
        bool popped = WithDialog(delegate { SnapshotTick(); SnapshotTick(); }, delegate(Form f) { f.Close(); });
        stAsk = false;
        Chk("자동 저장: 인코딩에 없는 글자가 있으면 창을 띄우지 않고 파일도 건드리지 않음", !popped && File.ReadAllBytes(pe).SequenceEqual(before) && d.Dirty, "popped=" + popped);
        Chk("그 글은 임시 저장에 남아 있음", File.Exists(SnapFile(d.Id)) && File.ReadAllText(SnapFile(d.Id)).Contains("😀"));
        CloseDoc(d, false);
        string pa = TFile("auto-trim.txt", "x");
        d = OpenPath(pa, true);
        S.trimSave = true;
        d.Sci.GotoPosition(1); TypeText(d.Sci, " y ");
        SnapshotTick(); Application.DoEvents();
        Chk("자동 저장: 치고 있는 글의 끝 공백을 지우지 않음", d.Text == "x y " && File.ReadAllText(pa) == "x y ", Vis(d.Text) + " / " + Vis(File.ReadAllText(pa)));
        S.trimSave = false;
        // 바깥에서 바뀐 파일은 자동 저장으로 덮어쓰지 않는다
        System.Threading.Thread.Sleep(30);
        File.WriteAllText(pa, "다른 프로그램이 쓴 내용"); File.SetLastWriteTimeUtc(pa, DateTime.UtcNow.AddSeconds(5));
        TypeText(d.Sci, "z");
        OnActivated(EventArgs.Empty);      // 검증 중에 창이 다시 활성화돼도 바깥 변경 확인이 끼어들지 않는다
        SnapshotTick(); Application.DoEvents();
        Eq("자동 저장: 다른 프로그램이 바꾼 파일은 덮어쓰지 않음", File.ReadAllText(pa), "다른 프로그램이 쓴 내용");
        S.autoSave = false;
        // 손으로 저장할 때는 묻는다: 아니요 → 그대로
        stAnswer = DialogResult.No;
        Chk("저장: 다른 프로그램이 바꾼 파일이면 묻고, 아니요면 덮어쓰지 않음", !Save(d) && File.ReadAllText(pa) == "다른 프로그램이 쓴 내용" && d.Dirty);
        stAnswer = DialogResult.Yes;
        Chk("예 → 덮어씀", Save(d) && File.ReadAllText(pa) == "x y z" && !d.Dirty, Vis(File.ReadAllText(pa)));
        stAnswer = DialogResult.None;
        // 저장한 뒤 폴더에 임시 파일이 남지 않는다
        Chk("저장 뒤 폴더에 임시 파일이 남지 않음", Directory.GetFiles(stDir, "*.~wp*").Length == 0 && Directory.GetFiles(stDir, "*.tmp").Length == 0);
        CloseDoc(d, false);

        // 깨진 바이트가 든 UTF-8 파일: 다른 인코딩으로 잘못 읽지 않고, 알리고, 저장 전에 묻는다
        byte[] good = new UTF8Encoding(false).GetBytes("한글 UTF-8 문서 가나다라마바사");
        byte[] brokenBytes = good.Concat(new byte[] { 0xFF }).Concat(new UTF8Encoding(false).GetBytes(" 뒤쪽")).ToArray();
        string pbk = TFile("broken-utf8.txt", brokenBytes);
        d = OpenPath(pbk, true);
        Chk("깨진 바이트 하나가 든 UTF-8 파일: UTF-8 로 읽고 깨졌다고 표시", d != null && d.Enc == "utf-8" && d.Lossy && d.Text.StartsWith("한글 UTF-8 문서") && d.Text.Contains("\uFFFD"), d == null ? "못 엶" : d.Enc + " lossy=" + d.Lossy + " " + d.Text);
        if (d != null)
        {
            d.Sci.GotoPosition(0); TypeText(d.Sci, "!");
            stAnswer = DialogResult.No;
            Chk("그 파일을 저장하려 하면 묻고, 아니요면 원본 바이트 그대로", !Save(d) && File.ReadAllBytes(pbk).SequenceEqual(brokenBytes));
            S.autoSave = true; SnapshotTick(); S.autoSave = false;
            Chk("자동 저장도 그 파일은 건드리지 않음", File.ReadAllBytes(pbk).SequenceEqual(brokenBytes));
            stAnswer = DialogResult.None;
            CloseDoc(d, false);
        }
        string enc; bool lossy;
        FileIO.Decode(Encoding.GetEncoding(949).GetBytes("완성형 한글 문서입니다"), out enc, out lossy);
        Chk("멀쩡한 CP949 파일은 그대로 EUC-KR, 깨짐 표시 없음", enc == "euc-kr" && !lossy);
        string t16 = FileIO.Decode(new byte[] { 0xFE, 0xFF }.Concat(Encoding.BigEndianUnicode.GetBytes("빅 엔디언 😀")).ToArray(), out enc, out lossy);
        Chk("UTF-16 BE 파일: 읽고, 같은 인코딩으로 다시 씀", enc == "utf-16be" && t16 == "빅 엔디언 😀" && FileIO.Encode(t16, enc, out bad0)[0] == 0xFE);

        // 임시 저장을 쓸 수 없을 때: 조용히 닫지 않는다
        d = TDoc("저장 안 한 중요한 글");
        TypeText(d.Sci, "!");
        string blocker = Path.Combine(stDir, "session-blocker");
        File.WriteAllText(blocker, "폴더가 있어야 할 자리에 파일");
        stSessionDir = Path.Combine(blocker, "session");
        int lb = Log.Count;
        Chk("임시 저장을 쓸 수 없으면 실패로 돌려줌", !SaveSession(false));
        stAnswer = DialogResult.No;
        FormClosingEventArgs ce = new FormClosingEventArgs(CloseReason.UserClosing, false);
        OnClosingForm(this, ce);
        Chk("그 상태로 닫으려 하면 묻고, 아니요면 닫지 않음", ce.Cancel);
        stAnswer = DialogResult.None;
        stSessionDir = null;
        TrimLog(lb);
        Chk("다시 쓸 수 있게 되면 임시 저장됨", SaveSession(false) && File.ReadAllText(SnapFile(d.Id)).Contains("중요한 글"));
        CloseDoc(d, false);
        S.trimSave = tr0; S.finalNl = fn0; S.autoSave = as0;
    }
    int bad0;
}
