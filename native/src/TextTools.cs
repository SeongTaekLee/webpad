// WebPad 네이티브: index.html 의 순수 글자 처리 함수들을 C# 으로 옮긴 것.
// (자동 포맷 ABAP·SQL·XML, JSON 도구, 변환 도구, 구조 목록, 블록 짝, 두 탭 비교, CSV)
// 원본 JS 와 글자 하나까지 같은 결과를 내는 것이 목표다. 검증: native\tests\run-texttools.cmd
// C# 5 (csc v4.0.30319) 로 컴파일한다. System.dll / System.Core.dll 만 쓴다.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>JS 가 { message, pos } 로 던지던 오류. Pos 는 입력 글자 위치(없으면 -1).</summary>
public class TextError : FormatException
{
    public int Pos;
    public TextError(string message, int pos) : base(message) { Pos = pos; }
}

// ================= JS 문자열 동작 흉내 =================
public static class Js
{
    /// <summary>JS 정규식 \s / String.prototype.trim 이 공백으로 보는 글자.</summary>
    public static bool IsWs(char c)
    {
        switch (c)
        {
            case '\t': case '\n': case '\v': case '\f': case '\r': case ' ':
            case '\u00a0': case '\u1680': case '\u2028': case '\u2029': case '\u202f': case '\u205f': case '\u3000': case '\ufeff':
                return true;
        }
        return c >= '\u2000' && c <= '\u200a';
    }
    public static string Trim(string s)
    {
        int a = 0, b = s.Length;
        while (a < b && IsWs(s[a])) a++;
        while (b > a && IsWs(s[b - 1])) b--;
        return (a == 0 && b == s.Length) ? s : s.Substring(a, b - a);
    }
    public static string TrimEnd(string s)
    {
        int b = s.Length;
        while (b > 0 && IsWs(s[b - 1])) b--;
        return b == s.Length ? s : s.Substring(0, b);
    }
    public static string TrimStart(string s)
    {
        int a = 0;
        while (a < s.Length && IsWs(s[a])) a++;
        return a == 0 ? s : s.Substring(a);
    }
    public static bool IsBlank(string s)
    {
        for (int i = 0; i < s.Length; i++) if (!IsWs(s[i])) return false;
        return true;
    }
    public static string Rep(string s, int n)
    {
        if (n <= 0 || s.Length == 0) return "";
        if (s.Length == 1) return new string(s[0], n);
        var sb = new StringBuilder(s.Length * n);
        for (int i = 0; i < n; i++) sb.Append(s);
        return sb.ToString();
    }
    public static string Spaces(int n) { return n <= 0 ? "" : new string(' ', n); }

    // .NET 의 ToUpperInvariant/ToLowerInvariant 와 JS toUpperCase/toLowerCase 가 다른 글자 (BMP). "원본4자리 + 결과(4자리씩)"
    const string UPPER_DIFF = "00b5039c 00df00530053 01310049 014902bc004e 017f0053 019ba7dc 01c501c4 01c801c7 01cb01ca 01f0004a030c 01f201f1 023f2c7e 02402c7f 02522c70 025ca7ab 0261a7ac 0264a7cb 0265a78d 0266a7aa 026aa7ae 026ca7ad 0282a7c5 0287a7b1 029da7b2 029ea7b0 03450399 0390039903080301 03b003a503080301 03c203a3 03d00392 03d10398 03d503a6 03d603a0 03f0039a 03f103a1 03f3037f 03f50395 05250524 05270526 05290528 052b052a 052d052c 052f052e 058705350552 10d01c90 10d11c91 10d21c92 10d31c93 10d41c94 10d51c95 10d61c96 10d71c97 10d81c98 10d91c99 10da1c9a 10db1c9b 10dc1c9c 10dd1c9d 10de1c9e 10df1c9f 10e01ca0 10e11ca1 10e21ca2 10e31ca3 10e41ca4 10e51ca5 10e61ca6 10e71ca7 10e81ca8 10e91ca9 10ea1caa 10eb1cab 10ec1cac 10ed1cad 10ee1cae 10ef1caf 10f01cb0 10f11cb1 10f21cb2 10f31cb3 10f41cb4 10f51cb5 10f61cb6 10f71cb7 10f81cb8 10f91cb9 10fa1cba 10fd1cbd 10fe1cbe 10ff1cbf 13f813f0 13f913f1 13fa13f2 13fb13f3 13fc13f4 13fd13f5 1c800412 1c810414 1c82041e 1c830421 1c840422 1c850422 1c86042a 1c870462 1c88a64a 1c8a1c89 1d8ea7c6 1e9600480331 1e9700540308 1e980057030a 1e990059030a 1e9a004102be 1e9b1e60 1f5003a50313 1f5203a503130300 1f5403a503130301 1f5603a503130342 1f801f080399 1f811f090399 1f821f0a0399 1f831f0b0399 1f841f0c0399 1f851f0d0399 1f861f0e0399 1f871f0f0399 1f881f080399 1f891f090399 1f8a1f0a0399 1f8b1f0b0399 1f8c1f0c0399 1f8d1f0d0399 1f8e1f0e0399 1f8f1f0f0399 1f901f280399 1f911f290399 1f921f2a0399 1f931f2b0399 1f941f2c0399 1f951f2d0399 1f961f2e0399 1f971f2f0399 1f981f280399 1f991f290399 1f9a1f2a0399 1f9b1f2b0399 1f9c1f2c0399 1f9d1f2d0399 1f9e1f2e0399 1f9f1f2f0399 1fa01f680399 1fa11f690399 1fa21f6a0399 1fa31f6b0399 1fa41f6c0399 1fa51f6d0399 1fa61f6e0399 1fa71f6f0399 1fa81f680399 1fa91f690399 1faa1f6a0399 1fab1f6b0399 1fac1f6c0399 1fad1f6d0399 1fae1f6e0399 1faf1f6f0399 1fb21fba0399 1fb303910399 1fb403860399 1fb603910342 1fb7039103420399 1fbc03910399 1fbe0399 1fc21fca0399 1fc303970399 1fc403890399 1fc603970342 1fc7039703420399 1fcc03970399 1fd2039903080300 1fd3039903080301 1fd603990342 1fd7039903080342 1fe203a503080300 1fe303a503080301 1fe403a10313 1fe603a50342 1fe703a503080342 1ff21ffa0399 1ff303a90399 1ff4038f0399 1ff603a90342 1ff703a903420399 1ffc03a90399 2c5f2c2f 2cec2ceb 2cee2ced 2cf32cf2 2d2710c7 2d2d10cd a661a660 a699a698 a69ba69a a791a790 a793a792 a794a7c4 a797a796 a799a798 a79ba79a a79da79c a79fa79e a7a1a7a0 a7a3a7a2 a7a5a7a4 a7a7a7a6 a7a9a7a8 a7b5a7b4 a7b7a7b6 a7b9a7b8 a7bba7ba a7bda7bc a7bfa7be a7c1a7c0 a7c3a7c2 a7c8a7c7 a7caa7c9 a7cda7cc a7d1a7d0 a7d7a7d6 a7d9a7d8 a7dba7da a7f6a7f5 ab53a7b3 ab7013a0 ab7113a1 ab7213a2 ab7313a3 ab7413a4 ab7513a5 ab7613a6 ab7713a7 ab7813a8 ab7913a9 ab7a13aa ab7b13ab ab7c13ac ab7d13ad ab7e13ae ab7f13af ab8013b0 ab8113b1 ab8213b2 ab8313b3 ab8413b4 ab8513b5 ab8613b6 ab8713b7 ab8813b8 ab8913b9 ab8a13ba ab8b13bb ab8c13bc ab8d13bd ab8e13be ab8f13bf ab9013c0 ab9113c1 ab9213c2 ab9313c3 ab9413c4 ab9513c5 ab9613c6 ab9713c7 ab9813c8 ab9913c9 ab9a13ca ab9b13cb ab9c13cc ab9d13cd ab9e13ce ab9f13cf aba013d0 aba113d1 aba213d2 aba313d3 aba413d4 aba513d5 aba613d6 " +
        "aba713d7 aba813d8 aba913d9 abaa13da abab13db abac13dc abad13dd abae13de abaf13df abb013e0 abb113e1 abb213e2 abb313e3 abb413e4 abb513e5 abb613e6 abb713e7 abb813e8 abb913e9 abba13ea abbb13eb abbc13ec abbd13ed abbe13ee abbf13ef fb0000460046 fb0100460049 fb020046004c fb03004600460049 fb0400460046004c fb0500530054 fb0600530054 fb1305440546 fb1405440535 fb150544053b fb16054e0546 fb170544053d";
    const string LOWER_DIFF = "013000690307 01c501c6 01c801c9 01cb01cc 01f201f3 037f03f3 03f403b8 05240525 05260527 05280529 052a052b 052c052d 052e052f 10c72d27 10cd2d2d 13a0ab70 13a1ab71 13a2ab72 13a3ab73 13a4ab74 13a5ab75 13a6ab76 13a7ab77 13a8ab78 13a9ab79 13aaab7a 13abab7b 13acab7c 13adab7d 13aeab7e 13afab7f 13b0ab80 13b1ab81 13b2ab82 13b3ab83 13b4ab84 13b5ab85 13b6ab86 13b7ab87 13b8ab88 13b9ab89 13baab8a 13bbab8b 13bcab8c 13bdab8d 13beab8e 13bfab8f 13c0ab90 13c1ab91 13c2ab92 13c3ab93 13c4ab94 13c5ab95 13c6ab96 13c7ab97 13c8ab98 13c9ab99 13caab9a 13cbab9b 13ccab9c 13cdab9d 13ceab9e 13cfab9f 13d0aba0 13d1aba1 13d2aba2 13d3aba3 13d4aba4 13d5aba5 13d6aba6 13d7aba7 13d8aba8 13d9aba9 13daabaa 13dbabab 13dcabac 13ddabad 13deabae 13dfabaf 13e0abb0 13e1abb1 13e2abb2 13e3abb3 13e4abb4 13e5abb5 13e6abb6 13e7abb7 13e8abb8 13e9abb9 13eaabba 13ebabbb 13ecabbc 13edabbd 13eeabbe 13efabbf 13f013f8 13f113f9 13f213fa 13f313fb 13f413fc 13f513fd 1c891c8a 1c9010d0 1c9110d1 1c9210d2 1c9310d3 1c9410d4 1c9510d5 1c9610d6 1c9710d7 1c9810d8 1c9910d9 1c9a10da 1c9b10db 1c9c10dc 1c9d10dd 1c9e10de 1c9f10df 1ca010e0 1ca110e1 1ca210e2 1ca310e3 1ca410e4 1ca510e5 1ca610e6 1ca710e7 1ca810e8 1ca910e9 1caa10ea 1cab10eb 1cac10ec 1cad10ed 1cae10ee 1caf10ef 1cb010f0 1cb110f1 1cb210f2 1cb310f3 1cb410f4 1cb510f5 1cb610f6 1cb710f7 1cb810f8 1cb910f9 1cba10fa 1cbd10fd 1cbe10fe 1cbf10ff 1e9e00df 212603c9 212a006b 212b00e5 2c2f2c5f 2c700252 2c7e023f 2c7f0240 2ceb2cec 2ced2cee 2cf22cf3 a660a661 a698a699 a69aa69b a78d0265 a790a791 a792a793 a796a797 a798a799 a79aa79b a79ca79d a79ea79f a7a0a7a1 a7a2a7a3 a7a4a7a5 a7a6a7a7 a7a8a7a9 a7aa0266 a7ab025c a7ac0261 a7ad026c a7ae026a a7b0029e a7b10287 a7b2029d a7b3ab53 a7b4a7b5 a7b6a7b7 a7b8a7b9 a7baa7bb a7bca7bd a7bea7bf a7c0a7c1 a7c2a7c3 a7c4a794 a7c50282 a7c61d8e a7c7a7c8 a7c9a7ca a7cb0264 a7cca7cd a7d0a7d1 a7d6a7d7 a7d8a7d9 a7daa7db a7dc019b a7f5a7f6";
    static Dictionary<char, string> upMap, lowMap;
    static Dictionary<char, string> LoadCase(string data)
    {
        var d = new Dictionary<char, string>();
        foreach (string e in data.Split(' '))
        {
            if (e.Length < 8) continue;
            var sb = new StringBuilder();
            for (int i = 4; i + 4 <= e.Length; i += 4) sb.Append((char)int.Parse(e.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            d[(char)int.Parse(e.Substring(0, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture)] = sb.ToString();
        }
        return d;
    }
    /// <summary>JS toUpperCase (BMP 글자 기준. ß → SS 같은 여러 글자 변환 포함).</summary>
    public static string ToUpper(string s)
    {
        int i = 0;
        for (; i < s.Length; i++) { char c = s[i]; if (c >= 'a' && c <= 'z' || c >= 0x80) break; }
        if (i == s.Length) return s;
        if (upMap == null) upMap = LoadCase(UPPER_DIFF);
        var sb = new StringBuilder(s.Length + 4);
        string r;
        for (i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c < 0x80) sb.Append(c >= 'a' && c <= 'z' ? (char)(c - 32) : c);
            else if (upMap.TryGetValue(c, out r)) sb.Append(r);
            else sb.Append(char.ToUpperInvariant(c));
        }
        return sb.ToString();
    }
    /// <summary>JS toLowerCase (BMP 글자 기준. 낱말 끝 시그마 규칙은 따르지 않는다).</summary>
    public static string ToLower(string s)
    {
        int i = 0;
        for (; i < s.Length; i++) { char c = s[i]; if (c >= 'A' && c <= 'Z' || c >= 0x80) break; }
        if (i == s.Length) return s;
        if (lowMap == null) lowMap = LoadCase(LOWER_DIFF);
        var sb = new StringBuilder(s.Length + 4);
        string r;
        for (i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c < 0x80) sb.Append(c >= 'A' && c <= 'Z' ? (char)(c + 32) : c);
            else if (lowMap.TryGetValue(c, out r)) sb.Append(r);
            else sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }
    public static bool AsciiEqIgnoreCase(string s, string lowerAscii)
    {
        if (s.Length != lowerAscii.Length) return false;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c >= 'A' && c <= 'Z') c = (char)(c + 32);
            if (c != lowerAscii[i]) return false;
        }
        return true;
    }

    const string WS = @"\t\n\v\f\r \u00a0\u1680\u2000-\u200a\u2028\u2029\u202f\u205f\u3000\ufeff";
    const string WORD = "A-Za-z0-9_";
    const string LT = @"\n\r\u2028\u2029";
    static bool IsLetter(char c) { return c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z'; }
    /// <summary>
    /// JS 정규식 원문을 같은 뜻의 .NET 정규식으로 바꾼다. \s \w \d \b . ^ $ 를 JS 뜻(ASCII 낱말, JS 공백, 줄 끝 글자)으로 풀어 쓴다.
    /// flags: i (대소문자 무시, ASCII 글자를 [aA] 로 풀어 씀), m (여러 줄), I (.NET IgnoreCase 를 그대로 씀: 역참조가 있을 때)
    /// </summary>
    public static Regex Rx(string p, string flags)
    {
        bool ci = flags.IndexOf('i') >= 0, ml = flags.IndexOf('m') >= 0, native = flags.IndexOf('I') >= 0;
        var sb = new StringBuilder();
        bool inClass = false;
        for (int i = 0; i < p.Length; i++)
        {
            char c = p[i];
            if (c == '\\')
            {
                char d = p[++i];
                switch (d)
                {
                    case 's': sb.Append(inClass ? WS : "[" + WS + "]"); break;
                    case 'S': if (inClass) throw new ArgumentException("\\S in class"); sb.Append("[^" + WS + "]"); break;
                    case 'd': sb.Append(inClass ? "0-9" : "[0-9]"); break;
                    case 'D': if (inClass) throw new ArgumentException("\\D in class"); sb.Append("[^0-9]"); break;
                    case 'w':
                        if (inClass) { if (native) throw new ArgumentException("\\w in class with I"); sb.Append(WORD); }
                        else sb.Append(native ? "(?-i:[" + WORD + "])" : "[" + WORD + "]");
                        break;
                    case 'W': if (inClass) throw new ArgumentException("\\W in class"); sb.Append(native ? "(?-i:[^" + WORD + "])" : "[^" + WORD + "]"); break;
                    case 'b':
                        if (inClass) sb.Append("\\x08");
                        else sb.Append((native ? "(?-i:" : "(?:") + "(?<=[" + WORD + "])(?![" + WORD + "])|(?<![" + WORD + "])(?=[" + WORD + "]))");
                        break;
                    case '/': sb.Append('/'); break;
                    case 'u': sb.Append(p, i - 1, 6); i += 4; break;
                    case 'x': sb.Append(p, i - 1, 4); i += 2; break;
                    default: sb.Append('\\').Append(d); break;
                }
                continue;
            }
            if (inClass)
            {
                if (c == ']') { inClass = false; sb.Append(c); continue; }
                if (ci && IsLetter(c))
                {
                    if (i + 2 < p.Length && p[i + 1] == '-' && IsLetter(p[i + 2]))
                    {
                        char e = p[i + 2];
                        sb.Append(char.ToLowerInvariant(c)).Append('-').Append(char.ToLowerInvariant(e)).Append(char.ToUpperInvariant(c)).Append('-').Append(char.ToUpperInvariant(e));
                        i += 2;
                    }
                    else sb.Append(char.ToLowerInvariant(c)).Append(char.ToUpperInvariant(c));
                    continue;
                }
                sb.Append(c);
                continue;
            }
            if (c == '[')
            {
                inClass = true; sb.Append(c);
                if (i + 1 < p.Length && p[i + 1] == '^') { sb.Append('^'); i++; }
                continue;
            }
            if (c == '.') { sb.Append("[^" + LT + "]"); continue; }
            if (c == '$') { sb.Append(ml ? "(?=[" + LT + "]|\\z)" : "\\z"); continue; }
            if (c == '^') { sb.Append(ml ? "(?<=\\A|[" + LT + "])" : "\\A"); continue; }
            if (ci && IsLetter(c)) { sb.Append('[').Append(char.ToLowerInvariant(c)).Append(char.ToUpperInvariant(c)).Append(']'); continue; }
            sb.Append(c);
        }
        return new Regex(sb.ToString(), native ? (RegexOptions.CultureInvariant | RegexOptions.IgnoreCase) : RegexOptions.CultureInvariant);
    }
    public static string[] SplitLines(string s) { return s.Split('\n'); }
}

// ================= 자동 포맷 (ABAP · SQL · XML) =================
public static class Fmt
{
    static HashSet<string> Words(string s)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (string w in s.Split(' ')) if (w.Length > 0) set.Add(w);
        return set;
    }
    // 문법 정의(SPECS)의 키워드 목록 — 포맷터가 쓰는 것만
    const string ABAP_UDL_KW = "abbreviated abs abstract abstractfinal accept accepting according acos actual add add-corresponding additions adjacent after aliases all allocate analyzer and append appending as ascending ascendingdescending asin assign assigning at atan attribute authority-check avg back backgound before begin between biglittle binary bit blank block break-point buffer by bypassing byte bytecharacter ca call case caserespecting casting catch ceil centered chain change changing character check checkbox checkboxsymboliconline class class-data class-events class-methods cleanup clear client clock close cn co code col_background col_heading col_normal col_total collect color column comment commit common communication comparing component components compute concatenate condense constants context contexts continue control controls conversion convert cos cosh count country county cp create cs currency current cursor customer-function data database dataset date deallocate decimals default defaultutf-8non-unicode deferred define defining definition delete deleting demand descending describe destination dialog directory distance distinct divide divide-corresponding do duplicate duplicates during dynamic edit editor-call else elseif encoding end end-of-definition end-of-page end-of-selection end-of_file endat endcase endcatch endchain endclass enddo endexec endform endfunction endian endif ending endinterface endloop endmethod endmodule endon endprovide endselect endtry endwhile entries eq errors event events exception exception-table exceptions exclude excluding exec exit exit-command exp export exporting extended extension extract fetch field field-groups field-symbols fieldsno filter final find first floor for form format forwardbackward found frac frame free friends from fs function function-pool ge get giving group gt handler hashed having header heading help-id hide highlow hold hotspot icon id if ignoring immediately implementation import importing in include increment index index-line inheriting init initial initialization inner innerleft insert instances intensified interface interfaces intervals into intoappending inverted-date is itab join keeping key keys kind language last le leading leave left left-justified leftright leftrightcircular legacy length like line line-count line-selection line-size lines list list-processing load load-of-program local locale log log10 loop lower lt margin mark mask match max maximum memory message message-id messages method methods min mod mode modein modif modifier modify module move move-corresponding multiply multiply-corresponding na ne new new-line new-page next no- no-display no-extension no-gap no-gaps no-headingwith-heading no-scrolling no-scrollingscrolling no-titlewith-title no-zero nodes nodetable non not np ns number object obligatory occurence occurences occurs of off offset on only onoff open option optional or order others outer output-length overlay pack package page pagelast pageof pagepage pages parameter " +
        "parameter-table parameters part perform performing pf-status pfn places pos_high pos_low position positions primary print print-control private process program property protected provide public publicprotectedprivate pushbutton put quickinfo radiobutton raise raising range ranges read receive receiving redefinition ref reference refresh reject renaming replace replacement report reserve reset resolution results return returning right right-justified rollback rows run scan screen screen-group1 screen-group2 screen-group3 screen-group4 screen-group5 screen-input screen-intensified scroll scroll-boundary search section select select-options selection selection-screen selection-set selection-table selections send separated set shared shift sign sin single singledistinct sinh size skip sort sortable space specified split sql sqrt stable stamp standard start start-of-page start-of-selection starting statics step-loop stop strlen structure submit subtract subtract-corresponding suffix sum supply suppress symbols system-exceptions table tablename tables tableview tan tanh task text then time times title titlebar to top-of-page topic trailing transaction transfer transformation translate trunc try type type-pool type-pools typelike types uline union unique unit until up update upper upperlower user-command using value values vary varying version via wait when where while window with work write xstrlen zone";
    const string ABAP_LANG_KW = "abstract add-corresponding adjacent aliases append appending ascending assign assigning authority-check begin between binary break-point by call case casting catch changing check class class-data class-methods cleanup clear close collect commit concatenate condense constants continue corresponding create data define definition delete describe descending do else elseif end end-of-selection endcase endclass enddo endform endfunction endif endinterface endloop endmethod endmodule endselect endtry endwhile entries events exceptions exit exporting field-symbols fields final find for form free from function get group having if implementation import importing in include initial initialization inner insert interface into is join key leave left like lines loop method methods modify module move move-corresponding new not of on open optional or order others outer parameters perform private protected public raise raising range ranges read receiving redefinition refresh replace report return returning rollback select select-options selection-screen set shift single sort sorted split standard start-of-selection statics submit table tables then to transporting try type types unique unassign up update using value when where while with work write";
    const string SQL_LANG_KW = "add all alter and any as asc begin between by case cascade check column commit constraint create cross current database declare default delete desc distinct drop else end except exec execute exists fetch for foreign from full function go grant group having if in index inner insert intersect into is join key left like limit merge not null of offset on or order outer over partition primary procedure references replace return returns revoke right rollback rownum select set table then to top transaction trigger truncate union unique update use using values view when where while with";

    /// <summary>글꼴 두 칸을 차지하는 글자인가 (한글·한자 등)</summary>
    public static bool IsWideCode(int c)
    {
        return (c >= 0x1100 && c <= 0x115F) || (c >= 0x2E80 && c <= 0xA4CF) || (c >= 0xAC00 && c <= 0xD7A3) || (c >= 0xF900 && c <= 0xFAFF) || (c >= 0xFE30 && c <= 0xFE4F) || (c >= 0xFF00 && c <= 0xFF60) || (c >= 0xFFE0 && c <= 0xFFE6);
    }
    public static int DispWidth(string s) { int w = 0; for (int i = 0; i < s.Length; i++) w += IsWideCode(s[i]) ? 2 : 1; return w; }

    // ---------- SQL: 강(river) 정렬 ----------
    const string SQL_EXTRA_KW = "single corresponding fields appending rows up client specified for endselect package size bypass buffer entries " +
        "count sum min max avg coalesce cast substring upper lower trim ltrim rtrim length round nvl ifnull decode partition over row_number rank dense_rank " +
        "natural using exists escape interval date time timestamp char varchar nvarchar integer decimal boolean";
    static HashSet<string> sqlKw;
    static HashSet<string> SqlKw()
    {
        if (sqlKw == null) { var s = Words(SQL_LANG_KW); s.UnionWith(Words(SQL_EXTRA_KW)); sqlKw = s; }
        return sqlKw;
    }
    // JS 는 객체 조회라서 Object.prototype 의 이름(constructor, __proto__)도 참으로 나온다. 그대로 따른다.
    static readonly HashSet<string> SQL_CLAUSE = Words("select from where group order having left right full inner cross join on and or union except intersect insert values update set delete into limit up with for returning constructor __proto__");
    static readonly HashSet<string> SQL_SP_PAREN = Words("in on and or not exists values select from where then else when as by join set having union all is like between into distinct case over any some using with constructor __proto__");

    sealed class SqlTok { public char T; public string V; public int P; }
    sealed class SqlLine { public string T; public string C; public SqlLine(string t, string c) { T = t; C = c; } }

    const string HI = @"\u00C0-\uFFFF";
    static readonly Regex sqlWordRe = new Regex(@"\A[@:]?[A-Za-z_" + HI + @"][A-Za-z0-9_$#" + HI + @"]*(?:(?:\.|~|->|-(?=[A-Za-z_]))(?:[A-Za-z_" + HI + @"][A-Za-z0-9_$#" + HI + @"]*|\*))*", RegexOptions.CultureInvariant);
    static readonly Regex sqlNumRe = new Regex(@"\A[0-9]+(?:\.[0-9]+)?", RegexOptions.CultureInvariant);
    static readonly Regex sqlOpRe = new Regex(@"\A(?:<>|<=|>=|!=|\|\||:=|=>|->)", RegexOptions.CultureInvariant);

    static List<SqlTok> SqlTokens(string src)
    {
        var toks = new List<SqlTok>();
        int i = 0, n = src.Length;
        Match m;
        while (i < n)
        {
            char c = src[i];
            if (c == '\n') { toks.Add(new SqlTok { T = 'N', P = i }); i++; continue; }
            if (c == ' ' || c == '\t' || c == '\r') { i++; continue; }
            if (c == '-' && i + 1 < n && src[i + 1] == '-')
            {
                int e = src.IndexOf('\n', i); if (e < 0) e = n;
                toks.Add(new SqlTok { T = 'L', V = Js.TrimEnd(src.Substring(i, e - i)), P = i }); i = e; continue;
            }
            if (c == '/' && i + 1 < n && src[i + 1] == '*')
            {
                int e2 = src.IndexOf("*/", i + 2, StringComparison.Ordinal); e2 = e2 < 0 ? n : e2 + 2;
                toks.Add(new SqlTok { T = 'B', V = src.Substring(i, e2 - i), P = i }); i = e2; continue;
            }
            if (c == '\'' || c == '"' || c == '`')
            {
                int j = i + 1;
                while (j < n) { if (src[j] == c) { if (j + 1 < n && src[j + 1] == c) { j += 2; continue; } break; } if (src[j] == '\n') break; j++; }
                int end = Math.Min(j + 1, n);
                toks.Add(new SqlTok { T = 's', V = src.Substring(i, end - i), P = i }); i = j + 1; continue;
            }
            if ((m = sqlNumRe.Match(src, i, Math.Min(64, n - i))).Success) { toks.Add(new SqlTok { T = 'n', V = m.Value, P = i }); i += m.Length; continue; }
            if ((m = sqlWordRe.Match(src, i, Math.Min(512, n - i))).Success) { toks.Add(new SqlTok { T = 'w', V = m.Value, P = i }); i += m.Length; continue; }
            if ((m = sqlOpRe.Match(src, i, Math.Min(2, n - i))).Success) { toks.Add(new SqlTok { T = 'o', V = m.Value, P = i }); i += m.Length; continue; }
            toks.Add(new SqlTok { T = 'o', V = c.ToString(), P = i }); i++;
        }
        return toks;
    }
    static string SqlWordText(string w, bool keepCase)
    {
        if (keepCase) return w;
        if (w[0] == '@' || w[0] == ':') return SqlKw().Contains(Js.ToLower(w.Substring(1))) ? w[0] + Js.ToUpper(w.Substring(1)) : w;
        return Js.ToUpper(w);
    }

    // 만들고 있는 줄. JS 의 cur.trim()==='' / cur.trim()===',' 검사를 줄 길이와 상관없이 바로 답한다 (아주 긴 줄에서도 느려지지 않게)
    sealed class Cur
    {
        readonly StringBuilder sb = new StringBuilder();
        int nonWs; char first;
        void Note(string t) { for (int i = 0; i < t.Length && nonWs < 2; i++) if (!Js.IsWs(t[i])) { if (nonWs == 0) first = t[i]; nonWs++; } }
        public void Set(string t) { sb.Length = 0; nonWs = 0; sb.Append(t); Note(t); }
        public void Append(string t) { sb.Append(t); Note(t); }
        public bool Blank { get { return nonWs == 0; } }
        public bool IsComma { get { return nonWs == 1 && first == ','; } }
        public int Length { get { return sb.Length; } }
        public char Last { get { return sb[sb.Length - 1]; } }
        public override string ToString() { return sb.ToString(); }
    }
    sealed class SqlF
    {
        public List<SqlTok> toks;
        const int RIVER = 6;
        string W(int idx) { return idx < toks.Count && toks[idx].T == 'w' ? Js.ToLower(toks[idx].V) : ""; }
        // 절 키워드 묶음(LEFT OUTER JOIN, GROUP BY, UNION ALL, INSERT INTO, UP TO ... ) 을 i 위치에서 읽어 단어 수를 돌려준다
        int ClauseLen(int i)
        {
            string a = W(i), b = W(i + 1), c = W(i + 2);
            if (a == "left" || a == "right" || a == "full") { if (b == "outer" && c == "join") return 3; if (b == "join") return 2; return 0; }
            if (a == "inner" || a == "cross" || a == "natural") return b == "join" ? 2 : 0;
            if (a == "group" || a == "order" || a == "partition") return b == "by" ? 2 : 0;
            if (a == "union" || a == "except" || a == "intersect") return b == "all" ? 2 : 1;
            if (a == "insert") return b == "into" ? 2 : 1;
            if (a == "delete") return b == "from" ? 2 : 1;
            if (a == "up") return b == "to" ? 2 : 0;
            if (a == "for") return (b == "all" && c == "entries") ? 3 : 0;
            if (a == "select") return (b == "distinct" || b == "single") ? 2 : 1;
            return SQL_CLAUSE.Contains(a) ? 1 : 0;
        }
        public List<SqlLine> Run(int s, int e)
        {
            var lines = new List<SqlLine>();
            var cur = new Cur(); string com = null, ctx = "";
            int depth = 0, caseDepth = 0, host = 0;
            bool between = false, prevNl = false, needNl = false;
            SqlTok prev = null;
            string cont = Js.Spaces(RIVER + 1);
            Action flush = delegate
            {
                if (!cur.Blank || com != null) lines.Add(new SqlLine(Js.TrimEnd(cur.ToString()), com));
                cur.Set(""); com = null;
            };
            Action<string, SqlTok> put = delegate(string text, SqlTok tok)
            {
                if (needNl) { flush(); cur.Set(cont); needNl = false; }
                if (cur.Blank) { cur.Append(text); prev = tok; return; }
                char last = cur.Last;
                bool noSp = text == "," || text == ")" || text == "." || text == ";" || last == '(' || last == '.' || last == ' ';
                if (!noSp && text == "(" && prev != null && prev.T == 'w')
                {
                    string pw = Js.ToLower(prev.V);
                    if (pw.Length > 0 && (pw[0] == '@' || pw[0] == ':')) pw = pw.Substring(1);
                    if (!SQL_SP_PAREN.Contains(pw)) noSp = true;
                }
                if (!noSp) cur.Append(" ");
                cur.Append(text); prev = tok;
            };
            for (int i = s; i < e; i++)
            {
                SqlTok tk = toks[i];
                if (tk.T == 'N') { prevNl = true; continue; }
                bool wasNl = prevNl; prevNl = false;
                if (tk.T == 'L')
                {
                    if (cur.IsComma && lines.Count > 0) { SqlLine pl = lines[lines.Count - 1]; pl.C = !string.IsNullOrEmpty(pl.C) ? pl.C + " " + tk.V : tk.V; continue; }
                    if (wasNl && !cur.Blank) { flush(); lines.Add(new SqlLine(cont + tk.V, null)); }
                    else if (cur.Blank) { lines.Add(new SqlLine((lines.Count > 0 ? cont : "") + tk.V, null)); cur.Set(""); }
                    else { com = tk.V; needNl = true; }
                    continue;
                }
                if (tk.T == 'B') { put(tk.V, tk); continue; }
                if (tk.T == 's' || tk.T == 'n') { put(tk.V, tk); continue; }
                if (tk.T == 'o')
                {
                    string v = tk.V;
                    if (v == "(")
                    {
                        // 괄호 안이 SELECT 면 하위 질의: 따로 정리해서 괄호 위치에 맞춰 붙인다
                        int k = i + 1; while (k < e && (toks[k].T == 'N' || toks[k].T == 'L' || toks[k].T == 'B')) k++;
                        if (k < e && toks[k].T == 'w' && (Js.AsciiEqIgnoreCase(toks[k].V, "select") || Js.AsciiEqIgnoreCase(toks[k].V, "with")))
                        {
                            int dd = 1, j = i + 1;
                            for (; j < e; j++) { if (toks[j].T == 'o') { if (toks[j].V == "(") dd++; else if (toks[j].V == ")" && --dd == 0) break; } }
                            put("(", tk); int col = cur.Length;
                            List<SqlLine> inner = Run(i + 1, j);
                            if (inner.Count > 0)
                            {
                                cur.Append(inner[0].T); com = inner[0].C;
                                for (int q = 1; q < inner.Count; q++) { flush(); cur.Set(Js.Spaces(col) + inner[q].T); com = inner[q].C; }
                            }
                            cur.Append(")"); prev = new SqlTok { T = 'o', V = ")" }; i = j; continue;
                        }
                        depth++; if (prev != null && prev.T == 'w' && prev.V[0] == '@') host++;
                        put(v, tk); continue;
                    }
                    if (v == ")") { if (depth > 0) depth--; if (host > 0 && depth < host) host = depth; put(v, tk); continue; }
                    if (v == ",")
                    {
                        if (depth == 0 && caseDepth == 0 && (ctx == "select" || ctx == "set")) { flush(); needNl = false; cur.Set(Js.Spaces(RIVER - 1) + ","); prev = tk; continue; }
                        put(v, tk); continue;
                    }
                    if (v == ";" || (v == "." && depth == 0)) { put(v, tk); flush(); lines.Add(new SqlLine("", null)); ctx = ""; continue; }
                    put(v, tk); continue;
                }
                // 단어
                string lw = Js.ToLower(tk.V);
                if (depth == 0 && caseDepth == 0)
                {
                    int cl = ClauseLen(i);
                    if (cl > 0 && !(lw == "and" && between) && !(lw == "set" && ctx != "update") && !(lw == "on" && ctx != "join" && ctx != "on" && ctx != "and"))
                    {
                        var words = new List<string>();
                        for (int w = 0; w < cl; w++) words.Add(Js.ToUpper(toks[i + w].V));
                        flush(); needNl = false;
                        cur.Set(Js.Spaces(Math.Max(0, RIVER - words[0].Length)) + string.Join(" ", words));
                        prev = toks[i + cl - 1]; i += cl - 1;
                        ctx = lw == "select" ? "select" : lw == "set" ? "set" : lw == "update" ? "update" : Js.ToLower(words[words.Count - 1]).EndsWith("join", StringComparison.Ordinal) ? "join" : lw;
                        if (lw == "select" || lw == "insert" || lw == "update" || lw == "delete" || lw == "with" || lw == "union" || lw == "except" || lw == "intersect") between = false;
                        continue;
                    }
                }
                if (lw == "between") between = true; else if (lw == "and") between = false;
                if (lw == "case") caseDepth++; else if (lw == "end" && caseDepth > 0) caseDepth--;
                put(SqlWordText(tk.V, host > 0), tk);
            }
            flush();
            while (lines.Count > 0 && lines[lines.Count - 1].T == "" && lines[lines.Count - 1].C == null) lines.RemoveAt(lines.Count - 1);
            return lines;
        }
    }

    /// <summary>SQL 강(river) 정렬 포맷. JS sqlFormat 과 같다.</summary>
    public static string SqlFormat(string src)
    {
        var f = new SqlF { toks = SqlTokens(src) };
        List<SqlLine> o = f.Run(0, f.toks.Count);
        // 줄 끝 주석을 이어지는 줄끼리 같은 칸에 맞춘다
        int i0 = 0;
        while (i0 < o.Count)
        {
            if (o[i0].C == null) { i0++; continue; }
            int i1 = i0; while (i1 < o.Count && o[i1].C != null) i1++;
            int mx = 0; for (int k2 = i0; k2 < i1; k2++) mx = Math.Max(mx, DispWidth(o[k2].T));
            for (int k3 = i0; k3 < i1; k3++) o[k3].T = o[k3].T + Js.Spaces(mx - DispWidth(o[k3].T) + 2) + o[k3].C;
            i0 = i1;
        }
        var sb = new StringBuilder();
        for (int i = 0; i < o.Count; i++)
        {
            if (i > 0) sb.Append('\n');
            SqlLine l = o[i];
            sb.Append(l.C != null && l.T.IndexOf(l.C, StringComparison.Ordinal) < 0 ? l.T + "  " + l.C : l.T);
        }
        return sb.ToString();
    }

    // ---------- XML ----------
    sealed class XmlTok { public string T; public string V; public string Name; public int P; }
    static readonly Regex xmlNameRe = Js.Rx(@"^<\/?\s*([^\s\/>]+)", "");
    static readonly Regex xmlSelfRe = Js.Rx(@"\/\s*>$", "");
    static readonly Regex wsRunRe = Js.Rx(@"\s+", "");
    static readonly Regex nlRunRe = Js.Rx(@"\s*\n\s*", "");
    static bool At(string s, string what, int pos) { return string.CompareOrdinal(s, pos, what, 0, what.Length) == 0; }

    static List<XmlTok> XmlTokens(string src)
    {
        var toks = new List<XmlTok>();
        int i = 0, n = src.Length;
        while (i < n)
        {
            int lt = src.IndexOf('<', i);
            if (lt < 0) { toks.Add(new XmlTok { T = "text", V = src.Substring(i), P = i }); break; }
            if (lt > i) toks.Add(new XmlTok { T = "text", V = src.Substring(i, lt - i), P = i });
            int end; string kind;
            if (At(src, "<!--", lt)) { end = lt + 4 <= n ? src.IndexOf("-->", lt + 4, StringComparison.Ordinal) : -1; if (end < 0) throw new TextError("주석이 닫히지 않았어요 (-->)", lt); end += 3; kind = "comment"; }
            else if (At(src, "<![CDATA[", lt)) { end = lt + 9 <= n ? src.IndexOf("]]>", lt + 9, StringComparison.Ordinal) : -1; if (end < 0) throw new TextError("CDATA가 닫히지 않았어요 (]]>)", lt); end += 3; kind = "cdata"; }
            else if (At(src, "<?", lt)) { end = lt + 2 <= n ? src.IndexOf("?>", lt + 2, StringComparison.Ordinal) : -1; if (end < 0) throw new TextError("처리 지시문이 닫히지 않았어요 (?>)", lt); end += 2; kind = "pi"; }
            else if (At(src, "<!", lt)) { end = lt + 2 <= n ? src.IndexOf('>', lt + 2) : -1; if (end < 0) throw new TextError("선언이 닫히지 않았어요 (>)", lt); end += 1; kind = "decl"; }
            else
            {
                int j = lt + 1; char q = '\0';
                while (j < n)
                {
                    char c = src[j];
                    if (q != '\0') { if (c == q) q = '\0'; }
                    else if (c == '"' || c == '\'') q = c;
                    else if (c == '>') break;
                    else if (c == '<') throw new TextError("태그 안에 < 가 있어요", j);
                    j++;
                }
                if (j >= n) throw new TextError("태그가 닫히지 않았어요 (>)", lt);
                end = j + 1;
                string raw = src.Substring(lt, end - lt);
                Match m = xmlNameRe.Match(raw);
                if (!m.Success) throw new TextError("태그 이름이 없어요", lt);
                kind = raw[1] == '/' ? "close" : xmlSelfRe.IsMatch(raw) ? "self" : "open";
                string v = wsRunRe.Replace(raw, " ");
                if (v.EndsWith(" >", StringComparison.Ordinal)) v = v.Substring(0, v.Length - 2) + ">";
                if (v.EndsWith(" />", StringComparison.Ordinal)) v = v.Substring(0, v.Length - 3) + "/>";
                toks.Add(new XmlTok { T = kind, V = v, Name = m.Groups[1].Value, P = lt }); i = end; continue;
            }
            toks.Add(new XmlTok { T = kind, V = src.Substring(lt, end - lt), P = lt }); i = end;
        }
        return toks;
    }

    /// <summary>XML 들여쓰기 정리. ind = 한 단계 들여쓰기 글자. 오류는 TextError(메시지, 위치).</summary>
    public static string XmlFormat(string src, string ind)
    {
        List<XmlTok> toks = XmlTokens(src);
        var o = new List<string>();
        var stack = new List<XmlTok>();
        for (int i = 0; i < toks.Count; i++)
        {
            XmlTok tk = toks[i];
            string pad = Js.Rep(ind, stack.Count);
            if (tk.T == "text")
            {
                string tx = Js.Trim(tk.V);
                if (tx.Length > 0) { string rep = "\n" + pad; o.Add(pad + nlRunRe.Replace(tx, delegate(Match mm) { return rep; })); }
                continue;
            }
            if (tk.T == "open")
            {
                XmlTok nx = i + 1 < toks.Count ? toks[i + 1] : null, nx2 = i + 2 < toks.Count ? toks[i + 2] : null;
                if (nx != null && nx.T == "close" && nx.Name == tk.Name) { o.Add(pad + tk.V + nx.V); i++; continue; }
                if (nx != null && nx.T == "text" && nx2 != null && nx2.T == "close" && nx2.Name == tk.Name && Js.Trim(nx.V).IndexOf('\n') < 0)
                {
                    o.Add(pad + tk.V + Js.Trim(nx.V) + nx2.V); i += 2; continue;
                }
                o.Add(pad + tk.V); stack.Add(tk); continue;
            }
            if (tk.T == "close")
            {
                if (stack.Count == 0) throw new TextError("여는 태그 없이 </" + tk.Name + "> 가 나왔어요", tk.P);
                XmlTok top = stack[stack.Count - 1]; stack.RemoveAt(stack.Count - 1);
                if (top.Name != tk.Name) throw new TextError("<" + top.Name + "> 가 닫히기 전에 </" + tk.Name + "> 가 나왔어요", tk.P);
                o.Add(Js.Rep(ind, stack.Count) + tk.V); continue;
            }
            if (tk.T == "comment")
            {
                string[] ls = Js.Trim(tk.V).Split('\n');
                var sb = new StringBuilder(pad);
                for (int k = 0; k < ls.Length; k++) { if (k > 0) sb.Append('\n').Append(pad).Append(Js.Trim(ls[k])); else sb.Append(ls[k]); }
                o.Add(sb.ToString()); continue;
            }
            o.Add(pad + Js.Trim(tk.V));
        }
        if (stack.Count > 0) throw new TextError("<" + stack[stack.Count - 1].Name + "> 가 닫히지 않았어요", stack[stack.Count - 1].P);
        return string.Join("\n", o);
    }

    /// <summary>XML 한 줄 압축. JS xmlMinifyText 와 같다.</summary>
    public static string XmlMinify(string src)
    {
        List<XmlTok> toks = XmlTokens(src);
        var sb = new StringBuilder();
        var stack = new List<XmlTok>();
        foreach (XmlTok tk in toks)
        {
            if (tk.T == "text") { string tx = Js.Trim(tk.V); if (tx.Length > 0) sb.Append(nlRunRe.Replace(tx, " ")); continue; }
            if (tk.T == "open") stack.Add(tk);
            if (tk.T == "close")
            {
                if (stack.Count == 0) throw new TextError("여는 태그 없이 </" + tk.Name + "> 가 나왔어요", tk.P);
                XmlTok top = stack[stack.Count - 1]; stack.RemoveAt(stack.Count - 1);
                if (top.Name != tk.Name) throw new TextError("<" + top.Name + "> 가 닫히기 전에 </" + tk.Name + "> 가 나왔어요", tk.P);
            }
            sb.Append(tk.T == "comment" || tk.T == "cdata" ? tk.V : Js.Trim(tk.V));
        }
        if (stack.Count > 0) throw new TextError("<" + stack[stack.Count - 1].Name + "> 가 닫히지 않았어요", stack[stack.Count - 1].P);
        return sb.ToString();
    }

    /// <summary>XML 검사: 올바르면 null, 아니면 오류(메시지·위치). JS 의 xmlcheck 와 같이 xmlFormat 을 돌려 본다.</summary>
    public static TextError XmlValidate(string src)
    {
        try { XmlFormat(src, "  "); return null; }
        catch (TextError e) { return e; }
    }

    // ---------- ABAP Pretty Printer ----------
    const string ABAP_MORE_KW = " space eq ne lt gt le ge co cn ca na cs ns cp np bt nb and or not is initial bound assigned supplied requested " +
        "endat endon endcatch endexec endenhancement end-of-definition endprovide end-test-seam end-test-injection test-seam test-injection enhancement enhancement-section end-enhancement-section enhancement-point " +
        "top-of-page end-of-page load-of-program at line-selection user-command pf-status titlebar message-id line-size line-count no-standard-page-heading " +
        "public protected private section interfaces inheriting friends abstract final create global local deferred load redefinition default ignore for testing risk level harmless duration short " +
        "importing exporting changing returning raising exceptions preferred parameter optional read-only lower upper case cond switch conv cast exact reduce filter new value base ref let in next " +
        "then else when others endcase line_exists line_index boolc xsdbool strlen xstrlen condense translate concatenate split find replace shift search overlay " +
        "provide endprovide module endmodule output input chain endchain field on request chain-request chain-input";
    static HashSet<string> abapKw;
    static HashSet<string> AbapKw()
    {
        if (abapKw == null) { var s = Words(ABAP_UDL_KW + " " + ABAP_LANG_KW); s.UnionWith(Words(ABAP_MORE_KW)); abapKw = s; }
        return abapKw;
    }
    static readonly HashSet<string> ABAP_OPEN = Words("if case loop do while form function method try module provide define exec enhancement enhancement-section test-seam test-injection on");
    static readonly Dictionary<string, string> ABAP_CLOSE = MakeMap("endif:if endcase:case endloop:loop enddo:do endwhile:while endform:form endfunction:function endmethod:method endclass:class " +
        "endinterface:interface endtry:try endmodule:module endprovide:provide endselect:select endat:at end-of-definition:define endexec:exec " +
        "endenhancement:enhancement end-enhancement-section:enhancement-section end-test-seam:test-seam end-test-injection:test-injection endon:on endcatch:catch-sys");
    static readonly Dictionary<string, string> ABAP_MID = MakeMap("elseif:if else:if catch:try cleanup:try when:case");
    // JS 는 객체 조회라서 'constructor' 도 참이다 (Object.prototype.constructor). 그대로 따른다.
    static readonly HashSet<string> ABAP_TOP = Words("report program function-pool class-pool interface-pool type-pool start-of-selection end-of-selection initialization top-of-page end-of-page load-of-program get constructor");
    static readonly HashSet<string> ABAP_NAME_AFTER = Words("method methods class-methods form perform function class interface endmethod endform module endmodule define data class-data types constants statics field-symbols parameters select-options tables ranges type-pools include interfaces aliases events class-events report program function-pool");
    static readonly HashSet<string> ABAP_DECL = Words("data class-data types constants statics field-symbols parameters select-options tables ranges methods class-methods interfaces aliases events");
    static Dictionary<string, string> MakeMap(string s)
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string p in s.Split(' ')) { int k = p.IndexOf(':'); if (k > 0) d[p.Substring(0, k)] = p.Substring(k + 1); }
        return d;
    }

    sealed class AStmt { public StringBuilder Sb = new StringBuilder(); public string Text; public bool Loop; }
    sealed class ARec { public int Kind; public bool StmtStart; public AStmt Stmt; } // Kind: 0 blank, 1 star, 2 comment, 3 code
    static bool IsW(char c) { return c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '_'; }

    // 줄을 훑어 문장 경계와 주석·문자열 위치를 찾는다
    static List<ARec> AbapScan(string[] lines)
    {
        var info = new List<ARec>(lines.Length);
        var all = new List<AStmt>();
        bool inStmt = false; AStmt stmt = null;
        for (int li = 0; li < lines.Length; li++)
        {
            string L = lines[li], t = Js.TrimEnd(L);
            if (t.Length == 0) { info.Add(new ARec { Kind = 0 }); continue; }
            if (L[0] == '*') { info.Add(new ARec { Kind = 1 }); continue; }
            var rec = new ARec { Kind = 3 };
            int i = 0, n = t.Length;
            var code = new StringBuilder();
            char q = '\0';
            while (i < n && (t[i] == ' ' || t[i] == '\t')) i++;
            if (i < n && t[i] == '"') { info.Add(new ARec { Kind = 2 }); continue; }
            for (; i < n; i++)
            {
                char c = t[i];
                if (q != '\0')
                {
                    if (c == q)
                    {
                        if (q == '\'' && i + 1 < n && t[i + 1] == '\'') { i++; continue; }
                        if (q == '|' && i > 0 && t[i - 1] == '\\') continue;
                        q = '\0';
                    }
                    continue;
                }
                if (c == '"') break;
                if (c == '\'' || c == '`' || c == '|') { q = c; code.Append(' '); continue; }
                if (!inStmt && c != ' ' && c != '\t') { inStmt = true; rec.StmtStart = true; stmt = new AStmt(); all.Add(stmt); rec.Stmt = stmt; }
                if (inStmt)
                {
                    code.Append(c);
                    if (c == '.' && !(IsW(i > 0 ? t[i - 1] : ' ') && (i + 1 < n && t[i + 1] >= '0' && t[i + 1] <= '9')))
                    {
                        stmt.Sb.Append(code); code.Length = 0; inStmt = false; stmt = null;
                    }
                }
            }
            if (stmt != null) { stmt.Sb.Append(code).Append(' '); }
            info.Add(rec);
        }
        foreach (AStmt s in all) { s.Text = s.Sb.ToString(); s.Sb = null; }
        return info;
    }
    static readonly Regex firstWordRe = Js.Rx(@"^\s*([A-Za-z][\w-]*)", "");
    static readonly Regex secondWordRe = Js.Rx(@"^\s*[A-Za-z][\w-]*[\s:]+([A-Za-z][\w-]*)", "");
    static readonly Regex reDefImpl = Js.Rx(@"\b(definition|implementation)\b", "i");
    static readonly Regex reDefer3 = Js.Rx(@"\b(deferred|load|local\s+friends)\b", "i");
    static readonly Regex reDeferred = Js.Rx(@"\bdeferred\b", "i");
    static readonly Regex reAtEvent = Js.Rx(@"^(selection-screen|line-selection|user-command|pf\d+)$", "");
    static readonly Regex reAtBlock = Js.Rx(@"^(new|end|first|last)$", "");
    static readonly Regex reModIO = Js.Rx(@"\b(output|input)\s*\.\s*$", "i");
    static readonly Regex reMod2 = Js.Rx(@"\bmodule\s+\S+\s*\.\s*$", "i");
    static string FirstWord(string s) { Match m = firstWordRe.Match(s); return m.Success ? Js.ToLower(m.Groups[1].Value) : ""; }
    static string SecondWord(string s) { Match m = secondWordRe.Match(s); return m.Success ? Js.ToLower(m.Groups[1].Value) : ""; }
    static void PopTo(List<string> stack, string type) { int k = stack.LastIndexOf(type); if (k >= 0) stack.RemoveRange(k, stack.Count - k); }
    static void CutAfter(List<string> stack, string type) { int k = stack.LastIndexOf(type); if (k >= 0) stack.RemoveRange(k + 1, stack.Count - k - 1); }

    /// <summary>ABAP Pretty Printer. 줄마다 정리한 결과를 돌려준다 (줄 수는 입력과 같다).</summary>
    public static string[] AbapFormatLines(string src)
    {
        string[] lines = src.Split('\n');
        List<ARec> info = AbapScan(lines);
        const int IND = 2;
        var stack = new List<string>();
        var o = new string[lines.Length];
        HashSet<string> kw = AbapKw();
        // SELECT ... ENDSELECT 짝 찾기: ENDSELECT 가 있는 SELECT 만 블록으로 본다
        var pend = new List<AStmt>();
        foreach (ARec r0 in info)
        {
            if (r0.Kind == 3 && r0.StmtStart)
            {
                string f0 = FirstWord(r0.Stmt.Text);
                if (f0 == "select") pend.Add(r0.Stmt);
                else if (f0 == "endselect" && pend.Count > 0) { pend[pend.Count - 1].Loop = true; pend.RemoveAt(pend.Count - 1); }
            }
        }
        int delta = 0; bool execSql = false;
        var cs = new CaseSt();
        for (int i = 0; i < lines.Length; i++)
        {
            ARec r = info[i]; string L = lines[i], t = Js.TrimEnd(L);
            if (r.Kind == 0) { o[i] = ""; continue; }
            if (r.Kind == 1) { o[i] = t; continue; }
            int b = 0, curInd = 0;
            while (b < t.Length && (t[b] == ' ' || t[b] == '\t')) { curInd += t[b] == '\t' ? 4 : 1; b++; }
            string body = t.Substring(b);
            if (r.Kind == 2) { o[i] = Js.Spaces(IND * stack.Count) + AbapCase(body, kw, execSql, null); continue; }
            if (!r.StmtStart)
            { // 이어지는 줄: 첫 줄이 움직인 만큼
                int ni = Math.Max(0, curInd + delta);
                o[i] = Js.Spaces(ni) + (execSql ? body : AbapCase(body, kw, execSql, cs));
                continue;
            }
            AStmt st = r.Stmt; string txt = st.Text, f = FirstWord(txt), s2 = SecondWord(txt); int lvl;
            if (f == "endexec") execSql = false;
            bool defImpl = reDefImpl.IsMatch(txt), defer3 = reDefer3.IsMatch(txt), deferred = reDeferred.IsMatch(txt), atEvent = reAtEvent.IsMatch(s2);
            if (ABAP_TOP.Contains(f) || f == "form" || f == "function" || (f == "class" && s2 != "" && defImpl && !defer3) || (f == "interface" && !deferred && s2 != "") || (f == "at" && atEvent))
            {
                stack.Clear();
            }
            string target;
            if (ABAP_CLOSE.TryGetValue(f, out target) || f == "constructor") { if (target != null) PopTo(stack, target); lvl = stack.Count; }
            else if (ABAP_MID.ContainsKey(f) && (f != "when" || stack.IndexOf("case") >= 0))
            {
                string want = ABAP_MID[f];
                if (f == "when") { PopTo(stack, "when"); CutAfter(stack, "case"); lvl = stack.Count; stack.Add("when"); }
                else { CutAfter(stack, want); lvl = stack.Count - 1; }
                if (lvl < 0) lvl = 0;
            }
            else if (f == "public" || f == "protected" || f == "private") { PopTo(stack, "section"); CutAfter(stack, "class"); lvl = stack.Count; stack.Add("section"); }
            else
            {
                lvl = stack.Count;
                string open = null;
                if (f == "class" && defImpl && !defer3) open = "class";
                else if (f == "interface" && s2 != "" && !deferred) open = "interface";
                else if (f == "select" && st.Loop) open = "select";
                else if (f == "at" && reAtBlock.IsMatch(s2)) open = "at";
                else if (f == "catch" && s2 == "system-exceptions") open = "catch-sys";
                else if (f == "on" && s2 == "change") open = "on";
                else if (f == "class" || f == "interface" || f == "select" || f == "at" || f == "on") open = null;
                else if (ABAP_OPEN.Contains(f))
                {
                    open = f; if (f == "exec") execSql = true;
                    if (f == "module" && !reModIO.IsMatch(txt) && !reMod2.IsMatch(txt)) open = null;
                }
                if (open != null) stack.Add(open);
            }
            if (ABAP_TOP.Contains(f) && f != "report" && f != "program" && !f.EndsWith("-pool", StringComparison.Ordinal)) stack.Add("event");
            if (f == "at" && atEvent) stack.Add("event");
            int ni2 = lvl * IND;
            delta = ni2 - curInd;
            cs = new CaseSt();
            o[i] = Js.Spaces(ni2) + (execSql && f != "exec" ? body : AbapCase(body, kw, false, cs));
        }
        return o;
    }
    /// <summary>ABAP Pretty Printer. JS abapFormat 과 같다.</summary>
    public static string AbapFormat(string src) { return string.Join("\n", AbapFormatLines(src)); }

    sealed class CaseSt { public bool Decl, ExpectName; }
    static readonly Regex abapWordRe = new Regex(@"\G[A-Za-z_/][A-Za-z0-9_/]*(?:-[A-Za-z_][A-Za-z0-9_]*)*", RegexOptions.CultureInvariant);
    // 한 줄의 코드 부분만 대소문자 정리 (문자열·주석은 그대로)
    static string AbapCase(string line, HashSet<string> kw, bool raw, CaseSt st)
    {
        if (raw) return line;
        if (st == null) st = new CaseSt();
        var o = new StringBuilder(line.Length);
        int i = 0, n = line.Length; char q = '\0';
        bool expectName = st.ExpectName, decl = st.Decl;
        while (i < n)
        {
            char c = line[i];
            if (q != '\0')
            {
                o.Append(c);
                if (c == q) { if (q == '\'' && i + 1 < n && line[i + 1] == '\'') { o.Append(line[i + 1]); i += 2; continue; } q = '\0'; }
                i++; continue;
            }
            if (c == '"') { o.Append(line, i, n - i); break; }
            if (c == '\'' || c == '`' || c == '|') { q = c; o.Append(c); i++; continue; }
            if (c < 0x80 && (c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c == '_' || c == '/'))
            {
                Match m = abapWordRe.Match(line, i);
                string w = m.Value, lw = w.ToLowerInvariant();
                char b1 = o.Length > 0 ? o[o.Length - 1] : '\0';
                bool fieldish = b1 == '-' || b1 == '~' || b1 == '>';
                bool isKw = false;
                if (!fieldish && !expectName)
                {
                    isKw = kw.Contains(lw);
                    if (!isKw) { int h = lw.IndexOf('-'); if (h >= 0) isKw = kw.Contains(lw.Substring(0, h)) && kw.Contains(lw.Substring(h + 1)); }
                }
                // 다음 단어가 이름인 자리: METHOD x / FORM x / DATA x / 선언 체인의 쉼표 뒤
                expectName = isKw && ABAP_NAME_AFTER.Contains(lw);
                if (isKw && ABAP_DECL.Contains(lw)) decl = true;
                o.Append(isKw ? w.ToUpperInvariant() : lw); i += w.Length; continue;
            }
            if (c == ':' && decl) expectName = true;
            else if (c == ',' && decl) expectName = true;
            else if (c == '.') { decl = false; expectName = false; }
            else if (c != ' ' && c != '\t') expectName = false;
            o.Append(c); i++;
        }
        st.Decl = decl; st.ExpectName = expectName;
        return o.ToString();
    }
}

// ================= JSON 도구 =================
/// <summary>JSON 도구의 결과. 실패하면 Ok=false 이고 Message(한국어)·Pos(글자 위치)·Line·Col(1부터)이 채워진다.</summary>
public sealed class JsonResult
{
    public bool Ok;
    public string Text;
    public string Message;
    public int Pos = -1;
    public int Line;
    public int Col;
}

public static class JsonTools
{
    sealed class JFail : Exception { public int Pos; public JFail(string m, int pos) : base(m) { Pos = pos; } }
    sealed class JObj
    {
        public List<string> Keys = new List<string>();
        public Dictionary<string, object> Map = new Dictionary<string, object>(StringComparer.Ordinal);
        public void Set(string k, object v) { if (!Map.ContainsKey(k)) Keys.Add(k); Map[k] = v; }
    }
    static readonly object True = true, False = false;

    // JS 객체의 키 순서: 배열 색인처럼 생긴 키(0 ~ 4294967294)가 숫자 순으로 먼저, 나머지는 넣은 순서
    static bool IsIndex(string k, out uint val)
    {
        val = 0;
        if (k.Length == 0 || k.Length > 10) return false;
        if (k[0] == '0') return k.Length == 1;
        ulong v = 0;
        for (int i = 0; i < k.Length; i++) { char c = k[i]; if (c < '0' || c > '9') return false; v = v * 10 + (ulong)(c - '0'); }
        if (v > 4294967294UL) return false;
        val = (uint)v; return true;
    }
    static List<string> JsOrder(List<string> keys)
    {
        List<KeyValuePair<uint, string>> idx = null;
        List<string> rest = null;
        uint v;
        for (int i = 0; i < keys.Count; i++)
        {
            if (IsIndex(keys[i], out v))
            {
                if (idx == null) { idx = new List<KeyValuePair<uint, string>>(); rest = new List<string>(); for (int j = 0; j < i; j++) rest.Add(keys[j]); }
                idx.Add(new KeyValuePair<uint, string>(v, keys[i]));
            }
            else if (rest != null) rest.Add(keys[i]);
        }
        if (idx == null) return keys;
        idx.Sort(delegate(KeyValuePair<uint, string> a, KeyValuePair<uint, string> b) { return a.Key.CompareTo(b.Key); });
        var r = new List<string>(keys.Count);
        foreach (var p in idx) r.Add(p.Value);
        r.AddRange(rest);
        return r;
    }

    // ---------- 읽기 ----------
    sealed class Parser
    {
        readonly string s; readonly int n; int pos;
        public Parser(string text) { s = text; n = text.Length; }
        void Ws() { while (pos < n) { char c = s[pos]; if (c == ' ' || c == '\t' || c == '\n' || c == '\r') pos++; else break; } }
        static string Show(char c) { return c < 0x20 ? "\\u" + ((int)c).ToString("x4") : c.ToString(); }
        JFail End() { return new JFail("JSON이 중간에 끝났어요", n); }
        JFail Bad(int p) { return p >= n ? End() : new JFail("여기에 올 수 없는 글자예요: '" + Show(s[p]) + "'", p); }

        public object ParseAll()
        {
            var stack = new List<object>();
            var keys = new List<string>();
            object val;
            while (true)
            {
                Ws();
                if (pos >= n) throw End();
                char c = s[pos];
                if (c == '{')
                {
                    pos++; Ws();
                    if (pos < n && s[pos] == '}') { pos++; val = new JObj(); }
                    else { stack.Add(new JObj()); keys.Add(Key(true)); continue; }
                }
                else if (c == '[')
                {
                    pos++; Ws();
                    if (pos < n && s[pos] == ']') { pos++; val = new List<object>(); }
                    else { stack.Add(new List<object>()); continue; }
                }
                else if (c == '"') val = Str();
                else if (c == '-' || (c >= '0' && c <= '9')) val = Num();
                else if (c == 't') { Lit("true"); val = True; }
                else if (c == 'f') { Lit("false"); val = False; }
                else if (c == 'n') { Lit("null"); val = null; }
                else throw Bad(pos);
                // 값 하나가 끝났다: 바깥 그릇에 넣는다
                bool again = false;
                while (!again)
                {
                    if (stack.Count == 0)
                    {
                        Ws();
                        if (pos < n) throw new JFail("JSON이 끝난 뒤에 글자가 더 있어요", pos);
                        return val;
                    }
                    object top = stack[stack.Count - 1];
                    Ws();
                    var arr = top as List<object>;
                    if (arr != null)
                    {
                        arr.Add(val);
                        if (pos >= n) throw End();
                        if (s[pos] == ',') { pos++; again = true; }
                        else if (s[pos] == ']') { pos++; val = top; stack.RemoveAt(stack.Count - 1); }
                        else throw new JFail("배열 값 뒤에는 ',' 나 ']' 가 와야 해요", pos);
                    }
                    else
                    {
                        var obj = (JObj)top;
                        obj.Set(keys[keys.Count - 1], val); keys.RemoveAt(keys.Count - 1);
                        if (pos >= n) throw End();
                        if (s[pos] == ',') { pos++; keys.Add(Key(false)); again = true; }
                        else if (s[pos] == '}') { pos++; val = top; stack.RemoveAt(stack.Count - 1); }
                        else throw new JFail("속성 값 뒤에는 ',' 나 '}' 가 와야 해요", pos);
                    }
                }
            }
        }
        string Key(bool first)
        {
            Ws();
            if (pos >= n) { if (first) throw new JFail("속성 이름이나 '}' 가 와야 해요", n); throw End(); }
            if (s[pos] != '"') throw new JFail(first ? "속성 이름이나 '}' 가 와야 해요" : "속성 이름은 큰따옴표(\")로 감싸야 해요", pos);
            string k = Str();
            Ws();
            if (pos >= n || s[pos] != ':') throw new JFail("속성 이름 뒤에는 ':' 가 와야 해요", pos);
            pos++;
            return k;
        }
        void Lit(string w)
        {
            for (int i = 0; i < w.Length; i++)
            {
                if (pos + i >= n) throw End();
                if (s[pos + i] != w[i]) throw Bad(pos + i);
            }
            pos += w.Length;
        }
        public string Str()
        {
            pos++; // "
            int start = pos;
            StringBuilder sb = null;
            while (true)
            {
                if (pos >= n) throw new JFail("문자열이 닫히지 않았어요 (\")", n);
                char c = s[pos];
                if (c == '"') { string r = sb == null ? s.Substring(start, pos - start) : sb.Append(s, start, pos - start).ToString(); pos++; return r; }
                if (c < 0x20) throw new JFail("문자열 안에 제어 글자(줄바꿈·탭 등)가 그대로 있어요", pos);
                if (c == '\\')
                {
                    if (sb == null) sb = new StringBuilder();
                    sb.Append(s, start, pos - start);
                    pos++;
                    if (pos >= n) throw End();
                    char e = s[pos];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            int v = 0;
                            for (int k = 1; k <= 4; k++)
                            {
                                int h = pos + k < n ? Hex(s[pos + k]) : -1;
                                if (h < 0) throw new JFail("\\u 뒤에는 16진수 네 자리가 와야 해요", Math.Min(pos + k, n));
                                v = v * 16 + h;
                            }
                            sb.Append((char)v); pos += 4; break;
                        default: throw new JFail("쓸 수 없는 \\ 표기예요: \\" + Show(e), pos);
                    }
                    pos++; start = pos; continue;
                }
                pos++;
            }
        }
        static int Hex(char c) { return c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : c >= 'A' && c <= 'F' ? c - 'A' + 10 : -1; }
        bool Digit(int p) { return p < n && s[p] >= '0' && s[p] <= '9'; }
        object Num()
        {
            int start = pos; bool neg = false;
            if (s[pos] == '-') { neg = true; pos++; if (!Digit(pos)) throw new JFail("'-' 뒤에 숫자가 없어요", pos); }
            int ds = pos;
            if (s[pos] == '0') { pos++; if (Digit(pos)) throw new JFail("숫자는 0으로 시작할 수 없어요", pos); }
            else while (Digit(pos)) pos++;
            int de = pos, fs = pos, fe = pos; long exp = 0;
            if (pos < n && s[pos] == '.')
            {
                pos++; if (!Digit(pos)) throw new JFail("소수점 뒤에 숫자가 없어요", pos);
                fs = pos; while (Digit(pos)) pos++; fe = pos;
            }
            if (pos < n && (s[pos] == 'e' || s[pos] == 'E'))
            {
                pos++; bool eneg = false;
                if (pos < n && (s[pos] == '+' || s[pos] == '-')) { eneg = s[pos] == '-'; pos++; }
                if (!Digit(pos)) throw new JFail("지수(e) 뒤에 숫자가 없어요", pos);
                while (Digit(pos)) { if (exp < 100000000) exp = exp * 10 + (s[pos] - '0'); pos++; }
                if (eneg) exp = -exp;
            }
            if (fs == fe && exp == 0 && de - ds <= 15)
            {
                long v = 0; for (int i = ds; i < de; i++) v = v * 10 + (s[i] - '0');
                double d = v; return neg ? -d : d;
            }
            string digits = s.Substring(ds, de - ds) + s.Substring(fs, fe - fs);
            double r = Dbl.Parse(digits, (int)exp - (fe - fs));
            return neg ? -r : r;
        }
    }

    // ---------- 숫자: JS 와 똑같은 반올림·표기 (정확한 십진 전개로 계산) ----------
    static class Dbl
    {
        // 값 = 0.D × 10^P (D 는 앞뒤 0 없음, 빈 글자면 0)
        struct Dec { public string D; public int P; }
        static Dec Make(string digits, int exp10)
        {
            int a = 0, b = digits.Length;
            while (a < b && digits[a] == '0') a++;
            while (b > a && digits[b - 1] == '0') b--;
            var r = new Dec();
            if (a == b) { r.D = ""; r.P = 0; return r; }
            r.D = digits.Substring(a, b - a); r.P = digits.Length - a + exp10;
            return r;
        }
        static int Cmp(Dec a, Dec b)
        {
            if (a.D.Length == 0 || b.D.Length == 0) return (a.D.Length == 0 ? 0 : 1) - (b.D.Length == 0 ? 0 : 1);
            if (a.P != b.P) return a.P < b.P ? -1 : 1;
            int c = string.CompareOrdinal(a.D, b.D);
            return c < 0 ? -1 : c > 0 ? 1 : 0;
        }
        static readonly uint[] POW5 = { 1, 5, 25, 125, 625, 3125, 15625, 78125, 390625, 1953125, 9765625, 48828125, 244140625, 1220703125 };
        static void Mul(List<uint> limbs, uint mul)
        {
            ulong carry = 0;
            for (int i = 0; i < limbs.Count; i++) { ulong t = (ulong)limbs[i] * mul + carry; limbs[i] = (uint)(t % 1000000000UL); carry = t / 1000000000UL; }
            while (carry > 0) { limbs.Add((uint)(carry % 1000000000UL)); carry /= 1000000000UL; }
        }
        // m × 2^q 를 정확한 십진수로
        static Dec Exact(ulong m, int q)
        {
            if (m == 0) return Make("", 0);
            var limbs = new List<uint>();
            while (m > 0) { limbs.Add((uint)(m % 1000000000UL)); m /= 1000000000UL; }
            int e = 0;
            if (q >= 0) { int r = q; while (r > 0) { int k = Math.Min(r, 29); Mul(limbs, 1u << k); r -= k; } }
            else { int r = -q; while (r > 0) { int k = Math.Min(r, 13); Mul(limbs, POW5[k]); r -= k; } e = q; }
            var sb = new StringBuilder(limbs.Count * 9);
            sb.Append(limbs[limbs.Count - 1].ToString(CultureInfo.InvariantCulture));
            for (int i = limbs.Count - 2; i >= 0; i--) sb.Append(limbs[i].ToString("D9", CultureInfo.InvariantCulture));
            return Make(sb.ToString(), e);
        }
        static void Decode(long bits, out ulong m, out int q)
        {
            int e = (int)((bits >> 52) & 0x7FF); ulong f = (ulong)bits & 0xFFFFFFFFFFFFFUL;
            if (e == 0) { m = f; q = -1074; } else { m = f | (1UL << 52); q = e - 1075; }
        }
        // bits 가 나타내는 수와 바로 다음 수의 한가운데
        static Dec MidUp(long bits) { ulong m; int q; Decode(bits, out m, out q); return Exact(2 * m + 1, q - 1); }
        const long INF = 0x7FF0000000000000L;

        /// <summary>digits × 10^exp10 (digits 는 숫자만) 에 가장 가까운 double (짝수 반올림). 넘치면 Infinity.</summary>
        public static double Parse(string digits, int exp10)
        {
            Dec v = Make(digits, exp10);
            if (v.D.Length == 0) return 0.0;
            if (v.P > 400) return double.PositiveInfinity;
            if (v.P < -400) return 0.0;
            double x;
            try { x = double.Parse("0." + (v.D.Length > 17 ? v.D.Substring(0, 17) : v.D) + "E" + v.P.ToString(CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture); }
            catch (OverflowException) { x = double.MaxValue; }
            if (double.IsInfinity(x) || double.IsNaN(x)) x = double.MaxValue;
            long bits = BitConverter.DoubleToInt64Bits(x);
            for (int guard = 0; guard < 100000; guard++)
            {
                if (bits >= INF) { bits = INF; break; }
                int c = Cmp(v, MidUp(bits));
                if (c > 0 || (c == 0 && (bits & 1) == 1)) { bits++; continue; }
                if (bits == 0) break;
                c = Cmp(v, MidUp(bits - 1));
                if (c < 0 || (c == 0 && (bits & 1) == 1)) { bits--; continue; }
                break;
            }
            return BitConverter.Int64BitsToDouble(bits);
        }

        static bool InRange(Dec c, Dec lo, Dec hi, bool incl)
        {
            int a = Cmp(c, lo), b = Cmp(c, hi);
            return (a > 0 || (a == 0 && incl)) && (b < 0 || (b == 0 && incl));
        }
        static string Inc(string d)
        {
            char[] a = d.ToCharArray();
            int i = a.Length - 1;
            while (i >= 0 && a[i] == '9') { a[i] = '0'; i--; }
            if (i < 0) return "1" + new string(a);
            a[i]++;
            return new string(a);
        }
        /// <summary>JS Number → 글자 (가장 짧게 되돌아오는 표기). NaN·Infinity 는 JSON 에서 null.</summary>
        public static string ToJs(double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) return "null";
            if (d == 0) return "0";
            bool neg = d < 0; if (neg) d = -d;
            if (d < 9007199254740992.0 && d == Math.Floor(d)) return (neg ? "-" : "") + ((long)d).ToString(CultureInfo.InvariantCulture);
            long bits = BitConverter.DoubleToInt64Bits(d);
            ulong m; int q; Decode(bits, out m, out q);
            Dec x = Exact(m, q), lo = MidUp(bits - 1), hi = MidUp(bits);
            bool incl = (m & 1) == 0;
            string s = null; int n = 0;
            for (int p = 1; p <= 17 && s == null; p++)
            {
                if (x.D.Length <= p) { s = x.D; n = x.P; break; }
                string fl = x.D.Substring(0, p);
                Dec a = Make(fl, x.P - p);
                Dec b = Make(Inc(fl), x.P - p);
                bool okA = InRange(a, lo, hi, incl), okB = InRange(b, lo, hi, incl);
                if (okA && okB)
                {
                    char r = x.D[p];
                    bool up = r > '5' || (r == '5' && (x.D.Length > p + 1 || ((fl[p - 1] - '0') & 1) == 1));
                    if (up) okA = false; else okB = false;
                }
                if (okA) { s = a.D; n = a.P; }
                else if (okB) { s = b.D; n = b.P; }
            }
            if (s == null) { s = x.D.Substring(0, 17); n = x.P; }
            int k = s.Length;
            string body;
            if (k <= n && n <= 21) body = s + new string('0', n - k);
            else if (0 < n && n <= 21) body = s.Substring(0, n) + "." + s.Substring(n);
            else if (-6 < n && n <= 0) body = "0." + new string('0', -n) + s;
            else
            {
                int e = n - 1;
                body = (k == 1 ? s : s.Substring(0, 1) + "." + s.Substring(1)) + "e" + (e < 0 ? "-" : "+") + Math.Abs(e).ToString(CultureInfo.InvariantCulture);
            }
            return neg ? "-" + body : body;
        }
    }
    /// <summary>JS 의 String(number) 와 같은 표기.</summary>
    public static string NumberToString(double d) { return double.IsNaN(d) ? "NaN" : double.IsPositiveInfinity(d) ? "Infinity" : double.IsNegativeInfinity(d) ? "-Infinity" : Dbl.ToJs(d); }

    // ---------- 쓰기 (JSON.stringify) ----------
    /// <summary>JSON.stringify(문자열) 과 같다: 큰따옴표로 감싸고 필요한 글자를 \ 표기로.</summary>
    public static string Quote(string s) { var sb = new StringBuilder(s.Length + 2); Quote(sb, s); return sb.ToString(); }
    static void Quote(StringBuilder sb, string s)
    {
        sb.Append('"');
        int run = 0;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            string e = null;
            if (c == '"') e = "\\\"";
            else if (c == '\\') e = "\\\\";
            else if (c < 0x20)
            {
                switch (c)
                {
                    case '\b': e = "\\b"; break;
                    case '\f': e = "\\f"; break;
                    case '\n': e = "\\n"; break;
                    case '\r': e = "\\r"; break;
                    case '\t': e = "\\t"; break;
                    default: e = "\\u" + ((int)c).ToString("x4"); break;
                }
            }
            else if (c >= 0xD800 && c <= 0xDFFF)
            {
                // 짝이 맞는 대리 쌍은 그대로, 짝 없는 것만 \udXXX
                if (c <= 0xDBFF && i + 1 < s.Length && s[i + 1] >= 0xDC00 && s[i + 1] <= 0xDFFF) { i++; continue; }
                e = "\\u" + ((int)c).ToString("x4");
            }
            if (e != null) { sb.Append(s, run, i - run).Append(e); run = i + 1; }
        }
        sb.Append(s, run, s.Length - run).Append('"');
    }
    sealed class Frame { public object C; public List<string> Keys; public int I; }
    static List<string> KeysFor(JObj o, bool sort)
    {
        if (!sort) return JsOrder(o.Keys);
        // sortKeys: Object.keys(v).sort(collator.compare) 로 새 객체를 만든다. o['__proto__']= 는 속성을 만들지 않으므로 사라진다.
        List<string> k = JsOrder(o.Keys).Where(delegate(string x) { return x != "__proto__"; }).ToList();
        return JsOrder(KoCollator.Sort(k));
    }
    static string Write(object root, string indent, bool sort)
    {
        if (indent.Length > 10) indent = indent.Substring(0, 10);
        bool pretty = indent.Length > 0;
        var sb = new StringBuilder();
        var stack = new List<Frame>();
        object v = root; bool have = true;
        while (true)
        {
            if (have)
            {
                have = false;
                if (v == null) sb.Append("null");
                else if (v is string) Quote(sb, (string)v);
                else if (v is double) sb.Append(Dbl.ToJs((double)v));
                else if (v is bool) sb.Append((bool)v ? "true" : "false");
                else
                {
                    var o = v as JObj;
                    if (o != null)
                    {
                        List<string> keys = KeysFor(o, sort);
                        if (keys.Count == 0) sb.Append("{}"); else { sb.Append('{'); stack.Add(new Frame { C = o, Keys = keys }); }
                    }
                    else
                    {
                        var a = (List<object>)v;
                        if (a.Count == 0) sb.Append("[]"); else { sb.Append('['); stack.Add(new Frame { C = a }); }
                    }
                }
            }
            if (stack.Count == 0) break;
            Frame f = stack[stack.Count - 1];
            int count = f.Keys != null ? f.Keys.Count : ((List<object>)f.C).Count;
            if (f.I < count)
            {
                if (f.I > 0) sb.Append(',');
                if (pretty) { sb.Append('\n'); for (int i = 0; i < stack.Count; i++) sb.Append(indent); }
                if (f.Keys != null)
                {
                    string k = f.Keys[f.I];
                    Quote(sb, k); sb.Append(pretty ? ": " : ":");
                    v = ((JObj)f.C).Map[k];
                }
                else v = ((List<object>)f.C)[f.I];
                f.I++; have = true;
            }
            else
            {
                stack.RemoveAt(stack.Count - 1);
                if (pretty) { sb.Append('\n'); for (int i = 0; i < stack.Count; i++) sb.Append(indent); }
                sb.Append(f.Keys != null ? '}' : ']');
            }
        }
        return sb.ToString();
    }

    static JsonResult Run(string text, int mode, string indent)
    {
        var r = new JsonResult();
        object val;
        try { val = new Parser(text).ParseAll(); }
        catch (JFail e)
        {
            r.Ok = false; r.Message = e.Message; r.Pos = Math.Max(0, Math.Min(e.Pos, text.Length));
            int line = 1, ls = 0;
            for (int i = 0; i < r.Pos; i++) if (text[i] == '\n') { line++; ls = i + 1; }
            r.Line = line; r.Col = r.Pos - ls + 1;
            return r;
        }
        r.Ok = true;
        try
        {
            if (mode == 0) r.Text = Write(val, indent ?? "", false);
            else if (mode == 1) r.Text = Write(val, "", false);
            else if (mode == 2) r.Text = Write(val, indent ?? "", true);
        }
        catch (OutOfMemoryException)
        { // 수십만 단계로 겹친 JSON 을 들여쓰면 결과가 감당할 수 없이 커진다 (JS 는 이때 RangeError 가 난다)
            r.Ok = false; r.Text = null; r.Message = "JSON이 너무 깊거나 커서 정리할 수 없어요"; r.Pos = 0; r.Line = 1; r.Col = 1;
        }
        return r;
    }
    /// <summary>JSON.stringify(JSON.parse(text), null, indent). indent 는 들여쓰기 글자(JS 처럼 10자까지만 쓴다).</summary>
    public static JsonResult Format(string text, string indent) { return Run(text, 0, indent); }
    /// <summary>JSON.stringify(JSON.parse(text))</summary>
    public static JsonResult Minify(string text) { return Run(text, 1, null); }
    /// <summary>키를 사전 순(한국어 정렬, 숫자는 크기 순, 대소문자 구분 없음)으로 정렬해서 indent 로 정리.</summary>
    public static JsonResult SortKeys(string text, string indent) { return Run(text, 2, indent); }
    /// <summary>검사만 한다. Ok 이면 Text 는 null.</summary>
    public static JsonResult Validate(string text) { return Run(text, 3, null); }

    /// <summary>JSON 문자열 표기("...")를 읽어 문자열 값을 돌려준다. 문자열이 아니거나 틀리면 FormatException.</summary>
    public static string ParseString(string literal)
    {
        try
        {
            object v = new Parser(literal).ParseAll();
            if (!(v is string)) throw new FormatException("문자열이 아니에요");
            return (string)v;
        }
        catch (JFail e) { throw new TextError(e.Message, e.Pos); }
    }

    // ---------- 키 정렬: Intl.Collator('ko', { numeric:true, sensitivity:'base' }) 흉내 ----------
    /// <summary>
    /// JS 의 collator.compare 를 흉내 낸다. 영문·숫자·ASCII 기호·한글은 ICU 와 같은 순서이고,
    /// 한자·그 밖의 문자는 대략적인 순서다 (ICU 정렬 자료를 싣지 않았다).
    /// </summary>
    public sealed class KoCollator : IComparer<string>
    {
        public static readonly KoCollator Instance = new KoCollator();
        const string PUNCT = "_-,;:!?.'\"()[]{}@*/\\&#%`^+<=>|~";
        /// <summary>안정 정렬 (JS 의 keys.sort(collator.compare) 와 같이 같은 순위는 원래 순서 유지)</summary>
        public static List<string> Sort(List<string> items)
        {
            var keyed = new List<KeyValuePair<string, List<int>>>(items.Count);
            foreach (string s in items) keyed.Add(new KeyValuePair<string, List<int>>(s, Key(s)));
            return keyed.OrderBy(delegate(KeyValuePair<string, List<int>> p) { return p.Value; }, KeyCmp.Instance).Select(delegate(KeyValuePair<string, List<int>> p) { return p.Key; }).ToList();
        }
        sealed class KeyCmp : IComparer<List<int>>
        {
            public static readonly KeyCmp Instance = new KeyCmp();
            public int Compare(List<int> x, List<int> y) { return CmpKeys(x, y); }
        }
        public int Compare(string a, string b) { return CmpKeys(Key(a), Key(b)); }
        static int CmpKeys(List<int> x, List<int> y)
        {
            int n = Math.Min(x.Count, y.Count);
            for (int i = 0; i < n; i++) if (x[i] != y[i]) return x[i] < y[i] ? -1 : 1;
            return x.Count == y.Count ? 0 : x.Count < y.Count ? -1 : 1;
        }
        static int G(int group, int v) { return (group << 24) | (v & 0xFFFFFF); }
        // 호환 분해(NFKD). 짝 없는 대리 글자가 있으면 그 글자만 빼고 나머지를 분해한다
        static string Kd(string src)
        {
            try { return src.Normalize(NormalizationForm.FormKD); } catch (ArgumentException) { }
            var sb = new StringBuilder(src.Length + 8);
            int run = 0;
            for (int i = 0; i < src.Length; i++)
            {
                char c = src[i];
                if (c < 0xD800 || c > 0xDFFF) continue;
                if (c <= 0xDBFF && i + 1 < src.Length && src[i + 1] >= 0xDC00 && src[i + 1] <= 0xDFFF) { i++; continue; }
                if (i > run) sb.Append(Kd(src.Substring(run, i - run)));
                sb.Append(c); run = i + 1;
            }
            if (src.Length > run) sb.Append(Kd(src.Substring(run)));
            return sb.ToString();
        }
        static List<int> Key(string src)
        {
            string s = Kd(src);
            var k = new List<int>(s.Length + 2);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= '0' && c <= '9' || (c >= 0x80 && char.IsDigit(c)))
                {
                    int j = i; var ds = new StringBuilder();
                    while (j < s.Length && (s[j] >= '0' && s[j] <= '9' || (s[j] >= 0x80 && char.IsDigit(s[j])))) { ds.Append((char)('0' + CharUnicodeInfo.GetDecimalDigitValue(s[j]))); j++; }
                    int z = 0; while (z < ds.Length && ds[z] == '0') z++;
                    k.Add(G(5, ds.Length - z));
                    for (int d = z; d < ds.Length; d++) k.Add(G(5, ds[d] - '0'));
                    i = j - 1; continue;
                }
                if (c < 0x80)
                {
                    if (c >= 'a' && c <= 'z') { k.Add(G(9, (c - 'a') * 4)); continue; }
                    if (c >= 'A' && c <= 'Z') { k.Add(G(9, (c - 'A') * 4)); continue; }
                    if (c == ' ') { k.Add(G(1, 32)); continue; }
                    if (c >= 9 && c <= 13) { k.Add(G(1, c)); continue; }
                    if (c == '$') { k.Add(G(4, 0)); continue; }
                    int p = PUNCT.IndexOf(c);
                    if (p >= 0) k.Add(G(2, p));
                    continue; // 그 밖의 제어 글자는 무시
                }
                if (c >= 0xD800 && c <= 0xDFFF)
                {
                    if (c <= 0xDBFF && i + 1 < s.Length && s[i + 1] >= 0xDC00 && s[i + 1] <= 0xDFFF) { k.Add(G(3, 0x10000 + ((c - 0xD800) << 10) + (s[i + 1] - 0xDC00))); i++; }
                    else k.Add(G(99, c));
                    continue;
                }
                switch (c)
                {
                    case '\u00e6': case '\u00c6': k.Add(G(9, 0)); k.Add(G(9, 4 * 4)); continue;
                    case '\u00df': k.Add(G(9, 18 * 4)); k.Add(G(9, 18 * 4)); continue;
                    case '\u00f8': case '\u00d8': k.Add(G(9, 14 * 4)); continue;
                    case '\u0153': case '\u0152': k.Add(G(9, 14 * 4)); k.Add(G(9, 4 * 4)); continue;
                    case '\u0111': case '\u0110': k.Add(G(9, 3 * 4)); continue;
                    case '\u0142': case '\u0141': k.Add(G(9, 11 * 4)); continue;
                    case '\u0131': k.Add(G(9, 8 * 4 + 1)); continue;
                    case '\u0085': case '\u2028': case '\u2029': k.Add(G(1, 14)); continue;
                }
                UnicodeCategory cat = char.GetUnicodeCategory(c);
                switch (cat)
                {
                    case UnicodeCategory.NonSpacingMark: case UnicodeCategory.EnclosingMark: case UnicodeCategory.Format: case UnicodeCategory.Control:
                        continue;
                    case UnicodeCategory.SpaceSeparator: k.Add(G(1, 32)); continue;
                    case UnicodeCategory.CurrencySymbol: k.Add(G(4, c)); continue;
                    case UnicodeCategory.OtherNumber: case UnicodeCategory.LetterNumber: k.Add(G(6, c)); continue;
                    case UnicodeCategory.UppercaseLetter: case UnicodeCategory.LowercaseLetter: case UnicodeCategory.TitlecaseLetter:
                    case UnicodeCategory.ModifierLetter: case UnicodeCategory.OtherLetter: case UnicodeCategory.SpacingCombiningMark:
                        break;
                    default: k.Add(G(3, c)); continue;
                }
                if ((c >= 0x1100 && c <= 0x11FF) || (c >= 0xA960 && c <= 0xA97F) || (c >= 0xD7B0 && c <= 0xD7FF) || (c >= 0xAC00 && c <= 0xD7A3)) { k.Add(G(7, c)); continue; }
                if ((c >= 0x4E00 && c <= 0x9FFF) || (c >= 0x3400 && c <= 0x4DBF) || (c >= 0xF900 && c <= 0xFAFF)) { k.Add(G(8, c)); continue; }
                char l = char.ToLowerInvariant(c);
                if (l < 0x250 || (l >= 0x1E00 && l <= 0x1EFF)) { k.Add(G(9, 26 * 4 + l)); continue; }
                if (l >= 0x370 && l <= 0x3FF) { k.Add(G(10, l)); continue; }
                if (l >= 0x400 && l <= 0x52F) { k.Add(G(11, l)); continue; }
                if (l >= 0x30A1 && l <= 0x30F6) { k.Add(G(13, l - 0x60)); continue; }
                if (l >= 0x3040 && l <= 0x30FF) { k.Add(G(13, l)); continue; }
                k.Add(G(12, l));
            }
            return k;
        }
    }
}

// ================= 변환 도구 =================
public static class Converters
{
    /// <summary>JS 의 CONVERTERS 와 같은 키: b64Enc b64Dec urlEnc urlDec htmlEsc htmlUnesc uniEsc uniUnesc jsonStr jsonUnstr epochDate. 실패하면 FormatException(메시지).</summary>
    public static readonly Dictionary<string, Func<string, string>> All = new Dictionary<string, Func<string, string>>(StringComparer.Ordinal)
    {
        { "b64Enc", B64Enc }, { "b64Dec", B64Dec }, { "urlEnc", UrlEnc }, { "urlDec", UrlDec }, { "htmlEsc", HtmlEsc }, { "htmlUnesc", HtmlUnesc },
        { "uniEsc", UniEsc }, { "uniUnesc", UniUnesc }, { "jsonStr", JsonStr }, { "jsonUnstr", JsonUnstr }, { "epochDate", EpochDate }
    };

    public static string B64Enc(string t) { return Convert.ToBase64String(new UTF8Encoding(false, false).GetBytes(t)); }
    public static string B64Dec(string t)
    {
        var sb = new StringBuilder(t.Length + 3);
        foreach (char c in t) { if (Js.IsWs(c)) continue; sb.Append(c == '-' ? '+' : c == '_' ? '/' : c); }
        while (sb.Length % 4 != 0) sb.Append('=');
        string s = sb.ToString();
        int body = s.Length; int pad = 0;
        while (body > 0 && s[body - 1] == '=' && pad < 2) { body--; pad++; }
        var bytes = new List<byte>(s.Length * 3 / 4);
        int acc = 0, bits = 0;
        for (int i = 0; i < body; i++)
        {
            char c = s[i]; int v;
            if (c >= 'A' && c <= 'Z') v = c - 'A';
            else if (c >= 'a' && c <= 'z') v = c - 'a' + 26;
            else if (c >= '0' && c <= '9') v = c - '0' + 52;
            else if (c == '+') v = 62;
            else if (c == '/') v = 63;
            else throw new FormatException("Base64 글자가 아닌 게 섞여 있어요");
            acc = (acc << 6) | v; bits += 6;
            if (bits >= 8) { bits -= 8; bytes.Add((byte)((acc >> bits) & 0xFF)); }
        }
        byte[] b = bytes.ToArray();
        try
        {
            int off = b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF ? 3 : 0;
            return new UTF8Encoding(false, true).GetString(b, off, b.Length - off);
        }
        catch (ArgumentException) { throw new FormatException("풀어낸 내용이 UTF-8 글이 아니에요 (바이너리이거나 다른 인코딩)"); }
    }

    const string URL_SAFE = "-_.!~*'()";
    public static string UrlEnc(string t)
    {
        var sb = new StringBuilder(t.Length + 16);
        var enc = new UTF8Encoding(false, true);
        for (int i = 0; i < t.Length; i++)
        {
            char c = t[i];
            if (c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || (c < 0x80 && URL_SAFE.IndexOf(c) >= 0)) { sb.Append(c); continue; }
            int len = 1;
            if (c >= 0xDC00 && c <= 0xDFFF) throw new FormatException("URI malformed");
            if (c >= 0xD800 && c <= 0xDBFF)
            {
                if (i + 1 >= t.Length || t[i + 1] < 0xDC00 || t[i + 1] > 0xDFFF) throw new FormatException("URI malformed");
                len = 2;
            }
            foreach (byte b in enc.GetBytes(t.Substring(i, len))) sb.Append('%').Append(b.ToString("X2"));
            i += len - 1;
        }
        return sb.ToString();
    }
    static int Hex(char c) { return c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : c >= 'A' && c <= 'F' ? c - 'A' + 10 : -1; }
    public static string UrlDec(string t)
    {
        const string ERR = "%뒤에 16진수 두 자리가 아닌 곳이 있어요";
        var sb = new StringBuilder(t.Length);
        int n = t.Length;
        for (int k = 0; k < n; k++)
        {
            char c = t[k];
            if (c != '%') { sb.Append(c); continue; }
            if (k + 2 >= n || Hex(t[k + 1]) < 0 || Hex(t[k + 2]) < 0) throw new FormatException(ERR);
            int b = Hex(t[k + 1]) * 16 + Hex(t[k + 2]);
            k += 2;
            if ((b & 0x80) == 0) { sb.Append((char)b); continue; }
            int cnt = (b & 0xE0) == 0xC0 ? 2 : (b & 0xF0) == 0xE0 ? 3 : (b & 0xF8) == 0xF0 ? 4 : 0;
            if (cnt == 0) throw new FormatException(ERR);
            if (k + 3 * (cnt - 1) >= n) throw new FormatException(ERR);
            int cp = cnt == 2 ? b & 0x1F : cnt == 3 ? b & 0x0F : b & 0x07;
            for (int j = 1; j < cnt; j++)
            {
                k++;
                if (t[k] != '%' || Hex(t[k + 1]) < 0 || Hex(t[k + 2]) < 0) throw new FormatException(ERR);
                int bb = Hex(t[k + 1]) * 16 + Hex(t[k + 2]);
                if ((bb & 0xC0) != 0x80) throw new FormatException(ERR);
                k += 2;
                cp = (cp << 6) | (bb & 0x3F);
            }
            int min = cnt == 2 ? 0x80 : cnt == 3 ? 0x800 : 0x10000;
            if (cp < min || cp > 0x10FFFF || (cp >= 0xD800 && cp <= 0xDFFF)) throw new FormatException(ERR);
            if (cp < 0x10000) sb.Append((char)cp);
            else { cp -= 0x10000; sb.Append((char)(0xD800 + (cp >> 10))).Append((char)(0xDC00 + (cp & 0x3FF))); }
        }
        return sb.ToString();
    }

    public static string HtmlEsc(string t)
    {
        var sb = new StringBuilder(t.Length + 16);
        foreach (char c in t)
        {
            switch (c)
            {
                case '&': sb.Append("&amp;"); break;
                case '<': sb.Append("&lt;"); break;
                case '>': sb.Append("&gt;"); break;
                case '"': sb.Append("&quot;"); break;
                case '\'': sb.Append("&#39;"); break;
                default: sb.Append(c); break;
            }
        }
        return sb.ToString();
    }

    // HTML 이름 있는 글자 참조 전체 (WHATWG). "이름;=코드" / 세미콜론 없이도 되는 옛 이름은 "이름=코드"
    const string ENTITIES = "Aacute;=00c1 aacute;=00e1 Abreve;=0102 abreve;=0103 ac;=223e acd;=223f acE;=223e0333 Acirc;=00c2 acirc;=00e2 acute;=00b4 Acy;=0410 acy;=0430 AElig;=00c6 aelig;=00e6 af;=2061 Afr;=d835dd04 afr;=d835dd1e Agrave;=00c0 agrave;=00e0 alefsym;=2135 aleph;=2135 Alpha;=0391 alpha;=03b1 Amacr;=0100 amacr;=0101 amalg;=2a3f amp;=0026 AMP;=0026 andand;=2a55 And;=2a53 and;=2227 andd;=2a5c andslope;=2a58 andv;=2a5a ang;=2220 ange;=29a4 angle;=2220 angmsdaa;=29a8 angmsdab;=29a9 angmsdac;=29aa angmsdad;=29ab angmsdae;=29ac angmsdaf;=29ad angmsdag;=29ae angmsdah;=29af angmsd;=2221 angrt;=221f angrtvb;=22be angrtvbd;=299d angsph;=2222 angst;=00c5 angzarr;=237c Aogon;=0104 aogon;=0105 Aopf;=d835dd38 aopf;=d835dd52 apacir;=2a6f ap;=2248 apE;=2a70 ape;=224a apid;=224b apos;=0027 ApplyFunction;=2061 approx;=2248 approxeq;=224a Aring;=00c5 aring;=00e5 Ascr;=d835dc9c ascr;=d835dcb6 Assign;=2254 ast;=002a asymp;=2248 asympeq;=224d Atilde;=00c3 atilde;=00e3 Auml;=00c4 auml;=00e4 awconint;=2233 awint;=2a11 backcong;=224c backepsilon;=03f6 backprime;=2035 backsim;=223d backsimeq;=22cd Backslash;=2216 Barv;=2ae7 barvee;=22bd barwed;=2305 Barwed;=2306 barwedge;=2305 bbrk;=23b5 bbrktbrk;=23b6 bcong;=224c Bcy;=0411 bcy;=0431 bdquo;=201e becaus;=2235 because;=2235 Because;=2235 bemptyv;=29b0 bepsi;=03f6 bernou;=212c Bernoullis;=212c Beta;=0392 beta;=03b2 beth;=2136 between;=226c Bfr;=d835dd05 bfr;=d835dd1f bigcap;=22c2 bigcirc;=25ef bigcup;=22c3 bigodot;=2a00 bigoplus;=2a01 bigotimes;=2a02 bigsqcup;=2a06 bigstar;=2605 bigtriangledown;=25bd bigtriangleup;=25b3 biguplus;=2a04 bigvee;=22c1 bigwedge;=22c0 bkarow;=290d blacklozenge;=29eb blacksquare;=25aa blacktriangle;=25b4 blacktriangledown;=25be blacktriangleleft;=25c2 blacktriangleright;=25b8 blank;=2423 blk12;=2592 blk14;=2591 blk34;=2593 block;=2588 bne;=003d20e5 bnequiv;=226120e5 bNot;=2aed bnot;=2310 Bopf;=d835dd39 bopf;=d835dd53 bot;=22a5 bottom;=22a5 bowtie;=22c8 boxbox;=29c9 boxdl;=2510 boxdL;=2555 boxDl;=2556 boxDL;=2557 boxdr;=250c boxdR;=2552 boxDr;=2553 boxDR;=2554 boxh;=2500 boxH;=2550 boxhd;=252c boxHd;=2564 boxhD;=2565 boxHD;=2566 boxhu;=2534 boxHu;=2567 boxhU;=2568 boxHU;=2569 boxminus;=229f boxplus;=229e boxtimes;=22a0 boxul;=2518 boxuL;=255b boxUl;=255c boxUL;=255d boxur;=2514 boxuR;=2558 boxUr;=2559 boxUR;=255a boxv;=2502 boxV;=2551 boxvh;=253c boxvH;=256a boxVh;=256b boxVH;=256c boxvl;=2524 boxvL;=2561 boxVl;=2562 boxVL;=2563 boxvr;=251c boxvR;=255e boxVr;=255f boxVR;=2560 bprime;=2035 breve;=02d8 Breve;=02d8 brvbar;=00a6 bscr;=d835dcb7 Bscr;=212c bsemi;=204f bsim;=223d bsime;=22cd bsolb;=29c5 bsol;=005c bsolhsub;=27c8 bull;=2022 bullet;=2022 bump;=224e bumpE;=2aae bumpe;=224f Bumpeq;=224e bumpeq;=224f Cacute;=0106 cacute;=0107 capand;=2a44 capbrcup;=2a49 capcap;=2a4b cap;=2229 Cap;=22d2 capcup;=2a47 capdot;=2a40 CapitalDifferentialD;=2145 caps;=2229fe00 caret;=2041 caron;=02c7 Cayleys;=212d ccaps;=2a4d Ccaron;=010c ccaron;=010d Ccedil;=00c7 ccedil;=00e7 Ccirc;=0108 ccirc;=0109 Cconint;=2230 ccups;=2a4c " +
        "ccupssm;=2a50 Cdot;=010a cdot;=010b cedil;=00b8 Cedilla;=00b8 cemptyv;=29b2 cent;=00a2 centerdot;=00b7 CenterDot;=00b7 cfr;=d835dd20 Cfr;=212d CHcy;=0427 chcy;=0447 check;=2713 checkmark;=2713 Chi;=03a7 chi;=03c7 circ;=02c6 circeq;=2257 circlearrowleft;=21ba circlearrowright;=21bb circledast;=229b circledcirc;=229a circleddash;=229d CircleDot;=2299 circledR;=00ae circledS;=24c8 CircleMinus;=2296 CirclePlus;=2295 CircleTimes;=2297 cir;=25cb cirE;=29c3 cire;=2257 cirfnint;=2a10 cirmid;=2aef cirscir;=29c2 ClockwiseContourIntegral;=2232 CloseCurlyDoubleQuote;=201d CloseCurlyQuote;=2019 clubs;=2663 clubsuit;=2663 colon;=003a Colon;=2237 Colone;=2a74 colone;=2254 coloneq;=2254 comma;=002c commat;=0040 comp;=2201 compfn;=2218 complement;=2201 complexes;=2102 cong;=2245 congdot;=2a6d Congruent;=2261 conint;=222e Conint;=222f ContourIntegral;=222e copf;=d835dd54 Copf;=2102 coprod;=2210 Coproduct;=2210 copy;=00a9 COPY;=00a9 copysr;=2117 CounterClockwiseContourIntegral;=2233 crarr;=21b5 cross;=2717 Cross;=2a2f Cscr;=d835dc9e cscr;=d835dcb8 csub;=2acf csube;=2ad1 csup;=2ad0 csupe;=2ad2 ctdot;=22ef cudarrl;=2938 cudarrr;=2935 cuepr;=22de cuesc;=22df cularr;=21b6 cularrp;=293d cupbrcap;=2a48 cupcap;=2a46 CupCap;=224d cup;=222a Cup;=22d3 cupcup;=2a4a cupdot;=228d cupor;=2a45 cups;=222afe00 curarr;=21b7 curarrm;=293c curlyeqprec;=22de curlyeqsucc;=22df curlyvee;=22ce curlywedge;=22cf curren;=00a4 curvearrowleft;=21b6 curvearrowright;=21b7 cuvee;=22ce cuwed;=22cf cwconint;=2232 cwint;=2231 cylcty;=232d dagger;=2020 Dagger;=2021 daleth;=2138 darr;=2193 Darr;=21a1 dArr;=21d3 dash;=2010 Dashv;=2ae4 dashv;=22a3 dbkarow;=290f dblac;=02dd Dcaron;=010e dcaron;=010f Dcy;=0414 dcy;=0434 ddagger;=2021 ddarr;=21ca DD;=2145 dd;=2146 DDotrahd;=2911 ddotseq;=2a77 deg;=00b0 Del;=2207 Delta;=0394 delta;=03b4 demptyv;=29b1 dfisht;=297f Dfr;=d835dd07 dfr;=d835dd21 dHar;=2965 dharl;=21c3 dharr;=21c2 DiacriticalAcute;=00b4 DiacriticalDot;=02d9 DiacriticalDoubleAcute;=02dd DiacriticalGrave;=0060 DiacriticalTilde;=02dc diam;=22c4 diamond;=22c4 Diamond;=22c4 diamondsuit;=2666 diams;=2666 die;=00a8 DifferentialD;=2146 digamma;=03dd disin;=22f2 div;=00f7 divide;=00f7 divideontimes;=22c7 divonx;=22c7 DJcy;=0402 djcy;=0452 dlcorn;=231e dlcrop;=230d dollar;=0024 Dopf;=d835dd3b dopf;=d835dd55 Dot;=00a8 dot;=02d9 DotDot;=20dc doteq;=2250 doteqdot;=2251 DotEqual;=2250 dotminus;=2238 dotplus;=2214 dotsquare;=22a1 doublebarwedge;=2306 DoubleContourIntegral;=222f DoubleDot;=00a8 DoubleDownArrow;=21d3 DoubleLeftArrow;=21d0 DoubleLeftRightArrow;=21d4 DoubleLeftTee;=2ae4 DoubleLongLeftArrow;=27f8 DoubleLongLeftRightArrow;=27fa DoubleLongRightArrow;=27f9 DoubleRightArrow;=21d2 DoubleRightTee;=22a8 DoubleUpArrow;=21d1 DoubleUpDownArrow;=21d5 DoubleVerticalBar;=2225 DownArrowBar;=2913 downarrow;=2193 DownArrow;=2193 Downarrow;=21d3 DownArrowUpArrow;=21f5 DownBreve;=0311 downdownarrows;=21ca downharpoonleft;=21c3 downharpoonright;=21c2 DownLeftRightVector;=2950 DownLeftTeeVector;=295e " +
        "DownLeftVectorBar;=2956 DownLeftVector;=21bd DownRightTeeVector;=295f DownRightVectorBar;=2957 DownRightVector;=21c1 DownTeeArrow;=21a7 DownTee;=22a4 drbkarow;=2910 drcorn;=231f drcrop;=230c Dscr;=d835dc9f dscr;=d835dcb9 DScy;=0405 dscy;=0455 dsol;=29f6 Dstrok;=0110 dstrok;=0111 dtdot;=22f1 dtri;=25bf dtrif;=25be duarr;=21f5 duhar;=296f dwangle;=29a6 DZcy;=040f dzcy;=045f dzigrarr;=27ff Eacute;=00c9 eacute;=00e9 easter;=2a6e Ecaron;=011a ecaron;=011b Ecirc;=00ca ecirc;=00ea ecir;=2256 ecolon;=2255 Ecy;=042d ecy;=044d eDDot;=2a77 Edot;=0116 edot;=0117 eDot;=2251 ee;=2147 efDot;=2252 Efr;=d835dd08 efr;=d835dd22 eg;=2a9a Egrave;=00c8 egrave;=00e8 egs;=2a96 egsdot;=2a98 el;=2a99 Element;=2208 elinters;=23e7 ell;=2113 els;=2a95 elsdot;=2a97 Emacr;=0112 emacr;=0113 empty;=2205 emptyset;=2205 EmptySmallSquare;=25fb emptyv;=2205 EmptyVerySmallSquare;=25ab emsp13;=2004 emsp14;=2005 emsp;=2003 ENG;=014a eng;=014b ensp;=2002 Eogon;=0118 eogon;=0119 Eopf;=d835dd3c eopf;=d835dd56 epar;=22d5 eparsl;=29e3 eplus;=2a71 epsi;=03b5 Epsilon;=0395 epsilon;=03b5 epsiv;=03f5 eqcirc;=2256 eqcolon;=2255 eqsim;=2242 eqslantgtr;=2a96 eqslantless;=2a95 Equal;=2a75 equals;=003d EqualTilde;=2242 equest;=225f Equilibrium;=21cc equiv;=2261 equivDD;=2a78 eqvparsl;=29e5 erarr;=2971 erDot;=2253 escr;=212f Escr;=2130 esdot;=2250 Esim;=2a73 esim;=2242 Eta;=0397 eta;=03b7 ETH;=00d0 eth;=00f0 Euml;=00cb euml;=00eb euro;=20ac excl;=0021 exist;=2203 Exists;=2203 expectation;=2130 exponentiale;=2147 ExponentialE;=2147 fallingdotseq;=2252 Fcy;=0424 fcy;=0444 female;=2640 ffilig;=fb03 fflig;=fb00 ffllig;=fb04 Ffr;=d835dd09 ffr;=d835dd23 filig;=fb01 FilledSmallSquare;=25fc FilledVerySmallSquare;=25aa fjlig;=0066006a flat;=266d fllig;=fb02 fltns;=25b1 fnof;=0192 Fopf;=d835dd3d fopf;=d835dd57 forall;=2200 ForAll;=2200 fork;=22d4 forkv;=2ad9 Fouriertrf;=2131 fpartint;=2a0d frac12;=00bd frac13;=2153 frac14;=00bc frac15;=2155 frac16;=2159 frac18;=215b frac23;=2154 frac25;=2156 frac34;=00be frac35;=2157 frac38;=215c frac45;=2158 frac56;=215a frac58;=215d frac78;=215e frasl;=2044 frown;=2322 fscr;=d835dcbb Fscr;=2131 gacute;=01f5 Gamma;=0393 gamma;=03b3 Gammad;=03dc gammad;=03dd gap;=2a86 Gbreve;=011e gbreve;=011f Gcedil;=0122 Gcirc;=011c gcirc;=011d Gcy;=0413 gcy;=0433 Gdot;=0120 gdot;=0121 ge;=2265 gE;=2267 gEl;=2a8c gel;=22db geq;=2265 geqq;=2267 geqslant;=2a7e gescc;=2aa9 ges;=2a7e gesdot;=2a80 gesdoto;=2a82 gesdotol;=2a84 gesl;=22dbfe00 gesles;=2a94 Gfr;=d835dd0a gfr;=d835dd24 gg;=226b Gg;=22d9 ggg;=22d9 gimel;=2137 GJcy;=0403 gjcy;=0453 gla;=2aa5 gl;=2277 glE;=2a92 glj;=2aa4 gnap;=2a8a gnapprox;=2a8a gne;=2a88 gnE;=2269 gneq;=2a88 gneqq;=2269 gnsim;=22e7 Gopf;=d835dd3e gopf;=d835dd58 grave;=0060 GreaterEqual;=2265 GreaterEqualLess;=22db GreaterFullEqual;=2267 GreaterGreater;=2aa2 GreaterLess;=2277 GreaterSlantEqual;=2a7e GreaterTilde;=2273 Gscr;=d835dca2 gscr;=210a gsim;=2273 gsime;=2a8e gsiml;=2a90 gtcc;=2aa7 gtcir;=2a7a gt;=003e GT;=003e Gt;=226b gtdot;=22d7 gtlPar;=2995 gtquest;=2a7c " +
        "gtrapprox;=2a86 gtrarr;=2978 gtrdot;=22d7 gtreqless;=22db gtreqqless;=2a8c gtrless;=2277 gtrsim;=2273 gvertneqq;=2269fe00 gvnE;=2269fe00 Hacek;=02c7 hairsp;=200a half;=00bd hamilt;=210b HARDcy;=042a hardcy;=044a harrcir;=2948 harr;=2194 hArr;=21d4 harrw;=21ad Hat;=005e hbar;=210f Hcirc;=0124 hcirc;=0125 hearts;=2665 heartsuit;=2665 hellip;=2026 hercon;=22b9 hfr;=d835dd25 Hfr;=210c HilbertSpace;=210b hksearow;=2925 hkswarow;=2926 hoarr;=21ff homtht;=223b hookleftarrow;=21a9 hookrightarrow;=21aa hopf;=d835dd59 Hopf;=210d horbar;=2015 HorizontalLine;=2500 hscr;=d835dcbd Hscr;=210b hslash;=210f Hstrok;=0126 hstrok;=0127 HumpDownHump;=224e HumpEqual;=224f hybull;=2043 hyphen;=2010 Iacute;=00cd iacute;=00ed ic;=2063 Icirc;=00ce icirc;=00ee Icy;=0418 icy;=0438 Idot;=0130 IEcy;=0415 iecy;=0435 iexcl;=00a1 iff;=21d4 ifr;=d835dd26 Ifr;=2111 Igrave;=00cc igrave;=00ec ii;=2148 iiiint;=2a0c iiint;=222d iinfin;=29dc iiota;=2129 IJlig;=0132 ijlig;=0133 Imacr;=012a imacr;=012b image;=2111 ImaginaryI;=2148 imagline;=2110 imagpart;=2111 imath;=0131 Im;=2111 imof;=22b7 imped;=01b5 Implies;=21d2 incare;=2105 in;=2208 infin;=221e infintie;=29dd inodot;=0131 intcal;=22ba int;=222b Int;=222c integers;=2124 Integral;=222b intercal;=22ba Intersection;=22c2 intlarhk;=2a17 intprod;=2a3c InvisibleComma;=2063 InvisibleTimes;=2062 IOcy;=0401 iocy;=0451 Iogon;=012e iogon;=012f Iopf;=d835dd40 iopf;=d835dd5a Iota;=0399 iota;=03b9 iprod;=2a3c iquest;=00bf iscr;=d835dcbe Iscr;=2110 isin;=2208 isindot;=22f5 isinE;=22f9 isins;=22f4 isinsv;=22f3 isinv;=2208 it;=2062 Itilde;=0128 itilde;=0129 Iukcy;=0406 iukcy;=0456 Iuml;=00cf iuml;=00ef Jcirc;=0134 jcirc;=0135 Jcy;=0419 jcy;=0439 Jfr;=d835dd0d jfr;=d835dd27 jmath;=0237 Jopf;=d835dd41 jopf;=d835dd5b Jscr;=d835dca5 jscr;=d835dcbf Jsercy;=0408 jsercy;=0458 Jukcy;=0404 jukcy;=0454 Kappa;=039a kappa;=03ba kappav;=03f0 Kcedil;=0136 kcedil;=0137 Kcy;=041a kcy;=043a Kfr;=d835dd0e kfr;=d835dd28 kgreen;=0138 KHcy;=0425 khcy;=0445 KJcy;=040c kjcy;=045c Kopf;=d835dd42 kopf;=d835dd5c Kscr;=d835dca6 kscr;=d835dcc0 lAarr;=21da Lacute;=0139 lacute;=013a laemptyv;=29b4 lagran;=2112 Lambda;=039b lambda;=03bb lang;=27e8 Lang;=27ea langd;=2991 langle;=27e8 lap;=2a85 Laplacetrf;=2112 laquo;=00ab larrb;=21e4 larrbfs;=291f larr;=2190 Larr;=219e lArr;=21d0 larrfs;=291d larrhk;=21a9 larrlp;=21ab larrpl;=2939 larrsim;=2973 larrtl;=21a2 latail;=2919 lAtail;=291b lat;=2aab late;=2aad lates;=2aadfe00 lbarr;=290c lBarr;=290e lbbrk;=2772 lbrace;=007b lbrack;=005b lbrke;=298b lbrksld;=298f lbrkslu;=298d Lcaron;=013d lcaron;=013e Lcedil;=013b lcedil;=013c lceil;=2308 lcub;=007b Lcy;=041b lcy;=043b ldca;=2936 ldquo;=201c ldquor;=201e ldrdhar;=2967 ldrushar;=294b ldsh;=21b2 le;=2264 lE;=2266 LeftAngleBracket;=27e8 LeftArrowBar;=21e4 leftarrow;=2190 LeftArrow;=2190 Leftarrow;=21d0 LeftArrowRightArrow;=21c6 leftarrowtail;=21a2 LeftCeiling;=2308 LeftDoubleBracket;=27e6 LeftDownTeeVector;=2961 LeftDownVectorBar;=2959 LeftDownVector;=21c3 LeftFloor;=230a " +
        "leftharpoondown;=21bd leftharpoonup;=21bc leftleftarrows;=21c7 leftrightarrow;=2194 LeftRightArrow;=2194 Leftrightarrow;=21d4 leftrightarrows;=21c6 leftrightharpoons;=21cb leftrightsquigarrow;=21ad LeftRightVector;=294e LeftTeeArrow;=21a4 LeftTee;=22a3 LeftTeeVector;=295a leftthreetimes;=22cb LeftTriangleBar;=29cf LeftTriangle;=22b2 LeftTriangleEqual;=22b4 LeftUpDownVector;=2951 LeftUpTeeVector;=2960 LeftUpVectorBar;=2958 LeftUpVector;=21bf LeftVectorBar;=2952 LeftVector;=21bc lEg;=2a8b leg;=22da leq;=2264 leqq;=2266 leqslant;=2a7d lescc;=2aa8 les;=2a7d lesdot;=2a7f lesdoto;=2a81 lesdotor;=2a83 lesg;=22dafe00 lesges;=2a93 lessapprox;=2a85 lessdot;=22d6 lesseqgtr;=22da lesseqqgtr;=2a8b LessEqualGreater;=22da LessFullEqual;=2266 LessGreater;=2276 lessgtr;=2276 LessLess;=2aa1 lesssim;=2272 LessSlantEqual;=2a7d LessTilde;=2272 lfisht;=297c lfloor;=230a Lfr;=d835dd0f lfr;=d835dd29 lg;=2276 lgE;=2a91 lHar;=2962 lhard;=21bd lharu;=21bc lharul;=296a lhblk;=2584 LJcy;=0409 ljcy;=0459 llarr;=21c7 ll;=226a Ll;=22d8 llcorner;=231e Lleftarrow;=21da llhard;=296b lltri;=25fa Lmidot;=013f lmidot;=0140 lmoustache;=23b0 lmoust;=23b0 lnap;=2a89 lnapprox;=2a89 lne;=2a87 lnE;=2268 lneq;=2a87 lneqq;=2268 lnsim;=22e6 loang;=27ec loarr;=21fd lobrk;=27e6 longleftarrow;=27f5 LongLeftArrow;=27f5 Longleftarrow;=27f8 longleftrightarrow;=27f7 LongLeftRightArrow;=27f7 Longleftrightarrow;=27fa longmapsto;=27fc longrightarrow;=27f6 LongRightArrow;=27f6 Longrightarrow;=27f9 looparrowleft;=21ab looparrowright;=21ac lopar;=2985 Lopf;=d835dd43 lopf;=d835dd5d loplus;=2a2d lotimes;=2a34 lowast;=2217 lowbar;=005f LowerLeftArrow;=2199 LowerRightArrow;=2198 loz;=25ca lozenge;=25ca lozf;=29eb lpar;=0028 lparlt;=2993 lrarr;=21c6 lrcorner;=231f lrhar;=21cb lrhard;=296d lrm;=200e lrtri;=22bf lsaquo;=2039 lscr;=d835dcc1 Lscr;=2112 lsh;=21b0 Lsh;=21b0 lsim;=2272 lsime;=2a8d lsimg;=2a8f lsqb;=005b lsquo;=2018 lsquor;=201a Lstrok;=0141 lstrok;=0142 ltcc;=2aa6 ltcir;=2a79 lt;=003c LT;=003c Lt;=226a ltdot;=22d6 lthree;=22cb ltimes;=22c9 ltlarr;=2976 ltquest;=2a7b ltri;=25c3 ltrie;=22b4 ltrif;=25c2 ltrPar;=2996 lurdshar;=294a luruhar;=2966 lvertneqq;=2268fe00 lvnE;=2268fe00 macr;=00af male;=2642 malt;=2720 maltese;=2720 Map;=2905 map;=21a6 mapsto;=21a6 mapstodown;=21a7 mapstoleft;=21a4 mapstoup;=21a5 marker;=25ae mcomma;=2a29 Mcy;=041c mcy;=043c mdash;=2014 mDDot;=223a measuredangle;=2221 MediumSpace;=205f Mellintrf;=2133 Mfr;=d835dd10 mfr;=d835dd2a mho;=2127 micro;=00b5 midast;=002a midcir;=2af0 mid;=2223 middot;=00b7 minusb;=229f minus;=2212 minusd;=2238 minusdu;=2a2a MinusPlus;=2213 mlcp;=2adb mldr;=2026 mnplus;=2213 models;=22a7 Mopf;=d835dd44 mopf;=d835dd5e mp;=2213 mscr;=d835dcc2 Mscr;=2133 mstpos;=223e Mu;=039c mu;=03bc multimap;=22b8 mumap;=22b8 nabla;=2207 Nacute;=0143 nacute;=0144 nang;=222020d2 nap;=2249 napE;=2a700338 napid;=224b0338 napos;=0149 napprox;=2249 natural;=266e naturals;=2115 natur;=266e nbsp;=00a0 nbump;=224e0338 nbumpe;=224f0338 ncap;=2a43 Ncaron;=0147 ncaron;=0148 " +
        "Ncedil;=0145 ncedil;=0146 ncong;=2247 ncongdot;=2a6d0338 ncup;=2a42 Ncy;=041d ncy;=043d ndash;=2013 nearhk;=2924 nearr;=2197 neArr;=21d7 nearrow;=2197 ne;=2260 nedot;=22500338 NegativeMediumSpace;=200b NegativeThickSpace;=200b NegativeThinSpace;=200b NegativeVeryThinSpace;=200b nequiv;=2262 nesear;=2928 nesim;=22420338 NestedGreaterGreater;=226b NestedLessLess;=226a NewLine;=000a nexist;=2204 nexists;=2204 Nfr;=d835dd11 nfr;=d835dd2b ngE;=22670338 nge;=2271 ngeq;=2271 ngeqq;=22670338 ngeqslant;=2a7e0338 nges;=2a7e0338 nGg;=22d90338 ngsim;=2275 nGt;=226b20d2 ngt;=226f ngtr;=226f nGtv;=226b0338 nharr;=21ae nhArr;=21ce nhpar;=2af2 ni;=220b nis;=22fc nisd;=22fa niv;=220b NJcy;=040a njcy;=045a nlarr;=219a nlArr;=21cd nldr;=2025 nlE;=22660338 nle;=2270 nleftarrow;=219a nLeftarrow;=21cd nleftrightarrow;=21ae nLeftrightarrow;=21ce nleq;=2270 nleqq;=22660338 nleqslant;=2a7d0338 nles;=2a7d0338 nless;=226e nLl;=22d80338 nlsim;=2274 nLt;=226a20d2 nlt;=226e nltri;=22ea nltrie;=22ec nLtv;=226a0338 nmid;=2224 NoBreak;=2060 NonBreakingSpace;=00a0 nopf;=d835dd5f Nopf;=2115 Not;=2aec not;=00ac NotCongruent;=2262 NotCupCap;=226d NotDoubleVerticalBar;=2226 NotElement;=2209 NotEqual;=2260 NotEqualTilde;=22420338 NotExists;=2204 NotGreater;=226f NotGreaterEqual;=2271 NotGreaterFullEqual;=22670338 NotGreaterGreater;=226b0338 NotGreaterLess;=2279 NotGreaterSlantEqual;=2a7e0338 NotGreaterTilde;=2275 NotHumpDownHump;=224e0338 NotHumpEqual;=224f0338 notin;=2209 notindot;=22f50338 notinE;=22f90338 notinva;=2209 notinvb;=22f7 notinvc;=22f6 NotLeftTriangleBar;=29cf0338 NotLeftTriangle;=22ea NotLeftTriangleEqual;=22ec NotLess;=226e NotLessEqual;=2270 NotLessGreater;=2278 NotLessLess;=226a0338 NotLessSlantEqual;=2a7d0338 NotLessTilde;=2274 NotNestedGreaterGreater;=2aa20338 NotNestedLessLess;=2aa10338 notni;=220c notniva;=220c notnivb;=22fe notnivc;=22fd NotPrecedes;=2280 NotPrecedesEqual;=2aaf0338 NotPrecedesSlantEqual;=22e0 NotReverseElement;=220c NotRightTriangleBar;=29d00338 NotRightTriangle;=22eb NotRightTriangleEqual;=22ed NotSquareSubset;=228f0338 NotSquareSubsetEqual;=22e2 NotSquareSuperset;=22900338 NotSquareSupersetEqual;=22e3 NotSubset;=228220d2 NotSubsetEqual;=2288 NotSucceeds;=2281 NotSucceedsEqual;=2ab00338 NotSucceedsSlantEqual;=22e1 NotSucceedsTilde;=227f0338 NotSuperset;=228320d2 NotSupersetEqual;=2289 NotTilde;=2241 NotTildeEqual;=2244 NotTildeFullEqual;=2247 NotTildeTilde;=2249 NotVerticalBar;=2224 nparallel;=2226 npar;=2226 nparsl;=2afd20e5 npart;=22020338 npolint;=2a14 npr;=2280 nprcue;=22e0 nprec;=2280 npreceq;=2aaf0338 npre;=2aaf0338 nrarrc;=29330338 nrarr;=219b nrArr;=21cf nrarrw;=219d0338 nrightarrow;=219b nRightarrow;=21cf nrtri;=22eb nrtrie;=22ed nsc;=2281 nsccue;=22e1 nsce;=2ab00338 Nscr;=d835dca9 nscr;=d835dcc3 nshortmid;=2224 nshortparallel;=2226 nsim;=2241 nsime;=2244 nsimeq;=2244 nsmid;=2224 nspar;=2226 nsqsube;=22e2 nsqsupe;=22e3 nsub;=2284 nsubE;=2ac50338 nsube;=2288 nsubset;=228220d2 nsubseteq;=2288 nsubseteqq;=2ac50338 nsucc;=2281 " +
        "nsucceq;=2ab00338 nsup;=2285 nsupE;=2ac60338 nsupe;=2289 nsupset;=228320d2 nsupseteq;=2289 nsupseteqq;=2ac60338 ntgl;=2279 Ntilde;=00d1 ntilde;=00f1 ntlg;=2278 ntriangleleft;=22ea ntrianglelefteq;=22ec ntriangleright;=22eb ntrianglerighteq;=22ed Nu;=039d nu;=03bd num;=0023 numero;=2116 numsp;=2007 nvap;=224d20d2 nvdash;=22ac nvDash;=22ad nVdash;=22ae nVDash;=22af nvge;=226520d2 nvgt;=003e20d2 nvHarr;=2904 nvinfin;=29de nvlArr;=2902 nvle;=226420d2 nvlt;=003c20d2 nvltrie;=22b420d2 nvrArr;=2903 nvrtrie;=22b520d2 nvsim;=223c20d2 nwarhk;=2923 nwarr;=2196 nwArr;=21d6 nwarrow;=2196 nwnear;=2927 Oacute;=00d3 oacute;=00f3 oast;=229b Ocirc;=00d4 ocirc;=00f4 ocir;=229a Ocy;=041e ocy;=043e odash;=229d Odblac;=0150 odblac;=0151 odiv;=2a38 odot;=2299 odsold;=29bc OElig;=0152 oelig;=0153 ofcir;=29bf Ofr;=d835dd12 ofr;=d835dd2c ogon;=02db Ograve;=00d2 ograve;=00f2 ogt;=29c1 ohbar;=29b5 ohm;=03a9 oint;=222e olarr;=21ba olcir;=29be olcross;=29bb oline;=203e olt;=29c0 Omacr;=014c omacr;=014d Omega;=03a9 omega;=03c9 Omicron;=039f omicron;=03bf omid;=29b6 ominus;=2296 Oopf;=d835dd46 oopf;=d835dd60 opar;=29b7 OpenCurlyDoubleQuote;=201c OpenCurlyQuote;=2018 operp;=29b9 oplus;=2295 orarr;=21bb Or;=2a54 or;=2228 ord;=2a5d order;=2134 orderof;=2134 ordf;=00aa ordm;=00ba origof;=22b6 oror;=2a56 orslope;=2a57 orv;=2a5b oS;=24c8 Oscr;=d835dcaa oscr;=2134 Oslash;=00d8 oslash;=00f8 osol;=2298 Otilde;=00d5 otilde;=00f5 otimesas;=2a36 Otimes;=2a37 otimes;=2297 Ouml;=00d6 ouml;=00f6 ovbar;=233d OverBar;=203e OverBrace;=23de OverBracket;=23b4 OverParenthesis;=23dc para;=00b6 parallel;=2225 par;=2225 parsim;=2af3 parsl;=2afd part;=2202 PartialD;=2202 Pcy;=041f pcy;=043f percnt;=0025 period;=002e permil;=2030 perp;=22a5 pertenk;=2031 Pfr;=d835dd13 pfr;=d835dd2d Phi;=03a6 phi;=03c6 phiv;=03d5 phmmat;=2133 phone;=260e Pi;=03a0 pi;=03c0 pitchfork;=22d4 piv;=03d6 planck;=210f planckh;=210e plankv;=210f plusacir;=2a23 plusb;=229e pluscir;=2a22 plus;=002b plusdo;=2214 plusdu;=2a25 pluse;=2a72 PlusMinus;=00b1 plusmn;=00b1 plussim;=2a26 plustwo;=2a27 pm;=00b1 Poincareplane;=210c pointint;=2a15 popf;=d835dd61 Popf;=2119 pound;=00a3 prap;=2ab7 Pr;=2abb pr;=227a prcue;=227c precapprox;=2ab7 prec;=227a preccurlyeq;=227c Precedes;=227a PrecedesEqual;=2aaf PrecedesSlantEqual;=227c PrecedesTilde;=227e preceq;=2aaf precnapprox;=2ab9 precneqq;=2ab5 precnsim;=22e8 pre;=2aaf prE;=2ab3 precsim;=227e prime;=2032 Prime;=2033 primes;=2119 prnap;=2ab9 prnE;=2ab5 prnsim;=22e8 prod;=220f Product;=220f profalar;=232e profline;=2312 profsurf;=2313 prop;=221d Proportional;=221d Proportion;=2237 propto;=221d prsim;=227e prurel;=22b0 Pscr;=d835dcab pscr;=d835dcc5 Psi;=03a8 psi;=03c8 puncsp;=2008 Qfr;=d835dd14 qfr;=d835dd2e qint;=2a0c qopf;=d835dd62 Qopf;=211a qprime;=2057 Qscr;=d835dcac qscr;=d835dcc6 quaternions;=210d quatint;=2a16 quest;=003f questeq;=225f quot;=0022 QUOT;=0022 rAarr;=21db race;=223d0331 Racute;=0154 racute;=0155 radic;=221a raemptyv;=29b3 rang;=27e9 Rang;=27eb rangd;=2992 range;=29a5 " +
        "rangle;=27e9 raquo;=00bb rarrap;=2975 rarrb;=21e5 rarrbfs;=2920 rarrc;=2933 rarr;=2192 Rarr;=21a0 rArr;=21d2 rarrfs;=291e rarrhk;=21aa rarrlp;=21ac rarrpl;=2945 rarrsim;=2974 Rarrtl;=2916 rarrtl;=21a3 rarrw;=219d ratail;=291a rAtail;=291c ratio;=2236 rationals;=211a rbarr;=290d rBarr;=290f RBarr;=2910 rbbrk;=2773 rbrace;=007d rbrack;=005d rbrke;=298c rbrksld;=298e rbrkslu;=2990 Rcaron;=0158 rcaron;=0159 Rcedil;=0156 rcedil;=0157 rceil;=2309 rcub;=007d Rcy;=0420 rcy;=0440 rdca;=2937 rdldhar;=2969 rdquo;=201d rdquor;=201d rdsh;=21b3 real;=211c realine;=211b realpart;=211c reals;=211d Re;=211c rect;=25ad reg;=00ae REG;=00ae ReverseElement;=220b ReverseEquilibrium;=21cb ReverseUpEquilibrium;=296f rfisht;=297d rfloor;=230b rfr;=d835dd2f Rfr;=211c rHar;=2964 rhard;=21c1 rharu;=21c0 rharul;=296c Rho;=03a1 rho;=03c1 rhov;=03f1 RightAngleBracket;=27e9 RightArrowBar;=21e5 rightarrow;=2192 RightArrow;=2192 Rightarrow;=21d2 RightArrowLeftArrow;=21c4 rightarrowtail;=21a3 RightCeiling;=2309 RightDoubleBracket;=27e7 RightDownTeeVector;=295d RightDownVectorBar;=2955 RightDownVector;=21c2 RightFloor;=230b rightharpoondown;=21c1 rightharpoonup;=21c0 rightleftarrows;=21c4 rightleftharpoons;=21cc rightrightarrows;=21c9 rightsquigarrow;=219d RightTeeArrow;=21a6 RightTee;=22a2 RightTeeVector;=295b rightthreetimes;=22cc RightTriangleBar;=29d0 RightTriangle;=22b3 RightTriangleEqual;=22b5 RightUpDownVector;=294f RightUpTeeVector;=295c RightUpVectorBar;=2954 RightUpVector;=21be RightVectorBar;=2953 RightVector;=21c0 ring;=02da risingdotseq;=2253 rlarr;=21c4 rlhar;=21cc rlm;=200f rmoustache;=23b1 rmoust;=23b1 rnmid;=2aee roang;=27ed roarr;=21fe robrk;=27e7 ropar;=2986 ropf;=d835dd63 Ropf;=211d roplus;=2a2e rotimes;=2a35 RoundImplies;=2970 rpar;=0029 rpargt;=2994 rppolint;=2a12 rrarr;=21c9 Rrightarrow;=21db rsaquo;=203a rscr;=d835dcc7 Rscr;=211b rsh;=21b1 Rsh;=21b1 rsqb;=005d rsquo;=2019 rsquor;=2019 rthree;=22cc rtimes;=22ca rtri;=25b9 rtrie;=22b5 rtrif;=25b8 rtriltri;=29ce RuleDelayed;=29f4 ruluhar;=2968 rx;=211e Sacute;=015a sacute;=015b sbquo;=201a scap;=2ab8 Scaron;=0160 scaron;=0161 Sc;=2abc sc;=227b sccue;=227d sce;=2ab0 scE;=2ab4 Scedil;=015e scedil;=015f Scirc;=015c scirc;=015d scnap;=2aba scnE;=2ab6 scnsim;=22e9 scpolint;=2a13 scsim;=227f Scy;=0421 scy;=0441 sdotb;=22a1 sdot;=22c5 sdote;=2a66 searhk;=2925 searr;=2198 seArr;=21d8 searrow;=2198 sect;=00a7 semi;=003b seswar;=2929 setminus;=2216 setmn;=2216 sext;=2736 Sfr;=d835dd16 sfr;=d835dd30 sfrown;=2322 sharp;=266f SHCHcy;=0429 shchcy;=0449 SHcy;=0428 shcy;=0448 ShortDownArrow;=2193 ShortLeftArrow;=2190 shortmid;=2223 shortparallel;=2225 ShortRightArrow;=2192 ShortUpArrow;=2191 shy;=00ad Sigma;=03a3 sigma;=03c3 sigmaf;=03c2 sigmav;=03c2 sim;=223c simdot;=2a6a sime;=2243 simeq;=2243 simg;=2a9e simgE;=2aa0 siml;=2a9d simlE;=2a9f simne;=2246 simplus;=2a24 simrarr;=2972 slarr;=2190 SmallCircle;=2218 smallsetminus;=2216 smashp;=2a33 smeparsl;=29e4 smid;=2223 smile;=2323 smt;=2aaa smte;=2aac smtes;=2aacfe00 " +
        "SOFTcy;=042c softcy;=044c solbar;=233f solb;=29c4 sol;=002f Sopf;=d835dd4a sopf;=d835dd64 spades;=2660 spadesuit;=2660 spar;=2225 sqcap;=2293 sqcaps;=2293fe00 sqcup;=2294 sqcups;=2294fe00 Sqrt;=221a sqsub;=228f sqsube;=2291 sqsubset;=228f sqsubseteq;=2291 sqsup;=2290 sqsupe;=2292 sqsupset;=2290 sqsupseteq;=2292 square;=25a1 Square;=25a1 SquareIntersection;=2293 SquareSubset;=228f SquareSubsetEqual;=2291 SquareSuperset;=2290 SquareSupersetEqual;=2292 SquareUnion;=2294 squarf;=25aa squ;=25a1 squf;=25aa srarr;=2192 Sscr;=d835dcae sscr;=d835dcc8 ssetmn;=2216 ssmile;=2323 sstarf;=22c6 Star;=22c6 star;=2606 starf;=2605 straightepsilon;=03f5 straightphi;=03d5 strns;=00af sub;=2282 Sub;=22d0 subdot;=2abd subE;=2ac5 sube;=2286 subedot;=2ac3 submult;=2ac1 subnE;=2acb subne;=228a subplus;=2abf subrarr;=2979 subset;=2282 Subset;=22d0 subseteq;=2286 subseteqq;=2ac5 SubsetEqual;=2286 subsetneq;=228a subsetneqq;=2acb subsim;=2ac7 subsub;=2ad5 subsup;=2ad3 succapprox;=2ab8 succ;=227b succcurlyeq;=227d Succeeds;=227b SucceedsEqual;=2ab0 SucceedsSlantEqual;=227d SucceedsTilde;=227f succeq;=2ab0 succnapprox;=2aba succneqq;=2ab6 succnsim;=22e9 succsim;=227f SuchThat;=220b sum;=2211 Sum;=2211 sung;=266a sup1;=00b9 sup2;=00b2 sup3;=00b3 sup;=2283 Sup;=22d1 supdot;=2abe supdsub;=2ad8 supE;=2ac6 supe;=2287 supedot;=2ac4 Superset;=2283 SupersetEqual;=2287 suphsol;=27c9 suphsub;=2ad7 suplarr;=297b supmult;=2ac2 supnE;=2acc supne;=228b supplus;=2ac0 supset;=2283 Supset;=22d1 supseteq;=2287 supseteqq;=2ac6 supsetneq;=228b supsetneqq;=2acc supsim;=2ac8 supsub;=2ad4 supsup;=2ad6 swarhk;=2926 swarr;=2199 swArr;=21d9 swarrow;=2199 swnwar;=292a szlig;=00df Tab;=0009 target;=2316 Tau;=03a4 tau;=03c4 tbrk;=23b4 Tcaron;=0164 tcaron;=0165 Tcedil;=0162 tcedil;=0163 Tcy;=0422 tcy;=0442 tdot;=20db telrec;=2315 Tfr;=d835dd17 tfr;=d835dd31 there4;=2234 therefore;=2234 Therefore;=2234 Theta;=0398 theta;=03b8 thetasym;=03d1 thetav;=03d1 thickapprox;=2248 thicksim;=223c ThickSpace;=205f200a ThinSpace;=2009 thinsp;=2009 thkap;=2248 thksim;=223c THORN;=00de thorn;=00fe tilde;=02dc Tilde;=223c TildeEqual;=2243 TildeFullEqual;=2245 TildeTilde;=2248 timesbar;=2a31 timesb;=22a0 times;=00d7 timesd;=2a30 tint;=222d toea;=2928 topbot;=2336 topcir;=2af1 top;=22a4 Topf;=d835dd4b topf;=d835dd65 topfork;=2ada tosa;=2929 tprime;=2034 trade;=2122 TRADE;=2122 triangle;=25b5 triangledown;=25bf triangleleft;=25c3 trianglelefteq;=22b4 triangleq;=225c triangleright;=25b9 trianglerighteq;=22b5 tridot;=25ec trie;=225c triminus;=2a3a TripleDot;=20db triplus;=2a39 trisb;=29cd tritime;=2a3b trpezium;=23e2 Tscr;=d835dcaf tscr;=d835dcc9 TScy;=0426 tscy;=0446 TSHcy;=040b tshcy;=045b Tstrok;=0166 tstrok;=0167 twixt;=226c twoheadleftarrow;=219e twoheadrightarrow;=21a0 Uacute;=00da uacute;=00fa uarr;=2191 Uarr;=219f uArr;=21d1 Uarrocir;=2949 Ubrcy;=040e ubrcy;=045e Ubreve;=016c ubreve;=016d Ucirc;=00db ucirc;=00fb Ucy;=0423 ucy;=0443 udarr;=21c5 Udblac;=0170 udblac;=0171 udhar;=296e ufisht;=297e Ufr;=d835dd18 " +
        "ufr;=d835dd32 Ugrave;=00d9 ugrave;=00f9 uHar;=2963 uharl;=21bf uharr;=21be uhblk;=2580 ulcorn;=231c ulcorner;=231c ulcrop;=230f ultri;=25f8 Umacr;=016a umacr;=016b uml;=00a8 UnderBar;=005f UnderBrace;=23df UnderBracket;=23b5 UnderParenthesis;=23dd Union;=22c3 UnionPlus;=228e Uogon;=0172 uogon;=0173 Uopf;=d835dd4c uopf;=d835dd66 UpArrowBar;=2912 uparrow;=2191 UpArrow;=2191 Uparrow;=21d1 UpArrowDownArrow;=21c5 updownarrow;=2195 UpDownArrow;=2195 Updownarrow;=21d5 UpEquilibrium;=296e upharpoonleft;=21bf upharpoonright;=21be uplus;=228e UpperLeftArrow;=2196 UpperRightArrow;=2197 upsi;=03c5 Upsi;=03d2 upsih;=03d2 Upsilon;=03a5 upsilon;=03c5 UpTeeArrow;=21a5 UpTee;=22a5 upuparrows;=21c8 urcorn;=231d urcorner;=231d urcrop;=230e Uring;=016e uring;=016f urtri;=25f9 Uscr;=d835dcb0 uscr;=d835dcca utdot;=22f0 Utilde;=0168 utilde;=0169 utri;=25b5 utrif;=25b4 uuarr;=21c8 Uuml;=00dc uuml;=00fc uwangle;=29a7 vangrt;=299c varepsilon;=03f5 varkappa;=03f0 varnothing;=2205 varphi;=03d5 varpi;=03d6 varpropto;=221d varr;=2195 vArr;=21d5 varrho;=03f1 varsigma;=03c2 varsubsetneq;=228afe00 varsubsetneqq;=2acbfe00 varsupsetneq;=228bfe00 varsupsetneqq;=2accfe00 vartheta;=03d1 vartriangleleft;=22b2 vartriangleright;=22b3 vBar;=2ae8 Vbar;=2aeb vBarv;=2ae9 Vcy;=0412 vcy;=0432 vdash;=22a2 vDash;=22a8 Vdash;=22a9 VDash;=22ab Vdashl;=2ae6 veebar;=22bb vee;=2228 Vee;=22c1 veeeq;=225a vellip;=22ee verbar;=007c Verbar;=2016 vert;=007c Vert;=2016 VerticalBar;=2223 VerticalLine;=007c VerticalSeparator;=2758 VerticalTilde;=2240 VeryThinSpace;=200a Vfr;=d835dd19 vfr;=d835dd33 vltri;=22b2 vnsub;=228220d2 vnsup;=228320d2 Vopf;=d835dd4d vopf;=d835dd67 vprop;=221d vrtri;=22b3 Vscr;=d835dcb1 vscr;=d835dccb vsubnE;=2acbfe00 vsubne;=228afe00 vsupnE;=2accfe00 vsupne;=228bfe00 Vvdash;=22aa vzigzag;=299a Wcirc;=0174 wcirc;=0175 wedbar;=2a5f wedge;=2227 Wedge;=22c0 wedgeq;=2259 weierp;=2118 Wfr;=d835dd1a wfr;=d835dd34 Wopf;=d835dd4e wopf;=d835dd68 wp;=2118 wr;=2240 wreath;=2240 Wscr;=d835dcb2 wscr;=d835dccc xcap;=22c2 xcirc;=25ef xcup;=22c3 xdtri;=25bd Xfr;=d835dd1b xfr;=d835dd35 xharr;=27f7 xhArr;=27fa Xi;=039e xi;=03be xlarr;=27f5 xlArr;=27f8 xmap;=27fc xnis;=22fb xodot;=2a00 Xopf;=d835dd4f xopf;=d835dd69 xoplus;=2a01 xotime;=2a02 xrarr;=27f6 xrArr;=27f9 Xscr;=d835dcb3 xscr;=d835dccd xsqcup;=2a06 xuplus;=2a04 xutri;=25b3 xvee;=22c1 xwedge;=22c0 Yacute;=00dd yacute;=00fd YAcy;=042f yacy;=044f Ycirc;=0176 ycirc;=0177 Ycy;=042b ycy;=044b yen;=00a5 Yfr;=d835dd1c yfr;=d835dd36 YIcy;=0407 yicy;=0457 Yopf;=d835dd50 yopf;=d835dd6a Yscr;=d835dcb4 yscr;=d835dcce YUcy;=042e yucy;=044e yuml;=00ff Yuml;=0178 Zacute;=0179 zacute;=017a Zcaron;=017d zcaron;=017e Zcy;=0417 zcy;=0437 Zdot;=017b zdot;=017c zeetrf;=2128 ZeroWidthSpace;=200b Zeta;=0396 zeta;=03b6 zfr;=d835dd37 Zfr;=2128 ZHcy;=0416 zhcy;=0436 zigrarr;=21dd zopf;=d835dd6b Zopf;=2124 Zscr;=d835dcb5 zscr;=d835dccf zwj;=200d zwnj;=200c Aacute=00c1 aacute=00e1 Acirc=00c2 acirc=00e2 acute=00b4 AElig=00c6 aelig=00e6 Agrave=00c0 agrave=00e0 amp=0026 " +
        "AMP=0026 Aring=00c5 aring=00e5 Atilde=00c3 atilde=00e3 Auml=00c4 auml=00e4 brvbar=00a6 Ccedil=00c7 ccedil=00e7 cedil=00b8 cent=00a2 copy=00a9 COPY=00a9 curren=00a4 deg=00b0 divide=00f7 Eacute=00c9 eacute=00e9 Ecirc=00ca ecirc=00ea Egrave=00c8 egrave=00e8 ETH=00d0 eth=00f0 Euml=00cb euml=00eb frac12=00bd frac14=00bc frac34=00be gt=003e GT=003e Iacute=00cd iacute=00ed Icirc=00ce icirc=00ee iexcl=00a1 Igrave=00cc igrave=00ec iquest=00bf Iuml=00cf iuml=00ef laquo=00ab lt=003c LT=003c macr=00af micro=00b5 middot=00b7 nbsp=00a0 not=00ac Ntilde=00d1 ntilde=00f1 Oacute=00d3 oacute=00f3 Ocirc=00d4 ocirc=00f4 Ograve=00d2 ograve=00f2 ordf=00aa ordm=00ba Oslash=00d8 oslash=00f8 Otilde=00d5 otilde=00f5 Ouml=00d6 ouml=00f6 para=00b6 plusmn=00b1 pound=00a3 quot=0022 QUOT=0022 raquo=00bb reg=00ae REG=00ae sect=00a7 shy=00ad sup1=00b9 sup2=00b2 sup3=00b3 szlig=00df THORN=00de thorn=00fe times=00d7 Uacute=00da uacute=00fa Ucirc=00db ucirc=00fb Ugrave=00d9 ugrave=00f9 uml=00a8 Uuml=00dc uuml=00fc Yacute=00dd yacute=00fd yen=00a5 yuml=00ff";
    static Dictionary<string, string> ent;
    static int entMax;
    static void LoadEnt()
    {
        var d = new Dictionary<string, string>(StringComparer.Ordinal);
        int mx = 0;
        foreach (string e in ENTITIES.Split(' '))
        {
            int k = e.IndexOf('=');
            if (k <= 0) continue;
            var sb = new StringBuilder();
            for (int i = k + 1; i + 4 <= e.Length; i += 4) sb.Append((char)int.Parse(e.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            d[e.Substring(0, k)] = sb.ToString();
            if (k > mx) mx = k;
        }
        entMax = mx; ent = d;
    }
    static readonly int[] C1 = { 0x20AC, 0, 0x201A, 0x0192, 0x201E, 0x2026, 0x2020, 0x2021, 0x02C6, 0x2030, 0x0160, 0x2039, 0x0152, 0, 0x017D, 0,
        0, 0x2018, 0x2019, 0x201C, 0x201D, 0x2022, 0x2013, 0x2014, 0x02DC, 0x2122, 0x0161, 0x203A, 0x0153, 0, 0x017E, 0x0178 };
    static bool Alnum(char c) { return c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9'; }

    /// <summary>
    /// JS 의 htmlUnescape (textarea.innerHTML 에 넣고 value 를 읽는 것) 와 같다: HTML 글자 참조(&amp;amp; &amp;#39; &amp;#x41; …)를 풀고,
    /// 브라우저(Chromium)처럼 CR·CRLF 는 LF 로 바꾸고 NUL 글자는 버린다. 태그처럼 보이는 글(&lt;b&gt;, &lt;/textarea&gt;)은 글자 그대로 둔다.
    /// </summary>
    public static string HtmlUnesc(string t)
    {
        if (ent == null) LoadEnt();
        if (t.IndexOf('\r') >= 0) t = t.Replace("\r\n", "\n").Replace('\r', '\n');
        var sb = new StringBuilder(t.Length);
        int n = t.Length;
        bool cr = false;
        for (int i = 0; i < n; i++)
        {
            char c = t[i];
            if (c == '\0') continue; // Chromium 은 innerHTML 로 들어온 NUL 을 버린다 (&#0; 은 U+FFFD)
            if (c != '&' || i + 1 >= n) { sb.Append(c); continue; }
            char d = t[i + 1];
            if (d == '#')
            {
                int j = i + 2; bool hex = false;
                if (j < n && (t[j] == 'x' || t[j] == 'X')) { hex = true; j++; }
                int ds = j; long v = 0;
                while (j < n)
                {
                    int h = hex ? Hex(t[j]) : (t[j] >= '0' && t[j] <= '9' ? t[j] - '0' : -1);
                    if (h < 0) break;
                    if (v <= 0x10FFFF) v = v * (hex ? 16 : 10) + h;
                    j++;
                }
                if (j == ds) { sb.Append('&'); continue; }
                if (j < n && t[j] == ';') j++;
                int cp = (int)Math.Min(v, 0x110000);
                if (cp == 0 || cp > 0x10FFFF || (cp >= 0xD800 && cp <= 0xDFFF)) cp = 0xFFFD;
                else if (cp >= 0x80 && cp <= 0x9F && C1[cp - 0x80] != 0) cp = C1[cp - 0x80];
                if (cp == 13) cr = true;
                if (cp < 0x10000) sb.Append((char)cp);
                else { cp -= 0x10000; sb.Append((char)(0xD800 + (cp >> 10))).Append((char)(0xDC00 + (cp & 0x3FF))); }
                i = j - 1; continue;
            }
            if (Alnum(d))
            {
                int j = i + 1;
                while (j < n && j - i - 1 < entMax && Alnum(t[j])) j++;
                string val = null; int used = 0;
                if (j < n && t[j] == ';' && ent.TryGetValue(t.Substring(i + 1, j - i), out val)) used = j - i;
                else
                {
                    val = null;
                    for (int len = j - i - 1; len >= 2; len--)
                    {
                        if (ent.TryGetValue(t.Substring(i + 1, len), out val)) { used = len; break; }
                    }
                }
                if (val != null && used > 0) { sb.Append(val); i += used; continue; }
            }
            sb.Append('&');
        }
        if (cr) { sb.Replace("\r\n", "\n"); sb.Replace('\r', '\n'); }
        return sb.ToString();
    }

    public static string UniEsc(string t)
    {
        var sb = new StringBuilder(t.Length + 16);
        foreach (char c in t) { if (c <= 0x7F) sb.Append(c); else sb.Append("\\u").Append(((int)c).ToString("x4")); }
        return sb.ToString();
    }
    public static string UniUnesc(string t)
    {
        var sb = new StringBuilder(t.Length);
        int n = t.Length;
        for (int i = 0; i < n; i++)
        {
            char c = t[i];
            if (c == '\\' && i + 5 < n && t[i + 1] == 'u' && Hex(t[i + 2]) >= 0 && Hex(t[i + 3]) >= 0 && Hex(t[i + 4]) >= 0 && Hex(t[i + 5]) >= 0)
            {
                sb.Append((char)((Hex(t[i + 2]) << 12) | (Hex(t[i + 3]) << 8) | (Hex(t[i + 4]) << 4) | Hex(t[i + 5])));
                i += 5; continue;
            }
            sb.Append(c);
        }
        return sb.ToString();
    }
    public static string JsonStr(string t) { return JsonTools.Quote(t); }
    public static string JsonUnstr(string t)
    {
        string s = Js.Trim(t);
        if (s.Length == 0 || s[0] != '"') s = "\"" + s + "\"";
        return JsonTools.ParseString(s);
    }
    static readonly Regex epochRe = Js.Rx(@"^\s*(\d{9,10})(\d{3})?\s*$", "");
    static string Pad2(int n) { return (n < 10 ? "0" : "") + n.ToString(CultureInfo.InvariantCulture); }
    /// <summary>유닉스 시간(초 9~10자리 또는 밀리초) → "yyyy-MM-dd HH:mm:ss[.fff]" (이 컴퓨터의 시간대)</summary>
    public static string EpochDate(string t)
    {
        Match m = epochRe.Match(t);
        if (!m.Success) throw new FormatException("유닉스 시간(10자리 초 또는 13자리 밀리초 숫자)만 선택하세요");
        long ms = long.Parse(m.Groups[1].Value + (m.Groups[2].Success ? m.Groups[2].Value : "000"), CultureInfo.InvariantCulture);
        DateTime utc = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(ms);
        DateTime dt = utc.ToLocalTime();
        // 한국 표준시의 1987·1988년 서머타임: 브라우저(ICU 시간대 자료)에는 있고 Windows 시간대 자료에는 없다
        if (TimeZoneInfo.Local.Id == "Korea Standard Time" &&
            ((utc >= new DateTime(1987, 5, 9, 17, 0, 0, DateTimeKind.Utc) && utc < new DateTime(1987, 10, 10, 17, 0, 0, DateTimeKind.Utc)) ||
             (utc >= new DateTime(1988, 5, 7, 17, 0, 0, DateTimeKind.Utc) && utc < new DateTime(1988, 10, 8, 17, 0, 0, DateTimeKind.Utc))))
            dt = dt.AddHours(1);
        return dt.Year.ToString(CultureInfo.InvariantCulture) + "-" + Pad2(dt.Month) + "-" + Pad2(dt.Day) + " " + Pad2(dt.Hour) + ":" + Pad2(dt.Minute) + ":" + Pad2(dt.Second) + (m.Groups[2].Success ? "." + m.Groups[2].Value : "");
    }
}

// ================= 구조 목록 · 블록 짝 =================
public sealed class OutlineItem
{
    /// <summary>줄 번호 (0부터)</summary>
    public int Line;
    public string Kind;
    public string Name;
    /// <summary>들여쓰기 칸 수 (최대 32). JS 는 padding-left = 8 + Indent*4 px 로 그린다.</summary>
    public int Indent;
}

public static class OutlineTools
{
    const int HL_LIMIT = 4000;
    sealed class Hit { public string Kind, Name; public int Ind; public Hit(string k, string n, int i) { Kind = k; Name = n; Ind = i; } }
    static int IndCols(string s) { int n = 0; foreach (char c in s) n += c == '\t' ? 4 : 1; return n; }

    static readonly Regex clikeSkip = Js.Rx(@"^(if|for|foreach|while|switch|catch|return|else|new|do|try|sizeof|typeof|await|yield|throw|using|lock|synchronized|case|default|elseif|until|unless)$", "");
    static readonly Regex abapRe = Js.Rx(@"^\s*(class|interface|form|function-pool|function|module|method|report|program|start-of-selection|end-of-selection|initialization|at\s+selection-screen(?:\s+on\s+(?:block\s+|radiobutton\s+group\s+|value-request\s+for\s+|help-request\s+for\s+)?[\w-]+)?|top-of-page|end-of-page|load-of-program|at\s+user-command|at\s+line-selection|include|define)\b\.?\s*(.*)$", "i");
    static readonly Regex abapNoEndRe = Js.Rx(@"\bdefinition\s+(deferred|load)\b", "i");
    static readonly Regex abapR1 = Js.Rx(@"\.\s*([""*].*)?$", "");
    static readonly Regex abapR2 = Js.Rx(@"""[^""]*$", "");
    static readonly Regex abapR3 = Js.Rx(@"\s+(definition|implementation)\b.*$", "i");
    static readonly Regex abapImpl = Js.Rx(@"implementation", "i");
    static readonly Regex wsRun = Js.Rx(@"\s+", "");
    static readonly Regex clike1 = Js.Rx(@"^(\s*)(?:export\s+)?(?:default\s+)?(?:(?:public|private|protected|static|final|abstract|sealed|partial|internal|declare|data)\s+)*(class|interface|enum|struct|namespace|record|trait|object|impl|module)\s+([\w$.]+)", "");
    static readonly Regex clike2 = Js.Rx(@"^(\s*)(?:export\s+)?(?:default\s+)?(?:async\s+)?function\s*\*?\s*([\w$]*)\s*\(", "");
    static readonly Regex clike3 = Js.Rx(@"^(\s*)(?:(?:export|const|let|var)\s+)+([\w$]+)\s*=\s*(?:async\s*)?(?:function\b|\([^)]*\)\s*=>|[\w$]+\s*=>)", "");
    static readonly Regex clike4 = Js.Rx(@"^(\s*)(?:(?:public|private|protected|static|final|abstract|override|async|synchronized|virtual|internal|unsafe|extern|inline|constexpr|def|fun|func|fn|pub|export|get|set)\s+)*(?:[\w$<>\[\],.?*&:\s]+?\s+)?\*?([\w$~]+)\s*\([^;{}]*\)\s*(?:const\s*)?(?:throws\s+[\w,\s.]+)?(?:\s*->\s*[\w<>\[\]&*,\s.]+)?(?::\s*[\w$<>\[\]|,.\s]+)?\s*\{\s*$", "");
    static readonly Regex pyRe = Js.Rx(@"^(\s*)(?:async\s+)?(def|class)\s+(\w+)", "");
    static readonly Regex sqlRe = Js.Rx(@"^\s*create\s+(?:or\s+(?:replace|alter)\s+)?(?:(?:global\s+)?temp(?:orary)?\s+)?(?:unique\s+|clustered\s+|nonclustered\s+)?(procedure|proc|function|table|view|trigger|package\s+body|package|index|type|sequence|schema|synonym)\s+(?:if\s+not\s+exists\s+)?([\w.""$#\[\]]+)", "i");
    static readonly Regex mdRe = Js.Rx(@"^(#{1,6})\s+(.+?)\s*#*\s*$", "");
    static readonly Regex jsonRe = Js.Rx(@"^(\s*)""([^""]*)""\s*:\s*[\[{]\s*,?\s*$", "");
    static readonly Regex yamlRe = Js.Rx(@"^(\s{0,2})([\w][\w\-. ]*?):(?:\s|$)", "");
    static readonly Regex iniRe = Js.Rx(@"^\s*\[([^\]]+)\]", "");
    static readonly Regex html1 = Js.Rx(@"<(h[1-6])\b[^>]*>(.*?)<\/\1>", "I");
    static readonly Regex htmlTag = Js.Rx(@"<[^>]+>", "");
    static readonly Regex html2 = Js.Rx(@"<(\w[\w-]*)[^>]*\sid\s*=\s*[""']([^""']+)[""']", "i");
    static readonly Regex html3 = Js.Rx(@"^\s*<(script|style|template|body|head)\b", "i");
    static readonly Regex cssRe = Js.Rx(@"^([^\s{}][^{}]*?)\s*\{\s*$", "");
    static readonly Regex sh1 = Js.Rx(@"^\s*function\s+([\w\-:.]+)", "i");
    static readonly Regex sh2 = Js.Rx(@"^\s*([\w\-]+)\s*\(\s*\)\s*\{?\s*$", "");
    static readonly Regex sh3 = Js.Rx(@"^\s*:([\w\-]+)\s*$", "");
    static readonly Regex shLabel = Js.Rx(@"^\s*:", "");

    internal static bool AbapNoEnd(string line) { return abapNoEndRe.IsMatch(line); }

    static Hit Abap(string line)
    {
        Match m = abapRe.Match(line);
        if (!m.Success) return null;
        string k = wsRun.Replace(m.Groups[1].Value.ToLowerInvariant(), " "), rest = m.Groups[2].Value;
        if (k == "class" && AbapNoEnd(line)) return null;
        string name = abapR1.Replace(rest, "", 1);
        name = abapR2.Replace(name, "", 1);
        name = abapR3.Replace(name, delegate(Match x) { return abapImpl.IsMatch(x.Value) ? " (구현)" : ""; }, 1);
        name = Js.Trim(name);
        return new Hit(k.ToUpperInvariant(), name, k == "method" || k == "class-methods" ? 2 : 0);
    }
    static Hit Clike(string line)
    {
        Match m;
        if ((m = clike1.Match(line)).Success) return new Hit(m.Groups[2].Value, m.Groups[3].Value, IndCols(m.Groups[1].Value));
        if ((m = clike2.Match(line)).Success) return new Hit("function", m.Groups[2].Value.Length > 0 ? m.Groups[2].Value : "(익명)", IndCols(m.Groups[1].Value));
        if ((m = clike3.Match(line)).Success) return new Hit("function", m.Groups[2].Value, IndCols(m.Groups[1].Value));
        if ((m = clike4.Match(line)).Success && !clikeSkip.IsMatch(m.Groups[2].Value)) return new Hit("method", m.Groups[2].Value, IndCols(m.Groups[1].Value));
        return null;
    }
    static Hit One(string lang, string line)
    {
        Match m;
        switch (lang)
        {
            case "abap": return Abap(line);
            case "clike": case "javascript": case "java": return Clike(line);
            case "python":
                m = pyRe.Match(line); return m.Success ? new Hit(m.Groups[2].Value, m.Groups[3].Value, IndCols(m.Groups[1].Value)) : null;
            case "sql":
                m = sqlRe.Match(line); return m.Success ? new Hit(Js.ToLower(m.Groups[1].Value), m.Groups[2].Value, 0) : null;
            case "markdown":
                m = mdRe.Match(line); return m.Success ? new Hit("H" + m.Groups[1].Length, m.Groups[2].Value, (m.Groups[1].Length - 1) * 2) : null;
            case "json":
                m = jsonRe.Match(line); if (!m.Success) return null;
                int c = IndCols(m.Groups[1].Value); return c <= 8 ? new Hit("key", m.Groups[2].Value, c) : null;
            case "yaml":
                m = yamlRe.Match(line); return m.Success ? new Hit("key", m.Groups[2].Value, m.Groups[1].Length) : null;
            case "ini":
                m = iniRe.Match(line); return m.Success ? new Hit("section", m.Groups[1].Value, 0) : null;
            case "html":
                m = html1.Match(line); if (m.Success) return new Hit(Js.ToLower(m.Groups[1].Value), htmlTag.Replace(m.Groups[2].Value, ""), 0);
                m = html2.Match(line); if (m.Success) return new Hit("<" + m.Groups[1].Value + ">", "#" + m.Groups[2].Value, 2);
                m = html3.Match(line); return m.Success ? new Hit("<" + Js.ToLower(m.Groups[1].Value) + ">", "", 0) : null;
            case "css":
                m = cssRe.Match(line); return m.Success && m.Groups[1].Length < 120 ? new Hit("rule", m.Groups[1].Value, 0) : null;
            case "shell":
                m = sh1.Match(line); if (!m.Success) m = sh2.Match(line); if (!m.Success) m = sh3.Match(line);
                return m.Success ? new Hit(shLabel.IsMatch(line) ? "label" : "function", m.Groups[1].Value, 0) : null;
        }
        return null;
    }
    /// <summary>구조 목록을 만들 수 있는 문법인가. lang: abap clike javascript java python sql markdown json yaml ini html css shell</summary>
    public static bool Supports(string lang)
    {
        switch (lang)
        {
            case "abap": case "clike": case "javascript": case "java": case "python": case "sql": case "markdown":
            case "json": case "yaml": case "ini": case "html": case "css": case "shell": return true;
        }
        return false;
    }
    /// <summary>구조 목록(함수·메서드·클래스). 이 문법으로는 만들 수 없으면 null. (사용자 언어는 "abap" 또는 "clike" 로 넘긴다)</summary>
    public static List<OutlineItem> Outline(string lang, string text)
    {
        if (!Supports(lang)) return null;
        var items = new List<OutlineItem>();
        int n = text.Length, start = 0;
        for (int i = 0; i < 300000 && items.Count < 8000 && start <= n; i++)
        {
            int e = text.IndexOf('\n', start); if (e < 0) e = n;
            if (e > start && e - start <= HL_LIMIT)
            {
                Hit r = One(lang, text.Substring(start, e - start));
                if (r != null) items.Add(new OutlineItem { Line = i, Kind = r.Kind, Name = r.Name, Indent = Math.Min(r.Ind, 32) });
            }
            start = e + 1;
        }
        return items;
    }

    // ---------- 블록 짝 (ABAP) ----------
    static readonly Dictionary<string, string> BLOCKS = new Dictionary<string, string>(StringComparer.Ordinal) {
        { "if", "endif" }, { "loop", "endloop" }, { "do", "enddo" }, { "while", "endwhile" }, { "case", "endcase" }, { "form", "endform" }, { "method", "endmethod" },
        { "function", "endfunction" }, { "module", "endmodule" }, { "class", "endclass" }, { "interface", "endinterface" }, { "try", "endtry" } };
    static readonly Regex stmtWordRe = Js.Rx(@"^\s*([a-z][\w-]*)", "i");
    static string StmtWord(string line) { Match m = stmtWordRe.Match(line); return m.Success ? m.Groups[1].Value.ToLowerInvariant() : null; }
    static int FirstNonWs(string t) { for (int i = 0; i < t.Length; i++) if (!Js.IsWs(t[i])) return i; return 0; }

    /// <summary>
    /// ABAP 블록 짝 찾기 (IF↔ENDIF, LOOP↔ENDLOOP …). line 줄(0부터)이 블록의 시작이나 끝이면 짝이 되는 줄 번호를 돌려주고 col 에 그 줄의 첫 글자 칸을 넣는다.
    /// 블록 줄이 아니면 -1 (missing=null). 짝을 못 찾으면 -1 이고 missing 에 찾던 낱말(대문자, 예: "ENDIF")을 넣는다 — JS 는 '짝이 되는 ENDIF를 찾지 못했어요' 를 띄운다.
    /// </summary>
    public static int MatchBlock(string text, int line, out int col, out string missing)
    {
        col = 0; missing = null;
        string[] lines = text.Split('\n');
        if (line < 0 || line >= lines.Length) return -1;
        string me = StmtWord(lines[line]); if (me == null) return -1;
        string other; bool fwd = BLOCKS.TryGetValue(me, out other);
        if (!fwd) { foreach (var p in BLOCKS) if (p.Value == me) { other = p.Key; break; } }
        if (other == null) return -1;
        int step = fwd ? 1 : -1, depth = 0;
        for (int i = line; i >= 0 && i < lines.Length; i += step)
        {
            string t = lines[i], w = StmtWord(t);
            if (w == null || AbapNoEnd(t)) continue;
            if (w == me) depth++;
            else if (w == other) { depth--; if (depth == 0) { col = FirstNonWs(t); return i; } }
        }
        missing = other.ToUpperInvariant();
        return -1;
    }
}

// ================= 두 탭 비교 =================
public sealed class DiffRow
{
    /// <summary>"same" | "chg" | "del" | "add"</summary>
    public string Type;
    /// <summary>왼쪽·오른쪽 줄 번호 (0부터, 없으면 -1)</summary>
    public int L = -1, R = -1;
    /// <summary>chg 줄에서 다른 글자 범위: 왼쪽 [P, EndL), 오른쪽 [P, EndR). 그 밖의 줄은 모두 0.</summary>
    public int P, EndL, EndR;
}
public sealed class DiffResult
{
    public string[] A, B;
    public List<DiffRow> Rows = new List<DiffRow>();
    /// <summary>차이 덩어리가 시작하는 Rows 색인</summary>
    public List<int> Blocks = new List<int>();
    public int Added, Deleted, Changed;
    /// <summary>차이가 너무 많아 공통 앞뒤만 맞추고 가운데를 통째로 다르다고 표시했다</summary>
    public bool Rough;
}
public struct DiffOp
{
    /// <summary>'=' 같음, '-' 왼쪽에만, '+' 오른쪽에만</summary>
    public char Kind;
    public int A, B;
    public DiffOp(char k, int a, int b) { Kind = k; A = a; B = b; }
}
public static class DiffTools
{
    /// <summary>줄 단위 Myers diff (JS diffLines). A·B 는 줄마다의 식별 번호.</summary>
    public static List<DiffOp> DiffLines(int[] A, int[] B, out bool rough)
    {
        rough = false;
        int s = 0; while (s < A.Length && s < B.Length && A[s] == B[s]) s++;
        int ea = A.Length, eb = B.Length; while (ea > s && eb > s && A[ea - 1] == B[eb - 1]) { ea--; eb--; }
        int n = ea - s, m = eb - s, i;
        var ops = new List<DiffOp>(Math.Max(A.Length, B.Length) + 16);
        for (i = 0; i < s; i++) ops.Add(new DiffOp('=', i, i));
        if (n == 0 || m == 0)
        {
            for (i = 0; i < n; i++) ops.Add(new DiffOp('-', s + i, -1));
            for (i = 0; i < m; i++) ops.Add(new DiffOp('+', -1, s + i));
        }
        else
        {
            int max = n + m, dmax = Math.Min(Math.Min(max, 3000), (int)Math.Floor(6e7 / (max + 1.0)));
            var v = new int[2 * max + 3];
            var trace = new List<int[]>();
            int D = -1, d, k, x, y, O = max + 1;
            for (d = 0; d <= dmax; d++)
            {
                var snap = new int[2 * d + 3];
                Array.Copy(v, O - d - 1, snap, 0, 2 * d + 3);
                trace.Add(snap);
                for (k = -d; k <= d; k += 2)
                {
                    x = (k == -d || (k != d && v[O + k - 1] < v[O + k + 1])) ? v[O + k + 1] : v[O + k - 1] + 1;
                    y = x - k;
                    while (x < n && y < m && A[s + x] == B[s + y]) { x++; y++; }
                    v[O + k] = x;
                    if (x >= n && y >= m) { D = d; break; }
                }
                if (D >= 0) break;
            }
            if (D < 0)
            {
                rough = true;
                for (i = 0; i < n; i++) ops.Add(new DiffOp('-', s + i, -1));
                for (i = 0; i < m; i++) ops.Add(new DiffOp('+', -1, s + i));
            }
            else
            {
                var back = new List<DiffOp>();
                x = n; y = m;
                for (d = D; d >= 0; d--)
                {
                    int[] t = trace[d];
                    k = x - y;
                    int pk = (k == -d || (k != d && t[k - 1 + d + 1] < t[k + 1 + d + 1])) ? k + 1 : k - 1;
                    int px = t[pk + d + 1], py = px - pk;
                    while (x > px && y > py) { back.Add(new DiffOp('=', s + x - 1, s + y - 1)); x--; y--; }
                    if (d > 0) { if (x == px) back.Add(new DiffOp('+', -1, s + y - 1)); else back.Add(new DiffOp('-', s + x - 1, -1)); }
                    x = px; y = py;
                }
                for (i = back.Count - 1; i >= 0; i--) ops.Add(back[i]);
            }
        }
        for (i = 0; i < A.Length - ea; i++) ops.Add(new DiffOp('=', ea + i, eb + i));
        return ops;
    }

    /// <summary>공백 무시 비교에서 쓰는 줄 정규화: 공백 묶음을 한 칸으로, 앞뒤 공백 제거.</summary>
    public static string NormWs(string l)
    {
        var sb = new StringBuilder(l.Length);
        bool ws = false;
        foreach (char c in l)
        {
            if (Js.IsWs(c)) { ws = true; continue; }
            if (ws && sb.Length > 0) sb.Append(' ');
            ws = false; sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>두 글을 줄 단위로 비교한다 (JS compareStart 의 계산 부분). ignoreWs = '공백 차이 무시'.</summary>
    public static DiffResult Compare(string a, string b, bool ignoreWs)
    {
        var res = new DiffResult();
        string[] A = a.Split('\n'), B = b.Split('\n');
        res.A = A; res.B = B;
        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        int[] ia = new int[A.Length], ib = new int[B.Length];
        for (int q = 0; q < A.Length; q++) ia[q] = Id(ids, ignoreWs ? NormWs(A[q]) : A[q]);
        for (int q = 0; q < B.Length; q++) ib[q] = Id(ids, ignoreWs ? NormWs(B[q]) : B[q]);
        bool rough;
        List<DiffOp> ops = DiffLines(ia, ib, out rough);
        res.Rough = rough;
        int i = 0;
        var ds = new List<int>(); var ad = new List<int>();
        while (i < ops.Count)
        {
            if (ops[i].Kind == '=') { res.Rows.Add(new DiffRow { Type = "same", L = ops[i].A, R = ops[i].B }); i++; continue; }
            ds.Clear(); ad.Clear();
            while (i < ops.Count && ops[i].Kind != '=') { if (ops[i].Kind == '-') ds.Add(ops[i].A); else ad.Add(ops[i].B); i++; }
            res.Blocks.Add(res.Rows.Count);
            int mx = Math.Max(ds.Count, ad.Count);
            for (int j = 0; j < mx; j++)
            {
                int l = j < ds.Count ? ds[j] : -1, r = j < ad.Count ? ad[j] : -1;
                var row = new DiffRow { L = l, R = r };
                if (l >= 0 && r >= 0) { row.Type = "chg"; res.Changed++; int[] d = InlineDiff(A[l], B[r]); row.P = d[0]; row.EndL = d[1]; row.EndR = d[2]; }
                else if (l >= 0) { row.Type = "del"; res.Deleted++; }
                else { row.Type = "add"; res.Added++; }
                res.Rows.Add(row);
            }
        }
        return res;
    }
    static int Id(Dictionary<string, int> ids, string k)
    {
        int v;
        if (!ids.TryGetValue(k, out v)) { v = ids.Count; ids[k] = v; }
        return v;
    }

    /// <summary>한 줄 안에서 다른 부분 (JS inlineDiff): { p, sa, sb } — a 의 [p, sa) 와 b 의 [p, sb) 가 다른 부분.</summary>
    public static int[] InlineDiff(string a, string b)
    {
        int p = 0; while (p < a.Length && p < b.Length && a[p] == b[p]) p++;
        int sa = a.Length, sb = b.Length; while (sa > p && sb > p && a[sa - 1] == b[sb - 1]) { sa--; sb--; }
        return new int[] { p, sa, sb };
    }
}

// ================= CSV =================
public static class CsvText
{
    /// <summary>JS parseCsv. del 은 구분 글자 하나 (",", "\t", ";", "|").</summary>
    public static List<List<string>> Parse(string text, string del)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var f = new StringBuilder();
        int i = 0, n = text.Length; bool inq = false;
        char dc = del != null && del.Length == 1 ? del[0] : '\0'; bool hasDel = del != null && del.Length == 1;
        while (i < n)
        {
            char c = text[i];
            if (inq)
            {
                if (c == '"') { if (i + 1 < n && text[i + 1] == '"') { f.Append('"'); i += 2; continue; } inq = false; i++; continue; }
                f.Append(c); i++; continue;
            }
            if (c == '"' && f.Length == 0) { inq = true; i++; continue; }
            if (hasDel && c == dc) { row.Add(f.ToString()); f.Length = 0; i++; continue; }
            if (c == '\n') { row.Add(f.ToString()); rows.Add(row); row = new List<string>(); f.Length = 0; i++; continue; }
            f.Append(c); i++;
        }
        if (f.Length > 0 || row.Count > 0) { row.Add(f.ToString()); rows.Add(row); }
        return rows;
    }
    static string Field(string v, string del)
    {
        bool q = v.IndexOf('"') >= 0 || v.IndexOf('\n') >= 0 || v.IndexOf('\r') >= 0 || v.IndexOf(del, StringComparison.Ordinal) >= 0
            || (v.Length > 0 && (Js.IsWs(v[0]) || Js.IsWs(v[v.Length - 1])));
        return q ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
    }
    /// <summary>JS serializeCsv.</summary>
    public static string Serialize(IList<List<string>> rows, string del)
    {
        var sb = new StringBuilder();
        for (int r = 0; r < rows.Count; r++)
        {
            if (r > 0) sb.Append('\n');
            IList<string> row = rows[r];
            for (int c = 0; c < row.Count; c++) { if (c > 0) sb.Append(del); sb.Append(Field(row[c], del)); }
        }
        return sb.ToString();
    }
    /// <summary>JS detectDelim: 파일 이름이 .tsv 면 탭, 아니면 앞 5줄에서 가장 많이 나오는 구분 글자.</summary>
    public static string DetectDelim(string text, string name)
    {
        if (name != null && name.Length >= 4 && Js.AsciiEqIgnoreCase(name.Substring(name.Length - 4), ".tsv")) return "\t";
        string head = text.Length > 5000 ? text.Substring(0, 5000) : text;
        int cut = -1, cnt = 0;
        for (int i = 0; i < head.Length; i++) if (head[i] == '\n' && ++cnt == 5) { cut = i; break; }
        if (cut >= 0) head = head.Substring(0, cut);
        string best = ","; int bestN = 0;
        foreach (char c in ",\t;|")
        {
            int k = 1; foreach (char h in head) if (h == c) k++;
            if (k > bestN) { bestN = k; best = c.ToString(); }
        }
        return best;
    }
}
