// CsvGrid 시험. run-controls.cmd 가 빌드해서 돌린다. (먼저 node tests\js-ref.js 로 원본 JS 의 기준 결과를 만들어 둔다.)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

static class CsvGridTest
{
    static int pass, fail;
    static void Ok(bool cond, string name)
    {
        if (cond) pass++; else { fail++; Console.WriteLine("  FAIL: " + name); }
    }
    static void Eq(string got, string want, string name)
    {
        if (got == want) pass++;
        else { fail++; Console.WriteLine("  FAIL: " + name + "\n    got:  " + Show(got) + "\n    want: " + Show(want)); }
    }
    static void Eq(int got, int want, string name) { Eq(got.ToString(), want.ToString(), name); }
    static string Show(string s) { if (s == null) return "(null)"; if (s.Length > 300) s = s.Substring(0, 300) + "…"; return "\"" + s.Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t") + "\""; }

    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
    static IntPtr LP(int x, int y) { return (IntPtr)((y << 16) | (x & 0xffff)); }
    static void Down(Control c, Point p) { SendMessage(c.Handle, 0x201, (IntPtr)1, LP(p.X, p.Y)); }
    static void MoveTo(Control c, Point p) { SendMessage(c.Handle, 0x200, (IntPtr)1, LP(p.X, p.Y)); }
    static void Up(Control c, Point p) { SendMessage(c.Handle, 0x202, IntPtr.Zero, LP(p.X, p.Y)); }
    static void DblClick(Control c, Point p) { Down(c, p); Up(c, p); SendMessage(c.Handle, 0x203, (IntPtr)1, LP(p.X, p.Y)); Up(c, p); }
    static Point Mid(Rectangle r) { return new Point(r.X + r.Width / 2, r.Y + r.Height / 2); }

    static string outDir;
    static Form form; static CsvGrid g;
    static int changed; static string lastToast;

    [STAThread]
    static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        outDir = AppDomain.CurrentDomain.BaseDirectory;
        // 창 안에서 난 오류가 대화 상자로 멈추지 않고 시험 실패로 드러나게
        Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e) { Console.WriteLine("창 오류: " + e.Exception); Console.Out.Flush(); Environment.Exit(2); };
        Application.EnableVisualStyles();
        form = new Form(); form.Text = "CsvGrid 시험"; form.StartPosition = FormStartPosition.Manual; form.Location = new Point(40, 40); form.ClientSize = new Size(900, 520);
        form.ShowInTaskbar = false; form.Opacity = 0; // 화면에는 안 보이지만 그려지기는 한다
        g = new CsvGrid(); g.Dock = DockStyle.Fill; form.Controls.Add(g);
        g.Changed += delegate { changed++; };
        g.Notify += delegate(string s) { lastToast = s; };
        form.Show(); Application.DoEvents();
        try
        {
            Run("코덱: 원본 JS 와 같은 결과", TestCodecAgainstJs);
            Run("정렬: 원본 JS collator 와 같은 순서", TestSortAgainstJs);
            Run("불러오기 → 내보내기", TestRoundTrip);
            Run("CSV_OPS", TestOps);
            Run("정렬 명령", TestSortOps);
            Run("범위·복사·붙여넣기", TestRangeClipboard);
            Run("키·칸 편집", TestKeysAndEdit);
            Run("마우스", TestMouse);
            Run("실행 취소·다시 실행", TestUndo);
            Run("10만 행", TestBig);
            Run("좁은 창·큰 배율", TestNarrow);
            Run("화면 찍기", TestScreenshot);
        }
        catch (Exception ex) { fail++; Console.WriteLine("예외: " + ex); }
        form.Close();
        Console.WriteLine("CsvGridTest: 통과 " + pass + ", 실패 " + fail);
        return fail == 0 ? 0 : 1;
    }
    static void Run(string name, Action a)
    {
        int f0 = fail; Stopwatch sw = Stopwatch.StartNew(); if (Environment.GetEnvironmentVariable("TEST_TRACE") != null) Console.WriteLine("시작: " + name);
        a();
        Console.WriteLine((fail == f0 ? "[통과] " : "[실패] ") + name + " (" + sw.ElapsedMilliseconds + "ms)");
    }

    // ---------- JS 기준 ----------
    static Dictionary<string, object> js;
    static Dictionary<string, object> Js()
    {
        if (js == null)
        {
            JavaScriptSerializer ser = new JavaScriptSerializer(); ser.MaxJsonLength = int.MaxValue; ser.RecursionLimit = 100;
            js = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(outDir, "js-ref.json"), Encoding.UTF8));
        }
        return js;
    }
    static string RowsStr(IEnumerable rows)
    {
        StringBuilder sb = new StringBuilder();
        foreach (object r in rows) { sb.Append('['); foreach (object v in (IEnumerable)r) { sb.Append((string)v).Append('\u0001'); } sb.Append(']'); }
        return sb.ToString();
    }
    static List<List<string>> ToRows(object o)
    {
        List<List<string>> rows = new List<List<string>>();
        foreach (object r in (IEnumerable)o) { List<string> row = new List<string>(); foreach (object v in (IEnumerable)r) row.Add((string)v); rows.Add(row); }
        return rows;
    }

    static void TestCodecAgainstJs()
    {
        int n = 0;
        foreach (object o in (IEnumerable)Js()["csv"])
        {
            Dictionary<string, object> c = (Dictionary<string, object>)o;
            string text = (string)c["text"]; char del = ((string)c["del"])[0];
            List<List<string>> rows = CsvCodec.Parse(text, del);
            Eq(RowsStr(rows), RowsStr((IEnumerable)c["rows"]), "parse #" + n + " " + Show(text));
            Eq(CsvCodec.Serialize(rows, del), (string)c["ser"], "serialize #" + n + " " + Show(text));
            Eq(CsvCodec.DetectDelimiter(text, "").ToString(), (string)c["detect"], "detect #" + n + " " + Show(text));
            Eq(CsvCodec.DetectDelimiter(text, "x.TSV").ToString(), (string)c["detectTsv"], "detect tsv #" + n);
            n++;
        }
        Ok(n > 400, "csv 사례 수 " + n);
        n = 0;
        foreach (object o in (IEnumerable)Js()["ser"])
        {
            Dictionary<string, object> c = (Dictionary<string, object>)o;
            List<List<string>> rows = ToRows(c["rows"]); char del = ((string)c["del"])[0];
            Eq(CsvCodec.Serialize(rows, del), (string)c["text"], "serialize rows #" + n);
            StringBuilder tsv = new StringBuilder();
            for (int r = 0; r < rows.Count; r++) { if (r > 0) tsv.Append('\n'); for (int k = 0; k < rows[r].Count; k++) { if (k > 0) tsv.Append('\t'); tsv.Append(CsvCodec.TsvField(rows[r][k])); } }
            Eq(tsv.ToString(), (string)c["tsv"], "tsv #" + n);
            n++;
        }
        foreach (object o in (IEnumerable)Js()["colNames"]) { IList p = (IList)o; Eq(CsvCodec.ColName(Convert.ToInt32(p[0])), (string)p[1], "colName " + p[0]); }
    }

    static void TestSortAgainstJs()
    {
        int n = 0;
        foreach (object o in (IEnumerable)Js()["sort"])
        {
            Dictionary<string, object> c = (Dictionary<string, object>)o;
            List<string> items = new List<string>(); foreach (object v in (IEnumerable)c["items"]) items.Add((string)v);
            List<string> asc = new List<string>(); foreach (object v in (IEnumerable)c["asc"]) asc.Add((string)v);
            List<string> desc = new List<string>(); foreach (object v in (IEnumerable)c["desc"]) desc.Add((string)v);
            // 표에 넣어 정렬 명령으로 견준다 (머리글 없이, 한 열)
            List<List<string>> rows = new List<List<string>>();
            foreach (string s in items) rows.Add(new List<string>(new string[] { s, "k" }));
            g.HeaderRow = false;
            g.LoadText(CsvCodec.Serialize(rows, ','), ',');
            g.SetCurrentCell(0, 0); g.csvSortAsc();
            Eq(Col(0), string.Join("\u0001", asc.ToArray()), "sort asc #" + n + " " + Show(string.Join("|", items.ToArray())));
            g.LoadText(CsvCodec.Serialize(rows, ','), ',');
            g.SetCurrentCell(0, 0); g.csvSortDesc();
            Eq(Col(0), string.Join("\u0001", desc.ToArray()), "sort desc #" + n + " " + Show(string.Join("|", items.ToArray())));
            n++;
        }
        g.HeaderRow = true;
        Ok(n > 250, "sort 사례 수 " + n);
    }
    // 다른 프로그램(클립보드 기록 따위)이 잠깐 잡고 있으면 빈 글이 올 수 있어 몇 번 다시 읽는다
    static string Clip()
    {
        for (int i = 0; i < 20; i++)
        {
            try { string t = Clipboard.GetText(TextDataFormat.UnicodeText); if (t.Length > 0) return t; } catch (Exception) { }
            System.Threading.Thread.Sleep(50); Application.DoEvents();
        }
        return "";
    }
    static string Col(int c)
    {
        string[] a = new string[g.RowCount];
        for (int r = 0; r < a.Length; r++) a[r] = g.GetCell(r, c);
        return string.Join("\u0001", a);
    }

    static void TestRoundTrip()
    {
        string[] texts = new string[] {
            "", "a", "a,b\n1,2", "a,b\n1,2\n", "a,b\r\n1,2\r\n", "a,b\r\n1,2",
            "\"a,b\",c\n\"x\"\"y\",\"line1\nline2\"\n", "\"a,b\",c\r\n\"x\"\"y\",\"line1\r\nline2\"\r\n",
            "a;b;c\n1;2;3\n", "a\tb\tc\n1\t2\t3\n", "이름,값\n홍길동,10\n김철수,20\n", "a,b,c\n1\n1,2,3,4\n",
            "\" 앞 공백\",\"뒤 공백 \"\nx,y", "a|b|c\n1|2|3", "x;\"세미;콜론\";z\n1;2;3\n", "a\t\"탭\t안\"\tb\n1\t2\t3\n", ",,\n,,\n"
        };
        foreach (string t in texts)
        {
            g.LoadText(t);
            Eq(g.GetText(), t, "round trip " + Show(t));
        }
        g.LoadText("a;b;c\n1;2;3\n"); Eq(g.Delimiter.ToString(), ";", "세미콜론 감지"); Eq(g.ColCount, 3, "세미콜론 열 수");
        g.LoadText("a\tb\n1\t2"); Eq(g.Delimiter.ToString(), "\t", "탭 감지");
        g.LoadText("a,b\n1,2", "data.tsv"); Eq(g.Delimiter.ToString(), "\t", ".tsv 는 탭"); Eq(g.ColCount, 1, ".tsv 열 수");
        g.LoadText(""); Eq(g.RowCount, 1, "빈 파일 행"); Eq(g.ColCount, 1, "빈 파일 열"); Eq(g.NoteText, "1행 × 1열", "빈 파일 메모");
        g.LoadText("a,b,c\n1\n1,2,3,4\n"); Eq(g.RowCount, 3, "들쭉날쭉 행"); Eq(g.ColCount, 4, "들쭉날쭉 열"); Eq(g.GetCell(1, 3), "", "없는 칸은 빈 글");
        g.LoadText("a,b\r\n1,2\r\n"); Eq(g.LineEnding, "\r\n", "CRLF 기억"); Eq(g.GetCell(0, 1), "b", "CRLF 칸에 \\r 없음");
        // 구분자 바꾸기
        g.LoadText("a,b\n\"x;y\",2\n"); changed = 0; g.Delimiter = ';';
        Eq(g.GetText(), "a;b\n\"x;y\";2\n", "구분자 바꾸기"); Eq(changed, 1, "구분자 바꾸면 Changed");
        // 칸 고치기
        g.LoadText("a,b\n1,2\n"); changed = 0;
        g.SetCell(1, 1, "새 \"값\", 쉼표"); Eq(g.GetText(), "a,b\n1,\"새 \"\"값\"\", 쉼표\"\n", "칸 고치기 + 따옴표"); Eq(changed, 1, "칸 고치면 Changed 한 번");
        g.SetCell(1, 1, "새 \"값\", 쉼표"); Eq(changed, 1, "같은 값이면 Changed 없음");
        g.LoadText("a,b,c\n1\n"); g.SetCell(1, 2, "z"); Eq(g.GetText(), "a,b,c\n1,,z\n", "짧은 행의 뒤 칸 고치기");
    }

    static void TestOps()
    {
        // csvAddRow: 지금 칸 아래에, 칸이 없으면 맨 끝에
        g.LoadText("h1,h2\n1,2\n3,4\n"); changed = 0;
        g.csvAddRow(); Eq(g.GetText(), "h1,h2\n1,2\n3,4\n,\n", "행 추가(칸 없음 → 끝)"); Eq(g.CurrentRow, 3, "추가한 행으로 이동"); Eq(g.CurrentCol, 0, "추가한 행 첫 칸");
        Eq(changed, 1, "행 추가 Changed");
        g.SetCurrentCell(0, 1); g.csvAddRow(); Eq(g.GetText(), "h1,h2\n,\n1,2\n3,4\n,\n", "행 추가(칸 아래)"); Eq(g.CurrentRow, 1, "추가한 행으로 이동 2");
        // csvDelRow
        g.LoadText("h1,h2\n1,2\n3,4\n"); lastToast = null; changed = 0;
        g.csvDelRow(); Eq(lastToast, "지울 행의 칸을 먼저 눌러주세요", "행 삭제 안내"); Eq(changed, 0, "안내만 하고 안 바뀜");
        g.SetCurrentCell(1, 1); g.csvDelRow(); Eq(g.GetText(), "h1,h2\n3,4\n", "행 삭제(지금 칸)"); Ok(!g.HasCurrentCell, "행 삭제 뒤 칸 없음");
        g.SetCurrentCell(0, 0); g.SelectRow(1); g.csvDelRow(); Eq(g.GetText(), "h1,h2\n", "행 삭제(행 번호로 고른 행)"); Ok(!g.HasRange, "행 삭제 뒤 범위 풀림");
        g.SetCurrentCell(0, 0); g.csvDelRow(); Eq(g.GetText(), "\n", "마지막 행을 지우면 빈 한 칸"); Eq(g.RowCount, 1, "마지막 행 삭제 뒤 행 수"); Eq(g.ColCount, 1, "마지막 행 삭제 뒤 열 수");
        // csvAddCol
        g.LoadText("a,b\n1\n1,2,3\n");
        g.csvAddCol(); Eq(g.GetText(), "a,b,,\n1,,,\n1,2,3,\n", "열 추가(칸 없음 → 끝, 짧은 행은 채움)");
        g.LoadText("a,b\n1\n1,2,3\n"); g.SetCurrentCell(0, 0); g.csvAddCol(); Eq(g.GetText(), "a,,b\n1,\n1,,2,3\n", "열 추가(칸 오른쪽)"); Eq(g.ColCount, 4, "열 추가 뒤 열 수");
        // csvDelCol
        g.LoadText("a,b,c\n1\n1,2,3\n"); lastToast = null;
        g.csvDelCol(); Eq(lastToast, "지울 열의 칸을 먼저 눌러주세요", "열 삭제 안내");
        g.SetCurrentCell(0, 1); g.csvDelCol(); Eq(g.GetText(), "a,c\n1\n1,3\n", "열 삭제"); Ok(!g.HasCurrentCell, "열 삭제 뒤 칸 없음");
        g.LoadText("a\n1\n"); g.SetCurrentCell(0, 0); changed = 0; g.csvDelCol(); Eq(g.GetText(), "a\n1\n", "열이 하나면 안 지움"); Eq(changed, 0, "열 하나: Changed 없음");
        // 범위 선택은 CSV_OPS 가 푼다
        g.LoadText("a,b\n1,2\n"); g.SetCurrentCell(0, 0); g.SetRange(0, 0, 1, 1); g.csvAddCol(); Ok(!g.HasRange, "열 추가가 범위를 푼다");
        // 열 머리글로 고른 열 지우기
        g.LoadText("a,b,c\n1,2,3\n"); g.SelectColumn(2); g.csvDelCol(); Eq(g.GetText(), "a,b\n1,2\n", "열 머리글로 고른 열 삭제");
        // 머리글 체크
        g.HeaderRow = false; Ok(!g.HeaderRow, "HeaderRow false"); g.HeaderRow = true; Ok(g.HeaderRow, "HeaderRow true");
        // 메뉴에 명령이 다 있는지
        string items = ""; foreach (ToolStripItem it in g.GridMenu.Items) items += it.Text + "|";
        Ok(items.Contains("행 추가|행 삭제|열 추가|열 삭제|"), "오른쪽 메뉴에 CSV_OPS: " + items);
    }

    static void TestSortOps()
    {
        g.HeaderRow = true;
        g.LoadText("이름,값\n다,10\n가,9\n나,100\nB,2\na,1\n");
        lastToast = null; g.csvSortAsc(); Eq(lastToast, "정렬할 열의 칸을 먼저 눌러주세요", "정렬 안내");
        g.SetCurrentCell(1, 1); changed = 0; g.csvSortAsc();
        Eq(g.GetText(), "이름,값\na,1\nB,2\n가,9\n다,10\n나,100\n", "값 열 오름차순(숫자 인식, 머리글 그대로)"); Eq(changed, 1, "정렬 Changed");
        g.csvSortDesc(); Eq(g.GetText(), "이름,값\n나,100\n다,10\n가,9\nB,2\na,1\n", "값 열 내림차순");
        g.SetCurrentCell(1, 0); g.csvSortAsc(); Eq(g.GetText(), "이름,값\n가,9\n나,100\n다,10\na,1\nB,2\n", "이름 열 오름차순(한글 먼저, 대소문자 무시)");
        g.Undo(); Eq(g.GetText(), "이름,값\n나,100\n다,10\n가,9\nB,2\na,1\n", "정렬 실행 취소");
        g.HeaderRow = false; g.SetCurrentCell(0, 1); g.csvSortAsc(); Eq(g.GetText(), "a,1\nB,2\n가,9\n다,10\n나,100\n이름,값\n", "머리글 끄면 첫 행도 정렬");
        g.HeaderRow = true;
    }

    static void TestRangeClipboard()
    {
        g.LoadText("a,b,c\n1,\"x\ty\",3\n4,\"줄1\n줄2\",\"q\"\"t\"\n7,8,9\n");
        g.SetRange(2, 2, 1, 1);
        Eq(g.RangeText(), "\"x\ty\"\t3\n\"줄1\n줄2\"\t\"q\"\"t\"", "rangeText (따옴표·탭·줄바꿈)");
        lastToast = null; g.Copy();
        Eq(Clip(), "\"x\ty\"\t3\r\n\"줄1\n줄2\"\t\"q\"\"t\"", "복사한 글(클립보드)"); Eq(lastToast, "2행 × 2열을 복사했어요", "복사 안내");
        // 다른 자리에 붙여넣기 → 표가 늘어난다
        g.SetCurrentCell(3, 2); changed = 0; g.Paste();
        Eq(g.GetText(), "a,b,c\n1,x\ty,3\n4,\"줄1\n줄2\",\"q\"\"t\"\n7,8,x\ty,3\n,,\"줄1\n줄2\",\"q\"\"t\"\n", "붙여넣기(행·열 늘림)");
        Eq(changed, 1, "붙여넣기 Changed 한 번"); Eq(g.RowCount, 5, "붙여넣기 뒤 행 수"); Eq(g.ColCount, 4, "붙여넣기 뒤 열 수");
        Eq(string.Join(",", Array.ConvertAll(g.RangeBox, delegate(int v) { return v.ToString(); })), "3,2,4,3", "붙여넣은 범위가 선택됨");
        // 잘라내기
        g.LoadText("a,b,c\n1,2,3\n4,5,6\n"); g.SetRange(1, 0, 2, 1); lastToast = null; g.HandleKey(Keys.Control | Keys.X);
        Eq(Clip(), "1\t2\r\n4\t5", "잘라낸 글"); Eq(g.GetText(), "a,b,c\n,,3\n,,6\n", "잘라낸 뒤"); Eq(lastToast, "2행 × 2열을 잘라냈어요", "잘라내기 안내");
        // 되붙이기 (Ctrl+V)
        g.HandleKey(Keys.Control | Keys.V); Eq(g.GetText(), "a,b,c\n1,2,3\n4,5,6\n", "되붙이기");
        // Delete
        g.SetRange(0, 2, 2, 2); g.HandleKey(Keys.Delete); Eq(g.GetText(), "a,b,\n1,2,\n4,5,\n", "Delete 로 범위 지우기");
        // 한 칸짜리 글을 범위에 붙이면 범위를 채운다
        g.SetRange(1, 0, 2, 1); g.PasteText("가"); Eq(g.GetText(), "a,b,\n가,가,\n가,가,\n", "한 칸 글로 범위 채우기"); Ok(g.HasRange, "채운 뒤에도 범위 유지");
        // 엑셀이 주는 꼴(CRLF, 끝에 줄바꿈)
        g.LoadText("a,b\n1,2\n"); g.SetCurrentCell(0, 0); g.PasteText("x\ty\tz\r\n\"여러\n줄\"\t2\t3\r\n");
        Eq(g.GetText(), "x,y,z\n\"여러\n줄\",2,3\n", "엑셀 꼴 붙여넣기"); Eq(g.RowCount, 2, "끝 줄바꿈은 빈 행이 아님");
        // 클립보드를 거친 왕복: 전체 선택 → 복사 → 빈 표에 붙여넣기
        string src = "이름,메모,값\n홍길동,\"쉼표, 있음\",1\n김,탭\t있음,2\n박,\"줄\n바꿈\",\"따\"\"옴\"\n";
        g.LoadText(src); g.HandleKey(Keys.Control | Keys.A); Ok(g.HasRange, "Ctrl+A"); g.HandleKey(Keys.Control | Keys.C);
        g.LoadText("\n", ','); g.SetCurrentCell(0, 0); g.HandleKey(Keys.Control | Keys.V);
        Eq(g.GetText(), src, "복사 → 붙여넣기 왕복");
        // 범위가 없으면 지금 칸 하나를 복사
        g.LoadText("a,b\n1,2\n"); g.SetCurrentCell(1, 1); g.Copy(); Eq(Clip(), "2", "칸 하나 복사");
        // Escape 로 범위 풀기
        g.SetRange(0, 0, 1, 1); g.HandleKey(Keys.Escape); Ok(!g.HasRange, "Esc 로 범위 풀기");
        // 행 번호 / 열 머리글 선택
        g.SelectRow(1); Eq(g.RangeText(), "1\t2", "행 선택"); g.SelectColumn(0); Eq(g.RangeText(), "a\n1", "열 선택");
    }

    static void TestKeysAndEdit()
    {
        g.LoadText("a,b,c\n1,2,3\n4,5,6\n");
        g.SetCurrentCell(0, 0);
        g.HandleKey(Keys.Enter); Eq(g.CurrentRow + "," + g.CurrentCol, "1,0", "Enter 아래로");
        g.HandleKey(Keys.Enter); g.HandleKey(Keys.Enter); Eq(g.CurrentRow, 2, "마지막 행에서 Enter 는 그대로");
        g.HandleKey(Keys.Shift | Keys.Enter); Eq(g.CurrentRow, 1, "Shift+Enter 위로");
        g.HandleKey(Keys.Tab); Eq(g.CurrentRow + "," + g.CurrentCol, "1,1", "Tab 오른쪽");
        g.HandleKey(Keys.Tab); g.HandleKey(Keys.Tab); Eq(g.CurrentRow + "," + g.CurrentCol, "2,0", "Tab 줄 넘김");
        g.HandleKey(Keys.Shift | Keys.Tab); Eq(g.CurrentRow + "," + g.CurrentCol, "1,2", "Shift+Tab 되돌아감");
        g.HandleKey(Keys.Left); g.HandleKey(Keys.Up); Eq(g.CurrentRow + "," + g.CurrentCol, "0,1", "화살표");
        g.HandleKey(Keys.Shift | Keys.Down); g.HandleKey(Keys.Shift | Keys.Right); Eq(g.RangeText(), "b\tc\n2\t3", "Shift+화살표로 범위");
        g.HandleKey(Keys.Control | Keys.End); Eq(g.CurrentRow + "," + g.CurrentCol, "2,2", "Ctrl+End"); Ok(!g.HasRange, "이동하면 범위 풀림");
        // 글자를 쳐서 고치기: 치면 그 글자로 시작
        changed = 0;
        g.SetCurrentCell(1, 1); g.TypeChar('x'); Ok(g.IsEditing, "글자를 치면 편집 시작"); Eq(g.EditText, "x", "친 글자로 시작");
        g.EditText = "xyz"; g.HandleKey(Keys.Enter);
        Ok(!g.IsEditing, "Enter 로 끝"); Eq(g.GetCell(1, 1), "xyz", "Enter 로 확정"); Eq(g.CurrentRow + "," + g.CurrentCol, "2,1", "확정 뒤 아래 칸"); Eq(changed, 1, "편집 Changed 한 번");
        // F2: 원래 글에서 시작, Esc 로 취소
        g.HandleKey(Keys.F2); Ok(g.IsEditing, "F2"); Eq(g.EditText, "5", "F2 는 원래 글"); g.EditText = "버림"; g.HandleKey(Keys.Escape);
        Ok(!g.IsEditing, "Esc 로 취소"); Eq(g.GetCell(2, 1), "5", "취소하면 그대로");
        // Tab 으로 확정
        g.HandleKey(Keys.F2); g.EditText = "오"; g.HandleKey(Keys.Tab); Eq(g.GetCell(2, 1), "오", "Tab 으로 확정"); Eq(g.CurrentRow + "," + g.CurrentCol, "2,2", "Tab 확정 뒤 오른쪽 칸");
        // Alt+Enter: 칸 안 줄바꿈
        g.HandleKey(Keys.F2); g.EditText = "위"; g.HandleKey(Keys.Alt | Keys.Enter); Ok(g.IsEditing, "Alt+Enter 는 편집 유지");
        g.CommitEdit(); Ok(g.GetCell(2, 2).IndexOf('\n') >= 0, "Alt+Enter 로 줄바꿈: " + Show(g.GetCell(2, 2)));
        // GetText 는 편집 중인 글도 담는다
        g.LoadText("a,b\n1,2\n"); g.SetCurrentCell(0, 0); g.BeginEdit(); g.EditText = "편집중"; Eq(g.GetText(), "편집중,b\n1,2\n", "GetText 가 편집을 확정");
        // 편집 중 여러 칸 붙여넣기
        g.LoadText("a,b\n1,2\n"); g.SetCurrentCell(1, 0); g.BeginEdit(); Clipboard.SetText("p\tq\r\nr\ts"); g.HandleKey(Keys.Control | Keys.V);
        Eq(g.GetText(), "a,b\np,q\nr,s\n", "편집 중 여러 칸 붙여넣기");
        // Delete: 범위 없으면 지금 칸
        g.SetCurrentCell(0, 1); g.HandleKey(Keys.Delete); Eq(g.GetText(), "a,\np,q\nr,s\n", "Delete 지금 칸");
    }

    static void TestMouse()
    {
        g.HeaderRow = true;
        g.LoadText("h1,h2,h3\n1,2,3\n4,5,6\n7,8,9\n");
        Application.DoEvents();
        Control cv = g.GridControl;
        // 칸 누르기
        Down(cv, Mid(g.GetCellBounds(2, 1))); Up(cv, Mid(g.GetCellBounds(2, 1)));
        Eq(g.CurrentRow + "," + g.CurrentCol, "2,1", "칸 누르기"); Ok(!g.HasRange, "칸을 누르면 범위 없음");
        // 끌어서 범위
        Down(cv, Mid(g.GetCellBounds(1, 0))); MoveTo(cv, Mid(g.GetCellBounds(2, 1))); MoveTo(cv, Mid(g.GetCellBounds(3, 2))); Up(cv, Mid(g.GetCellBounds(3, 2)));
        Eq(g.RangeText(), "1\t2\t3\n4\t5\t6\n7\t8\t9", "끌어서 범위");
        // 머리글 행(붙박이)도 칸으로 눌린다
        Down(cv, Mid(g.GetCellBounds(0, 2))); Up(cv, Mid(g.GetCellBounds(0, 2))); Eq(g.CurrentRow + "," + g.CurrentCol, "0,2", "머리글 행 칸 누르기");
        // 행 번호
        Rectangle rc = g.GetCellBounds(2, 0); Point pr = new Point(g.RowHeaderWidth / 2, rc.Y + rc.Height / 2);
        Down(cv, pr); Up(cv, pr); Eq(g.RangeText(), "4\t5\t6", "행 번호 누르기"); Eq(g.CurrentRow, 2, "행 번호를 누르면 그 행이 지금 행");
        // 행 번호 끌기
        Down(cv, pr); MoveTo(cv, new Point(pr.X, g.GetCellBounds(3, 0).Y + 5)); Up(cv, pr); Eq(g.RangeText(), "4\t5\t6\n7\t8\t9", "행 번호 끌기");
        g.csvDelRow(); Eq(g.GetText(), "h1,h2,h3\n1,2,3\n7,8,9\n", "행 번호로 고른 행 삭제");
        // 열 머리글
        Rectangle cc = g.GetCellBounds(1, 1); Point pc = new Point(cc.X + cc.Width / 2, g.RowHeight / 2);
        Down(cv, pc); Up(cv, pc); Eq(g.RangeText(), "h2\n2\n8", "열 머리글 누르기");
        Down(cv, pc); MoveTo(cv, new Point(g.GetCellBounds(1, 2).X + 5, pc.Y)); Up(cv, pc); Eq(g.RangeText(), "h2\th3\n2\t3\n8\t9", "열 머리글 끌기");
        // 모서리 = 전체
        Down(cv, new Point(5, 5)); Up(cv, new Point(5, 5)); Eq(g.RangeText(), "h1\th2\th3\n1\t2\t3\n7\t8\t9", "모서리 누르면 전체 선택");
        // 두 번 누르면 편집
        DblClick(cv, Mid(g.GetCellBounds(1, 1))); Ok(g.IsEditing, "두 번 누르면 편집"); Eq(g.EditText, "2", "편집 글"); g.CancelEdit();
    }

    static void TestUndo()
    {
        g.HeaderRow = true;
        g.LoadText("이름,값,메모\n다,3,x\n가,1\n나,2,y,z\n");
        Ok(!g.CanUndo, "처음엔 취소할 것 없음");
        List<string> states = new List<string>(); states.Add(g.GetText());
        Random rnd = new Random(7);
        string[] pastes = new string[] { "p", "p\tq\nr\ts", "긴\t붙\t여\t넣\t기\n1\t2\t3\t4\t5\n6", "\"따\"\"옴\"\t\"줄\n바꿈\"" };
        for (int i = 0; i < 120; i++)
        {
            int op = rnd.Next(11), r = rnd.Next(g.RowCount), c = rnd.Next(g.ColCount);
            if (rnd.Next(4) > 0) g.SetCurrentCell(r, c);
            switch (op)
            {
                case 0: g.csvAddRow(); break;
                case 1: g.csvDelRow(); break;
                case 2: g.csvAddCol(); break;
                case 3: g.csvDelCol(); break;
                case 4: g.csvSortAsc(); break;
                case 5: g.csvSortDesc(); break;
                case 6: g.SetCell(r, c, "v" + i); break;
                case 7: g.SetRange(r, c, rnd.Next(g.RowCount), rnd.Next(g.ColCount)); g.DeleteSelection(); break;
                case 8: g.PasteText(pastes[rnd.Next(pastes.Length)]); break;
                case 9: g.SetRange(r, c, rnd.Next(g.RowCount), rnd.Next(g.ColCount)); g.PasteText("채움"); break;
                case 10: if (g.HasCurrentCell) { g.BeginEdit(); g.EditText = "e" + i; g.CommitEdit(); } break;
            }
            string t = g.GetText();
            if (t != states[states.Count - 1]) states.Add(t);
        }
        Ok(states.Count > 60, "바뀐 단계 수 " + states.Count);
        bool ok = true; int steps = 0;
        for (int i = states.Count - 2; i >= 0; i--)
        {
            // 글이 안 바뀐 편집(예: 이미 빈 칸 지우기)도 취소 단계에 있을 수 있어 같은 글이 나올 때까지 되돌린다
            int guard = 0;
            do { g.Undo(); steps++; guard++; } while (g.GetText() != states[i] && g.CanUndo && guard < 5);
            if (g.GetText() != states[i]) { ok = false; Console.WriteLine("  undo 어긋남 at " + i + "\n    got:  " + Show(g.GetText()) + "\n    want: " + Show(states[i])); break; }
        }
        Ok(ok, "끝까지 실행 취소하면 처음 글");
        while (g.CanUndo) g.Undo();
        Eq(g.GetText(), states[0], "모두 취소 = 처음");
        while (g.CanRedo) g.Redo();
        Eq(g.GetText(), states[states.Count - 1], "모두 다시 실행 = 마지막");
        // 취소 뒤 새 편집은 다시 실행 목록을 비운다
        g.Undo(); g.SetCurrentCell(0, 0); g.SetCell(0, 0, "새로"); Ok(!g.CanRedo, "새 편집 뒤 다시 실행 없음");
        // 키로
        g.LoadText("a,b\n1,2\n"); g.SetCell(0, 0, "z"); g.HandleKey(Keys.Control | Keys.Z); Eq(g.GetText(), "a,b\n1,2\n", "Ctrl+Z");
        g.HandleKey(Keys.Control | Keys.Y); Eq(g.GetText(), "z,b\n1,2\n", "Ctrl+Y");
        changed = 0; g.Undo(); Eq(changed, 1, "실행 취소도 Changed");
    }

    static void TestBig()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("번호,이름,값,메모,날짜,상태,담당,금액,비고,코드\n");
        Random rnd = new Random(1);
        for (int i = 0; i < 100000; i++)
            sb.Append(i).Append(",이름").Append(rnd.Next(100000)).Append(',').Append(rnd.Next(1000000)).Append(",\"메모, ").Append(i).Append("\",2026-12-").Append(1 + i % 28).Append(",진행,담당").Append(i % 17).Append(',').Append(rnd.Next(1000) * 100).Append(",,C").Append(i % 1000).Append('\n');
        string text = sb.ToString();
        Stopwatch sw = Stopwatch.StartNew();
        g.LoadText(text); long tLoad = sw.ElapsedMilliseconds;
        Eq(g.RowCount, 100001, "10만 행 수"); Eq(g.ColCount, 10, "10만 행 열 수");
        sw.Restart(); g.Refresh(); Application.DoEvents(); long tPaint = sw.ElapsedMilliseconds;
        sw.Restart(); string outText = g.GetText(); long tGet = sw.ElapsedMilliseconds;
        Ok(outText == text, "10만 행 왕복");
        sw.Restart(); g.SetCurrentCell(50000, 2); g.SetCell(50000, 2, "x"); long tEdit = sw.ElapsedMilliseconds;
        sw.Restart(); g.SetCurrentCell(1, 2); g.csvSortAsc(); long tSort = sw.ElapsedMilliseconds;
        sw.Restart(); g.SetCurrentCell(1, 1); g.csvSortDesc(); long tSort2 = sw.ElapsedMilliseconds;
        sw.Restart(); g.csvAddCol(); g.SetCurrentCell(5, 3); g.csvDelCol(); long tCol = sw.ElapsedMilliseconds;
        sw.Restart(); g.SelectAll(); g.Copy(); long tCopy = sw.ElapsedMilliseconds;
        sw.Restart(); g.DeleteSelection(); long tDel = sw.ElapsedMilliseconds;
        sw.Restart(); g.Undo(); g.Undo(); g.Undo(); g.Undo(); g.Undo(); g.Undo(); long tUndo = sw.ElapsedMilliseconds;
        Ok(g.GetText() == text, "10만 행: 실행 취소로 원래대로");
        sw.Restart(); g.SetCurrentCell(99990, 0); g.Refresh(); for (int i = 0; i < 30; i++) { g.HandleKey(Keys.PageUp); g.Refresh(); } long tScroll = sw.ElapsedMilliseconds;
        Console.WriteLine("  10만 행: 불러오기 " + tLoad + "ms, 그리기 " + tPaint + "ms, 내보내기 " + tGet + "ms, 칸 고치기 " + tEdit + "ms, 숫자 정렬 " + tSort + "ms, 글 정렬 " + tSort2 + "ms, 열 추가+삭제 " + tCol + "ms, 전체 복사 " + tCopy + "ms, 전체 지우기 " + tDel + "ms, 취소 6번 " + tUndo + "ms, 30쪽 넘기며 그리기 " + tScroll + "ms");
        Ok(tLoad < 2000, "불러오기 2초 안: " + tLoad); Ok(tGet < 2000, "내보내기 2초 안: " + tGet); Ok(tEdit < 200, "칸 고치기 0.2초 안: " + tEdit);
        Ok(tSort < 3000 && tSort2 < 3000, "정렬 3초 안: " + tSort + ", " + tSort2); Ok(tPaint < 300, "그리기 0.3초 안: " + tPaint); Ok(tScroll < 1500, "쪽 넘기기: " + tScroll);
        Ok(tCol < 1000 && tDel < 2000 && tUndo < 2000 && tCopy < 3000, "그 밖의 큰 편집");
        Clipboard.Clear();
    }

    static void TestScreenshot()
    {
        g.HeaderRow = true;
        StringBuilder sb = new StringBuilder("번호,이름,부서,메모,금액\n");
        string[] names = { "홍길동", "김철수", "이영희", "박민수", "최지우", "정다은" }, depts = { "영업", "개발", "재무", "인사" };
        for (int i = 1; i <= 40; i++) sb.Append(i).Append(',').Append(names[i % 6]).Append(',').Append(depts[i % 4]).Append(',').Append(i % 5 == 0 ? "\"쉼표, 따옴표 \"\"안\"\" 그리고\n줄바꿈\"" : "메모 " + i).Append(',').Append(i * 12500).Append('\n');
        g.LoadText(sb.ToString());
        g.SetCurrentCell(2, 1);
        Shot("csvgrid-light.png");
        g.SetRange(3, 1, 7, 3);
        Shot("csvgrid-range.png");
        g.ApplyTheme(ColorTranslator.FromHtml("#1e1f22"), ColorTranslator.FromHtml("#d7dae0"), ColorTranslator.FromHtml("#3a3d43"), ColorTranslator.FromHtml("#5b9bff"), Color.FromArgb(82, 91, 155, 255), ColorTranslator.FromHtml("#8b919b"), new Font("Consolas", 10f));
        g.SetCurrentCell(4, 3); g.BeginEdit();
        Shot("csvgrid-dark-edit.png");
        g.CancelEdit();
        Ok(File.Exists(Path.Combine(outDir, "csvgrid-light.png")), "화면 파일");
    }
    static void Shot(string name)
    {
        form.Refresh(); Application.DoEvents();
        using (Bitmap bmp = new Bitmap(form.ClientSize.Width, form.ClientSize.Height))
        {
            using (Graphics gr = Graphics.FromImage(bmp)) { IntPtr hdc = gr.GetHdc(); PrintWindow(form.Handle, hdc, 3); gr.ReleaseHdc(hdc); }
            bmp.Save(Path.Combine(outDir, name), ImageFormat.Png);
        }
    }
    // 창이 좁고 배율이 클 때: 위쪽 줄의 단추·글이 하나도 잘리거나 겹치지 않아야 한다
    static void TestNarrow()
    {
        float s0 = CsvGrid.UiScale;
        try
        {
            foreach (float sc in new float[] { 1f, 1.25f, 1.5f, 2f })
            {
                CsvGrid.UiScale = sc;
                using (Form f = new Form())
                {
                    f.StartPosition = FormStartPosition.Manual; f.Location = new Point(40, 40); f.ShowInTaskbar = false; f.Opacity = 0; f.FormBorderStyle = FormBorderStyle.None;
                    f.Font = new Font("맑은 고딕", 9f * sc); f.ClientSize = new Size(600, 400);
                    // 창은 화면보다 크게 만들 수 없어서(CI 화면은 작다) 너비는 창이 아니라 안쪽 판으로 바꾼다
                    Panel h = new Panel(); h.Size = new Size((int)(1100 * sc), (int)(400 * sc)); f.Controls.Add(h);
                    CsvGrid n = new CsvGrid(); n.Dock = DockStyle.Fill; h.Controls.Add(n); f.Show();
                    n.LoadText("a,b,c\n1,2,3\n4,5,6", ',');
                    Application.DoEvents();
                    Panel bar = null; foreach (Control c in n.Controls) if (c is Panel && c.Dock == DockStyle.Top) bar = (Panel)c;
                    Eq(bar.Width, (int)(1100 * sc), "시험 너비 (배율 " + sc + ")"); int wide = bar.Height; Ok(wide < 34 * sc * 1.5, "넓으면 한 줄 (배율 " + sc + "): " + wide); Eq(Clipped(bar), "", "넓을 때 (배율 " + sc + ")");
                    string bad = "";
                    for (int w = (int)(1100 * sc); w >= (int)(290 * sc) && bad == ""; w -= 13) { h.Size = new Size(w, h.Height); Application.DoEvents(); bad = Clipped(bar); if (bad != "") bad = "너비 " + w + ": " + bad; }
                    Eq(bad, "", "좁혀도 가려지지 않음 (배율 " + sc + ")");
                    Ok(bar.Height < n.Height / 2, "내용 자리가 남음 (배율 " + sc + "): " + bar.Height + " / " + n.Height);
                    
                    h.Size = new Size((int)(1100 * sc), h.Height); Application.DoEvents();
                    Eq(bar.Height, wide, "다시 넓히면 한 줄 (배율 " + sc + ")");
                }
            }
        }
        finally { CsvGrid.UiScale = s0; }
    }
    static void Leaves(Control c, List<Control> o) { foreach (Control k in c.Controls) { if (!k.Visible) continue; if (k is Panel) Leaves(k, o); else if (k.Text != "") o.Add(k); } }
    static string Clipped(Panel bar)
    {
        List<Control> l = new List<Control>(); Leaves(bar, l); List<Rectangle> rs = new List<Rectangle>();
        foreach (Control c in l)
        {
            Rectangle r = bar.RectangleToClient(c.RectangleToScreen(new Rectangle(Point.Empty, c.Size)));
            for (Control p = c.Parent; ; p = p.Parent) { if (!bar.RectangleToClient(p.RectangleToScreen(p.ClientRectangle)).Contains(r)) return "'" + c.Text + "' 잘림 " + r + " / " + bar.Size; if (p == bar) break; }
            foreach (Rectangle q in rs) if (q.IntersectsWith(r)) return "'" + c.Text + "' 겹침 " + r;
            rs.Add(r);
        }
        return "";
    }
}
