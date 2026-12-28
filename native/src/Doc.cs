// 문서(탭) 하나와 파일 읽기·쓰기(인코딩)
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using ScintillaNET;

public class Doc
{
    public int Id;
    public string Path;                 // 파일 경로. 새 문서는 null
    public string Name = "";            // 탭에 보이는 이름
    public string Enc = "utf-8";        // utf-8, utf-8-bom, euc-kr, utf-16le, utf-16be
    public bool Lossy;                  // 열 때 읽을 수 없는 바이트가 있었다 (저장하면 그 부분이 원래대로 돌아오지 않는다)
    public string Eol = "\r\n";
    public string Lang = "text";
    public long Mtime;                  // 마지막으로 읽거나 쓴 때의 파일 수정 시각
    public Scintilla Sci;               // 처음 볼 때 만든다 (탭이 많아도 시작이 빠르게)
    public string PendingText = "";     // 아직 편집기에 올리지 않은 내용
    public int PendCaret = -1, PendAnchor = -1, PendFirst = -1;
    public List<int> PendBookmarks;
    public bool ForceDirty;             // 복원한 저장 전 내용처럼, 편집기 기준으로는 안 바뀌었어도 저장이 필요한 상태
    public bool SnapDirty;              // 임시 저장 뒤에 바뀜
    public bool Missing;                // 파일이 지워졌다고 이미 알림
    public CsvGrid Grid;                // CSV 표 편집 중이면
    public bool GridOn;
    public bool GridTouched;            // 표에서 고친 것이 아직 편집기 글에 반영되지 않았다
    public string GridBase;             // 표를 켰을 때(또는 마지막으로 반영했을 때) 표의 글. 이것과 같으면 고친 게 없는 것
    public string TextCache;            // 찾기용. 글이 바뀌면 비운다
    public int FoldStamp;               // 접기 수준을 마지막으로 계산한 때의 변경 번호
    public int ChangeStamp;

    public bool Dirty
    {
        get { return ForceDirty || (Sci != null && Sci.Modified) || (GridOn && Grid != null && (GridTouched || Grid.IsEditing)); }
    }

    public string Text
    {
        get
        {
            // 표 편집 중: 표를 건드리지 않았으면 편집기 글 그대로. 건드렸으면 표의 글(치고 있는 칸 포함)을 문서의 줄바꿈으로.
            // 여기서 칸 편집을 끝내면 안 된다: 1초마다 도는 임시 저장이 치고 있는 글자를 끊는다.
            if (GridOn && Grid != null && (GridTouched || Grid.IsEditing)) return FileIO.NormalizeEol(Grid.PeekText(), Eol);
            if (Sci == null) return PendingText;
            if (TextCache == null) TextCache = Sci.Text;
            return TextCache;
        }
    }

    public string Title { get { return Path != null ? System.IO.Path.GetFileName(Path) : Name; } }
    public string FullPath { get { return Path ?? Name; } }
}

public static class FileIO
{
    static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

    public static string Decode(byte[] b, out string enc) { bool lossy; return Decode(b, out enc, out lossy); }

    static int CountChar(string s, char c) { int n = 0; for (int i = 0; i < s.Length; i++) if (s[i] == c) n++; return n; }

    // lossy: 그 인코딩으로 읽을 수 없는 바이트가 있어서 � 로 바뀌었다 (그대로 저장하면 원래 바이트가 사라진다)
    public static string Decode(byte[] b, out string enc, out bool lossy)
    {
        lossy = false;
        if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF)
        {
            enc = "utf-8-bom";
            try { return StrictUtf8.GetString(b, 3, b.Length - 3); }
            catch (Exception) { lossy = true; return Encoding.UTF8.GetString(b, 3, b.Length - 3); }
        }
        if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) { enc = "utf-16le"; lossy = b.Length % 2 != 0; return Encoding.Unicode.GetString(b, 2, b.Length - 2); }
        if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) { enc = "utf-16be"; lossy = b.Length % 2 != 0; return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2); }
        try { enc = "utf-8"; return StrictUtf8.GetString(b); }
        catch (Exception) { }
        try { enc = "euc-kr"; return Encoding.GetEncoding(949, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback).GetString(b); }
        catch (Exception) { }
        // 어느 쪽으로도 깨끗하게 읽히지 않는다: 깨지는 글자가 적은 쪽으로 읽고, 깨졌다고 알린다
        lossy = true;
        string u = Encoding.UTF8.GetString(b);
        string k = Encoding.GetEncoding(949, EncoderFallback.ReplacementFallback, new DecoderReplacementFallback("\uFFFD")).GetString(b);
        if (CountChar(u, '\uFFFD') <= CountChar(k, '\uFFFD')) { enc = "utf-8"; return u; }
        enc = "euc-kr"; return k;
    }

    class CountFallback : EncoderFallback
    {
        public int Count;
        public override int MaxCharCount { get { return 1; } }
        public override EncoderFallbackBuffer CreateFallbackBuffer() { return new Buf(this); }
        class Buf : EncoderFallbackBuffer
        {
            CountFallback owner; int left;
            public Buf(CountFallback o) { owner = o; }
            public override bool Fallback(char charUnknown, int index)
            {
                if (char.IsLowSurrogate(charUnknown)) return false;      // 이모지 같은 두 칸짜리 글자는 앞쪽에서 한 번만 센다
                owner.Count++; left = 1; return true;
            }
            public override bool Fallback(char hi, char lo, int index) { owner.Count++; left = 1; return true; }
            public override char GetNextChar() { if (left > 0) { left--; return '?'; } return '\0'; }
            public override bool MovePrevious() { return false; }
            public override int Remaining { get { return left; } }
        }
    }

    // bad: 그 인코딩으로 쓸 수 없어 ? 로 바뀐 글자 수
    public static byte[] Encode(string text, string enc, out int bad)
    {
        bad = 0;
        if (enc == "utf-8") return new UTF8Encoding(false).GetBytes(text);
        if (enc == "utf-8-bom")
        {
            byte[] u = new UTF8Encoding(false).GetBytes(text), o = new byte[u.Length + 3];
            o[0] = 0xEF; o[1] = 0xBB; o[2] = 0xBF;
            Buffer.BlockCopy(u, 0, o, 3, u.Length);
            return o;
        }
        if (enc == "utf-16le")
        {
            byte[] u = Encoding.Unicode.GetBytes(text), o = new byte[u.Length + 2];
            o[0] = 0xFF; o[1] = 0xFE;
            Buffer.BlockCopy(u, 0, o, 2, u.Length);
            return o;
        }
        if (enc == "utf-16be")
        {
            byte[] u = Encoding.BigEndianUnicode.GetBytes(text), o = new byte[u.Length + 2];
            o[0] = 0xFE; o[1] = 0xFF;
            Buffer.BlockCopy(u, 0, o, 2, u.Length);
            return o;
        }
        CountFallback fb = new CountFallback();
        Encoding e = Encoding.GetEncoding(949, fb, DecoderFallback.ReplacementFallback);
        // 한 번에 바꾼다: GetBytes(string) 은 길이를 재느라 한 번 더 돌아서 못 쓰는 글자를 두 번 센다
        char[] chars = text.ToCharArray();
        byte[] buf = new byte[e.GetMaxByteCount(chars.Length)];
        int n = e.GetEncoder().GetBytes(chars, 0, chars.Length, buf, 0, true);
        Array.Resize(ref buf, n);
        bad = fb.Count;
        return buf;
    }

    public static string DetectEol(string text)
    {
        int i = text.IndexOf('\n');
        if (i < 0) return text.IndexOf('\r') >= 0 ? "\r\n" : "\r\n";
        return i > 0 && text[i - 1] == '\r' ? "\r\n" : "\n";
    }

    // 줄 끝을 하나로 맞춘다
    public static string NormalizeEol(string text, string eol)
    {
        if (text.IndexOf('\r') < 0) return eol == "\n" ? text : text.Replace("\n", "\r\n");
        StringBuilder sb = new StringBuilder(text.Length + 16);
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '\r') { sb.Append(eol); if (i + 1 < text.Length && text[i + 1] == '\n') i++; }
            else if (c == '\n') sb.Append(eol);
            else sb.Append(c);
        }
        return sb.ToString();
    }

    public static readonly System.Text.RegularExpressions.Regex BinExt = new System.Text.RegularExpressions.Regex(
        @"\.(exe|dll|bin|obj|pdb|png|jpe?g|gif|bmp|ico|webp|zip|7z|rar|gz|tar|pdf|docx?|xlsx?|pptx?|mp3|mp4|avi|mov|wav|ttf|otf|woff2?|class|jar|pyc|so|dylib|iso|msi|dat|hwp|hwpx|psd|ai|lnk)$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
}
