# 진짜 키보드·마우스 입력으로 확인한다 (한글 조합, Alt+끌기 블록 선택, 마우스로 선택해 지우기, 실행 취소).
# 화면 앞에 웹패드 창을 띄우고 실제 입력을 보내므로, 도는 몇 초 동안은 키보드·마우스를 건드리지 말 것.
# 웹패드가 맨 앞 창이 아니면 아무것도 보내지 않고 멈춘다.
#   powershell -NoProfile -ExecutionPolicy Bypass -File realinput.ps1 <WebPad.exe> <작업 폴더>
param([string]$Exe, [string]$Work)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
Add-Type @'
using System;
using System.Text;
using System.Runtime.InteropServices;
public static class RI {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx, dy, data, flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort vk, scan; public int flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Explicit)] public struct INPUT { [FieldOffset(0)] public int type; [FieldOffset(8)] public MOUSEINPUT mi; [FieldOffset(8)] public KEYBDINPUT ki; }
    [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] inp, int size);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, EnumProc cb, IntPtr l);
    [DllImport("imm32.dll")] public static extern IntPtr ImmGetDefaultIMEWnd(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

    public static IntPtr FindEditor(IntPtr main) {
        IntPtr found = IntPtr.Zero; long best = 0;
        EnumChildWindows(main, delegate(IntPtr h, IntPtr l) {
            StringBuilder sb = new StringBuilder(64); GetClassName(h, sb, 64);
            if (sb.ToString().IndexOf("Scintilla", StringComparison.OrdinalIgnoreCase) >= 0 && IsWindowVisible(h)) { RECT r; GetWindowRect(h, out r); long a = (long)(r.R - r.L) * (r.B - r.T); if (a > best) { best = a; found = h; } }
            return true; }, IntPtr.Zero);
        return found;
    }
    public static uint Pid(IntPtr h) { uint p; GetWindowThreadProcessId(h, out p); return p; }
    static void Send(INPUT i) { SendInput(1, new[] { i }, Marshal.SizeOf(typeof(INPUT))); System.Threading.Thread.Sleep(18); }
    public static void Key(ushort vk, bool up) {
        INPUT i = new INPUT(); i.type = 1; i.ki.vk = vk; i.ki.scan = (ushort)MapVirtualKey(vk, 0); i.ki.flags = up ? 2 : 0;
        if (vk >= 0x21 && vk <= 0x2E) i.ki.flags |= 1;      // 방향·Home·End·Delete 는 확장 키
        Send(i);
    }
    public static void Tap(ushort vk) { Key(vk, false); Key(vk, true); }
    public static void Mouse(int flags) { INPUT i = new INPUT(); i.type = 0; i.mi.flags = flags; Send(i); }
    // IME 를 한글/영문 상태로 (기본 IME 창에 직접 요청: 한/영 키를 눌러 뒤집는 것보다 확실하다)
    public static int ImeMode(IntPtr h, int set) {
        IntPtr ime = ImmGetDefaultIMEWnd(h);
        if (ime == IntPtr.Zero) return -1;
        if (set >= 0) { SendMessage(ime, 0x283, (IntPtr)6, (IntPtr)1); SendMessage(ime, 0x283, (IntPtr)2, (IntPtr)set); System.Threading.Thread.Sleep(120); }
        return SendMessage(ime, 0x283, (IntPtr)1, IntPtr.Zero).ToInt32();
    }
}
'@

$pass = 0; $fail = 0; $skip = 0
function Ok($n) { $script:pass++; Write-Output "통과  $n" }
function Bad($n, $d) { $script:fail++; Write-Output "실패  $n  →  $d" }
function Skip($n, $d) { $script:skip++; Write-Output "건너뜀  $n  →  $d" }
function Chk($n, $c, $d) { if ($c) { Ok $n } else { Bad $n $d } }
function Vis($s) { if ($null -eq $s) { return '(없음)' }; return $s.Replace("`r", '\r').Replace("`n", '\n') }

$data = Join-Path $Work 'ri'
if (Test-Path $data) { Remove-Item -Recurse -Force $data }
New-Item -ItemType Directory -Force $data | Out-Null
[IO.File]::WriteAllText((Join-Path $data 'settings.json'), '{"updAuto":false,"autoSave":false}')
$file = Join-Path $Work 'ri-input.txt'
$line = 'abcdefghijklmnopqrstuvwxyz'
[IO.File]::WriteAllText($file, ((1..8 | ForEach-Object { $line }) -join "`r`n"), (New-Object Text.UTF8Encoding $false))

$p = Start-Process -FilePath $Exe -ArgumentList @('--data', "`"$data`"", "`"$file`"") -PassThru
try {
    $main = [IntPtr]::Zero
    for ($i = 0; $i -lt 80 -and $main -eq [IntPtr]::Zero; $i++) { Start-Sleep -Milliseconds 150; $p.Refresh(); $main = $p.MainWindowHandle }
    if ($main -eq [IntPtr]::Zero) { Bad '창이 뜸' '창을 찾지 못함'; throw 'stop' }
    Start-Sleep -Milliseconds 900
    # 앞으로 가져오기 (Alt 를 한 번 눌렀다 떼면 윈도우가 앞으로 가져오기를 허락한다)
    [RI]::Key(0x12, $false); [RI]::Key(0x12, $true)
    [RI]::SetForegroundWindow($main) | Out-Null
    Start-Sleep -Milliseconds 400
    function Front() { return [RI]::Pid([RI]::GetForegroundWindow()) -eq [uint32]$p.Id }
    if (-not (Front)) { Skip '진짜 입력 검증 전체' '웹패드 창을 맨 앞으로 가져오지 못함 (다른 창이 앞에 있음)'; throw 'stop' }
    $ed = [RI]::FindEditor($main)
    if ($ed -eq [IntPtr]::Zero) { Bad '편집기 창을 찾음' '없음'; throw 'stop' }
    $r = New-Object RI+RECT; [RI]::GetWindowRect($ed, [ref]$r) | Out-Null

    function Doc() {
        Start-Sleep -Milliseconds 1700      # 1초마다 도는 임시 저장을 기다린다
        $f = Get-ChildItem (Join-Path $data 'session') -Filter '*.txt' -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if ($null -eq $f) { return $null }
        return [IO.File]::ReadAllText($f.FullName, [Text.Encoding]::UTF8)
    }
    function Guard() { if (-not (Front)) { throw '다른 창이 앞으로 와서 멈춤' } }
    function Keys([string]$s) { foreach ($c in $s.ToCharArray()) { Guard; [RI]::Tap([uint16][char]::ToUpper($c)) } }
    function Chord([uint16]$m, [uint16]$k) { Guard; [RI]::Key($m, $false); [RI]::Tap($k); [RI]::Key($m, $true) }
    function Click($x, $y) { Guard; [RI]::SetCursorPos($x, $y) | Out-Null; Start-Sleep -Milliseconds 60; [RI]::Mouse(2); [RI]::Mouse(4) }
    function Drag($x1, $y1, $x2, $y2, [bool]$alt) {
        Guard
        [RI]::SetCursorPos($x1, $y1) | Out-Null; Start-Sleep -Milliseconds 80
        if ($alt) { [RI]::Key(0x12, $false) }
        [RI]::Mouse(2)
        for ($i = 1; $i -le 8; $i++) { [RI]::SetCursorPos([int]($x1 + ($x2 - $x1) * $i / 8), [int]($y1 + ($y2 - $y1) * $i / 8)) | Out-Null; [RI]::Mouse(1); Start-Sleep -Milliseconds 25 }
        [RI]::Mouse(4)
        if ($alt) { [RI]::Key(0x12, $true) }
        Start-Sleep -Milliseconds 150
    }

    # --- 1. 영문 타자 ---
    Click ($r.L + 200) ($r.T + 40)
    [RI]::ImeMode($ed, 0) | Out-Null
    Chord 0x11 0x23       # Ctrl+End
    [RI]::Tap(0x0D)       # Enter
    Keys 'hello'
    $t = Doc
    Chk '진짜 키 입력: 끝에서 Enter 치고 hello' ($null -ne $t -and $t.EndsWith("`r`nhello")) (Vis $t)

    # --- 2. 한글 조합 ---
    $mode = [RI]::ImeMode($ed, 1)
    if ($mode -lt 0 -or ($mode -band 1) -eq 0) { Skip '한글 조합 입력' "이 PC 의 입력기를 한글 상태로 바꾸지 못함 (상태 $mode)" }
    else {
        Keys 'gksrmf'; [RI]::Tap(0x20)                 # 한글 + 띄어쓰기
        Keys 'rks'; [RI]::Tap(0x08); [RI]::Tap(0x20)   # 간 → Backspace → 가, 띄어쓰기
        Keys 'gks'; [RI]::Tap(0x0D)                    # 조합 중에 Enter
        Keys 'dkssud'; [RI]::Tap(0x25)                 # 안녕 조합 중에 왼쪽 화살표 (조합이 확정되어야 한다)
        [RI]::ImeMode($ed, 0) | Out-Null
        Keys 'x'
        $t = Doc
        $want = "`r`nhello한글 가 한`r`n안"
        Chk '한글 조합: 한글·띄어쓰기, 조합 중 Backspace, 조합 중 Enter' ($null -ne $t -and $t.Contains($want)) (Vis $(if ($t) { $t.Substring([Math]::Max(0, $t.Length - 40)) }))
        Chk '한글 조합 중 화살표: 글자가 확정되고 사라지거나 두 번 들어가지 않음' ($null -ne $t -and ($t.EndsWith("안x녕") -or $t.EndsWith("안녕x") -or $t.EndsWith("안x녕".Normalize()))) (Vis $(if ($t) { $t.Substring([Math]::Max(0, $t.Length - 12)) }))
    }
    [RI]::ImeMode($ed, 0) | Out-Null

    # --- 3. Alt+끌기 블록 선택 뒤 타자 ---
    Chord 0x11 0x24       # Ctrl+Home
    $before = Doc
    $x = $r.L + 220
    Drag $x ($r.T + 32) $x ($r.T + 100) $true
    Keys 'q'
    $t = Doc
    $ls = @(); if ($t) { $ls = $t -split "`r`n" }
    $hit = @(); for ($i = 0; $i -lt $ls.Count; $i++) { if ($ls[$i].Contains('q') -and $ls[$i].Length -eq 27) { $hit += $i } }
    $cols = @($hit | ForEach-Object { $ls[$_].IndexOf('q') } | Sort-Object -Unique)
    $contig = ($hit.Count -ge 2) -and (($hit[-1] - $hit[0] + 1) -eq $hit.Count)
    Chk "Alt+마우스 끌기로 블록을 잡고 치면 여러 줄 같은 칸에 들어감 ($($hit.Count)줄)" ($contig -and $cols.Count -eq 1) (Vis $(if ($t) { $t.Substring(0, [Math]::Min(200, $t.Length)) }))
    [RI]::Tap(0x1B)
    Chord 0x11 0x5A       # Ctrl+Z
    $t = Doc
    Chk 'Ctrl+Z 한 번으로 블록 입력이 모두 취소됨' ($t -eq $before) (Vis $(if ($t) { $t.Substring(0, [Math]::Min(120, $t.Length)) }))

    # --- 4. 마우스로 끌어 선택하고 Delete ---
    Drag ($r.L + 160) ($r.T + 12) ($r.L + 260) ($r.T + 12) $false
    Guard; [RI]::Tap(0x2E)
    $t = Doc
    $first = if ($t) { ($t -split "`r`n")[0] } else { '' }
    Chk "마우스로 끌어 선택하고 Delete: 첫 줄에서 그만큼 지워짐 ($($first.Length)자)" ($first.Length -lt 26 -and $first.Length -gt 5 -and $line.StartsWith($first.Substring(0, 1)) -and ($t -split "`r`n")[1] -eq $line) (Vis $first)

    # --- 5. 두 번 눌러 낱말 선택 → 치면 바뀜 ---
    Guard; [RI]::SetCursorPos($r.L + 200, $r.T + 56) | Out-Null; Start-Sleep -Milliseconds 80
    [RI]::Mouse(2); [RI]::Mouse(4); [RI]::Mouse(2); [RI]::Mouse(4); Start-Sleep -Milliseconds 150
    Keys 'z'
    $t = Doc
    $rows = @(); if ($t) { $rows = @($t -split "`r`n" | Select-Object -First 8) }
    Chk '두 번 눌러 낱말을 선택하고 치면 그 낱말이 바뀜' (@($rows | Where-Object { $_ -eq 'z' }).Count -eq 1) (Vis ($rows -join '|'))

    # --- 6. 닫기: 저장 안 한 글이 있어도 묻지 않고 닫히고(임시 저장), 다시 켜면 그대로 ---
    $final = $t
    Guard; Chord 0x12 0x73   # Alt+F4
    $exited = $p.WaitForExit(6000)
    Chk 'Alt+F4: 저장 안 한 글이 있어도 바로 닫힘 (글은 임시 저장에 남음)' $exited '안 닫힘'
    if ($exited) {
        $env:WEBPAD_SCENARIO = 'dump'
        $out = Join-Path $Work 'ri-after.txt'
        $q = Start-Process -FilePath $Exe -ArgumentList @('--data', "`"$data`"", '--selftest', "`"$out`"") -PassThru
        $q.WaitForExit(30000) | Out-Null
        $env:WEBPAD_SCENARIO = $null
        $d = if (Test-Path $out) { [IO.File]::ReadAllText($out, [Text.Encoding]::UTF8) } else { '' }
        $enc = $final.Replace('\', '\\').Replace("`r", '\r').Replace("`n", '\n')
        Chk '다시 켜면 진짜 입력으로 친 글이 그대로 돌아옴' ($d.Contains('|dirty=1|') -and $d.Contains($enc)) $d
        Chk '디스크의 파일은 건드리지 않음' ([IO.File]::ReadAllText($file) -eq ((1..8 | ForEach-Object { $line }) -join "`r`n")) '바뀜'
    }
}
catch { if ($_.Exception.Message -ne 'stop') { Bad '진짜 입력 검증이 끝까지 감' $_.Exception.Message } }
finally {
    try { [RI]::Key(0x12, $true); [RI]::Key(0x11, $true); [RI]::Mouse(4) } catch { }
    try { if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force } } catch { }
}
Write-Output ''
Write-Output "결과: 통과 $pass · 실패 $fail · 건너뜀 $skip"
if ($fail -gt 0) { exit 1 }
