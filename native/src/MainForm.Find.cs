// 찾기·바꾸기 막대, 찾기 결과 목록, 폴더에서 찾기
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using ScintillaNET;

// 찾기용 글: 줄바꿈을 \n 하나로 맞춘 사본과, 그 위치를 편집기 위치로 바꾸는 표
public class FindText
{
    public string Lf;           // \n 줄바꿈으로 맞춘 글
    public bool Crlf;
    int[] starts;               // Lf 에서 각 줄이 시작하는 위치
    int[] real;                 // 편집기 글에서 각 줄이 시작하는 위치 (\r\n 과 \n 이 섞여 있어도 맞는다)
    public int Stamp;

    public FindText(string text, bool crlf)
    {
        Crlf = text.IndexOf('\r') >= 0;      // LF 문서에 \r\n 줄이 섞여 있어도(붙여넣기 등) 줄 끝을 맞게 본다
        Lf = Crlf ? text.Replace("\r\n", "\n") : text;
        List<int> st = new List<int>();
        st.Add(0);
        for (int i = Lf.IndexOf('\n'); i >= 0; i = Lf.IndexOf('\n', i + 1)) st.Add(i + 1);
        starts = st.ToArray();
        if (Crlf)
        {
            real = new int[starts.Length];
            int k = 1;
            for (int i = text.IndexOf('\n'); i >= 0 && k < real.Length; i = text.IndexOf('\n', i + 1)) real[k++] = i + 1;
        }
    }

    public int LineOf(int lfPos)
    {
        int lo = 0, hi = starts.Length - 1;
        while (lo < hi) { int mid = (lo + hi + 1) / 2; if (starts[mid] <= lfPos) lo = mid; else hi = mid - 1; }
        return lo;
    }
    public int LineStart(int line) { return starts[line]; }
    public int LineCount { get { return starts.Length; } }
    public int ToReal(int lfPos)
    {
        if (!Crlf) return lfPos;
        int l = LineOf(lfPos);
        return real[l] + (lfPos - starts[l]);
    }
    public int ToLf(int realPos)
    {
        if (!Crlf) return realPos;
        int lo = 0, hi = real.Length - 1;
        while (lo < hi) { int mid = (lo + hi + 1) / 2; if (real[mid] <= realPos) lo = mid; else hi = mid - 1; }
        int len = (lo + 1 < starts.Length ? starts[lo + 1] - 1 : Lf.Length) - starts[lo];
        return starts[lo] + Math.Min(realPos - real[lo], len);
    }
    public string LineText(int line)
    {
        int a = starts[line], b = line + 1 < starts.Length ? starts[line + 1] - 1 : Lf.Length;
        return Lf.Substring(a, b - a);
    }
}

public class FindOptions
{
    public bool Case, Word, Ext, Re;

    // 확장 모드: \n \r \t \0 \\ \xHH \uHHHH (줄바꿈은 \n 하나로 다룬다)
    public static string UnescExt(string s)
    {
        string r = Regex.Replace(s, @"\\(n|r|t|0|\\|x[0-9a-fA-F]{2}|u[0-9a-fA-F]{4})", delegate(Match m)
        {
            string c = m.Groups[1].Value;
            if (c == "n") return "\n"; if (c == "r") return "\r"; if (c == "t") return "\t"; if (c == "0") return "\0"; if (c == "\\") return "\\";
            return ((char)Convert.ToInt32(c.Substring(1), 16)).ToString();
        });
        return r.Replace("\r\n", "\n").Replace("\r", "\n");
    }

    static string RegexReplacementEsc(string s)
    {
        return Regex.Replace(s, @"\\(r\\n|n|r|t|\\)", delegate(Match m) { string c = m.Groups[1].Value; return c == "t" ? "\t" : c == "\\" ? "\\" : "\n"; });
    }

    // 찾을 글은 줄바꿈이 \n 하나로 맞춰져 있다. 정규식에 쓴 \r\n, \r?\n, \r 을 거기에 맞게 바꾼다.
    // (\\r 처럼 역슬래시 뒤의 r 은 건드리지 않는다)
    public static bool MidPair(string t, int p) { return p > 0 && p < t.Length && char.IsHighSurrogate(t[p - 1]) && char.IsLowSurrogate(t[p]); }

    public static string FixCr(string q)
    {
        StringBuilder sb = new StringBuilder(q.Length);
        for (int i = 0; i < q.Length; i++)
        {
            if (q[i] != '\\' || i + 1 >= q.Length) { sb.Append(q[i]); continue; }
            char n = q[i + 1];
            if (n != 'r') { sb.Append(q[i]).Append(n); i++; continue; }
            if (i + 3 < q.Length && q[i + 2] == '\\' && q[i + 3] == 'n') { sb.Append("\\n"); i += 3; continue; }                                     // \r\n → \n
            if (i + 4 < q.Length && q[i + 2] == '?' && q[i + 3] == '\\' && q[i + 4] == 'n') { sb.Append("\\n"); i += 4; continue; }                  // \r?\n → \n
            sb.Append("\\n"); i++;                                                                                                              // \r → \n
        }
        return sb.ToString();
    }

    public Regex Build(string q)
    {
        if (string.IsNullOrEmpty(q)) return null;
        string src;
        if (Re) src = FixCr(q);
        else src = Regex.Escape(Ext ? UnescExt(q) : q);
        if (Word) src = @"(?<![A-Za-z0-9_\u00C0-\uFFFF])(?:" + src + @")(?![A-Za-z0-9_\u00C0-\uFFFF])";
        RegexOptions o = RegexOptions.CultureInvariant;
        if (!Case) o |= RegexOptions.IgnoreCase;
        if (Re) o |= RegexOptions.Multiline;
        return new Regex(src, o, TimeSpan.FromSeconds(2));
    }

    // 바꿀 글 (정규식이면 $1 그룹과 \n \t 를 쓸 수 있다)
    public string Replacement(Match m, string rep)
    {
        if (Re) return m.Result(RegexReplacementEsc(rep));
        return Ext ? UnescExt(rep) : rep;
    }
}

public class Hit
{
    public string Path; public Doc Doc; public int Line, Col, Len; public string Text;
    public int Gen;
}

public partial class MainForm
{
    Panel findBar, replaceRow, resultsPanel;
    Splitter resultsSplit;
    TextBox findInput, replaceInput;
    CheckBox fCase, fWord, fExt, fRe;
    Label findCount, findHint, resultsTitle;
    ListView resultsList;
    List<Hit> hits = new List<Hit>();
    int hitIndex = -1;
    List<int[]> matches = new List<int[]>();     // 지금 문서의 일치 (편집기 위치: 시작, 길이)
    Regex findRe; bool findBad;
    FindOptions fopt = new FindOptions();
    Dictionary<int, FindText> ftCache = new Dictionary<int, FindText>();

    public FindText GetFindText(Doc d)
    {
        FindText ft;
        if (ftCache.TryGetValue(d.Id, out ft) && ft.Stamp == d.ChangeStamp) return ft;
        ft = new FindText(d.Text, d.Eol != "\n");
        ft.Stamp = d.ChangeStamp;
        if (ftCache.Count > 4) ftCache.Clear();
        ftCache[d.Id] = ft;
        return ft;
    }

    Button FlatBtn(string text, Action click)
    {
        Button b = new Button();
        b.Text = text; b.AutoSize = true; b.AutoSizeMode = AutoSizeMode.GrowAndShrink; b.FlatStyle = FlatStyle.Flat; b.Margin = new Padding(3, 2, 0, 2); b.TabStop = false;
        b.Click += delegate { click(); };
        return b;
    }

    void BuildFindBar()
    {
        findBar = new Panel(); findBar.Dock = DockStyle.Top; findBar.Visible = false; findBar.AutoSize = true; findBar.Padding = new Padding(6, 4, 6, 4);
        FlowLayoutPanel row1 = new FlowLayoutPanel(); row1.Dock = DockStyle.Top; row1.AutoSize = true; row1.WrapContents = true;
        findInput = new TextBox(); findInput.Width = 230; findInput.Margin = new Padding(0, 3, 4, 2);
        findCount = new Label(); findCount.AutoSize = true; findCount.Margin = new Padding(2, 7, 6, 0); findCount.Text = "";
        fopt.Case = S.findCase; fopt.Word = S.findWord; fopt.Ext = S.findMode == "ext"; fopt.Re = S.findMode == "regex";
        fCase = OptBox("대소문자", fopt.Case, "대소문자 구분"); fWord = OptBox("단어", fopt.Word, "단어 단위로 찾기");
        fExt = OptBox("확장", fopt.Ext, "확장 모드: \\n 줄바꿈 · \\t 탭 · \\0 · \\x41 · \\u00A0"); fRe = OptBox("정규식", fopt.Re, "정규식: $1 $2 … 그룹, \\n \\t 사용 가능");
        EventHandler optChanged = delegate(object o, EventArgs e)
        {
            if (o == fExt && fExt.Checked) fRe.Checked = false;
            if (o == fRe && fRe.Checked) fExt.Checked = false;
            fopt.Case = fCase.Checked; fopt.Word = fWord.Checked; fopt.Ext = fExt.Checked; fopt.Re = fRe.Checked;
            S.findCase = fopt.Case; S.findWord = fopt.Word; S.findMode = fopt.Re ? "regex" : fopt.Ext ? "ext" : "normal"; S.Save();
            UpdateFindHint(); RefreshFind(true);
        };
        fCase.CheckedChanged += optChanged; fWord.CheckedChanged += optChanged; fExt.CheckedChanged += optChanged; fRe.CheckedChanged += optChanged;
        row1.Controls.AddRange(new Control[] { findInput, FlatBtn("이전", delegate { FindStep(-1); }), FlatBtn("다음", delegate { FindStep(1); }), findCount, fCase, fWord, fExt, fRe,
            FlatBtn("모두 찾기", delegate { Run("findAll"); }), FlatBtn("폴더에서", delegate { Run("findInFiles"); }), FlatBtn("✕", CloseFind) });
        replaceRow = new FlowLayoutPanel(); replaceRow.Dock = DockStyle.Top; replaceRow.AutoSize = true;
        replaceInput = new TextBox(); replaceInput.Width = 230; replaceInput.Margin = new Padding(0, 3, 4, 2);
        findHint = new Label(); findHint.AutoSize = true; findHint.Margin = new Padding(8, 7, 0, 0);
        replaceRow.Controls.AddRange(new Control[] { replaceInput, FlatBtn("바꾸기", ReplaceOne), FlatBtn("모두 바꾸기", ReplaceAll), findHint });
        findBar.Controls.Add(replaceRow);
        findBar.Controls.Add(row1);
        Ui.Fit(findBar);
        rightPanel.Controls.Add(findBar);

        findInput.TextChanged += delegate { RefreshFind(true); };
        findInput.KeyDown += delegate(object o, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter) { FindStep(e.Shift ? -1 : 1); e.Handled = true; e.SuppressKeyPress = true; }
        };
        replaceInput.KeyDown += delegate(object o, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter) { if (e.Control) ReplaceAll(); else ReplaceOne(); e.Handled = true; e.SuppressKeyPress = true; }
        };
    }

    CheckBox OptBox(string text, bool on, string tip)
    {
        CheckBox c = new CheckBox();
        c.Text = text; c.AutoSize = true; c.Checked = on; c.Margin = new Padding(6, 5, 0, 0); c.TabStop = false;
        new ToolTip().SetToolTip(c, tip);
        return c;
    }

    void UpdateFindHint()
    {
        findHint.Text = fopt.Re ? "정규식: $1 $2 … 그룹, \\n \\t 사용 가능" : fopt.Ext ? "확장: \\n 줄바꿈 · \\t 탭 · \\0 · \\x41 · \\u00A0" : "";
    }

    void ThemeFind()
    {
        findBar.BackColor = T.Panel; findBar.ForeColor = T.Ink;
        ThemeControls(findBar, T);
        findCount.ForeColor = T.Muted; findHint.ForeColor = T.Muted;
        resultsPanel.BackColor = T.Panel; ThemeControls(resultsPanel, T);
        resultsSplit.BackColor = T.Line;
        resultsList.Font = uiFont;
    }

    int findAnchor;
    public void OpenFind(bool withReplace)
    {
        Doc d = Active;
        if (d == null) return;
        if (diffView != null) CloseCompare();
        if (d.GridOn) ToggleGrid();
        findBar.Visible = true;
        replaceRow.Visible = withReplace;
        Scintilla s = d.Sci;
        string sel = s.Selections.Count == 1 ? s.SelectedText : "";
        findAnchor = s.SelectionStart;        // 글을 넣기 전에: 넣는 순간 찾기가 돌아 이 자리부터 첫 일치로 간다
        if (sel != "" && sel.IndexOf('\n') < 0 && sel.Length < 200) findInput.Text = sel;
        findInput.Focus(); findInput.SelectAll();
        UpdateFindHint(); RefreshFind(false);
    }

    public void CloseFind()
    {
        findBar.Visible = false;
        ClearFindMarks();
        matches.Clear(); findMarksStale = true;
        if (Active != null && Active.Sci != null && !Active.GridOn) Active.Sci.Focus();
    }

    void ClearFindMarks()
    {
        foreach (Doc d in Docs)
            if (d.Sci != null)
            {
                d.Sci.IndicatorCurrent = IND_FIND; d.Sci.IndicatorClearRange(0, d.Sci.TextLength);
                d.Sci.IndicatorCurrent = IND_CUR; d.Sci.IndicatorClearRange(0, d.Sci.TextLength);
            }
    }

    // 일치 목록을 다시 만든다. jump: 입력하는 대로 첫 일치로 간다
    public void RefreshFind(bool jump)
    {
        findBad = false;
        try { findRe = fopt.Build(findInput.Text); }
        catch (Exception) { findRe = null; findBad = findInput.Text != ""; }
        findInput.BackColor = findBad ? (T.Dark ? Color.FromArgb(90, 40, 40) : Color.FromArgb(255, 226, 226)) : T.Bg;
        RefreshFindMarks();
        Doc d = Active;
        if (jump && findRe != null && d != null && d.Sci != null && !d.GridOn && matches.Count > 0)
        {
            int i = FirstMatchFrom(findAnchor);
            if (i < 0) i = 0;
            SelectMatch(d, i, false);
        }
    }

    // 너무 오래 걸린 식: 글이나 식이 바뀌기 전에는 다시 돌리지 않는다 (돌릴 때마다 창이 몇 초씩 멈춘다)
    string slowKey;
    string FindKey(Doc d) { return d.Id + "|" + d.ChangeStamp + "|" + (fopt.Case ? 1 : 0) + (fopt.Word ? 1 : 0) + (fopt.Ext ? 1 : 0) + (fopt.Re ? 1 : 0) + "|" + findInput.Text; }
    bool FindIsSlow(Doc d) { return slowKey != null && slowKey == FindKey(d); }

    public void RefreshFindMarks()
    {
        matches.Clear();
        Doc d = Active;
        if (d == null || d.Sci == null) return;
        Scintilla s = d.Sci;
        s.IndicatorCurrent = IND_FIND; s.IndicatorClearRange(0, s.TextLength);
        s.IndicatorCurrent = IND_CUR; s.IndicatorClearRange(0, s.TextLength);
        if (findRe == null || !findBar.Visible) { findCount.Text = findBad ? "식이 잘못됐어요" : ""; return; }
        if (FindIsSlow(d)) { findCount.Text = "식이 너무 오래 걸려요"; return; }
        FindText ft = GetFindText(d);
        try
        {
            for (Match m = findRe.Match(ft.Lf); m.Success; m = m.NextMatch())
            {
                if (m.Length == 0) continue;
                int a = ft.ToReal(m.Index), b = ft.ToReal(m.Index + m.Length);
                matches.Add(new[] { a, b - a });
                if (matches.Count >= 200000) break;
            }
        }
        catch (RegexMatchTimeoutException) { findCount.Text = "식이 너무 오래 걸려요"; matches.Clear(); slowKey = FindKey(d); return; }
        s.IndicatorCurrent = IND_FIND;
        int lim = Math.Min(matches.Count, 20000);
        for (int i = 0; i < lim; i++) s.IndicatorFillRange(matches[i][0], matches[i][1]);
        UpdateFindCount();
    }

    void UpdateFindCount()
    {
        Doc d = Active;
        if (d == null || d.Sci == null) return;
        Scintilla s = d.Sci;
        s.IndicatorCurrent = IND_CUR; s.IndicatorClearRange(0, s.TextLength);
        if (matches.Count == 0) { findCount.Text = findInput.Text == "" ? "" : "결과 없음"; return; }
        int cur = -1, a = s.SelectionStart, len = s.SelectionEnd - a;
        int i = FirstMatchFrom(a);
        if (i >= 0 && matches[i][0] == a && matches[i][1] == len) cur = i;
        if (cur >= 0) s.IndicatorFillRange(matches[cur][0], matches[cur][1]);
        findCount.Text = (cur >= 0 ? (cur + 1) + "/" : "") + matches.Count + (matches.Count >= 200000 ? "+" : "") + "개";
    }

    int FirstMatchFrom(int pos)
    {
        int lo = 0, hi = matches.Count;
        while (lo < hi) { int mid = (lo + hi) / 2; if (matches[mid][0] < pos) lo = mid + 1; else hi = mid; }
        return lo < matches.Count ? lo : -1;
    }

    void SelectMatch(Doc d, int i, bool focus)
    {
        Scintilla s = d.Sci;
        int a = matches[i][0], len = matches[i][1];
        int l1 = s.LineFromPosition(a), l2 = s.LineFromPosition(a + len);
        for (int l = l1; l <= l2; l++) s.Lines[l].EnsureVisible();
        s.SetSel(a, a + len);
        int vis = s.Lines[l1].DisplayIndex;
        if (vis < s.FirstVisibleLine || vis >= s.FirstVisibleLine + s.LinesOnScreen - 1) s.FirstVisibleLine = Math.Max(0, vis - s.LinesOnScreen / 3);
        s.ScrollRange(a + len, a);
        if (focus) s.Focus();
        UpdateFindCount();
    }

    public void FindStep(int dir)
    {
        Doc d = Active;
        if (d == null || d.GridOn || d.Sci == null) return;
        if (!findBar.Visible)
        {
            if (findInput.Text == "") { OpenFind(false); return; }
            findBar.Visible = true;
        }
        if (findMarksStale || matches.Count == 0) { findMarksStale = false; try { findRe = fopt.Build(findInput.Text); } catch (Exception) { findRe = null; } RefreshFindMarks(); }
        if (matches.Count == 0) { Toast(FindIsSlow(d) ? "식이 너무 오래 걸려요" : "찾는 글이 없어요", FindIsSlow(d)); return; }
        Scintilla s = d.Sci;
        int i;
        if (dir > 0)
        {
            i = FirstMatchFrom(s.SelectionEnd > s.SelectionStart ? s.SelectionStart + 1 : s.SelectionStart);
            // 지금 선택이 바로 그 일치면 다음 것으로
            if (i >= 0 && matches[i][0] < s.SelectionEnd && matches[i][0] != s.SelectionStart) i = FirstMatchFrom(s.SelectionEnd);
            if (i < 0) { i = 0; Toast("처음부터 다시 찾아요"); }
        }
        else
        {
            i = FirstMatchFrom(s.SelectionStart) - 1;
            if (FirstMatchFrom(s.SelectionStart) < 0) i = matches.Count - 1;
            if (i < 0) { i = matches.Count - 1; Toast("끝에서부터 다시 찾아요"); }
        }
        findAnchor = matches[i][0];
        SelectMatch(d, i, !findBar.ContainsFocus);
    }

    void ReplaceOne()
    {
        Doc d = Active;
        if (d == null || d.GridOn || d.Sci == null || findRe == null) return;
        Scintilla s = d.Sci;
        if (findMarksStale) { findMarksStale = false; RefreshFindMarks(); }
        int a = s.SelectionStart, len = s.SelectionEnd - a;
        int i = FirstMatchFrom(a);
        if (i >= 0 && matches[i][0] == a && matches[i][1] == len)
        {
            FindText ft = GetFindText(d);
            Match m = findRe.Match(ft.Lf, ft.ToLf(a));
            if (m.Success && ft.ToReal(m.Index) == a)
            {
                string rep = FileIO.NormalizeEol(fopt.Replacement(m, replaceInput.Text), d.Eol);
                s.SetTargetRange(a, a + len);
                s.ReplaceTarget(rep);
                s.GotoPosition(a + rep.Length);
                findMarksStale = false; RefreshFindMarks();
            }
        }
        FindStep(1);
    }

    void ReplaceAll()
    {
        Doc d = Active;
        if (d == null || d.GridOn || d.Sci == null || findRe == null) return;
        Scintilla s = d.Sci;
        if (FindIsSlow(d)) { Toast("식이 너무 오래 걸려요", true); return; }
        FindText ft = GetFindText(d);
        int n = 0;
        string rep = replaceInput.Text, real = d.Text;
        // 일치한 곳만 갈아 끼운다: 손대지 않은 줄의 줄바꿈(\r\n 과 \n 이 섞인 문서)은 그대로 둔다.
        // 길이 0 일치(^, $ 등)도 바꾼다: 줄마다 앞·뒤에 글을 붙일 수 있다.
        StringBuilder sb = new StringBuilder(real.Length + 64);
        int last = 0;
        try
        {
            for (Match m = findRe.Match(ft.Lf); m.Success; m = m.NextMatch())
            {
                int a = ft.ToReal(m.Index), b = m.Length == 0 ? a : ft.ToReal(m.Index + m.Length);
                if (a < last) continue;
                // 이모지 한 글자(글자 두 칸짜리)를 반으로 가르는 일치는 건너뛴다: 바꾸면 그 글자가 깨진다
                if (FindOptions.MidPair(real, a) || FindOptions.MidPair(real, b)) continue;
                sb.Append(real, last, a - last);
                sb.Append(FileIO.NormalizeEol(fopt.Replacement(m, rep), d.Eol));
                last = b; n++;
            }
        }
        catch (RegexMatchTimeoutException) { slowKey = FindKey(d); Toast("식이 너무 오래 걸려요", true); return; }
        catch (ArgumentException) { Toast("바꿀 글의 식이 잘못됐어요", true); return; }
        if (n == 0) { Toast("바꿀 것이 없어요"); return; }
        sb.Append(real, last, real.Length - last);
        string res = sb.ToString();
        if (res == real) { Toast("바꿔도 같은 글이에요"); return; }
        int line = s.CurrentLine, first = s.FirstVisibleLine;
        ReplaceAllText(s, res);
        line = Math.Min(line, s.Lines.Count - 1);
        s.GotoPosition(s.Lines[line].Position);
        s.FirstVisibleLine = first;
        findMarksStale = false; RefreshFindMarks();
        Toast(n + "개를 바꿨어요");
    }

    // ---------- 결과 목록 ----------
    void BuildResults()
    {
        resultsPanel = new Panel(); resultsPanel.Dock = DockStyle.Bottom; resultsPanel.Height = 190; resultsPanel.Visible = false;
        resultsSplit = new Splitter(); resultsSplit.Dock = DockStyle.Bottom; resultsSplit.Height = 4; resultsSplit.Visible = false;
        FlowLayoutPanel head = new FlowLayoutPanel(); head.Dock = DockStyle.Top; head.AutoSize = true; head.Padding = new Padding(6, 2, 6, 2);
        resultsTitle = new Label(); resultsTitle.AutoSize = true; resultsTitle.Margin = new Padding(0, 7, 10, 0);
        head.Controls.AddRange(new Control[] { resultsTitle, FlatBtn("이전", delegate { ResultStep(-1); }), FlatBtn("다음", delegate { ResultStep(1); }),
            FlatBtn("일치 줄 북마크", BookmarkResults), FlatBtn("닫기", CloseResults) });
        resultsList = new ListView();
        resultsList.Dock = DockStyle.Fill; resultsList.View = View.Details; resultsList.FullRowSelect = true; resultsList.VirtualMode = true; resultsList.HeaderStyle = ColumnHeaderStyle.None;
        resultsList.BorderStyle = System.Windows.Forms.BorderStyle.None; resultsList.MultiSelect = false; resultsList.HideSelection = false;
        resultsList.Columns.Add("위치", Ui.X(300)); resultsList.Columns.Add("내용", Ui.X(600));
        resultsList.RetrieveVirtualItem += delegate(object o, RetrieveVirtualItemEventArgs e)
        {
            Hit h = hits[e.ItemIndex];
            string where = (h.Path != null ? RelPath(h.Path) : h.Doc != null ? h.Doc.Title : "") + " : " + (h.Line + 1);
            ListViewItem it = new ListViewItem(where);
            it.SubItems.Add(h.Text.Length > 500 ? h.Text.Substring(0, 500) : h.Text);
            e.Item = it;
        };
        resultsList.ItemActivate += delegate { if (resultsList.SelectedIndices.Count > 0) GoHit(resultsList.SelectedIndices[0]); };
        resultsList.MouseClick += delegate { if (resultsList.SelectedIndices.Count > 0) GoHit(resultsList.SelectedIndices[0]); };
        EventHandler fit = delegate { if (resultsList.Columns.Count == 2) resultsList.Columns[1].Width = Math.Max(200, resultsList.ClientSize.Width - resultsList.Columns[0].Width - 4); };
        resultsList.Resize += fit; resultsList.HandleCreated += fit;
        resultsPanel.Controls.Add(resultsList);
        resultsPanel.Controls.Add(head);
        Ui.Fit(resultsPanel); Ui.Fit(resultsSplit);
        rightPanel.Controls.Add(resultsSplit);
        rightPanel.Controls.Add(resultsPanel);
    }

    string RelPath(string p)
    {
        if (S.root != "" && p.StartsWith(S.root, StringComparison.OrdinalIgnoreCase)) return p.Substring(S.root.Length).TrimStart('\\', '/');
        return p;
    }

    public void ShowResults(List<Hit> list, string title)
    {
        hits = list; hitIndex = -1;
        resultsList.VirtualListSize = 0;
        resultsList.VirtualListSize = hits.Count;
        resultsTitle.Text = title;
        resultsPanel.Visible = resultsSplit.Visible = true;
    }

    void CloseResults()
    {
        resultsPanel.Visible = resultsSplit.Visible = false;
        if (Active != null && Active.Sci != null && !Active.GridOn) Active.Sci.Focus();
    }

    void GoHit(int i)
    {
        if (i < 0 || i >= hits.Count) return;
        hitIndex = i;
        Hit h = hits[i];
        Doc d = h.Doc;
        if (h.Path != null) d = OpenPath(h.Path, true);
        if (d == null || !Docs.Contains(d)) { Toast("탭이 닫혔어요"); return; }
        GotoLine(d, h.Line, h.Col, h.Len);
        if (resultsList.SelectedIndices.Count == 0 || resultsList.SelectedIndices[0] != i)
        {
            resultsList.SelectedIndices.Clear();
            resultsList.SelectedIndices.Add(i);
        }
        resultsList.EnsureVisible(i);
    }

    void ResultStep(int dir)
    {
        if (hits.Count == 0 || !resultsPanel.Visible) { Toast("찾기 결과가 없어요"); return; }
        GoHit((hitIndex + dir + hits.Count) % hits.Count);
    }

    void BookmarkResults()
    {
        int n = 0;
        foreach (Hit h in hits)
        {
            Doc d = h.Doc;
            if (d == null || d.Sci == null || !Docs.Contains(d) || h.Line >= d.Sci.Lines.Count) continue;
            if ((d.Sci.Lines[h.Line].MarkerGet() & (1u << BM)) == 0) { d.Sci.Lines[h.Line].MarkerAdd(BM); n++; }
        }
        Toast(n > 0 ? n + "줄에 북마크를 넣었어요" : "북마크할 줄이 없어요 (현재 문서 결과에만 넣을 수 있어요)");
        MarkSession();
    }

    void FindAllInDoc()
    {
        Doc d = Active;
        if (d == null || d.Sci == null) return;
        if (d.GridOn) ToggleGrid();
        if (!findBar.Visible || findInput.Text == "") { OpenFind(false); if (findInput.Text == "") { Toast("찾을 글을 넣고 다시 눌러 주세요"); return; } }
        Regex re;
        try { re = fopt.Build(findInput.Text); } catch (Exception) { Toast("식이 잘못됐어요", true); return; }
        if (re == null) return;
        if (FindIsSlow(d)) { Toast("식이 너무 오래 걸려요", true); return; }
        FindText ft = GetFindText(d);
        List<Hit> list = new List<Hit>();
        Scintilla sc = d.Sci;
        try
        {
            int lastLine = -1; string lt = "";
            for (Match m = re.Match(ft.Lf); m.Success; m = m.NextMatch())
            {
                if (m.Length == 0) continue;
                // 줄과 칸은 편집기 기준으로 (편집기는 혼자 있는 \r 도 줄바꿈으로 센다)
                int pos = ft.ToReal(m.Index), line = sc.LineFromPosition(pos);
                if (line != lastLine) { lastLine = line; lt = sc.Lines[line].Text.TrimEnd('\r', '\n'); }
                Hit h = new Hit();
                h.Doc = d; h.Line = line; h.Col = pos - sc.Lines[line].Position;
                h.Len = Math.Max(0, Math.Min(m.Length, lt.Length - h.Col)); h.Text = lt.TrimEnd();
                list.Add(h);
                if (list.Count >= 50000) break;
            }
        }
        catch (RegexMatchTimeoutException) { slowKey = FindKey(d); Toast("식이 너무 오래 걸려요", true); return; }
        ShowResults(list, "\"" + findInput.Text + "\" · " + d.Title + " · " + list.Count + "개" + (list.Count >= 50000 ? " (앞부분만)" : ""));
        if (list.Count == 0) Toast("찾는 글이 없어요");
    }

    // ---------- 폴더에서 찾기 ----------
    void FindInFilesCmd()
    {
        if (S.root == "" || !Directory.Exists(S.root)) { Toast("먼저 폴더를 열어 주세요 (파일 → 폴더 열기)", true); return; }
        string sel = Active != null && Active.Sci != null && !Active.GridOn && Active.Sci.Selections.Count == 1 ? Active.Sci.SelectedText : "";
        if (sel.IndexOf('\n') >= 0 || sel.Length > 200) sel = "";
        string q, filter;
        if (!Dialogs.FindInFiles(this, sel != "" ? sel : findInput.Text, fopt, out q, out filter)) return;
        fCase.Checked = fopt.Case; fWord.Checked = fopt.Word; fExt.Checked = fopt.Ext; fRe.Checked = fopt.Re;
        RunFindInFiles(q, filter, null);
    }

    public void RunFindInFiles(string q, string filter, Action done)
    {
        Regex re;
        try { re = fopt.Build(q); } catch (Exception) { Toast("식이 잘못됐어요", true); return; }
        if (re == null) return;
        string root = S.root; bool hidden = S.showHidden;
        int gen = ++grepGen;           // 나중에 시작한 찾기가 이긴다: 먼저 시작한 것은 멈추고 결과도 버린다
        resultsTitle.Text = "찾는 중… " + root;
        resultsPanel.Visible = resultsSplit.Visible = true;
        ThreadPool.QueueUserWorkItem(delegate
        {
            List<Hit> list = new List<Hit>();
            int files = 0; bool truncated = false; string err = null;
            try { Grep(root, re, filter, hidden, 5000, list, out files, out truncated, delegate { return gen != grepGen; }); } catch (Exception ex) { err = ex.Message; }
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (gen != grepGen) return;
                    if (err != null) { resultsTitle.Text = "찾지 못했어요"; Toast("찾지 못했어요. " + err, true); return; }
                    ShowResults(list, "\"" + q + "\" · 폴더 " + root + " · 파일 " + files + "개에서 " + list.Count + "개" + (truncated ? " (앞부분만)" : ""));
                    if (list.Count == 0) Toast("찾는 글이 없어요");
                    if (done != null) done();
                }));
            }
            catch (Exception) { }
        });
    }

    volatile int grepGen;

    static readonly HashSet<string> SkipDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".git", "node_modules", "__pycache__", ".svn", "$RECYCLE.BIN", "System Volume Information", "WebPad_data" };

    public static bool IsHiddenSystem(FileSystemInfo fi)
    {
        return (fi.Attributes & FileAttributes.System) != 0 && (fi.Attributes & FileAttributes.Hidden) != 0;
    }

    static Regex GlobRegex(string filter)
    {
        if (string.IsNullOrWhiteSpace(filter)) return null;
        List<string> parts = new List<string>();
        foreach (string g in filter.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string x = g.IndexOf('*') < 0 && g.IndexOf('?') < 0 ? "*" + (g.StartsWith(".") ? g : "." + g) : g;   // "txt" 나 ".txt" 처럼 확장자만 적어도 된다
            parts.Add(Regex.Escape(x).Replace("\\*", ".*").Replace("\\?", "."));
        }
        if (parts.Count == 0) return null;
        return new Regex("^(?:" + string.Join("|", parts.ToArray()) + ")$", RegexOptions.IgnoreCase);
    }

    static byte[] ReadShared(string path)
    {
        // 다른 프로그램이 쓰려고 열어 둔 파일(로그 등)도 읽는다
        using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            byte[] b = new byte[fs.Length];
            int read = 0, n;
            while (read < b.Length && (n = fs.Read(b, read, b.Length - read)) > 0) read += n;
            if (read < b.Length) Array.Resize(ref b, read);
            return b;
        }
    }

    static void Grep(string rootPath, Regex re, string filter, bool showHidden, int max, List<Hit> items, out int files, out bool truncated, Func<bool> cancelled = null)
    {
        Regex flt = GlobRegex(filter);
        Stack<string> stack = new Stack<string>();
        stack.Push(rootPath);
        files = 0; truncated = false;
        while (stack.Count > 0 && !truncated && files < 20000)
        {
            if (cancelled != null && cancelled()) return;
            string dir = stack.Pop();
            IEnumerable<FileSystemInfo> entries;
            try { entries = new DirectoryInfo(dir).EnumerateFileSystemInfos().OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToList(); } catch (Exception) { continue; }
            List<string> subs = new List<string>();
            foreach (FileSystemInfo fi in entries)
            {
                if (truncated) break;
                if (cancelled != null && cancelled()) return;
                if (!showHidden && IsHiddenSystem(fi)) continue;
                if ((fi.Attributes & FileAttributes.Directory) != 0) { if (!SkipDirs.Contains(fi.Name)) subs.Add(fi.FullName); continue; }
                if (FileIO.BinExt.IsMatch(fi.Name) || (flt != null && !flt.IsMatch(fi.Name))) continue;
                FileInfo f = fi as FileInfo;
                if (f == null || f.Length > 20L * 1024 * 1024) continue;
                byte[] bytes;
                try { bytes = ReadShared(f.FullName); } catch (Exception) { continue; }
                files++;
                if (LooksBinary(bytes)) continue;
                string enc;
                FindText ft = new FindText(FileIO.Decode(bytes, out enc).Replace("\r\n", "\n").Replace('\r', '\n'), false);
                try
                {
                    for (Match mt = re.Match(ft.Lf); mt.Success; mt = mt.NextMatch())
                    {
                        if (mt.Length == 0) continue;
                        int line = ft.LineOf(mt.Index);
                        string lt = ft.LineText(line);
                        Hit h = new Hit();
                        h.Path = f.FullName; h.Line = line; h.Col = mt.Index - ft.LineStart(line); h.Len = Math.Min(mt.Length, lt.Length - h.Col);
                        h.Text = lt.Length > 400 ? lt.Substring(Math.Max(0, Math.Min(h.Col - 80, lt.Length - 400)), 400) : lt;
                        items.Add(h);
                        if (items.Count >= max) { truncated = true; break; }
                    }
                }
                catch (RegexMatchTimeoutException) { throw new Exception("식이 너무 오래 걸려요"); }     // 파일마다 몇 초씩 기다리지 않는다
            }
            for (int i = subs.Count - 1; i >= 0; i--) stack.Push(subs[i]);
        }
    }

    void BuildFindCommands()
    {
        Cmds["find"] = delegate { OpenFind(false); }; Cmds["replace"] = delegate { OpenFind(true); };
        Cmds["findNext"] = delegate { FindStep(1); }; Cmds["findPrev"] = delegate { FindStep(-1); };
        Cmds["closeFind"] = CloseFind;
        Cmds["replaceOne"] = ReplaceOne; Cmds["replaceAll"] = ReplaceAll;
        Cmds["findAll"] = FindAllInDoc; Cmds["findInFiles"] = FindInFilesCmd;
        Cmds["nextResult"] = delegate { ResultStep(1); }; Cmds["prevResult"] = delegate { ResultStep(-1); };
        Cmds["closeResults"] = CloseResults; Cmds["bookmarkResults"] = BookmarkResults;
    }
}
