// 탭 막대: 이름, 저장 안 됨 표시(●), 닫기(×), 끌어서 순서 바꾸기, 휠로 넘기기
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

public class TabStrip : Control
{
    public List<Doc> Docs;
    public Doc Active;
    public Theme Theme = Theme.Light();
    public event Action<Doc> TabSelected, TabClose;
    public event Action<Doc, Point> TabContext;
    public event Action NewTab, Reordered;

    int scroll;             // 왼쪽으로 밀린 픽셀
    Doc hover; bool hoverClose;
    Doc dragDoc; int dragStartX; bool dragging;
    List<Rectangle> rects = new List<Rectangle>();
    ToolTip tip = new ToolTip();
    Doc tipDoc;

    public TabStrip()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Height = 32;
        Dock = DockStyle.Top;
    }

    int Pad { get { return (int)(Font.Height * 0.6); } }

    void Layout2(Graphics g)
    {
        rects.Clear();
        int x = 0, closeW = Font.Height;
        foreach (Doc d in Docs)
        {
            int w = TextRenderer.MeasureText(g, Label(d), Font, new Size(9999, Height), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width + Pad * 2 + closeW;
            w = Math.Max(Ui.X(70), Math.Min(Ui.X(320), w));
            rects.Add(new Rectangle(x, 0, w, Height));
            x += w;
        }
        int total = x + Height;   // + 버튼 자리
        scroll = Math.Max(0, Math.Min(scroll, Math.Max(0, total - Width)));
    }

    static string Label(Doc d) { return (d.Dirty ? "● " : "") + d.Title; }

    public void EnsureVisible(Doc d)
    {
        using (Graphics g = CreateGraphics()) Layout2(g);
        int i = Docs.IndexOf(d);
        if (i < 0 || i >= rects.Count) { Invalidate(); return; }
        Rectangle r = rects[i];
        if (r.Left - scroll < 0) scroll = r.Left;
        else if (r.Right - scroll > Width - Height) scroll = r.Right - (Width - Height);
        if (scroll < 0) scroll = 0;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        Layout2(g);
        g.Clear(Theme.Panel);
        using (Pen line = new Pen(Theme.Line))
        using (SolidBrush act = new SolidBrush(Theme.Bg), hov = new SolidBrush(Theme.Panel2), accent = new SolidBrush(Theme.Accent))
        {
            int closeW = Font.Height;
            for (int i = 0; i < Docs.Count; i++)
            {
                Doc d = Docs[i];
                Rectangle r = rects[i];
                r.Offset(-scroll, 0);
                if (r.Right < 0 || r.Left > Width) continue;
                bool isAct = d == Active;
                if (isAct) g.FillRectangle(act, r); else if (d == hover) g.FillRectangle(hov, r);
                if (isAct) g.FillRectangle(accent, r.Left, 0, r.Width, Ui.X(2));
                g.DrawLine(line, r.Right - 1, 4, r.Right - 1, Height - 5);
                Rectangle tr = new Rectangle(r.Left + Pad, 0, r.Width - Pad * 2 - closeW + 4, Height);
                Color fore = d.Dirty ? Theme.Dirty : (isAct ? Theme.Ink : Theme.Muted);
                TextRenderer.DrawText(g, Label(d), Font, tr, fore, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                if (isAct || d == hover)
                {
                    Rectangle cr = CloseRect(r);
                    if (d == hover && hoverClose) using (SolidBrush cb = new SolidBrush(Theme.Line)) g.FillRectangle(cb, cr);
                    TextRenderer.DrawText(g, "×", Font, cr, Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                }
            }
            int px = (rects.Count > 0 ? rects[rects.Count - 1].Right : 0) - scroll;
            TextRenderer.DrawText(g, "+", Font, new Rectangle(px, 0, Height, Height), Theme.Muted, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
            g.DrawLine(line, 0, Height - 1, Width, Height - 1);
        }
    }

    Rectangle CloseRect(Rectangle r)
    {
        int s = Font.Height;
        return new Rectangle(r.Right - s - Pad / 2, (Height - s) / 2, s, s);
    }

    Doc HitTest(Point p, out bool onClose, out bool onPlus)
    {
        onClose = false; onPlus = false;
        for (int i = 0; i < rects.Count && i < Docs.Count; i++)
        {
            Rectangle r = rects[i];
            r.Offset(-scroll, 0);
            if (r.Contains(p)) { onClose = CloseRect(r).Contains(p); return Docs[i]; }
        }
        int px = (rects.Count > 0 ? rects[rects.Count - 1].Right : 0) - scroll;
        onPlus = p.X >= px && p.X < px + Height;
        return null;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        bool c, plus;
        Doc d = HitTest(e.Location, out c, out plus);
        if (dragDoc != null && e.Button == MouseButtons.Left)
        {
            if (!dragging && Math.Abs(e.X - dragStartX) > 8) dragging = true;
            if (dragging && d != null && d != dragDoc)
            {
                int from = Docs.IndexOf(dragDoc), to = Docs.IndexOf(d);
                if (from < 0 || to < 0) { dragDoc = null; dragging = false; return; }      // 끄는 도중에 탭이 닫혔다
                Docs.RemoveAt(from); Docs.Insert(to, dragDoc);
                if (Reordered != null) Reordered();
                Invalidate();
            }
            return;
        }
        if (d != hover || c != hoverClose) { hover = d; hoverClose = c; Invalidate(); }
        if (d != tipDoc) { tipDoc = d; tip.SetToolTip(this, d == null ? "" : d.FullPath); }
    }

    protected override void OnMouseLeave(EventArgs e) { hover = null; hoverClose = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        bool c, plus;
        Doc d = HitTest(e.Location, out c, out plus);
        if (e.Button == MouseButtons.Left)
        {
            if (d != null && !c) { dragDoc = d; dragStartX = e.X; dragging = false; if (TabSelected != null) TabSelected(d); }
        }
        else if (e.Button == MouseButtons.Middle) { if (d != null && TabClose != null) TabClose(d); }
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        bool c, plus;
        Doc d = HitTest(e.Location, out c, out plus);
        if (e.Button == MouseButtons.Left)
        {
            if (!dragging)
            {
                if (d != null && c) { if (TabClose != null) TabClose(d); }
                else if (plus && NewTab != null) NewTab();
            }
            dragDoc = null; dragging = false;
        }
        else if (e.Button == MouseButtons.Right) { if (TabContext != null) TabContext(d, e.Location); }
        base.OnMouseUp(e);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        bool c, plus;
        if (e.Button == MouseButtons.Left && HitTest(e.Location, out c, out plus) == null && !plus && NewTab != null) NewTab();
        base.OnMouseDoubleClick(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        scroll -= e.Delta;
        Invalidate();
        base.OnMouseWheel(e);
    }
}
