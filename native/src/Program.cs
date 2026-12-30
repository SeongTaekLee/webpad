// 웹패드 (네이티브): Scintilla 편집 엔진을 쓰는 윈도우 전용 편집기. 설치 없는 포터블, 파일 하나.
// - Scintilla 라이브러리는 exe 안에 넣어 두고, 처음 실행할 때 exe 옆 WebPad_data\lib 에 푼다
//   (exe 옆에 쓸 수 없으면 %LOCALAPPDATA%\WebPad)
// - 파일을 exe로 열면 탭으로 열리고, 이미 켜져 있으면 그 창으로 넘긴다
// 빌드: native\build.cmd (윈도우 기본 .NET Framework 4 csc, C# 5)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("WebPad")]
[assembly: AssemblyProduct("WebPad")]
[assembly: AssemblyDescription("웹패드 - 가벼운 코드 편집기")]
[assembly: AssemblyVersion("2.0.3.0")]
[assembly: AssemblyFileVersion("2.0.3.0")]

static class Program
{
    public const string Version = "2.0.3";
    public const string Repo = "https://github.com/SeongTaekLee/webpad";
    public static string Data, Key, ExePath;
    public static bool Restart;      // 업데이트로 exe 를 바꾼 뒤: 창을 닫으면 새 exe 를 켠다
    public static bool SelfTest;     // --selftest: 자동 검증 모드 (창을 띄우고 시나리오를 돌린 뒤 결과 파일을 쓰고 끝낸다)
    public static string SelfTestOut;
    public static MainForm Form;
    public static EventWaitHandle Wake;      // 두 번째로 실행된 웹패드가 "파일을 넘겼다"고 알리는 신호
    static FileStream dataLock;

    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr LoadLibrary(string path);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern int AddFontResourceEx(string file, uint flags, IntPtr reserved);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern bool RemoveFontResourceEx(string file, uint flags, IntPtr reserved);

    // 내장 글꼴 (D2Coding, SIL OFL 1.1). PC 에 설치돼 있지 않으면 켜져 있는 동안만 올려서 쓴다.
    public static string BundledFont = "D2Coding";
    public static bool FontLoaded;       // 내장 글꼴을 이 프로세스가 올렸다 (설치된 것을 쓰는 경우는 false)
    public static bool FontPending;      // 올렸지만 DirectWrite 가 아직 알아채지 못했을 수 있다 (편집기에서 확인될 때까지)
    public static System.Drawing.FontFamily FontFamily;   // GDI+ 로 그릴 때 쓰는 내장 글꼴
    static System.Drawing.Text.PrivateFontCollection fontPfc;
    static string fontFile;

    [STAThread]
    static int Main(string[] args)
    {
        AppDomain.CurrentDomain.AssemblyResolve += ResolveEmbedded;
        try
        {
            ExePath = Assembly.GetExecutingAssembly().Location;
            List<string> files = new List<string>();
            bool updated = false;
            string dataOverride = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--updated") updated = true;
                else if (args[i] == "--selftest") { SelfTest = true; if (i + 1 < args.Length) SelfTestOut = args[++i]; }
                else if (args[i] == "--data" && i + 1 < args.Length) dataOverride = args[++i];
                else { try { files.Add(Path.GetFullPath(args[i])); } catch (Exception) { } }
            }
            // 업데이트 직후 새 exe 로 다시 켜진 경우: 앞의 웹패드가 완전히 끝나기를 잠깐 기다린다
            if (updated) Thread.Sleep(900);
            try { if (File.Exists(ExePath + ".old")) File.Delete(ExePath + ".old"); } catch (Exception) { }

            Data = dataOverride != null ? Directory.CreateDirectory(dataOverride).FullName : DataDir();
            Key = "WebPadN_" + ((uint)Data.ToLowerInvariant().GetHashCode()).ToString("x8");

            bool first;
            Mutex mutex = new Mutex(true, Key, out first);
            if (!first) { Forward(files); return 0; }
            // 신호는 여기서 바로 만든다: 창이 뜨기 전에(파일 여러 개를 한꺼번에 열 때) 온 것도 놓치지 않게
            Wake = new EventWaitHandle(false, EventResetMode.AutoReset, Key + "_evt");
            if (!LockData(updated)) return 0;

            Extract();
            try { LoadFont(); } catch (Exception ex) { Log.Error("내장 글꼴", ex); }
            try { SetProcessDPIAware(); } catch (Exception) { }
            try { Ui.Init(); } catch (Exception ex) { Log.Error("화면 배율", ex); }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Log.Error("처리되지 않은 오류", e.Exception); };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                Log.Error("치명적 오류", e.ExceptionObject as Exception);
                // 곧 꺼진다: 그 전에 열려 있던 글을 임시 저장에 남긴다
                try { if (Form != null && !Form.IsDisposed) Form.EmergencySave(); } catch (Exception) { }
            };
            Run(files);
            UnloadFont();
            GC.KeepAlive(mutex);
            if (Restart)
            {
                try { mutex.ReleaseMutex(); } catch (Exception) { }
                mutex.Dispose();
                if (dataLock != null) { dataLock.Dispose(); dataLock = null; }
                try { Process.Start(ExePath, "--updated"); }
                catch (Exception ex)
                {
                    // 새 exe 를 켤 수 없다(백신이 막았을 수 있다): 예전 exe 를 되돌려 놓는다
                    string old = ExePath + ".old";
                    bool back = false;
                    try { if (File.Exists(old)) { if (File.Exists(ExePath)) File.Delete(ExePath); File.Move(old, ExePath); back = true; } } catch (Exception) { }
                    MessageBox.Show("새 버전을 켜지 못했어요.\n" + ex.Message + "\n\n" + (back ? "예전 버전으로 되돌려 놓았어요. 웹패드를 다시 켜 주세요." : "예전 버전은 같은 폴더의 WebPad.exe.old 예요. 이름에서 .old 를 지우면 다시 쓸 수 있어요."), "웹패드", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }
        catch (Exception ex)
        {
            try { Log.Error("시작", ex); } catch (Exception) { }
            if (!SelfTest) MessageBox.Show("웹패드를 시작하지 못했어요.\n\n" + ex.Message, "웹패드", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
        return SelfTest ? Environment.ExitCode : 0;
    }

    // Scintilla 형식을 쓰는 코드는 따로 두어, 내장 DLL을 찾는 처리기가 먼저 등록되게 한다
    [MethodImpl(MethodImplOptions.NoInlining)]
    static void Run(List<string> files) { Form = new MainForm(files); Application.Run(Form); }

    // 버전마다 다른 폴더: 업데이트 직후 예전 프로세스가 아직 DLL 을 쥐고 있어도 새 버전은 자기 것을 쓴다
    static string LibDir { get { return Path.Combine(Data, "lib", Version); } }

    static Assembly ResolveEmbedded(object sender, ResolveEventArgs e)
    {
        string name = new AssemblyName(e.Name).Name;
        if (name != "Scintilla.NET") return null;
        return Assembly.LoadFrom(Path.Combine(LibDir, "Scintilla.NET.dll"));
    }

    static string DataDir()
    {
        string beside = Path.Combine(Path.GetDirectoryName(ExePath), "WebPad_data");
        try
        {
            Directory.CreateDirectory(beside);
            string probe = Path.Combine(beside, ".write-test");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return beside;
        }
        catch (Exception)
        {
            string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WebPad");
            Directory.CreateDirectory(local);
            return local;
        }
    }

    // 내장 글꼴을 올린다. 같은 이름의 글꼴이 PC 에 설치돼 있으면 그것을 쓰고 올리지 않는다.
    // Scintilla 의 DirectWrite 그리기는 이 프로세스만 보는 글꼴(FR_PRIVATE)을 찾지 못해서, 로그인한 동안 다른 프로그램에도 보이는 방식으로 올린다.
    // 끌 때 내린다 (강제 종료되면 로그아웃할 때까지 남는다. 파일은 WebPad_data 안의 것 그대로).
    static void LoadFont()
    {
        string file = Path.Combine(LibDir, "fonts", "D2Coding.ttf");
        // 검증용: WEBPAD_FONT_TEST=글꼴파일|글꼴이름 이면 그 글꼴을 내장 글꼴 자리에 쓴다 (설치 안 된 글꼴로 시험)
        string test = Environment.GetEnvironmentVariable("WEBPAD_FONT_TEST");
        if (!string.IsNullOrEmpty(test) && test.IndexOf('|') > 0) { file = test.Substring(0, test.IndexOf('|')); BundledFont = test.Substring(test.IndexOf('|') + 1); }
        if (!File.Exists(file)) { BundledFont = null; return; }
        using (System.Drawing.Text.InstalledFontCollection fc = new System.Drawing.Text.InstalledFontCollection())
            foreach (System.Drawing.FontFamily f in fc.Families) if (string.Equals(f.Name, BundledFont, StringComparison.OrdinalIgnoreCase)) return;
        if (AddFontResourceEx(file, 0, IntPtr.Zero) == 0) { BundledFont = null; return; }
        fontFile = file; FontLoaded = true; FontPending = true;
        try { fontPfc = new System.Drawing.Text.PrivateFontCollection(); fontPfc.AddFontFile(file); if (fontPfc.Families.Length > 0) FontFamily = fontPfc.Families[0]; } catch (Exception) { FontFamily = null; }
    }

    static void UnloadFont()
    {
        try { if (fontFile != null) RemoveFontResourceEx(fontFile, 0, IntPtr.Zero); } catch (Exception) { }
        fontFile = null;
    }

    // 이 프로세스가 실제로 도는 방식에 맞는 DLL 을 고른다 (ARM 윈도우에서 x86 으로 도는 경우는 x86)
    static string Arch()
    {
        if (!Environment.Is64BitProcess) return "x86";
        string a = (Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE") ?? "").ToUpperInvariant();
        return a == "ARM64" ? "arm64" : "x64";
    }

    // 같은 데이터 폴더를 다른 곳(다른 윈도우 사용자, 다른 PC 의 공유 폴더)에서 이미 쓰고 있으면 탭이 서로 덮어써진다.
    // 폴더 안의 잠금 파일을 켜져 있는 동안 쥐고 있어서 그런 경우를 알아챈다.
    static bool LockData(bool afterUpdate)
    {
        string file = Path.Combine(Data, "lock");
        for (int i = 0; i < (afterUpdate ? 40 : 12); i++)
        {
            try { dataLock = new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); return true; }
            catch (IOException) { Thread.Sleep(250); }
            catch (Exception) { return true; }      // 잠금 파일을 만들 수 없는 곳이면 그냥 진행
        }
        if (SelfTest) return true;
        return MessageBox.Show("이 폴더의 웹패드를 다른 곳에서 이미 쓰고 있는 것 같아요 (다른 사용자나 다른 PC).\n같이 쓰면 저장하지 않은 탭이 서로 덮어써질 수 있어요.\n\n그래도 열까요?", "웹패드",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }

    // 내용이 다른 파일은 다시 쓴다 (누가 바꿔 놓았거나 깨진 DLL 을 그대로 올리지 않는다)
    static void Extract()
    {
        Assembly asm = Assembly.GetExecutingAssembly();
        string arch = Arch(), nat = "native/" + arch + "/";
        string natDir = Path.Combine(LibDir, "runtimes", "win-" + arch, "native");
        foreach (string name in asm.GetManifestResourceNames())
        {
            string target;
            if (name == "lib/Scintilla.NET.dll") target = Path.Combine(LibDir, "Scintilla.NET.dll");
            else if (name.StartsWith(nat)) target = Path.Combine(natDir, name.Substring(nat.Length));
            else if (name.StartsWith("font/")) target = Path.Combine(LibDir, "fonts", name.Substring(5));
            else continue;
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            byte[] data;
            using (Stream s = asm.GetManifestResourceStream(name)) data = ReadAll(s);
            Exception last = null;
            for (int i = 0; i < 8; i++)
            {
                try
                {
                    if (File.Exists(target) && new FileInfo(target).Length == data.Length && SameBytes(File.ReadAllBytes(target), data)) { last = null; break; }
                    File.WriteAllBytes(target, data);
                    last = null; break;
                }
                catch (IOException ex) { last = ex; Thread.Sleep(150); }
                catch (UnauthorizedAccessException ex) { last = ex; Thread.Sleep(150); }
            }
            if (last != null) throw new Exception("편집기 구성 파일을 준비하지 못했어요 (" + Path.GetFileName(target) + "). 다른 프로그램이 파일을 잡고 있거나 폴더에 쓸 수 없어요.");
        }
        // 미리 올려 두면 래퍼가 어디서 찾든 같은 모듈을 쓴다
        foreach (string dll in new[] { "Scintilla.dll", "Lexilla.dll" })
            if (LoadLibrary(Path.Combine(natDir, dll)) == IntPtr.Zero)
                throw new Exception("편집기 구성 파일을 불러오지 못했어요 (" + dll + ", " + arch + ", 오류 " + Marshal.GetLastWin32Error() + ").");
        // 예전 버전이 풀어 둔 것은 지운다 (아직 쓰는 중이면 다음에)
        try
        {
            string root = Path.Combine(Data, "lib");
            foreach (string d in Directory.GetDirectories(root)) if (!string.Equals(Path.GetFileName(d), Version, StringComparison.OrdinalIgnoreCase)) { try { Directory.Delete(d, true); } catch (Exception) { } }
            foreach (string f in Directory.GetFiles(root)) { try { File.Delete(f); } catch (Exception) { } }
        }
        catch (Exception) { }
    }

    public static byte[] ReadAll(Stream s)
    {
        byte[] data = new byte[s.Length];
        int read = 0;
        while (read < data.Length) read += s.Read(data, read, data.Length - read);
        return data;
    }

    static bool SameBytes(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    public static string Inbox { get { return Path.Combine(Data, "inbox"); } }

    // 이미 켜진 웹패드에 파일을 넘기고 그 창을 앞으로 가져오게 한다
    static void Forward(List<string> files)
    {
        string note = null;
        if (files.Count > 0)
        {
            Directory.CreateDirectory(Inbox);
            note = Path.Combine(Inbox, Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(note + ".tmp", string.Join("\n", files.ToArray()));
            File.Move(note + ".tmp", note);      // 다 쓴 뒤에 이름을 붙인다 (받는 쪽이 반쯤 쓴 것을 읽지 않게)
        }
        // 먼저 켜진 쪽이 아직 신호를 만드는 중일 수 있다: 잠깐 기다렸다 다시
        for (int i = 0; i < 20; i++)
        {
            try { using (EventWaitHandle h = EventWaitHandle.OpenExisting(Key + "_evt")) h.Set(); break; }
            catch (Exception) { Thread.Sleep(150); }
        }
        // 먼저 켜진 웹패드가 멈춰 있으면 파일이 열리지 않는다: 조용히 끝내지 말고 알린다
        if (note != null && !SelfTest)
        {
            for (int i = 0; i < 40 && File.Exists(note); i++) Thread.Sleep(150);
            if (File.Exists(note))
                MessageBox.Show("이미 켜져 있는 웹패드가 응답하지 않아서 파일을 열지 못했어요.\n그 창을 확인하거나, 작업 관리자에서 WebPad 를 끝낸 뒤 다시 열어 주세요.", "웹패드", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ---- 업데이트 ----
    static HttpWebRequest Http(string url)
    {
        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
        HttpWebRequest r = (HttpWebRequest)WebRequest.Create(url);
        r.UserAgent = "WebPad-Updater";
        r.Timeout = 15000;
        r.ReadWriteTimeout = 30000;
        try { if (r.Proxy != null) r.Proxy.Credentials = CredentialCache.DefaultCredentials; } catch (Exception) { }
        return r;
    }

    // 최신 릴리스 주소(/releases/latest)가 넘겨 주는 곳(/releases/tag/v1.2.3)에서 버전 번호만 읽는다
    public static string LatestVersion()
    {
        using (HttpWebResponse res = (HttpWebResponse)Http(Repo + "/releases/latest").GetResponse())
        {
            Match m = Regex.Match(res.ResponseUri.AbsolutePath, @"/releases/tag/v(\d+\.\d+\.\d+)$");
            if (!m.Success) throw new Exception("최신 버전을 찾지 못했어요");
            return m.Groups[1].Value;
        }
    }

    public static int VerCmp(string a, string b)
    {
        string[] x = (a ?? "").Split('.'), y = (b ?? "").Split('.');
        for (int i = 0; i < 3; i++)
        {
            int p = 0, q = 0;
            if (i < x.Length) int.TryParse(x[i], out p);
            if (i < y.Length) int.TryParse(y[i], out q);
            if (p != q) return p - q;
        }
        return 0;
    }

    // 새 버전 zip 을 받아 exe 를 꺼내고, 지금 exe 를 .old 로 밀어 둔 뒤 그 자리에 놓는다 (실행 중인 exe 는 지울 수 없지만 이름은 바꿀 수 있다)
    public static void ApplyUpdate(string version)
    {
        if (version == null || !Regex.IsMatch(version, @"^\d+\.\d+\.\d+$")) throw new Exception("버전이 올바르지 않아요");
        if (VerCmp(version, Version) <= 0) throw new Exception("지금 버전보다 새 버전이 아니에요");      // 예전 버전으로 되돌리는 데 쓰이지 않게
        string dir = Path.Combine(Data, "update");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        string zip = Path.Combine(dir, "WebPad.zip"), fresh = Path.Combine(dir, "WebPad.exe");
        using (HttpWebResponse res = (HttpWebResponse)Http(Repo + "/releases/download/v" + version + "/WebPad.zip").GetResponse())
        using (Stream src = res.GetResponseStream())
        using (FileStream dst = File.Create(zip))
        {
            // 넘겨받은 주소가 https 의 GitHub 가 아니면 받지 않는다
            Uri u = res.ResponseUri;
            string host = u.Host.ToLowerInvariant();
            if (u.Scheme != Uri.UriSchemeHttps || !(host == "github.com" || host.EndsWith(".github.com") || host.EndsWith(".githubusercontent.com")))
                throw new Exception("받는 곳이 GitHub 가 아니에요");
            byte[] buf = new byte[81920];
            long total = 0;
            int n;
            while ((n = src.Read(buf, 0, buf.Length)) > 0)
            {
                total += n;
                if (total > 100L * 1024 * 1024) throw new Exception("받은 파일이 너무 커요");
                dst.Write(buf, 0, n);
            }
        }
        bool found = false;
        using (ZipArchive za = ZipFile.OpenRead(zip))
            foreach (ZipArchiveEntry en in za.Entries)
                if (string.Equals(en.Name, "WebPad.exe", StringComparison.OrdinalIgnoreCase))
                {
                    if (en.Length > 200L * 1024 * 1024) throw new Exception("받은 파일이 너무 커요");
                    using (Stream s = en.Open())
                    using (FileStream o = File.Create(fresh)) s.CopyTo(o);
                    found = true;
                    break;
                }
        if (!found) throw new Exception("받은 파일에 WebPad.exe 가 없어요");
        FileVersionInfo vi = FileVersionInfo.GetVersionInfo(fresh);
        if (vi.ProductName != "WebPad" || vi.FileVersion == null || !vi.FileVersion.StartsWith(version + "."))
            throw new Exception("받은 파일의 버전이 달라요 (" + vi.FileVersion + ")");

        string old = ExePath + ".old";
        try
        {
            if (File.Exists(old)) File.Delete(old);
            File.Move(ExePath, old);
        }
        catch (Exception ex) { throw new Exception("실행 파일을 바꿀 수 없어요 (" + ex.Message + ")"); }
        try { File.Move(fresh, ExePath); }
        catch (Exception ex)
        {
            bool back = false;
            try { File.Move(old, ExePath); back = true; } catch (Exception) { }
            throw new Exception("새 실행 파일을 놓지 못했어요 (" + ex.Message + ")" + (back ? "" : "\n지금 실행 파일은 같은 폴더에 WebPad.exe.old 라는 이름으로 남아 있어요. 이름에서 .old 를 지우면 다시 쓸 수 있어요."));
        }
        try { Directory.Delete(dir, true); } catch (Exception) { }
        Restart = true;
    }
}

// 오류 기록: WebPad_data\errors.log 에 남긴다. 문서 내용과 파일 이름은 적지 않는다.
// 같은 오류가 이어서 나면 한 줄로 합쳐 횟수만 센다.
static class Log
{
    public class Entry { public string T, Where, Msg, Stack; public int N = 1; }
    public static List<Entry> Items = new List<Entry>();
    public static event Action Changed;
    static string FilePath { get { return Path.Combine(Program.Data, "errors.log"); } }
    static bool loaded;

    static void Load()
    {
        if (loaded) return;
        loaded = true;
        try
        {
            if (!File.Exists(FilePath)) return;
            foreach (string block in File.ReadAllText(FilePath, Encoding.UTF8).Split(new[] { "\n---\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] p = block.Split(new[] { '\n' }, 5);
                if (p.Length < 4) continue;
                Entry e = new Entry();
                e.T = p[0]; int.TryParse(p[1], out e.N); e.Where = p[2]; e.Msg = p[3]; e.Stack = p.Length > 4 ? p[4] : "";
                Items.Add(e);
            }
        }
        catch (Exception) { }
    }

    public static void Error(string where, Exception ex)
    {
        Error(where, ex == null ? "(알 수 없음)" : ex.GetType().Name + ": " + ScrubMsg(ex.Message), ex == null ? "" : Scrub(ex.StackTrace ?? ""));
    }

    // 오류 글에서 파일 이름·경로를 뺀다. 시스템 오류 글에는 따옴표 안에 경로가 통째로 들어 있는 일이 많다.
    public static string ScrubMsg(string msg)
    {
        if (string.IsNullOrEmpty(msg)) return "";
        msg = Regex.Replace(msg, "'[^'\r\n]*'|\"[^\"\r\n]*\"|‘[^’\r\n]*’|“[^”\r\n]*”", "'…'");                 // 따옴표 안은 통째로
        msg = Regex.Replace(msg, @"(?<![A-Za-z])[A-Za-z]:[\\/][^\s'""<>|]*|\\\\[^\s'""<>|]+", "(경로)");              // C:\... 와 \\서버\...
        return msg;
    }

    // 스택에서 소스 경로는 빼고 함수 이름만 남긴다
    static string Scrub(string stack)
    {
        string[] lines = stack.Replace("\r", "").Split('\n');
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < lines.Length && i < 10; i++) sb.Append(Regex.Replace(lines[i], @"\s+(in|위치)\s+.*$", "").Trim()).Append('\n');
        return sb.ToString().TrimEnd();
    }

    public static void Error(string where, string msg, string stack)
    {
        try
        {
            lock (Items)
            {
                Load();
                msg = ScrubMsg(msg ?? "").Replace("\r", "").Replace("\n", " ");
                Entry last = Items.Count > 0 ? Items[Items.Count - 1] : null;
                if (last != null && last.Where == where && last.Msg == msg) last.N++;
                else
                {
                    Entry e = new Entry();
                    e.T = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"); e.Where = where; e.Msg = msg; e.Stack = stack ?? "";
                    Items.Add(e);
                    if (Items.Count > 40) Items.RemoveRange(0, Items.Count - 40);
                }
                Save();
            }
            if (Changed != null) Changed();
        }
        catch (Exception) { }
    }

    static void Save()
    {
        StringBuilder sb = new StringBuilder();
        foreach (Entry e in Items) sb.Append(e.T).Append('\n').Append(e.N).Append('\n').Append(e.Where).Append('\n').Append(e.Msg).Append('\n').Append(e.Stack).Append("\n---\n");
        try { File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8); } catch (Exception) { }
    }

    // 자동 검증용: 일부러 낸 오류를 기록에서 뺀다
    public static void Truncate(int count)
    {
        lock (Items) { Load(); if (Items.Count <= count) return; Items.RemoveRange(count, Items.Count - count); if (Items.Count == 0) { try { File.Delete(FilePath); } catch (Exception) { } } else Save(); }
        if (Changed != null) Changed();
    }

    public static int Count { get { lock (Items) { Load(); return Items.Count; } } }

    public static void Clear()
    {
        lock (Items) { Items.Clear(); loaded = true; try { File.Delete(FilePath); } catch (Exception) { } }
        if (Changed != null) Changed();
    }
}
