// 도구: CSV 표 편집, 두 탭 비교, 사용자 언어, 자동 포맷·JSON·변환, 구조 목록
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using ScintillaNET;

public partial class MainForm
{
    DiffView diffView;
    Doc diffA, diffB;

    void BuildToolCommands()
    {
        Cmds["toggleGrid"] = ToggleGrid;
        Cmds["compare"] = CompareCmd; Cmds["closeCompare"] = CloseCompare;
        Cmds["nextDiff"] = delegate { if (diffView != null) diffView.NextDiff(); };
        Cmds["prevDiff"] = delegate { if (diffView != null) diffView.PrevDiff(); };
        Cmds["outline"] = OutlineCmd;
        Cmds["swapCompare"] = delegate { if (diffView != null) { diffView.Swap(); Doc t = diffA; diffA = diffB; diffB = t; } };
        Cmds["csvAddRow"] = delegate { if (Active != null && Active.GridOn) Active.Grid.csvAddRow(); };
        Cmds["csvDelRow"] = delegate { if (Active != null && Active.GridOn) Active.Grid.csvDelRow(); };
        Cmds["csvAddCol"] = delegate { if (Active != null && Active.GridOn) Active.Grid.csvAddCol(); };
        Cmds["csvDelCol"] = delegate { if (Active != null && Active.GridOn) Active.Grid.csvDelCol(); };
        Cmds["refreshTree"] = RefreshTree;
        BuildFormatCommands();
    }

    // ---------- CSV 표 ----------
    void ThemeGrid(CsvGrid g) { g.ApplyTheme(T.Bg, T.Ink, T.Line, T.Accent, T.Sel, T.Muted, EditorFont()); }

    public void ToggleGrid()
    {
        Doc d = Active;
        if (d == null) return;
        if (diffView != null) CloseCompare();
        if (!d.GridOn)
        {
            if (d.Lang != "csv") { Toast("CSV 문법일 때만 표로 편집할 수 있어요 (상태 표시줄에서 문법을 CSV 로 바꾸세요)"); return; }
            EnsureEditor(d);
            if (d.Grid == null)
            {
                CsvGrid g = new CsvGrid();
                g.Dock = DockStyle.Fill; g.Visible = false;
                // 표를 켰을 때와 글이 같아지면(실행 취소로 되돌림) 고친 것이 없는 것으로 본다
                g.Changed += delegate { d.GridTouched = g.PeekText() != d.GridBase; d.SnapDirty = true; d.ChangeStamp++; tabs.Invalidate(); if (d == Active) UpdateStatus(); };
                g.BackToTextRequested += delegate { if (d == Active && d.GridOn) ToggleGrid(); };
                g.Notify += delegate(string msg) { Toast(msg); };
                editorHost.Controls.Add(g);
                d.Grid = g;
                ThemeGrid(g);
            }
            d.Grid.LoadText(d.Sci.Text, d.Title);
            d.GridTouched = false; d.GridBase = d.Grid.PeekText();
            d.GridOn = true;
            d.Grid.Visible = true; d.Grid.BringToFront(); d.Sci.Visible = false;
            if (findBar.Visible) CloseFind();
            d.Grid.FocusGrid();
        }
        else
        {
            d.Grid.CommitEdit();
            SyncGridToEditor(d);
            d.GridOn = false;
            d.Sci.Visible = true; d.Sci.BringToFront(); d.Grid.Visible = false;
            d.Sci.Focus();
        }
        UpdateStatus();
    }

    // 표에서 고친 내용을 편집기 글에 반영한다 (실행 취소 기록은 남긴다)
    void SyncGridToEditor(Doc d)
    {
        if (d.Grid == null || d.Sci == null) return;
        // 표에서 아무것도 안 고쳤으면 글을 건드리지 않는다 (표를 거치면 따옴표·공백 표기가 정리되어 글이 달라질 수 있다)
        if (!d.GridTouched) return;
        string t = FileIO.NormalizeEol(d.Grid.GetText(), d.Eol);
        if (t != d.Sci.Text) ReplaceAllText(d.Sci, t);
        d.GridTouched = false; d.GridBase = d.Grid.PeekText();
    }

    // ---------- 두 탭 비교 ----------
    void ThemeDiff() { diffView.ApplyTheme(T.Bg, T.Ink, T.Line, T.Accent, T.Sel, T.Muted, EditorFont()); }

    void CompareCmd()
    {
        if (Docs.Count < 2) { Toast("비교하려면 탭이 두 개 이상 있어야 해요"); return; }
        Doc a = Active, b;
        List<Doc> others = Docs.Where(x => x != a).ToList();
        if (others.Count == 1) b = others[0];
        else
        {
            int i = Dialogs.Pick(this, "\"" + a.Title + "\" 와 비교할 탭", others.Select(x => x.FullPath).ToList(), 0);
            if (i < 0) return;
            b = others[i];
        }
        StartCompare(a, b);
    }

    public void StartCompare(Doc a, Doc b)
    {
        CloseCompare();
        if (a.GridOn) { Activate(a); ToggleGrid(); }
        diffA = a; diffB = b;
        diffView = new DiffView();
        diffView.Dock = DockStyle.Fill;
        ThemeDiff();
        diffView.IgnoreWhitespace = S.diffWs;
        diffView.CloseRequested += delegate { CloseCompare(); };
        diffView.SwapRequested += delegate { if (diffView != null) { diffView.Swap(); Doc t = diffA; diffA = diffB; diffB = t; } };
        editorHost.Controls.Add(diffView);
        diffView.BringToFront();
        if (findBar.Visible) CloseFind();
        diffView.Compare(a.Title, a.Text, b.Title, b.Text);
        diffView.Focus();
        if (diffView.DiffCount == 0) Toast("두 탭의 내용이 같아요");
    }

    public void CloseCompare()
    {
        if (diffView == null) return;
        S.diffWs = diffView.IgnoreWhitespace; S.Save();
        DiffView v = diffView;
        diffView = null; diffA = diffB = null;
        editorHost.Controls.Remove(v);
        v.Dispose();
        if (Active != null)
        {
            Control show = Active.GridOn && Active.Grid != null ? (Control)Active.Grid : Active.Sci;
            if (show != null) { show.Visible = true; show.BringToFront(); show.Focus(); }
        }
    }

    // ---------- Notepad++ 사용자 언어 ----------
    void ImportUdl()
    {
        using (OpenFileDialog dlg = new OpenFileDialog())
        {
            dlg.Title = "Notepad++ 사용자 언어(XML) 불러오기"; dlg.Filter = "XML (*.xml)|*.xml|모든 파일 (*.*)|*.*"; dlg.Multiselect = true;
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            int n = 0; string bad = null;
            foreach (string p in dlg.FileNames)
            {
                try
                {
                    if (new FileInfo(p).Length > 4 * 1024 * 1024) throw new Exception("파일이 너무 커요");
                    string enc;
                    string xml = FileIO.Decode(File.ReadAllBytes(p), out enc);
                    n += Langs.ImportUdlAll(xml).Count;
                    if (!S.udl.Contains(xml)) S.udl.Add(xml);        // 같은 파일을 다시 불러와도 설정이 불어나지 않게
                }
                catch (Exception ex) { bad = Path.GetFileName(p) + ": " + ex.Message; }
            }
            // 하나가 실패해도 먼저 불러온 것은 저장하고 반영한다
            S.Save();
            AfterLangsChanged();
            if (bad != null) Toast(bad, true);
            else Toast("사용자 언어 " + n + "개를 불러왔어요. 상태 표시줄의 문법에서 고를 수 있어요");
        }
    }

    void ClearUdl()
    {
        S.udl.Clear(); S.Save();
        Langs.ClearUdl();
        AfterLangsChanged();
        Toast("불러온 사용자 언어를 지웠어요");
    }

    void AfterLangsChanged()
    {
        foreach (Doc d in Docs)
        {
            if (Langs.Get(d.Lang).Id != d.Lang) d.Lang = Langs.ForFileName(d.Title);
            else if (d.Lang == "text") { string g = Langs.ForFileName(d.Title); if (g != "text") d.Lang = g; }
            if (d.Sci != null) { Highlighter.Attach(d.Sci, d.Lang); Highlighter.ApplyColors(d.Sci, T.Dark); }
        }
        UpdateStatus();
    }
}
