// 설정, 테마 색, 단축키 표
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

public class Settings
{
    public string theme = "";          // "" 시스템, light, dark
    public string font = "";           // 글꼴 이름. 비어 있으면 설치된 것 중에서 고른다
    public int fs = 11;                // 글꼴 크기 (pt)
    public int tab = 4;
    public bool spaces = false;
    public bool autoSave = false;
    public bool updAuto = true;
    public long updAt = 0;
    public string updLatest = "";
    public bool showHidden = false;
    public bool showWs = false;
    public bool trimSave = false;
    public bool finalNl = false;
    public bool treeTextOnly = true;
    public string treeExt = "";
    public int side = 250;
    public bool sideOpen = true;
    public string root = "";           // 탐색기에 열어 둔 폴더
    public Dictionary<string, string[]> keys = new Dictionary<string, string[]>(); // 바꾼 단축키만
    public List<string> recent = new List<string>();
    public List<string> udl = new List<string>(); // 불러온 Notepad++ 사용자 언어 XML
    public bool findCase = false, findWord = false;
    public string findMode = "normal"; // normal, ext, regex
    public string fifFilter = "";
    public bool diffWs = false;

    static string FilePath { get { return Path.Combine(Program.Data, "settings.json"); } }

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath)) return FromJson(File.ReadAllText(FilePath, Encoding.UTF8));
        }
        catch (Exception ex) { Log.Error("설정 읽기", ex); }
        return new Settings();
    }

    // 깨졌거나 손으로 고친 설정도 죽지 않고 읽는다 (못 읽으면 기본값)
    public static Settings FromJson(string json)
    {
        Settings s = null;
        try
        {
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            s = js.Deserialize<Settings>(json);
        }
        catch (Exception) { }
        if (s == null) s = new Settings();
        if (s.keys == null) s.keys = new Dictionary<string, string[]>();
        if (s.recent == null) s.recent = new List<string>();
        if (s.udl == null) s.udl = new List<string>();
        if (s.root == null) s.root = "";
        if (s.theme == null) s.theme = "";
        s.fs = Math.Max(6, Math.Min(36, s.fs));
        if (s.tab != 2 && s.tab != 4 && s.tab != 8) s.tab = 4;
        return s;
    }

    public void Save()
    {
        try
        {
            JavaScriptSerializer js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;
            Util.WriteAtomic(FilePath, Encoding.UTF8.GetBytes(js.Serialize(this)));
        }
        catch (Exception ex) { Log.Error("설정 쓰기", ex); }
    }
}

public class Theme
{
    public bool Dark;
    public Color Bg, Panel, Panel2, Line, Ink, Muted, Accent, AccentSoft, CurLine, Sel, Mark, MarkCur, Smart, Dirty, Danger, Ok;

    static Color H(string hex) { return ColorTranslator.FromHtml(hex); }
    // rgba 색을 배경 위에 섞은 불투명 색
    static Color Mix(Color bg, Color fg, double a)
    {
        return Color.FromArgb((int)(bg.R + (fg.R - bg.R) * a), (int)(bg.G + (fg.G - bg.G) * a), (int)(bg.B + (fg.B - bg.B) * a));
    }

    public static Theme Light()
    {
        Theme t = new Theme();
        t.Bg = H("#ffffff"); t.Panel = H("#f6f7f9"); t.Panel2 = H("#eceef2"); t.Line = H("#dcdfe5"); t.Ink = H("#1f2328"); t.Muted = H("#6b7280");
        t.Accent = H("#2563eb"); t.AccentSoft = H("#dbe7ff"); t.CurLine = H("#f3f6fb");
        t.Sel = Mix(t.Bg, Color.FromArgb(37, 99, 235), .22); t.Mark = Mix(t.Bg, Color.FromArgb(255, 196, 0), .38); t.MarkCur = Mix(t.Bg, Color.FromArgb(255, 140, 0), .7);
        t.Smart = Mix(t.Bg, Color.FromArgb(120, 200, 120), .35);
        t.Dirty = H("#e0661b"); t.Danger = H("#d14343"); t.Ok = H("#2f8f4e");
        return t;
    }

    public static Theme DarkTheme()
    {
        Theme t = new Theme();
        t.Dark = true;
        t.Bg = H("#1e1f22"); t.Panel = H("#26282c"); t.Panel2 = H("#2f3237"); t.Line = H("#3a3d43"); t.Ink = H("#d7dae0"); t.Muted = H("#8b919b");
        t.Accent = H("#5b9bff"); t.AccentSoft = H("#25354f"); t.CurLine = H("#25272b");
        t.Sel = Mix(t.Bg, Color.FromArgb(91, 155, 255), .32); t.Mark = Mix(t.Bg, Color.FromArgb(255, 196, 0), .28); t.MarkCur = Mix(t.Bg, Color.FromArgb(255, 150, 0), .6);
        t.Smart = Mix(t.Bg, Color.FromArgb(120, 200, 120), .22);
        t.Dirty = H("#e0661b"); t.Danger = H("#f47171"); t.Ok = H("#2f8f4e");
        return t;
    }

    public static bool SystemDark()
    {
        try
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            {
                object v = k == null ? null : k.GetValue("AppsUseLightTheme");
                return v is int && (int)v == 0;
            }
        }
        catch (Exception) { return false; }
    }

    public static Theme For(string setting)
    {
        bool dark = setting == "dark" || (setting != "light" && SystemDark());
        return dark ? DarkTheme() : Light();
    }
}

// 단축키 표. 기본값은 Notepad++와 같게
public static class Keymap
{
    public class Row { public string Id, Label; public string[] Keys; public bool Header; }
    public static List<Row> Rows = new List<Row>();
    // 편집기에 글자 커서가 있을 때만 듣는 명령 (입력 상자에서는 그 키가 원래 하던 일을 하게 둔다)
    public static HashSet<string> EditorOnly = new HashSet<string>();

    static void Hd(string label) { Row r = new Row(); r.Header = true; r.Label = label; Rows.Add(r); }
    static void K(string id, string label, params string[] keys) { Row r = new Row(); r.Id = id; r.Label = label; r.Keys = keys; Rows.Add(r); }

    static Keymap()
    {
        Hd("파일과 탭");
        K("newDoc", "새 문서", "Ctrl+N"); K("openFile", "파일 열기", "Ctrl+O"); K("openFolder", "폴더 열기");
        K("save", "저장", "Ctrl+S"); K("saveAs", "다른 이름으로 저장", "Ctrl+Alt+S"); K("saveAll", "모두 저장", "Ctrl+Shift+S");
        K("closeTab", "탭 닫기", "Ctrl+W"); K("closeAll", "모든 탭 닫기", "Ctrl+Shift+W"); K("closeOthers", "다른 탭 모두 닫기"); K("closeRight", "오른쪽 탭 모두 닫기"); K("closeLeft", "왼쪽 탭 모두 닫기"); K("closeSaved", "변경 없는 탭 모두 닫기");
        K("reopenTab", "닫은 탭 다시 열기", "Ctrl+Shift+T");
        K("nextTab", "다음 탭", "Ctrl+Tab", "Ctrl+PageDown"); K("prevTab", "이전 탭", "Ctrl+Shift+Tab", "Ctrl+PageUp");
        K("toggleSidebar", "탐색기 보이기/숨기기");
        Hd("줄 편집");
        K("dupLine", "줄 복제", "Ctrl+D"); K("delLine", "줄 삭제", "Ctrl+Shift+D", "Ctrl+Shift+L");
        K("moveUp", "줄 위로 이동", "Alt+Up", "Ctrl+Shift+Up"); K("moveDown", "줄 아래로 이동", "Alt+Down", "Ctrl+Shift+Down");
        K("lineAbove", "위에 줄 추가", "Ctrl+Alt+Enter"); K("lineBelow", "아래에 줄 추가", "Ctrl+Alt+Shift+Enter");
        K("toggleComment", "주석 켜기/끄기", "Ctrl+Q", "Ctrl+/"); K("matchBrace", "짝 괄호로 이동", "Ctrl+B");
        K("upper", "대문자로", "Ctrl+Shift+U"); K("lower", "소문자로", "Ctrl+U");
        K("autocomplete", "자동 완성 (문서 단어·키워드)", "Ctrl+Space", "Ctrl+Enter"); K("colEditor", "열 편집 (숫자·글자 채우기)", "Alt+C"); K("toggleWs", "공백·탭·줄 끝 표시");
        K("trimLeading", "시작 공백 삭제"); K("trimTrailing", "끝 공백 삭제"); K("trimBoth", "시작과 끝 공백 삭제");
        K("sortAsc", "줄 정렬 (오름차순)"); K("sortDesc", "줄 정렬 (내림차순)"); K("dedupe", "중복 줄 제거"); K("removeBlank", "빈 줄 제거"); K("tabsToSpaces", "탭 → 공백");
        Hd("찾기");
        K("find", "찾기", "Ctrl+F"); K("replace", "바꾸기", "Ctrl+H"); K("findNext", "다음 찾기", "F3"); K("findPrev", "이전 찾기", "Shift+F3"); K("gotoLine", "줄로 이동", "Ctrl+G");
        K("findAll", "현재 문서에서 모두 찾기 (결과 목록)"); K("findInFiles", "폴더에서 찾기", "Ctrl+Shift+F"); K("nextResult", "다음 찾기 결과", "F4"); K("prevResult", "이전 찾기 결과", "Shift+F4");
        Hd("북마크·구조");
        K("toggleBookmark", "북마크 켜기/끄기", "Ctrl+F2"); K("nextBookmark", "다음 북마크", "F2"); K("prevBookmark", "이전 북마크", "Shift+F2"); K("clearBookmarks", "북마크 모두 지우기", "Ctrl+Shift+F2");
        K("outline", "구조 목록 (함수·메서드·클래스)", "Ctrl+Shift+O");
        Hd("접기");
        K("foldToggle", "현재 블록 접기/펴기", "Ctrl+Alt+F"); K("foldAll", "모두 접기", "Alt+0"); K("unfoldAll", "모두 펴기", "Alt+Shift+0");
        Hd("비교");
        K("compare", "두 탭 비교", "Ctrl+Alt+C"); K("closeCompare", "비교 닫기", "Ctrl+Alt+X"); K("nextDiff", "다음 차이", "F7"); K("prevDiff", "이전 차이", "Shift+F7");
        Hd("도구");
        K("autoFormat", "자동 포맷 (문법에 맞게)", "Ctrl+Alt+Shift+F"); K("fmtAbap", "ABAP Pretty Printer"); K("fmtSql", "SQL 정리"); K("fmtXml", "XML 정리", "Ctrl+Alt+Shift+B");
        K("jsonFormat", "JSON 정리", "Ctrl+Alt+Shift+M"); K("jsonMinify", "JSON 압축"); K("jsonSort", "JSON 키 정렬"); K("jsonValidate", "JSON 검사");
        K("toggleGrid", "CSV 표 편집");
        K("fontUp", "글꼴 크게", "Ctrl+Num+", "Ctrl+="); K("fontDown", "글꼴 작게", "Ctrl+Num-", "Ctrl+-"); K("fontReset", "글꼴 기본 크기", "Ctrl+Num/", "Ctrl+0");
        K("help", "단축키 보기·바꾸기", "F1");
        foreach (string id in new[] { "dupLine", "delLine", "moveUp", "moveDown", "lineAbove", "lineBelow", "toggleComment", "matchBrace", "upper", "lower", "autocomplete", "colEditor",
            "toggleBookmark", "nextBookmark", "prevBookmark", "foldToggle", "foldAll", "unfoldAll" }) EditorOnly.Add(id);
    }

    public static string[] KeysOf(Settings s, string id)
    {
        string[] v;
        if (s.keys != null && s.keys.TryGetValue(id, out v)) return v ?? new string[0];
        foreach (Row r in Rows) if (!r.Header && r.Id == id) return r.Keys;
        return new string[0];
    }

    public static string First(Settings s, string id) { string[] k = KeysOf(s, id); return k.Length > 0 ? k[0] : ""; }

    public static Dictionary<Keys, string> BuildLookup(Settings s)
    {
        Dictionary<Keys, string> map = new Dictionary<Keys, string>();
        foreach (Row r in Rows)
        {
            if (r.Header) continue;
            foreach (string k in KeysOf(s, r.Id))
            {
                Keys kd = Parse(k);
                if (kd != Keys.None && !map.ContainsKey(kd)) map[kd] = r.Id;
            }
        }
        return map;
    }

    public static Keys Parse(string s)
    {
        if (string.IsNullOrEmpty(s)) return Keys.None;
        Keys mod = Keys.None;
        string rest = s;
        while (true)
        {
            if (rest.StartsWith("Ctrl+")) { mod |= Keys.Control; rest = rest.Substring(5); }
            else if (rest.StartsWith("Alt+")) { mod |= Keys.Alt; rest = rest.Substring(4); }
            else if (rest.StartsWith("Shift+")) { mod |= Keys.Shift; rest = rest.Substring(6); }
            else break;
        }
        Keys k;
        switch (rest)
        {
            case "Up": k = Keys.Up; break; case "Down": k = Keys.Down; break; case "Left": k = Keys.Left; break; case "Right": k = Keys.Right; break;
            case "Enter": k = Keys.Enter; break; case "Space": k = Keys.Space; break; case "Tab": k = Keys.Tab; break; case "Esc": k = Keys.Escape; break;
            case "PageDown": k = Keys.PageDown; break; case "PageUp": k = Keys.PageUp; break; case "Home": k = Keys.Home; break; case "End": k = Keys.End; break;
            case "Insert": k = Keys.Insert; break; case "Delete": k = Keys.Delete; break; case "Backspace": k = Keys.Back; break;
            case "Num+": k = Keys.Add; break; case "Num-": k = Keys.Subtract; break; case "Num/": k = Keys.Divide; break; case "Num*": k = Keys.Multiply; break;
            case "=": k = Keys.Oemplus; break; case "-": k = Keys.OemMinus; break; case "/": k = Keys.OemQuestion; break; case ",": k = Keys.Oemcomma; break; case ".": k = Keys.OemPeriod; break;
            case ";": k = Keys.OemSemicolon; break; case "'": k = Keys.OemQuotes; break; case "[": k = Keys.OemOpenBrackets; break; case "]": k = Keys.OemCloseBrackets; break;
            case "\\": k = Keys.OemPipe; break; case "`": k = Keys.Oemtilde; break;
            default:
                if (rest.Length == 1 && rest[0] >= 'A' && rest[0] <= 'Z') k = (Keys)rest[0];
                else if (rest.Length == 1 && rest[0] >= '0' && rest[0] <= '9') k = (Keys)rest[0];
                else if (rest.Length >= 2 && rest[0] == 'F') { int n; if (int.TryParse(rest.Substring(1), out n) && n >= 1 && n <= 24) k = Keys.F1 + (n - 1); else return Keys.None; }
                else return Keys.None;
                break;
        }
        return mod | k;
    }

    // 누른 키를 "Ctrl+Shift+S" 꼴로. 단독 수정 키나 글자만 누른 것은 빈 문자열
    public static string Format(Keys keyData)
    {
        Keys code = keyData & Keys.KeyCode;
        if (code == Keys.ControlKey || code == Keys.ShiftKey || code == Keys.Menu || code == Keys.None) return "";
        StringBuilder sb = new StringBuilder();
        if ((keyData & Keys.Control) != 0) sb.Append("Ctrl+");
        if ((keyData & Keys.Alt) != 0) sb.Append("Alt+");
        if ((keyData & Keys.Shift) != 0) sb.Append("Shift+");
        string name;
        if (code >= Keys.A && code <= Keys.Z) name = ((char)code).ToString();
        else if (code >= Keys.D0 && code <= Keys.D9) name = ((char)code).ToString();
        else if (code >= Keys.F1 && code <= Keys.F24) name = "F" + (code - Keys.F1 + 1);
        else switch (code)
        {
            case Keys.Up: name = "Up"; break; case Keys.Down: name = "Down"; break; case Keys.Left: name = "Left"; break; case Keys.Right: name = "Right"; break;
            case Keys.Enter: name = "Enter"; break; case Keys.Space: name = "Space"; break; case Keys.Tab: name = "Tab"; break;
            case Keys.PageDown: name = "PageDown"; break; case Keys.PageUp: name = "PageUp"; break; case Keys.Home: name = "Home"; break; case Keys.End: name = "End"; break;
            case Keys.Insert: name = "Insert"; break; case Keys.Delete: name = "Delete"; break; case Keys.Back: name = "Backspace"; break;
            case Keys.Add: name = "Num+"; break; case Keys.Subtract: name = "Num-"; break; case Keys.Divide: name = "Num/"; break; case Keys.Multiply: name = "Num*"; break;
            case Keys.Oemplus: name = "="; break; case Keys.OemMinus: name = "-"; break; case Keys.OemQuestion: name = "/"; break; case Keys.Oemcomma: name = ","; break; case Keys.OemPeriod: name = "."; break;
            case Keys.OemSemicolon: name = ";"; break; case Keys.OemQuotes: name = "'"; break; case Keys.OemOpenBrackets: name = "["; break; case Keys.OemCloseBrackets: name = "]"; break;
            case Keys.OemPipe: name = "\\"; break; case Keys.Oemtilde: name = "`"; break;
            default: return "";
        }
        bool fkey = code >= Keys.F1 && code <= Keys.F24;
        if (sb.Length == 0 && !fkey) return "";                       // 글자만 누른 것
        if (sb.ToString() == "Shift+" && !fkey) return "";             // Shift+글자는 그냥 대문자
        return sb.Append(name).ToString();
    }
}

public static class Util
{
    static void WriteFlushed(string path, byte[] bytes)
    {
        using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            fs.Write(bytes, 0, bytes.Length);
            fs.Flush(true);      // 전원이 나가도 0바이트 파일이 남지 않게 디스크까지 내려 쓴다
        }
    }

    // 쓰다가 꺼져도 원래 파일이 깨지지 않게: 옆에 쓰고 바꿔치기. backup 을 주면 바꾸기 전 파일을 그 이름으로 남긴다.
    public static void WriteAtomic(string path, byte[] bytes, string backup = null)
    {
        string tmp = path + ".tmp";
        WriteFlushed(tmp, bytes);
        if (!File.Exists(path)) { File.Move(tmp, path); return; }
        try { File.Replace(tmp, path, backup, true); }
        catch (Exception)
        {
            // 바꿔치기를 못 하는 저장소(일부 네트워크·이동식 디스크): 덮어쓰기로
            if (backup != null) { try { File.Copy(path, backup, true); } catch (Exception) { } }
            File.Copy(tmp, path, true);
            try { File.Delete(tmp); } catch (Exception) { }
        }
    }

    // 사용자 파일 저장: 이미 있는 파일은 옆에 다 쓴 뒤 바꿔치기한다 (쓰는 도중 꺼져도 원래 내용이 남는다).
    // 바꿔치기가 안 되는 곳(읽기 전용 폴더, 네트워크 등)에서는 예전처럼 그 자리에 쓴다.
    public static void WriteFileSafe(string path, byte[] bytes)
    {
        if (File.Exists(path))
        {
            string tmp = path + ".~wp" + System.Diagnostics.Process.GetCurrentProcess().Id;
            try
            {
                WriteFlushed(tmp, bytes);
                File.Replace(tmp, path, null, true);
                return;
            }
            catch (Exception) { try { if (File.Exists(tmp)) File.Delete(tmp); } catch (Exception) { } }
        }
        File.WriteAllBytes(path, bytes);
    }

    public static long Mtime(string path)
    {
        return File.GetLastWriteTimeUtc(path).Ticks;
    }
}
