// CSV 표 편집 컨트롤. index.html 의 "CSV 표 편집" 부분을 옮긴 것이다.
// 표는 직접 그린다(보이는 칸만 그리므로 10만 행도 가볍다). 칸마다 컨트롤이나 객체를 만들지 않는다.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

/// <summary>CSV 읽기·쓰기·정렬 비교. index.html 의 parseCsv / csvField / serializeCsv / detectDelim / tsvField / colName / collator 와 같다.</summary>
public static class CsvCodec
{
    public static List<List<string>> Parse(string text, char del)
    {
        List<List<string>> rows = new List<List<string>>();
        List<string> row = new List<string>();
        StringBuilder f = new StringBuilder();
        int i = 0, n = text.Length;
        bool inq = false;
        while (i < n)
        {
            char c = text[i];
            if (inq)
            {
                if (c == '"')
                {
                    if (i + 1 < n && text[i + 1] == '"') { f.Append('"'); i += 2; continue; }
                    inq = false; i++; continue;
                }
                f.Append(c); i++; continue;
            }
            if (c == '"' && f.Length == 0) { inq = true; i++; continue; }
            if (c == del) { row.Add(f.ToString()); f.Length = 0; i++; continue; }
            if (c == '\n') { row.Add(f.ToString()); rows.Add(row); row = new List<string>(); f.Length = 0; i++; continue; }
            f.Append(c); i++;
        }
        if (f.Length > 0 || row.Count > 0) { row.Add(f.ToString()); rows.Add(row); }
        return rows;
    }

    /// <summary>JS 정규식의 \s 와 같은 글자인지.</summary>
    public static bool IsJsSpace(char c)
    {
        if (c == ' ' || (c >= '\t' && c <= '\r')) return true;
        if (c < '\u00a0') return false;
        return c == '\u00a0' || c == '\u1680' || (c >= '\u2000' && c <= '\u200a') || c == '\u2028' || c == '\u2029' || c == '\u202f' || c == '\u205f' || c == '\u3000' || c == '\ufeff';
    }

    public static string Field(string v, char del)
    {
        bool q = false;
        if (v.Length > 0)
        {
            if (IsJsSpace(v[0]) || IsJsSpace(v[v.Length - 1])) q = true;
            else
            {
                for (int i = 0; i < v.Length; i++)
                {
                    char c = v[i];
                    if (c == '"' || c == '\n' || c == '\r' || c == del) { q = true; break; }
                }
            }
        }
        return q ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    }

    public static string Serialize(IList<List<string>> rows, char del)
    {
        StringBuilder sb = new StringBuilder();
        for (int r = 0; r < rows.Count; r++)
        {
            if (r > 0) sb.Append('\n');
            List<string> row = rows[r];
            for (int c = 0; c < row.Count; c++)
            {
                if (c > 0) sb.Append(del);
                sb.Append(Field(row[c] ?? "", del));
            }
        }
        return sb.ToString();
    }

    public static string TsvField(string v)
    {
        if (v.IndexOfAny(TsvSpecial) < 0) return v;
        return "\"" + v.Replace("\"", "\"\"") + "\"";
    }
    static readonly char[] TsvSpecial = new char[] { '"', '\t', '\n', '\r' };

    /// <summary>구분자 짐작: 파일 이름이 .tsv 면 탭, 아니면 처음 다섯 줄에서 가장 많이 나오는 것(쉼표·탭·세미콜론·세로선 순서).</summary>
    public static char DetectDelimiter(string text, string name)
    {
        if (name != null && name.EndsWith(".tsv", StringComparison.OrdinalIgnoreCase)) return '\t';
        string head = text.Length > 5000 ? text.Substring(0, 5000) : text;
        int end = -1, lines = 0;
        for (int i = 0; i < head.Length; i++)
        {
            if (head[i] == '\n') { lines++; if (lines == 5) { end = i; break; } }
        }
        if (end >= 0) head = head.Substring(0, end);
        char[] cand = new char[] { ',', '\t', ';', '|' };
        char best = ','; int bestN = 0;
        for (int k = 0; k < cand.Length; k++)
        {
            int cnt = 1;
            for (int i = 0; i < head.Length; i++) if (head[i] == cand[k]) cnt++;
            if (cnt > bestN) { bestN = cnt; best = cand[k]; }
        }
        return best;
    }

    public static string ColName(int i)
    {
        string s = ""; i++;
        while (i > 0) { int m = (i - 1) % 26; s = (char)('A' + m) + s; i = (i - 1) / 26; }
        return s;
    }

    // ---- 정렬 비교: JS 의 new Intl.Collator('ko', {numeric:true, sensitivity:'base'}) 를 따라 한다 ----
    // 글자 하나씩 견준다. 갈래 순서는 기호·공백 < 숫자 < 한글 < 한자 < 그 밖의 글자, 숫자 뭉치는 값으로 견주고, 대소문자·악센트는 같다고 본다.
    static readonly CompareInfo Ko = CultureInfo.GetCultureInfo("ko-KR").CompareInfo;
    const CompareOptions BaseOpts = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.IgnoreKanaType | CompareOptions.IgnoreWidth;

    static int CharClass(char c)
    {
        if (c >= '0' && c <= '9') return 1;
        if (c < 0x80) return ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')) ? 4 : 0;
        if ((c >= 0xAC00 && c <= 0xD7A3) || (c >= 0x1100 && c <= 0x11FF) || (c >= 0x3130 && c <= 0x318F) || (c >= 0xA960 && c <= 0xA97F) || (c >= 0xD7B0 && c <= 0xD7FF)) return 2;
        if ((c >= 0x4E00 && c <= 0x9FFF) || (c >= 0x3400 && c <= 0x4DBF) || (c >= 0xF900 && c <= 0xFAFF)) return 3;
        if (char.IsLetter(c) || char.IsSurrogate(c)) return 4;
        return 0;
    }

    /// <summary>정렬용으로 푼 글: 한글 음절을 첫소리·가운뎃소리·끝소리 자모로 푼다(ICU 가 한글을 자모 단위로 견주므로). 같은 열을 여러 번 견줄 때 미리 풀어 두면 빠르다.</summary>
    public static string SortKey(string s)
    {
        if (s == null) return "";
        int i = 0;
        for (; i < s.Length; i++) if (s[i] >= 0xAC00 && s[i] <= 0xD7A3) break;
        if (i == s.Length) return s;
        StringBuilder sb = new StringBuilder(s.Length * 3);
        sb.Append(s, 0, i);
        for (; i < s.Length; i++)
        {
            char c = s[i];
            if (c >= 0xAC00 && c <= 0xD7A3)
            {
                int x = c - 0xAC00, t = x % 28;
                sb.Append((char)(0x1100 + x / 588)).Append((char)(0x1161 + (x % 588) / 28));
                if (t != 0) sb.Append((char)(0x11A7 + t));
            }
            else sb.Append(c);
        }
        return sb.ToString();
    }

    public static int Compare(string a, string b) { return CompareKeys(SortKey(a), SortKey(b)); }

    /// <summary>SortKey 로 푼 글 둘을 견준다.</summary>
    public static int CompareKeys(string a, string b)
    {
        int i = 0, j = 0, na = a.Length, nb = b.Length;
        while (i < na && j < nb)
        {
            char ca = a[i], cb = b[j];
            int ka = CharClass(ca), kb = CharClass(cb);
            if (ka != kb) return ka < kb ? -1 : 1;
            if (ka == 1)
            {
                int i2 = i, j2 = j;
                while (i2 < na && a[i2] >= '0' && a[i2] <= '9') i2++;
                while (j2 < nb && b[j2] >= '0' && b[j2] <= '9') j2++;
                int si = i, sj = j;
                while (si < i2 - 1 && a[si] == '0') si++;
                while (sj < j2 - 1 && b[sj] == '0') sj++;
                int la = i2 - si, lb = j2 - sj;
                if (la != lb) return la < lb ? -1 : 1;
                for (int k = 0; k < la; k++) { if (a[si + k] != b[sj + k]) return a[si + k] < b[sj + k] ? -1 : 1; }
                i = i2; j = j2; continue;
            }
            if (ca != cb)
            {
                // 조합형 자모(첫소리 < 가운뎃소리 < 끝소리)는 코드 순서가 곧 정렬 순서
                if (ca >= 0x1100 && ca <= 0x11FF && cb >= 0x1100 && cb <= 0x11FF) return ca < cb ? -1 : 1;
                int r = Ko.Compare(a, i, 1, b, j, 1, BaseOpts);
                if (r != 0) return r < 0 ? -1 : 1;
            }
            i++; j++;
        }
        if (i < na) return 1;
        if (j < nb) return -1;
        return 0;
    }
}

public class CsvGrid : UserControl
{
    // ---------- 자료 ----------
    List<List<string>> rows = new List<List<string>>();
    int cols = 1;
    bool trailingNl;
    char delim = ',';
    string eol = "\n";
    int cellR = -1, cellC = -1;      // grid.cell (없으면 -1)
    int selRow = -1;                 // grid.sel (행 번호를 눌러 고른 행)
    bool hasRange; int rgR0, rgC0, rgR1, rgC1; // grid.range (시작 칸, 끝 칸)
    bool headerRow = true;
    List<int> colW = new List<int>();

    // ---------- 실행 취소 ----------
    abstract class Act { public abstract void Do(CsvGrid g); public abstract void Undo(CsvGrid g); }
    sealed class SpliceAct : Act
    {
        public int Index; public List<List<string>> Removed, Inserted;
        public override void Do(CsvGrid g) { g.rows.RemoveRange(Index, Removed.Count); g.rows.InsertRange(Index, Inserted); }
        public override void Undo(CsvGrid g) { g.rows.RemoveRange(Index, Inserted.Count); g.rows.InsertRange(Index, Removed); }
    }
    sealed class ColInsAct : Act
    {
        public int At; int[] oldLen;
        public override void Do(CsvGrid g)
        {
            int n = g.rows.Count; oldLen = new int[n];
            for (int i = 0; i < n; i++) { List<string> r = g.rows[i]; oldLen[i] = r.Count; while (r.Count < At) r.Add(""); r.Insert(At, ""); }
            if (At <= g.colW.Count) g.colW.Insert(At, DefaultColW);
        }
        public override void Undo(CsvGrid g)
        {
            for (int i = 0; i < g.rows.Count; i++) { List<string> r = g.rows[i]; r.RemoveAt(At); if (oldLen[i] < r.Count) r.RemoveRange(oldLen[i], r.Count - oldLen[i]); }
            if (At < g.colW.Count) g.colW.RemoveAt(At);
        }
    }
    sealed class ColDelAct : Act
    {
        public int C; string[] vals; int w;
        public override void Do(CsvGrid g)
        {
            int n = g.rows.Count; vals = new string[n];
            for (int i = 0; i < n; i++) { List<string> r = g.rows[i]; if (C < r.Count) { vals[i] = r[C]; r.RemoveAt(C); } }
            w = C < g.colW.Count ? g.colW[C] : DefaultColW;
            if (C < g.colW.Count) g.colW.RemoveAt(C);
        }
        public override void Undo(CsvGrid g)
        {
            for (int i = 0; i < g.rows.Count; i++) if (vals[i] != null) g.rows[i].Insert(C, vals[i]);
            if (C <= g.colW.Count) g.colW.Insert(C, w);
        }
    }
    sealed class PermAct : Act
    {
        public int Start; public int[] Perm; // 새 자리 i 에 옛 자리 Perm[i] 의 행이 온다
        public override void Do(CsvGrid g)
        {
            List<string>[] old = new List<string>[Perm.Length];
            for (int i = 0; i < Perm.Length; i++) old[i] = g.rows[Start + i];
            for (int i = 0; i < Perm.Length; i++) g.rows[Start + i] = old[Perm[i]];
        }
        public override void Undo(CsvGrid g)
        {
            List<string>[] cur = new List<string>[Perm.Length];
            for (int i = 0; i < Perm.Length; i++) cur[i] = g.rows[Start + i];
            for (int i = 0; i < Perm.Length; i++) g.rows[Start + Perm[i]] = cur[i];
        }
    }
    const int UndoMax = 200;
    List<Act> undo = new List<Act>(), redo = new List<Act>();

    // ---------- 화면 ----------
    public static float UiScale = 1f;   // 화면 배율 (150% 면 1.5)
    static int Px(int n) { return (int)Math.Round(n * UiScale); }
    const int DefaultColW = 80, MinColW = 24;
    static int MaxColW { get { return Px(360); } }
    Canvas canvas; VScrollBar vbar; HScrollBar hbar; EditBox editor;
    Panel tools; FlowLayoutPanel flow; ComboBox cbDelim; CheckBox chkHeader; Label lblNote; Button btnBack;
    List<Button> toolButtons = new List<Button>();
    ContextMenuStrip menu;
    Font gridFont, boldFont;
    Color cBack = Color.White, cFore = ColorTranslator.FromHtml("#1f2328"), cLine = ColorTranslator.FromHtml("#dcdfe5"),
          cAccent = ColorTranslator.FromHtml("#2563eb"), cSel = Color.FromArgb(56, 37, 99, 235), cMuted = ColorTranslator.FromHtml("#6b7280");
    Color cPanel, cPanel2, cSelBlend, cAccentSoft;
    int rowH = 22, rnW = 44;
    bool editing, committing, syncing;
    int editR, editC;
    // 끌기
    int dragMode; // 0 없음, 1 칸, 2 행, 3 열, 4 열 너비
    int dragR, dragC, dragX, dragW; bool dragOn;

    static readonly char[] DelimChars = new char[] { ',', '\t', ';', '|' };

    public event EventHandler Changed;
    /// <summary>"텍스트로 돌아가기" 단추를 눌렀을 때.</summary>
    public event EventHandler BackToTextRequested;
    /// <summary>알림 글(웹판의 toast). 구독자가 없으면 표시줄의 메모 자리에 보여준다.</summary>
    public event Action<string> Notify;

    public CsvGrid()
    {
        gridFont = new Font("Consolas", 9.75f);
        boldFont = new Font(gridFont, FontStyle.Bold);
        rows.Add(new List<string>(new string[] { "" })); RecalcCols();

        canvas = new Canvas(this); canvas.Dock = DockStyle.Fill; canvas.TabIndex = 0;
        vbar = new VScrollBar(); vbar.Dock = DockStyle.Right;
        hbar = new HScrollBar(); hbar.Dock = DockStyle.Bottom;
        vbar.ValueChanged += delegate { if (!syncing) { CommitEdit(); canvas.Invalidate(); } };
        hbar.ValueChanged += delegate { if (!syncing) { CommitEdit(); canvas.Invalidate(); } };
        editor = new EditBox(this); editor.Visible = false; editor.Multiline = true; editor.WordWrap = false; editor.BorderStyle = BorderStyle.FixedSingle;
        editor.LostFocus += delegate { if (editing && !committing) CommitEdit(); };
        canvas.Controls.Add(editor);

        tools = new Panel(); tools.Dock = DockStyle.Top; tools.Height = 34;
        tools.Paint += delegate(object s, PaintEventArgs e) { using (Pen p = new Pen(cLine)) e.Graphics.DrawLine(p, 0, tools.Height - 1, tools.Width, tools.Height - 1); };
        flow = new FlowLayoutPanel(); flow.Padding = new Padding(6, 4, 0, 0);
        AddToolButton("행 추가", delegate { csvAddRow(); });
        AddToolButton("행 삭제", delegate { csvDelRow(); });
        AddToolButton("열 추가", delegate { csvAddCol(); });
        AddToolButton("열 삭제", delegate { csvDelCol(); });
        Label lb = new Label(); lb.Text = "구분자"; lb.AutoSize = true; lb.Margin = new Padding(10, 6, 2, 0); flow.Controls.Add(lb);
        cbDelim = new ComboBox(); cbDelim.DropDownStyle = ComboBoxStyle.DropDownList; cbDelim.Width = 96; cbDelim.Margin = new Padding(2, 2, 2, 0); cbDelim.FlatStyle = FlatStyle.Flat; cbDelim.TabStop = false;
        cbDelim.Items.AddRange(new object[] { "쉼표 ,", "탭", "세미콜론 ;", "세로선 |" }); cbDelim.SelectedIndex = 0;
        cbDelim.SelectedIndexChanged += delegate { if (!syncing && cbDelim.SelectedIndex >= 0) { Delimiter = DelimChars[cbDelim.SelectedIndex]; canvas.Focus(); } };
        flow.Controls.Add(cbDelim);
        chkHeader = new CheckBox(); chkHeader.Text = "첫 행 머리글"; chkHeader.Checked = true; chkHeader.AutoSize = true; chkHeader.Margin = new Padding(10, 5, 2, 0); chkHeader.TabStop = false;
        chkHeader.CheckedChanged += delegate { if (!syncing) { HeaderRow = chkHeader.Checked; canvas.Focus(); } };
        flow.Controls.Add(chkHeader);
        lblNote = new Label(); lblNote.AutoSize = true; lblNote.Margin = new Padding(10, 6, 2, 0); flow.Controls.Add(lblNote);
        btnBack = new NoFocusButton(); btnBack.Text = "텍스트로 돌아가기"; btnBack.FlatStyle = FlatStyle.Flat; btnBack.AutoSize = true; btnBack.AutoSizeMode = AutoSizeMode.GrowAndShrink; btnBack.Margin = new Padding(2, 0, 2, 0); btnBack.Padding = new Padding(4, 1, 4, 1);
        btnBack.Click += delegate { CommitEdit(); if (BackToTextRequested != null) BackToTextRequested(this, EventArgs.Empty); };
        toolButtons.Add(btnBack);
        FlowLayoutPanel backWrap = new FlowLayoutPanel(); backWrap.Padding = new Padding(0, 4, 6, 0); backWrap.Controls.Add(btnBack);
        tools.Controls.Add(flow); tools.Controls.Add(backWrap);

        if (UiScale != 1f) tools.Scale(new SizeF(UiScale, UiScale));
        new ToolRow(tools, flow, backWrap, tools.Height, Px(4));
        Controls.Add(canvas); Controls.Add(vbar); Controls.Add(hbar); Controls.Add(tools);
        // 도킹 순서: 표시줄(위) → 가로 막대(아래) → 세로 막대(오른쪽) → 표
        tools.SendToBack(); hbar.BringToFront(); vbar.BringToFront(); canvas.BringToFront();

        BuildMenu();
        ApplyTheme(cBack, cFore, cLine, cAccent, cSel, cMuted, gridFont);
        UpdateNote();
    }

    void AddToolButton(string text, EventHandler h)
    {
        Button b = new NoFocusButton(); b.Text = text; b.FlatStyle = FlatStyle.Flat; b.AutoSize = true; b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        b.Margin = new Padding(2, 0, 2, 0); b.Padding = new Padding(4, 1, 4, 1);
        b.Click += delegate(object s, EventArgs e) { h(s, e); canvas.Focus(); };
        toolButtons.Add(b); flow.Controls.Add(b);
    }

    void BuildMenu()
    {
        menu = new ContextMenuStrip();
        menu.Items.Add(MenuItem("잘라내기", "Ctrl+X", delegate { Cut(); }));
        menu.Items.Add(MenuItem("복사", "Ctrl+C", delegate { Copy(); }));
        menu.Items.Add(MenuItem("붙여넣기", "Ctrl+V", delegate { Paste(); }));
        menu.Items.Add(MenuItem("지우기", "Delete", delegate { DeleteSelection(); }));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(MenuItem("행 추가", null, delegate { csvAddRow(); }));
        menu.Items.Add(MenuItem("행 삭제", null, delegate { csvDelRow(); }));
        menu.Items.Add(MenuItem("열 추가", null, delegate { csvAddCol(); }));
        menu.Items.Add(MenuItem("열 삭제", null, delegate { csvDelCol(); }));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(MenuItem("이 열로 오름차순 정렬", null, delegate { csvSortAsc(); }));
        menu.Items.Add(MenuItem("이 열로 내림차순 정렬", null, delegate { csvSortDesc(); }));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(MenuItem("모두 선택", "Ctrl+A", delegate { SelectAll(); }));
        menu.Items.Add(MenuItem("실행 취소", "Ctrl+Z", delegate { Undo(); }));
        menu.Items.Add(MenuItem("다시 실행", "Ctrl+Y", delegate { Redo(); }));
        canvas.ContextMenuStrip = menu;
    }
    static ToolStripMenuItem MenuItem(string text, string key, EventHandler h)
    {
        ToolStripMenuItem m = new ToolStripMenuItem(text, null, h);
        if (key != null) m.ShortcutKeyDisplayString = key;
        return m;
    }
    /// <summary>오른쪽 단추 메뉴(시험·확장용).</summary>
    public ContextMenuStrip GridMenu { get { return menu; } }

    // ---------- 공개 속성 ----------
    public int RowCount { get { return rows.Count; } }
    public int ColCount { get { return cols; } }
    public bool HeaderRow
    {
        get { return headerRow; }
        set
        {
            if (headerRow == value) return;
            CommitEdit(); headerRow = value;
            syncing = true; chkHeader.Checked = value; syncing = false;
            UpdateScroll(); canvas.Invalidate();
        }
    }
    /// <summary>구분자. 바꾸면 같은 표를 새 구분자로 다시 쓴다(Changed 발생).</summary>
    public char Delimiter
    {
        get { return delim; }
        set
        {
            if (delim == value) return;
            CommitEdit(); delim = value; SyncDelimBox(); OnChanged();
        }
    }
    /// <summary>불러온 글의 줄바꿈("\n" 또는 "\r\n"). GetText 가 같은 것으로 돌려준다.</summary>
    public string LineEnding { get { return eol; } set { eol = value == "\r\n" ? "\r\n" : "\n"; } }
    public bool CanUndo { get { return undo.Count > 0; } }
    public bool CanRedo { get { return redo.Count > 0; } }
    public bool IsEditing { get { return editing; } }
    public bool HasCurrentCell { get { return cellR >= 0; } }
    public int CurrentRow { get { return cellR; } }
    public int CurrentCol { get { return cellC; } }
    public bool HasRange { get { return hasRange; } }
    /// <summary>범위 선택의 네모(r0,c0,r1,c1 순서, 작은 쪽이 먼저). 없으면 null.</summary>
    public int[] RangeBox { get { if (!hasRange) return null; return new int[] { Math.Min(rgR0, rgR1), Math.Min(rgC0, rgC1), Math.Max(rgR0, rgR1), Math.Max(rgC0, rgC1) }; } }
    public string EditText { get { return editor.Text.Replace("\r\n", "\n"); } set { editor.Text = (value ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n"); } }
    public string NoteText { get { return lblNote.Text; } }

    void SyncDelimBox()
    {
        syncing = true;
        int idx = Array.IndexOf(DelimChars, delim);
        cbDelim.SelectedIndex = idx; // 목록에 없는 구분자면 빈 칸
        syncing = false;
    }

    // ---------- 불러오기 / 내보내기 ----------
    public void LoadText(string text) { LoadText(text, null); }
    /// <summary>파일 이름이 .tsv 면 탭으로 읽는다(웹판 detectDelim 과 같음).</summary>
    public void LoadText(string text, string fileName)
    {
        if (text == null) text = "";
        string t = text.IndexOf('\r') >= 0 ? text.Replace("\r\n", "\n") : text;
        LoadCore(text, CsvCodec.DetectDelimiter(t, fileName));
    }
    public void LoadText(string text, char delimiter) { LoadCore(text ?? "", delimiter); }

    void LoadCore(string text, char del)
    {
        CancelEdit();
        eol = text.IndexOf("\r\n", StringComparison.Ordinal) >= 0 ? "\r\n" : "\n";
        string v = eol == "\r\n" ? text.Replace("\r\n", "\n") : text;
        delim = del;
        trailingNl = v.EndsWith("\n", StringComparison.Ordinal);
        rows = CsvCodec.Parse(trailingNl ? v.Substring(0, v.Length - 1) : v, del);
        if (rows.Count == 0) rows.Add(new List<string>(new string[] { "" }));
        RecalcCols();
        selRow = -1; cellR = cellC = -1; hasRange = false;
        undo.Clear(); redo.Clear();
        SyncDelimBox();
        AutoSizeColumns();
        syncing = true; vbar.Value = 0; hbar.Value = 0; syncing = false;
        Redraw();
    }

    /// <summary>칸 편집을 끝내지 않고 지금 글을 읽는다 (치고 있는 칸의 글 포함). 임시 저장용.</summary>
    public string PeekText()
    {
        IList<List<string>> src = rows;
        if (editing && editR < rows.Count)
        {
            List<List<string>> copy = new List<List<string>>(rows);
            List<string> row = new List<string>(rows[editR]);
            while (row.Count <= editC) row.Add("");
            row[editC] = editor.Text.Replace("\r\n", "\n");
            copy[editR] = row;
            src = copy;
        }
        string s = CsvCodec.Serialize(src, delim) + (trailingNl ? "\n" : "");
        return eol == "\r\n" ? s.Replace("\n", "\r\n") : s;
    }

    public string GetText()
    {
        CommitEdit();
        string s = CsvCodec.Serialize(rows, delim) + (trailingNl ? "\n" : "");
        return eol == "\r\n" ? s.Replace("\n", "\r\n") : s;
    }

    public string GetCell(int r, int c)
    {
        if (r < 0 || r >= rows.Count) return "";
        List<string> row = rows[r];
        return c >= 0 && c < row.Count ? (row[c] ?? "") : "";
    }
    /// <summary>칸 하나를 고친다(칸에 직접 입력한 것과 같다).</summary>
    public void SetCell(int r, int c, string v)
    {
        if (r < 0 || r >= rows.Count || c < 0) return;
        if (v == null) v = "";
        List<string> row = rows[r];
        if (c < row.Count && row[c] == v) return;
        List<string> nr = new List<string>(row);
        while (nr.Count <= c) nr.Add("");
        nr[c] = v;
        Splice(r, 1, One(nr));
        AfterEdit();
    }

    // ---------- 편집의 뼈대 ----------
    static List<List<string>> One(List<string> r) { List<List<string>> l = new List<List<string>>(1); l.Add(r); return l; }
    List<string> BlankRow() { List<string> r = new List<string>(cols); for (int i = 0; i < cols; i++) r.Add(""); return r; }

    void Run(Act a)
    {
        a.Do(this);
        undo.Add(a); if (undo.Count > UndoMax) undo.RemoveAt(0);
        redo.Clear();
    }
    void Splice(int index, int removeCount, List<List<string>> inserted)
    {
        SpliceAct a = new SpliceAct(); a.Index = index; a.Removed = rows.GetRange(index, removeCount); a.Inserted = inserted;
        Run(a);
    }
    void RecalcCols()
    {
        int m = 1;
        for (int i = 0; i < rows.Count; i++) if (rows[i].Count > m) m = rows[i].Count;
        cols = m;
        while (colW.Count < cols) colW.Add(DefaultColW);
        if (colW.Count > cols) colW.RemoveRange(cols, colW.Count - cols);
    }
    void AfterEdit()
    {
        RecalcCols(); ClampState(); Redraw(); OnChanged();
    }
    void ClampState()
    {
        if (cellR >= rows.Count || cellC >= cols) { cellR = cellC = -1; }
        if (selRow >= rows.Count) selRow = -1;
        if (hasRange)
        {
            rgR0 = Math.Min(rgR0, rows.Count - 1); rgR1 = Math.Min(rgR1, rows.Count - 1);
            rgC0 = Math.Min(rgC0, cols - 1); rgC1 = Math.Min(rgC1, cols - 1);
        }
    }
    void Redraw() { UpdateNote(); UpdateScroll(); canvas.Invalidate(); }
    void OnChanged() { if (Changed != null) Changed(this, EventArgs.Empty); }
    void Toast(string msg)
    {
        if (Notify != null) Notify(msg); else lblNote.Text = msg;
    }
    void UpdateNote() { lblNote.Text = rows.Count.ToString("N0") + "행 × " + cols + "열"; }

    public void Undo()
    {
        if (editing) { CancelEdit(); return; }
        if (undo.Count == 0) return;
        Act a = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1);
        a.Undo(this); redo.Add(a);
        hasRange = false; selRow = -1; AfterEdit();
    }
    public void Redo()
    {
        CommitEdit();
        if (redo.Count == 0) return;
        Act a = redo[redo.Count - 1]; redo.RemoveAt(redo.Count - 1);
        a.Do(this); undo.Add(a);
        hasRange = false; selRow = -1; AfterEdit();
    }

    // ---------- 선택 ----------
    public void SetCurrentCell(int r, int c)
    {
        CommitEdit();
        if (r < 0 || c < 0 || r >= rows.Count || c >= cols) { cellR = cellC = -1; }
        else { cellR = r; cellC = c; EnsureVisible(r, c); }
        hasRange = false; selRow = -1; canvas.Invalidate();
    }
    public void SetRange(int r0, int c0, int r1, int c1)
    {
        CommitEdit();
        rgR0 = Clamp(r0, 0, rows.Count - 1); rgR1 = Clamp(r1, 0, rows.Count - 1);
        rgC0 = Clamp(c0, 0, cols - 1); rgC1 = Clamp(c1, 0, cols - 1);
        hasRange = true; selRow = -1; canvas.Invalidate();
    }
    public void ClearRange() { if (hasRange) { hasRange = false; canvas.Invalidate(); } }
    public void SelectAll() { SetRange(0, 0, rows.Count - 1, cols - 1); }
    /// <summary>행 번호를 누른 것과 같다.</summary>
    public void SelectRow(int r) { if (r < 0 || r >= rows.Count) return; SetRange(r, 0, r, cols - 1); selRow = r; cellR = r; cellC = 0; }
    /// <summary>열 머리글을 누른 것과 같다.</summary>
    public void SelectColumn(int c) { if (c < 0 || c >= cols) return; SetRange(0, c, rows.Count - 1, c); cellR = cellR >= 0 ? cellR : 0; cellC = c; }
    static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }

    /// <summary>선택 범위를 탭 구분 글로(웹판 rangeText). 범위가 없으면 지금 칸.</summary>
    public string RangeText()
    {
        int[] b = RangeBox;
        if (b == null) { if (cellR < 0) return ""; b = new int[] { cellR, cellC, cellR, cellC }; }
        StringBuilder sb = new StringBuilder();
        for (int r = b[0]; r <= b[2]; r++)
        {
            if (r > b[0]) sb.Append('\n');
            for (int c = b[1]; c <= b[3]; c++) { if (c > b[1]) sb.Append('\t'); sb.Append(CsvCodec.TsvField(GetCell(r, c))); }
        }
        return sb.ToString();
    }

    void RangeClear()
    {
        int[] b = RangeBox; if (b == null) return;
        int r1 = Math.Min(b[2], rows.Count - 1); if (r1 < b[0]) return;
        List<List<string>> ins = new List<List<string>>(r1 - b[0] + 1);
        for (int r = b[0]; r <= r1; r++)
        {
            List<string> nr = new List<string>(rows[r]);
            for (int c = b[1]; c <= b[3] && c < nr.Count; c++) nr[c] = "";
            ins.Add(nr);
        }
        Splice(b[0], ins.Count, ins);
        AfterEdit();
    }
    /// <summary>Delete 키: 범위(없으면 지금 칸)를 비운다.</summary>
    public void DeleteSelection()
    {
        CommitEdit();
        if (hasRange) RangeClear(); else if (cellR >= 0) SetCell(cellR, cellC, "");
    }

    /// <summary>붙여넣기(웹판 gridPaste): 탭·줄바꿈으로 나뉜 글을 범위의 왼쪽 위 칸(없으면 지금 칸)부터 채운다. 모자라는 행·열은 늘린다.</summary>
    public void PasteText(string text)
    {
        CommitEdit();
        int[] b = RangeBox;
        if (b == null && cellR < 0) return;
        text = (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');
        if (text.EndsWith("\n", StringComparison.Ordinal)) text = text.Substring(0, text.Length - 1);
        List<List<string>> data = CsvCodec.Parse(text, '\t');
        if (data.Count == 0) data.Add(new List<string>(new string[] { "" }));
        int r0 = b != null ? b[0] : cellR, c0 = b != null ? b[1] : cellC, w = 1;
        for (int i = 0; i < data.Count; i++) if (data[i].Count > w) w = data[i].Count;
        bool one = data.Count == 1 && w == 1;
        int rEnd = (one && b != null) ? b[2] : r0 + data.Count - 1;
        int exist = Math.Min(rows.Count, rEnd + 1) - r0;
        List<List<string>> ins = new List<List<string>>(rEnd - r0 + 1);
        for (int r = r0; r <= rEnd; r++) ins.Add(r < rows.Count ? new List<string>(rows[r]) : BlankRow());
        if (one && b != null)
        {
            string v = data[0][0] ?? "";
            for (int r = b[0]; r <= b[2]; r++) for (int c = b[1]; c <= b[3]; c++) Put(ins[r - r0], c, v);
        }
        else
        {
            for (int i = 0; i < data.Count; i++) for (int j = 0; j < data[i].Count; j++) Put(ins[i], c0 + j, data[i][j]);
        }
        Splice(r0, exist, ins);
        RecalcCols();
        if (!(one && b != null)) { rgR0 = r0; rgC0 = c0; rgR1 = r0 + data.Count - 1; rgC1 = c0 + w - 1; hasRange = true; selRow = -1; }
        AfterEdit();
    }
    static void Put(List<string> row, int c, string v) { while (row.Count <= c) row.Add(""); row[c] = v; }

    public void Copy() { CopyCore(false); }
    public void Cut() { CopyCore(true); }
    void CopyCore(bool cut)
    {
        CommitEdit();
        if (!hasRange && cellR < 0) return;
        string t = RangeText();
        int[] b = RangeBox ?? new int[] { cellR, cellC, cellR, cellC };
        try
        {
            // 행 사이는 CRLF(메모장·엑셀이 읽는 꼴), 칸 안의 줄바꿈은 따옴표 안에 그대로
            if (t.Length == 0) Clipboard.Clear(); else Clipboard.SetText(ClipText(b), TextDataFormat.UnicodeText);
        }
        catch (Exception) { Toast("복사하지 못했어요"); return; }
        Toast((b[2] - b[0] + 1).ToString("N0") + "행 × " + (b[3] - b[1] + 1) + "열을 " + (cut ? "잘라냈어요" : "복사했어요"));
        if (cut) { if (hasRange) RangeClear(); else SetCell(cellR, cellC, ""); }
    }
    string ClipText(int[] b)
    {
        StringBuilder sb = new StringBuilder();
        for (int r = b[0]; r <= b[2]; r++)
        {
            if (r > b[0]) sb.Append("\r\n");
            for (int c = b[1]; c <= b[3]; c++) { if (c > b[1]) sb.Append('\t'); sb.Append(CsvCodec.TsvField(GetCell(r, c))); }
        }
        return sb.ToString();
    }
    public void Paste()
    {
        string t = null;
        try { if (Clipboard.ContainsText()) t = Clipboard.GetText(TextDataFormat.UnicodeText); } catch (Exception) { }
        if (t == null) return;
        PasteText(t);
    }

    // ---------- CSV_OPS (웹판과 같은 이름) ----------
    public void csvAddRow()
    {
        CommitEdit(); hasRange = false;
        int at = cellR >= 0 ? cellR + 1 : rows.Count;
        Splice(at, 0, One(BlankRow()));
        cellR = at; cellC = 0; selRow = -1;
        AfterEdit(); EnsureVisible(at, 0);
    }
    public void csvDelRow()
    {
        CommitEdit(); hasRange = false;
        int r = selRow >= 0 ? selRow : cellR;
        if (r < 0 || r >= rows.Count) { canvas.Invalidate(); Toast("지울 행의 칸을 먼저 눌러주세요"); return; }
        List<List<string>> ins = new List<List<string>>();
        if (rows.Count == 1) ins.Add(new List<string>(new string[] { "" }));
        Splice(r, 1, ins);
        selRow = -1; cellR = cellC = -1;
        AfterEdit();
    }
    public void csvAddCol()
    {
        CommitEdit(); hasRange = false;
        int at = cellR >= 0 ? cellC + 1 : cols;
        ColInsAct a = new ColInsAct(); a.At = at; Run(a);
        AfterEdit();
    }
    public void csvDelCol()
    {
        CommitEdit(); hasRange = false;
        if (cellR < 0) { canvas.Invalidate(); Toast("지울 열의 칸을 먼저 눌러주세요"); return; }
        if (cols <= 1) { canvas.Invalidate(); return; }
        ColDelAct a = new ColDelAct(); a.C = cellC; Run(a);
        cellR = cellC = -1;
        AfterEdit();
    }
    /// <summary>지금 칸의 열로 정렬(웹판의 줄 정렬과 같은 비교). 첫 행 머리글이 켜져 있으면 첫 행은 그대로 둔다.</summary>
    public void csvSortAsc() { SortBy(false); }
    public void csvSortDesc() { SortBy(true); }
    void SortBy(bool desc)
    {
        CommitEdit(); hasRange = false;
        if (cellR < 0) { canvas.Invalidate(); Toast("정렬할 열의 칸을 먼저 눌러주세요"); return; }
        int c = cellC, start = headerRow ? 1 : 0, n = rows.Count - start;
        if (n < 2) { canvas.Invalidate(); return; }
        string[] keys = new string[n];
        for (int i = 0; i < n; i++) keys[i] = CsvCodec.SortKey(GetCell(start + i, c));
        int[] perm = new int[n];
        for (int i = 0; i < n; i++) perm[i] = i;
        Array.Sort(perm, delegate(int x, int y) { int d = CsvCodec.CompareKeys(keys[x], keys[y]); return d != 0 ? d : x.CompareTo(y); });
        if (desc) Array.Reverse(perm);
        bool same = true;
        for (int i = 0; i < n; i++) if (perm[i] != i) { same = false; break; }
        if (same) { canvas.Invalidate(); return; }
        PermAct a = new PermAct(); a.Start = start; a.Perm = perm; Run(a);
        selRow = -1;
        AfterEdit();
    }

    // ---------- 칸 편집 ----------
    /// <summary>지금 칸을 고치기 시작한다. initial 이 null 이면 원래 글을 그대로 두고, 아니면 그 글로 바꿔 시작한다(글자를 쳐서 시작할 때).</summary>
    public void BeginEdit(string initial)
    {
        if (editing) CommitEdit();
        if (cellR < 0) return;
        hasRange = false;
        EnsureVisible(cellR, cellC);
        editR = cellR; editC = cellC; editing = true;
        string v = initial ?? GetCell(cellR, cellC);
        editor.Font = (headerRow && cellR == 0) ? boldFont : gridFont;
        editor.Text = v.Replace("\n", "\r\n");
        PlaceEditor();
        editor.Visible = true; editor.BringToFront();
        if (canvas.IsHandleCreated && canvas.Visible) editor.Focus();
        editor.SelectionStart = editor.TextLength; editor.SelectionLength = 0;
        canvas.Invalidate();
    }
    public void BeginEdit() { BeginEdit(null); }
    void PlaceEditor()
    {
        Rectangle rc = CellRect(editR, editC);
        string t = editor.Text;
        int lines = 1; for (int i = 0; i < t.Length; i++) if (t[i] == '\n') lines++;
        int w = Math.Max(rc.Width + 1, Math.Min(MeasureText(t.Length > 400 ? t.Substring(0, 400) : t, editor.Font) + 24, Math.Max(rc.Width + 1, canvas.ClientSize.Width - rc.X - 2)));
        int h = lines > 1 ? Math.Min(lines, 8) * (rowH - 4) + 8 : rowH + 1;
        editor.ScrollBars = lines > 8 ? ScrollBars.Vertical : ScrollBars.None;
        editor.SetBounds(rc.X, rc.Y, w, h);
    }
    public void CommitEdit()
    {
        if (!editing || committing) return;
        committing = true;
        string v = editor.Text.Replace("\r\n", "\n");
        editing = false; editor.Visible = false;
        committing = false;
        if (canvas.IsHandleCreated && editor.Focused) canvas.Focus();
        if (editR < rows.Count) SetCell(editR, editC, v);
        canvas.Invalidate();
    }
    public void CancelEdit()
    {
        if (!editing) return;
        committing = true; editing = false; editor.Visible = false; committing = false;
        if (canvas.IsHandleCreated) canvas.Focus();
        canvas.Invalidate();
    }

    // ---------- 키 ----------
    /// <summary>표에 초점이 있을 때의 키 처리. 처리했으면 true. (시험에서 키 입력을 흉내 낼 때도 이것을 부른다.)</summary>
    public bool HandleKey(Keys keyData)
    {
        Keys k = keyData & Keys.KeyCode;
        bool ctrl = (keyData & Keys.Control) != 0, shift = (keyData & Keys.Shift) != 0, alt = (keyData & Keys.Alt) != 0;
        if (editing) return HandleEditKey(k, ctrl, shift, alt);
        if (ctrl && !alt)
        {
            if (shift) { if (k == Keys.Z) { Redo(); return true; } return false; }
            switch (k)
            {
                case Keys.A: SelectAll(); return true;
                case Keys.C: Copy(); return true;
                case Keys.X: Cut(); return true;
                case Keys.V: Paste(); return true;
                case Keys.Z: Undo(); return true;
                case Keys.Y: Redo(); return true;
                case Keys.Home: MoveTo(0, 0, false); return true;
                case Keys.End: MoveTo(rows.Count - 1, cols - 1, false); return true;
            }
            return false;
        }
        if (alt) return false;
        int page = Math.Max(1, VisibleRows() - 1);
        switch (k)
        {
            case Keys.Up: MoveBy(-1, 0, shift); return true;
            case Keys.Down: MoveBy(1, 0, shift); return true;
            case Keys.Left: MoveBy(0, -1, shift); return true;
            case Keys.Right: MoveBy(0, 1, shift); return true;
            case Keys.PageUp: MoveBy(-page, 0, shift); return true;
            case Keys.PageDown: MoveBy(page, 0, shift); return true;
            case Keys.Home: MoveBy(0, -cols, shift); return true;
            case Keys.End: MoveBy(0, cols, shift); return true;
            case Keys.Enter: MoveBy(shift ? -1 : 1, 0, false); return true;
            case Keys.Tab: TabMove(shift); return true;
            case Keys.F2: if (cellR >= 0) BeginEdit(null); return true;
            case Keys.Delete:
            case Keys.Back: DeleteSelection(); return true;
            case Keys.Escape: ClearRange(); return true;
        }
        return false;
    }
    bool HandleEditKey(Keys k, bool ctrl, bool shift, bool alt)
    {
        if (k == Keys.Enter && !ctrl)
        {
            if (alt) { editor.SelectedText = "\r\n"; PlaceEditor(); return true; } // Alt+Enter: 칸 안에서 줄바꿈
            CommitEdit(); MoveBy(shift ? -1 : 1, 0, false); return true;
        }
        if (k == Keys.Tab && !ctrl && !alt) { CommitEdit(); TabMove(shift); return true; }
        if (k == Keys.Escape) { CancelEdit(); return true; }
        if (ctrl && !alt && !shift && k == Keys.A) { editor.SelectAll(); return true; }
        if (ctrl && !alt && !shift && k == Keys.V)
        {
            // 여러 칸짜리 글(탭·줄바꿈이 있는 글)은 칸칸이 붙이고, 한 칸짜리 글은 칸 안에 그대로 붙인다
            string t = null;
            try { if (Clipboard.ContainsText()) t = Clipboard.GetText(TextDataFormat.UnicodeText); } catch (Exception) { }
            if (t != null)
            {
                string body = t.EndsWith("\r\n", StringComparison.Ordinal) ? t.Substring(0, t.Length - 2) : (t.EndsWith("\n", StringComparison.Ordinal) ? t.Substring(0, t.Length - 1) : t);
                if (body.IndexOf('\t') >= 0 || body.IndexOf('\n') >= 0) { CancelEdit(); PasteText(t); return true; }
            }
        }
        return false;
    }
    /// <summary>글자를 쳐서 편집을 시작한다.</summary>
    public void TypeChar(char ch)
    {
        if (editing || cellR < 0 || ch < ' ') return;
        BeginEdit(ch.ToString());
    }
    void MoveTo(int r, int c, bool extend)
    {
        if (cellR < 0) { cellR = 0; cellC = 0; }
        if (extend)
        {
            int ar = hasRange ? rgR0 : cellR, ac = hasRange ? rgC0 : cellC;
            SetRange(ar, ac, r, c); EnsureVisible(rgR1, rgC1);
        }
        else
        {
            cellR = Clamp(r, 0, rows.Count - 1); cellC = Clamp(c, 0, cols - 1);
            hasRange = false; selRow = -1; EnsureVisible(cellR, cellC); canvas.Invalidate();
        }
    }
    void MoveBy(int dr, int dc, bool extend)
    {
        if (cellR < 0) { MoveTo(0, 0, false); return; }
        if (extend) { int er = hasRange ? rgR1 : cellR, ec = hasRange ? rgC1 : cellC; MoveTo(er + dr, ec + dc, true); }
        else MoveTo(cellR + dr, cellC + dc, false);
    }
    void TabMove(bool back)
    {
        if (cellR < 0) { MoveTo(0, 0, false); return; }
        int r = cellR, c = cellC + (back ? -1 : 1);
        if (c >= cols) { if (r + 1 >= rows.Count) return; r++; c = 0; }
        else if (c < 0) { if (r == 0) return; r--; c = cols - 1; }
        MoveTo(r, c, false);
    }

    // ---------- 배치 ----------
    int BodyStart { get { return headerRow ? 1 : 0; } }
    int BodyTop { get { return rowH + (headerRow ? rowH : 0); } }
    int VisibleRows() { return Math.Max(1, (canvas.ClientSize.Height - BodyTop) / rowH); }
    int TotalW() { int s = 0; for (int i = 0; i < cols && i < colW.Count; i++) s += colW[i]; return s; }
    int ColX(int c) { int x = rnW - hbar.Value; for (int i = 0; i < c && i < colW.Count; i++) x += colW[i]; return x; }
    int RowY(int r) { if (headerRow && r == 0) return rowH; return BodyTop + (r - BodyStart - vbar.Value) * rowH; }
    Rectangle CellRect(int r, int c) { return new Rectangle(ColX(c), RowY(r), c < colW.Count ? colW[c] : DefaultColW, rowH); }

    void UpdateScroll()
    {
        if (canvas == null) return;
        syncing = true;
        int digits = Math.Max(3, rows.Count.ToString().Length);
        rnW = Math.Max(Px(44), MeasureText(new string('8', digits), gridFont) + Px(18));
        int body = rows.Count - BodyStart, vis = VisibleRows();
        int vmax = Math.Max(0, body - vis + 1); // 끝에서 한 줄 여유
        if (body <= vis) vmax = 0;
        SetBar(vbar, vmax, Math.Max(1, vis), 1);
        int viewW = Math.Max(1, canvas.ClientSize.Width - rnW), total = TotalW();
        int hmax = Math.Max(0, total - viewW + (total > viewW ? 40 : 0));
        SetBar(hbar, hmax, viewW, 40);
        syncing = false;
    }
    static void SetBar(ScrollBar b, int max, int large, int small)
    {
        // Maximum 을 먼저 넉넉히 잡아야 LargeChange 가 잘리지 않는다
        b.Minimum = 0; b.Maximum = max + large - 1; b.LargeChange = large; b.SmallChange = small;
        if (b.Value > max) b.Value = max;
        b.Enabled = max > 0;
    }
    int VMax { get { return Math.Max(0, vbar.Maximum - vbar.LargeChange + 1); } }
    int HMax { get { return Math.Max(0, hbar.Maximum - hbar.LargeChange + 1); } }
    void ScrollRows(int d) { int v = Clamp(vbar.Value + d, 0, VMax); if (v != vbar.Value) vbar.Value = v; }
    /// <summary>맨 위에 보이는 행(머리글 행 제외).</summary>
    public int FirstVisibleRow { get { return BodyStart + vbar.Value; } }

    void EnsureVisible(int r, int c)
    {
        syncing = true;
        if (!(headerRow && r == 0))
        {
            int idx = r - BodyStart, vis = VisibleRows();
            if (idx < vbar.Value) vbar.Value = Clamp(idx, 0, VMax);
            else if (idx >= vbar.Value + vis) vbar.Value = Clamp(idx - vis + 1, 0, VMax);
        }
        if (c >= 0 && c < colW.Count)
        {
            int x = 0; for (int i = 0; i < c; i++) x += colW[i];
            int viewW = Math.Max(1, canvas.ClientSize.Width - rnW);
            if (x < hbar.Value) hbar.Value = Clamp(x, 0, HMax);
            else if (x + colW[c] > hbar.Value + viewW) hbar.Value = Clamp(Math.Min(x, x + colW[c] - viewW), 0, HMax);
        }
        syncing = false;
        canvas.Invalidate();
    }

    static int MeasureText(string s, Font f)
    {
        return TextRenderer.MeasureText(s, f, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
    }
    void AutoSizeColumns()
    {
        colW.Clear();
        int sample = Math.Min(rows.Count, 200);
        for (int c = 0; c < cols; c++)
        {
            int w = MeasureText(CsvCodec.ColName(c), boldFont);
            for (int r = 0; r < sample; r++)
            {
                string v = GetCell(r, c);
                if (v.Length == 0) continue;
                if (v.Length > 80) v = v.Substring(0, 80);
                int m = MeasureText(Display(v), (r == 0 && headerRow) ? boldFont : gridFont);
                if (m > w) w = m;
                if (w >= MaxColW) break;
            }
            colW.Add(Clamp(w + Px(18), Px(48), MaxColW));
        }
    }
    static readonly char[] CtlChars = new char[] { '\n', '\r', '\t' };
    static string Display(string v)
    {
        if (v.Length > 600) v = v.Substring(0, 600);
        if (v.IndexOfAny(CtlChars) < 0) return v;
        return v.Replace("\r", "").Replace("\n", " ↵ ").Replace("\t", " → ");
    }

    // ---------- 눌린 자리 ----------
    const int HitNone = 0, HitCorner = 1, HitCol = 2, HitRow = 3, HitCell = 4;
    int HitTest(int x, int y, bool clamp, out int r, out int c)
    {
        r = -1; c = -1;
        int cw = canvas.ClientSize.Width, chh = canvas.ClientSize.Height;
        if (!clamp && (x < 0 || y < 0 || x >= cw || y >= chh)) return HitNone;
        // 열
        if (x >= rnW || clamp)
        {
            int cx = rnW - hbar.Value;
            for (int i = 0; i < cols; i++) { int w = colW[i]; if (x < cx + w) { c = i; break; } cx += w; }
            if (c < 0 && clamp) c = cols - 1;
            if (clamp && x < rnW && c < 0) c = 0;
        }
        // 행
        if (y >= rowH || clamp)
        {
            if (headerRow && y < BodyTop) r = (y >= rowH || clamp) ? 0 : -1;
            else
            {
                int idx = BodyStart + vbar.Value + (int)Math.Floor((y - BodyTop) / (double)rowH);
                if (idx < rows.Count && idx >= BodyStart) r = idx;
                else if (clamp) r = Clamp(idx, 0, rows.Count - 1);
            }
        }
        if (y < rowH && !clamp) { if (x < rnW) return HitCorner; return c >= 0 ? HitCol : HitNone; }
        if (x < rnW && !clamp) return r >= 0 ? HitRow : HitNone;
        return (r >= 0 && c >= 0) ? HitCell : HitNone;
    }
    int ResizeHit(int x, int y)
    {
        if (y >= rowH || x < rnW) return -1;
        int cx = rnW - hbar.Value;
        for (int i = 0; i < cols; i++) { cx += colW[i]; if (Math.Abs(x - cx) <= 3) return i; if (cx > x + 4) break; }
        return -1;
    }

    // ---------- 마우스 ----------
    void CanvasMouseDown(MouseEventArgs e)
    {
        CommitEdit();
        canvas.Focus();
        int r, c, hit;
        bool shift = (ModifierKeys & Keys.Shift) != 0;
        if (e.Button == MouseButtons.Right)
        {
            hit = HitTest(e.X, e.Y, false, out r, out c);
            if (hit == HitCell)
            {
                int[] b = RangeBox;
                if (b == null || r < b[0] || r > b[2] || c < b[1] || c > b[3]) { hasRange = false; cellR = r; cellC = c; selRow = -1; canvas.Invalidate(); }
            }
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        if (e.Clicks >= 2) { CanvasDoubleClick(e); return; }
        int rc = ResizeHit(e.X, e.Y);
        if (rc >= 0) { dragMode = 4; dragC = rc; dragX = e.X; dragW = colW[rc]; return; }
        hit = HitTest(e.X, e.Y, false, out r, out c);
        int last = rows.Count - 1;
        if (hit == HitCorner) { SelectAll(); }
        else if (hit == HitCol)
        {
            SetRange(0, shift && hasRange ? rgC0 : c, last, c); dragMode = 3; dragC = rgC0;
            if (cellR < 0) cellR = 0; cellC = c;
        }
        else if (hit == HitRow)
        {
            SetRange(shift && hasRange ? rgR0 : r, 0, r, cols - 1); dragMode = 2; dragR = rgR0;
            selRow = r; cellR = r; cellC = 0;
        }
        else if (hit == HitCell)
        {
            if (shift && (hasRange || cellR >= 0))
            {
                int ar = hasRange ? rgR0 : cellR, ac = hasRange ? rgC0 : cellC;
                SetRange(ar, ac, r, c); return;
            }
            hasRange = false; cellR = r; cellC = c; selRow = -1;
            dragMode = 1; dragR = r; dragC = c; dragOn = false;
            EnsureVisible(r, c);
        }
    }
    void CanvasMouseMove(MouseEventArgs e)
    {
        if (dragMode == 0) { canvas.Cursor = ResizeHit(e.X, e.Y) >= 0 ? Cursors.VSplit : Cursors.Default; return; }
        if (dragMode == 4)
        {
            colW[dragC] = Clamp(dragW + e.X - dragX, MinColW, 2000);
            UpdateScroll(); canvas.Invalidate(); return;
        }
        // 가장자리 밖으로 끌면 따라서 굴린다
        if (e.Y > canvas.ClientSize.Height - 2) ScrollRows(1); else if (e.Y < BodyTop && dragMode != 3 && vbar.Value > 0 && e.Y < rowH) ScrollRows(-1);
        int r, c;
        HitTest(e.X, e.Y, true, out r, out c);
        if (r < 0 || c < 0) return;
        if (dragMode == 1)
        {
            if (!dragOn && r == dragR && c == dragC) return;
            dragOn = true; SetRange(dragR, dragC, r, c);
        }
        else if (dragMode == 2) SetRange(dragR, 0, r, cols - 1);
        else if (dragMode == 3) SetRange(0, dragC, rows.Count - 1, c);
    }
    void CanvasMouseUp(MouseEventArgs e) { dragMode = 0; }
    void CanvasDoubleClick(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        int r, c;
        int rz = ResizeHit(e.X, e.Y);
        if (rz >= 0) { AutoSizeOne(rz); return; }
        if (HitTest(e.X, e.Y, false, out r, out c) == HitCell) { hasRange = false; cellR = r; cellC = c; BeginEdit(null); }
    }
    void AutoSizeOne(int c)
    {
        int w = MeasureText(CsvCodec.ColName(c), boldFont), first = FirstVisibleRow, end = Math.Min(rows.Count, first + 300);
        if (headerRow) w = Math.Max(w, MeasureText(Display(GetCell(0, c)), boldFont));
        for (int r = first; r < end; r++) { string v = GetCell(r, c); if (v.Length > 0) w = Math.Max(w, MeasureText(Display(v.Length > 200 ? v.Substring(0, 200) : v), gridFont)); }
        colW[c] = Clamp(w + Px(18), Px(48), Px(1200));
        UpdateScroll(); canvas.Invalidate();
    }
    void CanvasWheel(MouseEventArgs e)
    {
        int d = -e.Delta / 120 * 3; if (d == 0) d = e.Delta > 0 ? -1 : 1;
        if ((ModifierKeys & Keys.Shift) != 0) { int v = Clamp(hbar.Value + d * 40, 0, HMax); if (v != hbar.Value) hbar.Value = v; }
        else ScrollRows(d);
    }

    // ---------- 그리기 ----------
    static Color Blend(Color a, Color b, double t)
    {
        return Color.FromArgb(255, (int)Math.Round(a.R + (b.R - a.R) * t), (int)Math.Round(a.G + (b.G - a.G) * t), (int)Math.Round(a.B + (b.B - a.B) * t));
    }
    const TextFormatFlags CellFlags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.Left;

    void PaintGrid(Graphics g)
    {
        int W = canvas.ClientSize.Width, H = canvas.ClientSize.Height;
        using (SolidBrush bBack = new SolidBrush(cBack), bPanel = new SolidBrush(cPanel), bPanel2 = new SolidBrush(cPanel2), bSel = new SolidBrush(cSelBlend), bSelHdr = new SolidBrush(Blend(cPanel2, cAccent, 0.22)), bSoft = new SolidBrush(cAccentSoft))
        using (Pen pLine = new Pen(cLine), pAcc = new Pen(cAccent, 2f))
        {
            g.FillRectangle(bBack, 0, 0, W, H);
            int[] box = RangeBox;
            // 보이는 열
            int firstC = 0, x0 = rnW - hbar.Value;
            while (firstC < cols - 1 && x0 + colW[firstC] <= rnW) { x0 += colW[firstC]; firstC++; }
            int top = BodyStart + vbar.Value, lastR = Math.Min(rows.Count - 1, top + (H - BodyTop) / rowH + 1);
            // 본문
            for (int r = top; r <= lastR; r++) PaintRow(g, r, BodyTop + (r - top) * rowH, firstC, x0, W, box, bBack, bSel, bSoft, pLine, false);
            // 머리글 행(붙박이)
            if (headerRow && rows.Count > 0) PaintRow(g, 0, rowH, firstC, x0, W, box, bPanel, bSel, bSoft, pLine, true);
            // 지금 칸 테두리
            if (cellR >= 0 && !editing && !hasRange)
            {
                bool vis = (headerRow && cellR == 0) || (cellR >= top && cellR <= lastR);
                if (vis)
                {
                    Rectangle rc = CellRect(cellR, cellC);
                    if (rc.Right > rnW && (cellR == 0 && headerRow || rc.Y >= BodyTop)) g.DrawRectangle(pAcc, rc.X + 1, rc.Y + 1, rc.Width - 3, rc.Height - 3);
                }
            }
            // 행 번호
            g.FillRectangle(bPanel2, 0, rowH, rnW, H - rowH);
            for (int r = top; r <= lastR; r++) PaintRowNo(g, r, BodyTop + (r - top) * rowH, box, bSelHdr, pLine);
            if (headerRow && rows.Count > 0) { g.FillRectangle(bPanel2, 0, rowH, rnW, rowH); PaintRowNo(g, 0, rowH, box, bSelHdr, pLine); }
            g.DrawLine(pLine, rnW - 1, 0, rnW - 1, H);
            // 열 머리글
            g.FillRectangle(bPanel2, 0, 0, W, rowH);
            int x = x0;
            for (int c = firstC; c < cols && x < W; c++)
            {
                int w = colW[c];
                if (box != null && c >= box[1] && c <= box[3]) g.FillRectangle(bSelHdr, x, 0, w, rowH);
                TextRenderer.DrawText(g, CsvCodec.ColName(c), boldFont, new Rectangle(x, 0, w, rowH), cMuted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                g.DrawLine(pLine, x + w - 1, 0, x + w - 1, rowH);
                x += w;
            }
            g.FillRectangle(bPanel2, 0, 0, rnW, rowH);
            g.DrawLine(pLine, rnW - 1, 0, rnW - 1, rowH);
            g.DrawLine(pLine, 0, rowH - 1, W, rowH - 1);
            if (headerRow) g.DrawLine(pLine, 0, BodyTop - 1, W, BodyTop - 1);
        }
    }
    void PaintRow(Graphics g, int r, int y, int firstC, int x0, int W, int[] box, Brush bBack, Brush bSel, Brush bSoft, Pen pLine, bool hdr)
    {
        List<string> row = rows[r];
        Font f = hdr ? boldFont : gridFont;
        int x = x0;
        if (hdr) g.FillRectangle(bBack, rnW, y, W - rnW, rowH);
        bool inR = box != null && r >= box[0] && r <= box[2];
        for (int c = firstC; c < cols && x < W; c++)
        {
            int w = colW[c];
            if (inR && c >= box[1] && c <= box[3]) g.FillRectangle(bSel, x, y, w, rowH);
            else if (r == cellR && c == cellC && !hasRange) g.FillRectangle(bSoft, x, y, w, rowH);
            if (c < row.Count)
            {
                string v = row[c];
                if (!string.IsNullOrEmpty(v)) TextRenderer.DrawText(g, Display(v), f, new Rectangle(x + 5, y, w - 9, rowH - 1), cFore, CellFlags);
            }
            g.DrawLine(pLine, x + w - 1, y, x + w - 1, y + rowH - 1);
            x += w;
        }
        g.DrawLine(pLine, rnW, y + rowH - 1, Math.Min(W, x), y + rowH - 1);
    }
    void PaintRowNo(Graphics g, int r, int y, int[] box, Brush bSelHdr, Pen pLine)
    {
        if ((box != null && r >= box[0] && r <= box[2]) || r == selRow) g.FillRectangle(bSelHdr, 0, y, rnW, rowH);
        TextRenderer.DrawText(g, (r + 1).ToString(), gridFont, new Rectangle(0, y, rnW - 7, rowH - 1), cMuted, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        g.DrawLine(pLine, 0, y + rowH - 1, rnW, y + rowH - 1);
    }

    // ---------- 테마 ----------
    public void ApplyTheme(Color back, Color fore, Color line, Color accent, Color sel, Color muted, Font font)
    {
        cBack = Color.FromArgb(255, back); cFore = Color.FromArgb(255, fore); cLine = Color.FromArgb(255, line); cAccent = Color.FromArgb(255, accent); cSel = sel; cMuted = Color.FromArgb(255, muted);
        cPanel = Blend(cBack, cFore, 0.04); cPanel2 = Blend(cBack, cFore, 0.085);
        cSelBlend = sel.A < 255 ? Blend(cBack, Color.FromArgb(255, sel), sel.A / 255.0) : sel;
        cAccentSoft = Blend(cBack, cAccent, 0.16);
        if (font != null)
        {
            Font old = gridFont, oldB = boldFont;
            gridFont = new Font(font.FontFamily, font.Size, FontStyle.Regular, font.Unit);
            boldFont = new Font(gridFont, FontStyle.Bold);
            if (old != null && !ReferenceEquals(old, font)) old.Dispose();
            if (oldB != null) oldB.Dispose();
        }
        rowH = Math.Max(18, TextRenderer.MeasureText("가Ag", gridFont).Height + 6);
        BackColor = cBack; ForeColor = cFore;
        canvas.BackColor = cBack;
        tools.BackColor = cPanel; flow.BackColor = cPanel; tools.ForeColor = cFore;
        foreach (Control c in flow.Controls) c.ForeColor = cFore;
        lblNote.ForeColor = cMuted;
        foreach (Button b in toolButtons)
        {
            b.BackColor = cPanel; b.ForeColor = cFore; b.FlatAppearance.BorderColor = cLine;
            b.FlatAppearance.MouseOverBackColor = cPanel2; b.FlatAppearance.MouseDownBackColor = cAccentSoft;
            if (b.Parent != null && b.Parent != flow) b.Parent.BackColor = cPanel;
        }
        cbDelim.BackColor = cBack; cbDelim.ForeColor = cFore;
        editor.BackColor = cAccentSoft; editor.ForeColor = cFore; editor.Font = gridFont;
        menu.BackColor = cBack; menu.ForeColor = cFore;
        tools.Invalidate();
        Redraw();
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); UpdateScroll(); }
    /// <summary>표에 초점을 준다.</summary>
    public void FocusGrid() { canvas.Focus(); }
    /// <summary>표를 그리는 안쪽 컨트롤(마우스·키를 받는 곳).</summary>
    public Control GridControl { get { return canvas; } }
    /// <summary>칸의 자리(GridControl 좌표). 화면 밖일 수도 있다.</summary>
    public Rectangle GetCellBounds(int r, int c) { return CellRect(r, c); }
    /// <summary>행 번호 칸의 너비와 줄 높이(GridControl 좌표: 열 머리글은 y 0..RowHeight, 행 번호는 x 0..RowHeaderWidth).</summary>
    public int RowHeaderWidth { get { return rnW; } }
    public int RowHeight { get { return rowH; } }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { if (gridFont != null) gridFont.Dispose(); if (boldFont != null) boldFont.Dispose(); if (menu != null) menu.Dispose(); }
        base.Dispose(disposing);
    }

    // ---------- 안쪽 컨트롤 ----------
    sealed class NoFocusButton : Button
    {
        public NoFocusButton() { SetStyle(ControlStyles.Selectable, false); TabStop = false; UseVisualStyleBackColor = false; }
    }
    sealed class Canvas : Control
    {
        readonly CsvGrid o;
        public Canvas(CsvGrid owner)
        {
            o = owner;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            // 그리다 난 오류로 프로그램이 멈추지 않게 한다(다음 그리기에서 다시 시도)
            try { o.PaintGrid(e.Graphics); } catch (ArgumentOutOfRangeException) { o.RecalcCols(); }
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnResize(EventArgs e) { base.OnResize(e); o.UpdateScroll(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); o.CanvasMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); o.CanvasMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); o.CanvasMouseUp(e); }
        protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!Capture) o.dragMode = 0; }
        protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); o.CanvasWheel(e); }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override bool IsInputKey(Keys keyData) { return true; }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (o.HandleKey(keyData)) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }
        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (!e.Handled && e.KeyChar >= ' ' && (ModifierKeys & (Keys.Control | Keys.Alt)) == 0) { o.TypeChar(e.KeyChar); e.Handled = true; }
        }
    }
    sealed class EditBox : TextBox
    {
        readonly CsvGrid o;
        public EditBox(CsvGrid owner) { o = owner; }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (o.editing && o.HandleKey(keyData)) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); if (o.editing && Visible) o.PlaceEditor(); }
    }
}
