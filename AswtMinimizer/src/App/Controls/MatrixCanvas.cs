using System.Drawing.Drawing2D;
using Aswt.Core;

namespace Aswt.App.Controls;

/// <summary>
/// Визуализация импликантной матрицы: строки — простые импликанты,
/// столбцы — единичные наборы функции. Поддерживает подсветку решения,
/// текущего шага жадного алгоритма и плавную анимацию.
/// </summary>
public class MatrixCanvas : Control
{
    private CoverMatrix? _matrix;
    private readonly HashSet<int> _selectedRows = new();
    private readonly HashSet<int> _greedyRows = new();
    private readonly HashSet<int> _candidateRows = new();
    private int _activeStep = -1;
    private int _activeColumn = -1;
    private int _activeRow = -1;
    private float _pulse;
    private readonly System.Windows.Forms.Timer _timer;

    private const int HeaderHeight = 34;
    private const int RowHeight = 30;
    private const int LeftGutter = 150;

    public MatrixCanvas()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        Font = Theme.Ui(8.5f);
        _timer = new System.Windows.Forms.Timer { Interval = 40 };
        _timer.Tick += (_, _) =>
        {
            _pulse += 0.08f;
            if (_pulse > 1f) _pulse -= 1f;
            Invalidate();
        };
    }

    public CoverMatrix? Matrix => _matrix;
    public float MaxCell { get; set; } = 26f;
    public float RowHeightOverride { get; set; } = 30f;
    public bool ShowGreedy { get; set; }
    public bool Animate { get; set; }

    public void SetMatrix(CoverMatrix? matrix)
    {
        _matrix = matrix;
        _selectedRows.Clear();
        _greedyRows.Clear();
        _candidateRows.Clear();
        _activeStep = -1;
        _activeColumn = -1;
        _activeRow = -1;
        Invalidate();
    }

    public void SetSolution(IEnumerable<int> rows)
    {
        _selectedRows.Clear();
        foreach (int r in rows) _selectedRows.Add(r);
        Invalidate();
    }

    public void SetGreedySolution(IEnumerable<int> rows)
    {
        _greedyRows.Clear();
        foreach (int r in rows) _greedyRows.Add(r);
        Invalidate();
    }

    public void SetCandidates(IEnumerable<int> rows)
    {
        _candidateRows.Clear();
        foreach (int r in rows) _candidateRows.Add(r);
        Invalidate();
    }

    /// <summary>Подсветка активного столбца и строки точного поиска.</summary>
    public void SetActive(int column, int row)
    {
        _activeColumn = column;
        _activeRow = row;
        _timer.Enabled = row >= 0;
        Invalidate();
    }

    /// <summary>Подсветка шага жадного алгоритма; step = -1 отключает анимацию.</summary>
    public void SetActiveStep(GreedyResult? greedy, int step)
    {
        _activeStep = step;
        if (greedy != null && step >= 0 && step < greedy.Steps.Count)
        {
            var s = greedy.Steps[step];
            _activeColumn = s.Column;
            _activeRow = s.ChosenRow;
        }
        else
        {
            _activeColumn = -1;
            _activeRow = -1;
        }
        _timer.Enabled = _activeStep >= 0;
        Invalidate();
    }

    private float CellSize()
    {
        if (_matrix == null) return 24;
        float avail = Width - LeftGutter - 18f;
        float byWidth = avail / Math.Max(1, _matrix.ColumnCount);
        return Math.Clamp(byWidth, 7f, MaxCell);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        if (_matrix == null || _matrix.Rows.Count == 0)
        {
            Theme.DrawText(g, "Матрица не построена", Theme.Ui(10f), Theme.Dim,
                new PointF(20, Height / 2f - 10));
            return;
        }

        float cell = CellSize();
        float cellW = cell;
        float cellH = Math.Min(cell + 4, RowHeightOverride);
        float gridTop = HeaderHeight + 6;
        float gridLeft = LeftGutter;

        // заголовок столбцов: номера наборов
        var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var mutedBrush = new SolidBrush(Theme.Muted);
        using var dimBrush = new SolidBrush(Theme.Dim);
        using var accentBrush = new SolidBrush(Theme.Accent);
        using var goodBrush = new SolidBrush(Theme.Good);

        bool drawColumnLabels = cell >= 13;

        // фон активного столбца
        if (_activeColumn >= 0 && _activeColumn < _matrix.ColumnCount)
        {
            float x = gridLeft + _activeColumn * cellW;
            using var band = new SolidBrush(Color.FromArgb(46, Theme.Accent));
            g.FillRectangle(band, x - 1, gridTop - 4, cellW + 2, _matrix.Rows.Count * cellH + 8);
            using var pen = new Pen(Color.FromArgb(150, Theme.Accent), 1.4f);
            g.DrawLine(pen, x + cellW / 2, gridTop - 6, x + cellW / 2, gridTop + _matrix.Rows.Count * cellH + 4);
        }

        for (int j = 0; j < _matrix.ColumnCount; j++)
        {
            float x = gridLeft + j * cellW;
            bool covered = false;
            foreach (int r in _selectedRows)
                if (_matrix.RowMasks[r][j]) { covered = true; break; }

            if (drawColumnLabels)
            {
                var label = _matrix.Minterms[j].ToString();
                var brush = covered ? goodBrush : mutedBrush;
                if (j == _activeColumn) brush = accentBrush;
                g.DrawString(label, Theme.Mono(cell >= 18 ? 8f : 7f), brush,
                    new RectangleF(x, 4, cellW, HeaderHeight - 8), sfCenter);
            }
        }

        // строки
        for (int i = 0; i < _matrix.Rows.Count; i++)
        {
            float y = gridTop + i * cellH;
            bool selected = _selectedRows.Contains(i);
            bool greedyRow = ShowGreedy && _greedyRows.Contains(i);
            bool candidate = _candidateRows.Contains(i);
            bool active = i == _activeRow;

            var rowRect = new RectangleF(4, y - 1, Width - 10, cellH + 2);
            if (active)
            {
                float a = 0.35f + 0.25f * MathF.Sin(_pulse * MathF.PI * 2);
                using var b = new SolidBrush(Color.FromArgb((int)(70 * a) + 40, Theme.Accent));
                g.FillRectangle(b, rowRect);
            }
            else if (selected)
            {
                using var b = new SolidBrush(Color.FromArgb(34, Theme.Violet));
                g.FillRectangle(b, new RectangleF(4, y - 1, Width - 10, cellH + 2));
            }
            else if (greedyRow)
            {
                using var b = new SolidBrush(Color.FromArgb(22, Theme.Warn));
                g.FillRectangle(b, new RectangleF(4, y - 1, Width - 10, cellH + 2));
            }
            else if (candidate)
            {
                using var b = new SolidBrush(Color.FromArgb(28, Theme.Warn));
                g.FillRectangle(b, new RectangleF(4, y - 1, Width - 10, cellH + 2));
            }

            // подпись строки: R_i и конъюнкция
            var rowLabel = $"T{i + 1}";
            var conj = _matrix.Rows[i].ToConjunction(_matrix.NVars);
            var labelColor = selected ? Theme.Violet : (active ? Theme.Accent : (candidate ? Theme.Warn : Theme.Muted));
            g.DrawString(rowLabel, Theme.Mono(8f), new SolidBrush(labelColor), new PointF(8, y + 6));
            g.DrawString(conj, Theme.Ui(9f), new SolidBrush(selected ? Theme.Text : Theme.Dim),
                new PointF(40, y + 5));

            if (selected)
            {
                using var bar = new SolidBrush(Theme.Violet);
                g.FillRectangle(bar, 2, y + 2, 3, cellH - 4);
            }

            // ячейки
            for (int j = 0; j < _matrix.ColumnCount; j++)
            {
                float x = gridLeft + j * cellW;
                bool one = _matrix.RowMasks[i][j];
                var center = new PointF(x + cellW / 2, y + cellH / 2);
                if (one)
                {
                    float s = Math.Min(cellW - 4, cellH - 10);
                    s = Math.Max(s, 3f);
                    var rect = new RectangleF(center.X - s / 2, center.Y - s / 2, s, s);
                    Color c;
                    if (active) c = Theme.Accent;
                    else if (selected) c = Theme.Violet;
                    else if (greedyRow) c = Color.FromArgb(190, Theme.Warn);
                    else if (candidate) c = Theme.Warn;
                    else c = Theme.CellOn;
                    using var brush = new SolidBrush(c);
                    if (s >= 8) g.FillPath(brush, Theme.RoundedRect(rect, 2.2f));
                    else g.FillRectangle(brush, rect);
                }
                else if (cellW >= 12)
                {
                    using var dot = new SolidBrush(Color.FromArgb(55, Theme.Muted));
                    g.FillEllipse(dot, center.X - 1.2f, center.Y - 1.2f, 2.4f, 2.4f);
                }
            }
        }

        // рамка вокруг матрицы
        using var border = new Pen(Theme.BorderSoft, 1f);
        g.DrawRectangle(border, gridLeft - 2, gridTop - 2,
            _matrix.ColumnCount * cellW + 4, _matrix.Rows.Count * cellH + 4);
    }
}
