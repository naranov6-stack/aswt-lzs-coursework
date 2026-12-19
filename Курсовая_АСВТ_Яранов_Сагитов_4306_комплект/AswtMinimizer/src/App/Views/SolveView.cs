using System.Drawing.Drawing2D;
using Aswt.App.Controls;
using Aswt.Core;

namespace Aswt.App.Views;

/// <summary>Список шагов жадного алгоритма с подсветкой текущего.</summary>
public class StepList : Control
{
    private GreedyResult? _greedy;
    private CoverMatrix? _matrix;
    private int _current = -1;

    public StepList()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        Font = Theme.Ui(8.5f);
    }

    public void SetData(GreedyResult? greedy, CoverMatrix? matrix)
    {
        _greedy = greedy;
        _matrix = matrix;
        _current = -1;
        Invalidate();
    }

    public void SetCurrent(int index)
    {
        _current = index;
        Invalidate();
    }

    private static bool _loggedSteps;

    protected override void OnPaint(PaintEventArgs e)
    {
        if (!_loggedSteps)
        {
            _loggedSteps = true;
            UiLog.Write($"StepList: size={Width}x{Height} steps={_greedy?.Steps.Count} rows={_matrix?.Rows.Count}");
        }
        try
        {
            PaintCore(e);
        }
        catch (Exception ex)
        {
            UiLog.Write("StepList paint error: " + ex);
        }
    }

    private void PaintCore(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        g.Clear(BackColor);

        if (_greedy == null || _matrix == null || _greedy.Steps.Count == 0)
        {
            Theme.DrawText(g, "Нет данных", Theme.Ui(9f), Theme.Dim, new PointF(6, 8));
            return;
        }

        int rowH = 40;
        for (int i = 0; i < _greedy.Steps.Count; i++)
        {
            var s = _greedy.Steps[i];
            float y = i * rowH;
            if (y + rowH > Height) break;

            bool active = i == _current;
            var r = new RectangleF(0, y + 2, Width - 4, rowH - 6);
            if (active)
            {
                Theme.FillRounded(g, r, 8, Color.FromArgb(36, Theme.Accent));
                Theme.DrawRounded(g, r, 8, Color.FromArgb(120, Theme.Accent));
            }

            var numFont = Theme.Mono(8f);
            using var numBrush = new SolidBrush(active ? Theme.Accent : Theme.Dim);
            g.DrawString($"{i + 1}", numFont, numBrush, 8, y + 11);

            var text = $"набор {_matrix.Minterms[s.Column]} · строк {s.Candidates.Count} → R{s.ChosenRow} " +
                       $"(−{s.CoveredNow}, осталось {s.Remaining})";
            using var brush = new SolidBrush(active ? Theme.Text : Theme.Muted);
            g.DrawString(text, Font, brush, 26, y + 5);

            var conj = _matrix.Rows[s.ChosenRow].ToConjunction(_matrix.NVars);
            var mono = Theme.Mono(8f);
            using var conjBrush = new SolidBrush(active ? Theme.Violet : Theme.Dim);
            g.DrawString(conj, mono, conjBrush, 26, y + 21);
        }
    }
}

public class SolveView : UserControl
{
    private readonly IAppHost _host;
    private readonly CardPanel _cardSummary = new();
    private readonly CardPanel _cardGreedy = new();
    private readonly CardPanel _cardExact = new();
    private readonly CardPanel _cardMatrix = new();
    private readonly CardPanel _cardSteps = new();
    private readonly CardPanel _cardFormula = new();

    private readonly Label _summaryTitle = new();
    private readonly Label _summaryValue = new();
    private readonly Label _summarySub = new();

    private readonly Label _greedyTitle = new();
    private readonly Label _greedyValue = new();
    private readonly Label _greedySub = new();
    private readonly PillLabel _greedyPill = new();

    private readonly Label _exactTitle = new();
    private readonly Label _exactValue = new();
    private readonly Label _exactSub = new();
    private readonly PillLabel _exactPill = new();

    private readonly Label _matrixTitle = new();
    private readonly Label _matrixSub = new();
    private readonly MatrixCanvas _matrixCanvas = new();
    private readonly Label _legend = new();

    private readonly Label _stepsTitle = new();
    private readonly StepList _stepList = new();
    private readonly Label _stepInfo = new();
    private readonly FlatButton _play = new();
    private readonly FlatButton _next = new();
    private readonly FlatButton _reset = new();

    private readonly Label _formulaTitle = new();
    private readonly Label _formula = new();
    private readonly FlatButton _copy = new();

    private readonly System.Windows.Forms.Timer _timer;
    private MinimizationResult? _result;
    private int _step = -1;

    public SolveView(IAppHost host)
    {
        _host = host;
        BackColor = Theme.Bg;
        DoubleBuffered = true;

        foreach (var c in new[] { _cardSummary, _cardGreedy, _cardExact, _cardMatrix, _cardSteps, _cardFormula })
        {
            c.Padding = new Padding(18, 14, 18, 14);
            Controls.Add(c);
        }

        SetupStat(_cardSummary, _summaryTitle, "Импликантная матрица", _summaryValue, _summarySub);
        SetupStat(_cardGreedy, _greedyTitle, "Алгоритм ЛЗС", _greedyValue, _greedySub);
        SetupStat(_cardExact, _exactTitle, "Минимальное покрытие", _exactValue, _exactSub);

        _greedyPill.Text = "эвристика";
        _greedyPill.PillColor = Theme.Warn;
        _cardGreedy.Controls.Add(_greedyPill);

        _exactPill.Text = "оптимум";
        _exactPill.PillColor = Theme.Good;
        _cardExact.Controls.Add(_exactPill);

        _matrixTitle.Text = "Импликантная матрица";
        _matrixTitle.Font = Theme.Display(11.5f);
        _matrixTitle.ForeColor = Theme.Text;
        _matrixTitle.AutoSize = true;
        _cardMatrix.Controls.Add(_matrixTitle);

        _matrixSub.Text = "строки — простые импликанты, столбцы — единичные наборы";
        _matrixSub.Font = Theme.Ui(8.5f);
        _matrixSub.ForeColor = Theme.Dim;
        _matrixSub.AutoSize = true;
        _cardMatrix.Controls.Add(_matrixSub);

        _matrixCanvas.BackColor = Theme.Card;
        _cardMatrix.Controls.Add(_matrixCanvas);

        _legend.Text = "● импликанта покрывает набор     ● выбранные строки покрытия     ○ нулевая клетка";
        _legend.Font = Theme.Ui(8f);
        _legend.ForeColor = Theme.Dim;
        _legend.AutoSize = true;
        _cardMatrix.Controls.Add(_legend);

        _stepsTitle.Text = "Трассировка";
        _stepsTitle.Font = Theme.Display(11.5f);
        _stepsTitle.ForeColor = Theme.Text;
        _stepsTitle.AutoSize = true;
        _cardSteps.Controls.Add(_stepsTitle);

        _stepList.BackColor = Theme.Card;
        _cardSteps.Controls.Add(_stepList);

        _stepInfo.Font = Theme.Ui(8.5f);
        _stepInfo.ForeColor = Theme.Muted;
        _stepInfo.AutoSize = false;
        _cardSteps.Controls.Add(_stepInfo);

        _play.Text = "▶";
        _play.Outline = false;
        _play.Click += (_, _) => TogglePlay();
        _next.Text = "Шаг";
        _next.Outline = true;
        _next.Click += (_, _) => NextStep();
        _reset.Text = "Сброс";
        _reset.Outline = true;
        _reset.Click += (_, _) => ResetAnimation();
        _cardSteps.Controls.Add(_play);
        _cardSteps.Controls.Add(_next);
        _cardSteps.Controls.Add(_reset);

        _formulaTitle.Text = "Минимальная ДНФ";
        _formulaTitle.Font = Theme.Display(11.5f);
        _formulaTitle.ForeColor = Theme.Text;
        _formulaTitle.AutoSize = true;
        _cardFormula.Controls.Add(_formulaTitle);

        _formula.Font = Theme.Ui(13f);
        _formula.ForeColor = Theme.Good;
        _formula.AutoSize = true;
        _cardFormula.Controls.Add(_formula);

        _copy.Text = "Копировать";
        _copy.Outline = true;
        _copy.Click += (_, _) =>
        {
            if (_result == null) return;
            try { Clipboard.SetText(_result.MinimalFormula); _host.SetStatus("Формула скопирована в буфер обмена"); }
            catch { _host.SetStatus("Не удалось скопировать"); }
        };
        _cardFormula.Controls.Add(_copy);

        _timer = new System.Windows.Forms.Timer { Interval = 850 };
        _timer.Tick += (_, _) => NextStep();

        Resize += (_, _) => LayoutAll();
    }

    private void SetupStat(CardPanel card, Label title, string titleText, Label value, Label sub)
    {
        title.Text = titleText;
        title.Font = Theme.Ui(8.5f, FontStyle.Bold);
        title.ForeColor = Theme.Dim;
        title.AutoSize = true;
        card.Controls.Add(title);

        value.Text = "—";
        value.Font = Theme.Display(20f);
        value.ForeColor = Theme.Text;
        value.AutoSize = true;
        card.Controls.Add(value);

        sub.Text = "";
        sub.Font = Theme.Ui(8.5f);
        sub.ForeColor = Theme.Muted;
        sub.AutoSize = true;
        card.Controls.Add(sub);
    }

    public void Bind(MinimizationResult result)
    {
        _result = result;
        var matrix = result.Matrix!;
        var exact = result.Exact;
        var greedy = result.Greedy!;

        _summaryValue.Text = $"{result.Primes.Count} / {result.Minterms.Count}";
        _summarySub.Text = "простых импликант / единичных наборов";

        _greedyValue.Text = $"{greedy.Terms} / {greedy.Literals}";
        _greedySub.Text = exact == null
            ? $"термов / букв · {result.GreedyMs * 1000:F0} мкс · быстрый режим"
            : "термов / букв";

        if (exact == null)
        {
            _greedyPill.Text = "быстрый режим";
            _greedyPill.PillColor = Theme.Accent;
            _exactValue.Text = "—";
            _exactSub.Text = "поиск минимума отключён";
            _exactPill.Text = "выключен";
            _exactPill.PillColor = Theme.Muted;
        }
        else
        {
            bool greedyOptimal = greedy.Terms == exact.Terms && greedy.Literals == exact.Literals;
            _greedyPill.Text = greedyOptimal ? "совпало с оптимумом" : "не минимум";
            _greedyPill.PillColor = greedyOptimal ? Theme.Good : Theme.Warn;

            _exactValue.Text = $"{exact.Terms} / {exact.Literals}";
            _exactSub.Text = $"термов / букв · {exact.Milliseconds:F1} мс";
            int gainTerms = greedy.Terms - exact.Terms;
            int gainLits = greedy.Literals - exact.Literals;
            _exactPill.Text = gainLits > 0 || gainTerms > 0
                ? $"−{gainTerms} терм., −{gainLits} букв."
                : "среда не ошиблась";
            _exactPill.PillColor = gainLits > 0 || gainTerms > 0 ? Theme.Good : Theme.Muted;
        }

        _matrixCanvas.SetMatrix(matrix);
        _matrixCanvas.SetSolution(exact?.Rows ?? greedy.Rows);
        _matrixCanvas.SetGreedySolution(greedy.Rows);
        _matrixCanvas.ShowGreedy = true;
        _matrixSub.Text = $"n = {result.NVars}, строк {matrix.Rows.Count}, столбцов {matrix.ColumnCount}";
        _stepList.SetData(greedy, matrix);
        ResetAnimation();

        _formula.Text = exact != null ? result.MinimalFormula : result.GreedyFormula;
        _formulaTitle.Text = exact != null
            ? $"Минимальная ДНФ ({exact.Literals} букв, {exact.Terms} термов)"
            : $"Режим ЛЗС: ДНФ по алгоритму среды ({greedy.Literals} букв, {greedy.Terms} термов)";
        if (exact != null && !exact.Proven)
            _formulaTitle.Text += "  ·  достигнут лимит времени";

        LayoutAll();
        Invalidate(true);
    }

    private void ResetAnimation()
    {
        _timer.Stop();
        _step = -1;
        _matrixCanvas.SetActiveStep(_result?.Greedy, -1);
        _stepList.SetCurrent(-1);
        _play.Text = "▶";
        _stepInfo.Text = "Нажмите «▶», чтобы посмотреть, как работает среда ЛЗС.";
    }

    private void TogglePlay()
    {
        if (_result == null) return;
        if (_timer.Enabled) { _timer.Stop(); _play.Text = "▶"; return; }
        if (_step >= _result.Greedy!.Steps.Count - 1) ResetAnimation();
        _timer.Start();
        _play.Text = "❚❚";
    }

    private void NextStep()
    {
        if (_result == null) return;
        var steps = _result.Greedy!.Steps;
        if (_step >= steps.Count - 1)
        {
            _timer.Stop();
            _play.Text = "▶";
            return;
        }
        _step++;
        _matrixCanvas.SetActiveStep(_result.Greedy, _step);
        _stepList.SetCurrent(_step);
        var s = steps[_step];
        _stepInfo.Text = $"Такт {s.Index} из {steps.Count}: набор {_result.Matrix!.Minterms[s.Column]} " +
                         $"(единиц {s.ColumnOnes}) → строка R{s.ChosenRow}, " +
                         $"вычеркнуто {s.CoveredNow}, осталось {s.Remaining}";
    }

    /// <summary>Программный переход к заданному шагу (для демонстрации и снимков экрана).</summary>
    public void StepDemo(int target)
    {
        ResetAnimation();
        for (int i = 0; i <= target; i++) NextStep();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutAll();
    }

    private void LayoutAll()
    {
        if (Width < 100 || Height < 100) return;
        int pad = 18;
        int gap = 14;
        int rightW = Math.Min(360, Math.Max(320, Width / 4));
        int statH = 92;
        int formulaH = 92;

        int contentW = Width - pad * 2;
        int statW = (contentW - gap * 2) / 3;

        _cardSummary.SetBounds(pad, pad, statW, statH);
        _cardGreedy.SetBounds(pad + statW + gap, pad, statW, statH);
        _cardExact.SetBounds(pad + (statW + gap) * 2, pad, statW, statH);

        int middleTop = pad + statH + gap;
        int middleH = Height - middleTop - formulaH - gap - pad;
        int matrixW = contentW - rightW - gap;

        _cardMatrix.SetBounds(pad, middleTop, matrixW, middleH);
        _cardSteps.SetBounds(pad + matrixW + gap, middleTop, rightW, middleH);
        _cardFormula.SetBounds(pad, middleTop + middleH + gap, contentW, formulaH);

        // статистика
        foreach (var (card, title, value, sub, pill) in new[]
        {
            (_cardSummary, _summaryTitle, _summaryValue, _summarySub, (PillLabel?)null),
            (_cardGreedy, _greedyTitle, _greedyValue, _greedySub, _greedyPill),
            (_cardExact, _exactTitle, _exactValue, _exactSub, _exactPill)
        })
        {
            int x = card.Padding.Left;
            title.Location = new Point(x, card.Padding.Top);
            value.Location = new Point(x - 2, card.Padding.Top + 18);
            sub.Location = new Point(x, card.Height - card.Padding.Bottom - 14);
            pill?.SetBounds(card.Width - card.Padding.Right - 118, card.Padding.Top + 2, 118, 22);
        }

        // матрица
        int mx = _cardMatrix.Padding.Left;
        int my = _cardMatrix.Padding.Top;
        _matrixTitle.Location = new Point(mx, my);
        _matrixSub.Location = new Point(mx, my + 22);
        _legend.Location = new Point(mx, _cardMatrix.Height - _cardMatrix.Padding.Bottom - 14);
        int canvasTop = my + 48;
        int canvasH = _cardMatrix.Height - canvasTop - _cardMatrix.Padding.Bottom - 22;
        _matrixCanvas.SetBounds(mx - 6, canvasTop, _cardMatrix.Width - _cardMatrix.Padding.Horizontal + 12, Math.Max(100, canvasH));

        // шаги
        int sx = _cardSteps.Padding.Left;
        int sy = _cardSteps.Padding.Top;
        int sw = _cardSteps.Width - _cardSteps.Padding.Horizontal;
        _stepsTitle.Location = new Point(sx, sy);
        int controlsH = 36;
        int infoH = 34;
        int listTop = sy + 28;
        int listH = _cardSteps.Height - listTop - _cardSteps.Padding.Bottom - controlsH - infoH - 12;
        _stepList.SetBounds(sx, listTop, sw, Math.Max(60, listH));
        _stepInfo.SetBounds(sx, listTop + Math.Max(60, listH) + 4, sw, infoH);
        int by = _cardSteps.Height - _cardSteps.Padding.Bottom - controlsH;
        _play.SetBounds(sx, by, 56, controlsH);
        _next.SetBounds(sx + 62, by, 78, controlsH);
        _reset.SetBounds(sx + 146, by, 78, controlsH);

        // формула
        int fx = _cardFormula.Padding.Left;
        int fy = _cardFormula.Padding.Top;
        _formulaTitle.Location = new Point(fx, fy);
        _formula.Location = new Point(fx, fy + 26);
        _copy.SetBounds(_cardFormula.Width - _cardFormula.Padding.Right - 118,
            _cardFormula.Height - _cardFormula.Padding.Bottom - 30, 118, 30);
    }
}
