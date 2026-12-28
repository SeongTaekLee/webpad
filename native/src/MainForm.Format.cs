// 자동 포맷(ABAP·SQL·XML), JSON 도구, 변환, 구조 목록, ABAP 블록 짝
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using ScintillaNET;

public partial class MainForm
{
    string FmtIndent() { return S.spaces ? new string(' ', S.tab) : "  "; }

    void BuildFormatCommands()
    {
        Cmds["autoFormat"] = AutoFormat;
        Cmds["fmtAbap"] = delegate { ApplyFormat("abap"); }; Cmds["fmtSql"] = delegate { ApplyFormat("sql"); };
        Cmds["fmtXml"] = delegate { ApplyFormat("xml"); }; Cmds["xmlMinify"] = delegate { ApplyFormat("xmlmin"); }; Cmds["xmlValidate"] = delegate { ApplyFormat("xmlcheck"); };
        Cmds["jsonFormat"] = delegate { JsonApply("format"); }; Cmds["jsonMinify"] = delegate { JsonApply("minify"); };
        Cmds["jsonSort"] = delegate { JsonApply("sort"); }; Cmds["jsonValidate"] = delegate { JsonApply("validate"); };
        foreach (string k in Converters.All.Keys.ToList())
        {
            Func<string, string> fn = Converters.All[k];
            Cmds[k] = delegate { ConvertSel(fn); };
        }
    }

    // 편집기 위치 <-> \n 으로 맞춘 글의 위치
    static int ToLfPos(Doc d, int real) { return d.Eol == "\n" ? real : real - d.Sci.LineFromPosition(real); }
    static string LfText(Doc d) { return d.Eol == "\n" ? d.Text : d.Text.Replace("\r\n", "\n"); }
    static int FromLfPos(Doc d, string lf, int pos)
    {
        if (d.Eol == "\n") return pos;
        int n = 0;
        for (int i = 0; i < pos && i < lf.Length; i++) if (lf[i] == '\n') n++;
        return pos + n;
    }

    Doc FmtDoc()
    {
        Doc d = Active;
        if (d == null) return null;
        if (diffView != null) CloseCompare();
        if (d.GridOn) ToggleGrid();
        if (d.Sci == null) return null;
        // 블록(여러 곳) 선택은 첫 선택만 남긴다
        if (d.Sci.Selections.Count > 1) d.Sci.SetSelection(d.Sci.Selections[0].Caret, d.Sci.Selections[0].Anchor);
        return d;
    }

    // 포맷 적용: 선택이 있으면 선택한 부분(ABAP 은 줄 단위)만, 없으면 문서 전체
    public void ApplyFormat(string kind)
    {
        Doc d = FmtDoc();
        if (d == null) return;
        Scintilla s = d.Sci;
        int a = s.SelectionStart, b = s.SelectionEnd;
        bool whole = a == b;
        int rs = 0, re = s.TextLength;      // 바꿀 범위 (편집기 위치)
        string src, res;
        string lf = LfText(d);
        try
        {
            if (kind == "abap")
            {
                string[] all = Fmt.AbapFormatLines(lf);
                if (whole) { src = lf; res = string.Join("\n", all); }
                else
                {
                    int l0 = s.LineFromPosition(a), l1 = s.LineFromPosition(Math.Max(a, b - 1));
                    rs = s.Lines[l0].Position; re = LineEndNoEol(s, l1);
                    src = s.GetTextRange(rs, re - rs).Replace("\r\n", "\n");
                    res = string.Join("\n", all, l0, Math.Min(l1, all.Length - 1) - l0 + 1);
                }
            }
            else
            {
                if (!whole) { rs = a; re = b; }
                src = whole ? lf : s.GetTextRange(a, b - a).Replace("\r\n", "\n");
                if (Js.IsBlank(src)) { Toast("정리할 내용이 없어요"); return; }
                if (kind == "sql") res = Fmt.SqlFormat(src);
                else if (kind == "xml") res = Fmt.XmlFormat(src, FmtIndent());
                else if (kind == "xmlmin") res = Fmt.XmlMinify(src);
                else { Fmt.XmlFormat(src, FmtIndent()); Toast("올바른 XML이에요 ✓"); return; }
            }
        }
        catch (TextError err)
        {
            string part = whole || kind == "abap" ? lf : s.GetTextRange(a, b - a).Replace("\r\n", "\n");
            int p = (kind == "abap" ? 0 : rs) + FromLfPos(d, part, Math.Max(0, err.Pos));
            if (err.Pos >= 0) { p = Math.Min(p, s.TextLength); s.GotoPosition(p); s.ScrollCaret(); }
            Toast("정리하지 못했어요: " + err.Message, true);
            return;
        }
        catch (Exception err) { Toast("정리하지 못했어요: " + err.Message, true); return; }
        if (res == src) { Toast("이미 정리된 상태예요"); return; }
        int first = s.FirstVisibleLine;
        string put = FileIO.NormalizeEol(res, d.Eol);
        if (whole) { ReplaceAllText(s, put); s.GotoPosition(Math.Min(a, s.TextLength)); }
        else { s.SetTargetRange(rs, re); s.ReplaceTarget(put); s.SetSel(rs, rs + put.Length); }
        s.FirstVisibleLine = first;
        string nm = kind == "abap" ? "ABAP" : kind == "sql" ? "SQL" : "XML";
        Toast(nm + (kind == "xmlmin" ? "을 한 줄로 압축했어요" : "을 정리했어요") + (whole ? "" : " (선택한 부분)"));
    }

    void AutoFormat()
    {
        Doc d = Active;
        if (d == null) return;
        string l = d.Lang, t = d.Text;
        if (l == "abap") { ApplyFormat("abap"); return; }
        if (l == "sql") { ApplyFormat("sql"); return; }
        if (l == "json") { JsonApply("format"); return; }
        if (l == "html")
        {
            string ts = Js.TrimStart(t);
            if (Regex.IsMatch(ts, @"^<\?xml|^<[A-Za-z]") && !Regex.IsMatch(ts, @"^<!doctype html|^<html", RegexOptions.IgnoreCase)) ApplyFormat("xml");
            else Toast("HTML 은 자동 포맷을 지원하지 않아요 (XML 만)");
            return;
        }
        // 문법을 안 골랐으면 내용으로 짐작
        string head = (t.Length > 2000 ? t.Substring(0, 2000) : t).Replace("\r\n", "\n");
        if (Regex.IsMatch(head, @"^\s*<\?xml|^\s*<[A-Za-z][\w:-]*[\s>]")) { ApplyFormat("xml"); return; }
        if (Regex.IsMatch(head, @"^\s*[\[{]")) { JsonApply("format"); return; }
        if (Regex.IsMatch(head, @"^\s*(select|insert|update|delete|with|merge)\b", RegexOptions.IgnoreCase) && !Regex.IsMatch(head, @"\bendselect\b|\.\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline)) { ApplyFormat("sql"); return; }
        if (Regex.IsMatch(head, @"^\s*(report|program|function|class|method|form|data|types|start-of-selection|\*)", RegexOptions.IgnoreCase | RegexOptions.Multiline)) { ApplyFormat("abap"); return; }
        Toast("자동 포맷은 ABAP, SQL, XML, JSON 에서 돼요. 상태 표시줄에서 문법을 고르거나 정리 메뉴에서 직접 고르세요");
    }

    public void JsonApply(string kind)
    {
        Doc d = FmtDoc();
        if (d == null) return;
        Scintilla s = d.Sci;
        int a = s.SelectionStart, b = s.SelectionEnd;
        bool whole = a == b;
        if (whole) { a = 0; b = s.TextLength; }
        string src = s.GetTextRange(a, b - a).Replace("\r\n", "\n");
        if (Js.IsBlank(src)) { Toast("정리할 JSON이 없어요"); return; }
        string ind = FmtIndent();
        JsonResult r = kind == "validate" ? JsonTools.Validate(src) : kind == "minify" ? JsonTools.Minify(src) : kind == "sort" ? JsonTools.SortKeys(src, ind) : JsonTools.Format(src, ind);
        if (!r.Ok)
        {
            if (r.Pos >= 0)
            {
                int abs = Math.Min(a + FromLfPos(d, src, r.Pos), s.TextLength);
                int ln = s.LineFromPosition(abs), col = abs - s.Lines[ln].Position + 1;
                s.Lines[ln].EnsureVisible();
                s.SetSel(abs, Math.Min(abs + 1, LineEndNoEol(s, ln)));
                s.ScrollCaret(); s.Focus();
                Toast("JSON 오류 — 줄 " + (ln + 1) + ", 칸 " + col + "\n" + r.Message, true);
            }
            else Toast("JSON 오류 — " + r.Message, true);
            return;
        }
        if (kind == "validate") { Toast("올바른 JSON이에요 ✓"); return; }
        string put = FileIO.NormalizeEol(r.Text, d.Eol);
        if (whole)
        {
            if (put != s.Text) ReplaceAllText(s, put);
            s.GotoPosition(0);
            s.FirstVisibleLine = 0;
            if (d.Lang == "text") SetLang(d, "json");
        }
        else if (put != s.GetTextRange(a, b - a)) { s.SetTargetRange(a, b); s.ReplaceTarget(put); s.SetSel(a, a + put.Length); }
    }

    void ConvertSel(Func<string, string> fn)
    {
        Doc d = Active;
        if (d == null || d.GridOn || d.Sci == null) return;
        Scintilla s = d.Sci;
        bool any = s.Selections.Cast<Selection>().Any(x => x.End > x.Start);
        if (!any && s.TextLength == 0) { Toast("변환할 내용이 없어요"); return; }
        string err = null; bool changed = false;
        bool ok = TransformSelection(d, delegate(string x)
        {
            try { string o = fn(x.Replace("\r\n", "\n")); if (o != x.Replace("\r\n", "\n")) changed = true; return o; }
            catch (Exception e) { err = e.Message; return null; }
        });
        if (err != null) { Toast("변환하지 못했어요: " + err, true); return; }
        if (!ok || !changed) Toast("바뀐 게 없어요");
    }

    // ---------- 구조 목록 ----------
    string OutlineLang(Doc d)
    {
        LangDef def = Langs.Get(d.Lang);
        if (def.IsUserDefined) return def.CommentAtColumnZero || def.IgnoreCase ? "abap" : "clike";
        return d.Lang;
    }

    void OutlineCmd()
    {
        Doc d = Active;
        if (d == null || d.GridOn || d.Sci == null) return;
        List<OutlineItem> items = OutlineTools.Outline(OutlineLang(d), LfText(d));
        if (items == null) { Toast("이 문법(" + Langs.Get(d.Lang).Name + ")은 구조 목록을 만들 수 없어요. 아래 상태 표시줄에서 문법을 골라 보세요"); return; }
        if (items.Count == 0) { Toast("함수·메서드·클래스 정의를 찾지 못했어요"); return; }
        int cur = d.Sci.CurrentLine, sel = 0;
        for (int i = 0; i < items.Count; i++) if (items[i].Line <= cur) sel = i;
        List<string> rows = items.Select(it => (it.Line + 1).ToString().PadLeft(6) + "  " + new string(' ', Math.Min(it.Indent, 32)) + it.Kind + " " + it.Name).ToList();
        int pick = Dialogs.Pick(this, "구조 목록 · " + items.Count.ToString("N0") + "개", rows, sel);
        if (pick < 0) return;
        Scintilla s = d.Sci;
        int ln = Math.Min(items[pick].Line, s.Lines.Count - 1);
        string t = s.Lines[ln].Text;
        int ind = t.Length - t.TrimStart(' ', '\t').Length;
        GotoLine(d, ln, ind);
        s.FirstVisibleLine = Math.Max(0, s.Lines[ln].DisplayIndex - s.LinesOnScreen / 4);
    }

    // ABAP: IF↔ENDIF 처럼 블록의 짝으로 이동. 블록 줄이 아니면 false (괄호 짝으로 넘어간다)
    bool BlockMatch(Doc d)
    {
        if (OutlineLang(d) != "abap") return false;
        Scintilla s = d.Sci;
        int col; string missing;
        int ln = OutlineTools.MatchBlock(LfText(d), s.CurrentLine, out col, out missing);
        if (ln < 0)
        {
            if (missing == null) return false;
            Toast("짝이 되는 " + missing + "를 찾지 못했어요");
            return true;
        }
        GotoLine(d, ln, col);
        return true;
    }
}
