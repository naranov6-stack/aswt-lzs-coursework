using System.Text;
using Aswt.App.Controls;
using Aswt.Core;

namespace Aswt.App.Views;

/// <summary>Экран точного поиска минимального покрытия с пошаговой трассировкой.</summary>
public class ExactView : UserControl
{
    private readonly IAppHost _host;
    private readonly MatrixCanvas _matrix = new();
    private readonly Label _title = new();
    private readonly Label _state = new();
    private readonly Label _result = new();
    private readonly Label _info = new();
    private readonly Label _traceTitle = new();
    private readonly TextBox _trace = new();
    private readonly FlatButton _step = new();
    private readonly FlatButton _auto = new();
    private readonly FlatButton _reset = new();
    private readonly System.Windows.Forms.Timer _timer;
    private List<ExactEvent> _events = new();
    private int _index = -1;
    private bool _autoRun;

    public ExactView(IAppHost host)
    {
        _host = host;
        BackColor = Theme.Bg;
        DoubleBuffered = true;

        _title.Text = "Точный поиск минимального покрытия";
        _title.Font = Theme.Display(18f);
        _title.ForeColor = Theme.Text;
        _title.AutoSize = true;
        Controls.Add(_title);

        _state.Font = Theme.Ui(9.5f, FontStyle.Bold);
        _state.ForeColor = Theme.Muted;
        _state.AutoSize = false;
        Controls.Add(_state);

        _matrix.BackColor = Theme.Card;
        _matrix.Animate = false;
        Controls.Add(_matrix);

        _result.Font = Theme.Ui(11.5f);
        _result.ForeColor = Theme.Text;
        _result.AutoSize = false;
        Controls.Add(_result);

        _info.Font = Theme.Ui(9.5f);
        _info.ForeColor = Theme.Muted;
        _info.AutoSize = false;
        Controls.Add(_info);

        _traceTitle.Text = "Трассировка поиска";
        _traceTitle.Font = Theme.Display(11.5f);
        _traceTitle.ForeColor = Theme.Text;
        _traceTitle.AutoSize = true;
        Controls.Add(_traceTitle);

        _trace.BackColor = Theme.Card;
        _trace.ForeColor = Theme.Text;
        _trace.Font = Theme.Mono(9.5f);
        _trace.Multiline = true;
        _trace.ReadOnly = true;
        _trace.ScrollBars = ScrollBars.Vertical;
        _trace.BorderStyle = BorderStyle.FixedSingle;
        Controls.Add(_trace);

        _step.Text = "Шаг";
        _step.Outline = true;
        _step.Click += (_, _) => NextStep();
        Controls.Add(_step);

        _auto.Text = "Авто";
        _auto.Outline = true;
        _auto.Click += (_, _) => ToggleAuto();
        Controls.Add(_auto);

        _reset.Text = "Сброс";
        _reset.Outline = true;
        _reset.Click += (_, _) => ResetAnimation();
        Controls.Add(_reset);

        _timer = new System.Windows.Forms.Timer { Interval = 700 };
        _timer.Tick += (_, _) => NextStep();

        ResetAnimation();
    }

    public void RefreshTheme()
    {
        BackColor = Theme.Bg;
        _matrix.BackColor = Theme.Card;
        _trace.BackColor = Theme.Card;
        _trace.ForeColor = Theme.Text;
        _title.ForeColor = Theme.Text;
        _result.ForeColor = Theme.Text;
        Invalidate(true);
    }

    private static string Imp(int n) => n % 10 == 1 && n % 100 != 11 ? "импликанта" :
        n % 10 >= 2 && n % 10 <= 4 && !(n % 100 >= 10 && n % 100 <= 20) ? "импликанты" : "импликант";

    private static string Lit(int n) => n % 10 == 1 && n % 100 != 11 ? "буква" :
        n % 10 >= 2 && n % 10 <= 4 && !(n % 100 >= 10 && n % 100 <= 20) ? "буквы" : "букв";

    public void Rebuild()
    {
        _timer.Stop();
        _autoRun = false;
        _auto.Text = "Авто";
        _events = new List<ExactEvent>();
        _index = -1;

        var result = _host.State.Result;
        if (result?.Matrix == null)
        {
            _matrix.SetMatrix(null);
            _result.Text = "Сначала задайте функцию и нажмите «Минимизировать».";
            _state.Text = "Результата расчёта пока нет";
            _info.Text = "";
            _trace.Text = "";
            return;
        }

        var sol = ExactCover.Solve(result.Matrix, _host.State.Mode, TimeSpan.FromSeconds(2), trace: _events);
        _matrix.MaxCell = result.Matrix.ColumnCount > 32 ? 26f : 96f;
        _matrix.RowHeightOverride = result.Matrix.ColumnCount > 32 ? 30f : 50f;
        _matrix.SetMatrix(result.Matrix);
        _matrix.SetSolution(Array.Empty<int>());
        _matrix.SetCandidates(Array.Empty<int>());
        _matrix.SetActive(-1, -1);

        string formula = sol.Rows.Count == 0
            ? "0"
            : string.Join(" ∨ ", sol.Rows.Select(r => result.Matrix.Rows[r].ToConjunction(result.Matrix.NVars)));
        _result.Text =
            $"Минимальное покрытие: {sol.Terms} {Imp(sol.Terms)}, {sol.Literals} {Lit(sol.Literals)}\n{formula}";

        if (sol.Rows.Count > 0)
        {
            _events.Add(new ExactEvent
            {
                Kind = "done",
                Node = _events.Count > 0 ? _events[^1].Node : 0,
                CurrentTerms = sol.Terms,
                CurrentLiterals = sol.Literals,
                CurrentRows = sol.Rows.ToArray(),
                BestTerms = sol.Terms,
                BestLiterals = sol.Literals,
                BestRows = sol.Rows.ToArray()
            });
        }

        if (_events.Count > 0)
        {
            _index = 0;
            ShowEvent();
        }
        else
        {
            ResetAnimation();
        }
    }

    public void ShowFinalForShot()
    {
        if (_events.Count == 0) return;
        _index = _events.Count - 1;
        ShowEvent();
    }

    private void ResetAnimation()
    {
        _timer.Stop();
        _autoRun = false;
        _auto.Text = "Авто";
        _index = -1;
        if (_matrix.Matrix != null)
        {
            _matrix.SetSolution(Array.Empty<int>());
            _matrix.SetCandidates(Array.Empty<int>());
            _matrix.SetActive(-1, -1);
        }
        _state.Text = "Нажмите «Шаг», чтобы пройти по ветвям точного поиска";
        _info.Text = "Поиск перебирает строки, отсекает ветви по нижней оценке и запоминает лучшее покрытие.";
        _trace.Text = "";
        UpdateTraceHeight();
    }

    private void ToggleAuto()
    {
        if (_timer.Enabled)
        {
            _timer.Stop();
            _autoRun = false;
            _auto.Text = "Авто";
            return;
        }
        if (_events.Count == 0) return;
        if (_index >= _events.Count - 1) _index = -1;
        _autoRun = true;
        _auto.Text = "Стоп";
        _timer.Start();
    }

    private void NextStep()
    {
        if (_events.Count == 0)
        {
            _timer.Stop();
            _autoRun = false;
            _auto.Text = "Авто";
            return;
        }
        if (_index < _events.Count - 1)
        {
            _index++;
            ShowEvent();
            return;
        }
        _timer.Stop();
        _autoRun = false;
        _auto.Text = "Авто";
    }

    private void ShowEvent()
    {
        if (_index < 0 || _index >= _events.Count) return;
        var ev = _events[_index];
        _matrix.SetSolution(ev.CurrentRows);
        _matrix.SetCandidates(ev.Kind == "branch" ? ev.Candidates : Array.Empty<int>());
        _matrix.SetActive(ev.Kind == "branch" ? ev.BranchColumn : -1, -1);

        _info.Text =
            $"Узел: {ev.Node}\n" +
            $"Непокрытых столбцов: {ev.UncoveredCount}\n" +
            $"Нижняя оценка: {ev.LowerBound}\n" +
            $"Текущее: {ev.CurrentTerms} {Imp(ev.CurrentTerms)}, {ev.CurrentLiterals} {Lit(ev.CurrentLiterals)}\n" +
            $"Лучшее: {FormatBest(ev)}";

        _state.Text = ev.Kind switch
        {
            "branch" => $"Ветвление по столбцу набора {_matrix.MintermsSafe(ev.BranchColumn)}: " +
                        $"кандидатов {ev.Candidates.Length}, оценка {ev.LowerBound}",
            "prune" => "Ветка отсечена нижней оценкой",
            "memo" => "Состояние уже рассмотрено — ветка отсечена",
            "solution" => $"Найдено покрытие: {ev.CurrentTerms} {Imp(ev.CurrentTerms)}, {ev.CurrentLiterals} {Lit(ev.CurrentLiterals)}",
            "done" => $"Готово: минимальное покрытие — {ev.CurrentTerms} {Imp(ev.CurrentTerms)}, {ev.CurrentLiterals} {Lit(ev.CurrentLiterals)}",
            _ => ev.Kind
        };

        var sb = new StringBuilder();
        for (int i = 0; i <= _index; i++)
        {
            var e = _events[i];
            string mark = i == _index ? "▶ " : "  ";
            sb.AppendLine(mark + Describe(e));
        }
        _trace.Text = sb.ToString();
        _trace.SelectionStart = _trace.TextLength;
        _trace.ScrollToCaret();
        UpdateTraceHeight();
    }

    private void UpdateTraceHeight()
    {
        if (_trace.IsDisposed) return;
        int lines = Math.Max(1, _trace.GetLineFromCharIndex(_trace.TextLength) + 1);
        int lineH = (int)Math.Ceiling(_trace.Font.GetHeight()) + 2;
        int maxH = Math.Max(44, Height - _trace.Top - 24);
        int want = Math.Clamp(lines * lineH + 10, 44, maxH);
        if (_trace.Height != want) _trace.Height = want;
    }

    private string FormatBest(ExactEvent ev)
    {
        if (ev.BestTerms == int.MaxValue) return "—";
        return $"{ev.BestTerms} {Imp(ev.BestTerms)}, {ev.BestLiterals} {Lit(ev.BestLiterals)}";
    }

    private string Describe(ExactEvent e)
    {
        if (e.Kind == "branch")
        {
            string cands = string.Join(", ", e.Candidates.Select(r => $"T{r + 1}"));
            return $"узел {e.Node}: столбец {_matrix.MintermsSafe(e.BranchColumn)} (C{e.BranchColumn + 1}), " +
                   $"кандидаты {cands}; оценка {e.LowerBound}; текущее {e.CurrentTerms}/{e.CurrentLiterals}; лучшее {FormatBest(e)}";
        }
        if (e.Kind == "solution")
            return $"узел {e.Node}: найдено решение {e.CurrentTerms}/{e.CurrentLiterals}";
        if (e.Kind == "prune")
            return $"узел {e.Node}: отсечение по нижней оценке {e.LowerBound}";
        if (e.Kind == "memo")
            return $"узел {e.Node}: повтор уже рассмотренного состояния";
        if (e.Kind == "done")
            return $"итог: {e.CurrentTerms} {Imp(e.CurrentTerms)}, {e.CurrentLiterals} {Lit(e.CurrentLiterals)}";
        return e.Kind;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        int w = Width, h = Height;
        if (w < 400 || h < 300) return;
        int right = 480;
        _title.SetBounds(24, 18, w - right - 48, 28);
        _state.SetBounds(24, 48, w - right - 40, 34);
        _matrix.SetBounds(24, 86, w - right - 48, h - 108);

        int x = w - right;
        _result.SetBounds(x, 10, right - 20, 116);
        _info.SetBounds(x, 136, right - 20, 110);
        _step.SetBounds(x, 260, 118, 36);
        _auto.SetBounds(x + 126, 260, 118, 36);
        _reset.SetBounds(x + 252, 260, 118, 36);
        _traceTitle.SetBounds(x, 322, right - 20, 22);
        _trace.SetBounds(x, 346, right - 20, h - 368);
        UpdateTraceHeight();
    }
}

internal static class MatrixCanvasExactExtensions
{
    public static string MintermsSafe(this MatrixCanvas canvas, int column)
    {
        var m = canvas.Matrix;
        if (m == null || column < 0 || column >= m.ColumnCount) return "—";
        return m.Minterms[column].ToString();
    }
}
