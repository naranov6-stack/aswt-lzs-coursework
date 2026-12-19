using System.Drawing.Drawing2D;

namespace Aswt.App.Controls;

/// <summary>Тонкая полоса прогресса с подписью: используется в эксперименте.</summary>
public class ProgressBarView : Control
{
    private int _maximum = 100;
    private int _value;

    public ProgressBarView()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Theme.Card;
        Font = Theme.Ui(8.5f);
        Height = 36;
    }

    public int Maximum
    {
        get => _maximum;
        set
        {
            _maximum = Math.Max(1, value);
            if (_value > _maximum) _value = _maximum;
            Invalidate();
        }
    }

    public int Value
    {
        get => _value;
        set
        {
            _value = Math.Clamp(value, 0, _maximum);
            Invalidate();
        }
    }

    public string Caption { get; set; } = "";

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(Theme.Card);

        // подпись слева, проценты справа
        var percent = _maximum <= 0 ? 0 : (int)Math.Round(100.0 * _value / _maximum);
        using (var muted = new SolidBrush(Theme.Muted))
        using (var accent = new SolidBrush(Theme.Accent))
        using (var left = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
        using (var right = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center })
        {
            g.DrawString(Caption, Font, muted, new RectangleF(0, 0, Width - 44, 18), left);
            g.DrawString($"{percent} %", Font, accent, new RectangleF(Width - 44, 0, 44, 18), right);
        }

        var track = new RectangleF(0, Height - 8, Width, 6);
        Theme.FillRounded(g, track, 3f, Theme.Track);

        if (_value <= 0) return;

        float width = Math.Max(6f, (float)Width * _value / _maximum);
        var fill = new RectangleF(0, Height - 8, Math.Min(Width, width), 6);
        using var brush = new LinearGradientBrush(
            new RectangleF(0, fill.Y, Math.Max(1, Width), fill.Height),
            Theme.Accent, Theme.Violet, 0f);
        using var path = Theme.RoundedRect(fill, 3f);
        g.FillPath(brush, path);
    }
}
