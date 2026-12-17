using System.Drawing.Drawing2D;

namespace Aswt.App.Controls;

/// <summary>
/// Схема ЛЗС в стиле демонстрационной программы практикума: элементы — пары
/// квадратов на пересечении шин, входы столбцов C со входами s, входы строк T,
/// выходы импликант R, нижний ряд элементов, маски MX/MY.
/// </summary>
public class LzsCanvas : Control
{
    private static readonly string SignalStyle = System.Environment.GetEnvironmentVariable("ASWT_SIGNAL") ?? "1";
    private Aswt.Core.LzsEnvironment? _env;
    private string _tipText = "";
    private Point _tipPos;
    private int _pulseCol = -1, _pulseRow = -1;
    private DateTime _pulseUntil = DateTime.MinValue;
    private DateTime _pulseStart = DateTime.MinValue;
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
            if (DateTime.UtcNow >= _pulseUntil)
            {
                _pulseTimer.Stop();
                if (_lastPhase.Length > 0) { _lastPhase = ""; PhaseChanged?.Invoke(""); }
            }
        };
    }

    public bool TwoLayer { get; set; }
    public string Placeholder { get; set; } = "";
    public (int Row, int Col)? HighlightElement { get; set; }

    public Aswt.Core.LzsEnvironment? Environment
    {
        get => _env;
        set { _env = value; Invalidate(); }
    }

    public void ShowTipForShot(int row, int col)
    {
        if (_env == null) return;
        var L = BuildLayout();
        _tipPos = new Point((int)(L.X0 + (col + 0.5f) * L.CW + L.CW * 0.25f),
            (int)(L.Y0 + (row + 0.5f) * L.CH - L.CH * 0.25f));
        _tipText = HitTip(_tipPos);
        Invalidate();
    }

    public void Pulse(int col, int row, int ms = 1400)
    {
        _pulseCol = col;
        _pulseRow = row;
        _pulseStart = DateTime.UtcNow;
        _pulseUntil = DateTime.UtcNow.AddMilliseconds(ms);
        _pulseTimer.Start();
        Invalidate();
    }

    public void StopPulse()
    {
        _pulseCol = -1; _pulseRow = -1;
        _pulseUntil = DateTime.MinValue;
        _pulseTimer.Stop();
        _lastPhase = "";
        Invalidate();
    }

    public event Action<string>? PhaseChanged;
    private string _lastPhase = "";
    public event Action<int>? ColumnClicked;
    public event Action<int>? RowClicked;
    public event Action<int, int>? ElementClicked;

    private sealed class Layout
    {
        public float X0, Y0, CW, CH;
        public RectangleF Plot;
        public bool ColumnAt(float x, out int col)
        {
            col = (int)((x - X0) / CW);
            return col >= 0 && col < (int)(Plot.Width / CW);
        }
        public bool RowAt(float y, out int row)
        {
            row = (int)((y - Y0) / CH);
            return row >= 0 && row < (int)(Plot.Height / CH);
        }
    }

    private Layout BuildLayout()
    {
        float left = 250, top = 155, right = 150, bottom = 150;
        float w = Math.Max(120, Width - left - right);
        float h = Math.Max(80, Height - top - bottom);
        int cols = _env?.Columns ?? 8;
        int rows = _env?.Rows ?? 8;
        return new Layout
        {
            X0 = left, Y0 = top, CW = w / cols, CH = h / rows,
            Plot = new RectangleF(left, top, w, h)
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
        float w = L.Plot.Width, h = L.Plot.Height;
        int col = (int)Math.Floor((pt.X - L.X0) / L.CW);
        int row = (int)Math.Floor((pt.Y - L.Y0) / L.CH);
        float x = L.X0 + (col + 0.5f) * L.CW;
        float y = L.Y0 + (row + 0.5f) * L.CH;

        // нижний ряд обрамления: только квадрат
        if (col >= 0 && col < env.Columns &&
            new RectangleF(x - 14, L.Y0 + h + 26, 28, 28).Contains(pt))
        {
            return $"Дополнительный элемент столбца C{col + 1} (обрамление снизу). " +
                   $"{(env.ColumnMask[col] ? "Серый — столбец открыт" : "Зелёный — столбец покрыт")}. " +
                   "В упрощённой модели служит индикатором, а не пересчитывает приоритет";
        }

        // выход R: квадрат и подпись R_i
        if (row >= 0 && row < env.Rows &&
            new RectangleF(L.X0 + w + 32, y - 14, 72, 28).Contains(pt))
        {
            return $"R{row + 1} — выход строки T{row + 1}; " +
                   (env.Steps.Any(st => st.Row == row) ? "импликанта выбрана" : "импликанта ещё не выбрана");
        }

        // столбец C: подпись, кружок и s
        if (col >= 0 && col < env.Columns &&
            new RectangleF(x - 28, L.Y0 - 92, 56, 46).Contains(pt))
        {
            return $"C{col + 1} — столбец набора {env.Matrix.Minterms[col]}. Столбец {(env.ColumnMask[col] ? "открыт" : "закрыт")} " +
                   $"({(env.ColumnMask[col] ? 1 : 0)}); s — служебный вход столбца";
        }

        // строка T: подпись и кружок
        if (row >= 0 && row < env.Rows &&
            new RectangleF(L.X0 - 112, y - 14, 62, 28).Contains(pt))
        {
            return $"T{row + 1} (R{row + 1}) — строка-импликанта {env.Matrix.Rows[row].ToConjunction(env.Matrix.NVars)}. " +
                   $"Строка {(env.RowMask[row] ? "участвует" : "не участвует")} ({(env.RowMask[row] ? 1 : 0)})";
        }

        // элемент: только пара квадратов a и b
        if (L.Plot.Contains(pt) && col >= 0 && col < env.Columns && row >= 0 && row < env.Rows)
        {
            float sw = Math.Max(10f, Math.Min(26f, L.CW / 4.2f));
            float sh = Math.Max(9f, Math.Min(22f, L.CH / 3.0f));
            float mx = x + L.CW * 0.25f, my = y - L.CH * 0.25f;
            var a = new RectangleF(mx - sw * 1.05f, my - sh * 1.05f, sw, sh);
            var b = new RectangleF(mx - sw * 0.10f, my - sh * 0.10f, sw, sh);
            var hit = RectangleF.Union(a, b);
            hit.Inflate(3, 3);
            if (hit.Contains(pt))
            {
                var el = env.Elements[row, col];
                if (TwoLayer)
                {
                    string up = el.UpperTrigger == 1 ? "B" : "A";
                    string low = el.LowerTrigger == 1 ? "B" : "A";
                    return $"T{row + 1}, C{col + 1}: a = {(el.Bit ? 1 : 0)}; верхний слой Cв — {up}, нижний слой Cн — {low}" +
                           (el.Struck ? "; единица вычеркнута" : "") +
                           $"; столбец {(env.ColumnMask[col] ? "открыт" : "закрыт")}, строка {(env.RowMask[row] ? "участвует" : "не участвует")}";
                }
                string trig = el.Trigger == 1 ? "B (это 1)" : "A (это 0)";
                return $"T{row + 1}, C{col + 1}: значение {(el.Bit ? 1 : 0)}; триггер {trig}" +
                       (el.Struck ? "; единица вычеркнута" : "") +
                       $"; столбец {(env.ColumnMask[col] ? "открыт" : "закрыт")}, строка {(env.RowMask[row] ? "участвует" : "не участвует")}";
            }
        }
        return "";
    }

    private void DrawTip(Graphics g)
    {
        if (_tipText.Length == 0) return;
        var font = Theme.Ui(9.5f);
        var size = g.MeasureString(_tipText, font, 360);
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

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (_env == null) return;
        var L = BuildLayout();
        if (e.Y < L.Y0 + 10 && e.X >= L.X0 - 40)
        {
            if (L.ColumnAt(e.X, out int c)) { ColumnClicked?.Invoke(c); return; }
        }
        if (e.X < L.X0 + 10 && e.Y >= L.Y0 - 10)
        {
            if (L.RowAt(e.Y, out int r)) { RowClicked?.Invoke(r); return; }
        }
        if (L.Plot.Contains(e.Location) && L.ColumnAt(e.X, out int cc) && L.RowAt(e.Y, out int rr))
            ElementClicked?.Invoke(rr, cc);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        if (SignalStyle == "5" && Theme.IsLight) g.Clear(Color.White); else g.Clear(Theme.Bg);

        var env = _env;
        if (env == null)
        {
            using var f = new SolidBrush(Theme.Muted);
            var msg = string.IsNullOrEmpty(Placeholder) ? "Среда не задана" : Placeholder;
            g.DrawString(msg, Theme.Ui(10.5f), f, new RectangleF(40, 40, Width - 80, Height - 80));
            return;
        }

        var L = BuildLayout();
        float w = L.Plot.Width, h = L.Plot.Height;
        using var muted = new SolidBrush(Theme.Muted);
        using var dim = new SolidBrush(Theme.Dim);
        using var text = new SolidBrush(Theme.Text);
        using var accent = new SolidBrush(Theme.Accent);
        using var good = new SolidBrush(Theme.Good);
        using var warn = new SolidBrush(Theme.Warn);
        using var ghost = new SolidBrush(Theme.Border);

        bool light = Theme.IsLight;
        float cx(int c) => L.X0 + (c + 0.5f) * L.CW;
        float cy(int r) => L.Y0 + (r + 0.5f) * L.CH;
        if (TwoLayer)
        {
            using var upperBrush = new SolidBrush(light ? Color.FromArgb(40, 100, 190) : Color.FromArgb(120, 180, 255));
            using var lowerBrush = new SolidBrush(light ? Color.FromArgb(0, 130, 120) : Color.FromArgb(80, 210, 190));
            g.DrawString("Cв — верхний слой", Theme.Ui(8f, FontStyle.Bold), upperBrush, new PointF(6, L.Y0 - 106));
            g.DrawString("Cн — нижний слой", Theme.Ui(8f, FontStyle.Bold), lowerBrush, new PointF(6, L.Y0 - 90));
            g.DrawString("MX", Theme.Ui(8.5f, FontStyle.Bold), muted, new PointF(6, L.Y0 - 70));
            g.DrawString("MY", Theme.Ui(8.5f, FontStyle.Bold), muted, new PointF(6, L.Y0 - 54));
        }
        else
        {
            g.DrawString("MX", Theme.Ui(8.5f, FontStyle.Bold), muted, new PointF(6, L.Y0 - 76));
            g.DrawString("MY", Theme.Ui(8.5f, FontStyle.Bold), muted, new PointF(6, L.Y0 - 18));
        }
        Color wireCol = light ? Color.FromArgb(90, 28, 40, 56) : Color.FromArgb(220, 195, 208, 226);
        Color activeCol = light ? Color.FromArgb(220, 195, 20, 20) : Color.FromArgb(255, 238, 80, 70);
        Color elemOn = light ? Color.FromArgb(150, 0, 170, 170) : Color.FromArgb(150, 0, 200, 200);
        Color bandSel = light ? Color.FromArgb(110, 255, 236, 180) : Color.FromArgb(60, 90, 70, 25);
        Color upperCol = light ? Color.FromArgb(40, 100, 190) : Color.FromArgb(120, 180, 255);
        Color lowerCol = light ? Color.FromArgb(0, 130, 120) : Color.FromArgb(80, 210, 190);
        Color cellText = light ? Color.FromArgb(18, 22, 30) : Color.FromArgb(242, 246, 252);
        Color signalCol = activeCol, passedCol = activeCol;
        float signalW = 3.2f;
        bool showHead = false, haloOn = false;
        switch (SignalStyle)
        {
            case "1": signalCol = Color.FromArgb(255, 255, 130, 0); break;
            case "2": signalCol = Color.FromArgb(255, 255, 130, 0); showHead = true; break;
            case "3": signalW = 6f; haloOn = true; break;
            case "4": signalCol = light ? Color.FromArgb(0, 110, 200) : Color.FromArgb(255, 255, 130, 0); break;
            case "5": if (light) passedCol = Color.FromArgb(255, 200, 160, 160); break;
        }
        bool pulsingNow = DateTime.UtcNow < _pulseUntil && _pulseCol >= 0 && _pulseRow >= 0;
        float pulseProg = 1f;
        if (pulsingNow)
        {
            double total0 = Math.Max(1, (_pulseUntil - _pulseStart).TotalMilliseconds);
            pulseProg = (float)Math.Clamp((DateTime.UtcNow - _pulseStart).TotalMilliseconds / total0, 0, 1);
        }

        // ---- короткая подсказка вместо легенды
        g.DrawString("Наведите курсор на элемент схемы — подсказка; полная справка — «?».",
            Theme.Ui(9.5f), (Brush)muted, 12, 8);

        // ---- столбцы: входы s, кружки MX, шины
        for (int c = 0; c < env.Columns; c++)
        {
            float x = cx(c);
            bool open = env.ColumnMask[c] || (pulsingNow && env.Elements[_pulseRow, c].JustStruck);
            using var bus = new Pen(open ? Theme.Accent : wireCol, open ? 1.9f : 1.3f);
            g.DrawLine(bus, x, L.Y0 - 52, x, L.Y0 + h + 22);

            var circle = new RectangleF(x - 8, L.Y0 - 68, 16, 16);
            if (open)
            {
                g.DrawEllipse(new Pen(Theme.Accent, 1.6f), circle);
            }
            else
            {
                g.FillEllipse(good, circle);
                g.DrawEllipse(new Pen(Theme.Good, 1.6f), circle);
            }
            using (var bitBrush = new SolidBrush(open ? Theme.Text : (light ? Color.White : Color.FromArgb(10, 20, 16))))
                g.DrawString(open ? "1" : "0", Theme.Ui(8.5f, FontStyle.Bold), bitBrush, circle, Center());
            g.DrawString($"C{c + 1} · {env.Matrix.Minterms[c]}", Theme.Ui(9.5f, FontStyle.Bold), text,
                new RectangleF(x - 26, L.Y0 - 88, 52, 16), Center());
            g.DrawString("s", Theme.Ui(8.5f), muted, new RectangleF(x + 9, L.Y0 - 78, 14, 12), new StringFormat());
        }

        // ---- строки: входы T, кружки MY, шины, выходы R
        for (int r = 0; r < env.Rows; r++)
        {
            float y = cy(r);
            bool open = env.RowMask[r];
            using var bus = new Pen(open ? Theme.Accent : wireCol, open ? 1.9f : 1.3f);
            g.DrawLine(bus, L.X0 - 56, y, L.X0 + w + 34, y);

            var circle = new RectangleF(L.X0 - 72, y - 8, 16, 16);
            g.DrawEllipse(new Pen(open ? Theme.Accent : wireCol, 1.6f), circle);
            if (!open) g.FillEllipse(ghost, circle);
            using (var bitBrush = new SolidBrush(Theme.Text))
                g.DrawString(open ? "1" : "0", Theme.Ui(8.5f, FontStyle.Bold), bitBrush, circle, Center());
            float tf = Math.Clamp(L.CH * 0.18f, 8.5f, 10.5f);
            g.DrawString(env.Matrix.Rows[r].ToConjunction(env.Matrix.NVars), Theme.Ui(tf), muted,
                new RectangleF(6, y - 10, L.X0 - 116, 20),
                new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center });
            g.DrawString($"T{r + 1}", Theme.Ui(10.5f, FontStyle.Bold), text,
                new RectangleF(L.X0 - 108, y - 9, 34, 18), new StringFormat { Alignment = StringAlignment.Far });

            var sq = new RectangleF(L.X0 + w + 36, y - 10, 20, 20);
            bool used = env.Steps.Any(s => s.Row == r);
            if (pulsingNow && env.Steps.Count > 0 && env.Steps[^1].Row == r && pulseProg < 0.99f) used = false;
            using var p = new Pen(used ? Theme.Bad : wireCol, 1.6f);
            g.FillRectangle(used ? new SolidBrush(Color.FromArgb(70, Theme.Violet)) : ghost, sq);
            g.DrawRectangle(p, sq.X, sq.Y, sq.Width, sq.Height);
            using (var cr = new Pen(used ? Theme.Bad : wireCol, 1f))
            {
                g.DrawLine(cr, sq.X, sq.Y, sq.Right, sq.Bottom);
                g.DrawLine(cr, sq.X, sq.Bottom, sq.Right, sq.Y);
            }
            g.DrawString($"R{r + 1}", Theme.Ui(10.5f, used ? FontStyle.Bold : FontStyle.Regular),
                used ? text : dim, new RectangleF(sq.Right + 6, y - 9, 40, 18), new StringFormat());
        }

        // ---- пройденные такты: шины остаются красными, как в demo2
        int completedSteps = pulsingNow ? Math.Max(0, env.Steps.Count - 1) : env.Steps.Count;
        for (int si = 0; si < completedSteps; si++)
        {
            var st = env.Steps[si];
            using var red = new Pen(passedCol, 2.4f);
            g.DrawLine(red, cx(st.Column), L.Y0 - 52, cx(st.Column), L.Y0 + h + 22);
            g.DrawLine(red, L.X0 - 56, cy(st.Row), L.X0 + w + 34, cy(st.Row));
        }

        // ---- подсветка выбранных строки и столбца
        if (!pulsingNow && env.SelectedColumn >= 0)
            g.FillRectangle(new SolidBrush(bandSel),
                new RectangleF(L.X0 + env.SelectedColumn * L.CW, L.Y0 - 40, L.CW, h + 60));
        if (!pulsingNow && env.SelectedRow >= 0)
            g.FillRectangle(new SolidBrush(bandSel),
                new RectangleF(L.X0 - 40, L.Y0 + env.SelectedRow * L.CH, w + 70, L.CH));

        // ---- элементы: пара квадратов на пересечении шин
        bool pulseActive = DateTime.UtcNow < _pulseUntil && _pulseCol >= 0 && _pulseRow >= 0;
        float pulseP = 0;
        int[] pendingCols = Array.Empty<int>();
        if (pulseActive)
        {
            double tot = Math.Max(1, (_pulseUntil - _pulseStart).TotalMilliseconds);
            pulseP = (float)Math.Clamp((DateTime.UtcNow - _pulseStart).TotalMilliseconds / tot, 0, 1);
            pendingCols = Enumerable.Range(0, env.Columns)
                .Where(c => env.Elements[_pulseRow, c].JustStruck).ToArray();
        }

        for (int r = 0; r < env.Rows; r++)
        {
            for (int c = 0; c < env.Columns; c++)
            {
                var el = env.Elements[r, c];
                bool pending = false, current = false;
                if (pulseActive && r == _pulseRow && pendingCols.Length > 0)
                {
                    int idx = Array.IndexOf(pendingCols, c);
                    if (idx >= 0)
                    {
                        float rx0e = L.X0 - 56, rx1e = L.X0 + w + 34;
                        float thr = 0.30f + 0.70f * ((cx(c) - rx0e) / (rx1e - rx0e));
                        float startThr = Math.Max(0.30f, thr - 0.70f * (L.CW / (rx1e - rx0e)));
                        pending = pulseP < thr;
                        current = pending && pulseP >= startThr;
                    }
                }
                bool visStruck = el.Struck && !pending;
                float x = cx(c), y = cy(r);
                float sw = Math.Max(10f, Math.Min(26f, L.CW / 4.2f));
                float sh = Math.Max(9f, Math.Min(22f, L.CH / 3.0f));
                float mx = x + L.CW * 0.25f, my = y - L.CH * 0.25f;

                // наклонная связь: столбец сверху -> строка справа, через пару
                using (var link = new Pen(wireCol, 1.4f))
                {
                    g.DrawLine(link, x, y - L.CH * 0.5f, x + L.CW * 0.5f, y);
                }
                using (var node = new SolidBrush(wireCol))
                {
                    g.FillEllipse(node, x - 2.5f, y - L.CH * 0.5f - 2.5f, 5, 5);
                    g.FillEllipse(node, x + L.CW * 0.5f - 2.5f, y - 2.5f, 5, 5);
                }

                // пара квадратов по диагонали (как на фото)
                var a = new RectangleF(mx - sw * 1.05f, my - sh * 1.05f, sw, sh);
                var b = new RectangleF(mx - sw * 0.10f, my - sh * 0.10f, sw, sh);
                using var pen = new Pen(visStruck ? wireCol : el.Bit ? Color.FromArgb(220, 0, 120, 120) : wireCol, 1.5f);
                using var fill = new SolidBrush(visStruck ? (light ? Color.FromArgb(232, 236, 240) : Color.FromArgb(30, 38, 50))
                    : el.Bit ? elemOn : (light ? Color.White : Color.FromArgb(16, 24, 36)));
                g.FillRectangle(fill, a);
                g.FillRectangle(fill, b);
                if (TwoLayer)
                {
                    using var upPen = new Pen(visStruck ? wireCol : upperCol, 2.0f);
                    using var lowPen = new Pen(visStruck ? wireCol : lowerCol, 2.0f);
                    g.DrawRectangle(upPen, a.X, a.Y, a.Width, a.Height);
                    g.DrawRectangle(lowPen, b.X, b.Y, b.Width, b.Height);
                }
                else
                {
                    g.DrawRectangle(pen, a.X, a.Y, a.Width, a.Height);
                    g.DrawRectangle(pen, b.X, b.Y, b.Width, b.Height);
                }

                if (TwoLayer)
                {
                    float letterPt = Math.Max(7f, Math.Min(10.5f, sw * 0.55f));
                    using var trigBrush = new SolidBrush(visStruck ? (light ? Color.FromArgb(120, 130, 145) : Color.FromArgb(110, 122, 140)) : cellText);
                    string upperState = el.UpperTrigger == 1 ? "B" : "A";
                    string lowerState = el.LowerTrigger == 1 ? "B" : "A";
                    g.DrawString(upperState, Theme.Ui(letterPt, FontStyle.Bold), trigBrush,
                        new RectangleF(a.X, a.Y - 1, a.Width, a.Height), Center());
                    g.DrawString(lowerState, Theme.Ui(letterPt, FontStyle.Bold), trigBrush,
                        new RectangleF(b.X, b.Y - 1, b.Width, b.Height), Center());
                    using var upTag = new SolidBrush(visStruck ? wireCol : upperCol);
                    using var lowTag = new SolidBrush(visStruck ? wireCol : lowerCol);
                    float tagPt = Math.Max(6f, Math.Min(8f, sw * 0.32f));
                    g.DrawString("в", Theme.Ui(tagPt, FontStyle.Bold), upTag, a.X + 1, a.Y - 1);
                    g.DrawString("н", Theme.Ui(tagPt, FontStyle.Bold), lowTag, b.X + 1, b.Y - 1);
                    var bitRect = new RectangleF(mx + sw * 0.35f, my - sh * 1.45f, sw, sh);
                    using var bitBrush = new SolidBrush(visStruck ? (light ? Color.FromArgb(150, 150, 150) : Color.FromArgb(145, 150, 160)) : (light ? Color.FromArgb(210, 155, 0) : Color.FromArgb(255, 220, 50)));
                    g.DrawString(el.Bit ? "1" : "0", Theme.Ui(letterPt + 0.5f, FontStyle.Bold), bitBrush, bitRect, Center());
                    if (visStruck)
                    {
                        using var strike = new Pen(light ? Color.FromArgb(150, 120, 105, 90) : Color.FromArgb(200, 150, 160, 175), 1.6f);
                        g.DrawLine(strike, bitRect.Left, bitRect.Top, bitRect.Right, bitRect.Bottom);
                        g.DrawLine(strike, bitRect.Right, bitRect.Top, bitRect.Left, bitRect.Bottom);
                    }
                }
                else if (true)
                {
                    float letterPt = Math.Max(7f, Math.Min(10.5f, sw * 0.55f));
                    using var trigBrush = new SolidBrush(visStruck ? (light ? Color.FromArgb(120, 130, 145) : Color.FromArgb(110, 122, 140)) : cellText);
                    g.DrawString(el.Bit ? "1" : "0", Theme.Ui(letterPt, FontStyle.Bold), trigBrush,
                        new RectangleF(a.X, a.Y - 1, a.Width, a.Height), Center());
                    g.DrawString((pending ? el.PreviousTrigger : el.Trigger) == 1 ? "B" : "A", Theme.Ui(letterPt, FontStyle.Bold), trigBrush,
                        new RectangleF(b.X, b.Y - 1, b.Width, b.Height), Center());
                }

                if (visStruck && !TwoLayer)
                {
                    using var strike = new Pen(light ? Color.FromArgb(150, 120, 105, 90) : Color.FromArgb(200, 150, 160, 175), 1.8f);
                    g.DrawLine(strike, a.Left, a.Top, a.Right, a.Bottom);
                    g.DrawLine(strike, a.Right, a.Top, a.Left, a.Bottom);
                }
                if (el.JustStruck && !pending)
                    Theme.DrawRounded(g, new RectangleF(a.X - 3, a.Y - 3, b.Right - a.X + 6, b.Bottom - a.Y + 6),
                        3, Theme.Warn, 2f);
                if (current)
                    Theme.DrawRounded(g, new RectangleF(a.X - 3, a.Y - 3, b.Right - a.X + 6, b.Bottom - a.Y + 6),
                        3, activeCol, 2.4f);
                if (HighlightElement is { } he && he.Row == r && he.Col == c)
                    Theme.DrawRounded(g, new RectangleF(a.X - 5, a.Y - 5, b.Right - a.X + 10, b.Bottom - a.Y + 10),
                        4, activeCol, 2.2f);
            }
        }

        // ---- нижний ряд обрамления: дополнительные элементы столбцов
        for (int c = 0; c < env.Columns; c++)
        {
            float x = cx(c);
            var sq = new RectangleF(x - 10, L.Y0 + h + 30, 20, 20);
            bool closed = !env.ColumnMask[c] && !(pulsingNow && env.Elements[_pulseRow, c].JustStruck);
            if (closed)
            {
                g.FillRectangle(good, sq);
                using var wp = new Pen(Color.White, 2.2f);
                g.DrawRectangle(wp, sq.X, sq.Y, sq.Width, sq.Height);
                g.DrawLine(wp, sq.X, sq.Y, sq.Right, sq.Bottom);
                g.DrawLine(wp, sq.X, sq.Bottom, sq.Right, sq.Y);
            }
            else
            {
                using var p = new Pen(wireCol, 1.3f);
                g.FillRectangle(ghost, sq);
                g.DrawRectangle(p, sq.X, sq.Y, sq.Width, sq.Height);
                g.DrawLine(p, sq.X, sq.Y, sq.Right, sq.Bottom);
                g.DrawLine(p, sq.X, sq.Bottom, sq.Right, sq.Y);
            }
        }

        // ---- анимация такта (синхро → столбец → строка → триггеры → выход)
        if (DateTime.UtcNow < _pulseUntil && _pulseCol >= 0 && _pulseRow >= 0)
        {
            double total = Math.Max(1, (_pulseUntil - _pulseStart).TotalMilliseconds);
            float p = (float)Math.Clamp((DateTime.UtcNow - _pulseStart).TotalMilliseconds / total, 0, 1);
            float gx = cx(_pulseCol), gy = cy(_pulseRow);
            using var glow = new Pen(signalCol, signalW);
            if (p >= 0.05f) g.DrawLine(glow, gx, L.Y0 - 52, gx, L.Y0 - 52 + (L.Y0 + h + 22 - (L.Y0 - 52)) * Math.Clamp((p - 0.05f) / 0.25f, 0, 1));
            if (haloOn)
            {
                using var halo = new Pen(Color.FromArgb(70, signalCol), signalW + 6f);
                g.DrawLine(halo, gx, L.Y0 - 52, gx, L.Y0 + h + 22);
                g.DrawLine(halo, L.X0 - 56, gy, L.X0 + w + 34, gy);
            }
            if (p >= 0.30f)
            {
                using var rowPen = new Pen(signalCol, signalW);
                float rx0 = L.X0 - 56, rx1 = L.X0 + w + 34;
                g.DrawLine(rowPen, rx0, gy, rx0 + (rx1 - rx0) * Math.Clamp((p - 0.30f) / 0.70f, 0, 1), gy);
            }

            // голова сигнала с цифрой 1
            float sigX, sigY; bool hasHead = false;
            if (p >= 0.05f && p < 0.30f)
            {
                float uc = Math.Clamp((p - 0.05f) / 0.25f, 0, 1);
                sigX = gx; sigY = L.Y0 - 52 + (L.Y0 + h + 22 - (L.Y0 - 52)) * uc; hasHead = true;
            }
            else if (p >= 0.30f)
            {
                float rx0s = L.X0 - 56, rx1s = L.X0 + w + 34;
                float ur = Math.Clamp((p - 0.30f) / 0.70f, 0, 1);
                sigX = rx0s + (rx1s - rx0s) * ur; sigY = gy; hasHead = true;
            }
            else { sigX = 0; sigY = 0; }
            if (hasHead)
            {
                using var hf = new SolidBrush(signalCol);
                g.FillEllipse(hf, sigX - 7, sigY - 7, 14, 14);
            }

            if (showHead)
            {
                using var headFill = new SolidBrush(Color.White);
                using var headPen = new Pen(signalCol, 2.5f);
                float rx0h = L.X0 - 56, rx1h = L.X0 + w + 34;
                if (p >= 0.05f && p < 0.30f)
                {
                    float uc = Math.Clamp((p - 0.05f) / 0.25f, 0, 1);
                    float hy = L.Y0 - 52 + (L.Y0 + h + 22 - (L.Y0 - 52)) * uc;
                    g.FillEllipse(headFill, gx - 6, hy - 6, 12, 12);
                    g.DrawEllipse(headPen, gx - 6, hy - 6, 12, 12);
                }
                else if (p >= 0.30f)
                {
                    float ur = Math.Clamp((p - 0.30f) / 0.70f, 0, 1);
                    float hx = rx0h + (rx1h - rx0h) * ur;
                    g.FillEllipse(headFill, hx - 6, gy - 6, 12, 12);
                    g.DrawEllipse(headPen, hx - 6, gy - 6, 12, 12);
                }
            }

            var stp = env.Steps.Count > 0 ? env.Steps[^1] : null;
            int curCol = stp?.Column ?? Math.Max(0, env.SelectedColumn);
            int curRow = stp?.Row ?? Math.Max(0, env.SelectedRow);
            int nStrike = stp?.Struck ?? 0;
            int doneMicro = 0;
            if (stp != null)
            {
                float rx0d = L.X0 - 56, rx1d = L.X0 + w + 34;
                for (int cc = 0; cc < env.Columns; cc++)
                {
                    if (!env.Elements[stp.Row, cc].JustStruck) continue;
                    float th = 0.30f + 0.70f * ((cx(cc) - rx0d) / (rx1d - rx0d));
                    if (p >= th) doneMicro++;
                }
            }
            int tact = stp?.Index ?? 0;
            string phase = p < 0.30f ? $"Такт {tact}, фаза 1/3 — выбор столбца: набор {stp?.ColumnLabel} (C{curCol + 1}), единиц {stp?.ColumnOnes ?? 0}"
                 : p < 0.55f ? $"Такт {tact}, фаза 2/3 — выбор строки: T{curRow + 1} (R{curRow + 1}) покрывает {nStrike} ед."
                : $"Такт {tact}, фаза 3/3 — вычёркивание: T{curRow + 1}, единица {Math.Min(nStrike, doneMicro + 1)} из {nStrike}";
            if (phase != _lastPhase) { _lastPhase = phase; PhaseChanged?.Invoke(phase); }
        }
        else if (env.Steps.Count > 0)
        {
            var last = env.Steps[^1];
            using var lastPen = new Pen(Color.FromArgb(110, Theme.Accent), 1.4f);
            g.DrawLine(lastPen, cx(last.Column), L.Y0 - 52, cx(last.Column), L.Y0 + h + 22);
            g.DrawLine(lastPen, L.X0 - 56, cy(last.Row), L.X0 + w + 34, cy(last.Row));
        }
        DrawTip(g);
    }

    private static StringFormat Center() => new()
    {
        Alignment = StringAlignment.Center,
        LineAlignment = StringAlignment.Center
    };
}
