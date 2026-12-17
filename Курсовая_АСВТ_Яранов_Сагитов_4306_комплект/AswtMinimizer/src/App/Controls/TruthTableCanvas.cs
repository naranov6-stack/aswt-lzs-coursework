using System.Drawing.Drawing2D;

namespace Aswt.App.Controls;

/// <summary>Интерактивная таблица истинности: клик по клетке включает/выключает набор.</summary>
public class TruthTableCanvas : Control
{
    private readonly HashSet<int> _on = new();
    private int _n = 4;
    private int _hover = -1;
    private bool _dragging;
    private bool _dragValue;
    private bool _dragChanged;

    public TruthTableCanvas()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        Cursor = Cursors.Hand;
        Font = Theme.Ui(9f);
    }

    public event EventHandler? SelectionChanged;

    public int Variables
    {
        get => _n;
        set
        {
            _n = Math.Clamp(value, 2, 8);
            _on.RemoveWhere(m => m >= (1 << _n));
            Invalidate();
        }
    }

    public IReadOnlyCollection<int> SelectedMinterms => _on;

    public void SetMinterms(IEnumerable<int> values)
    {
        _on.Clear();
        foreach (int v in values)
            if (v >= 0 && v < (1 << _n)) _on.Add(v);
        Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetAll(bool value)
    {
        _on.Clear();
        if (value)
            for (int i = 0; i < (1 << _n); i++) _on.Add(i);
        Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Toggle(int minterm)
    {
        if (!_on.Remove(minterm)) _on.Add(minterm);
        Invalidate();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private int Total => 1 << _n;
    private int ColCount => Total <= 2 ? 2 : (Total <= 4 ? 2 : (Total <= 16 ? 4 : (Total <= 64 ? 8 : 16)));
    private int RowCount => Math.Max(1, Total / ColCount);
    private int LeftGutter => RowCount > 1 ? 52 : 10;

    /// <summary>Высота одной клетки: при большом числе строк уменьшается, чтобы таблица была компактной.</summary>
    public int CellHeightOverride { get; set; }
    private int CellHeight => CellHeightOverride > 0 ? CellHeightOverride : (RowCount <= 2 ? 74 : (RowCount <= 8 ? 46 : 29));

    /// <summary>Высота, необходимая для отображения всех строк таблицы (для прокрутки).</summary>
    public int PreferredHeight => 30 + RowCount * (CellHeight + 6) + 2;

    private (float cw, float ch) CellSize()
    {
        const float gap = 6f;
        float cw = (Width - LeftGutter - 10 - (ColCount - 1) * gap) / ColCount;
        cw = Math.Clamp(cw, 26f, 136f);
        return (cw, CellHeight);
    }

    /// <summary>Левый край всей сетки: при малом числе столбцов таблица центрируется по ширине.</summary>
    private float GridLeft(float cw)
    {
        float gridW = ColCount * cw + (ColCount - 1) * 6f;
        float total = LeftGutter + gridW;
        return Math.Max(0, (Width - total) / 2f);
    }

    private RectangleF CellRect(int index, float cw, float ch)
    {
        int col = index % ColCount;
        int row = index / ColCount;
        float x = GridLeft(cw) + LeftGutter + col * (cw + 6);
        float y = 30 + row * (ch + 6);
        return new RectangleF(x, y, cw, ch);
    }

    private int HitTest(Point p)
    {
        var (cw, ch) = CellSize();
        for (int i = 0; i < Total; i++)
            if (CellRect(i, cw, ch).Contains(p)) return i;
        return -1;
    }

    private void SetCell(int minterm, bool value)
    {
        if (value) _on.Add(minterm); else _on.Remove(minterm);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int h = HitTest(e.Location);
        if (_dragging && h >= 0)
        {
            if (_on.Contains(h) != _dragValue)
            {
                SetCell(h, _dragValue);
                _dragChanged = true;
                Invalidate();
            }
        }
        if (h != _hover)
        {
            _hover = h;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _hover = -1; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        int h = HitTest(e.Location);
        if (h < 0) return;
        _dragging = true;
        _dragChanged = false;
        _dragValue = !_on.Contains(h);
        SetCell(h, _dragValue);
        _dragChanged = true;
        _hover = h;
        Capture = true;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_dragging) return;
        _dragging = false;
        Capture = false;
        if (_dragChanged)
        {
            _dragChanged = false;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private static bool _logged;

    protected override void OnPaint(PaintEventArgs e)
    {
        if (!_logged)
        {
            _logged = true;
            UiLog.Write($"TruthTable: size={Width}x{Height} n={_n} total={Total} on={_on.Count}");
        }
        try
        {
            PaintCore(e);
        }
        catch (Exception ex)
        {
            UiLog.Write("TruthTable paint error: " + ex);
        }
    }

    private void PaintCore(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        var (cw, ch) = CellSize();
        float gx = GridLeft(cw);
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var dimBrush = new SolidBrush(Theme.Dim);
        int colBits = ColCount > 1 ? (int)Math.Log2(ColCount) : 0;

        // где какие переменные: X1 — младший разряд
        if (ColCount > 1)
        {
            string top = colBits <= 1 ? "X1" : $"X1…X{colBits}";
            g.DrawString(top, Theme.Mono(7f), dimBrush, new RectangleF(gx + LeftGutter, 0, cw * ColCount, 14), sf);
        }
        if (RowCount > 1)
        {
            int rowBits = _n - colBits;
            string left = rowBits <= 1 ? $"X{colBits + 1}" : $"X{colBits + 1}…X{_n}";
            g.DrawString(left, Theme.Mono(7f), dimBrush, new RectangleF(2, 0, Math.Max(24, LeftGutter - 4), 14), sf);
        }

        // подписи строк — старшие разряды наборов
        if (RowCount > 1)
        {
            for (int r = 0; r < RowCount; r++)
            {
                string prefix = Convert.ToString(r, 2).PadLeft(_n - colBits, '0');
                float y = 30 + r * (ch + 6);
                using var b = new SolidBrush(Theme.Dim);
                g.DrawString(prefix, Theme.Mono(8f), b, new RectangleF(gx + 2, y, LeftGutter - 8, ch), sf);
            }
        }

        // подписи столбцов — младшие разряды
        if (ColCount > 1 && cw >= 40)
        {
            for (int c = 0; c < ColCount; c++)
            {
                string label = Convert.ToString(c, 2).PadLeft(colBits, '0');
                float x = gx + LeftGutter + c * (cw + 6);
                using var b = new SolidBrush(Color.FromArgb(120, Theme.Muted));
                g.DrawString(label, Theme.Mono(7.5f), b, new RectangleF(x, 14, cw, 16), sf);
            }
        }

        for (int i = 0; i < Total; i++)
        {
            var rect = CellRect(i, cw, ch);
            bool on = _on.Contains(i);
            bool hover = i == _hover;

            Color fill = on ? Color.FromArgb(52, Theme.Accent) : Theme.BgSoft;
            if (hover) fill = on ? Color.FromArgb(64, Theme.Accent) : Theme.CardHover;
            Theme.FillRounded(g, rect, 7, fill);
            Theme.DrawRounded(g, rect, 7, on ? Color.FromArgb(150, Theme.Accent) : Theme.BorderSoft, 1f);

            var idxRect = new RectangleF(rect.X, rect.Y + 3, rect.Width, Math.Min(14, ch * 0.35f));
            using var idxBrush = new SolidBrush(on ? Theme.Text : Theme.Dim);
            g.DrawString(i.ToString(), Theme.Mono(8f), idxBrush, idxRect, sf);

            var valRect = new RectangleF(rect.X, rect.Y + ch * 0.3f, rect.Width, ch * 0.68f);
            using var valBrush = new SolidBrush(on ? Theme.Accent : Theme.Dim);
            g.DrawString(on ? "1" : "0", Theme.Display(11f), valBrush, valRect, sf);
        }
    }
}
