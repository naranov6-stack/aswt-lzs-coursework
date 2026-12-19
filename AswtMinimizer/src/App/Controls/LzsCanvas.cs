using System.Drawing.Drawing2D;
using Aswt.Core;

namespace Aswt.App.Controls;

/// <summary>
/// Схема ЛЗС: матрица элементов с верхним Cв и нижним Cн слоями, маски MX/MY,
/// нижнее и правое обрамление, выводы элементов и анимация микротакта.
/// </summary>
public class LzsCanvas : Control
{
    private Aswt.Core.LzsEnvironment? _env;
    private string _tipText = "";
    private Point _tipPos;
    private DateTime _pulseStart = DateTime.MinValue;
    private DateTime _pulseUntil = DateTime.MinValue;
    private bool _pulseColumns;
    private (int Row, int Col)[] _pulseTargets = Array.Empty<(int, int)>();
    private (int Row, int Col)[] _pulseStarts = Array.Empty<(int, int)>();
    private int[] _lastColumnRow = Array.Empty<int>();
    private int[] _lastRowCol = Array.Empty<int>();
    private bool[] _pulseTriggeredColumns = Array.Empty<bool>();
    private bool[] _pulseTriggeredRows = Array.Empty<bool>();
    private int _pulseSelectedColumn = -1;
    private int _pulseSelectedRow = -1;
    private readonly System.Windows.Forms.Timer _pulseTimer = new() { Interval = 40 };

    public LzsCanvas()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
        Font = Theme.Ui(8.5f);
        _pulseTimer.Tick += (_, _) =>
        {
            Invalidate();
            // Не сбрасываем импульс: последний кадр остаётся на месте до следующего
            // микротакта, затем новый импульс продолжает путь с предыдущей точки.
            if (DateTime.UtcNow >= _pulseUntil)
                _pulseTimer.Stop();
        };
    }

    /// <summary>Оставлено для совместимости со старыми служебными режимами.</summary>
    public bool TwoLayer { get; set; }
    public string Placeholder { get; set; } = "";
    public (int Row, int Col)? HighlightElement { get; set; }

    public Aswt.Core.LzsEnvironment? Environment
    {
        get => _env;
        set
        {
            if (!ReferenceEquals(_env, value))
            {
                _lastColumnRow = Array.Empty<int>();
                _lastRowCol = Array.Empty<int>();
            }
            _env = value;
            Invalidate();
        }
    }

    public void ShowTipForShot(int row, int col)
    {
        if (_env == null) return;
        var L = BuildLayout();
        _tipPos = new Point((int)(L.Cx(col) + L.CW * 0.25f), (int)(L.Cy(row) - L.CH * 0.25f));
        _tipText = HitTip(_tipPos);
        Invalidate();
    }

    /// <summary>
    /// Запустить импульс Cв/Cн по проводникам. Если newCycle = false, импульс
    /// продолжает движение с предыдущего вычеркнутого элемента, а не с начала шины.
    /// </summary>
    public void PulsePhase(bool columns, int ms = 900, bool newCycle = false)
    {
        if (_env == null) return;
        if (_lastColumnRow.Length != _env.Columns)
            _lastColumnRow = Enumerable.Repeat(-1, _env.Columns).ToArray();
        if (_lastRowCol.Length != _env.Rows)
            _lastRowCol = Enumerable.Repeat(-1, _env.Rows).ToArray();
        if (newCycle)
        {
            Array.Fill(_lastColumnRow, -1);
            Array.Fill(_lastRowCol, -1);
        }

        _pulseColumns = columns;
        _pulseSelectedColumn = columns ? _env.SelectedColumn : -1;
        _pulseSelectedRow = columns ? -1 : _env.SelectedRow;
        _pulseTargets = columns
            ? _env.LastCrossedOnes.Select(x => (x.Row, x.Col)).ToArray()
            : _env.LastCrossedZeros.Select(x => (x.Row, x.Col)).ToArray();
        if (columns)
        {
            var starts = new (int Row, int Col)[_pulseTargets.Length];
            for (int i = 0; i < _pulseTargets.Length; i++)
            {
                int c = _pulseTargets[i].Col;
                starts[i] = (_lastColumnRow[c], c);
                _lastColumnRow[c] = _pulseTargets[i].Row;
            }
            _pulseStarts = starts;
        }
        else
        {
            var starts = new (int Row, int Col)[_pulseTargets.Length];
            for (int i = 0; i < _pulseTargets.Length; i++)
            {
                int r = _pulseTargets[i].Row;
                starts[i] = (r, _lastRowCol[r]);
                _lastRowCol[r] = _pulseTargets[i].Col;
            }
            _pulseStarts = starts;
        }
        _pulseTriggeredColumns = _env.ColumnExtra.ToArray();
        _pulseTriggeredRows = _env.RowExtra.ToArray();
        _pulseStart = DateTime.UtcNow;
        _pulseUntil = _pulseStart.AddMilliseconds(Math.Max(80, ms));
        _pulseTimer.Start();
        Invalidate();
    }

    /// <summary>Совместимость со служебными снимками: импульс фазы столбцов.</summary>
    public void Pulse(int col, int row, int ms = 1000) => PulsePhase(true, ms);

    public void StopPulse()
    {
        _pulseStart = _pulseUntil = DateTime.MinValue;
        _pulseTimer.Stop();
        Invalidate();
    }

    private sealed class CanvasLayout
    {
        public float X0, Y0, CW, CH, PlotW, PlotH, Xr, Yb;
        public float Cx(int c) => X0 + (c + 0.5f) * CW;
        public float Cy(int r) => Y0 + (r + 0.5f) * CH;
        public RectangleF Plot => new(X0, Y0, PlotW, PlotH);
        public RectangleF BottomSquare(int c) => new(Cx(c) - 10, Yb - 10, 20, 20);
        public RectangleF RightSquare(int r) => new(Xr - 10, Cy(r) - 10, 20, 20);
    }

    private CanvasLayout BuildLayout()
    {
        // Слева — импликанты и MY; сверху — маски MX и подписи столбцов;
        // справа и снизу — обрамляющая среда и её выходы.
        const float left = 230, top = 145, right = 125, bottom = 135;
        float w = Math.Max(160, Width - left - right);
        float h = Math.Max(90, Height - top - bottom);
        int cols = _env?.Columns ?? 8;
        int rows = _env?.Rows ?? 8;
        return new CanvasLayout
        {
            X0 = left, Y0 = top, CW = w / cols, CH = h / rows, PlotW = w, PlotH = h,
            Xr = left + w + 42, Yb = top + h + 44
        };
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_env == null) { if (_tipText.Length > 0) { _tipText = ""; Invalidate(); } return; }
        string tip = HitTip(e.Location);
        if (tip != _tipText) { _tipText = tip; Invalidate(); }
        _tipPos = e.Location;
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_tipText.Length > 0) { _tipText = ""; Invalidate(); }
    }

    private string HitTip(Point pt)
    {
        var env = _env;
        if (env == null) return "";
        var L = BuildLayout();
        int col = (int)Math.Floor((pt.X - L.X0) / L.CW);
        int row = (int)Math.Floor((pt.Y - L.Y0) / L.CH);

        if (col >= 0 && col < env.Columns && L.BottomSquare(col).Contains(pt))
        {
            bool closed = !env.ColumnMask[col];
            bool extra = env.ColumnExtra[col];
            return $"Дополнительный элемент столбца C{col + 1} (обрамление снизу). " +
                   $"Срабатывает, когда в столбце вычеркнуты все единицы; приоритет — первый слева. " +
                   (closed ? "Столбец уже закрыт покрытием."
                       : extra ? "Элемент сработал." : $"Осталось единиц: {env.RemainingColumnOnes(col)}.");
        }

        if (row >= 0 && row < env.Rows && L.RightSquare(row).Contains(pt))
        {
            bool used = env.Steps.Any(s => s.Row == row);
            bool extra = env.RowExtra[row];
            return $"Дополнительный элемент строки T{row + 1} (R{row + 1}, обрамление справа). " +
                   $"Срабатывает, когда в строке вычеркнуты все нули; приоритет — первый сверху. " +
                   (used ? "Строка уже выбрана." : extra ? "Элемент сработал." : $"Осталось нулей: {env.RemainingRowZeros(row)}.");
        }

        if (row >= 0 && row < env.Rows &&
            new RectangleF(L.X0 - 116, L.Cy(row) - 14, 70, 28).Contains(pt))
        {
            return $"T{row + 1} (R{row + 1}) — строка-импликанта {env.Matrix.Rows[row].ToConjunction(env.Matrix.NVars)}. " +
                   $"MY = {(env.RowMask[row] ? 1 : 0)}; " +
                   $"{(env.RowMask[row] ? "строка участвует в выборе" : "строка не участвует")}.";
        }

        if (col >= 0 && col < env.Columns &&
            new RectangleF(L.Cx(col) - 30, L.Y0 - 100, 60, 46).Contains(pt))
        {
            return $"C{col + 1} — столбец единичного набора {env.Matrix.Minterms[col]}. " +
                   $"MX = {(env.ColumnMask[col] ? 1 : 0)}; " +
                   $"{(env.ColumnMask[col] ? "столбец открыт" : "столбец закрыт")}. " +
                   $"Живых единиц ещё: {env.ColumnOnes(col)}.";
        }

        if (L.Plot.Contains(pt) && col >= 0 && col < env.Columns && row >= 0 && row < env.Rows)
        {
            float sw = Math.Clamp(L.CW / 4.4f, 5.8f, 24f);
            float sh = Math.Clamp(L.CH / 3.1f, 5.5f, 20f);
            float mx = L.Cx(col) + L.CW * 0.25f, my = L.Cy(row) - L.CH * 0.25f;
            var a = new RectangleF(mx - sw * 1.05f, my - sh * 1.05f, sw, sh);
            var b = new RectangleF(mx - sw * 0.10f, my - sh * 0.10f, sw, sh);
            var hit = RectangleF.Union(a, b);
            hit.Inflate(4, 4);
            if (hit.Contains(pt))
            {
                var el = env.Elements[row, col];
                string upper = el.UpperTrigger == 1 ? "B" : "A";
                string lower = el.LowerTrigger == 1 ? "B" : "A";
                string crossed = el.Bit
                    ? (el.Struck ? "; единица закрыта" : el.UpperTrigger == 1 ? "; единица вычеркнута" : "")
                    : (el.LowerTrigger == 1 ? "; нуль вычеркнут" : "");
                return $"T{row + 1}, C{col + 1}: a = {(el.Bit ? 1 : 0)}; " +
                       $"верхний слой Cв — {upper}, нижний слой Cн — {lower}{crossed}. " +
                       $"Вертикальный выход: {el.VerticalOutput}. " +
                       $"MX = {(env.ColumnMask[col] ? 1 : 0)}, MY = {(env.RowMask[row] ? 1 : 0)}.";
            }
        }
        return "";
    }

    private void DrawTip(Graphics g)
    {
        if (_tipText.Length == 0) return;
        var font = Theme.Ui(9.5f);
        var size = g.MeasureString(_tipText, font, 380);
        var r = new RectangleF(_tipPos.X + 14, _tipPos.Y + 16, size.Width + 16, size.Height + 12);
        if (r.Right > Width - 6) r.X = Width - r.Width - 6;
        if (r.Bottom > Height - 6) r.Y = _tipPos.Y - r.Height - 10;
        if (r.X < 4) r.X = 4;
        if (r.Y < 4) r.Y = 4;
        Theme.FillRounded(g, r, 6, Theme.Card);
        Theme.DrawRounded(g, r, 6, Theme.Border, 1f);
        using var br = new SolidBrush(Theme.Text);
        g.DrawString(_tipText, font, br, new RectangleF(r.X + 8, r.Y + 6, r.Width - 16, r.Height - 12));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(Theme.Bg);

        var env = _env;
        if (env == null)
        {
            using var f = new SolidBrush(Theme.Muted);
            var msg = string.IsNullOrEmpty(Placeholder) ? "Среда не задана" : Placeholder;
            g.DrawString(msg, Theme.Ui(10.5f), f, new RectangleF(40, 40, Width - 80, Height - 80));
            return;
        }

        var L = BuildLayout();
        bool light = Theme.IsLight;

        using var muted = new SolidBrush(Theme.Muted);
        using var dim = new SolidBrush(Theme.Dim);
        using var text = new SolidBrush(Theme.Text);
        using var accent = new SolidBrush(Theme.Accent);
        using var good = new SolidBrush(Theme.Good);
        using var warn = new SolidBrush(Theme.Warn);
        using var ghost = new SolidBrush(Theme.Border);

        Color wireCol = light ? Color.FromArgb(90, 28, 40, 56) : Color.FromArgb(220, 195, 208, 226);
        Color activeCol = light ? Color.FromArgb(220, 195, 20, 20) : Color.FromArgb(255, 238, 80, 70);
        Color upperCol = light ? Color.FromArgb(40, 100, 190) : Color.FromArgb(120, 180, 255);
        Color lowerCol = light ? Color.FromArgb(0, 130, 120) : Color.FromArgb(80, 210, 190);
        Color bitCol = light ? Color.FromArgb(185, 125, 0) : Color.FromArgb(255, 220, 50);
        Color elemOn = light ? Color.FromArgb(150, 0, 170, 170) : Color.FromArgb(150, 0, 200, 200);
        Color bandSel = light ? Color.FromArgb(95, 255, 236, 180) : Color.FromArgb(45, 90, 70, 25);
        Color sigOne = light ? Color.FromArgb(225, 65, 90) : Color.FromArgb(255, 125, 150);
        Color sigZero = light ? Color.FromArgb(35, 130, 205) : Color.FromArgb(95, 185, 255);
        Color clockCol = light ? Color.FromArgb(200, 165, 20) : Color.FromArgb(255, 225, 80);
        bool showSignals = env.ClocksElapsed > 0;
        using var sigOneBrush = new SolidBrush(sigOne);
        using var sigZeroBrush = new SolidBrush(sigZero);
        using var sigOneThin = new Pen(sigOne, 1.9f);
        using var sigZeroThin = new Pen(sigZero, 1.9f);
        using var sigOneBold = new Pen(sigOne, 2.3f);
        using var sigZeroBold = new Pen(sigZero, 2.3f);

        // ---- краткая подсказка и легенда слоёв
        g.DrawString("Наведите курсор на элемент схемы — подсказка; полная справка — «?».",
            Theme.Ui(9f), (Brush)muted, 8, 8);
        if (L.Y0 >= 135)
        {
            float ly = L.Y0 - 124;
            g.DrawLine(sigOneBold, 8, ly + 7, 34, ly + 7);
            g.DrawString("1", Theme.Ui(8f, FontStyle.Bold), sigOneBrush, 38, ly - 1);
            g.DrawLine(sigZeroBold, 60, ly + 7, 86, ly + 7);
            g.DrawString("0", Theme.Ui(8f, FontStyle.Bold), sigZeroBrush, 90, ly - 1);
            g.DrawString("Cв — верхний слой (столбцы), Cн — нижний (строки)",
                Theme.Ui(8f, FontStyle.Bold), muted, 8, ly + 17);
        }

        var cx = L.Cx;
        var cy = L.Cy;

        // ---- подсветка выбранного столбца и строки
        using (var band = new SolidBrush(bandSel))
        {
            if (env.SelectedColumn >= 0)
                g.FillRectangle(band,
                    new RectangleF(L.X0 + env.SelectedColumn * L.CW, L.Y0 - 40, L.CW, L.PlotH + 90));
            if (env.SelectedRow >= 0)
                g.FillRectangle(band,
                    new RectangleF(L.X0 - 40, L.Y0 + env.SelectedRow * L.CH, L.PlotW + 86, L.CH));
        }

        // ---- обрамление: горизонтальная и вертикальная шины приоритетного опроса
        using (var chain = new Pen(wireCol, 1.4f))
        {
            g.DrawLine(chain, L.X0 - 58, L.Yb, L.Xr, L.Yb);
            g.DrawLine(chain, L.Xr, L.Y0 - 54, L.Xr, L.Yb);
        }
        if (showSignals && env.Rows > 0 && env.Columns > 0)
        {
            // Сигналы на горизонтальной шине нижнего обрамления (от последней строки).
            int lastRow = env.Rows - 1;
            g.DrawLine(sigZeroBold, L.X0 - 58, L.Yb, cx(0), L.Yb);
            for (int c = 0; c < env.Columns - 1; c++)
                g.DrawLine(env.Elements[lastRow, c + 1].Bit ? sigOneBold : sigZeroBold, cx(c), L.Yb, cx(c + 1), L.Yb);
            g.DrawLine(env.Elements[lastRow, env.Columns - 1].Bit ? sigOneBold : sigZeroBold,
                cx(env.Columns - 1), L.Yb, L.Xr, L.Yb);

            // Сигналы на вертикальной шине правого обрамления (от последнего столбца).
            int lastCol = env.Columns - 1;
            g.DrawLine(sigZeroBold, L.Xr, L.Y0 - 54, L.Xr, cy(0));
            for (int r = 0; r < env.Rows - 1; r++)
                g.DrawLine(env.Elements[r + 1, lastCol].Bit ? sigOneBold : sigZeroBold, L.Xr, cy(r), L.Xr, cy(r + 1));
            g.DrawLine(env.Elements[lastRow, lastCol].Bit ? sigOneBold : sigZeroBold,
                L.Xr, cy(lastRow), L.Xr, L.Yb);
        }
        g.DrawString("T0", Theme.Ui(8.5f, FontStyle.Bold), muted, new PointF(L.X0 - 80, L.Yb - 9));
        g.DrawString("S0", Theme.Ui(8.5f, FontStyle.Bold), muted, new PointF(L.Xr - 2, L.Y0 - 78));

        // ---- столбцы: входы, маски MX, подписи
        for (int c = 0; c < env.Columns; c++)
        {
            float x = cx(c);
            bool open = env.ColumnMask[c];
            using var bus = new Pen(wireCol, 1.3f);
            g.DrawLine(bus, x, L.Y0 - 52, x, L.Yb - 10);

            if (showSignals && env.Rows > 0)
            {
                for (int r = 0; r < env.Rows; r++)
                {
                    float y1 = r == 0 ? L.Y0 - 52 : cy(r - 1);
                    float y2 = cy(r);
                    g.DrawLine(env.Elements[r, c].Bit ? sigOneThin : sigZeroThin, x, y1, x, y2);
                }
                g.DrawLine(env.Elements[env.Rows - 1, c].Bit ? sigOneThin : sigZeroThin,
                    x, cy(env.Rows - 1), x, L.Yb - 10);
            }

            var circle = new RectangleF(x - 8, L.Y0 - 68, 16, 16);
            using (var circlePen = new Pen(open ? Theme.Accent : wireCol, 1.6f))
                g.DrawEllipse(circlePen, circle);
            if (!open) g.FillEllipse(good, circle);
            using (var bitBrush = new SolidBrush(open ? Theme.Text : (light ? Color.White : Color.FromArgb(10, 20, 16))))
                g.DrawString(open ? "1" : "0", Theme.Ui(8.2f, FontStyle.Bold), bitBrush, circle, Center());

            float colFont = Math.Clamp(L.CW * 0.24f, 6.4f, 9.5f);
            string label = L.CW >= 46f
                ? $"C{c + 1} · {env.Matrix.Minterms[c]}"
                : $"C{c + 1}";
            g.DrawString(label, Theme.Ui(colFont, FontStyle.Bold), text,
                new RectangleF(x - Math.Max(24, L.CW * 0.5f), L.Y0 - 88, Math.Max(48, L.CW), 16), Center());
        }

        // ---- строки: входы MY, подписи импликант
        for (int r = 0; r < env.Rows; r++)
        {
            float y = cy(r);
            bool open = env.RowMask[r];
            using var bus = new Pen(wireCol, 1.3f);
            g.DrawLine(bus, L.X0 - 56, y, L.Xr - 10, y);
            if (showSignals)
                g.DrawLine(sigZeroThin, L.X0 - 56, y, L.X0 - 32, y);

            var circle = new RectangleF(L.X0 - 72, y - 8, 16, 16);
            using (var circlePen = new Pen(open ? Theme.Accent : wireCol, 1.6f))
                g.DrawEllipse(circlePen, circle);
            if (!open) g.FillEllipse(ghost, circle);
            using (var bitBrush = new SolidBrush(Theme.Text))
                g.DrawString(open ? "1" : "0", Theme.Ui(8.2f, FontStyle.Bold), bitBrush, circle, Center());

            float tf = Math.Clamp(L.CH * 0.19f, 7.0f, 10.5f);
            g.DrawString(env.Matrix.Rows[r].ToConjunction(env.Matrix.NVars), Theme.Ui(tf), muted,
                new RectangleF(6, y - 10, L.X0 - 126, 20),
                new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center });
            float rowFont = Math.Clamp(L.CH * 0.23f, 7.5f, 10.5f);
            g.DrawString($"T{r + 1}", Theme.Ui(rowFont, FontStyle.Bold), text,
                new RectangleF(L.X0 - 116, y - 9, 34, 18), new StringFormat { Alignment = StringAlignment.Far });
        }

        g.DrawString("MX", Theme.Display(9f), muted, new PointF(L.X0 - 62, L.Y0 - 74));
        g.DrawString("MY", Theme.Display(9f), muted, new PointF(6, L.Y0 + 4));

        // ---- нижнее обрамление: дополнительные элементы столбцов и их вертикальные выходы
        for (int c = 0; c < env.Columns; c++)
        {
            var sq = L.BottomSquare(c);
            bool closed = !env.ColumnMask[c];
            bool triggered = env.ColumnExtra[c];
            bool selected = env.SelectedColumn == c;
            Color extraFill = closed ? Theme.Good
                : selected ? Theme.Accent
                : triggered ? (light ? Color.FromArgb(140, 255, 205, 115) : Color.FromArgb(120, 115, 72, 20))
                : Theme.Border;
            using var fill = new SolidBrush(extraFill);
            using var p = new Pen(closed ? Theme.Good : selected ? Theme.Accent : triggered ? Theme.Warn : wireCol, 1.4f);
            g.FillRectangle(fill, sq);
            g.DrawRectangle(p, sq.X, sq.Y, sq.Width, sq.Height);
            using var cr = new Pen(closed || selected ? Color.White : triggered ? Theme.Warn : wireCol, 1.1f);
            g.DrawLine(cr, sq.X, sq.Y, sq.Right, sq.Bottom);
            g.DrawLine(cr, sq.X, sq.Bottom, sq.Right, sq.Y);
            if (selected)
                Theme.DrawRounded(g, new RectangleF(sq.X - 3, sq.Y - 3, sq.Width + 6, sq.Height + 6), 3, Theme.Accent, 2f);

            // вертикальный выход дополнительного элемента столбца
            float y1 = sq.Bottom, y2 = sq.Bottom + (L.Yb > 0 ? Math.Min(22, Height - sq.Bottom - 20) : 22);
            Color outColor = closed ? wireCol : triggered ? sigOne : sigZero;
            using (var stub = new Pen(showSignals ? outColor : (closed ? Theme.Good : triggered ? Theme.Warn : wireCol), 1.2f))
                g.DrawLine(stub, cx(c), y1, cx(c), y2);
            string bit = closed ? "—" : triggered ? "1" : "0";
            Brush bitBrush = closed ? muted : (showSignals ? (triggered ? sigOneBrush : sigZeroBrush) : accent);
            g.DrawString(bit, Theme.Ui(8f, FontStyle.Bold), bitBrush,
                new RectangleF(cx(c) - 8, y2 - 1, 16, 14), Center());
        }

        // ---- правое обрамление: дополнительные элементы строк и их горизонтальные выходы
        for (int r = 0; r < env.Rows; r++)
        {
            var sq = L.RightSquare(r);
            bool used = env.Steps.Any(s => s.Row == r);
            bool triggered = env.RowExtra[r];
            bool selected = env.SelectedRow == r;
            Color extraFill = used
                ? Color.FromArgb(90, Theme.Violet)
                : triggered ? (light ? Color.FromArgb(140, 255, 205, 115) : Color.FromArgb(120, 115, 72, 20))
                : Theme.Border;
            using var fill = new SolidBrush(extraFill);
            using var p = new Pen(used ? Theme.Bad : triggered ? Theme.Warn : wireCol, 1.4f);
            g.FillRectangle(fill, sq);
            g.DrawRectangle(p, sq.X, sq.Y, sq.Width, sq.Height);
            using var cr = new Pen(used ? Theme.Bad : triggered ? Theme.Warn : wireCol, 1.1f);
            g.DrawLine(cr, sq.X, sq.Y, sq.Right, sq.Bottom);
            g.DrawLine(cr, sq.X, sq.Bottom, sq.Right, sq.Y);
            if (selected)
                Theme.DrawRounded(g, new RectangleF(sq.X - 3, sq.Y - 3, sq.Width + 6, sq.Height + 6), 3, Theme.Accent, 2f);

            // горизонтальный выход строки
            float x1 = sq.Right, x2 = Math.Min(Width - 40, x1 + 22);
            bool outBit = used || triggered;
            Color outColor = outBit ? sigOne : sigZero;
            using (var stub = new Pen(showSignals ? outColor : (used ? Theme.Bad : triggered ? Theme.Warn : wireCol), 1.2f))
                g.DrawLine(stub, x1, cy(r), x2, cy(r));
            Brush outBrush = showSignals ? (outBit ? sigOneBrush : sigZeroBrush) : (used ? text : triggered ? accent : muted);
            g.DrawString(outBit ? "1" : "0", Theme.Ui(8f, FontStyle.Bold), outBrush,
                new RectangleF(x2 + 2, cy(r) - 7, 14, 14), Center());
            g.DrawString($"R{r + 1}", Theme.Ui(9.5f, used ? FontStyle.Bold : FontStyle.Regular),
                used ? text : dim, new RectangleF(x2 + 16, cy(r) - 9, 34, 18), new StringFormat());
        }

        // ---- элементы матрицы
        for (int r = 0; r < env.Rows; r++)
        {
            for (int c = 0; c < env.Columns; c++)
            {
                var el = env.Elements[r, c];
                float x = cx(c), y = cy(r);
                float sw = Math.Clamp(L.CW / 4.4f, 5.8f, 24f);
                float sh = Math.Clamp(L.CH / 3.1f, 5.5f, 20f);
                float mx = x + L.CW * 0.25f, my = y - L.CH * 0.25f;
                float letterPt = Math.Max(5.2f, Math.Min(10.5f, sw * 0.55f));
                float tagPt = Math.Max(4.5f, Math.Min(7.5f, sw * 0.30f));

                // связи через элемент
                using (var link = new Pen(wireCol, 1.2f))
                {
                    g.DrawLine(link, x, y - L.CH * 0.5f, x + L.CW * 0.5f, y);
                }
                using (var node = new SolidBrush(wireCol))
                {
                    g.FillEllipse(node, x - 2f, y - L.CH * 0.5f - 2f, 4, 4);
                    g.FillEllipse(node, x + L.CW * 0.5f - 2f, y - 2f, 4, 4);
                }

                var a = new RectangleF(mx - sw * 1.05f, my - sh * 1.05f, sw, sh);
                var b = new RectangleF(mx - sw * 0.10f, my - sh * 0.10f, sw, sh);
                bool covered = el.Struck;
                bool crossed = covered || (el.Bit ? el.UpperTrigger == 1 : el.LowerTrigger == 1);
                using var fillA = new SolidBrush(covered
                    ? (light ? Color.FromArgb(230, 234, 240) : Color.FromArgb(30, 38, 50))
                    : el.Bit ? elemOn : (light ? Color.White : Color.FromArgb(16, 24, 36)));
                using var fillB = new SolidBrush(covered
                    ? (light ? Color.FromArgb(230, 234, 240) : Color.FromArgb(30, 38, 50))
                    : el.Bit ? elemOn : (light ? Color.White : Color.FromArgb(16, 24, 36)));
                g.FillRectangle(fillA, a);
                g.FillRectangle(fillB, b);
                using var upPen = new Pen(covered ? wireCol : upperCol, 1.8f);
                using var lowPen = new Pen(covered ? wireCol : lowerCol, 1.8f);
                g.DrawRectangle(upPen, a.X, a.Y, a.Width, a.Height);
                g.DrawRectangle(lowPen, b.X, b.Y, b.Width, b.Height);

                using var stateBrush = new SolidBrush(covered
                    ? (light ? Color.FromArgb(120, 130, 145) : Color.FromArgb(110, 122, 140))
                    : (light ? Color.FromArgb(18, 22, 30) : Color.FromArgb(242, 246, 252)));
                g.DrawString(el.UpperTrigger == 1 ? "B" : "A", Theme.Ui(letterPt, FontStyle.Bold), stateBrush,
                    new RectangleF(a.X, a.Y - 1, a.Width, a.Height), Center());
                g.DrawString(el.LowerTrigger == 1 ? "B" : "A", Theme.Ui(letterPt, FontStyle.Bold), stateBrush,
                    new RectangleF(b.X, b.Y - 1, b.Width, b.Height), Center());
                using var upTag = new SolidBrush(covered ? wireCol : upperCol);
                using var lowTag = new SolidBrush(covered ? wireCol : lowerCol);
                g.DrawString("в", Theme.Ui(tagPt, FontStyle.Bold), upTag, a.X + 1, a.Y - 1);
                g.DrawString("н", Theme.Ui(tagPt, FontStyle.Bold), lowTag, b.X + 1, b.Y - 1);

                var bitRect = new RectangleF(mx + sw * 0.35f, my - sh * 1.45f, sw, sh);
                using var bitBrush = new SolidBrush(crossed
                    ? (light ? Color.FromArgb(140, 140, 140) : Color.FromArgb(135, 142, 155))
                    : bitCol);
                g.DrawString(el.Bit ? "1" : "0", Theme.Ui(letterPt + 0.4f, FontStyle.Bold), bitBrush, bitRect, Center());
                if (crossed)
                {
                    using var strike = new Pen(light ? Color.FromArgb(150, 120, 105, 90) : Color.FromArgb(200, 150, 160, 175), 1.4f);
                    g.DrawLine(strike, bitRect.Left, bitRect.Top, bitRect.Right, bitRect.Bottom);
                    g.DrawLine(strike, bitRect.Right, bitRect.Top, bitRect.Left, bitRect.Bottom);
                }
                if (el.JustCrossed || el.JustStruck)
                    Theme.DrawRounded(g, new RectangleF(a.X - 2.5f, a.Y - 2.5f, b.Right - a.X + 5, b.Bottom - a.Y + 5),
                        3, Theme.Warn, 2.1f);
                if (HighlightElement is { } he && he.Row == r && he.Col == c)
                    Theme.DrawRounded(g, new RectangleF(a.X - 4.5f, a.Y - 4.5f, b.Right - a.X + 9, b.Bottom - a.Y + 9),
                        4, activeCol, 2f);
            }
        }

        // ---- импульс Cв/Cн идёт по проводникам к вычеркиваемым элементам,
        //      затем к нижнему/правому обрамлению и по цепи приоритета.
        if (_pulseStart != DateTime.MinValue)
        {
            double total = Math.Max(1, (_pulseUntil - _pulseStart).TotalMilliseconds);
            float p = (float)Math.Clamp((DateTime.UtcNow - _pulseStart).TotalMilliseconds / total, 0, 1);
            Color pulseColor = _pulseColumns ? sigOne : sigZero;
            Color haloColor = Color.FromArgb(70, clockCol);
            const float cellPart = 0.55f, framePart = 0.80f;
            float qCell = Math.Clamp(p / cellPart, 0, 1);
            float qFrame = Math.Clamp((p - cellPart) / (framePart - cellPart), 0, 1);
            float qChain = Math.Clamp((p - framePart) / (1 - framePart), 0, 1);

            int TargetRow(int col)
            {
                for (int i = 0; i < _pulseTargets.Length; i++)
                    if (_pulseTargets[i].Col == col) return _pulseTargets[i].Row;
                return -1;
            }

            int TargetCol(int row)
            {
                for (int i = 0; i < _pulseTargets.Length; i++)
                    if (_pulseTargets[i].Row == row) return _pulseTargets[i].Col;
                return -1;
            }

            if (_pulseColumns)
            {
                {
                    for (int i = 0; i < _pulseTargets.Length; i++)
                    {
                        var (r, c) = _pulseTargets[i];
                        int sr = i < _pulseStarts.Length ? _pulseStarts[i].Row : -1;
                        float y0 = sr >= 0 && sr < r ? cy(sr) : L.Y0 - 52;
                        DrawPacket(g, cx(c), y0, cx(c), cy(r), qCell,
                            Math.Max(14, L.CH * 0.7f), pulseColor, haloColor);
                    }
                }
                if (p > cellPart)
                {
                    int n = Math.Min(env.Columns, _pulseTriggeredColumns.Length);
                    for (int c = 0; c < n; c++)
                    {
                        if (!_pulseTriggeredColumns[c]) continue;
                        int r = TargetRow(c);
                        if (r < 0) continue;
                        DrawPacket(g, cx(c), cy(r), cx(c), L.Yb - 10, qFrame,
                            Math.Max(14, L.CH * 0.7f), pulseColor, haloColor);
                    }
                }
                if (p > framePart && _pulseSelectedColumn >= 0)
                {
                    DrawPacket(g, L.X0 - 58, L.Yb, cx(_pulseSelectedColumn), L.Yb, qChain,
                        Math.Max(18, L.CW * 0.7f), pulseColor, haloColor);
                }
            }
            else
            {
                {
                    for (int i = 0; i < _pulseTargets.Length; i++)
                    {
                        var (r, c) = _pulseTargets[i];
                        int sc = i < _pulseStarts.Length ? _pulseStarts[i].Col : -1;
                        float x0 = sc >= 0 && sc < c ? cx(sc) : L.X0 - 56;
                        DrawPacket(g, x0, cy(r), cx(c), cy(r), qCell,
                            Math.Max(18, L.CW * 0.7f), pulseColor, haloColor);
                    }
                }
                if (p > cellPart)
                {
                    int n = Math.Min(env.Rows, _pulseTriggeredRows.Length);
                    for (int r = 0; r < n; r++)
                    {
                        if (!_pulseTriggeredRows[r]) continue;
                        int c = TargetCol(r);
                        if (c < 0) continue;
                        DrawPacket(g, cx(c), cy(r), L.Xr - 10, cy(r), qFrame,
                            Math.Max(18, L.CW * 0.7f), pulseColor, haloColor);
                    }
                }
                if (p > framePart && _pulseSelectedRow >= 0)
                {
                    DrawPacket(g, L.Xr, L.Y0 - 54, L.Xr, cy(_pulseSelectedRow), qChain,
                        Math.Max(14, L.CH * 0.7f), pulseColor, haloColor);
                }
            }
        }

        DrawTip(g);
    }

    private static void DrawPacket(Graphics g, float sx, float sy, float ex, float ey,
        float progress, float length, Color color, Color haloColor)
    {
        float p = Math.Clamp(progress, 0, 1);
        if (p <= 0.005f)
        {
            using var startBrush = new SolidBrush(color);
            g.FillEllipse(startBrush, sx - 4, sy - 4, 8, 8);
            return;
        }
        float dx = ex - sx, dy = ey - sy;
        float total = MathF.Sqrt(dx * dx + dy * dy);
        if (total < 1f) return;
        float head = total * p;
        float tail = Math.Max(0, head - length);
        float x1 = sx + dx * tail / total, y1 = sy + dy * tail / total;
        float x2 = sx + dx * head / total, y2 = sy + dy * head / total;
        using var halo = new Pen(haloColor, 8f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        using var core = new Pen(color, 2.9f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(halo, x1, y1, x2, y2);
        g.DrawLine(core, x1, y1, x2, y2);
        using var headBrush = new SolidBrush(color);
        g.FillEllipse(headBrush, x2 - 4, y2 - 4, 8, 8);
    }

    private static StringFormat Center() => new()
    {
        Alignment = StringAlignment.Center,
        LineAlignment = StringAlignment.Center
    };
}
