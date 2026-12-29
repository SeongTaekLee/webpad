// 두 문서 비교 화면. index.html 의 "두 탭 비교" 부분을 옮긴 것이다.
// 왼쪽·오른쪽에 읽기 전용 Scintilla 를 하나씩 두고, 줄을 맞추려고 빈 채움 줄을 넣는다(줄 번호는 원래 문서의 번호를 여백에 적는다).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using ScintillaNET;

/// <summary>줄 단위 Myers diff 와 줄 안 글자 비교. index.html 의 diffLines / compareStart / inlineDiff 와 같다.</summary>
public static class DiffCore
{
    public struct Op { public char Kind; public int A, B; public Op(char k, int a, int b) { Kind = k; A = a; B = b; } } // '=', '-', '+' (없는 쪽은 -1)
    /// <summary>화면의 한 줄. Type: 's' 같음, 'c' 바뀜, 'd' 왼쪽에만, 'a' 오른쪽에만. L/R 은 원래 줄 번호(0부터, 없으면 -1).</summary>
    public struct Row { public char Type; public int L, R; public Row(char t, int l, int r) { Type = t; L = l; R = r; } }
    public sealed class Result
    {
        public string[] A, B;
        public Row[] Rows;
        public int[] Blocks;   // 차이 덩어리가 시작하는 Rows 의 자리
        public int Changed, Deleted, Added;
        public bool Rough;     // 차이가 너무 많아 대략적으로만 맞춘 경우
    }

    /// <summary>차이가 너무 많으면(계산량 상한) 공통 앞뒤만 맞추고 가운데를 통째로 다른 것으로 표시한다.</summary>
    public static List<Op> DiffLines(int[] A, int[] B, out bool rough)
    {
        rough = false;
        int s = 0; while (s < A.Length && s < B.Length && A[s] == B[s]) s++;
        int ea = A.Length, eb = B.Length; while (ea > s && eb > s && A[ea - 1] == B[eb - 1]) { ea--; eb--; }
        int n = ea - s, m = eb - s, i;
        List<Op> ops = new List<Op>(Math.Max(A.Length, B.Length) + 16);
        for (i = 0; i < s; i++) ops.Add(new Op('=', i, i));
        if (n == 0 || m == 0)
        {
            for (i = 0; i < n; i++) ops.Add(new Op('-', s + i, -1));
            for (i = 0; i < m; i++) ops.Add(new Op('+', -1, s + i));
        }
        else
        {
            // 웹판은 dmax = min(max, 3000, 6e7/(max+1)) 이라 10만 줄 문서는 다른 줄이 300개만 넘어도 대략 표시로 넘어간다.
            // 여기서는 3000 까지 그대로 계산한다(단계마다 드는 일이 d 에 비례하므로 줄 수가 많아도 부담이 없다. 기록은 많아야 36MB).
            int max = n + m, dmax = Math.Min(max, 3000);
            int[] v = new int[2 * max + 3];
            List<int[]> trace = new List<int[]>();
            int D = -1, d, k, x, y, O = max + 1;
            for (d = 0; d <= dmax; d++)
            {
                int[] snap = new int[2 * d + 3];
                Array.Copy(v, O - d - 1, snap, 0, 2 * d + 3);
                trace.Add(snap);
                for (k = -d; k <= d; k += 2)
                {
                    x = (k == -d || (k != d && v[O + k - 1] < v[O + k + 1])) ? v[O + k + 1] : v[O + k - 1] + 1;
                    y = x - k;
                    while (x < n && y < m && A[s + x] == B[s + y]) { x++; y++; }
                    v[O + k] = x;
                    if (x >= n && y >= m) { D = d; break; }
                }
                if (D >= 0) break;
            }
            if (D < 0)
            {
                rough = true;
                for (i = 0; i < n; i++) ops.Add(new Op('-', s + i, -1));
                for (i = 0; i < m; i++) ops.Add(new Op('+', -1, s + i));
            }
            else
            {
                List<Op> back = new List<Op>(n + m);
                x = n; y = m;
                for (d = D; d >= 0; d--)
                {
                    int[] t = trace[d];
                    k = x - y;
                    int pk = (k == -d || (k != d && t[k - 1 + d + 1] < t[k + 1 + d + 1])) ? k + 1 : k - 1;
                    int px = t[pk + d + 1], py = px - pk;
                    while (x > px && y > py) { back.Add(new Op('=', s + x - 1, s + y - 1)); x--; y--; }
                    if (d > 0) { if (x == px) back.Add(new Op('+', -1, s + y - 1)); else back.Add(new Op('-', s + x - 1, -1)); }
                    x = px; y = py;
                }
                for (i = back.Count - 1; i >= 0; i--) ops.Add(back[i]);
            }
        }
        for (i = 0; i < A.Length - ea; i++) ops.Add(new Op('=', ea + i, eb + i));
        return ops;
    }

    static bool IsJsSpace(char c)
    {
        if (c == ' ' || (c >= '\t' && c <= '\r')) return true;
        if (c < '\u00a0') return false;
        return c == '\u00a0' || c == '\u1680' || (c >= '\u2000' && c <= '\u200a') || c == '\u2028' || c == '\u2029' || c == '\u202f' || c == '\u205f' || c == '\u3000' || c == '\ufeff';
    }
    /// <summary>공백 무시용: 이어진 공백을 한 칸으로 줄이고 앞뒤 공백을 뗀다 (JS: l.replace(/\s+/g,' ').trim()).</summary>
    public static string Normalize(string l)
    {
        int i = 0, n = l.Length;
        bool any = false;
        for (; i < n; i++) if (IsJsSpace(l[i])) { any = true; break; }
        if (!any) return l;
        StringBuilder sb = new StringBuilder(n);
        bool pend = false;
        for (i = 0; i < n; i++)
        {
            char c = l[i];
            if (IsJsSpace(c)) { pend = true; continue; }
            if (pend && sb.Length > 0) sb.Append(' ');
            pend = false; sb.Append(c);
        }
        return sb.ToString();
    }
    public static string[] SplitLines(string text)
    {
        if (text == null) text = "";
        if (text.IndexOf('\r') >= 0) text = text.Replace("\r\n", "\n").Replace('\r', '\n');
        return text.Split('\n');
    }

    public static Result Compare(string left, string right, bool ignoreWhitespace)
    {
        Result res = new Result();
        string[] A = SplitLines(left), B = SplitLines(right);
        res.A = A; res.B = B;
        Dictionary<string, int> ids = new Dictionary<string, int>(StringComparer.Ordinal);
        int[] ia = new int[A.Length], ib = new int[B.Length];
        for (int q = 0; q < A.Length; q++) ia[q] = Id(ids, ignoreWhitespace ? Normalize(A[q]) : A[q]);
        for (int q = 0; q < B.Length; q++) ib[q] = Id(ids, ignoreWhitespace ? Normalize(B[q]) : B[q]);
        bool rough;
        List<Op> ops = DiffLines(ia, ib, out rough);
        res.Rough = rough;
        List<Row> rows = new List<Row>(ops.Count);
        List<int> blocks = new List<int>();
        List<int> ds = new List<int>(), ads = new List<int>();
        int i = 0;
        while (i < ops.Count)
        {
            if (ops[i].Kind == '=') { rows.Add(new Row('s', ops[i].A, ops[i].B)); i++; continue; }
            ds.Clear(); ads.Clear();
            while (i < ops.Count && ops[i].Kind != '=') { if (ops[i].Kind == '-') ds.Add(ops[i].A); else ads.Add(ops[i].B); i++; }
            blocks.Add(rows.Count);
            int cnt = Math.Max(ds.Count, ads.Count);
            for (int j = 0; j < cnt; j++)
            {
                int l = j < ds.Count ? ds[j] : -1, r = j < ads.Count ? ads[j] : -1;
                char t = l >= 0 && r >= 0 ? 'c' : (l >= 0 ? 'd' : 'a');
                if (t == 'c') res.Changed++; else if (t == 'd') res.Deleted++; else res.Added++;
                rows.Add(new Row(t, l, r));
            }
        }
        res.Rows = rows.ToArray(); res.Blocks = blocks.ToArray();
        return res;
    }
    static int Id(Dictionary<string, int> ids, string k)
    {
        int v;
        if (!ids.TryGetValue(k, out v)) { v = ids.Count; ids.Add(k, v); }
        return v;
    }

    /// <summary>줄 안 비교: 공통 앞부분 길이 p, 공통 뒷부분을 뺀 끝 ea(a 쪽)·eb(b 쪽). 다른 부분은 a[p..ea), b[p..eb).</summary>
    public static void Inline(string a, string b, out int p, out int ea, out int eb)
    {
        p = 0; while (p < a.Length && p < b.Length && a[p] == b[p]) p++;
        ea = a.Length; eb = b.Length;
        while (ea > p && eb > p && a[ea - 1] == b[eb - 1]) { ea--; eb--; }
    }
}

public class DiffView : UserControl
{
    const int MkDel = 0, MkAdd = 1, MkChg = 2, MkGap = 3, MkCur = 4, IndMark = 8;

    Scintilla left, right;
    Panel bar; FlowLayoutPanel flowL, flowR; Label lblTitle, lblStat; CheckBox chkWs; TableLayoutPanel panes;
    List<Button> buttons = new List<Button>();
    string lTitle = "", rTitle = "", lText = "", rText = "";
    bool has, ignoreWs, busy;
    DiffCore.Result res;
    int cur = -1;
    string statText = "", posText = "";
    Color cBack = Color.White, cFore = ColorTranslator.FromHtml("#1f2328"), cLine = ColorTranslator.FromHtml("#dcdfe5"),
          cAccent = ColorTranslator.FromHtml("#2563eb"), cSel = Color.FromArgb(56, 37, 99, 235), cMuted = ColorTranslator.FromHtml("#6b7280");
    Font viewFont;

    public event EventHandler CloseRequested;
    /// <summary>"좌우 바꾸기". 구독자가 없으면 컨트롤이 스스로 좌우를 바꿔 다시 비교한다.</summary>
    public event EventHandler SwapRequested;

    public static float UiScale = 1f;   // 화면 배율 (150% 면 1.5)

    public DiffView()
    {
        viewFont = new Font("Consolas", 10f);
        bar = new Panel(); bar.Dock = DockStyle.Top; bar.Height = 34;
        bar.Paint += delegate(object s, PaintEventArgs e) { using (Pen p = new Pen(cLine)) e.Graphics.DrawLine(p, 0, bar.Height - 1, bar.Width, bar.Height - 1); };
        flowL = new FlowLayoutPanel(); flowL.Dock = DockStyle.Fill; flowL.WrapContents = false; flowL.Padding = new Padding(8, 4, 0, 0);
        lblTitle = new Label(); lblTitle.AutoSize = true; lblTitle.Margin = new Padding(0, 6, 4, 0); lblTitle.Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Bold); lblTitle.UseMnemonic = false;
        lblStat = new Label(); lblStat.AutoSize = true; lblStat.Margin = new Padding(6, 6, 2, 0); lblStat.UseMnemonic = false;
        chkWs = new CheckBox(); chkWs.Text = "공백 무시"; chkWs.AutoSize = true; chkWs.Margin = new Padding(10, 5, 2, 0); chkWs.TabStop = false;
        chkWs.CheckedChanged += delegate { if (!busy) IgnoreWhitespace = chkWs.Checked; };
        flowL.Controls.Add(lblTitle); flowL.Controls.Add(chkWs); flowL.Controls.Add(lblStat);
        flowR = new FlowLayoutPanel(); flowR.Dock = DockStyle.Right; flowR.WrapContents = false; flowR.AutoSize = true; flowR.AutoSizeMode = AutoSizeMode.GrowAndShrink; flowR.Padding = new Padding(0, 4, 6, 0);
        AddButton("↑ 이전 차이", delegate { PrevDiff(); });
        AddButton("↓ 다음 차이", delegate { NextDiff(); });
        AddButton("좌우 바꾸기", delegate { if (SwapRequested != null) SwapRequested(this, EventArgs.Empty); else Swap(); });
        AddButton("비교 닫기", delegate { if (CloseRequested != null) CloseRequested(this, EventArgs.Empty); });
        bar.Controls.Add(flowL); bar.Controls.Add(flowR);
        if (UiScale != 1f) bar.Scale(new SizeF(UiScale, UiScale));

        left = new Scintilla(); right = new Scintilla();
        SetupPane(left, false); SetupPane(right, true);
        panes = new TableLayoutPanel(); panes.Dock = DockStyle.Fill; panes.ColumnCount = 2; panes.RowCount = 1; panes.Margin = Padding.Empty; panes.Padding = Padding.Empty;
        panes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f)); panes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
        panes.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
        left.Dock = DockStyle.Fill; right.Dock = DockStyle.Fill;
        left.Margin = new Padding(0, 0, 1, 0); right.Margin = Padding.Empty;
        panes.Controls.Add(left, 0, 0); panes.Controls.Add(right, 1, 0);
        Controls.Add(panes); Controls.Add(bar);
        bar.SendToBack(); panes.BringToFront();

        left.UpdateUI += delegate(object s, UpdateUIEventArgs e) { SyncScroll(left, right, e.Change); };
        right.UpdateUI += delegate(object s, UpdateUIEventArgs e) { SyncScroll(right, left, e.Change); };
        left.ZoomChanged += delegate { if (right.Zoom != left.Zoom) right.Zoom = left.Zoom; FitMargins(); };
        right.ZoomChanged += delegate { if (left.Zoom != right.Zoom) left.Zoom = right.Zoom; FitMargins(); };
        ApplyTheme(cBack, cFore, cLine, cAccent, cSel, cMuted, viewFont);
    }

    void AddButton(string text, EventHandler h)
    {
        Button b = new Button(); b.Text = text; b.FlatStyle = FlatStyle.Flat; b.AutoSize = true; b.AutoSizeMode = AutoSizeMode.GrowAndShrink; b.UseVisualStyleBackColor = false;
        b.Margin = new Padding(2, 0, 2, 0); b.Padding = new Padding(4, 1, 4, 1); b.TabStop = false;
        b.Click += h;
        buttons.Add(b); flowR.Controls.Add(b);
    }

    void SetupPane(Scintilla sc, bool vscroll)
    {
        sc.BorderStyle = ScintillaNET.BorderStyle.None;
        sc.WrapMode = WrapMode.None;
        sc.EolMode = Eol.Lf;
        sc.VScrollBar = vscroll; sc.HScrollBar = true;
        sc.ScrollWidth = 1; sc.ScrollWidthTracking = true;
        sc.UsePopup(false);
        sc.Margins[0].Type = MarginType.RightText; sc.Margins[0].Width = 44; sc.Margins[0].Mask = 0; sc.Margins[0].Sensitive = false;
        sc.Margins[1].Type = MarginType.Symbol; sc.Margins[1].Width = 4; sc.Margins[1].Mask = 1u << MkCur; sc.Margins[1].Sensitive = false;
        for (int i = 2; i < sc.Margins.Count; i++) sc.Margins[i].Width = 0;
        sc.Markers[MkDel].Symbol = MarkerSymbol.Background;
        sc.Markers[MkAdd].Symbol = MarkerSymbol.Background;
        sc.Markers[MkChg].Symbol = MarkerSymbol.Background;
        sc.Markers[MkGap].Symbol = MarkerSymbol.Background;
        sc.Markers[MkCur].Symbol = MarkerSymbol.FullRect;
        sc.Indicators[IndMark].Style = IndicatorStyle.StraightBox;
        sc.Indicators[IndMark].Under = true;
        sc.ReadOnly = true;
    }

    // ---------- 공개 ----------
    public int DiffCount { get { return res == null ? 0 : res.Blocks.Length; } }
    /// <summary>지금 보고 있는 차이(0부터, 없으면 -1).</summary>
    public int CurrentDiff { get { return cur; } }
    public int RowCount { get { return res == null ? 0 : res.Rows.Length; } }
    /// <summary>'s' 같음, 'c' 바뀜, 'd' 왼쪽에만, 'a' 오른쪽에만.</summary>
    public char GetRowType(int row) { return res.Rows[row].Type; }
    /// <summary>그 줄의 왼쪽 문서 줄 번호(0부터, 채움 줄이면 -1).</summary>
    public int GetRowLeft(int row) { return res.Rows[row].L; }
    public int GetRowRight(int row) { return res.Rows[row].R; }
    /// <summary>차이 덩어리 i 가 시작하는 줄.</summary>
    public int GetDiffRow(int i) { return res.Blocks[i]; }
    public bool Rough { get { return res != null && res.Rough; } }
    public string TitleText { get { return lblTitle.Text; } }
    /// <summary>웹판 diffStat 과 같은 글("차이 3곳 · 바뀜 1 · …" 또는 "두 문서가 같아요 ✓").</summary>
    public string StatusText { get { return statText; } }
    /// <summary>"2 / 3" 꼴의 지금 위치(차이가 없으면 빈 글). 화면에는 상태 글 앞에 붙여 보여준다.</summary>
    public string PositionText { get { return posText; } }
    public Scintilla LeftEditor { get { return left; } }
    public Scintilla RightEditor { get { return right; } }
    public string LeftTitle { get { return lTitle; } }
    public string RightTitle { get { return rTitle; } }

    public bool IgnoreWhitespace
    {
        get { return ignoreWs; }
        set
        {
            if (ignoreWs == value) return;
            ignoreWs = value;
            busy = true; chkWs.Checked = value; busy = false;
            if (has) Run();
        }
    }

    public void Compare(string leftTitle, string leftText, string rightTitle, string rightText)
    {
        lTitle = leftTitle ?? ""; rTitle = rightTitle ?? ""; lText = leftText ?? ""; rText = rightText ?? "";
        has = true;
        Run();
    }
    /// <summary>좌우를 바꿔 다시 비교한다.</summary>
    public void Swap() { if (has) Compare(rTitle, rText, lTitle, lText); }
    public void NextDiff() { Step(1); }
    public void PrevDiff() { Step(-1); }

    // ---------- 비교하고 채우기 ----------
    void Run()
    {
        res = DiffCore.Compare(lText, rText, ignoreWs);
        cur = -1;
        DiffCore.Row[] rows = res.Rows;
        int nb = res.Blocks.Length;
        lblTitle.Text = lTitle + "  ↔  " + rTitle;
        statText = nb > 0 ? ("차이 " + nb + "곳 · 바뀜 " + res.Changed + " · 왼쪽에만 " + res.Deleted + " · 오른쪽에만 " + res.Added + (res.Rough ? " · 차이가 많아 대략적으로 표시" : "")) : "두 문서가 같아요 ✓";
        posText = ""; lblStat.Text = statText;

        busy = true;
        try
        {
            Fill(left, rows, res.A, true, res.Added > 0);
            Fill(right, rows, res.B, false, res.Deleted > 0);
            // 줄 안에서 바뀐 글자
            left.IndicatorCurrent = IndMark; right.IndicatorCurrent = IndMark;
            for (int i = 0; i < rows.Length; i++)
            {
                if (rows[i].Type != 'c') continue;
                string a = res.A[rows[i].L], b = res.B[rows[i].R];
                int p, ea, eb;
                DiffCore.Inline(a, b, out p, out ea, out eb);
                // 대리 쌍(이모지 따위)을 반으로 가르지 않게 한다
                if (p > 0 && p < a.Length && char.IsLowSurrogate(a[p]) && char.IsHighSurrogate(a[p - 1])) p--;
                if (ea < a.Length && char.IsLowSurrogate(a[ea])) { ea++; eb++; }
                if (ea > p) left.IndicatorFillRange(left.Lines[i].Position + p, ea - p);
                if (eb > p) right.IndicatorFillRange(right.Lines[i].Position + p, eb - p);
            }
            FitMargins();
            left.FirstVisibleLine = 0; right.FirstVisibleLine = 0; left.XOffset = 0; right.XOffset = 0;
        }
        finally { busy = false; }
        if (nb > 0) Step(1);
    }

    void Fill(Scintilla sc, DiffCore.Row[] rows, string[] src, bool isLeft, bool hasGaps)
    {
        int cap = 0;
        for (int i = 0; i < src.Length; i++) cap += src[i].Length + 1;
        StringBuilder sb = new StringBuilder(cap + rows.Length + 16);
        for (int i = 0; i < rows.Length; i++)
        {
            if (i > 0) sb.Append('\n');
            int ln = isLeft ? rows[i].L : rows[i].R;
            if (ln >= 0) sb.Append(src[ln]);
        }
        sc.ReadOnly = false;
        sc.MarkerDeleteAll(-1);
        sc.Text = sb.ToString();   // 글을 통째로 바꾸면 표시(indicator)·여백 글도 함께 지워진다
        sc.EmptyUndoBuffer();
        // 줄 번호: 채움 줄이 없으면 Scintilla 의 줄 번호를 그대로 쓰고, 있으면 원래 줄 번호를 여백 글로 적는다
        if (!hasGaps) sc.Margins[0].Type = MarginType.Number;
        else
        {
            sc.Margins[0].Type = MarginType.RightText;
            for (int i = 0; i < rows.Length; i++)
            {
                int ln = isLeft ? rows[i].L : rows[i].R;
                if (ln < 0) { if (i == 0) sc.Lines[0].MarginText = ""; continue; }
                Line line = sc.Lines[i];
                line.MarginStyle = Style.LineNumber;
                line.MarginText = (ln + 1).ToString();
            }
        }
        for (int i = 0; i < rows.Length; i++)
        {
            char t = rows[i].Type;
            if (t == 's') continue;
            int mk;
            if (t == 'c') mk = MkChg;
            else if (t == 'd') mk = isLeft ? MkDel : MkGap;
            else mk = isLeft ? MkGap : MkAdd;
            sc.Lines[i].MarkerAdd(mk);
        }
        sc.ReadOnly = true;
        sc.SetEmptySelection(0);
    }

    void FitMargins()
    {
        int n = res == null ? 1 : Math.Max(res.A.Length, res.B.Length);
        string nine = new string('9', Math.Max(2, n.ToString().Length));
        left.Margins[0].Width = left.TextWidth(Style.LineNumber, nine) + 14;
        right.Margins[0].Width = right.TextWidth(Style.LineNumber, nine) + 14;
    }

    void Step(int dir)
    {
        if (res == null || res.Blocks.Length == 0) return;
        int n = res.Blocks.Length;
        int prev = cur;
        cur = (cur + dir + n) % n;
        if (cur < 0) cur = n - 1;
        int row = res.Blocks[cur];
        int first = Math.Max(0, row - Math.Max(1, right.LinesOnScreen) / 3);
        if (cur != prev)
        {
            left.MarkerDeleteAll(MkCur); right.MarkerDeleteAll(MkCur);
            for (int i = row; i < res.Rows.Length && res.Rows[i].Type != 's'; i++) { left.Lines[i].MarkerAdd(MkCur); right.Lines[i].MarkerAdd(MkCur); }
        }
        busy = true;
        left.FirstVisibleLine = first; right.FirstVisibleLine = first;
        busy = false;
        posText = (cur + 1) + " / " + n;
        lblStat.Text = posText + " · " + statText;
    }
    /// <summary>지금 화면 맨 위에 보이는 줄(두 쪽이 같다).</summary>
    public int FirstVisibleRow { get { return right.FirstVisibleLine; } }

    void SyncScroll(Scintilla from, Scintilla to, UpdateChange ch)
    {
        if (busy) return;
        if ((ch & UpdateChange.VScroll) != 0) { int v = from.FirstVisibleLine; if (to.FirstVisibleLine != v) to.FirstVisibleLine = v; }
        if ((ch & UpdateChange.HScroll) != 0) { int x = from.XOffset; if (to.XOffset != x) to.XOffset = x; }
    }

    // ---------- 테마 ----------
    static Color Blend(Color a, Color b, double t)
    {
        return Color.FromArgb(255, (int)Math.Round(a.R + (b.R - a.R) * t), (int)Math.Round(a.G + (b.G - a.G) * t), (int)Math.Round(a.B + (b.B - a.B) * t));
    }
    public void ApplyTheme(Color back, Color fore, Color line, Color accent, Color sel, Color muted, Font font)
    {
        cBack = Color.FromArgb(255, back); cFore = Color.FromArgb(255, fore); cLine = Color.FromArgb(255, line); cAccent = Color.FromArgb(255, accent); cSel = sel; cMuted = Color.FromArgb(255, muted);
        if (font != null) viewFont = font;
        Color panel = Blend(cBack, cFore, 0.04), panel2 = Blend(cBack, cFore, 0.085);
        Color selBlend = sel.A < 255 ? Blend(cBack, Color.FromArgb(255, sel), sel.A / 255.0) : sel;
        // 웹판 색: --d-del rgba(248,81,73,.16), --d-add rgba(46,160,67,.16), --d-chg rgba(210,153,34,.16), --d-mark rgba(210,153,34,.45)
        Color del = Blend(cBack, Color.FromArgb(248, 81, 73), 0.16), add = Blend(cBack, Color.FromArgb(46, 160, 67), 0.16), chg = Blend(cBack, Color.FromArgb(210, 153, 34), 0.16);
        Scintilla[] both = new Scintilla[] { left, right };
        foreach (Scintilla sc in both)
        {
            sc.Styles[Style.Default].Font = viewFont.Name;
            sc.Styles[Style.Default].SizeF = viewFont.SizeInPoints;
            sc.Styles[Style.Default].BackColor = cBack;
            sc.Styles[Style.Default].ForeColor = cFore;
            sc.StyleClearAll();
            sc.Styles[Style.LineNumber].BackColor = panel;
            sc.Styles[Style.LineNumber].ForeColor = cMuted;
            sc.Margins[1].Type = MarginType.Color; sc.Margins[1].BackColor = panel;
            sc.CaretForeColor = cFore;
            sc.SelectionBackColor = selBlend;
            sc.Markers[MkDel].SetBackColor(del);
            sc.Markers[MkAdd].SetBackColor(add);
            sc.Markers[MkChg].SetBackColor(chg);
            sc.Markers[MkGap].SetBackColor(panel2);
            sc.Markers[MkCur].SetBackColor(cAccent); sc.Markers[MkCur].SetForeColor(cAccent);
            sc.Indicators[IndMark].ForeColor = Color.FromArgb(210, 153, 34);
            sc.Indicators[IndMark].Alpha = 115; sc.Indicators[IndMark].OutlineAlpha = 115;
        }
        BackColor = cBack; ForeColor = cFore;
        panes.BackColor = cLine;
        bar.BackColor = panel; flowL.BackColor = panel; flowR.BackColor = panel;
        lblTitle.ForeColor = cFore; chkWs.ForeColor = cFore; lblStat.ForeColor = cMuted;
        foreach (Button b in buttons)
        {
            b.BackColor = panel; b.ForeColor = cFore; b.FlatAppearance.BorderColor = cLine;
            b.FlatAppearance.MouseOverBackColor = panel2; b.FlatAppearance.MouseDownBackColor = Blend(cBack, cAccent, 0.16);
        }
        FitMargins();
        bar.Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F7) { NextDiff(); return true; }
        if (keyData == (Keys.Shift | Keys.F7)) { PrevDiff(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
