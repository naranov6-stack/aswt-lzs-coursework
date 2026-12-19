using System.Drawing.Drawing2D;

namespace Aswt.App.Controls;

/// <summary>
/// Панель с собственной тонкой тёмной полосой прокрутки вместо системной белой.
/// Содержимое — один дочерний элемент, который смещается по вертикали.
/// </summary>
public class SmoothScrollPanel : Panel
{
    private const int BarWidth = 6;
    private const int BarMargin = 3;
    private const int MinThumb = 28;

    private Control? _content;
    private int _offset;
    private bool _dragging;
    private int _dragStartY;
    private int _dragStartOffset;
    private bool _hoverBar;

    public SmoothScrollPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
    }

    public void SetContent(Control content)
    {
        _content = content;
        if (content.Parent != this) Controls.Add(content);
        content.Location = new Point(0, 0);
        content.MouseWheel += (_, e) => { if (NeedsScroll) ScrollBy(-e.Delta / 120 * 56); };
    }

    public int ContentHeight => _content?.Height ?? 0;
    public int ViewportHeight => Math.Max(1, ClientSize.Height);
    public bool NeedsScroll => ContentHeight > ViewportHeight;
    private int MaxOffset => Math.Max(0, ContentHeight - ViewportHeight);

    /// <summary>Задать размеры содержимого и пересчитать положение полосы.</summary>
    public void SetContentSize(int width, int height)
    {
        if (_content == null) return;
        _content.SetBounds(0, -_offset, Math.Max(50, width), Math.Max(50, height));
        ClampOffset();
        Invalidate();
    }

    public void ScrollBy(int dy)
    {
        _offset = Math.Clamp(_offset + dy, 0, MaxOffset);
        ApplyOffset();
    }

    private void ClampOffset()
    {
        _offset = Math.Clamp(_offset, 0, MaxOffset);
        ApplyOffset();
    }

    private void ApplyOffset()
    {
        if (_content == null) return;
        _content.Top = -_offset;
        Invalidate();
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        ClampOffset();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (NeedsScroll) ScrollBy(-e.Delta / 120 * 56);
        base.OnMouseWheel(e);
    }

    private Rectangle BarTrack => new(Width - BarWidth - BarMargin, BarMargin,
        BarWidth, Math.Max(10, Height - BarMargin * 2));

    private Rectangle BarThumb()
    {
        var track = BarTrack;
        if (!NeedsScroll) return Rectangle.Empty;
        int h = Math.Max(MinThumb, (int)(track.Height * (double)ViewportHeight / ContentHeight));
        int y = track.Y + (int)((track.Height - h) * (double)_offset / Math.Max(1, MaxOffset));
        return new Rectangle(track.X, y, track.Width, h);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (!NeedsScroll) return;

        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var track = BarTrack;
        using (var trackBrush = new SolidBrush(Theme.Track))
            g.FillPath(trackBrush, Theme.RoundedRect(track, BarWidth / 2f));

        var thumb = BarThumb();
        var color = _dragging || _hoverBar ? Theme.ScrollThumbHover : Theme.ScrollThumb;
        using var thumbBrush = new SolidBrush(color);
        g.FillPath(thumbBrush, Theme.RoundedRect(thumb, BarWidth / 2f));
    }

    private bool InBar(Point p) => NeedsScroll && p.X >= Width - BarWidth - BarMargin - 2;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        bool hover = InBar(e.Location);
        if (hover != _hoverBar) { _hoverBar = hover; Invalidate(); }

        if (_dragging)
        {
            var track = BarTrack;
            var thumb = BarThumb();
            int range = Math.Max(1, track.Height - thumb.Height);
            int dy = e.Y - _dragStartY;
            _offset = Math.Clamp(_dragStartOffset + dy * MaxOffset / range, 0, MaxOffset);
            ApplyOffset();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (InBar(e.Location))
        {
            _dragging = true;
            _dragStartY = e.Y;
            _dragStartOffset = _offset;
            Cursor = Cursors.SizeNS;
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _dragging = false;
        Cursor = Cursors.Default;
        Invalidate();
        base.OnMouseUp(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hoverBar = false;
        Invalidate();
        base.OnMouseLeave(e);
    }
}
