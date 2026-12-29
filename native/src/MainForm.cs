// 메인 창: 배치, 메뉴, 단축키, 상태 표시줄, 테마
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using ScintillaNET;

public partial class MainForm : Form
{
    public Settings S;
    public Theme T;
    public List<Doc> Docs = new List<Doc>();
    public Doc Active;
    public Dictionary<string, Action> Cmds = new Dictionary<string, Action>();
    Dictionary<Keys, string> keyLookup;

    MenuStrip menu;
    TabStrip tabs;
    Panel sidePanel, rightPanel, editorHost;
    Splitter sideSplit;
    StatusStrip status;
    ToolStripStatusLabel stPath, stPos, stSel, stEol, stSnap, stUpd, stVer;
    ToolStripDropDownButton stEnc, stLang;
    List<ToolStripItem> quick = new List<ToolStripItem>(); // 메뉴 옆 바로가기 버튼
    ToolStripMenuItem mLang; // 오른쪽 위 "언어: ABAP ▾" (1.x 와 같은 자리)
    Label toastLabel;
    System.Windows.Forms.Timer toastTimer, snapTimer, pollTimer, idleTimer;
    ContextMenuStrip tabMenu, editMenu;
    Doc ctxDoc;                       // 탭 메뉴를 연 탭
    List<string> startFiles;
    EventWaitHandle wake;
    Font uiFont;
    bool loaded;

    public MainForm(List<string> files)
    {
        startFiles = files;
        S = Settings.Load();
        T = Theme.For(S.theme);
        Text = "웹패드";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
        uiFont = new Font("맑은 고딕", 9f * Ui.Sim);
        Font = uiFont;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        AllowDrop = true;
        LoadBounds();
        foreach (string x in S.udl) { try { Langs.ImportUdl(x); } catch (Exception) { } }

        BuildCommands();
        BuildLayout();
        BuildMenus();
        keyLookup = Keymap.BuildLookup(S);
        ApplyTheme();

        DragEnter += delegate(object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
        DragDrop += delegate(object s, DragEventArgs e) { DropFiles(e.Data.GetData(DataFormats.FileDrop) as string[]); };
        Load += delegate { OnLoaded(); };
        FormClosing += OnClosingForm;
        Activated += delegate { if (loaded) CheckExternalChanges(); };
        Log.Changed += delegate { try { if (IsHandleCreated) BeginInvoke(new Action(UpdateVerUi)); } catch (Exception) { } };

        // 두 번째로 실행된 웹패드가 보낸 파일을 받는다
        // (신호는 Program.Main 이 뮤텍스를 잡자마자 만들어 둔다: 창이 뜨기 전에 온 파일도 놓치지 않게)
        wake = Program.Wake ?? new EventWaitHandle(false, EventResetMode.AutoReset, Program.Key + "_evt");
        Thread t = new Thread(delegate()
        {
            while (true)
            {
                wake.WaitOne();
                if (IsDisposed) return;
                try { BeginInvoke(new Action(ProcessInbox)); } catch (Exception) { Thread.Sleep(300); try { wake.Set(); } catch (Exception) { return; } }      // 창 핸들이 아직 없으면 조금 있다 다시
            }
        });
        t.IsBackground = true;
        t.Start();
    }

    void OnLoaded()
    {
        // 복원이 도중에 실패해도 창과 임시 저장 타이머는 꼭 살아 있어야 한다
        try { RestoreSession(); } catch (Exception ex) { Log.Error("복원", ex); }
        try { foreach (string f in startFiles) OpenPath(f, true); } catch (Exception ex) { Log.Error("시작 파일", ex); }
        if (Docs.Count == 0) NewDoc();
        if (Active == null) Activate(Docs[0]);
        loaded = true;
        snapTimer = new System.Windows.Forms.Timer(); snapTimer.Interval = 1000; snapTimer.Tick += delegate { SnapshotTick(); }; snapTimer.Start();
        pollTimer = new System.Windows.Forms.Timer(); pollTimer.Interval = 3000; pollTimer.Tick += delegate { if (ContainsFocus) CheckExternalChanges(); }; pollTimer.Start();
        idleTimer = new System.Windows.Forms.Timer(); idleTimer.Interval = 250; idleTimer.Tick += delegate { IdleTick(); }; idleTimer.Start();
        UpdateVerUi(); UpdateUpdUi();
        if (!Program.SelfTest && S.updAuto && DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond - S.updAt > 20L * 3600 * 1000)
        {
            System.Windows.Forms.Timer ut = new System.Windows.Forms.Timer(); ut.Interval = 4000;
            ut.Tick += delegate { ut.Stop(); CheckUpdate(false); };
            ut.Start();
        }
        if (Program.SelfTest) BeginInvoke(new Action(delegate { SelfTest.Run(this); }));
        else BeginInvoke(new Action(FirstRunNotice));
        // 켜지는 동안 다른 웹패드가 넘긴 파일
        if (Directory.Exists(Program.Inbox) && Directory.GetFiles(Program.Inbox, "*.txt").Length > 0) BeginInvoke(new Action(ProcessInbox));
    }

    // 1.x(웹뷰 판)에서 넘어온 첫 실행: 그때의 탭과 설정은 브라우저 저장소에 있어서 가져오지 못한다는 것을 한 번 알린다
    void FirstRunNotice()
    {
        string mark = Path.Combine(Program.Data, "v2.txt");
        try
        {
            if (File.Exists(mark)) return;
            File.WriteAllText(mark, Program.Version);
            if (!Directory.Exists(Path.Combine(Program.Data, "profile"))) return;
        }
        catch (Exception) { return; }
        MessageBox.Show(this, "웹패드가 2.0 으로 바뀌었어요. 더 가볍고 빨라졌어요.\n\n" +
            "이전 버전(1.x)에서 열어 두었던 탭, 저장하지 않은 글, 설정(테마·글꼴·단축키)은 새 버전으로 가져오지 못했어요. 디스크에 저장한 파일은 그대로예요.\n\n" +
            "저장하지 않은 글이 필요하면: 받기 페이지에서 1.4.7 을 받아 WebPad147.exe 같은 다른 이름으로 이 exe 와 같은 폴더에 두고 실행하세요. 예전 탭이 그대로 보여요. 저장한 뒤에는 그 파일을 지우면 돼요.",
            "웹패드 2.0", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    void ProcessInbox()
    {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        if (!Directory.Exists(Program.Inbox)) return;
        foreach (string f in Directory.GetFiles(Program.Inbox, "*.txt"))
        {
            string[] paths = new string[0];
            try { paths = File.ReadAllText(f).Split('\n'); File.Delete(f); } catch (Exception) { }
            foreach (string p in paths) if (p.Trim() != "") OpenPath(p.Trim(), true);
        }
    }

    void DropFiles(string[] paths)
    {
        if (paths == null) return;
        foreach (string p in paths)
        {
            if (Directory.Exists(p)) SetRoot(p);
            else OpenPath(p, true);
        }
    }

    // ---------- 배치 ----------
    void BuildLayout()
    {
        SuspendLayout();
        rightPanel = new Panel(); rightPanel.Dock = DockStyle.Fill;
        editorHost = new Panel(); editorHost.Dock = DockStyle.Fill;
        rightPanel.Controls.Add(editorHost);
        BuildResults();                     // 아래: 찾기 결과 목록
        BuildFindBar();                     // 위: 찾기·바꾸기
        tabs = new TabStrip(); tabs.Docs = Docs;
        tabs.TabSelected += delegate(Doc d) { Activate(d); };
        tabs.TabClose += delegate(Doc d) { CloseDoc(d); };
        tabs.TabContext += OpenTabMenu;
        tabs.NewTab += delegate { NewDoc(); };
        tabs.Reordered += delegate { MarkSession(); };
        rightPanel.Controls.Add(tabs);

        sidePanel = new Panel(); sidePanel.Dock = DockStyle.Left; sidePanel.Width = Ui.X(Math.Max(120, S.side));   // S.side 는 100% 기준 너비
        sideSplit = new Splitter(); sideSplit.Dock = DockStyle.Left; sideSplit.Width = Ui.X(4); sideSplit.MinSize = Ui.X(120);
        sideSplit.SplitterMoved += delegate { S.side = (int)Math.Round(sidePanel.Width / Ui.Scale); S.Save(); };
        BuildSidebar();

        status = new StatusStrip(); status.SizingGrip = false; status.ShowItemToolTips = true;
        stPath = new ToolStripStatusLabel(""); stPath.Spring = true; stPath.TextAlign = ContentAlignment.MiddleLeft;
        stPos = new ToolStripStatusLabel("줄 1, 칸 1");
        stSel = new ToolStripStatusLabel("");
        stEol = new ToolStripStatusLabel("CRLF"); stEol.IsLink = false; stEol.ToolTipText = "줄바꿈 방식 바꾸기";
        stEol.Click += delegate { ToggleEol(); };
        stEnc = new ToolStripDropDownButton("UTF-8"); stEnc.ShowDropDownArrow = false; stEnc.ToolTipText = "저장할 인코딩";
        foreach (string[] en in new[] { new[] { "utf-8", "UTF-8" }, new[] { "utf-8-bom", "UTF-8 BOM" }, new[] { "euc-kr", "ANSI (EUC-KR)" }, new[] { "utf-16le", "UTF-16 LE" }, new[] { "utf-16be", "UTF-16 BE" } })
        {
            string id = en[0];
            stEnc.DropDownItems.Add(en[1], null, delegate { SetEncoding(id); });
        }
        stLang = new ToolStripDropDownButton(""); stLang.ToolTipText = "문법(언어) 고르기";
        stLang.DropDownOpening += delegate { FillLangMenu(stLang.DropDownItems); };
        stLang.DropDownItems.Add("-");
        stSnap = new ToolStripStatusLabel("임시 저장 대기");
        stUpd = new ToolStripStatusLabel(""); stUpd.Visible = false; stUpd.ToolTipText = "새 버전이 나왔어요. 누르면 업데이트할 수 있어요";
        stUpd.Click += delegate { OpenUpdate(); };
        stVer = new ToolStripStatusLabel("v" + Program.Version); stVer.ToolTipText = "버전. 누르면 오류 기록과 진단 정보를 볼 수 있어요";
        stVer.Click += delegate { Run("errLog"); };
        status.Items.AddRange(new ToolStripItem[] { stPath, stPos, stSel, stEol, stEnc, stLang, stSnap, stUpd, stVer });

        menu = new MenuStrip();
        toastLabel = new Label(); toastLabel.AutoSize = true; toastLabel.Visible = false; toastLabel.Padding = new Padding(Ui.X(12), Ui.X(8), Ui.X(12), Ui.X(8));
        toastLabel.MaximumSize = new Size(Ui.X(700), 0);
        toastTimer = new System.Windows.Forms.Timer(); toastTimer.Tick += delegate { toastTimer.Stop(); toastLabel.Visible = false; };

        Controls.Add(rightPanel);
        Controls.Add(sideSplit);
        Controls.Add(sidePanel);
        Controls.Add(status);
        Controls.Add(menu);
        Controls.Add(toastLabel);
        MainMenuStrip = menu;
        toastLabel.BringToFront();
        sidePanel.Visible = sideSplit.Visible = S.sideOpen;
        ResumeLayout();
    }

    public string LastToast = "";
    public void Toast(string msg, bool err = false)
    {
        LastToast = msg;
        toastLabel.Text = msg;
        toastLabel.BackColor = err ? T.Danger : (T.Dark ? Color.FromArgb(70, 74, 82) : Color.FromArgb(50, 54, 60));
        toastLabel.ForeColor = Color.White;
        toastLabel.Visible = true;
        toastLabel.Location = new Point(Math.Max(8, (ClientSize.Width - toastLabel.Width) / 2), ClientSize.Height - status.Height - toastLabel.Height - Ui.X(18));
        toastLabel.BringToFront();
        toastTimer.Stop(); toastTimer.Interval = err ? 4200 : 2200; toastTimer.Start();
    }

    // ---------- 명령 ----------
    public void Run(string id)
    {
        Action a;
        if (!Cmds.TryGetValue(id, out a)) return;
        try { a(); }
        catch (Exception ex) { Log.Error("명령 " + id, ex); Toast("명령을 처리하지 못했어요. " + ex.Message, true); }
        ctxDoc = null;
    }

    void BuildCommands()
    {
        Cmds["newDoc"] = delegate { NewDoc(); };
        Cmds["openFile"] = OpenFileDialogCmd; Cmds["openFolder"] = OpenFolderCmd;
        Cmds["save"] = delegate { Save(Active); }; Cmds["saveAs"] = delegate { SaveAs(Active); }; Cmds["saveAll"] = SaveAll;
        Cmds["closeTab"] = delegate { if (diffView != null && ctxDoc == null) { CloseCompare(); return; } Doc t = ctxDoc ?? Active; if (t != null) CloseDoc(t); };
        Cmds["closeAll"] = delegate { CloseCompare(); CloseDocs(Docs.ToList(), null); };
        Cmds["closeOthers"] = delegate { Doc t = ctxDoc ?? Active; if (t != null) CloseDocs(Docs.Where(d => d != t).ToList(), t); };
        Cmds["closeRight"] = delegate { Doc t = ctxDoc ?? Active; if (t != null) CloseDocs(Docs.Skip(Docs.IndexOf(t) + 1).ToList(), t); };
        Cmds["closeLeft"] = delegate { Doc t = ctxDoc ?? Active; if (t != null) CloseDocs(Docs.Take(Docs.IndexOf(t)).ToList(), t); };
        Cmds["closeSaved"] = delegate { Doc t = ctxDoc ?? Active; CloseDocs(Docs.Where(d => !(d.Dirty && d.Text != "")).ToList(), t); };
        Cmds["copyPath"] = delegate { Doc t = ctxDoc ?? Active; if (t == null) return; SetClipboard(t.FullPath); Toast("경로를 복사했어요\n" + t.FullPath); };
        Cmds["reopenTab"] = ReopenClosed;
        Cmds["nextTab"] = delegate { if (Docs.Count > 1) Activate(Docs[(Docs.IndexOf(Active) + 1) % Docs.Count]); };
        Cmds["prevTab"] = delegate { if (Docs.Count > 1) Activate(Docs[(Docs.IndexOf(Active) - 1 + Docs.Count) % Docs.Count]); };
        Cmds["toggleSidebar"] = delegate { S.sideOpen = !S.sideOpen; S.Save(); sidePanel.Visible = sideSplit.Visible = S.sideOpen; };
        Cmds["fontUp"] = delegate { S.fs = Math.Min(36, S.fs + 1); S.Save(); ApplyEditorSettingsAll(); };
        Cmds["fontDown"] = delegate { S.fs = Math.Max(6, S.fs - 1); S.Save(); ApplyEditorSettingsAll(); };
        Cmds["fontReset"] = delegate { S.fs = 11; S.Save(); ApplyEditorSettingsAll(); };
        Cmds["toggleWs"] = delegate { S.showWs = !S.showWs; S.Save(); ApplyEditorSettingsAll(); };
        Cmds["help"] = delegate { Dialogs.KeysDialog(this); };
        Cmds["errLog"] = delegate { Dialogs.ErrLog(this); };
        Cmds["checkUpdate"] = delegate { Toast("새 버전을 확인하는 중…"); CheckUpdate(true); };
        Cmds["importUdl"] = ImportUdl; Cmds["clearUdl"] = ClearUdl;
        BuildEditCommands();
        BuildFindCommands();
        BuildToolCommands();
    }

    public static void SetClipboard(string text)
    {
        try { if (string.IsNullOrEmpty(text)) Clipboard.Clear(); else Clipboard.SetText(text); } catch (Exception) { }
    }

    // ---------- 메뉴 ----------
    class MenuTag { public string Cmd; }
    ToolStripMenuItem recentMenu, mWs, mSpaces, mAutoSave, mTrimSave, mFinalNl, mHidden, mUpd, mFontMenu, mThemeMenu, mTabMenu;

    ToolStripMenuItem Item(string text, string cmd)
    {
        ToolStripMenuItem it = new ToolStripMenuItem(text);
        MenuTag tag = new MenuTag(); tag.Cmd = cmd; it.Tag = tag;
        it.Click += delegate { Run(cmd); };
        return it;
    }

    static ToolStripMenuItem Cap(string text) { ToolStripMenuItem it = new ToolStripMenuItem(text); it.Enabled = false; return it; }

    ToolStripMenuItem Check(string text, Func<bool> get, Action<bool> set)
    {
        ToolStripMenuItem it = new ToolStripMenuItem(text);
        it.Click += delegate { set(!get()); S.Save(); it.Checked = get(); };
        it.Checked = get();
        return it;
    }

    void BuildMenus()
    {
        ToolStripMenuItem f = new ToolStripMenuItem("파일(&F)");
        recentMenu = new ToolStripMenuItem("최근에 연 파일");
        f.DropDownItems.AddRange(new ToolStripItem[] { Item("새 문서", "newDoc"), Item("열기", "openFile"), Item("폴더 열기", "openFolder"), new ToolStripSeparator(),
            Item("저장", "save"), Item("다른 이름으로 저장", "saveAs"), Item("모두 저장", "saveAll"), new ToolStripSeparator(),
            Item("탭 닫기", "closeTab"), Item("다른 탭 모두 닫기", "closeOthers"), Item("변경 없는 탭 모두 닫기", "closeSaved"), Item("모든 탭 닫기", "closeAll"), Item("닫은 탭 다시 열기", "reopenTab"),
            new ToolStripSeparator(), recentMenu });
        f.DropDownOpening += delegate { FillRecent(); };

        ToolStripMenuItem e = new ToolStripMenuItem("편집(&E)");
        e.DropDownItems.AddRange(new ToolStripItem[] { Item("실행 취소", "undo"), Item("다시 실행", "redo"), new ToolStripSeparator(),
            Item("모두 선택", "selectAll"), Item("줄 복제", "dupLine"), Item("줄 삭제", "delLine"), Item("아래에 줄 추가", "lineBelow"), Item("위에 줄 추가", "lineAbove"),
            Item("줄 위로 이동", "moveUp"), Item("줄 아래로 이동", "moveDown"), Item("주석 켜기/끄기", "toggleComment"), new ToolStripSeparator(),
            Cap("선택한 부분(블록 포함)에만, 선택이 없으면 문서 전체에"),
            Item("시작 공백 삭제", "trimLeading"), Item("끝 공백 삭제", "trimTrailing"), Item("시작과 끝 공백 삭제", "trimBoth"), Item("탭 → 공백", "tabsToSpaces"), new ToolStripSeparator(),
            Item("대문자로", "upper"), Item("소문자로", "lower"), Item("줄 정렬 (오름차순)", "sortAsc"), Item("줄 정렬 (내림차순)", "sortDesc"), Item("중복 줄 제거", "dedupe"), Item("빈 줄 제거", "removeBlank"),
            new ToolStripSeparator(), Item("열 편집 (블록·여러 줄에 숫자·글자 넣기)", "colEditor"), Item("자동 완성", "autocomplete") });

        ToolStripMenuItem fi = new ToolStripMenuItem("찾기(&S)");
        fi.DropDownItems.AddRange(new ToolStripItem[] { Item("찾기", "find"), Item("바꾸기", "replace"), Item("다음 찾기", "findNext"), Item("이전 찾기", "findPrev"),
            Item("모두 찾기 (결과 목록)", "findAll"), Item("폴더에서 찾기", "findInFiles"), new ToolStripSeparator(),
            Item("줄로 이동", "gotoLine"), Item("구조 목록 (함수·메서드·클래스)", "outline"), Item("짝 괄호·블록으로 이동", "matchBrace"), new ToolStripSeparator(),
            Item("북마크 켜기/끄기", "toggleBookmark"), Item("다음 북마크", "nextBookmark"), Item("이전 북마크", "prevBookmark"), Item("북마크 모두 지우기", "clearBookmarks") });

        ToolStripMenuItem v = new ToolStripMenuItem("보기(&V)");
        mWs = new ToolStripMenuItem("공백·탭·줄 끝 표시"); mWs.Click += delegate { Run("toggleWs"); };
        mFontMenu = new ToolStripMenuItem("글꼴"); mThemeMenu = new ToolStripMenuItem("테마");
        foreach (string[] th in new[] { new[] { "", "시스템" }, new[] { "light", "밝게" }, new[] { "dark", "어둡게" } })
        {
            string id = th[0];
            ToolStripMenuItem it = new ToolStripMenuItem(th[1]);
            it.Click += delegate { S.theme = id; S.Save(); T = Theme.For(S.theme); ApplyTheme(); };
            it.Tag = id;
            mThemeMenu.DropDownItems.Add(it);
        }
        v.DropDownItems.AddRange(new ToolStripItem[] { Item("탐색기 보이기/숨기기", "toggleSidebar"), Item("CSV 표로 편집", "toggleGrid"), Item("두 탭 비교", "compare"), Item("비교 닫기", "closeCompare"),
            new ToolStripSeparator(), Item("현재 블록 접기/펴기", "foldToggle"), Item("모두 접기", "foldAll"), Item("모두 펴기", "unfoldAll"), new ToolStripSeparator(),
            mWs, Item("글꼴 크게", "fontUp"), Item("글꼴 작게", "fontDown"), Item("글꼴 기본 크기", "fontReset"), mFontMenu, mThemeMenu });
        v.DropDownOpening += delegate
        {
            mWs.Checked = S.showWs;
            foreach (ToolStripMenuItem it in mThemeMenu.DropDownItems) it.Checked = (string)it.Tag == S.theme;
            mFontMenu.DropDownItems.Clear();
            string cur = EditorFontName();
            foreach (string name in FontChoices())
            {
                string n = name;
                ToolStripMenuItem it = new ToolStripMenuItem(n);
                it.Checked = n == cur;
                it.Click += delegate { S.font = n; S.Save(); ApplyEditorSettingsAll(); };
                mFontMenu.DropDownItems.Add(it);
            }
        };

        ToolStripMenuItem j = new ToolStripMenuItem("정리(&O)");
        j.DropDownItems.AddRange(new ToolStripItem[] { Item("자동 포맷 (문법에 맞게)", "autoFormat"), Cap("선택한 부분만, 없으면 문서 전체"), new ToolStripSeparator(),
            Item("ABAP Pretty Printer", "fmtAbap"), Item("SQL 정리 (강 정렬)", "fmtSql"), new ToolStripSeparator(),
            Item("XML 정리", "fmtXml"), Item("XML 한 줄로 압축", "xmlMinify"), Item("XML 검사", "xmlValidate"), new ToolStripSeparator(),
            Item("JSON 정리", "jsonFormat"), Item("JSON 한 줄로 압축", "jsonMinify"), Item("JSON 키 이름순 정렬", "jsonSort"), Item("JSON 검사", "jsonValidate") });

        ToolStripMenuItem c = new ToolStripMenuItem("변환(&T)");
        c.DropDownItems.AddRange(new ToolStripItem[] { Cap("선택한 부분, 없으면 문서 전체"), Item("Base64로 인코딩", "b64Enc"), Item("Base64 디코딩", "b64Dec"), new ToolStripSeparator(),
            Item("URL 인코딩", "urlEnc"), Item("URL 디코딩", "urlDec"), new ToolStripSeparator(),
            Item("HTML 이스케이프 (&&lt; &&amp;)", "htmlEsc"), Item("HTML 이스케이프 풀기", "htmlUnesc"), Item("유니코드 이스케이프 (\\uXXXX)", "uniEsc"), Item("유니코드 이스케이프 풀기", "uniUnesc"),
            new ToolStripSeparator(), Item("JSON 문자열로 감싸기", "jsonStr"), Item("JSON 문자열 풀기", "jsonUnstr"), Item("유닉스 시간 → 날짜", "epochDate") });

        ToolStripMenuItem st = new ToolStripMenuItem("설정(&P)");
        mTabMenu = new ToolStripMenuItem("탭 크기");
        foreach (int n in new[] { 2, 4, 8 })
        {
            int nn = n;
            ToolStripMenuItem it = new ToolStripMenuItem(n.ToString());
            it.Tag = n;
            it.Click += delegate { S.tab = nn; S.Save(); ApplyEditorSettingsAll(); };
            mTabMenu.DropDownItems.Add(it);
        }
        mSpaces = Check("탭 대신 공백 넣기", () => S.spaces, b => { S.spaces = b; ApplyEditorSettingsAll(); });
        mAutoSave = Check("파일 자동 저장", () => S.autoSave, b => S.autoSave = b);
        mTrimSave = Check("저장할 때 줄 끝 공백 제거", () => S.trimSave, b => S.trimSave = b);
        mFinalNl = Check("저장할 때 마지막 줄 바꿈 넣기", () => S.finalNl, b => S.finalNl = b);
        mHidden = Check("숨김·시스템 파일 표시", () => S.showHidden, b => { S.showHidden = b; RefreshTree(); });
        mUpd = Check("새 버전 자동 확인", () => S.updAuto, b => { S.updAuto = b; if (b) CheckUpdate(false); });
        mUpd.ToolTipText = "하루에 한 번 GitHub 에서 최신 버전 번호만 확인해요. 문서 내용은 보내지 않아요";
        st.DropDownItems.AddRange(new ToolStripItem[] { mTabMenu, mSpaces, new ToolStripSeparator(), mAutoSave, mTrimSave, mFinalNl, mHidden, new ToolStripSeparator(),
            Item("단축키 보기·바꾸기", "help"), Item("버전·오류 기록 보기", "errLog"), mUpd, Item("업데이트 확인", "checkUpdate"),
            Item("Notepad++ 사용자 언어(XML) 불러오기", "importUdl"), Item("불러온 사용자 언어 지우기", "clearUdl") });
        st.DropDownOpening += delegate
        {
            foreach (ToolStripMenuItem it in mTabMenu.DropDownItems) it.Checked = (int)it.Tag == S.tab;
            mSpaces.Checked = S.spaces; mAutoSave.Checked = S.autoSave; mTrimSave.Checked = S.trimSave; mFinalNl.Checked = S.finalNl; mHidden.Checked = S.showHidden; mUpd.Checked = S.updAuto;
        };

        mLang = new ToolStripMenuItem("언어 ▾"); mLang.Alignment = ToolStripItemAlignment.Right; mLang.ToolTipText = "문법(언어) 고르기"; mLang.DropDownDirection = ToolStripDropDownDirection.BelowLeft; // 창 밖으로 넘치지 않게
        mLang.DropDownItems.Add("-"); // 비어 있으면 펼쳐지지 않는다. 펼칠 때 채운다
        mLang.DropDownOpening += delegate { FillLangMenu(mLang.DropDownItems); };

        // 바로가기 버튼 (1.x 와 같은 자리·순서)
        quick.Add(new ToolStripSeparator());
        quick.Add(Quick("📁", "toggleSidebar", "탐색기 보이기/숨기기"));
        quick.Add(Quick("새 문서", "newDoc", "새 문서"));
        quick.Add(Quick("저장", "save", "저장"));
        quick.Add(Quick("찾기", "find", "찾기"));

        menu.Items.AddRange(new ToolStripItem[] { f, e, fi, v, j, c, st });
        menu.Items.AddRange(quick.ToArray());
        menu.Items.Add(mLang);
        menu.ShowItemToolTips = true;
        menu.SizeChanged += delegate { FitMenu(); };
        UpdateMenuKeys();

        tabMenu = new ContextMenuStrip();
        editMenu = new ContextMenuStrip();
        editMenu.Opening += delegate { FillEditMenu(); };
    }

    ToolStripButton Quick(string text, string cmd, string tip)
    {
        ToolStripButton b = new ToolStripButton(text);
        b.DisplayStyle = ToolStripItemDisplayStyle.Text; b.Tag = cmd; b.AccessibleName = tip; b.ToolTipText = tip;
        b.Click += delegate { Run(cmd); };
        return b;
    }

    // 창이 좁으면 언어 이름을 줄이고, 그래도 좁으면 바로가기 버튼을 숨긴다. 언어 메뉴는 늘 보이게 한다
    bool fitting;
    void FitMenu()
    {
        if (fitting || mLang == null || mLang.Owner == null || menu.Width < 10) return;
        fitting = true;
        menu.SuspendLayout();
        try
        {
            string name = Active != null ? Langs.Get(Active.Lang).Name : "";
            string cut = name.Length > 7 ? name.Substring(0, 6).TrimEnd() + "…" : name;
            string[] texts = { "언어: " + name + " ▾", name + " ▾", name + " ▾", cut + " ▾" };
            for (int i = 0; i < texts.Length; i++)
            {
                mLang.Text = texts[i].Replace("&", "&&");      // 사용자 언어 이름에 & 가 들어갈 수 있다
                foreach (ToolStripItem q in quick) q.Available = i < 2;
                int need = 0;
                foreach (ToolStripItem it in menu.Items) if (it.Available) need += it.GetPreferredSize(Size.Empty).Width + it.Margin.Horizontal;
                if (need + 2 <= menu.DisplayRectangle.Width) break;
            }
        }
        finally { menu.ResumeLayout(); fitting = false; }
    }

    // 메뉴 오른쪽에 지금 단축키를 보여준다 (실제 키 처리는 ProcessCmdKey 가 한다)
    public void UpdateMenuKeys()
    {
        foreach (ToolStripMenuItem top in menu.Items.OfType<ToolStripMenuItem>()) SetKeys(top.DropDownItems);
        foreach (ToolStripButton b in quick.OfType<ToolStripButton>())
        {
            string k = Keymap.First(S, (string)b.Tag);
            b.ToolTipText = b.AccessibleName + (k == "" ? "" : " (" + k + ")");
        }
    }

    void SetKeys(ToolStripItemCollection items)
    {
        foreach (ToolStripItem it in items)
        {
            ToolStripMenuItem mi = it as ToolStripMenuItem;
            if (mi == null) continue;
            MenuTag tag = mi.Tag as MenuTag;
            if (tag != null)
            {
                string k = Keymap.First(S, tag.Cmd);
                if (tag.Cmd == "selectAll") k = "Ctrl+A"; else if (tag.Cmd == "undo") k = "Ctrl+Z"; else if (tag.Cmd == "redo") k = "Ctrl+Y";
                mi.ShortcutKeyDisplayString = k == "" ? null : k;
            }
            if (mi.HasDropDownItems) SetKeys(mi.DropDownItems);
        }
    }

    public void ReloadKeys() { keyLookup = Keymap.BuildLookup(S); UpdateMenuKeys(); }

    void FillRecent()
    {
        recentMenu.DropDownItems.Clear();
        foreach (string p in S.recent.Take(15))
        {
            string path = p;
            recentMenu.DropDownItems.Add(path, null, delegate { if (File.Exists(path)) OpenPath(path, true); else { Toast("파일이 없어요\n" + path, true); S.recent.Remove(path); S.Save(); } });
        }
        if (recentMenu.DropDownItems.Count == 0) recentMenu.DropDownItems.Add(Cap("없음"));
        else
        {
            recentMenu.DropDownItems.Add(new ToolStripSeparator());
            recentMenu.DropDownItems.Add("목록 지우기", null, delegate { S.recent.Clear(); S.Save(); });
        }
    }

    void OpenTabMenu(Doc d, Point p)
    {
        ctxDoc = d;
        tabMenu.Items.Clear();
        int i = d != null ? Docs.IndexOf(d) : -1, n = Docs.Count;
        if (d != null)
        {
            tabMenu.Items.Add(Cap(d.FullPath));
            tabMenu.Items.Add(Item("닫기", "closeTab"));
            ToolStripMenuItem o = Item("다른 탭 모두 닫기", "closeOthers"); o.Enabled = n > 1; tabMenu.Items.Add(o);
            ToolStripMenuItem r = Item("오른쪽 탭 모두 닫기", "closeRight"); r.Enabled = i < n - 1; tabMenu.Items.Add(r);
            ToolStripMenuItem l = Item("왼쪽 탭 모두 닫기", "closeLeft"); l.Enabled = i > 0; tabMenu.Items.Add(l);
            tabMenu.Items.Add(new ToolStripSeparator());
        }
        ToolStripMenuItem cs = Item("변경 없는 탭 모두 닫기", "closeSaved"); cs.Enabled = Docs.Any(x => !(x.Dirty && x.Text != "")); tabMenu.Items.Add(cs);
        tabMenu.Items.Add(Item("모든 탭 닫기", "closeAll"));
        tabMenu.Items.Add(new ToolStripSeparator());
        ToolStripMenuItem ro = Item("닫은 탭 다시 열기", "reopenTab"); ro.Enabled = closedTabs.Count > 0; tabMenu.Items.Add(ro);
        if (d != null && d.Path != null) tabMenu.Items.Add(Item("경로 복사", "copyPath"));
        // 메뉴에서 고른 명령은 ctxDoc 을 쓰고 비운다. 그냥 닫으면 조금 뒤에 비운다
        Doc keep = d;
        tabMenu.Closed += TabMenuClosed;
        tabMenu.Show(tabs, p);
    }

    void TabMenuClosed(object s, ToolStripDropDownClosedEventArgs e)
    {
        tabMenu.Closed -= TabMenuClosed;
        if (e.CloseReason != ToolStripDropDownCloseReason.ItemClicked) ctxDoc = null;
    }

    void FillEditMenu()
    {
        editMenu.Items.Clear();
        ToolStripMenuItem lines = new ToolStripMenuItem("줄 편집");
        lines.DropDownItems.AddRange(new ToolStripItem[] { Item("줄 복제", "dupLine"), Item("줄 삭제", "delLine"), Item("위로 이동", "moveUp"), Item("아래로 이동", "moveDown"), Item("주석 켜기/끄기", "toggleComment") });
        ToolStripMenuItem ws = new ToolStripMenuItem("공백 삭제");
        ws.DropDownItems.AddRange(new ToolStripItem[] { Item("시작 공백 삭제", "trimLeading"), Item("끝 공백 삭제", "trimTrailing"), Item("시작과 끝 공백 삭제", "trimBoth"), Item("탭 → 공백", "tabsToSpaces") });
        ToolStripMenuItem cs = new ToolStripMenuItem("대소문자");
        cs.DropDownItems.AddRange(new ToolStripItem[] { Item("대문자로", "upper"), Item("소문자로", "lower") });
        ToolStripMenuItem so = new ToolStripMenuItem("정렬");
        so.DropDownItems.AddRange(new ToolStripItem[] { Item("줄 정렬 (오름차순)", "sortAsc"), Item("줄 정렬 (내림차순)", "sortDesc"), Item("중복 줄 제거", "dedupe"), Item("빈 줄 제거", "removeBlank") });
        editMenu.Items.AddRange(new ToolStripItem[] { Item("잘라내기", "ctxCut"), Item("복사", "ctxCopy"), Item("붙여넣기", "ctxPaste"), Item("모두 선택", "selectAll"), new ToolStripSeparator(),
            lines, ws, cs, so, new ToolStripSeparator(), Item("북마크 켜기/끄기", "toggleBookmark"), Item("자동 포맷 (문법에 맞게)", "autoFormat") });
        SetKeys(editMenu.Items);
        foreach (ToolStripItem it in editMenu.Items)
        {
            ToolStripMenuItem mi = it as ToolStripMenuItem;
            MenuTag tag = mi == null ? null : mi.Tag as MenuTag;
            if (tag == null) continue;
            if (tag.Cmd == "ctxCut") mi.ShortcutKeyDisplayString = "Ctrl+X";
            else if (tag.Cmd == "ctxCopy") mi.ShortcutKeyDisplayString = "Ctrl+C";
            else if (tag.Cmd == "ctxPaste") mi.ShortcutKeyDisplayString = "Ctrl+V";
        }
    }

    // ---------- 단축키 ----------
    public Func<Keys, bool> KeyCapture;   // 단축키 바꾸기 창이 키를 가로챌 때

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        string id;
        if (keyLookup != null && keyLookup.TryGetValue(keyData, out id))
        {
            bool inEditor = Active != null && Active.Sci != null && Active.Sci.Focused && !Active.GridOn;
            if (Keymap.EditorOnly.Contains(id) && !inEditor) return base.ProcessCmdKey(ref msg, keyData);
            Run(id);
            return true;
        }
        if (keyData == Keys.Escape)
        {
            if (Active != null && Active.Sci != null && Active.Sci.AutoCActive) return base.ProcessCmdKey(ref msg, keyData);
            if (findBar.Visible) { CloseFind(); return true; }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ---------- 상태 표시줄 ----------
    public void UpdateStatus()
    {
        Doc d = Active;
        if (d == null) return;
        stPath.Text = d.FullPath;
        if (d.GridOn && d.Grid != null) { stPos.Text = "표 " + d.Grid.RowCount + "행 × " + d.Grid.ColCount + "열"; stSel.Text = ""; }
        else if (d.Sci != null)
        {
            Scintilla s = d.Sci;
            int pos = s.CurrentPosition, line = s.LineFromPosition(pos);
            stPos.Text = "줄 " + (line + 1) + ", 칸 " + (pos - s.Lines[line].Position + 1);
            int n = 0;
            foreach (Selection sel in s.Selections) n += sel.End - sel.Start;
            int ns = s.Selections.Count;
            stSel.Text = n > 0 ? "선택 " + n + "자" + (ns > 1 ? " (" + ns + "줄)" : "") : (ns > 1 ? "커서 " + ns + "개" : "");
        }
        stEol.Text = d.Eol == "\n" ? "LF" : "CRLF";
        stEnc.Text = d.Enc == "utf-8" ? "UTF-8" : d.Enc == "utf-8-bom" ? "UTF-8 BOM" : d.Enc == "euc-kr" ? "ANSI (EUC-KR)" : d.Enc == "utf-16be" ? "UTF-16 BE" : "UTF-16 LE";
        string ln = Langs.Get(d.Lang).Name.Replace("&", "&&"); // 사용자 언어 이름에 & 가 들어갈 수 있다
        if (stLang.Text != ln) { stLang.Text = ln; FitMenu(); }
        Text = (d.Dirty ? "*" : "") + d.Title + " - 웹패드";
    }

    void FillLangMenu(ToolStripItemCollection items)
    {
        items.Clear();
        foreach (LangDef l in Langs.All)
        {
            string id = l.Id;
            ToolStripMenuItem it = new ToolStripMenuItem(l.Name.Replace("&", "&&"));
            it.Checked = Active != null && Active.Lang == id;
            it.Click += delegate { SetLang(Active, id); };
            items.Add(it);
        }
    }

    public void SetLang(Doc d, string id)
    {
        if (d == null) return;
        d.Lang = id;
        if (d.Sci != null) Highlighter.Attach(d.Sci, id);
        UpdateStatus(); MarkSession();
    }

    void ToggleEol()
    {
        Doc d = Active;
        if (d == null) return;
        d.Eol = d.Eol == "\n" ? "\r\n" : "\n";
        if (d.Grid != null) d.Grid.LineEnding = d.Eol;
        if (d.Sci != null)
        {
            d.Sci.EolMode = d.Eol == "\n" ? Eol.Lf : Eol.CrLf;
            d.Sci.ConvertEols(d.Sci.EolMode);
        }
        else { d.PendingText = FileIO.NormalizeEol(d.PendingText, d.Eol); d.ForceDirty = true; }
        UpdateStatus(); tabs.Invalidate(); MarkSession();
    }

    void SetEncoding(string enc)
    {
        Doc d = Active;
        if (d == null || d.Enc == enc) return;
        d.Enc = enc; d.ForceDirty = true;
        UpdateStatus(); tabs.Invalidate(); MarkSession();
    }

    public void UpdateVerUi()
    {
        int n = Log.Count;
        stVer.Text = "v" + Program.Version + (n > 0 ? " · 오류 " + n : "");
        stVer.ForeColor = n > 0 ? T.Danger : T.Muted;
    }

    // ---------- 테마 ----------
    class MenuColors : ProfessionalColorTable
    {
        Theme t;
        public MenuColors(Theme t) { this.t = t; UseSystemColors = false; }
        public override Color MenuItemSelected { get { return t.Panel2; } }
        public override Color MenuItemBorder { get { return t.Line; } }
        public override Color MenuBorder { get { return t.Line; } }
        public override Color MenuItemSelectedGradientBegin { get { return t.Panel2; } }
        public override Color MenuItemSelectedGradientEnd { get { return t.Panel2; } }
        public override Color MenuItemPressedGradientBegin { get { return t.Panel2; } }
        public override Color MenuItemPressedGradientEnd { get { return t.Panel2; } }
        public override Color ToolStripDropDownBackground { get { return t.Bg; } }
        public override Color ImageMarginGradientBegin { get { return t.Bg; } }
        public override Color ImageMarginGradientMiddle { get { return t.Bg; } }
        public override Color ImageMarginGradientEnd { get { return t.Bg; } }
        public override Color SeparatorDark { get { return t.Line; } }
        public override Color SeparatorLight { get { return t.Line; } }
        public override Color MenuStripGradientBegin { get { return t.Panel; } }
        public override Color MenuStripGradientEnd { get { return t.Panel; } }
        public override Color StatusStripGradientBegin { get { return t.Panel; } }
        public override Color StatusStripGradientEnd { get { return t.Panel; } }
        public override Color CheckBackground { get { return t.AccentSoft; } }
        public override Color CheckSelectedBackground { get { return t.AccentSoft; } }
        public override Color CheckPressedBackground { get { return t.AccentSoft; } }
        public override Color ButtonSelectedHighlight { get { return t.Panel2; } }
        public override Color ButtonSelectedGradientBegin { get { return t.Panel2; } }
        public override Color ButtonSelectedGradientEnd { get { return t.Panel2; } }
        public override Color ButtonPressedGradientBegin { get { return t.Panel2; } }
        public override Color ButtonPressedGradientEnd { get { return t.Panel2; } }
        public override Color ButtonSelectedBorder { get { return t.Line; } }
    }

    class MenuRenderer : ToolStripProfessionalRenderer
    {
        Theme t;
        public MenuRenderer(Theme t) : base(new MenuColors(t)) { this.t = t; RoundedEdges = false; }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? t.Ink : t.Muted;
            base.OnRenderItemText(e);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = t.Muted; base.OnRenderArrow(e); }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip is StatusStrip || e.ToolStrip is MenuStrip) return;
            base.OnRenderToolStripBorder(e);
        }
    }

    public void ApplyTheme()
    {
        BackColor = T.Panel; ForeColor = T.Ink;
        DarkTitle(this, T.Dark);
        MenuRenderer r = new MenuRenderer(T);
        if (Ui.Sim != 1f) { Font big = new Font(SystemFonts.MenuFont.FontFamily, SystemFonts.MenuFont.SizeInPoints * Ui.Sim); menu.Font = status.Font = tabMenu.Font = editMenu.Font = big; }
        menu.Renderer = r; status.Renderer = r; tabMenu.Renderer = r; editMenu.Renderer = r;
        menu.BackColor = T.Panel; menu.ForeColor = T.Ink;
        status.BackColor = T.Panel; status.ForeColor = T.Muted;
        foreach (ToolStripItem it in status.Items) it.ForeColor = T.Muted;
        stUpd.ForeColor = T.Accent;
        tabs.Theme = T; tabs.Font = uiFont; tabs.Height = (int)(uiFont.Height * 1.9); tabs.Invalidate();
        rightPanel.BackColor = T.Bg; editorHost.BackColor = T.Bg;
        sideSplit.BackColor = T.Line;
        ThemeSidebar(); ThemeFind();
        foreach (Doc d in Docs)
        {
            if (d.Sci != null) { ConfigureEditor(d); DarkScroll(d.Sci, T.Dark); }
            if (d.Grid != null) ThemeGrid(d.Grid);
        }
        if (diffView != null) ThemeDiff();
        UpdateVerUi();
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr hWnd, string app, string id);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    // 어두운 테마에서는 스크롤 막대와 제목 줄도 어둡게 (윈도우 10 1809 이상. 안 되면 그냥 둔다)
    public static void DarkScroll(Control c, bool dark)
    {
        try
        {
            if (c.IsHandleCreated) SetWindowTheme(c.Handle, dark ? "DarkMode_Explorer" : "Explorer", null);
            else c.HandleCreated += delegate { try { SetWindowTheme(c.Handle, dark ? "DarkMode_Explorer" : "Explorer", null); } catch (Exception) { } };
        }
        catch (Exception) { }
    }
    public static void DarkTitle(Form f, bool dark)
    {
        try { int v = dark ? 1 : 0; if (f.IsHandleCreated) { DwmSetWindowAttribute(f.Handle, 20, ref v, 4); } } catch (Exception) { }
    }

    public static void ThemeControls(Control root, Theme t)
    {
        foreach (Control c in root.Controls)
        {
            if (c is TextBoxBase || c is ComboBox || c is ListBox || c is ListView || c is TreeView)
            {
                c.BackColor = t.Bg; c.ForeColor = t.Ink;
                if (c is TextBox) ((TextBox)c).BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
                if (!(c is TextBox) && !(c is ComboBox)) DarkScroll(c, t.Dark);
            }
            else if (c is Button) { Button b = (Button)c; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderColor = t.Line; b.BackColor = t.Panel2; b.ForeColor = t.Ink; }
            else { c.BackColor = t.Panel; c.ForeColor = t.Ink; }
            if (c.HasChildren) ThemeControls(c, t);
        }
    }

    // ---------- 창 위치 ----------
    string BoundsFile { get { return Path.Combine(Program.Data, "window.txt"); } }

    void LoadBounds()
    {
        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        MinimumSize = new Size(Math.Min(Ui.X(530), wa.Width), Math.Min(Ui.X(300), wa.Height));   // 메뉴와 언어 이름이 들어가는 너비
        Size = new Size(Math.Min(Ui.X(1200), wa.Width), Math.Min(Ui.X(800), wa.Height));
        Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + (wa.Height - Height) / 2);
        try
        {
            string[] p = File.ReadAllText(BoundsFile).Split(',');
            Rectangle r = new Rectangle(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3]));
            Screen best = null; long bestArea = 0;
            foreach (Screen s in Screen.AllScreens)
            {
                Rectangle x = Rectangle.Intersect(s.WorkingArea, r);
                long area = x.IsEmpty ? 0 : (long)x.Width * x.Height;
                if (area > bestArea) { bestArea = area; best = s; }
            }
            if (best != null) Bounds = FitTo(r, best.WorkingArea);
            if (p.Length > 4 && p[4] == "max") WindowState = FormWindowState.Maximized;
        }
        catch (Exception) { }
    }

    static Rectangle FitTo(Rectangle r, Rectangle wa)
    {
        if (r.Width > wa.Width) r.Width = wa.Width;
        if (r.Height > wa.Height) r.Height = wa.Height;
        if (r.Right > wa.Right) r.X = wa.Right - r.Width;
        if (r.Bottom > wa.Bottom) r.Y = wa.Bottom - r.Height;
        if (r.X < wa.X) r.X = wa.X;
        if (r.Y < wa.Y) r.Y = wa.Y;
        return r;
    }

    void SaveBounds()
    {
        try
        {
            Rectangle r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            File.WriteAllText(BoundsFile, r.X + "," + r.Y + "," + r.Width + "," + r.Height + (WindowState == FormWindowState.Maximized ? ",max" : ""));
        }
        catch (Exception) { }
    }

    // 처리되지 않은 오류로 곧 꺼질 때: 열려 있는 글을 임시 저장에 남긴다
    public void EmergencySave()
    {
        Action a = delegate { try { SaveSession(true); } catch (Exception) { } };
        if (InvokeRequired) { try { Invoke(a); } catch (Exception) { } } else a();
    }

    void OnClosingForm(object sender, FormClosingEventArgs e)
    {
        try
        {
            SaveBounds();
            foreach (Doc d in Docs) if (d.GridOn && d.Grid != null) d.Grid.CommitEdit();       // 표에서 치고 있던 칸까지
            bool ok = SaveSession(true);
            S.Save();
            // 닫아도 글이 남는 것은 임시 저장 덕분이다. 그걸 못 썼으면 조용히 닫지 않는다
            if (!ok && e.CloseReason == CloseReason.UserClosing && Docs.Any(d => d.Dirty || (d.Path == null && d.Text != "")))
            {
                if (Ask("임시 저장을 하지 못했어요 (디스크가 가득 찼거나 쓸 수 없는 폴더예요).\n지금 닫으면 저장하지 않은 글이 사라져요.\n\n그래도 닫을까요?", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, DialogResult.Yes) != DialogResult.Yes)
                    e.Cancel = true;
            }
        }
        catch (Exception ex) { Log.Error("닫기", ex); }
    }

    // ---------- 업데이트 ----------
    public bool UpdAvail()
    {
        return System.Text.RegularExpressions.Regex.IsMatch(S.updLatest ?? "", @"^\d+\.\d+\.\d+$") && Program.VerCmp(S.updLatest, Program.Version) > 0;
    }

    void UpdateUpdUi()
    {
        bool on = UpdAvail();
        stUpd.Visible = on;
        if (on) stUpd.Text = "새 버전 " + S.updLatest + " · 업데이트";
    }

    void CheckUpdate(bool manual)
    {
        ThreadPool.QueueUserWorkItem(delegate
        {
            string v = null, err = null;
            try { v = Program.LatestVersion(); } catch (Exception ex) { err = ex.Message; }
            try
            {
                BeginInvoke(new Action(delegate
                {
                    if (v == null) { if (manual) Toast("새 버전을 확인하지 못했어요. " + err, true); return; }
                    S.updAt = DateTime.UtcNow.Ticks / TimeSpan.TicksPerMillisecond; S.updLatest = v; S.Save(); UpdateUpdUi();
                    if (manual) { if (UpdAvail()) OpenUpdate(); else Toast("최신 버전이에요 (v" + Program.Version + ")"); }
                }));
            }
            catch (Exception) { }
        });
    }

    void OpenUpdate() { Dialogs.Update(this); }

    public void RestartAfterUpdate() { Close(); }
}
