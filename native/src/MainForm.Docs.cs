// 문서와 탭: 새 문서, 열기, 저장, 닫기, 임시 저장·복원, 바깥에서 바뀐 파일
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using ScintillaNET;

public partial class MainForm
{
    int nextId = 1;
    bool sessionDirty;

    class ClosedTab { public string Path, Name, Text, Enc, Eol, Lang; }
    List<ClosedTab> closedTabs = new List<ClosedTab>();

    public void MarkSession() { sessionDirty = true; }

    // 묻는 창. 자동 검증 중에는 창을 띄우지 않고 정해 둔 답(stAnswer, 없으면 기본값)을 쓴다.
    DialogResult Ask(string text, MessageBoxButtons buttons, MessageBoxIcon icon, DialogResult selfTestDefault)
    {
        if (Program.SelfTest && !stAsk) return stAnswer != DialogResult.None ? stAnswer : selfTestDefault;
        return MessageBox.Show(this, text, "웹패드", buttons, icon);
    }

    public Doc NewDoc(string text = "", string name = null)
    {
        int n = 1;
        while (name == null && Docs.Any(d => d.Path == null && d.Name == "새 문서 " + n)) n++;
        Doc doc = new Doc();
        doc.Id = nextId++;
        doc.Name = name ?? "새 문서 " + n;
        doc.Eol = text == "" ? "\r\n" : FileIO.DetectEol(text);
        doc.PendingText = FileIO.NormalizeEol(text, doc.Eol);
        doc.ForceDirty = text != "";
        doc.SnapDirty = true;
        Docs.Add(doc);
        Activate(doc);
        MarkSession();
        return doc;
    }

    void OpenFileDialogCmd()
    {
        using (OpenFileDialog dlg = new OpenFileDialog())
        {
            dlg.Multiselect = true; dlg.Title = "파일 열기"; dlg.Filter = "모든 파일 (*.*)|*.*";
            if (Active != null && Active.Path != null) { try { dlg.InitialDirectory = Path.GetDirectoryName(Active.Path); } catch (Exception) { } }
            if (dlg.ShowDialog(this) == DialogResult.OK) foreach (string p in dlg.FileNames) OpenPath(p, true);
        }
    }

    public Doc FindDoc(string path)
    {
        foreach (Doc d in Docs) if (d.Path != null && string.Equals(d.Path, path, StringComparison.OrdinalIgnoreCase)) return d;
        return null;
    }

    public Doc OpenPath(string path, bool activate)
    {
        try { path = Path.GetFullPath(path); } catch (Exception) { }
        Doc ex = FindDoc(path);
        if (ex != null) { if (activate) Activate(ex); return ex; }
        byte[] bytes;
        try
        {
            FileInfo fi = new FileInfo(path);
            if (!fi.Exists) { Toast("파일이 없어요\n" + path, true); return null; }
            if (fi.Length > 300L * 1024 * 1024) { Toast("파일이 너무 커요 (300MB 초과)\n" + path, true); return null; }
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception e) { Toast("파일을 열 수 없어요\n" + path + "\n" + e.Message, true); return null; }
        if (LooksBinary(bytes))
        {
            if (Program.SelfTest || MessageBox.Show(this, Path.GetFileName(path) + "\n\n글이 아닌 파일 같아요. 그래도 열까요?", "웹패드", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return null;
        }
        Doc doc = new Doc();
        doc.Id = nextId++;
        doc.Path = path; doc.Name = Path.GetFileName(path);
        string enc; bool lossy;
        string text = FileIO.Decode(bytes, out enc, out lossy);
        doc.Enc = enc; doc.Eol = FileIO.DetectEol(text); doc.Lossy = lossy;
        doc.PendingText = FileIO.NormalizeEol(text, doc.Eol);
        doc.Lang = Langs.ForFileName(doc.Name);
        if (lossy) Toast("읽을 수 없는 바이트가 있어서 그 자리가 \uFFFD 로 보여요.\n이대로 저장하면 그 부분은 원래대로 돌아오지 않아요\n" + path, true);
        try { doc.Mtime = Util.Mtime(path); } catch (Exception) { }
        // 손대지 않은 빈 새 문서 하나만 있으면 그 자리를 쓴다
        if (Docs.Count == 1 && Docs[0].Path == null && !Docs[0].Dirty && Docs[0].Text == "") RemoveDoc(Docs[0]);
        Docs.Add(doc);
        AddRecent(path);
        if (activate || Active == null) Activate(doc);
        tabs.Invalidate();
        MarkSession();
        return doc;
    }

    static bool LooksBinary(byte[] b)
    {
        if (b.Length >= 2 && ((b[0] == 0xFF && b[1] == 0xFE) || (b[0] == 0xFE && b[1] == 0xFF))) return false;
        int lim = Math.Min(b.Length, 8000);
        for (int i = 0; i < lim; i++) if (b[i] == 0) return true;
        return false;
    }

    void AddRecent(string path)
    {
        S.recent.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        S.recent.Insert(0, path);
        if (S.recent.Count > 20) S.recent.RemoveRange(20, S.recent.Count - 20);
        S.Save();
    }

    public void Activate(Doc doc)
    {
        if (doc == null) return;
        if (diffView != null) CloseCompare();
        EnsureEditor(doc);
        Doc prev = Active;
        Active = doc;
        Control show = doc.GridOn && doc.Grid != null ? (Control)doc.Grid : doc.Sci;
        show.Visible = true;
        show.BringToFront();
        if (prev != null && prev != doc)
        {
            if (prev.Sci != null) prev.Sci.Visible = false;
            if (prev.Grid != null) prev.Grid.Visible = false;
        }
        tabs.Active = doc;
        tabs.EnsureVisible(doc);
        if (!findBar.ContainsFocus) show.Focus();
        UpdateStatus();
        if (findBar.Visible) RefreshFindMarks(); else { matches.Clear(); findMarksStale = true; }      // 찾기 줄이 닫혀 있어도 F3 은 이 탭에서 다시 찾는다
        MarkSession();
    }

    public void SetText(Doc d, string text)
    {
        if (d.Sci == null) { d.PendingText = text; d.ForceDirty = true; d.SnapDirty = true; return; }
        ReplaceAllText(d.Sci, text);
    }

    // 실행 취소 기록을 지우지 않고 문서 전체를 바꾼다
    // 문서를 통째로 바꾸면 줄에 붙은 북마크가 사라지므로, 같은 줄 번호에 다시 붙인다.
    public static void ReplaceAllText(Scintilla s, string text)
    {
        List<int> marks = new List<int>();
        for (int l = 0; l < s.Lines.Count; l++)
        {
            l = s.Lines[l].MarkerNext(1u << BM);
            if (l < 0) break;
            marks.Add(l);
        }
        s.BeginUndoAction();
        s.TargetWholeDocument();
        s.ReplaceTarget(text);
        s.EndUndoAction();
        foreach (int l in marks) if (l < s.Lines.Count && (s.Lines[l].MarkerGet() & (1u << BM)) == 0) s.Lines[l].MarkerAdd(BM);
    }

    // ---------- 저장 ----------
    public bool Save(Doc d)
    {
        if (d == null) return false;
        if (d.Path == null) return SaveAs(d);
        return WriteDoc(d, d.Path);
    }

    public bool SaveAs(Doc d)
    {
        if (d == null) return false;
        using (SaveFileDialog dlg = new SaveFileDialog())
        {
            dlg.Title = "다른 이름으로 저장"; dlg.Filter = "모든 파일 (*.*)|*.*";
            dlg.FileName = d.Path != null ? Path.GetFileName(d.Path) : (d.Name.IndexOf('.') >= 0 ? d.Name : d.Name + ".txt");
            if (d.Path != null) { try { dlg.InitialDirectory = Path.GetDirectoryName(d.Path); } catch (Exception) { } }
            else if (S.root != "" && Directory.Exists(S.root)) dlg.InitialDirectory = S.root;
            if (dlg.ShowDialog(this) != DialogResult.OK) return false;
            return SaveTo(d, dlg.FileName);
        }
    }

    public bool SaveTo(Doc d, string path)
    {
        Doc other = FindDoc(path);
        if (other != null && other != d) { Toast("이미 다른 탭에 열려 있는 파일이에요\n" + path, true); return false; }
        bool newName = d.Path == null || !string.Equals(d.Path, path, StringComparison.OrdinalIgnoreCase);
        if (!WriteDoc(d, path)) return false;
        if (newName)
        {
            string oldLangGuess = Langs.ForFileName(d.Name);
            d.Path = path; d.Name = Path.GetFileName(path);
            string guess = Langs.ForFileName(d.Name);
            if (d.Lang == "text" || d.Lang == oldLangGuess) SetLang(d, guess);
            AddRecent(path);
        }
        UpdateStatus(); tabs.Invalidate(); MarkSession();
        return true;
    }

    // auto: 1초마다 도는 자동 저장. 묻는 창을 띄우지 않고, 조금이라도 애매하면 쓰지 않는다 (임시 저장에는 글이 남아 있다).
    bool WriteDoc(Doc d, string path, bool auto = false)
    {
        try
        {
            bool grid = d.GridOn && d.Grid != null;
            if (auto)
            {
                if (d.Lossy) return false;
                if (grid && d.Grid.IsEditing) return false;                    // 칸에 치고 있는 중에는 끊지 않는다
                if (File.Exists(path) && d.Mtime != 0 && Util.Mtime(path) != d.Mtime) return false;   // 바깥에서 바뀐 파일: 묻는 쪽(CheckExternalChanges)에 맡긴다
            }
            else if (string.Equals(path, d.Path, StringComparison.OrdinalIgnoreCase) && d.Mtime != 0 && File.Exists(path) && Util.Mtime(path) != d.Mtime)
            {
                if (Ask(d.Title + "\n\n이 파일을 연 뒤에 다른 프로그램이 내용을 바꿨어요.\n지금 내용으로 덮어쓸까요?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, DialogResult.Yes) != DialogResult.Yes) return false;
            }
            if (grid) { d.Grid.CommitEdit(); SyncGridToEditor(d); }
            if (!auto)
            {
                string before = d.Sci != null ? d.Sci.Text : null;
                ApplySaveOptions(d);
                if (grid && d.Sci != null && d.Sci.Text != before) { d.Grid.LoadText(d.Sci.Text, d.Title); d.GridTouched = false; d.GridBase = d.Grid.PeekText(); }
            }
            string text = d.Text;
            int bad;
            byte[] bytes = FileIO.Encode(text, d.Enc, out bad);
            if (bad > 0)
            {
                if (auto) { stSnap.Text = "자동 저장 안 함 (인코딩에 없는 글자)"; return false; }
                if (Ask("이 인코딩(" + stEnc.Text + ")으로 쓸 수 없는 글자 " + bad + "개가 ? 로 바뀌어요.\n그래도 저장할까요?\n\n(상태 표시줄에서 UTF-8 로 바꾸면 그대로 저장돼요)",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, DialogResult.Yes) != DialogResult.Yes) return false;
            }
            if (d.Lossy && text.IndexOf('\uFFFD') >= 0)
            {
                if (Ask(d.Title + "\n\n이 파일은 열 때 읽을 수 없는 바이트가 있었어요 (\uFFFD 로 보이는 자리).\n저장하면 그 부분은 원래대로 돌아오지 않아요. 그래도 저장할까요?",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning, DialogResult.Yes) != DialogResult.Yes) return false;
            }
            Util.WriteFileSafe(path, bytes);
            d.Mtime = Util.Mtime(path);
            d.ForceDirty = false; d.Missing = false; d.Lossy = false;
            if (d.Sci != null) d.Sci.SetSavePoint();
            d.SnapDirty = true;
            UpdateStatus(); tabs.Invalidate(); MarkSession();
            stSnap.Text = "저장됨 " + DateTime.Now.ToString("HH:mm:ss");
            return true;
        }
        catch (Exception e)
        {
            if (auto) stSnap.Text = "자동 저장 실패";
            else Toast("저장하지 못했어요\n" + path + "\n" + e.Message, true);
            return false;
        }
    }

    // 저장 옵션: 줄 끝 공백 제거, 마지막 줄 바꿈 넣기
    void ApplySaveOptions(Doc d)
    {
        if (!S.trimSave && !S.finalNl) return;
        string text = d.Text, t2 = text;
        if (S.trimSave) t2 = System.Text.RegularExpressions.Regex.Replace(t2, @"[ \t]+(?=\r?\n|$)", "");
        if (S.finalNl && t2.Length > 0 && !t2.EndsWith("\n")) t2 += d.Eol;
        if (t2 == text) return;
        if (d.Sci != null)
        {
            Scintilla s = d.Sci;
            int line = s.CurrentLine, col = s.CurrentPosition - s.Lines[line].Position, first = s.FirstVisibleLine;
            ReplaceAllText(s, t2);
            int lp = s.Lines[Math.Min(line, s.Lines.Count - 1)].Position, le = s.Lines[Math.Min(line, s.Lines.Count - 1)].EndPosition;
            s.GotoPosition(Math.Min(lp + col, Math.Max(lp, le - d.Eol.Length)));
            s.FirstVisibleLine = first;
        }
        else d.PendingText = t2;
    }

    void SaveAll()
    {
        int n = 0;
        foreach (Doc d in Docs.ToList()) if (d.Dirty && d.Path != null) { if (Save(d)) n++; }
        foreach (Doc d in Docs.ToList()) if (d.Dirty && d.Path == null && d.Text != "") { Activate(d); if (Save(d)) n++; }
        Toast(n > 0 ? n + "개를 저장했어요" : "저장할 것이 없어요");
    }

    // ---------- 닫기 ----------
    public bool CloseDoc(Doc d, bool ask = true)
    {
        if (d == null || !Docs.Contains(d)) return true;
        if (d.GridOn && d.Grid != null) d.Grid.CommitEdit();      // 치고 있던 칸까지 넣은 뒤에 수정 여부를 본다
        if (diffView != null && (d == diffA || d == diffB)) CloseCompare();
        if (ask && d.Dirty && d.Text != "" && (!Program.SelfTest || stAsk))
        {
            Activate(d);
            DialogResult r = MessageBox.Show(this, d.Title + "\n\n저장하지 않은 내용이 있어요. 저장할까요?", "웹패드", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return false;
            if (r == DialogResult.Yes && !Save(d)) return false;
        }
        ClosedTab c = new ClosedTab();
        c.Path = d.Path; c.Name = d.Name; c.Enc = d.Enc; c.Eol = d.Eol; c.Lang = d.Lang;
        if (d.Path == null || d.Dirty) c.Text = d.Text;
        if (d.Path != null || (c.Text ?? "") != "") { closedTabs.Add(c); if (closedTabs.Count > 20) closedTabs.RemoveAt(0); }
        int idx = Docs.IndexOf(d);
        bool wasActive = d == Active;
        RemoveDoc(d);
        if (Docs.Count == 0) { Active = null; NewDoc(); }
        else if (wasActive) { Active = null; Activate(Docs[Math.Min(idx, Docs.Count - 1)]); }
        tabs.Invalidate();
        MarkSession();
        return true;
    }

    void RemoveDoc(Doc d)
    {
        Docs.Remove(d);
        if (d.Sci != null) { editorHost.Controls.Remove(d.Sci); d.Sci.Dispose(); d.Sci = null; }
        if (d.Grid != null) { editorHost.Controls.Remove(d.Grid); d.Grid.Dispose(); d.Grid = null; }
        if (Active == d) Active = null;
        try { File.Delete(SnapFile(d.Id)); } catch (Exception) { }
    }

    void CloseDocs(List<Doc> list, Doc keep)
    {
        foreach (Doc d in list) { if (d == keep) continue; if (!CloseDoc(d)) return; }
        if (keep != null && Docs.Contains(keep)) Activate(keep);
    }

    void ReopenClosed()
    {
        while (closedTabs.Count > 0)
        {
            ClosedTab c = closedTabs[closedTabs.Count - 1];
            closedTabs.RemoveAt(closedTabs.Count - 1);
            if (c.Path != null && FindDoc(c.Path) != null) { Activate(FindDoc(c.Path)); return; }
            if (c.Path != null && c.Text == null)
            {
                if (File.Exists(c.Path)) { OpenPath(c.Path, true); return; }
                continue;
            }
            Doc d = NewDoc(c.Text ?? "", c.Name);
            d.Path = c.Path; d.Enc = c.Enc; d.Lang = c.Lang;
            if (c.Path != null) { try { d.Mtime = Util.Mtime(c.Path); } catch (Exception) { } }
            SetLang(d, c.Lang);
            tabs.Invalidate(); UpdateStatus();
            return;
        }
        Toast("다시 열 탭이 없어요");
    }

    // ---------- 임시 저장 / 복원 ----------
    string stSessionDir;      // 자동 검증에서 "임시 저장을 쓸 수 없는 상황"을 만들 때만 쓴다
    string SessionDir { get { return stSessionDir ?? Path.Combine(Program.Data, "session"); } }
    string SnapFile(int id) { return Path.Combine(SessionDir, id + ".txt"); }

    class SessDoc
    {
        public int id; public string path, name, enc, eol, lang; public bool dirty, grid; public long mtime;
        public int caret, anchor, first; public List<int> bm;
    }
    class Sess { public int active, nextId; public List<SessDoc> docs = new List<SessDoc>(); }

    bool inSnap, snapFailShown;
    void SnapshotTick()
    {
        if (inSnap) return;          // 자동 저장이 띄운 창이 떠 있는 동안 타이머가 다시 들어오지 않게
        bool any = sessionDirty;
        foreach (Doc d in Docs) if (d.SnapDirty || (d.GridOn && d.Grid != null && d.Grid.IsEditing)) any = true;
        if (!any) return;
        inSnap = true;
        try
        {
            if (S.autoSave) foreach (Doc d in Docs.ToList()) if (d.Path != null && d.Dirty && !d.Missing && d.SnapDirty) WriteDoc(d, d.Path, true);
            if (SaveSession(false)) snapFailShown = false;
            else if (!snapFailShown) { snapFailShown = true; Toast("임시 저장을 하지 못했어요. 디스크가 가득 찼거나 쓸 수 없는 폴더예요.\n저장하지 않은 글은 파일로 저장해 두세요", true); }
        }
        finally { inSnap = false; }
    }

    // 탭 하나의 글을 쓰지 못해도 나머지 탭과 목록은 쓴다. 전부 잘 썼으면 true.
    public bool SaveSession(bool final)
    {
        bool ok = true;
        try
        {
            Directory.CreateDirectory(SessionDir);
            Sess s = new Sess();
            s.active = Active != null ? Active.Id : 0; s.nextId = nextId;
            foreach (Doc d in Docs)
            {
                SessDoc x = new SessDoc();
                x.id = d.Id; x.path = d.Path; x.name = d.Name; x.enc = d.Enc; x.eol = d.Eol; x.lang = d.Lang; x.mtime = d.Mtime; x.grid = d.GridOn;
                bool keepText = d.Path == null || d.Dirty;
                x.dirty = d.Dirty;
                if (d.Sci != null)
                {
                    x.caret = d.Sci.CurrentPosition; x.anchor = d.Sci.AnchorPosition; x.first = d.Sci.FirstVisibleLine;
                    x.bm = Bookmarks(d);
                }
                else { x.caret = d.PendCaret; x.anchor = d.PendAnchor; x.first = d.PendFirst; x.bm = d.PendBookmarks; }
                try
                {
                    bool typing = d.GridOn && d.Grid != null && d.Grid.IsEditing;
                    if (keepText)
                    {
                        if (d.SnapDirty || typing || !File.Exists(SnapFile(d.Id))) Util.WriteAtomic(SnapFile(d.Id), new UTF8Encoding(false).GetBytes(d.Text));
                    }
                    else { try { if (File.Exists(SnapFile(d.Id))) File.Delete(SnapFile(d.Id)); } catch (Exception) { } }
                    d.SnapDirty = false;
                }
                catch (Exception ex) { ok = false; Log.Error("임시 저장 (탭)", ex); }
                s.docs.Add(x);
            }
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            string idx = Path.Combine(SessionDir, "index.json");
            Util.WriteAtomic(idx, Encoding.UTF8.GetBytes(js.Serialize(s)), idx + ".bak");
            sessionDirty = false;
            stSnap.Text = ok ? "임시 저장됨 " + DateTime.Now.ToString("HH:mm:ss") : "임시 저장 실패";
        }
        catch (Exception ex)
        {
            ok = false;
            Log.Error("임시 저장", ex);
            stSnap.Text = "임시 저장 실패";
        }
        return ok;
    }

    static Sess ReadIndex(string file)
    {
        try
        {
            if (!File.Exists(file)) return null;
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            Sess s = js.Deserialize<Sess>(File.ReadAllText(file, Encoding.UTF8));
            return s != null && s.docs != null ? s : null;
        }
        catch (Exception) { return null; }
    }

    void RestoreSession()
    {
        if (!Directory.Exists(SessionDir)) return;
        string idx = Path.Combine(SessionDir, "index.json");
        // 목록이 깨졌으면(전원이 나갔거나 디스크 오류) 바로 전 목록으로, 그것도 없으면 남아 있는 글 파일만으로 되살린다
        Sess s = ReadIndex(idx);
        bool broken = false;
        if (s == null && (File.Exists(idx) || File.Exists(idx + ".bak")))
        {
            broken = true;
            Log.Error("복원", "임시 저장 목록을 읽지 못했어요", "");
            try { if (File.Exists(idx)) File.Copy(idx, Path.Combine(SessionDir, "index.bad.json"), true); } catch (Exception) { }
            s = ReadIndex(idx + ".bak");
        }
        if (s == null) s = new Sess();
        Doc act = null;
        HashSet<int> used = new HashSet<int>();
        foreach (SessDoc x in s.docs)
        {
            if (x == null || used.Contains(x.id)) continue;
            try
            {
                Doc d = new Doc();
                d.Id = x.id; d.Path = x.path; d.Name = x.name ?? ""; d.Enc = x.enc ?? "utf-8"; d.Eol = x.eol == "\n" ? "\n" : "\r\n"; d.Lang = x.lang ?? "text"; d.Mtime = x.mtime;
                d.PendCaret = x.caret; d.PendAnchor = x.anchor; d.PendFirst = x.first; d.PendBookmarks = x.bm;
                string snap = SnapFile(x.id);
                bool hasSnap = File.Exists(snap), hasFile = x.path != null && File.Exists(x.path);
                if (hasSnap && (x.dirty || x.path == null || !hasFile))
                {
                    d.PendingText = FileIO.NormalizeEol(File.ReadAllText(snap, Encoding.UTF8), d.Eol);
                    d.ForceDirty = x.dirty || x.path != null;
                }
                else if (hasFile)
                {
                    string enc; bool lossy;
                    string text = FileIO.Decode(File.ReadAllBytes(x.path), out enc, out lossy);
                    string eol = FileIO.DetectEol(text);
                    text = FileIO.NormalizeEol(text, eol);
                    string st = hasSnap ? File.ReadAllText(snap, Encoding.UTF8) : null;
                    if (st != null && FileIO.NormalizeEol(st, eol) != text && Util.Mtime(x.path) == x.mtime)
                    {
                        // 목록에는 "저장됨"인데 글 파일이 남아 있고 파일과 다르다: 목록을 쓰기 직전에 꺼진 것. 남은 글을 살린다
                        d.PendingText = FileIO.NormalizeEol(st, d.Eol);
                        d.ForceDirty = true;
                    }
                    else
                    {
                        d.Enc = enc; d.Eol = eol; d.Lossy = lossy;
                        d.PendingText = text;
                        d.Mtime = Util.Mtime(x.path);
                    }
                }
                else continue;       // 저장돼 있던 파일이 없어졌고 남은 글도 없으면 탭을 되살리지 않는다
                d.GridOn = false;
                Docs.Add(d);
                used.Add(d.Id);
                if (x.id == s.active) act = d;
                if (d.Id >= nextId) nextId = d.Id + 1;
            }
            catch (Exception ex) { Log.Error("탭 복원", ex); }
        }
        if (s.nextId > nextId) nextId = s.nextId;
        // 목록에 없는 글 파일: 목록보다 늦게 쓰였거나 목록이 깨진 것. 버리지 않고 탭으로 되살린다
        int recovered = 0;
        try
        {
            foreach (string f in Directory.GetFiles(SessionDir, "*.txt"))
            {
                int id;
                if (!int.TryParse(Path.GetFileNameWithoutExtension(f), out id) || used.Contains(id)) continue;
                if (id >= nextId) nextId = id + 1;
                try
                {
                    string text = File.ReadAllText(f, Encoding.UTF8);
                    if (text.Trim() == "") { File.Delete(f); continue; }
                    Doc d = new Doc();
                    d.Id = id; d.Name = "복구된 글 " + (++recovered);
                    d.Eol = FileIO.DetectEol(text); d.PendingText = FileIO.NormalizeEol(text, d.Eol);
                    d.ForceDirty = true; d.SnapDirty = true;
                    Docs.Add(d); used.Add(id);
                }
                catch (Exception ex) { Log.Error("글 복구", ex); }
            }
        }
        catch (Exception ex) { Log.Error("글 복구", ex); }
        if (Docs.Count > 0) Activate(act ?? Docs[0]);
        if (recovered > 0) Toast("임시 저장 목록에 없던 글 " + recovered + "개를 \"복구된 글\" 탭으로 되살렸어요", true);
        else if (broken) Toast("임시 저장 목록이 깨져 있어서 바로 전 목록으로 되살렸어요", true);
        MarkSession();
    }

    // ---------- 바깥에서 바뀐 파일 ----------
    // 창 활성화·타이머에서 부르는 쪽. 자동 검증은 묻지 않고 다시 불러오므로, 아무 때나 끼어들면 검증 결과가 흔들린다.
    // 검증 중에는 저절로 돌지 않고, 검증이 CheckExternalChanges 를 직접 부른다.
    void AutoCheckExternal() { if (!Program.SelfTest) CheckExternalChanges(); }
    bool checkingExternal;
    void CheckExternalChanges()
    {
        if (checkingExternal) return;
        checkingExternal = true;
        try
        {
            foreach (Doc d in Docs.ToList())
            {
                if (d.Path == null) continue;
                long mt;
                try
                {
                    if (!File.Exists(d.Path))
                    {
                        if (!d.Missing) { d.Missing = true; d.ForceDirty = true; tabs.Invalidate(); Toast("파일이 지워졌거나 옮겨졌어요. 내용은 탭에 남아 있어요\n" + d.Path, true); }
                        continue;
                    }
                    mt = Util.Mtime(d.Path);
                }
                catch (Exception) { continue; }
                if (mt == d.Mtime) continue;
                long was = d.Mtime;
                d.Mtime = mt;
                if (d.Dirty && !Program.SelfTest)
                {
                    Activate(d);
                    if (MessageBox.Show(this, d.Title + "\n\n다른 프로그램이 이 파일을 바꿨어요. 다시 불러올까요?\n(예: 파일 내용으로 바꿈 / 아니요: 지금 편집 중인 내용 유지)", "웹패드", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) continue;
                }
                if (!ReloadFromDisk(d)) d.Mtime = was;      // 아직 쓰는 중이라 못 읽었으면 다음에 다시 본다
            }
        }
        finally { checkingExternal = false; }
    }

    public bool ReloadFromDisk(Doc d)
    {
        try
        {
            string enc; bool lossy;
            string text = FileIO.Decode(File.ReadAllBytes(d.Path), out enc, out lossy);
            d.Enc = enc; d.Eol = FileIO.DetectEol(text); d.Lossy = lossy;
            text = FileIO.NormalizeEol(text, d.Eol);
            d.ForceDirty = false; d.Missing = false;
            if (d.GridOn && d.Grid != null) { d.Grid.LoadText(text, d.Title); d.GridTouched = false; d.GridBase = d.Grid.PeekText(); }
            if (d.Sci != null)
            {
                Scintilla s = d.Sci;
                int line = s.CurrentLine, col = s.CurrentPosition - s.Lines[line].Position, first = s.FirstVisibleLine;
                s.EolMode = d.Eol == "\n" ? Eol.Lf : Eol.CrLf;
                ReplaceAllText(s, text);
                s.SetSavePoint();
                line = Math.Min(line, s.Lines.Count - 1);
                s.GotoPosition(Math.Min(s.Lines[line].Position + col, s.Lines[line].EndPosition));
                s.FirstVisibleLine = first;
            }
            else d.PendingText = text;
            d.SnapDirty = true;
            tabs.Invalidate(); UpdateStatus();
            if (d == Active) Toast("다른 프로그램이 바꾼 내용을 다시 불러왔어요");
            return true;
        }
        catch (Exception ex) { Log.Error("다시 불러오기", ex); return false; }
    }
}
