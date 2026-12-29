// 편집기(Scintilla) 설정과 편집 명령: 줄 명령, 블록(세로) 편집, 북마크, 접기, 짝 괄호, 자동 완성
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using ScintillaNET;

public partial class MainForm
{
    const int BM = 1;                 // 북마크 마커 번호
    const int IND_FIND = 8, IND_CUR = 9, IND_SMART = 10;
    const int SCI_SETFOLDLEVEL = 2222, SCI_GETFOLDLEVEL = 2223, SCI_GETLINEINDENTATION = 2127, SCI_GETLINEINDENTPOSITION = 2128, SCI_GETLINEENDPOSITION = 2136, SCI_SETIMEINTERACTION = 2678;

    static List<string> installedFonts;
    public static List<string> FontChoices()
    {
        if (installedFonts == null)
        {
            HashSet<string> have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (InstalledFontCollection fc = new InstalledFontCollection()) foreach (FontFamily f in fc.Families) have.Add(f.Name);
            installedFonts = new List<string>();
            // 내장 글꼴이 맨 앞: 글꼴을 고르지 않았으면 이것을 쓴다
            if (Program.BundledFont != null) { installedFonts.Add(Program.BundledFont); have.Add(Program.BundledFont); }
            foreach (string n in new[] { "D2Coding", "나눔고딕코딩", "NanumGothicCoding", "D2Coding ligature", "Consolas", "Cascadia Mono", "Cascadia Code", "굴림체", "돋움체", "맑은 고딕", "Courier New" })
                if (have.Contains(n) && !installedFonts.Contains(n)) installedFonts.Add(n);
            if (installedFonts.Count == 0) installedFonts.Add("Courier New");
        }
        return installedFonts;
    }

    public string EditorFontName()
    {
        List<string> c = FontChoices();
        return c.Contains(S.font) ? S.font : c[0];
    }

    public void EnsureEditor(Doc d)
    {
        if (d.Sci != null) return;
        Scintilla s = new Scintilla();
        d.Sci = s;
        s.Visible = false;
        s.Dock = DockStyle.Fill;
        s.BorderStyle = ScintillaNET.BorderStyle.None;
        editorHost.Controls.Add(s);
        try { s.Technology = Technology.DirectWrite; } catch (Exception) { }
        s.DirectMessage(SCI_SETIMEINTERACTION, new IntPtr(1), IntPtr.Zero);   // 한글 조합을 글 안에서 바로 보여준다
        s.MultipleSelection = true;
        s.AdditionalSelectionTyping = true;
        s.MultiPaste = MultiPaste.Each;
        s.VirtualSpaceOptions = VirtualSpace.RectangularSelection;
        s.MouseSelectionRectangularSwitch = true;
        s.ScrollWidth = 1; s.ScrollWidthTracking = true;
        s.WrapMode = WrapMode.None;
        s.TabIndents = true; s.BackspaceUnindents = true;
        s.AutoCIgnoreCase = true; s.AutoCMaxHeight = 12;
        s.AutomaticFold = AutomaticFold.Show | AutomaticFold.Click | AutomaticFold.Change;
        s.UsePopup(false);
        s.ContextMenuStrip = editMenu;
        s.EndAtLastLine = false;
        // 정해 두지 않은 Ctrl+글자가 제어 문자로 들어가지 않게 한다
        foreach (char ch in "BEFGHIJKNOPQRSW") { s.ClearCmdKey(Keys.Control | (Keys)ch); s.ClearCmdKey(Keys.Control | Keys.Shift | (Keys)ch); }
        ConfigureEditor(d);
        DarkScroll(s, T.Dark);
        s.EolMode = d.Eol == "\n" ? Eol.Lf : Eol.CrLf;
        Highlighter.Attach(s, d.Lang);
        bool big = (d.PendingText ?? "").Length > 2000000;
        s.Text = d.PendingText ?? "";
        s.EmptyUndoBuffer();
        s.SetSavePoint();
        d.PendingText = "";
        if (big) { System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce; GC.Collect(); }   // 큰 파일을 올린 뒤 읽을 때 쓴 사본을 바로 돌려준다
        if (d.PendBookmarks != null) foreach (int ln in d.PendBookmarks) if (ln >= 0 && ln < s.Lines.Count) s.Lines[ln].MarkerAdd(BM);
        ComputeFolds(d);
        if (d.PendCaret >= 0)
        {
            int c = Math.Min(d.PendCaret, s.TextLength), a = d.PendAnchor >= 0 ? Math.Min(d.PendAnchor, s.TextLength) : c;
            s.SetSel(a, c);
            if (d.PendFirst >= 0) s.FirstVisibleLine = d.PendFirst;
            int first = d.PendFirst;
            // 창 크기가 잡힌 뒤에 한 번 더 맞춘다
            BeginInvoke(new Action(delegate { if (d.Sci == s && first >= 0 && !s.IsDisposed) { s.FirstVisibleLine = first; s.ScrollCaret(); } }));
        }
        UpdateNumberMargin(d);

        s.Insert += delegate { OnDocChanged(d); };
        s.Delete += delegate { OnDocChanged(d); };
        s.UpdateUI += delegate(object o, UpdateUIEventArgs e) { OnUpdateUi(d, e); };
        s.SavePointLeft += delegate { tabs.Invalidate(); if (d == Active) UpdateStatus(); };
        s.SavePointReached += delegate { tabs.Invalidate(); if (d == Active) UpdateStatus(); };
        s.MarginClick += delegate(object o, MarginClickEventArgs e)
        {
            int line = s.LineFromPosition(e.Position);
            if (e.Margin == 1 || (e.Margin == 0 && (e.Modifiers & Keys.Control) != 0)) ToggleBookmarkAt(d, line);
        };
        s.CharAdded += delegate(object o, CharAddedEventArgs e) { if (e.Char == '\n') AutoIndent(s); };
        s.KeyDown += delegate(object o, KeyEventArgs e) { OnEditorKeyDown(d, e); };
        s.ZoomChanged += delegate
        {
            int z = s.Zoom;
            if (z == 0) return;
            s.Zoom = 0;
            S.fs = Math.Max(6, Math.Min(36, S.fs + (z > 0 ? 1 : -1))); S.Save();
            ApplyEditorSettingsAll();
        };
        s.AllowDrop = true;
        s.DragEnter += delegate(object o, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
        s.DragDrop += delegate(object o, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) DropFiles(e.Data.GetData(DataFormats.FileDrop) as string[]); };
    }

    void OnDocChanged(Doc d)
    {
        d.TextCache = null; d.SnapDirty = true; d.ChangeStamp++;
        if (d == Active) { findMarksStale = true; }
    }

    public void ApplyEditorSettingsAll()
    {
        foreach (Doc d in Docs) if (d.Sci != null) ConfigureEditor(d);
        foreach (Doc d in Docs) if (d.Grid != null) ThemeGrid(d.Grid);
        if (diffView != null) ThemeDiff();
    }

    public Font EditorFont()
    {
        string n = EditorFontName();
        if (Program.FontLoaded && Program.FontFamily != null && n == Program.BundledFont) { try { return new Font(Program.FontFamily, S.fs * Ui.Sim); } catch (Exception) { } }
        return new Font(n, S.fs * Ui.Sim);
    }

    // 내장 글꼴을 방금 올렸으면 DirectWrite 가 알아채기까지 0.1초쯤 걸린다. 그 전에 만든 편집기는 다른 글꼴로 그려지므로
    // 고정폭으로 재어질 때까지(=내장 글꼴이 잡힐 때까지) 설정을 다시 건다.
    Timer fontRetry; int fontTries;
    bool FontResolved(Scintilla s) { return s.TextWidth(Style.Default, "iiiiiiii") == s.TextWidth(Style.Default, "WWWWWWWW"); }
    void CheckBundledFont(Scintilla s)
    {
        if (!Program.FontPending || EditorFontName() != Program.BundledFont) return;
        if (FontResolved(s)) { Program.FontPending = false; if (fontRetry != null) { fontRetry.Stop(); fontRetry.Dispose(); fontRetry = null; ApplyEditorSettingsAll(); } return; }
        if (fontRetry != null) return;
        fontTries = 0;
        fontRetry = new Timer(); fontRetry.Interval = 60;
        fontRetry.Tick += delegate
        {
            if (++fontTries > 80) { Program.FontPending = false; fontRetry.Stop(); fontRetry.Dispose(); fontRetry = null; return; }
            Doc a = Active;
            if (a != null && a.Sci != null && !a.Sci.IsDisposed) ConfigureEditor(a);
        };
        fontRetry.Start();
    }

    void ConfigureEditor(Doc d)
    {
        Scintilla s = d.Sci;
        s.StyleResetDefault();
        Style def = s.Styles[Style.Default];
        def.Font = EditorFontName(); def.SizeF = S.fs * Ui.Sim; def.BackColor = T.Bg; def.ForeColor = T.Ink;
        s.StyleClearAll();
        Highlighter.ApplyColors(s, T.Dark);
        s.Styles[Style.LineNumber].BackColor = T.Panel; s.Styles[Style.LineNumber].ForeColor = T.Muted;
        s.Styles[Style.BraceLight].BackColor = T.AccentSoft; s.Styles[Style.BraceLight].ForeColor = T.Ink; s.Styles[Style.BraceLight].Bold = true;
        s.Styles[Style.BraceBad].ForeColor = T.Danger; s.Styles[Style.BraceBad].BackColor = T.Bg;
        s.CaretForeColor = T.Ink; s.AdditionalCaretForeColor = T.Ink; s.CaretWidth = 2;
        s.CaretLineBackColor = T.CurLine;
        s.SelectionBackColor = T.Sel; s.SelectionAdditionalBackColor = T.Sel; s.SelectionInactiveBackColor = T.Sel;
        s.SetFoldMarginColor(true, T.Panel); s.SetFoldMarginHighlightColor(true, T.Panel);
        s.WhitespaceTextColor = T.Dark ? Color.FromArgb(90, 95, 104) : Color.FromArgb(180, 186, 196);
        s.WhitespaceSize = 2;

        s.Margins[0].Type = MarginType.Number; s.Margins[0].Sensitive = true;
        s.Margins[1].Type = MarginType.Symbol; s.Margins[1].Mask = 1u << BM; s.Margins[1].Sensitive = true; s.Margins[1].Width = Ui.X(Math.Max(10, (int)(S.fs * 1.1))); s.Margins[1].BackColor = T.Panel;
        s.Margins[2].Type = MarginType.Symbol; s.Margins[2].Mask = Marker.MaskFolders; s.Margins[2].Sensitive = true; s.Margins[2].Width = Ui.X(Math.Max(12, (int)(S.fs * 1.3)));
        try { s.Margins[1].Type = MarginType.Color; } catch (Exception) { }
        s.Markers[BM].Symbol = MarkerSymbol.Bookmark; s.Markers[BM].SetBackColor(T.Accent); s.Markers[BM].SetForeColor(T.Accent);
        int[] foldMarks = { Marker.Folder, Marker.FolderOpen, Marker.FolderEnd, Marker.FolderMidTail, Marker.FolderOpenMid, Marker.FolderSub, Marker.FolderTail };
        foreach (int m in foldMarks) { s.Markers[m].Symbol = MarkerSymbol.Empty; s.Markers[m].SetForeColor(T.Panel); s.Markers[m].SetBackColor(T.Muted); }
        s.Markers[Marker.Folder].Symbol = MarkerSymbol.Arrow; s.Markers[Marker.FolderOpen].Symbol = MarkerSymbol.ArrowDown;
        s.Markers[Marker.FolderEnd].Symbol = MarkerSymbol.Arrow; s.Markers[Marker.FolderOpenMid].Symbol = MarkerSymbol.ArrowDown;
        s.SetFoldFlags(FoldFlags.LineAfterContracted);

        s.Indicators[IND_FIND].Style = IndicatorStyle.StraightBox; s.Indicators[IND_FIND].ForeColor = Color.FromArgb(255, 196, 0); s.Indicators[IND_FIND].Alpha = T.Dark ? 70 : 100; s.Indicators[IND_FIND].OutlineAlpha = 140; s.Indicators[IND_FIND].Under = true;
        s.Indicators[IND_CUR].Style = IndicatorStyle.StraightBox; s.Indicators[IND_CUR].ForeColor = Color.FromArgb(255, 140, 0); s.Indicators[IND_CUR].Alpha = 150; s.Indicators[IND_CUR].OutlineAlpha = 220; s.Indicators[IND_CUR].Under = true;
        s.Indicators[IND_SMART].Style = IndicatorStyle.StraightBox; s.Indicators[IND_SMART].ForeColor = Color.FromArgb(120, 200, 120); s.Indicators[IND_SMART].Alpha = T.Dark ? 60 : 90; s.Indicators[IND_SMART].OutlineAlpha = 120; s.Indicators[IND_SMART].Under = true;

        s.TabWidth = S.tab; s.UseTabs = !S.spaces; s.IndentWidth = 0;
        s.ViewWhitespace = S.showWs ? WhitespaceMode.VisibleAlways : WhitespaceMode.Invisible;
        s.ViewEol = S.showWs;
        numDigits.Remove(d.Id);
        UpdateNumberMargin(d);
        CheckBundledFont(s);
    }

    Dictionary<int, int> numDigits = new Dictionary<int, int>();
    void UpdateNumberMargin(Doc d)
    {
        Scintilla s = d.Sci;
        int digits = Math.Max(3, s.Lines.Count.ToString().Length), have;
        if (numDigits.TryGetValue(d.Id, out have) && have == digits) return;
        numDigits[d.Id] = digits;
        s.Margins[0].Width = s.TextWidth(Style.LineNumber, new string('9', digits + 1)) + Ui.X(6);
    }

    // ---------- 화면 갱신 ----------
    void OnUpdateUi(Doc d, UpdateUIEventArgs e)
    {
        if (d != Active) return;
        Scintilla s = d.Sci;
        UpdateStatus();
        // 짝 괄호 강조
        int pos = s.CurrentPosition, bp = -1;
        if (pos > 0 && IsBrace(s.GetCharAt(pos - 1))) bp = pos - 1;
        else if (pos < s.TextLength && IsBrace(s.GetCharAt(pos))) bp = pos;
        if (bp >= 0)
        {
            int m = s.BraceMatch(bp);
            if (m >= 0) s.BraceHighlight(bp, m); else s.BraceBadLight(bp);
        }
        else s.BraceHighlight(Scintilla.InvalidPosition, Scintilla.InvalidPosition);
        if ((e.Change & UpdateChange.Selection) != 0) { smartStale = true; MarkSession(); }
        if ((e.Change & UpdateChange.Content) != 0) UpdateNumberMargin(d);
    }

    static bool IsBrace(int c) { return c == '(' || c == ')' || c == '[' || c == ']' || c == '{' || c == '}'; }

    bool smartStale, findMarksStale;
    void IdleTick()
    {
        Doc d = Active;
        if (d == null || d.Sci == null || d.GridOn) return;
        if (d.FoldStamp != d.ChangeStamp) ComputeFolds(d);
        if (smartStale) { smartStale = false; SmartHighlight(d); }
        if (findMarksStale && findBar.Visible) { findMarksStale = false; RefreshFindMarks(); }
    }

    // 선택한 낱말과 같은 낱말을 화면에 보이는 범위에서 옅게 칠한다
    void SmartHighlight(Doc d)
    {
        Scintilla s = d.Sci;
        s.IndicatorCurrent = IND_SMART;
        s.IndicatorClearRange(0, s.TextLength);
        if (s.Selections.Count != 1) return;
        int a = s.SelectionStart, b = s.SelectionEnd;
        if (b - a < 2 || b - a > 80) return;
        string w = s.GetTextRange(a, b - a);
        if (!Regex.IsMatch(w, @"^[\w가-힣]+$") || !s.IsRangeWord(a, b)) return;
        int first = s.DocLineFromVisible(s.FirstVisibleLine), last = Math.Min(s.Lines.Count - 1, s.DocLineFromVisible(s.FirstVisibleLine + s.LinesOnScreen + 1));
        int from = s.Lines[first].Position, to = s.Lines[last].EndPosition;
        string seg = s.GetTextRange(from, to - from);
        StringComparison cmp = Langs.Get(d.Lang).IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        for (int i = seg.IndexOf(w, cmp); i >= 0; i = seg.IndexOf(w, i + w.Length, cmp))
        {
            int p = from + i;
            if (p == a) continue;
            if (s.IsRangeWord(p, p + w.Length)) s.IndicatorFillRange(p, w.Length);
        }
    }

    // ---------- 접기: 들여쓰기 기준 (모든 문법에서 같은 방식) ----------
    public void ComputeFolds(Doc d)
    {
        Scintilla s = d.Sci;
        d.FoldStamp = d.ChangeStamp;
        int n = s.Lines.Count;
        if (n > 400000) return;
        int[] ind = new int[n];
        bool[] blank = new bool[n];
        for (int i = 0; i < n; i++)
        {
            IntPtr li = new IntPtr(i);
            long ip = s.DirectMessage(SCI_GETLINEINDENTPOSITION, li, IntPtr.Zero).ToInt64(), ep = s.DirectMessage(SCI_GETLINEENDPOSITION, li, IntPtr.Zero).ToInt64();
            blank[i] = ip >= ep;
            ind[i] = blank[i] ? 0 : s.DirectMessage(SCI_GETLINEINDENTATION, li, IntPtr.Zero).ToInt32();
        }
        int next = 0;
        for (int i = n - 1; i >= 0; i--)
        {
            int nextInd = next;
            if (blank[i]) ind[i] = next; else next = ind[i];
            int lev = 1024 + Math.Min(ind[i], 2000);
            if (blank[i]) lev |= 0x1000;
            else if (nextInd > ind[i]) lev |= 0x2000;
            IntPtr li = new IntPtr(i);
            if (s.DirectMessage(SCI_GETFOLDLEVEL, li, IntPtr.Zero).ToInt32() != lev) s.DirectMessage(SCI_SETFOLDLEVEL, li, new IntPtr(lev));
        }
    }

    void FoldToggle()
    {
        Scintilla s = Active.Sci;
        int line = s.CurrentLine;
        if ((s.Lines[line].FoldLevelFlags & FoldLevelFlags.Header) == 0) line = s.Lines[line].FoldParent;
        if (line < 0) { Toast("접을 블록이 없어요"); return; }
        s.Lines[line].ToggleFold();
    }

    // ---------- 북마크 ----------
    public List<int> Bookmarks(Doc d)
    {
        List<int> r = new List<int>();
        if (d.Sci == null) return d.PendBookmarks ?? r;
        int line = 0;
        while (line < d.Sci.Lines.Count)
        {
            line = d.Sci.Lines[line].MarkerNext(1u << BM);
            if (line < 0) break;
            r.Add(line++);
        }
        return r;
    }

    public void ToggleBookmarkAt(Doc d, int line)
    {
        Line l = d.Sci.Lines[line];
        if ((l.MarkerGet() & (1u << BM)) != 0) l.MarkerDelete(BM); else l.MarkerAdd(BM);
        MarkSession();
    }

    void BookmarkStep(int dir)
    {
        Scintilla s = Active.Sci;
        int line = s.CurrentLine, n = s.Lines.Count, found;
        if (dir > 0)
        {
            found = line + 1 < n ? s.Lines[line + 1].MarkerNext(1u << BM) : -1;
            if (found < 0) found = s.Lines[0].MarkerNext(1u << BM);
        }
        else
        {
            found = line > 0 ? s.Lines[line - 1].MarkerPrevious(1u << BM) : -1;
            if (found < 0) found = s.Lines[n - 1].MarkerPrevious(1u << BM);
        }
        if (found < 0) { Toast("북마크가 없어요"); return; }
        GotoLine(Active, found);
    }

    public void GotoLine(Doc d, int line, int col = 0, int len = 0)
    {
        if (d != Active) Activate(d);
        if (d.GridOn) ToggleGrid();
        Scintilla s = d.Sci;
        line = Math.Max(0, Math.Min(line, s.Lines.Count - 1));
        s.Lines[line].EnsureVisible();
        int p = Math.Min(s.Lines[line].Position + col, s.Lines[line].EndPosition);
        s.SetSel(p, Math.Min(p + len, s.TextLength));
        // 가운데쯤 오게
        int vis = s.Lines[line].DisplayIndex;
        if (vis < s.FirstVisibleLine || vis >= s.FirstVisibleLine + s.LinesOnScreen - 1) s.FirstVisibleLine = Math.Max(0, vis - s.LinesOnScreen / 3);
        s.ScrollCaret();
        s.Focus();
    }

    // ---------- 키 ----------
    void AutoIndent(Scintilla s)
    {
        if (s.Selections.Count != 1) return;
        int line = s.CurrentLine;
        if (line < 1) return;
        string prev = s.Lines[line - 1].Text;
        int n = 0;
        while (n < prev.Length && (prev[n] == ' ' || prev[n] == '\t')) n++;
        if (n > 0) s.AddText(prev.Substring(0, n));
    }

    // 블록(여러 커서)에서 End·Home: 커서들이 줄마다 자기 줄 끝/시작으로 간다. Shift를 같이 누르면 거기까지 선택된다
    void OnEditorKeyDown(Doc d, KeyEventArgs e)
    {
        Scintilla s = d.Sci;
        if ((e.KeyCode == Keys.End || e.KeyCode == Keys.Home) && !e.Control && s.Selections.Count > 1)
        {
            BlockHomeEnd(s, e.KeyCode == Keys.End, e.Shift);
            e.Handled = true; e.SuppressKeyPress = true;
        }
        // Shift+Tab: 선택이 걸친 줄(없으면 커서 줄)을 한 단계 내어쓴다.
        // (편집기 기본 동작은 한 줄 안에서는 커서를 앞 탭 칸으로 옮기는데, 한글·이모지처럼 여러 바이트 글자 한가운데에 커서를 놓는 일이 있어서 이어서 치거나 지우면 글자가 깨진다)
        else if (e.KeyCode == Keys.Tab && e.Shift && !e.Control && !e.Alt)
        {
            Outdent(s);
            e.Handled = true; e.SuppressKeyPress = true;
        }
    }

    static void Outdent(Scintilla s)
    {
        SortedSet<int> lines = new SortedSet<int>();
        foreach (Selection x in s.Selections)
        {
            int l1 = s.LineFromPosition(x.Start), l2 = s.LineFromPosition(x.End);
            if (l2 > l1 && x.End == s.Lines[l2].Position) l2--;      // 다음 줄 맨 앞에서 끝난 선택은 그 줄을 빼고
            for (int l = l1; l <= l2; l++) lines.Add(l);
        }
        int tw = Math.Max(1, s.TabWidth);
        s.BeginUndoAction();
        try
        {
            foreach (int l in lines.Reverse())
            {
                string t = s.Lines[l].Text;
                int n = 0;
                if (t.StartsWith("\t")) n = 1;
                else while (n < t.Length && n < tw && t[n] == ' ') n++;
                if (n > 0) s.DeleteRange(s.Lines[l].Position, n);
            }
        }
        finally { s.EndUndoAction(); }
    }

    public static void BlockHomeEnd(Scintilla s, bool end, bool select)
    {
        List<int[]> sel = new List<int[]>();
        HashSet<int> seen = new HashSet<int>();
        foreach (Selection x in s.Selections)
        {
            int line = s.LineFromPosition(x.Caret);
            if (!seen.Add(line)) continue;
            int target = end ? LineEndNoEol(s, line) : s.Lines[line].Position;
            sel.Add(new[] { target, select ? x.Anchor : target });
        }
        if (sel.Count == 0) return;
        s.SetSelection(sel[0][0], sel[0][1]);
        for (int i = 1; i < sel.Count; i++) s.AddSelection(sel[i][0], sel[i][1]);
    }

    public static int LineEndNoEol(Scintilla s, int line)
    {
        string t = s.Lines[line].Text;
        int n = t.Length;
        while (n > 0 && (t[n - 1] == '\n' || t[n - 1] == '\r')) n--;
        return s.Lines[line].Position + n;
    }

    // ---------- 명령 ----------
    Action Ed(Action<Doc> fn)
    {
        // 비교 화면이 떠 있으면 먼저 닫는다: 가려진 문서가 모르는 새 바뀌면 안 된다
        return delegate { Doc d = Active; if (d == null || d.GridOn || d.Sci == null) return; if (diffView != null) CloseCompare(); fn(d); };
    }

    void BuildEditCommands()
    {
        Cmds["undo"] = delegate { Doc d = Active; if (d == null) return; if (d.GridOn && d.Grid != null) d.Grid.Undo(); else if (d.Sci != null) d.Sci.Undo(); };
        Cmds["redo"] = delegate { Doc d = Active; if (d == null) return; if (d.GridOn && d.Grid != null) d.Grid.Redo(); else if (d.Sci != null) d.Sci.Redo(); };
        Cmds["selectAll"] = Ed(d => { d.Sci.Focus(); d.Sci.SelectAll(); });
        Cmds["ctxCut"] = Ed(d => { if (d.Sci.SelectedText == "" && d.Sci.Selections.Count == 1) { Toast("잘라낼 선택이 없어요"); return; } d.Sci.Cut(); });
        Cmds["ctxCopy"] = Ed(d => { if (d.Sci.SelectedText == "" && d.Sci.Selections.Count == 1) { Toast("복사할 선택이 없어요"); return; } d.Sci.Copy(); });
        Cmds["ctxPaste"] = Ed(d => d.Sci.Paste());
        Cmds["dupLine"] = Ed(DupLine); Cmds["delLine"] = Ed(DelLine);
        Cmds["moveUp"] = Ed(d => d.Sci.ExecuteCmd(Command.MoveSelectedLinesUp));
        Cmds["moveDown"] = Ed(d => d.Sci.ExecuteCmd(Command.MoveSelectedLinesDown));
        Cmds["lineBelow"] = Ed(d => AddLine(d.Sci, false)); Cmds["lineAbove"] = Ed(d => AddLine(d.Sci, true));
        Cmds["toggleComment"] = Ed(ToggleComment);
        Cmds["upper"] = Ed(d => CaseCmd(d, true)); Cmds["lower"] = Ed(d => CaseCmd(d, false));
        Cmds["matchBrace"] = Ed(MatchBrace);
        Cmds["autocomplete"] = Ed(Autocomplete);
        Cmds["colEditor"] = Ed(d => Dialogs.Column(this, d));
        Cmds["gotoLine"] = Ed(d =>
        {
            string v = Dialogs.Input(this, "줄로 이동", "줄 번호 (예: 120 또는 120:5) · 1 ~ " + d.Sci.Lines.Count, (d.Sci.CurrentLine + 1).ToString());
            if (v == null) return;
            string[] p = v.Trim().Split(':');
            int n, c = 1;
            if (p.Length > 1) int.TryParse(p[1].Trim(), out c);
            if (int.TryParse(p[0].Trim(), out n)) GotoLine(d, n - 1, Math.Max(0, c - 1));
        });
        Cmds["toggleBookmark"] = Ed(d => ToggleBookmarkAt(d, d.Sci.CurrentLine));
        Cmds["nextBookmark"] = Ed(d => BookmarkStep(1)); Cmds["prevBookmark"] = Ed(d => BookmarkStep(-1));
        Cmds["clearBookmarks"] = Ed(d => { int n = Bookmarks(d).Count; d.Sci.MarkerDeleteAll(BM); MarkSession(); Toast(n > 0 ? "북마크 " + n + "개를 지웠어요" : "북마크가 없어요"); });
        Cmds["foldToggle"] = Ed(d => FoldToggle());
        Cmds["foldAll"] = Ed(d => { ComputeFolds(d); d.Sci.FoldAll(FoldAction.Contract); });
        Cmds["unfoldAll"] = Ed(d => d.Sci.FoldAll(FoldAction.Expand));

        Regex lead = new Regex(@"^[ \t\u3000]+"), trail = new Regex(@"[ \t\u3000]+$"), both = new Regex(@"^[ \t\u3000]+|[ \t\u3000]+$");
        Cmds["trimLeading"] = Ed(d => TransformLines(d, l => l.Select(x => lead.Replace(x, "")).ToList()));
        Cmds["trimTrailing"] = Ed(d => TransformLines(d, l => l.Select(x => trail.Replace(x, "")).ToList()));
        Cmds["trimBoth"] = Ed(d => TransformLines(d, l => l.Select(x => both.Replace(x, "")).ToList()));
        Cmds["tabsToSpaces"] = Ed(d => { string sp = new string(' ', S.tab); TransformLines(d, l => l.Select(x => x.Replace("\t", sp)).ToList()); });
        Comparison<string> coll = NaturalCompare;
        Cmds["sortAsc"] = Ed(d => TransformLines(d, l => StableSort(l, coll)));
        Cmds["sortDesc"] = Ed(d => TransformLines(d, l => { List<string> r = StableSort(l, coll); r.Reverse(); return r; }));
        Cmds["dedupe"] = Ed(d =>
        {
            int n = 0;
            TransformLines(d, l => { HashSet<string> seen = new HashSet<string>(); List<string> r = new List<string>(); foreach (string x in l) { if (seen.Add(x)) r.Add(x); else n++; } return r; });
            Toast("중복 줄 " + n + "개를 지웠어요");
        });
        Cmds["removeBlank"] = Ed(d => TransformLines(d, l => l.Where(x => x.Trim() != "").ToList()));
    }

    // 줄 정렬 순서: 대소문자를 가리지 않고, 숫자는 크기대로 (item2 < item10). 웹 버전과 같다.
    static readonly CompareInfo SortCi = CultureInfo.GetCultureInfo("ko-KR").CompareInfo;
    const CompareOptions SortOpt = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreWidth | CompareOptions.IgnoreKanaType;
    static bool Dig(char c) { return c >= '0' && c <= '9'; }
    public static int NaturalCompare(string a, string b)
    {
        int i = 0, j = 0;
        while (i < a.Length && j < b.Length)
        {
            bool da = Dig(a[i]), db = Dig(b[j]);
            int i2 = i, j2 = j;
            if (da && db)
            {
                while (i2 < a.Length && Dig(a[i2])) i2++;
                while (j2 < b.Length && Dig(b[j2])) j2++;
                int za = i, zb = j;
                while (za < i2 - 1 && a[za] == '0') za++;
                while (zb < j2 - 1 && b[zb] == '0') zb++;
                if (i2 - za != j2 - zb) return (i2 - za) - (j2 - zb);
                int c = string.CompareOrdinal(a, za, b, zb, i2 - za);
                if (c != 0) return c;
            }
            else if (da != db) return da ? -1 : 1;
            else
            {
                while (i2 < a.Length && !Dig(a[i2])) i2++;
                while (j2 < b.Length && !Dig(b[j2])) j2++;
                int c = SortCi.Compare(a, i, i2 - i, b, j, j2 - j, SortOpt);
                if (c != 0) return c;
            }
            i = i2; j = j2;
        }
        return (a.Length - i) - (b.Length - j);
    }

    static List<string> StableSort(List<string> l, Comparison<string> cmp)
    {
        return l.Select((x, i) => new KeyValuePair<int, string>(i, x)).OrderBy(p => p.Value, Comparer<string>.Create(cmp)).ThenBy(p => p.Key).Select(p => p.Value).ToList();
    }

    // 선택이 걸친 줄 범위
    static void SelLines(Scintilla s, out int l1, out int l2)
    {
        int a = s.SelectionStart, b = s.SelectionEnd;
        l1 = s.LineFromPosition(a); l2 = s.LineFromPosition(b);
        if (l2 > l1 && b == s.Lines[l2].Position) l2--;     // 다음 줄 맨 앞에서 끝난 선택은 그 줄을 치지 않는다
    }

    void DupLine(Doc d)
    {
        Scintilla s = d.Sci;
        int l1, l2; SelLines(s, out l1, out l2);
        int start = s.Lines[l1].Position, end = s.Lines[l2].EndPosition;
        string block = s.GetTextRange(start, end - start);
        int caret = s.CurrentPosition, anchor = s.AnchorPosition;
        bool single = s.Selections.Count == 1;
        string ins = block.EndsWith("\n") ? block : d.Eol + block;
        s.BeginUndoAction();
        s.InsertText(end, ins);
        s.EndUndoAction();
        // 커서(선택)는 새로 생긴 줄로 간다. 이어서 누르면 계속 아래로 복제된다
        int shift = block.EndsWith("\n") ? block.Length : (end - start) + d.Eol.Length;
        if (single) { s.SetSel(anchor + shift, caret + shift); s.ScrollCaret(); }
    }

    void DelLine(Doc d)
    {
        Scintilla s = d.Sci;
        int l1, l2; SelLines(s, out l1, out l2);
        int start = s.Lines[l1].Position, end = s.Lines[l2].EndPosition;
        if (end == s.TextLength && l1 > 0 && !s.GetTextRange(start, end - start).EndsWith("\n")) start = LineEndNoEol(s, l1 - 1);   // 마지막 줄이면 앞 줄바꿈을 지운다
        s.DeleteRange(start, end - start);
        s.GotoPosition(Math.Min(s.Lines[Math.Min(l1, s.Lines.Count - 1)].Position, s.TextLength));
    }

    void AddLine(Scintilla s, bool above)
    {
        int line = s.CurrentLine;
        string t = s.Lines[line].Text, eol = s.EolMode == Eol.Lf ? "\n" : "\r\n";
        int n = 0;
        while (n < t.Length && (t[n] == ' ' || t[n] == '\t')) n++;
        string indent = t.Substring(0, n);
        s.BeginUndoAction();
        if (above)
        {
            int p = s.Lines[line].Position;
            s.InsertText(p, indent + eol);
            s.GotoPosition(p + indent.Length);
        }
        else
        {
            int p = LineEndNoEol(s, line);
            s.InsertText(p, eol + indent);
            s.GotoPosition(p + eol.Length + indent.Length);
        }
        s.EndUndoAction();
        s.ScrollCaret();
    }

    void ToggleComment(Doc d)
    {
        Scintilla s = d.Sci;
        LangDef lang = Langs.Get(d.Lang);
        string ins = lang.LineComment, mark = (lang.LineComment ?? "").TrimEnd();
        if (string.IsNullOrEmpty(mark))
        {
            if (string.IsNullOrEmpty(lang.BlockStart)) { Toast("이 문법은 주석 표시가 없어요"); return; }
            ToggleBlockComment(s, lang.BlockStart, lang.BlockEnd);
            return;
        }
        int l1, l2; SelLines(s, out l1, out l2);
        List<string> lines = new List<string>();
        for (int i = l1; i <= l2; i++) lines.Add(s.Lines[i].Text.TrimEnd('\r', '\n'));
        bool col0 = lang.CommentAtColumnZero;       // ABAP: 줄 맨 앞의 * 만 주석
        bool all = lines.Any(x => x.Trim() != "") && lines.All(x => x.Trim() == "" || (col0 ? x.StartsWith(mark) : x.TrimStart().StartsWith(mark)));
        int minIndent = int.MaxValue;
        foreach (string x in lines) if (x.Trim() != "") minIndent = Math.Min(minIndent, x.Length - x.TrimStart().Length);
        if (minIndent == int.MaxValue) minIndent = 0;
        int a = s.Lines[l1].Position, b = LineEndNoEol(s, l2);
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < lines.Count; i++)
        {
            string x = lines[i];
            if (x.Trim() != "")
            {
                if (all)
                {
                    int p = col0 ? 0 : x.Length - x.TrimStart().Length;
                    int cut = mark.Length;
                    if (!col0 && p + cut < x.Length && x[p + cut] == ' ') cut++;
                    x = x.Substring(0, p) + x.Substring(p + cut);
                }
                else x = col0 ? ins + x : x.Substring(0, minIndent) + ins + x.Substring(minIndent);
            }
            sb.Append(x);
            if (i < lines.Count - 1) sb.Append(d.Eol);
        }
        if (sb.ToString() == s.GetTextRange(a, b - a)) return;       // 빈 줄뿐이면 바꿀 것이 없다
        s.SetTargetRange(a, b);
        s.ReplaceTarget(sb.ToString());
        s.SetSel(a, a + sb.Length);
        if (l1 == l2) s.GotoPosition(a + sb.Length);
    }

    void ToggleBlockComment(Scintilla s, string open, string close)
    {
        int a = s.SelectionStart, b = s.SelectionEnd;
        if (a == b) { int l = s.CurrentLine; a = s.Lines[l].Position; b = LineEndNoEol(s, l); string t0 = s.GetTextRange(a, b - a); a += t0.Length - t0.TrimStart().Length; }
        string t = s.GetTextRange(a, b - a), tt = t.Trim();
        string r;
        if (tt.StartsWith(open) && tt.EndsWith(close) && tt.Length >= open.Length + close.Length)
        {
            string inner = tt.Substring(open.Length, tt.Length - open.Length - close.Length);
            if (inner.StartsWith(" ")) inner = inner.Substring(1);
            if (inner.EndsWith(" ")) inner = inner.Substring(0, inner.Length - 1);
            r = t.Replace(tt, inner);
        }
        else r = open + " " + t + " " + close;
        s.SetTargetRange(a, b);
        s.ReplaceTarget(r);
        s.SetSel(a, a + r.Length);
    }

    static bool WordCh(char c) { return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || c >= '\u00C0'; }

    // 선택이 있으면 선택한 글자만, 없으면 커서가 놓인 낱말만 바꾼다 (문서 전체를 바꾸지 않는다)
    void CaseCmd(Doc d, bool upper)
    {
        Scintilla s = d.Sci;
        bool any = false;
        foreach (Selection x in s.Selections) if (x.End > x.Start) any = true;
        if (any) { s.ExecuteCmd(upper ? Command.Uppercase : Command.Lowercase); return; }
        string t = d.Text;
        int a = Math.Min(s.CurrentPosition, t.Length), b = a;
        while (a > 0 && WordCh(t[a - 1])) a--;
        while (b < t.Length && WordCh(t[b])) b++;
        if (a == b) return;
        string w = t.Substring(a, b - a), r = upper ? w.ToUpper(CultureInfo.InvariantCulture) : w.ToLower(CultureInfo.InvariantCulture);
        if (r == w) return;
        int p = s.CurrentPosition;
        s.SetTargetRange(a, b); s.ReplaceTarget(r);
        s.GotoPosition(p);
    }

    // 줄 묶음 변환. 블록(여러 선택)이면 각 줄의 그 칸에만, 한 덩어리 선택이면 걸친 줄 전체에, 선택이 없으면 문서 전체에
    public void TransformLines(Doc d, Func<List<string>, List<string>> fn)
    {
        Scintilla s = d.Sci;
        List<Selection> sels = s.Selections.Cast<Selection>().Where(x => x.End > x.Start).OrderBy(x => x.Start).ToList();
        if (s.Selections.Count > 1 && sels.Count > 0)
        {
            List<string> parts = sels.Select(x => s.GetTextRange(x.Start, x.End - x.Start)).ToList();
            List<string> res = fn(parts);
            // 줄 수가 줄어드는 변환(중복·빈 줄 제거)은 남은 것을 위에서부터 채우고 나머지 칸은 비운다
            // 바뀌는 칸만 갈아 끼운다: 바뀐 게 없으면 문서가 "수정됨"이 되지 않는다
            int[] st = sels.Select(x => x.Start).ToArray(), en = sels.Select(x => x.End).ToArray();
            s.BeginUndoAction();
            for (int i = st.Length - 1; i >= 0; i--)
            {
                string put = i < res.Count ? res[i] : "";
                if (put == parts[i]) continue;
                s.SetTargetRange(st[i], en[i]);
                s.ReplaceTarget(put);
            }
            s.EndUndoAction();
            return;
        }
        int a, b;
        if (s.SelectionEnd > s.SelectionStart)
        {
            int l1, l2; SelLines(s, out l1, out l2);
            a = s.Lines[l1].Position; b = LineEndNoEol(s, l2);
        }
        else { a = 0; b = s.TextLength; }
        string text = s.GetTextRange(a, b - a);
        List<string> lines = text.Replace("\r\n", "\n").Split('\n').ToList();
        string outText = string.Join(d.Eol, fn(lines).ToArray());
        if (outText == text) return;
        int first = s.FirstVisibleLine;
        bool whole = a == 0 && b == s.TextLength && s.SelectionEnd == s.SelectionStart;
        if (whole) { int p = s.CurrentPosition; ReplaceAllText(s, outText); s.GotoPosition(Math.Min(p, s.TextLength)); s.FirstVisibleLine = first; }      // 북마크를 지키는 쪽으로
        else { s.SetTargetRange(a, b); s.ReplaceTarget(outText); s.SetSel(a, a + outText.Length); }
    }

    // 선택한 부분(여러 선택이면 각각)에, 선택이 없으면 문서 전체에 글 변환을 적용한다
    public bool TransformSelection(Doc d, Func<string, string> fn)
    {
        Scintilla s = d.Sci;
        List<Selection> sels = s.Selections.Cast<Selection>().Where(x => x.End > x.Start).OrderBy(x => x.Start).ToList();
        if (sels.Count == 0)
        {
            string t = d.Text, r = fn(t);
            if (r == null) return false;
            r = FileIO.NormalizeEol(r, d.Eol);
            if (r == t) return true;
            int p = s.CurrentPosition, f = s.FirstVisibleLine;
            ReplaceAllText(s, r);
            s.GotoPosition(Math.Min(p, s.TextLength)); s.FirstVisibleLine = f;
            return true;
        }
        List<string> res = new List<string>(), src = new List<string>();
        foreach (Selection x in sels) { string o = s.GetTextRange(x.Start, x.End - x.Start); string r = fn(o); if (r == null) return false; src.Add(o); res.Add(FileIO.NormalizeEol(r, d.Eol)); }
        int[] st = sels.Select(x => x.Start).ToArray(), en = sels.Select(x => x.End).ToArray();
        s.BeginUndoAction();
        int single = sels.Count == 1 ? sels[0].Start : -1;
        for (int i = st.Length - 1; i >= 0; i--) { if (res[i] == src[i]) continue; s.SetTargetRange(st[i], en[i]); s.ReplaceTarget(res[i]); }
        s.EndUndoAction();
        if (single >= 0) s.SetSel(single, single + res[0].Length);
        return true;
    }

    void Autocomplete(Doc d)
    {
        Scintilla s = d.Sci;
        int pos = s.CurrentPosition, start = s.WordStartPosition(pos, true);
        string prefix = s.GetTextRange(start, pos - start);
        if (prefix.Length == 0) { Toast("글자를 한 자 이상 치고 눌러 주세요"); return; }
        LangDef lang = Langs.Get(d.Lang);
        StringComparison cmp = lang.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        HashSet<string> set = new HashSet<string>(lang.IgnoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        string text = d.Text;
        if (text.Length < 4000000)
            foreach (Match m in Regex.Matches(text, @"[\w가-힣]{2,}"))
                if (m.Index != start && m.Value.StartsWith(prefix, cmp) && m.Value.Length > prefix.Length) { set.Add(m.Value); if (set.Count > 3000) break; }
        if (lang.Words != null) foreach (string w in lang.Words) if (w.StartsWith(prefix, cmp) && w.Length > prefix.Length) set.Add(w);
        if (set.Count == 0) { Toast("맞는 낱말이 없어요"); return; }
        List<string> list = set.ToList();
        list.Sort(StringComparer.OrdinalIgnoreCase);
        s.AutoCOrder = Order.Custom;
        s.AutoCShow(prefix.Length, string.Join(" ", list.Take(400).ToArray()));
    }

    void MatchBrace(Doc d)
    {
        Scintilla s = d.Sci;
        int pos = s.CurrentPosition, bp = -1;
        if (pos < s.TextLength && IsBrace(s.GetCharAt(pos))) bp = pos;
        else if (pos > 0 && IsBrace(s.GetCharAt(pos - 1))) bp = pos - 1;
        if (bp >= 0)
        {
            int m = s.BraceMatch(bp);
            if (m >= 0) { s.GotoPosition(m); s.ScrollCaret(); return; }
        }
        if (BlockMatch(d)) return;
        Toast("짝을 찾지 못했어요");
    }
}
