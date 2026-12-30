// CSV 표·비교 화면의 위쪽 줄: 한 줄에 다 들어가면 왼쪽 묶음과 오른쪽 묶음을 나란히 두고,
// 창이 좁거나 화면 배율이 커서 안 들어가면 오른쪽 묶음을 아래로 내리고 줄을 바꿔 하나도 가려지지 않게 한다.
using System;
using System.Drawing;
using System.Windows.Forms;

public sealed class ToolRow
{
    readonly Panel bar; readonly FlowLayoutPanel main, side; readonly int minH;
    bool busy;

    /// <summary>묶음 안의 것을 다 넣고 배율까지 맞춘 뒤에 만든다. minHeight 는 한 줄일 때의 높이, gap 은 줄 사이 틈(둘 다 배율을 곱한 픽셀).</summary>
    public ToolRow(Panel bar, FlowLayoutPanel main, FlowLayoutPanel side, int minHeight, int gap)
    {
        this.bar = bar; this.main = main; this.side = side; minH = minHeight;
        side.BringToFront();
        foreach (FlowLayoutPanel f in new FlowLayoutPanel[] { main, side })
        {
            f.AutoSize = false; f.WrapContents = true; f.Dock = DockStyle.None;
            foreach (Control c in f.Controls)
            {
                Padding m = c.Margin; m.Bottom = gap; c.Margin = m;
                c.SizeChanged += delegate { Arrange(); }; c.TextChanged += delegate { Arrange(); };
                Label l = c as Label; if (l != null) l.AutoEllipsis = true;   // 한 줄보다 긴 글(긴 파일 이름)은 … 로 줄인다
            }
        }
        bar.SizeChanged += delegate { Arrange(); };
        Arrange();
    }

    static int OneLine(FlowLayoutPanel f)
    {
        int w = f.Padding.Horizontal;
        foreach (Control c in f.Controls) w += Need(c) + c.Margin.Horizontal;
        return w;
    }
    static int Need(Control c) { return c.AutoSize ? c.PreferredSize.Width : c.Width; }

    public void Arrange()
    {
        int W = bar.ClientSize.Width;
        if (busy || W <= 0) return;
        busy = true;
        try
        {
            foreach (Control c in main.Controls) if (c is Label) c.MaximumSize = Size.Empty;
            int mw = OneLine(main), sw = OneLine(side); bool one = mw + sw <= W;
            if (!one)
                foreach (Control c in main.Controls)
                {
                    if (!(c is Label)) continue;
                    int room = Math.Max(1, W - main.Padding.Horizontal - c.Margin.Horizontal);
                    if (Need(c) > room) c.MaximumSize = new Size(room, c.PreferredSize.Height);
                }
            int w1 = one ? W - sw : W, w2 = one ? sw : W;
            int h1 = main.GetPreferredSize(new Size(w1, 0)).Height, h2 = side.GetPreferredSize(new Size(one ? w2 : W - main.Padding.Left, 0)).Height;
            if (one) { int h = Math.Max(minH, Math.Max(h1, h2)); main.SetBounds(0, 0, w1, h - 1); side.SetBounds(w1, 0, w2, h - 1); bar.Height = h; }
            else
            {
                main.SetBounds(0, 0, W, h1); main.PerformLayout();
                // 마지막 줄 오른쪽에 자리가 남으면 거기에, 아니면 새 줄에 오른쪽 묶음을 둔다
                int rowTop = 0, right = 0;
                foreach (Control c in main.Controls) rowTop = Math.Max(rowTop, c.Top - c.Margin.Top);
                foreach (Control c in main.Controls) if (c.Top - c.Margin.Top == rowTop) right = Math.Max(right, c.Right + c.Margin.Right);
                if (right + sw <= W)
                {
                    int y = rowTop - side.Padding.Top, h = side.GetPreferredSize(new Size(sw, 0)).Height;
                    side.SetBounds(W - sw, y, sw, h); bar.Height = Math.Max(h1, y + h) + 1;
                }
                else { side.SetBounds(main.Padding.Left, h1, W - main.Padding.Left, h2); bar.Height = h1 + h2 + 1; }
            }
        }
        finally { busy = false; }
        bar.Invalidate();
    }
}
