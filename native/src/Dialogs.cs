// 작은 창들: 입력, 열 편집, 목록에서 고르기, 단축키, 오류 기록, 업데이트, 폴더에서 찾기, 폴더 고르기
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using ScintillaNET;

public static class Dialogs
{
    static Form Make(MainForm owner, string title, int w, int h)
    {
        Form f = new Form();
        f.Text = title; f.Font = owner.Font; f.StartPosition = FormStartPosition.CenterParent; f.ClientSize = new Size(w, h);
        f.FormBorderStyle = FormBorderStyle.Sizable; f.MinimizeBox = false; f.MaximizeBox = false; f.ShowInTaskbar = false; f.ShowIcon = false; f.KeyPreview = true;
        f.BackColor = owner.T.Panel; f.ForeColor = owner.T.Ink;
        f.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { f.DialogResult = DialogResult.Cancel; f.Close(); } };
        return f;
    }

    static Button Btn(string text, DialogResult r)
    {
        Button b = new Button();
        b.Text = text; b.DialogResult = r; b.AutoSize = true; b.MinimumSize = new Size(76, 28); b.Margin = new Padding(6, 0, 0, 0);
        return b;
    }

    static FlowLayoutPanel Buttons(params Control[] cs)
    {
        FlowLayoutPanel p = new FlowLayoutPanel();
        p.Dock = DockStyle.Bottom; p.FlowDirection = FlowDirection.RightToLeft; p.AutoSize = true; p.Padding = new Padding(8);
        foreach (Control c in cs.Reverse()) p.Controls.Add(c);
        return p;
    }

    // 화면 배율에 맞추고, 작은 화면에서는 화면보다 커지지 않게 한다 (안의 목록·글 상자가 따라 줄어든다)
    static void FitScreen(MainForm owner, Form f)
    {
        Ui.Fit(f);
        Rectangle wa = Screen.FromControl(owner).WorkingArea;
        if (f.Width > wa.Width || f.Height > wa.Height) f.Size = new Size(Math.Min(f.Width, wa.Width), Math.Min(f.Height, wa.Height));
    }

    static void Finish(MainForm owner, Form f)
    {
        MainForm.ThemeControls(f, owner.T);
        FitScreen(owner, f);
        f.HandleCreated += delegate { MainForm.DarkTitle(f, owner.T.Dark); };
    }

    public static string Input(MainForm owner, string title, string label, string value)
    {
        using (Form f = Make(owner, title, 380, 120))
        {
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            Label l = new Label(); l.Text = label; l.Dock = DockStyle.Top; l.Height = 26; l.Padding = new Padding(10, 8, 10, 0);
            TextBox t = new TextBox(); t.Text = value ?? ""; t.Location = new Point(12, 34); t.Width = 356; t.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            Button ok = Btn("확인", DialogResult.OK);
            f.Controls.Add(t); f.Controls.Add(l); f.Controls.Add(Buttons(ok, Btn("취소", DialogResult.Cancel)));
            f.AcceptButton = ok;
            Finish(owner, f);
            f.Shown += delegate { t.Focus(); t.SelectAll(); };
            return f.ShowDialog(owner) == DialogResult.OK ? t.Text : null;
        }
    }

    // ---------- 열 편집 ----------
    public static void Column(MainForm owner, Doc d)
    {
        Scintilla s = d.Sci;
        bool multi = s.Selections.Count > 1;
        int la = s.LineFromPosition(s.SelectionStart), lb = s.LineFromPosition(Math.Max(s.SelectionStart, s.SelectionEnd - 1));
        if (!multi && la == lb) { owner.Toast("Alt+드래그로 블록을 잡거나 여러 줄을 선택한 뒤 쓰세요"); return; }
        using (Form f = Make(owner, "열 편집", 420, 230))
        {
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            Label note = new Label(); note.Text = "블록(Alt+드래그)이나 여러 줄을 선택한 뒤, 모든 줄의 같은 칸에 넣어요"; note.SetBounds(12, 8, 400, 20);
            RadioButton rText = new RadioButton(); rText.Text = "글자 넣기"; rText.Checked = true; rText.SetBounds(12, 34, 120, 22);
            TextBox tText = new TextBox(); tText.SetBounds(140, 33, 260, 24);
            RadioButton rNum = new RadioButton(); rNum.Text = "숫자 넣기"; rNum.SetBounds(12, 66, 120, 22);
            Label l1 = new Label(); l1.Text = "시작"; l1.SetBounds(140, 69, 36, 20);
            TextBox tStart = new TextBox(); tStart.Text = "1"; tStart.SetBounds(178, 65, 70, 24);
            Label l2 = new Label(); l2.Text = "증가"; l2.SetBounds(262, 69, 36, 20);
            TextBox tStep = new TextBox(); tStep.Text = "1"; tStep.SetBounds(300, 65, 70, 24);
            CheckBox zero = new CheckBox(); zero.Text = "자릿수 맞춰 0 채우기"; zero.SetBounds(140, 98, 220, 22);
            tStart.Enter += delegate { rNum.Checked = true; }; tStep.Enter += delegate { rNum.Checked = true; }; tText.Enter += delegate { rText.Checked = true; };
            Button ok = Btn("넣기", DialogResult.OK);
            f.Controls.AddRange(new Control[] { note, rText, tText, rNum, l1, tStart, l2, tStep, zero, Buttons(ok, Btn("취소", DialogResult.Cancel)) });
            f.AcceptButton = ok;
            Finish(owner, f);
            f.Shown += delegate { tText.Focus(); };
            if (f.ShowDialog(owner) != DialogResult.OK) return;
            long start = 0, step = 0;
            if (rNum.Checked && (!ParseNum(tStart.Text, out start) || !ParseNum(tStep.Text, out step))) { owner.Toast("시작과 증가에는 정수를 넣어 주세요 (예: 1, -5, 0x10)", true); return; }
            ApplyColumn(d, rNum.Checked, tText.Text, start, step, zero.Checked);
        }
    }

    static bool ParseNum(string t, out long v)
    {
        t = (t ?? "").Trim();
        if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) return long.TryParse(t.Substring(2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out v);
        return long.TryParse(t, System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out v);
    }

    public static void ApplyColumn(Doc d, bool num, string txt, long start, long step, bool zero)
    {
        Scintilla s = d.Sci;
        List<int[]> targets = new List<int[]>();      // 시작, 끝 (편집기 위치), 가상 칸 수
        if (s.Selections.Count > 1)
        {
            foreach (Selection x in s.Selections.Cast<Selection>().OrderBy(x => x.Start))
                targets.Add(new[] { x.Start, x.End, Math.Min(x.CaretVirtualSpace, x.AnchorVirtualSpace) });      // 블록의 왼쪽 가장자리 칸에 맞춘다
        }
        else
        {
            int la = s.LineFromPosition(s.SelectionStart), lb = s.LineFromPosition(Math.Max(s.SelectionStart, s.SelectionEnd - 1));
            int col = s.SelectionStart - s.Lines[la].Position;
            for (int j = la; j <= lb; j++)
            {
                int p = Math.Min(s.Lines[j].Position + col, MainForm.LineEndNoEol(s, j));
                targets.Add(new[] { p, p, 0 });
            }
        }
        List<string> vals = new List<string>();
        for (int k = 0; k < targets.Count; k++) vals.Add(num ? (start + step * k).ToString() : txt);
        if (num && zero)
        {
            int w = vals.Max(v => v.Replace("-", "").Length);
            vals = vals.Select(v => { bool neg = v.StartsWith("-"); string x = v.Replace("-", ""); return (neg ? "-" : "") + x.PadLeft(w, '0'); }).ToList();
        }
        s.BeginUndoAction();
        List<int> carets = new List<int>();
        for (int k = targets.Count - 1; k >= 0; k--)
        {
            string v = new string(' ', targets[k][2]) + vals[k];     // 줄 끝 너머(가상 칸)에 놓인 커서는 공백으로 채운다
            s.SetTargetRange(targets[k][0], targets[k][1]);
            s.ReplaceTarget(v);
        }
        // 넣은 글 뒤에 커서를 줄마다 둔다
        int shift = 0;
        for (int k = 0; k < targets.Count; k++)
        {
            int len = targets[k][2] + vals[k].Length;
            carets.Add(targets[k][0] + shift + len);
            shift += len - (targets[k][1] - targets[k][0]);
        }
        s.EndUndoAction();
        s.SetSelection(carets[0], carets[0]);
        for (int k = 1; k < carets.Count; k++) s.AddSelection(carets[k], carets[k]);
    }

    // ---------- 목록에서 고르기 (구조 목록, 비교할 탭) ----------
    public static int Pick(MainForm owner, string title, List<string> items, int selected)
    {
        using (Form f = Make(owner, title, 560, 520))
        {
            TextBox filter = new TextBox(); filter.Dock = DockStyle.Top;
            ListBox list = new ListBox(); list.Dock = DockStyle.Fill; list.IntegralHeight = false; list.BorderStyle = System.Windows.Forms.BorderStyle.None;
            list.Font = owner.EditorFont();
            List<int> map = new List<int>();
            Action fill = delegate
            {
                string q = filter.Text.Trim().ToLowerInvariant();
                list.BeginUpdate(); list.Items.Clear(); map.Clear();
                for (int i = 0; i < items.Count; i++)
                    if (q == "" || items[i].ToLowerInvariant().Contains(q)) { list.Items.Add(items[i]); map.Add(i); }
                list.EndUpdate();
                int si = map.IndexOf(selected);
                if (list.Items.Count > 0) list.SelectedIndex = si >= 0 ? si : 0;
            };
            int result = -1;
            Action accept = delegate { if (list.SelectedIndex >= 0) { result = map[list.SelectedIndex]; f.DialogResult = DialogResult.OK; f.Close(); } };
            filter.TextChanged += delegate { fill(); };
            filter.KeyDown += delegate(object o, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Down) { if (list.SelectedIndex < list.Items.Count - 1) list.SelectedIndex++; e.Handled = true; }
                else if (e.KeyCode == Keys.Up) { if (list.SelectedIndex > 0) list.SelectedIndex--; e.Handled = true; }
                else if (e.KeyCode == Keys.Enter) { accept(); e.Handled = true; e.SuppressKeyPress = true; }
            };
            list.DoubleClick += delegate { accept(); };
            list.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { accept(); e.Handled = true; } };
            f.Controls.Add(list); f.Controls.Add(filter);
            Finish(owner, f);
            fill();
            f.Shown += delegate { filter.Focus(); };
            f.ShowDialog(owner);
            return result;
        }
    }

    // ---------- 단축키 보기·바꾸기 ----------
    public static void KeysDialog(MainForm owner)
    {
        using (Form f = Make(owner, "단축키", 640, 620))
        {
            ListView lv = new ListView();
            lv.Dock = DockStyle.Fill; lv.View = View.Details; lv.FullRowSelect = true; lv.MultiSelect = false; lv.HideSelection = false; lv.BorderStyle = System.Windows.Forms.BorderStyle.None;
            lv.Columns.Add("명령", Ui.X(340)); lv.Columns.Add("단축키", Ui.X(260));
            Action fill = delegate
            {
                int sel = lv.SelectedIndices.Count > 0 ? lv.SelectedIndices[0] : -1;
                lv.BeginUpdate(); lv.Items.Clear();
                foreach (Keymap.Row r in Keymap.Rows)
                {
                    ListViewItem it = new ListViewItem(r.Header ? "— " + r.Label + " —" : r.Label);
                    it.SubItems.Add(r.Header ? "" : string.Join(" · ", Keymap.KeysOf(owner.S, r.Id)));
                    it.Tag = r;
                    if (r.Header) it.ForeColor = owner.T.Muted;
                    else if (owner.S.keys.ContainsKey(r.Id)) it.ForeColor = owner.T.Accent;
                    lv.Items.Add(it);
                }
                lv.EndUpdate();
                if (sel >= 0 && sel < lv.Items.Count) { lv.Items[sel].Selected = true; lv.EnsureVisible(sel); }
            };
            Label hint = new Label(); hint.Dock = DockStyle.Top; hint.Height = 44; hint.Padding = new Padding(10, 6, 10, 0);
            hint.Text = "명령을 고르고 \"바꾸기\"를 누른 뒤 새 키를 누르세요. 바꾼 것은 파란색으로 보여요.\n다른 명령이 쓰던 키를 주면 그 명령에서는 빠져요.";
            Button change = new Button(); change.Text = "바꾸기"; change.AutoSize = true;
            Button clear = new Button(); clear.Text = "키 없애기"; clear.AutoSize = true;
            Button reset = new Button(); reset.Text = "이 명령 기본값"; reset.AutoSize = true;
            Button resetAll = new Button(); resetAll.Text = "모두 기본값으로"; resetAll.AutoSize = true;
            Button close = Btn("닫기", DialogResult.Cancel);
            Func<Keymap.Row> cur = delegate { if (lv.SelectedItems.Count == 0) return null; Keymap.Row r = (Keymap.Row)lv.SelectedItems[0].Tag; return r.Header ? null : r; };
            Action done = delegate { owner.S.Save(); owner.ReloadKeys(); fill(); };
            change.Click += delegate
            {
                Keymap.Row r = cur();
                if (r == null) return;
                string k = CaptureKey(owner, r.Label);
                if (k == null) return;
                // 복사·붙여넣기 같은 기본 키를 가져가면 찾기 칸 같은 입력 상자에서도 그 키가 안 먹는다: 한 번 묻는다
                if (Array.IndexOf(ReservedKeys, k) >= 0 && MessageBox.Show(f, k + " 는 복사·붙여넣기·실행 취소 같은 기본 동작에 쓰는 키예요.\n이 명령에 주면 그 기본 동작은 이 키로 할 수 없게 돼요. 그래도 바꿀까요?", "단축키",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                // 다른 명령이 쓰던 키는 그 명령에서 뺀다
                foreach (Keymap.Row o in Keymap.Rows)
                {
                    if (o.Header || o.Id == r.Id) continue;
                    string[] ks = Keymap.KeysOf(owner.S, o.Id);
                    if (ks.Contains(k)) owner.S.keys[o.Id] = ks.Where(x => x != k).ToArray();
                }
                owner.S.keys[r.Id] = new[] { k };
                done();
            };
            clear.Click += delegate { Keymap.Row r = cur(); if (r == null) return; owner.S.keys[r.Id] = new string[0]; done(); };
            reset.Click += delegate { Keymap.Row r = cur(); if (r == null) return; owner.S.keys.Remove(r.Id); done(); };
            resetAll.Click += delegate { owner.S.keys.Clear(); done(); };
            lv.DoubleClick += delegate { change.PerformClick(); };
            f.Controls.Add(lv); f.Controls.Add(hint); f.Controls.Add(Buttons(change, clear, reset, resetAll, close));
            Finish(owner, f);
            fill();
            f.ShowDialog(owner);
        }
    }

    static readonly string[] ReservedKeys = { "Ctrl+C", "Ctrl+V", "Ctrl+X", "Ctrl+Z", "Ctrl+Y", "Ctrl+A", "Alt+F4", "Ctrl+Insert", "Shift+Insert", "Shift+Delete" };

    class KeyForm : Form
    {
        public string Result;
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == System.Windows.Forms.Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); return true; }
            string k = Keymap.Format(keyData);
            if (k != "") { Result = k; DialogResult = DialogResult.OK; Close(); }
            return true;
        }
    }

    static string CaptureKey(MainForm owner, string label)
    {
        using (KeyForm f = new KeyForm())
        {
            f.Text = "단축키 바꾸기"; f.Font = owner.Font; f.StartPosition = FormStartPosition.CenterParent; f.ClientSize = new Size(360, 110);
            f.FormBorderStyle = FormBorderStyle.FixedDialog; f.MinimizeBox = false; f.MaximizeBox = false; f.ShowInTaskbar = false; f.ShowIcon = false;
            f.BackColor = owner.T.Panel; f.ForeColor = owner.T.Ink;
            Label l = new Label(); l.Dock = DockStyle.Fill; l.TextAlign = ContentAlignment.MiddleCenter;
            l.Text = label + "\n\n새 단축키를 누르세요 (Esc: 취소)";
            f.Controls.Add(l);
            FitScreen(owner, f);
            return f.ShowDialog(owner) == DialogResult.OK ? f.Result : null;
        }
    }

    // ---------- 버전·오류 기록 ----------
    public static string LogReport(MainForm owner)
    {
        StringBuilder sb = new StringBuilder();
        Process p = Process.GetCurrentProcess();
        sb.AppendLine("웹패드 " + Program.Version + " · 네이티브(Scintilla) · " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine(Environment.OSVersion + " · .NET " + Environment.Version + " · " + (Environment.Is64BitProcess ? "64비트" : "32비트"));
        sb.AppendLine("메모리 " + (p.PrivateMemorySize64 / 1024 / 1024) + "MB · 창 " + owner.Width + "x" + owner.Height + " · 배율 " + (int)Math.Round(Ui.Scale * 100) + "% · 글꼴 " + owner.EditorFontName() + " " + owner.S.fs + "pt · 테마 " + (owner.T.Dark ? "어둡게" : "밝게"));
        sb.AppendLine();
        sb.AppendLine("[열린 탭]");
        int i = 0;
        foreach (Doc d in owner.Docs)
        {
            i++;
            int lines = d.Sci != null ? d.Sci.Lines.Count : -1, chars = d.Sci != null ? d.Sci.TextLength : d.PendingText.Length;
            sb.AppendLine(i + (d == owner.Active ? "*" : "") + " " + d.Lang + " " + (lines >= 0 ? lines + "줄 " : "(아직 안 엶) ") + chars + "자 " + d.Enc + (d.Eol == "\n" ? " LF" : " CRLF") + (d.Dirty ? " 수정됨" : "") + (d.GridOn ? " 표" : ""));
        }
        sb.AppendLine();
        sb.AppendLine("[오류 기록 " + Log.Count + "건]");
        if (Log.Count == 0) sb.AppendLine("기록된 오류가 없어요");
        lock (Log.Items)
            for (int k = Log.Items.Count - 1; k >= 0; k--)
            {
                Log.Entry e = Log.Items[k];
                sb.AppendLine("--- " + e.T + (e.N > 1 ? " (" + e.N + "번)" : "") + " · " + e.Where);
                sb.AppendLine(e.Msg);
                if (!string.IsNullOrEmpty(e.Stack)) sb.AppendLine(e.Stack);
            }
        return sb.ToString();
    }

    public static void ErrLog(MainForm owner)
    {
        using (Form f = Make(owner, "버전·오류 기록 (문서 내용과 파일 이름은 들어가지 않아요)", 820, 560))
        {
            TextBox t = new TextBox(); t.Multiline = true; t.ReadOnly = true; t.ScrollBars = ScrollBars.Both; t.WordWrap = false; t.Dock = DockStyle.Fill; t.Font = owner.EditorFont();
            t.Text = LogReport(owner);
            Button copy = new Button(); copy.Text = "복사"; copy.AutoSize = true;
            Button clear = new Button(); clear.Text = "기록 지우기"; clear.AutoSize = true;
            copy.Click += delegate { MainForm.SetClipboard(t.Text); owner.Toast("복사했어요"); };
            clear.Click += delegate { Log.Clear(); t.Text = LogReport(owner); };
            f.Controls.Add(t); f.Controls.Add(Buttons(copy, clear, Btn("닫기", DialogResult.Cancel)));
            Finish(owner, f);
            f.Shown += delegate { t.Select(0, 0); };
            f.ShowDialog(owner);
        }
    }

    // ---------- 업데이트 ----------
    public static void Update(MainForm owner)
    {
        using (Form f = Make(owner, "새 버전 " + owner.S.updLatest, 460, 190))
        {
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            Label l = new Label(); l.Dock = DockStyle.Top; l.Height = 70; l.Padding = new Padding(12, 10, 12, 0);
            l.Text = "지금 쓰는 버전은 " + Program.Version + " 이에요. 업데이트하면 새 버전을 받아 웹패드를 다시 켜요. 열어 둔 탭과 저장하지 않은 글은 그대로 돌아와요.";
            Label msg = new Label(); msg.Dock = DockStyle.Top; msg.Height = 50; msg.Padding = new Padding(12, 0, 12, 0);
            Button go = new Button(); go.Text = "지금 업데이트"; go.AutoSize = true;
            Button notes = new Button(); notes.Text = "바뀐 점 보기"; notes.AutoSize = true;
            Button later = Btn("나중에", DialogResult.Cancel);
            notes.Click += delegate { try { Process.Start(Program.Repo + "/releases/latest"); } catch (Exception) { } };
            bool busy = false;
            go.Click += delegate
            {
                if (busy) return;
                busy = true; go.Enabled = notes.Enabled = later.Enabled = false;
                msg.ForeColor = owner.T.Muted; msg.Text = "새 버전을 받는 중… 잠시만 기다려 주세요";
                string ver = owner.S.updLatest;
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string err = null;
                    try { Program.ApplyUpdate(ver); } catch (Exception ex) { err = ex.Message; }
                    try
                    {
                        f.BeginInvoke(new Action(delegate
                        {
                            if (err == null) { msg.Text = "다시 켜는 중…"; f.DialogResult = DialogResult.OK; f.Close(); owner.RestartAfterUpdate(); return; }
                            busy = false; go.Enabled = notes.Enabled = later.Enabled = true;
                            msg.ForeColor = owner.T.Danger;
                            msg.Text = "업데이트하지 못했어요. " + err + " \"바뀐 점 보기\"로 받기 페이지를 열어 직접 받을 수 있어요.";
                            Log.Error("업데이트", err, "");
                        }));
                    }
                    catch (Exception) { }
                });
            };
            f.FormClosing += delegate(object o, FormClosingEventArgs e) { if (busy && f.DialogResult != DialogResult.OK) e.Cancel = true; };
            f.Controls.Add(msg); f.Controls.Add(l); f.Controls.Add(Buttons(notes, later, go));
            Finish(owner, f);
            f.ShowDialog(owner);
        }
    }

    // ---------- 폴더에서 찾기 ----------
    public static bool FindInFiles(MainForm owner, string initial, FindOptions opt, out string query, out string filter)
    {
        query = null; filter = null;
        using (Form f = Make(owner, "폴더에서 찾기 · " + owner.S.root, 560, 190))
        {
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            TextBox q = new TextBox(); q.SetBounds(12, 12, 536, 24); q.Text = initial ?? "";
            TextBox flt = new TextBox(); flt.SetBounds(12, 44, 536, 24); flt.Text = owner.S.fifFilter ?? "";
            Label fl = new Label(); fl.SetBounds(12, 72, 536, 18); fl.Text = "파일 형식 (예: *.abap;*.txt — 비우면 모두)";
            CheckBox c1 = new CheckBox(); c1.Text = "대소문자"; c1.Checked = opt.Case; c1.SetBounds(12, 96, 90, 22);
            CheckBox c2 = new CheckBox(); c2.Text = "단어 단위"; c2.Checked = opt.Word; c2.SetBounds(106, 96, 90, 22);
            CheckBox c3 = new CheckBox(); c3.Text = "정규식"; c3.Checked = opt.Re; c3.SetBounds(200, 96, 90, 22);
            Label note = new Label(); note.SetBounds(12, 122, 536, 18); note.Text = "하위 폴더까지 모두 찾아요. 결과는 5,000곳까지 보여줘요.";
            Button ok = Btn("찾기", DialogResult.OK);
            f.Controls.AddRange(new Control[] { q, flt, fl, c1, c2, c3, note, Buttons(ok, Btn("취소", DialogResult.Cancel)) });
            f.AcceptButton = ok;
            Finish(owner, f);
            fl.ForeColor = note.ForeColor = owner.T.Muted;
            f.Shown += delegate { q.Focus(); q.SelectAll(); };
            if (f.ShowDialog(owner) != DialogResult.OK || q.Text == "") return false;
            opt.Case = c1.Checked; opt.Word = c2.Checked; opt.Re = c3.Checked; if (opt.Re) opt.Ext = false;
            owner.S.fifFilter = flt.Text.Trim(); owner.S.Save();
            query = q.Text; filter = flt.Text.Trim();
            return true;
        }
    }

    // ---------- 폴더 고르기: 윈도우 기본 창 (탐색기와 같은 모양) ----------
    [ComImport, Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
    class FileOpenDialogCom { }

    [ComImport, Guid("42f85136-db7e-439c-85f1-e4075d135fc8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOpenDialog
    {
        [PreserveSig] int Show(IntPtr parent);
        void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
        void SetFileTypeIndex(uint iFileType);
        void GetFileTypeIndex(out uint piFileType);
        void Advise(IntPtr pfde, out uint pdwCookie);
        void Unadvise(uint dwCookie);
        void SetOptions(uint fos);
        void GetOptions(out uint pfos);
        void SetDefaultFolder(IShellItem psi);
        void SetFolder(IShellItem psi);
        void GetFolder(out IShellItem ppsi);
        void GetCurrentSelection(out IShellItem ppsi);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
        void GetResult(out IShellItem ppsi);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem
    {
        void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
        void GetParent(out IShellItem ppsi);
        void GetDisplayName(uint sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    static extern void SHCreateItemFromParsingName(string pszPath, IntPtr pbc, ref Guid riid, out IShellItem ppv);

    public static string PickFolder(IntPtr owner, string start)
    {
        IFileOpenDialog dlg = (IFileOpenDialog)new FileOpenDialogCom();
        try
        {
            dlg.SetOptions(0x20 | 0x40 | 0x800); // 폴더 고르기 | 실제 파일 시스템만 | 경로가 있어야 함
            dlg.SetTitle("폴더 열기");
            if (!string.IsNullOrEmpty(start) && Directory.Exists(start))
            {
                Guid iid = typeof(IShellItem).GUID;
                IShellItem si;
                try { SHCreateItemFromParsingName(start, IntPtr.Zero, ref iid, out si); dlg.SetFolder(si); } catch (Exception) { }
            }
            if (dlg.Show(owner) != 0) return null;
            IShellItem result;
            dlg.GetResult(out result);
            string path;
            result.GetDisplayName(0x80058000, out path); // SIGDN_FILESYSPATH
            return path;
        }
        finally { Marshal.ReleaseComObject(dlg); }
    }
}
