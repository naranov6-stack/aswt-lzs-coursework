using System.Drawing.Drawing2D;

namespace Aswt.App.Controls;

/// <summary>Кнопка с закруглёнными углами, заливкой или контуром.</summary>
public class FlatButton : Control
{
    private bool _hover, _down;

    public FlatButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Font = Theme.Ui(9.5f, FontStyle.Bold);
        ForeColor = Color.White;
        Size = new Size(140, 38);
    }

    public Color Fill { get; set; } = Theme.Accent;
    public Color HoverFill { get; set; } = ControlPaint.Light(Theme.Accent, 0.15f);
    public Color OutlineColor { get; set; } = Theme.Border;
    public bool Outline { get; set; }
    public bool Compact { get; set; }
    public int Radius { get; set; } = 9;

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Color hoverFill = ControlPaint.Light(Fill, 0.12f);
        Color fill = Outline
            ? Theme.CardHover
            : (Enabled ? (_down ? ControlPaint.Dark(Fill, 0.12f) : (_hover ? hoverFill : Fill)) : Theme.Disabled);
        if (Outline)
        {
            fill = _hover ? Theme.CardHover : Theme.Card;
            Theme.DrawRounded(g, r, Radius, Enabled ? OutlineColor : Theme.BorderSoft, 1.2f);
        }
        Theme.FillRounded(g, r, Radius, fill);
        if (!Outline)
        {
            using var pen = new Pen(Color.FromArgb(60, 255, 255, 255), 1f);
            using var path = Theme.RoundedRect(new RectangleF(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2), Radius - 1);
            g.DrawPath(pen, path);
        }

        var color = !Enabled ? Theme.Dim : (Outline ? Theme.Text : Theme.OnAccent);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var brush = new SolidBrush(color);
        g.DrawString(Text, Font, brush, new RectangleF(6, 0, Width - 12, Height), sf);
    }
}

/// <summary>Пункт бокового меню с векторной иконкой.</summary>
public class NavItem : Control
{
    private bool _hover;

    public enum IconKind { Table, Chip, Chart, Help }

    public NavItem()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Font = Theme.Ui(10f);
        Height = 44;
    }

    public IconKind Icon { get; set; } = IconKind.Table;
    public bool Selected { get; set; }
    public string Subtitle { get; set; } = "";

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        var r = new RectangleF(8, 2, Width - 16, Height - 4);
        if (Selected)
        {
            Theme.FillRounded(g, r, 10, Theme.NavSelected);
            using var pen = new Pen(Theme.Accent, 1.2f);
            using var path = Theme.RoundedRect(r, 10);
            g.DrawPath(pen, path);
            using var bar = new SolidBrush(Theme.Accent);
            g.FillRectangle(bar, 4, Height / 2 - 11, 3.5f, 22);
        }
        else if (_hover)
        {
            Theme.FillRounded(g, r, 10, Theme.Card);
        }

        var iconColor = Selected ? Theme.Accent : (_hover ? Theme.Text : Theme.Muted);
        DrawIcon(g, new RectangleF(r.X + 14, r.Y + r.Height / 2 - 9, 18, 18), iconColor);

        var textColor = Selected ? Theme.Text : (_hover ? Theme.Text : Theme.Muted);
        var sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
        using var brush = new SolidBrush(textColor);
        g.DrawString(Text, Font, brush, new RectangleF(r.X + 44, r.Y, r.Width - 50, r.Height), sf);
    }

    private void DrawIcon(Graphics g, RectangleF b, Color color)
    {
        using var pen = new Pen(color, 1.6f) { LineJoin = LineJoin.Round };
        var cx = b.X + b.Width / 2;
        var cy = b.Y + b.Height / 2;
        switch (Icon)
        {
            case IconKind.Table:
                g.DrawRectangle(pen, b.X + 2, b.Y + 4, b.Width - 4, b.Height - 7);
                g.DrawLine(pen, b.X + 2, b.Y + 9.5f, b.Right - 2, b.Y + 9.5f);
                g.DrawLine(pen, cx, b.Y + 9.5f, cx, b.Bottom - 3);
                break;
            case IconKind.Chip:
                g.DrawRectangle(pen, b.X + 4.5f, b.Y + 4.5f, b.Width - 9, b.Height - 9);
                g.DrawRectangle(pen, b.X + 7.5f, b.Y + 7.5f, b.Width - 15, b.Height - 15);
                for (int i = 0; i < 3; i++)
                {
                    float o = b.X + 7 + i * 4.5f;
                    g.DrawLine(pen, o, b.Y + 1, o, b.Y + 4.5f);
                    g.DrawLine(pen, o, b.Bottom - 1, o, b.Bottom - 4.5f);
                    g.DrawLine(pen, b.X + 1, b.Y + 7 + i * 4.5f, b.X + 4.5f, b.Y + 7 + i * 4.5f);
                    g.DrawLine(pen, b.Right - 1, b.Y + 7 + i * 4.5f, b.Right - 4.5f, b.Y + 7 + i * 4.5f);
                }
                break;
            case IconKind.Chart:
                g.DrawLine(pen, b.X + 2, b.Bottom - 4, b.Right - 2, b.Bottom - 4);
                g.DrawLine(pen, b.X + 2, b.Y + 2, b.X + 2, b.Bottom - 4);
                g.FillRectangle(new SolidBrush(color), b.X + 5.5f, b.Y + 9, 3, 7);
                g.FillRectangle(new SolidBrush(color), b.X + 10, b.Y + 5, 3, 11);
                g.FillRectangle(new SolidBrush(color), b.X + 14.5f, b.Y + 11.5f, 3, 4.5f);
                break;
            case IconKind.Help:
                g.DrawEllipse(pen, b.X + 2, b.Y + 2, b.Width - 4, b.Height - 4);
                var font = Theme.Ui(9f, FontStyle.Bold);
                using (var brush = new SolidBrush(color))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString("?", font, brush, b, sf);
                }
                break;
        }
    }
}

/// <summary>Карточка с закруглёнными углами и тонкой рамкой.</summary>
public class CardPanel : Panel
{
    public CardPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        Padding = new Padding(18, 16, 18, 16);
    }

    public int Radius { get; set; } = 14;
    public bool AccentBorder { get; set; }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Theme.FillRounded(g, r, Radius, BackColor);
        Theme.DrawRounded(g, r, Radius, AccentBorder ? Color.FromArgb(70, Theme.Accent) : Theme.Border, AccentBorder ? 1.4f : 1f);
    }
}

/// <summary>Сегментированный переключатель (например, число переменных 2…8).</summary>
public class SegmentedControl : Control
{
    private int _selected;
    private int _hoverIndex = -1;

    public SegmentedControl()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Height = 36;
        Cursor = Cursors.Hand;
        Font = Theme.Ui(9.5f, FontStyle.Bold);
    }

    public string[] Items { get; set; } = Array.Empty<string>();

    public int SelectedIndex
    {
        get => _selected;
        set
        {
            if (value < 0 || value >= Items.Length || _selected == value) return;
            _selected = value;
            Invalidate();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? SelectionChanged;

    private RectangleF ItemRect(int i, Graphics g)
    {
        if (Items.Length == 0) return RectangleF.Empty;
        float w = (Width - 6f) / Items.Length;
        return new RectangleF(3 + i * w, 3, w, Height - 6);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int idx = -1;
        using (var g = CreateGraphics())
        {
            for (int i = 0; i < Items.Length; i++)
                if (ItemRect(i, g).Contains(e.Location)) idx = i;
        }
        if (idx != _hoverIndex) { _hoverIndex = idx; Invalidate(); }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _hoverIndex = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        for (int i = 0; i < Items.Length; i++)
        {
            var r = new RectangleF(3 + i * ((Width - 6f) / Items.Length), 3, (Width - 6f) / Items.Length, Height - 6);
            if (r.Contains(e.Location)) { SelectedIndex = i; break; }
        }
        base.OnMouseDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        Theme.FillRounded(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 9, Theme.BgSoft);
        Theme.DrawRounded(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 9, Theme.BorderSoft);

        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        for (int i = 0; i < Items.Length; i++)
        {
            var r = ItemRect(i, g);
            if (i == _selected)
            {
                Theme.FillRounded(g, r, 7, Theme.Accent);
                using var brush0 = new SolidBrush(Theme.OnAccent);
                g.DrawString(Items[i], Font, brush0, r, sf);
            }
            else
            {
                if (i == _hoverIndex) Theme.FillRounded(g, r, 7, Theme.Card);
                using var brush = new SolidBrush(Theme.Muted);
                g.DrawString(Items[i], Font, brush, r, sf);
            }
        }
    }
}

/// <summary>Небольшая цветная «пилюля» для статусов и выигрыша.</summary>
public class PillLabel : Control
{
    public PillLabel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Font = Theme.Ui(8.5f, FontStyle.Bold);
        Size = new Size(120, 24);
    }

    public Color PillColor { get; set; } = Theme.Good;
    public Color TextColor { get; set; } = Theme.Bg;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        Theme.FillRounded(g, r, Height / 2f, Color.FromArgb(38, PillColor));
        Theme.DrawRounded(g, r, Height / 2f, Color.FromArgb(110, PillColor), 1f);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var brush = new SolidBrush(PillColor);
        g.DrawString(Text, Font, brush, r, sf);
    }
}
