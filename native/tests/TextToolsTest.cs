// TextTools.cs 검증.
//   TextToolsTest.exe <tests\format 폴더> <expected.txt> [htmlunesc-browser.txt]
// a) tests\format 의 사례를 tools\test-format.js 와 똑같이 돌린다.
// b) gen-expected.js 가 원본 JS 로 만든 기대값(expected.txt)과 C# 결과를 글자 하나까지 비교한다.
// c) htmlUnesc 는 Node 에 DOM 이 없어서, 실제 브라우저(Chromium)에서 뽑아 둔 결과의 해시(htmlunesc-browser.txt)와 비교한다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

static class TextToolsTest
{
    static int pass, fail;
    static readonly Dictionary<string, int[]> byFn = new Dictionary<string, int[]>();
    static readonly List<string> notes = new List<string>();

    static string ReadUtf8(string path) { return new UTF8Encoding(false).GetString(File.ReadAllBytes(path)); }
    static string Norm(string s) { return s.Replace("\r\n", "\n").Replace('\r', '\n'); }

    static string Dec(string s)
    {
        if (s.IndexOf('\\') < 0) return s;
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c != '\\') { sb.Append(c); continue; }
            char d = s[++i];
            if (d == '\\') sb.Append('\\');
            else if (d == 't') sb.Append('\t');
            else if (d == 'n') sb.Append('\n');
            else if (d == 'r') sb.Append('\r');
            else if (d == 'u') { sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; }
            else throw new Exception("bad escape");
        }
        return sb.ToString();
    }
    static string Show(string s)
    {
        if (s == null) return "(null)";
        var sb = new StringBuilder();
        foreach (char c in s.Length > 300 ? s.Substring(0, 300) : s)
        {
            if (c == '\n') sb.Append("\\n"); else if (c == '\t') sb.Append("\\t"); else if (c == '\r') sb.Append("\\r");
            else if (c < 32 || (c >= 0xD800 && c <= 0xDFFF) || c == 0xFEFF || c == 0x2028 || c == 0x2029 || c == 0xA0 || c == 0x3000) sb.Append("\\u" + ((int)c).ToString("x4"));
            else sb.Append(c);
        }
        return sb.ToString() + (s.Length > 300 ? "…(" + s.Length + ")" : "");
    }
    static void Count(string fn, bool ok)
    {
        int[] c; if (!byFn.TryGetValue(fn, out c)) byFn[fn] = c = new int[2];
        if (ok) { c[0]++; pass++; } else { c[1]++; fail++; }
    }
    static void Report(string fn, string[] args, string want, string got)
    {
        int[] c = byFn[fn];
        if (c[1] > 4) return;
        Console.WriteLine("FAIL " + fn);
        for (int i = 0; i < args.Length; i++) Console.WriteLine("   인자" + (i + 1) + ": " + Show(args[i]));
        int k = 0; while (k < want.Length && k < got.Length && want[k] == got[k]) k++;
        Console.WriteLine("   기대(" + k + "번째 글자부터 다름): " + Show(want.Substring(Math.Max(0, k - 40))));
        Console.WriteLine("   결과: " + Show(got.Substring(Math.Max(0, Math.Min(got.Length, k) - 40))));
    }

    // ---------- a) tests\format ----------
    static string RunFormat(string name, string text)
    {
        if (name.EndsWith(".min.xml", StringComparison.Ordinal)) return Fmt.XmlMinify(text);
        if (name.EndsWith(".xml", StringComparison.Ordinal)) return Fmt.XmlFormat(text, "  ");
        if (name.EndsWith(".sql", StringComparison.Ordinal)) return Fmt.SqlFormat(text);
        if (name.EndsWith(".abap", StringComparison.Ordinal)) return Fmt.AbapFormat(text);
        throw new Exception("모르는 확장자: " + name);
    }
    static void FormatCases(string dir)
    {
        var names = Directory.GetFiles(dir).Select(Path.GetFileName).Where(fname => fname.IndexOf(".expected.", StringComparison.Ordinal) < 0).ToList();
        names.Sort(StringComparer.Ordinal);
        int p = 0, f = 0;
        foreach (string name in names)
        {
            string text = Norm(ReadUtf8(Path.Combine(dir, name)));
            bool wantError = false;
            if (text.StartsWith("#error", StringComparison.Ordinal)) { wantError = true; text = text.Substring(text.IndexOf('\n') + 1); }
            string o;
            try
            {
                o = RunFormat(name, text);
                if (wantError) { Console.WriteLine("FAIL " + name + ": 오류가 나야 하는데 정리됐어요"); f++; continue; }
            }
            catch (FormatException e)
            {
                if (!wantError) { Console.WriteLine("FAIL " + name + ": " + e.Message); f++; continue; }
                var te = e as TextError;
                o = e.Message + (te != null && te.Pos >= 0 ? " @" + te.Pos : "");
            }
            Match m = Regex.Match(name, @"^(.*?)\.((?:min\.)?[a-z]+)$");
            string expFile = Path.Combine(dir, m.Groups[1].Value + ".expected." + m.Groups[2].Value);
            string exp = Norm(ReadUtf8(expFile));
            if (exp == o) { p++; continue; }
            f++;
            string[] a = exp.Split('\n'), b = o.Split('\n');
            int k = 0; while (k < a.Length && k < b.Length && a[k] == b[k]) k++;
            Console.WriteLine("FAIL " + name + " (" + (k + 1) + "번째 줄부터 다름)");
            Console.WriteLine("  기대: " + Show(string.Join("\n", a.Skip(k).Take(3))));
            Console.WriteLine("  결과: " + Show(string.Join("\n", b.Skip(k).Take(3))));
        }
        Console.WriteLine("[tests\\format] " + p + " 통과, " + f + " 실패");
        pass += p; fail += f;
    }

    // ---------- b) 차등 테스트 ----------
    static string RowsEnc(IList<List<string>> rows)
    {
        return string.Join("\u0002", rows.Select(r => string.Join("\u0001", new[] { r.Count.ToString() }.Concat(r))));
    }
    static List<List<string>> RowsDec(string s)
    {
        var rows = new List<List<string>>();
        if (s.Length == 0) return rows;
        foreach (string r in s.Split('\u0002')) rows.Add(r.Split('\u0001').Skip(1).ToList());
        return rows;
    }
    static string Call(string fn, string[] a)
    {
        switch (fn)
        {
            case "sql": return Fmt.SqlFormat(a[0]);
            case "xml":
                {
                    TextError ve = Fmt.XmlValidate(a[0]);
                    string r;
                    try { r = Fmt.XmlFormat(a[0], a[1]); }
                    catch (TextError e) { if (ve == null || ve.Message != e.Message || ve.Pos != e.Pos) throw new Exception("XmlValidate 가 XmlFormat 과 달라요"); throw; }
                    if (ve != null) throw new Exception("XmlValidate 가 XmlFormat 과 달라요");
                    return r;
                }
            case "xmlmin": return Fmt.XmlMinify(a[0]);
            case "abap":
                {
                    string r = Fmt.AbapFormat(a[0]);
                    string[] ls = Fmt.AbapFormatLines(a[0]);
                    if (ls.Length != a[0].Split('\n').Length || string.Join("\n", ls) != r) throw new Exception("AbapFormatLines 가 AbapFormat 과 달라요");
                    return r;
                }
            case "conv": return Converters.All[a[0]](a[1]);
            case "outline":
                {
                    List<OutlineItem> items = OutlineTools.Outline(a[0], a[1]);
                    if (items == null) return null;
                    return string.Join("\u0002", items.Select(it => it.Line + "\u0001" + it.Kind + "\u0001" + it.Name + "\u0001" + it.Indent));
                }
            case "block":
                {
                    int col; string missing;
                    int l = OutlineTools.MatchBlock(a[0], int.Parse(a[1]), out col, out missing);
                    if (l >= 0) return "at:" + l + ":" + col;
                    return missing == null ? "none" : "toast:짝이 되는 " + missing + "를 찾지 못했어요";
                }
            case "diff":
                {
                    DiffResult r = DiffTools.Compare(a[0], a[1], a[2] == "1");
                    return string.Join(";", r.Rows.Select(x => x.Type + "," + x.L + "," + x.R + "," + x.P + "," + x.EndL + "," + x.EndR)) + "|" + string.Join(",", r.Blocks) + "|" + r.Added + "," + r.Deleted + "," + r.Changed + "," + (r.Rough ? 1 : 0);
                }
            case "inline": return string.Join(",", DiffTools.InlineDiff(a[0], a[1]));
            case "csvparse": return RowsEnc(CsvText.Parse(a[0], a[1]));
            case "csvser": return CsvText.Serialize(RowsDec(a[0]), a[1]);
            case "delim": return CsvText.DetectDelim(a[0], a[1]);
            case "upper": return Js.ToUpper(a[0]);
            case "lower": return Js.ToLower(a[0]);
            case "trim": return Js.Trim(a[0]);
            case "coll": return Math.Sign(JsonTools.KoCollator.Instance.Compare(a[0], a[1])).ToString();
        }
        throw new Exception("모르는 함수: " + fn);
    }
    static void Differential(string file)
    {
        int posChecked = 0, posDiff = 0;
        foreach (string line in File.ReadLines(file, new UTF8Encoding(false)))
        {
            if (line.Length == 0) continue;
            string[] f = line.Split('\t');
            string fn = Dec(f[0]); int argc = int.Parse(f[1]);
            var a = new string[argc];
            for (int i = 0; i < argc; i++) a[i] = Dec(f[2 + i]);
            string status = f[2 + argc], want = Dec(f[3 + argc]);
            string key = fn == "conv" ? "conv:" + a[0] : fn;

            if (fn == "jfmt" || fn == "jmin" || fn == "jsort" || fn == "jval")
            {
                JsonResult r = fn == "jfmt" ? JsonTools.Format(a[0], a[1]) : fn == "jmin" ? JsonTools.Minify(a[0]) : fn == "jsort" ? JsonTools.SortKeys(a[0], a[1]) : JsonTools.Validate(a[0]);
                bool ok;
                if (status == "jerr")
                {
                    ok = !r.Ok && !string.IsNullOrEmpty(r.Message) && r.Pos >= 0 && r.Pos <= a[0].Length;
                    int wp = int.Parse(want);
                    if (ok && wp >= 0) { posChecked++; if (wp != r.Pos) { posDiff++; ok = false; } }
                    Count(key, ok);
                    if (!ok) Report(key, a, "오류 @" + want, r.Ok ? "정상: " + r.Text : "오류 @" + r.Pos + " " + r.Message);
                }
                else
                {
                    ok = r.Ok && (fn == "jval" || r.Text == want);
                    Count(key, ok);
                    if (!ok) Report(key, a, want, r.Ok ? r.Text : "오류 @" + r.Pos + " " + r.Message);
                }
                continue;
            }

            string got; string gotStatus = "ok";
            try { got = Call(fn, a); if (got == null) { gotStatus = "null"; got = ""; } }
            catch (FormatException e)
            {
                var te = e as TextError;
                gotStatus = "err"; got = e.Message + (te != null && te.Pos >= 0 && fn != "conv" ? " @" + te.Pos : "");
            }
            bool same;
            if (status == "errany") same = gotStatus == "err";
            else same = gotStatus == status && got == want;
            Count(key, same);
            if (!same) Report(key, a, status + ": " + want, gotStatus + ": " + got);
        }
        notes.Add("JSON 오류 위치: V8 이 위치를 알려 준 " + posChecked + "건 중 " + (posChecked - posDiff) + "건이 같은 위치");
    }

    // ---------- c) htmlUnesc (브라우저 기준) ----------
    static uint Fnv(string s)
    {
        uint h = 2166136261;
        foreach (char c in s) { h ^= (uint)(c & 0xFF); h *= 16777619; h ^= (uint)(c >> 8); h *= 16777619; }
        return h;
    }
    static void HtmlFixture(string file)
    {
        foreach (string line in File.ReadLines(file, new UTF8Encoding(false)))
        {
            if (line.Length == 0 || line.StartsWith("# ", StringComparison.Ordinal)) continue;
            string[] f = line.Split('\t');
            string input = Dec(f[0]);
            string got = Converters.HtmlUnesc(input);
            bool ok = Fnv(got).ToString("x8") == f[1];
            Count("conv:htmlUnesc", ok);
            if (!ok) Report("conv:htmlUnesc", new[] { input }, "해시 " + f[1], got);
        }
    }

    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length < 2) { Console.WriteLine("사용법: TextToolsTest.exe <tests\\format 폴더> <expected.txt> [htmlunesc-browser.txt]"); return 2; }
        FormatCases(args[0]);
        Differential(args[1]);
        if (args.Length > 2 && File.Exists(args[2])) HtmlFixture(args[2]);
        Console.WriteLine("[차등 테스트]");
        foreach (var p in byFn.OrderBy(x => x.Key, StringComparer.Ordinal))
            Console.WriteLine("  " + p.Key.PadRight(16) + p.Value[0] + " 통과" + (p.Value[1] > 0 ? ", " + p.Value[1] + " 실패" : ""));
        foreach (string n in notes) Console.WriteLine("  " + n);
        Console.WriteLine("합계: " + pass + " 통과, " + fail + " 실패");
        return fail > 0 ? 1 : 0;
    }
}
