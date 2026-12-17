using System.Drawing.Drawing2D;
using Aswt.Core;

namespace Aswt.App.Controls;

/// <summary>Карта Карно для функции от 2–4 переменных с подсветкой выбранных импликант.</summary>
public class KarnaughCanvas : Control
{
    private int _n = 4;
    private readonly HashSet<int> _on = new();
    private List<Implicant> _terms = new();

    public KarnaughCanvas()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        Font = Theme.Ui(9f);
    }

    public void SetFunction(int n, IEnumerable<int> minterms)
    {
        _unsupported = n > 4;
        _n = Math.Clamp(n, 2, 4);
        _on.Clear();
        foreach (int m in minterms) _on.Add(m);
        Invalidate();
    }

    private bool _unsupported;

    public void SetSolution(IEnumerable<Implicant> terms)
    {
        _terms = terms.ToList();
        Invalidate();
    }

    private static readonly string[,] Gray2 = { { "0", "0" }, { "0", "1" }, { "1", "1" }, { "1", "0" } };
    private static readonly string[] Gray1 = { "0", "1" };

    private static int GrayValue(int index, int bits)
    {
        int g = index ^ (index >> 1);
        return bits >= 2 ? g : g & 1;
    }

    private int ColBits => _n <= 2 ? 1 : 2;
    private int RowBits => _n - ColBits;

    private int Rows => 1 << RowBits;
    private int Cols => 1 << ColBits;

    private int Minterm(int r, int c)
    {
        // младшие переменные — столбцы, старшие — строки
        int low = GrayValue(c, ColBits);
        int high = GrayValue(r, RowBits);
        return (high << ColBits) | low;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        try
        {
            PaintCore(e);
        }
        catch (Exception ex)
        {
            UiLog.Write("Karnaugh paint error: " + ex);
        }
    }

    private void PaintCore(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        if (_unsupported)
        {
            var hintFormat = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using var hintBrush = new SolidBrush(Theme.Dim);
            g.DrawString("Карта Карно строится для 2–4 переменных;\nдля n > 4 используйте таблицу истинности",
                Theme.Ui(9f), hintBrush, new RectangleF(10, 10, Width - 20, Height - 20), hintFormat);
            return;
        }

        const int gutter = 44;
        const int header = 26;
        if (Width < 200 || Height < 120) return;

        float cwCap = Cols <= 2 ? 230f : (Cols <= 4 ? 160f : 120f);
        float chCap = Rows <= 2 ? 220f : 140f;
        float cw = Math.Min(cwCap, (Width - gutter - 16f) / Cols);
        float ch = Math.Min(chCap, (Height - header - 16f) / Rows);
        float x0 = gutter + (Width - gutter - 16 - cw * Cols) / 2f;
        float y0 = header + (Height - header - 16 - ch * Rows) / 2f;

        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        // подписи осей
        using var axisBrush = new SolidBrush(Theme.Dim);
        string rowVars = _n >= 4 ? "x₃x₄" : (_n == 3 ? "x₃" : "x₂");
        string colVars = _n >= 3 ? "x₁x₂" : "x₁";
        var st = g.Save();
        g.TranslateTransform(x0 - 30, y0 + (ch * Rows) / 2f + rowVars.Length * 4);
        g.RotateTransform(-90);
        g.DrawString(rowVars, Theme.Ui(8.5f, FontStyle.Bold), axisBrush, 0, 0);
        g.Restore(st);
        g.DrawString(colVars, Theme.Ui(8.5f, FontStyle.Bold), axisBrush,
            new RectangleF(x0 - 40, y0 - 24, 60, 18), new StringFormat());

        for (int r = 0; r < Rows; r++)
        {
            int code = r ^ (r >> 1);
            // младший бит кода — младшая переменная, поэтому в подписи порядок x3x4 (слева старшая)
            string label = RowBits == 2
                ? (code & 1).ToString() + ((code >> 1) & 1).ToString()
                : (code & 1).ToString();
            g.DrawString(label, Theme.Mono(8.5f), axisBrush,
                new RectangleF(4, y0 + r * ch, gutter - 10, ch), sf);
        }
        for (int c = 0; c < Cols; c++)
        {
            int code = c ^ (c >> 1);
            string label = ColBits == 2
                ? (code & 1).ToString() + ((code >> 1) & 1).ToString()
                : (code & 1).ToString();
            g.DrawString(label, Theme.Mono(8.5f), axisBrush,
                new RectangleF(x0 + c * cw, y0 - 20, cw, 18), sf);
        }

        for (int r = 0; r < Rows; r++)
        {
            for (int c = 0; c < Cols; c++)
            {
                int m = Minterm(r, c);
                bool on = _on.Contains(m);
                var rect = new RectangleF(x0 + c * cw + 2, y0 + r * ch + 2, cw - 4, ch - 4);

                Theme.FillRounded(g, rect, 8, on ? Color.FromArgb(30, Theme.Accent) : Theme.BgSoft);
                Theme.DrawRounded(g, rect, 8, on ? Color.FromArgb(120, Theme.Accent) : Theme.BorderSoft, 1f);

                // подсветка импликанты
                int termIndex = -1;
                for (int t = 0; t < _terms.Count; t++)
                {
                    if (_terms[t].Covers[m]) { termIndex = t; break; }
                }
                if (termIndex >= 0)
                {
                    using var pen = new Pen(Theme.Violet, 2.2f);
                    using var path = Theme.RoundedRect(rect, 8);
                    g.DrawPath(pen, path);
                    using var badge = new SolidBrush(Theme.Violet);
                    g.FillEllipse(badge, rect.Right - 18, rect.Top + 5, 13, 13);
                    using var num = new SolidBrush(Theme.Bg);
                    g.DrawString((termIndex + 1).ToString(), Theme.Ui(7f, FontStyle.Bold), num,
                        new RectangleF(rect.Right - 18, rect.Top + 5, 13, 13), sf);
                }

                using var valBrush = new SolidBrush(on ? Theme.Text : Color.FromArgb(70, Theme.Muted));
                g.DrawString(on ? "1" : "0", Theme.Display(15f), valBrush, rect, sf);

                using var idxBrush = new SolidBrush(Color.FromArgb(70, Theme.Muted));
                g.DrawString(m.ToString(), Theme.Mono(7f), idxBrush,
                    new RectangleF(rect.X + 4, rect.Y + 2, 30, 12), new StringFormat());
            }
        }
    }
}
