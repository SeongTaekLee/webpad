// 화면 배율(윈도우 디스플레이 설정 100%·125%·150%…): 픽셀로 적은 크기를 배율에 맞춘다
using System;
using System.Drawing;
using System.Windows.Forms;

public static class Ui
{
    public static float Scale = 1f;   // 화면 배율 (150% 면 1.5)
    public static float Sim = 1f;     // 검증용: 배율을 흉내 낼 때만 1 이 아니다. 글꼴은 윈도우가 키워 주므로 흉내 낼 때만 직접 키운다

    // 검증용: WEBPAD_DPI=144 면 150% 화면처럼 그린다 (실제 디스플레이 설정은 그대로)
    public static void Init()
    {
        float real = 96f;
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) real = g.DpiX;
        Scale = real / 96f;
        int dpi;
        if (int.TryParse(Environment.GetEnvironmentVariable("WEBPAD_DPI"), out dpi) && dpi >= 96 && dpi <= 480) { Sim = dpi / real; Scale = dpi / 96f; }
        CsvGrid.UiScale = DiffView.UiScale = Scale;
    }

    public static int X(int n) { return (int)Math.Round(n * Scale); }

    /// <summary>100% 기준으로 만든 컨트롤(안의 것까지)의 크기·여백을 배율에 맞춘다. 한 번만 부른다.</summary>
    public static void Fit(Control c) { if (Scale != 1f) c.Scale(new SizeF(Scale, Scale)); }
}
