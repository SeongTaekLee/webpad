// 폴더 탐색기: 폴더 열기, 파일 이름 검색, "텍스트만" 필터, 확장자 필터
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

public partial class MainForm
{
    TreeView tree;
    TextBox treeSearch, treeExt;
    CheckBox treeTextOnly;
    Label treeTitle;
    System.Windows.Forms.Timer treeTimer;
    int searchSeq;

    void BuildSidebar()
    {
        tree = new TreeView();
        tree.Dock = DockStyle.Fill; tree.BorderStyle = System.Windows.Forms.BorderStyle.None; tree.HideSelection = false; tree.ShowLines = false; tree.FullRowSelect = true; tree.ShowNodeToolTips = true;
        tree.BeforeExpand += delegate(object o, TreeViewCancelEventArgs e) { FillNode(e.Node); };
        tree.NodeMouseDoubleClick += delegate(object o, TreeNodeMouseClickEventArgs e) { OpenNode(e.Node); };
        tree.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter && tree.SelectedNode != null) { OpenNode(tree.SelectedNode); e.Handled = true; e.SuppressKeyPress = true; } };

        FlowLayoutPanel head = new FlowLayoutPanel(); head.Dock = DockStyle.Top; head.AutoSize = true; head.Padding = new Padding(4, 2, 4, 2);
        head.Controls.AddRange(new Control[] { FlatBtn("폴더 열기", OpenFolderCmd), FlatBtn("새로 고침", RefreshTree), FlatBtn("모두 접기", delegate { tree.CollapseAll(); if (tree.Nodes.Count > 0) tree.Nodes[0].Expand(); }) });
        treeTitle = new Label(); treeTitle.Dock = DockStyle.Top; treeTitle.AutoEllipsis = true; treeTitle.Height = 22; treeTitle.Padding = new Padding(6, 3, 6, 0); treeTitle.Text = "열린 폴더 없음";

        TableLayoutPanel filt = new TableLayoutPanel(); filt.Dock = DockStyle.Top; filt.AutoSize = true; filt.ColumnCount = 2; filt.Padding = new Padding(4, 0, 4, 4);
        filt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); filt.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        treeSearch = new TextBox(); treeSearch.Dock = DockStyle.Fill; treeSearch.Margin = new Padding(0, 2, 4, 2);
        SetCue(treeSearch, "파일 이름 검색");
        treeTextOnly = new CheckBox(); treeTextOnly.Text = "텍스트만"; treeTextOnly.AutoSize = true; treeTextOnly.Checked = S.treeTextOnly; treeTextOnly.Margin = new Padding(0, 4, 0, 0);
        new ToolTip().SetToolTip(treeTextOnly, "엑셀·PDF·그림처럼 열 수 없는 파일을 숨겨요");
        treeExt = new TextBox(); treeExt.Dock = DockStyle.Fill; treeExt.Margin = new Padding(0, 2, 4, 2); treeExt.Text = S.treeExt;
        SetCue(treeExt, "확장자 (예: abap, sql)");
        filt.Controls.Add(treeSearch, 0, 0); filt.Controls.Add(treeTextOnly, 1, 0); filt.Controls.Add(treeExt, 0, 1);

        treeTimer = new System.Windows.Forms.Timer(); treeTimer.Interval = 300;
        treeTimer.Tick += delegate { treeTimer.Stop(); S.treeExt = treeExt.Text.Trim(); S.Save(); RefreshTree(); };
        treeSearch.TextChanged += delegate { treeTimer.Stop(); treeTimer.Start(); };
        treeExt.TextChanged += delegate { treeTimer.Stop(); treeTimer.Start(); };
        treeTextOnly.CheckedChanged += delegate { S.treeTextOnly = treeTextOnly.Checked; S.Save(); RefreshTree(); };

        Ui.Fit(head); Ui.Fit(treeTitle); Ui.Fit(filt); tree.Indent = Ui.X(tree.Indent);
        sidePanel.Controls.Add(tree);
        sidePanel.Controls.Add(filt);
        sidePanel.Controls.Add(treeTitle);
        sidePanel.Controls.Add(head);
        if (S.root != "" && Directory.Exists(S.root)) RefreshTree(); else S.root = "";
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);
    static void SetCue(TextBox t, string cue)
    {
        t.HandleCreated += delegate { SendMessage(t.Handle, 0x1501, new IntPtr(1), cue); };
        if (t.IsHandleCreated) SendMessage(t.Handle, 0x1501, new IntPtr(1), cue);
    }

    void ThemeSidebar()
    {
        sidePanel.BackColor = T.Panel;
        ThemeControls(sidePanel, T);
        tree.BackColor = T.Panel; tree.ForeColor = T.Ink; tree.Font = uiFont; tree.ItemHeight = (int)(uiFont.Height * 1.35);
        treeTitle.ForeColor = T.Muted;
    }

    void OpenFolderCmd()
    {
        string p = Dialogs.PickFolder(Handle, S.root);
        if (p != null) SetRoot(p);
    }

    public void SetRoot(string path)
    {
        S.root = path.TrimEnd('\\', '/');
        if (S.root.Length == 2 && S.root[1] == ':') S.root += "\\";
        S.Save();
        if (!S.sideOpen) Run("toggleSidebar");
        treeSearch.Text = "";
        RefreshTree();
    }

    HashSet<string> ExtFilter()
    {
        HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string x in (S.treeExt ?? "").Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries)) set.Add("." + x.Trim().TrimStart('*').TrimStart('.'));
        return set;
    }

    bool FileShown(string name, HashSet<string> exts)
    {
        if (S.treeTextOnly && FileIO.BinExt.IsMatch(name)) return false;
        if (exts.Count > 0 && !exts.Contains(Path.GetExtension(name))) return false;
        return true;
    }

    public void RefreshTree()
    {
        if (tree == null) return;
        if (S.root == "" || !Directory.Exists(S.root)) { tree.Nodes.Clear(); treeTitle.Text = "열린 폴더 없음"; return; }
        treeTitle.Text = S.root;
        string q = treeSearch.Text.Trim();
        if (q != "") { SearchTree(q); return; }
        HashSet<string> open = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        CollectExpanded(tree.Nodes, open);
        tree.BeginUpdate();
        tree.Nodes.Clear();
        TreeNode root = new TreeNode(Path.GetFileName(S.root) == "" ? S.root : Path.GetFileName(S.root));
        root.Tag = S.root; root.Name = "dir";
        root.Nodes.Add(new TreeNode("…"));
        tree.Nodes.Add(root);
        root.Expand();
        Reexpand(root, open);
        tree.EndUpdate();
    }

    static void CollectExpanded(TreeNodeCollection nodes, HashSet<string> open)
    {
        foreach (TreeNode n in nodes) if (n.IsExpanded && n.Name == "dir") { open.Add((string)n.Tag); CollectExpanded(n.Nodes, open); }
    }

    void Reexpand(TreeNode node, HashSet<string> open)
    {
        foreach (TreeNode n in node.Nodes) if (n.Name == "dir" && open.Contains((string)n.Tag)) { n.Expand(); Reexpand(n, open); }
    }

    void FillNode(TreeNode node)
    {
        if (node.Name != "dir") return;
        if (!(node.Nodes.Count == 1 && node.Nodes[0].Tag == null)) return;
        node.Nodes.Clear();
        HashSet<string> exts = ExtFilter();
        try
        {
            DirectoryInfo di = new DirectoryInfo((string)node.Tag);
            // 파일이 수만 개인 폴더에서 창이 몇 초씩 멈추지 않게: 한 폴더에 3,000개까지만 보여 준다 (나머지는 이름 찾기로)
            const int Cap = 3000;
            List<TreeNode> add = new List<TreeNode>();
            List<FileSystemInfo> items = di.EnumerateFileSystemInfos().ToList();
            int more = 0;
            foreach (FileSystemInfo fi in items.Where(x => (x.Attributes & FileAttributes.Directory) != 0).OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                if (!S.showHidden && IsHiddenSystem(fi)) continue;
                if (add.Count >= Cap) { more++; continue; }
                TreeNode n = new TreeNode("📁 " + fi.Name);
                n.Tag = fi.FullName; n.Name = "dir";
                n.Nodes.Add(new TreeNode("…"));
                add.Add(n);
            }
            foreach (FileSystemInfo fi in items.Where(x => (x.Attributes & FileAttributes.Directory) == 0).OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                if (!S.showHidden && IsHiddenSystem(fi)) continue;
                if (!FileShown(fi.Name, exts)) continue;
                if (add.Count >= Cap) { more++; continue; }
                TreeNode n = new TreeNode(fi.Name);
                n.Tag = fi.FullName; n.Name = "file"; n.ToolTipText = fi.FullName;
                add.Add(n);
            }
            if (more > 0)
            {
                TreeNode n = new TreeNode("… " + more.ToString("N0") + "개 더 있어요 (위 칸에서 이름으로 찾으세요)");
                n.Name = "err"; n.Tag = ""; n.ForeColor = T.Muted;
                add.Add(n);
            }
            node.Nodes.AddRange(add.ToArray());
        }
        catch (Exception ex)
        {
            TreeNode n = new TreeNode("(열 수 없어요: " + ex.Message + ")");
            n.Name = "err"; n.Tag = "";
            node.Nodes.Add(n);
        }
    }

    void OpenNode(TreeNode n)
    {
        if (n == null || n.Name != "file") return;
        OpenPath((string)n.Tag, true);
    }

    // 파일 이름 검색: 열어 둔 폴더 아래 전체에서 이름에 그 글이 들어간 파일
    void SearchTree(string q)
    {
        int seq = ++searchSeq;
        string root = S.root; bool hidden = S.showHidden;
        HashSet<string> exts = ExtFilter();
        bool textOnly = S.treeTextOnly;
        ThreadPool.QueueUserWorkItem(delegate
        {
            List<string> found = new List<string>();
            string ql = q.ToLowerInvariant();
            int scanned = 0;
            Stack<string> stack = new Stack<string>();
            stack.Push(root);
            while (stack.Count > 0 && found.Count < 300 && scanned < 200000 && seq == searchSeq)
            {
                string dir = stack.Pop();
                try
                {
                    foreach (FileSystemInfo fi in new DirectoryInfo(dir).EnumerateFileSystemInfos())
                    {
                        scanned++;
                        if (!hidden && IsHiddenSystem(fi)) continue;
                        if ((fi.Attributes & FileAttributes.Directory) != 0) { if (!SkipDirs.Contains(fi.Name)) stack.Push(fi.FullName); continue; }
                        if (textOnly && FileIO.BinExt.IsMatch(fi.Name)) continue;
                        if (exts.Count > 0 && !exts.Contains(Path.GetExtension(fi.Name))) continue;
                        if (fi.Name.ToLowerInvariant().Contains(ql)) { found.Add(fi.FullName); if (found.Count >= 300) break; }
                    }
                }
                catch (Exception) { }
            }
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (seq != searchSeq || treeSearch.Text.Trim() != q) return;
                    found.Sort(StringComparer.CurrentCultureIgnoreCase);
                    tree.BeginUpdate();
                    tree.Nodes.Clear();
                    foreach (string p in found)
                    {
                        TreeNode n = new TreeNode(RelPath(p));
                        n.Tag = p; n.Name = "file"; n.ToolTipText = p;
                        tree.Nodes.Add(n);
                    }
                    if (found.Count == 0) { TreeNode n = new TreeNode("(찾은 파일이 없어요)"); n.Name = "err"; n.Tag = ""; tree.Nodes.Add(n); }
                    tree.EndUpdate();
                    treeTitle.Text = S.root + " · " + found.Count + (found.Count >= 300 ? "+" : "") + "개";
                }));
            }
            catch (Exception) { }
        });
    }

    public List<string> TreeFileNames()
    {
        List<string> r = new List<string>();
        CollectNames(tree.Nodes, r);
        return r;
    }
    static void CollectNames(TreeNodeCollection nodes, List<string> r)
    {
        foreach (TreeNode n in nodes) { if (n.Name == "file") r.Add((string)n.Tag); CollectNames(n.Nodes, r); }
    }
}
