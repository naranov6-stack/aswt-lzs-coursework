using System.Drawing.Drawing2D;

namespace Aswt.App.Controls;

public sealed class ChartSeries
{
    public string Name { get; init; } = "";
    public Color Color { get; init; } = Theme.Accent;
    public double[] Values { get; init; } = Array.Empty<double>();
    public bool Dashed { get; init; }
}

/// <summary>Простой график (линейный или логарифмический) для результатов эксперимента.</summary>
public class ChartCanvas : Control
{
    private readonly List<ChartSeries> _series = new();

    public ChartCanvas()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        Font = Theme.Ui(8.5f);
    }

    public string[] Labels { get; set; } = Array.Empty<string>();
    public bool LogScale { get; set; } = true;
    public string YUnit { get; set; } = "мкс";
    public string EmptyText { get; set; } = "Нет данных — запустите эксперимент";

    public void SetData(IEnumerable<ChartSeries> series)
    {
        _series.Clear();
        _series.AddRange(series);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        if (_series.Count == 0 || Labels.Length == 0)
        {
            Theme.DrawText(g, EmptyText, Theme.Ui(10f), Theme.Dim, new PointF(20, Height / 2f - 10));
            return;
        }

        const int padLeft = 62, padRight = 18, padTop = 30, padBottom = 40;
        var plot = new RectangleF(padLeft, padTop, Width - padLeft - padRight, Height - padTop - padBottom);
        if (plot.Width < 50 || plot.Height < 40) return;

        double min = double.MaxValue, max = double.MinValue;
        foreach (var s in _series)
            foreach (double v in s.Values)
            {
                double t = Transform(v);
                min = Math.Min(min, t);
                max = Math.Max(max, t);
            }
        if (min == double.MaxValue) return;
        if (max - min < 1e-9) { max += 1; min -= 1; }
        double range = max - min;
        min -= range * 0.1;
        max += range * 0.12;

        // сетка и подписи оси Y
        using var gridPen = new Pen(Color.FromArgb(45, Theme.Muted), 1f);
        using var axisPen = new Pen(Theme.Border, 1.2f);
        using var muted = new SolidBrush(Theme.Dim);

        float YFor(double transformed) => plot.Bottom - (float)((transformed - min) / (max - min) * plot.Height);
        string Label(double value)
        {
            if (value >= 1e6) return (value / 1e6).ToString("0.#").Replace('.', ',') + " млн";
            if (value >= 1000) return (value / 1000).ToString("0.#").Replace('.', ',') + " тыс";
            return value.ToString("0.#").Replace('.', ',');
        }

        if (LogScale)
        {
            // деления строго на степенях десятки: 1, 10, 100, 1 тыс, 10 тыс…
            int first = (int)Math.Ceiling(min);
            int last = (int)Math.Floor(max);
            for (int exp = first; exp <= last; exp++)
            {
                double value = Math.Pow(10, exp);
                float y = YFor(Math.Log10(value));
                if (y < plot.Top - 1 || y > plot.Bottom + 1) continue;
                g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
                g.DrawString(Label(value), Theme.Ui(8f), muted, new PointF(6, y - 7));
            }
        }
        else
        {
            int ticks = 5;
            for (int i = 0; i <= ticks; i++)
            {
                float y = plot.Bottom - plot.Height * i / ticks;
                g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
                double value = Inverse(min + (max - min) * i / ticks);
                g.DrawString(Label(value), Theme.Ui(8f), muted, new PointF(6, y - 7));
            }
        }

        // ось X
        g.DrawLine(axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
        g.DrawLine(axisPen, plot.Left, plot.Top, plot.Left, plot.Bottom);

        float stepX = Labels.Length > 1 ? plot.Width / (Labels.Length - 1) : 0;
        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near };
        for (int i = 0; i < Labels.Length; i++)
        {
            float x = plot.Left + i * stepX;
            g.DrawString(Labels[i], Theme.Ui(8.5f), muted,
                new RectangleF(x - 30, plot.Bottom + 8, 60, 18), sf);
        }

        // подпись единицы измерения
        var f = Theme.Ui(8f);
        using (var brush = new SolidBrush(Theme.Dim))
        {
            var sfUnit = new StringFormat { Alignment = StringAlignment.Far };
            g.DrawString(YUnit, f, brush, new RectangleF(plot.Right - 120, plot.Bottom + 24, 120, 16), sfUnit);
        }

        // линии
        foreach (var s in _series)
        {
            var pts = new List<PointF>();
            for (int i = 0; i < s.Values.Length && i < Labels.Length; i++)
            {
                float x = plot.Left + i * stepX;
                float y = plot.Bottom - (float)((Transform(s.Values[i]) - min) / (max - min) * plot.Height);
                pts.Add(new PointF(x, y));
            }
            if (pts.Count == 0) continue;

            using var pen = new Pen(s.Color, 2.4f) { LineJoin = LineJoin.Round };
            if (s.Dashed) pen.DashStyle = DashStyle.Dash;
            if (pts.Count > 1) g.DrawLines(pen, pts.ToArray());

            foreach (var p in pts)
            {
                using var glow = new SolidBrush(Color.FromArgb(45, s.Color));
                g.FillEllipse(glow, p.X - 7, p.Y - 7, 14, 14);
                using var dot = new SolidBrush(s.Color);
                g.FillEllipse(dot, p.X - 3.5f, p.Y - 3.5f, 7, 7);
                using var white = new SolidBrush(Theme.Bg);
                g.FillEllipse(white, p.X - 1.6f, p.Y - 1.6f, 3.2f, 3.2f);
            }
        }

        // легенда
        float lx = plot.Left + 6;
        foreach (var s in _series)
        {
            using var pen = new Pen(s.Color, 3f);
            g.DrawLine(pen, lx, plot.Top - 14, lx + 18, plot.Top - 14);
            g.DrawString(s.Name, Theme.Ui(8.5f), new SolidBrush(Theme.Muted), lx + 24, plot.Top - 23);
            lx += 24 + s.Name.Length * 6.2f + 18;
        }
    }

    private double Transform(double v) => LogScale ? Math.Log10(Math.Max(v, 0.001)) : v;
    private double Inverse(double t) => LogScale ? Math.Pow(10, t) : t;
}
