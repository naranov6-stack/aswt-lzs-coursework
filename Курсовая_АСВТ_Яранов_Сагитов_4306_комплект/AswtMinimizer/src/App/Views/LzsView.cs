using System.Runtime.InteropServices;
using Aswt.App.Controls;
using Aswt.Core;

namespace Aswt.App.Views;

/// <summary>Экран «Среда ЛЗС»: микротакты, обрамление, маски и трассировка импликант.</summary>
public class LzsView : UserControl
{
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hWnd, string? pszSubAppName, string? pszSubIdList);

    private readonly IAppHost _host;
    private readonly LzsCanvas _canvas = new();
    private readonly Label _title = new();
    private readonly Label _state = new();
    private readonly Label _minInfo = new();
    private readonly Label _candidatesTitle = new();
    private readonly Label _candidates = new();
    private readonly Label _register = new();
    private readonly Label _frameInfo = new();
    private readonly FlatButton _help = new();
    private readonly FlatButton _focus = new();
    private bool _panelVisible = true;
    private readonly Label _helpPanel = new();
    private readonly Label _traceTitle = new();
    private readonly TextBox _trace = new();
    private readonly FlatButton _step = new();
    private readonly FlatButton _auto = new();
    private readonly FlatButton _pause = new();
    private readonly FlatButton _reset = new();
    private readonly FlatButton _back = new();
    private int _pulseMs = 1200;
    private int _autoPulseMs = 450;
    private int _autoMs = 600;
    private bool _autoRun;
    private bool _autoPaused;
    private CancellationTokenSource? _autoCts;

    private LzsEnvironment? _env;
    private GreedyResult? _autoGreedy;
    private CoverSolution? _exactSol;
    private string _autoFormula = "";
    private string _exactFormula = "";

    public LzsView(IAppHost host)
    {
        _host = host;
        BackColor = Theme.Bg;

        _title.Text = "Среда ЛЗС";
        _title.Font = Theme.Display(19f);
        _title.ForeColor = Theme.Text;
        _title.AutoSize = true;
        Controls.Add(_title);

        _state.Font = Theme.Ui(12f, FontStyle.Bold);
        _state.ForeColor = Theme.Text;
        _state.AutoSize = false;
        Controls.Add(_state);

        _minInfo.Font = _host.State.Semi ? Theme.Ui(14f, FontStyle.Bold) : Theme.Ui(13f);
        _minInfo.ForeColor = _host.State.Semi ? Theme.Accent : Theme.Text;
        _minInfo.AutoSize = false;
        Controls.Add(_minInfo);

        _canvas.BackColor = Theme.BgSoft;
        _canvas.TwoLayer = _host.State.TwoLayer;
        Controls.Add(_canvas);

        _candidatesTitle.Text = "Кандидаты строк";
        _candidatesTitle.Font = Theme.Display(12.5f);
        _candidatesTitle.ForeColor = Theme.Muted;
        _candidatesTitle.AutoSize = true;
        Controls.Add(_candidatesTitle);

        _candidates.Font = Theme.Mono(11.5f);
        _candidates.ForeColor = Theme.Text;
        _candidates.AutoSize = false;
        Controls.Add(_candidates);

        _register.Font = Theme.Ui(11.5f);
        _register.ForeColor = Theme.Text;
        _register.AutoSize = false;
        Controls.Add(_register);

        _frameInfo.Font = Theme.Ui(10.5f);
        _frameInfo.ForeColor = Theme.Muted;
        _frameInfo.AutoSize = false;
        Controls.Add(_frameInfo);

        _help.Text = "?"; _help.Outline = true; _help.Font = Theme.Ui(12f, FontStyle.Bold);
        _help.Click += (_, _) => { _helpPanel.Visible = !_helpPanel.Visible; };
        Controls.Add(_help);

        _focus.Text = "Скрыть панель";
        _focus.Font = Theme.Ui(10.5f);
        _focus.Outline = true;
        _focus.Click += (_, _) => TogglePanel();
        Controls.Add(_focus);

        _helpPanel.Visible = false;
        _helpPanel.BackColor = Theme.Card;
        _helpPanel.ForeColor = Theme.Text;
        _helpPanel.Font = Theme.Ui(11f);
        _helpPanel.BorderStyle = BorderStyle.FixedSingle;
        _helpPanel.Click += (_, _) => { _helpPanel.Visible = false; };
        _helpPanel.Cursor = Cursors.Hand;
        _helpPanel.Text =
            "Как читать схему\n" +
            "• MX — маска столбцов: 1 — столбец участвует в поиске, 0 — закрыт.\n" +
            "• MY — маска строк: 1 — строка участвует, 0 — не участвует.\n" +
            "• В обозначениях методички это α (разрешение столбца) и β (разрешение строки).\n" +
            "• C1… — столбцы единичных наборов; T1… — строки-импликанты; R1… — выходы строк.\n" +
            "• Cв и Cн — синхроимпульсы верхнего и нижнего слоёв; в Cв вычёркиваются единицы, в Cн — нули.\n" +
            "• Проводники: красный — 1, голубой — 0. Импульс Cв/Cн идёт по проводникам к вычеркиваемым элементам, затем к нижнему или правому обрамлению и по цепи приоритета; внутри фазы он продолжает движение с предыдущего элемента.\n" +
            "• Нижний ряд — обрамление столбцов: элемент срабатывает, когда единицы столбца кончились; левый сработавший столбец фиксируется в регистре.\n" +
            "• Правый столбец — обрамление строк: элемент срабатывает, когда нули строки кончились; верхняя сработавшая строка выбирается.\n" +
            "• После выбора строки её единицы закрываются, MX обновляется. T0 и S0 — постоянные сигналы приоритетного опроса.\n\n" +
            "Такт и авто\n" +
            "• «Такт» — один микротакт: по одной единице в каждом активном столбце либо по одному нулю в каждой активной строке.\n" +
            "• «Авто» проходит все микротакты; «Пауза» останавливает его, «Продолжить» возвращает ход. «Отменить такт» возвращает на один микротакт назад.\n" +
            "• Ручной выбор столбца и строки убран: среда всегда работает по правилам методички.\n" +
            "• Кнопка «Скрыть панель» разворачивает схему почти на всё окно; «Показать панель» возвращает правую панель.\n\n" +
            "ЛЗС и минимальное покрытие\n" +
            "• ЛЗС — жадный алгоритм; минимальное покрытие он не гарантирует.\n" +
            "• Минимальное покрытие ищет точный перебор; оба результата видны сверху справа.\n\n" +
            "Нажмите «?» ещё раз или щёлкните по панели, чтобы закрыть.";
        if (_host.State.LzsOnly)
        {
            int ha = _helpPanel.Text.IndexOf("ЛЗС и минимальное покрытие", StringComparison.Ordinal);
            int hb = _helpPanel.Text.IndexOf("Нажмите «?»", StringComparison.Ordinal);
            if (ha >= 0 && hb > ha)
                _helpPanel.Text = _helpPanel.Text[..ha] + "Результат\n• В этом варианте показан только результат среды.\n\n" + _helpPanel.Text[hb..];
        }
        Controls.Add(_helpPanel);
        _helpPanel.BringToFront();

        _step.Text = "Такт";
        _step.Font = Theme.Ui(11f);
        _step.Outline = false;
        _step.Click += (_, _) => DoStep();
        Controls.Add(_step);

        _auto.Text = "Авто";
        _auto.Font = Theme.Ui(11f);
        _auto.Outline = true;
        _auto.Click += (_, _) => DoAuto();
        Controls.Add(_auto);

        _pause.Text = "Пауза";
        _pause.Font = Theme.Ui(11f);
        _pause.Outline = true;
        _pause.Enabled = false;
        _pause.Click += (_, _) => TogglePause();
        Controls.Add(_pause);

        _reset.Text = "Сброс";
        _reset.Font = Theme.Ui(11f);
        _reset.Outline = true;
        _reset.Click += (_, _) =>
        {
            StopAuto();
            _canvas.StopPulse();
            _env?.Reset();
            _canvas.HighlightElement = null;
            Sync();
        };
        Controls.Add(_reset);

        _back.Text = "Отменить такт";
        _back.Font = Theme.Ui(11f);
        _back.Outline = true;
        _back.Click += (_, _) => UndoLast();
        Controls.Add(_back);

        _traceTitle.Text = "Трассировка";
        _traceTitle.Font = Theme.Display(12.5f);
        _traceTitle.ForeColor = Theme.Muted;
        _traceTitle.AutoSize = true;
        Controls.Add(_traceTitle);

        _trace.Multiline = true;
        _trace.WordWrap = false;
        _trace.ReadOnly = true;
        _trace.ScrollBars = ScrollBars.Vertical;
        _trace.BorderStyle = BorderStyle.None;
        _trace.BackColor = Theme.Card;
        _trace.ForeColor = Theme.Text;
        _trace.Font = Theme.Mono(11f);
        _trace.HandleCreated += (_, _) => ApplyTraceTheme();
        Controls.Add(_trace);

        Sync();
    }

    private void ApplyTraceTheme()
    {
        if (_trace.IsHandleCreated)
            SetWindowTheme(_trace.Handle, Theme.IsLight ? "" : "DarkMode_Explorer", null);
    }

    public void RefreshTheme()
    {
        ApplyTraceTheme();
        _helpPanel.BackColor = Theme.Card;
        _helpPanel.ForeColor = Theme.Text;
        _minInfo.ForeColor = _host.State.Semi ? Theme.Accent : Theme.Text;
        BackColor = Theme.Bg;
        Invalidate(true);
    }

    public bool EnvironmentIsEmpty => _env == null;

    public void TipForShot() => _canvas.ShowTipForShot(0, 0);

    public void PulseForShot()
    {
        if (_env == null || _env.IsComplete) return;
        DoStep();
    }

    /// <summary>Пересобрать среду по текущей функции (после расчёта или смены наборов).</summary>
    public void Rebuild()
    {
        StopAuto();
        _canvas.StopPulse();
        var state = _host.State;
        CoverMatrix? matrix = state.Result?.Matrix;
        string error = "";
        if (matrix == null && state.Minterms.Count > 0)
        {
            try
            {
                var r = Minimizer.Run(state.NVars, state.Minterms, withExact: false);
                matrix = r.Matrix;
            }
            catch (Exception ex) { error = ex.Message; matrix = null; }
        }
        _canvas.Placeholder = "";
        if (matrix == null)
        {
            _canvas.Placeholder = state.Minterms.Count == 0
                ? "Среда не задана: сначала выберите единичные наборы и нажмите «Минимизировать»."
                : "Не удалось построить среду: " + error;
            _env = null;
            Sync();
            return;
        }
        _canvas.Placeholder = "";
        _env = new LzsEnvironment(matrix);
        _autoGreedy = null;
        _exactSol = null;
        _autoFormula = "";
        _exactFormula = "";
        try
        {
            var g = GreedyCover.Solve(matrix);
            string gdnf = string.Join(" ∨ ", g.Rows.Select(i => matrix.Rows[i].ToConjunction(matrix.NVars)));
            var sol = ExactCover.Solve(matrix, state.Mode, TimeSpan.FromSeconds(2));
            _autoGreedy = g;
            _autoFormula = gdnf;
            _exactSol = sol;
            _exactFormula = sol.Rows.Count > 0
                ? string.Join(" ∨ ", sol.Rows.Select(i => matrix.Rows[i].ToConjunction(matrix.NVars)))
                : "";
            if (state.LzsOnly && sol.Rows.Count > 0)
            {
                _env.SetExactRows(sol.Rows);
                _minInfo.Text = $"ЛЗС: {sol.Terms} {Imp(sol.Terms)}, {sol.Literals} {Lit(sol.Literals)}\n{_exactFormula}";
            }
            else if (state.LzsOnly)
            {
                _minInfo.Text = "ЛЗС: —";
            }
        }
        catch
        {
            _minInfo.Text = (state.LzsOnly || state.Semi) ? "ЛЗС: —" : "Минимальное покрытие: —";
        }
        Sync();
    }

    /// <summary>Для снимка: состояние после выбора столбца и первого такта строк.</summary>
    public void DemoState()
    {
        Rebuild();
        if (_env == null) return;
        int guard = 0;
        while (_env.SelectedColumn < 0 && !_env.IsComplete && guard++ < 500)
            _env.Step();
        if (_env.Phase == LzsPhase.RowSearch)
            _env.Step();
        Sync();
    }

    /// <summary>Для снимка: два полных цикла выбора импликанты.</summary>
    public void ManualDemoForShot()
    {
        Rebuild();
        if (_env == null) return;
        int guard = 0;
        while (_env.Steps.Count < 2 && !_env.IsComplete && guard++ < 1000)
            _env.Step();
        Sync();
    }

    /// <summary>Автопроверка среды для служебного режима --smoke.</summary>
    public string SelfTest()
    {
        Rebuild();
        if (_env == null) return "FAIL: среда не построена";
        var log = new System.Text.StringBuilder();

        _env.Step();
        if (_env.LastCrossedOnes.Count == 0) return "FAIL: единицы не вычеркиваются";
        log.AppendLine($"clocks step 1: crossed ones {_env.LastCrossedOnes.Count}");

        int guard = 0;
        while (_env.Phase == LzsPhase.ColumnSearch && !_env.IsComplete && guard++ < 500)
            _env.Step();
        _env.Step();
        if (_env.LastCrossedZeros.Count == 0) return "FAIL: нули не вычеркиваются";
        log.AppendLine($"row phase: crossed zeros {_env.LastCrossedZeros.Count}");

        _env.RunAll();
        if (!_env.IsComplete) return "FAIL: авто не закрыл покрытие";
        if (_env.Steps.Count == 0) return "FAIL: нет выбранных импликант";
        log.AppendLine($"auto: clocks {_env.ClocksElapsed}, implicants {_env.Steps.Count}, formula {_env.BuildFormula()}");
        return "OK\n" + log;
    }

    private void UndoLast()
    {
        StopAuto();
        _canvas.StopPulse();
        if (_env == null || _env.ClocksElapsed == 0) return;

        int target = _env.ClocksElapsed - 1;
        var fresh = new LzsEnvironment(_env.Matrix);
        if (_env.ExactRows != null) fresh.SetExactRows(_env.ExactRows);
        int guard = 0;
        while (fresh.ClocksElapsed < target && !fresh.IsComplete && guard++ < target + 100)
            fresh.Step();
        _env = fresh;
        _canvas.HighlightElement = null;
        Sync();
    }

    private void DoStep()
    {
        if (_env == null) { Rebuild(); if (_env == null) return; }
        if (_env.IsComplete) return;
        var before = _env.Phase;
        if (!_env.Step()) return;
        Sync();
        bool columnPhase = before is LzsPhase.ColumnSearch or LzsPhase.CycleComplete;
        bool newCycle = before == LzsPhase.CycleComplete || _env.ClocksElapsed <= 1;
        _canvas.PulsePhase(columnPhase, _autoRun ? _autoPulseMs : _pulseMs, newCycle);
    }

    private void TogglePause()
    {
        if (!_autoRun) return;
        _autoPaused = !_autoPaused;
        _pause.Text = _autoPaused ? "Продолжить" : "Пауза";
        if (_autoPaused)
            _state.Text = "Авто на паузе — нажмите «Продолжить»";
        else
            Sync();
    }

    private async void DoAuto()
    {
        if (_env == null) { Rebuild(); if (_env == null) return; }
        if (_env.IsComplete) return;
        _autoCts?.Cancel();
        _autoCts = new CancellationTokenSource();
        var token = _autoCts.Token;
        _auto.Enabled = false;
        _step.Enabled = false;
        _pause.Enabled = true;
        _pause.Text = "Пауза";
        _back.Enabled = false;
        _autoRun = true;
        _autoPaused = false;
        try
        {
            int total = EstimateTotalClocks();
            int remaining = Math.Max(1, total - _env.ClocksElapsed);
            _autoMs = Math.Clamp(22000 / remaining, 200, 1000);
            _autoPulseMs = Math.Max(100, _autoMs - 80);
            int guard = 0;
            int limit = remaining + 8;
            while (!token.IsCancellationRequested && _env != null && !_env.IsComplete && guard++ < limit)
            {
                while (_autoPaused && !token.IsCancellationRequested)
                    await Task.Delay(40, token);
                if (token.IsCancellationRequested) break;
                DoStep();
                await Task.Delay(_autoMs, token);
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            _autoRun = false;
            _autoPaused = false;
            _pause.Enabled = false;
            _pause.Text = "Пауза";
            _autoCts?.Dispose();
            _autoCts = null;
            bool canStep = _env != null && !_env.IsComplete;
            _auto.Enabled = canStep;
            _step.Enabled = canStep;
            _back.Enabled = _env != null && _env.ClocksElapsed > 0;
        }
    }

    /// <summary>Полное число микротактов с начала для выбранного режима среды.</summary>
    private int EstimateTotalClocks()
    {
        if (_env == null) return 0;
        var sim = new LzsEnvironment(_env.Matrix);
        if (_env.ExactRows != null) sim.SetExactRows(_env.ExactRows);
        int count = 0, guard = 0;
        while (!sim.IsComplete && guard++ < 20000)
        {
            if (!sim.Step()) break;
            count++;
        }
        return count;
    }

    private void StopAuto()
    {
        _autoPaused = false;
        try { _autoCts?.Cancel(); } catch { }
    }

    private void Sync()
    {
        _canvas.Environment = _env;

        if (_env == null)
        {
            _state.Text = string.IsNullOrEmpty(_canvas.Placeholder)
                ? "Задайте единичные наборы функции на вкладке «Исходная функция»"
                : "Аппаратное поле для этой функции не отображается — см. пояснение";
            _candidates.Text = "";
            _register.Text = "";
            _frameInfo.Text = "";
            _trace.Text = "";
            return;
        }

        _state.Text = BuildStateText(_env);
        UpdateCandidatesText(_env);
        _register.Text = _env.SelectedColumn >= 0
            ? $"Регистр столбца: C{_env.SelectedColumn + 1} (набор {_env.Matrix.Minterms[_env.SelectedColumn]})"
            : "Регистр столбца: —";
        _frameInfo.Text = BuildFrameText(_env);

        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < _env.Steps.Count; i++)
        {
            var s = _env.Steps[i];
            string mark = i == _env.Steps.Count - 1 ? "▶ " : "  ";
            sb.AppendLine(
                $"{mark}{s.Index}. набор {s.ColumnLabel} (C{s.Column + 1}) → R{s.Row + 1} ({s.Struck}) → " +
                $"осталось {s.Remaining}");
        }
        _trace.Text = sb.ToString();
        UpdateTraceHeight();
        UpdateResultText();

        bool running = _env.IsComplete;
        _step.Enabled = !running && !_autoRun;
        _auto.Enabled = !running && !_autoRun;
        _pause.Enabled = _autoRun;
        _back.Enabled = _env.ClocksElapsed > 0 && !_autoRun;
        _reset.Enabled = true;
    }

    private static string BuildStateText(LzsEnvironment env)
    {
        if (env.IsComplete) return "Готово: все столбцы покрыты";
        if (env.Phase == LzsPhase.ColumnSearch)
        {
            if (env.ClocksElapsed == 0 && env.Steps.Count == 0)
                return "Нажмите «Такт» — начнётся импульс Cв и поиск столбца с минимальным числом единиц";
            return $"Фаза 1 · импульс Cв · поиск столбца · микротакт {env.PhaseClock}";
        }
        if (env.Phase == LzsPhase.RowSearch)
        {
            if (env.PhaseClock == 0 && env.SelectedColumn >= 0)
                return $"Столбец C{env.SelectedColumn + 1} (набор {env.Matrix.Minterms[env.SelectedColumn]}) выбран в регистр; MY сформирована";
            return $"Фаза 2 · импульс Cн · выбор строки · микротакт {env.PhaseClock}";
        }
        if (env.SelectedRow >= 0)
            return $"Строка T{env.SelectedRow + 1} (R{env.SelectedRow + 1}) внесена; нажмите «Такт» для следующего цикла";
        return "Готово";
    }

    private void UpdateCandidatesText(LzsEnvironment env)
    {
        if (env.IsComplete)
        {
            _candidates.Text = "Покрытие построено";
            return;
        }
        if (env.SelectedColumn < 0 || env.Candidates.Count == 0)
        {
            _candidates.Text = "—";
            return;
        }
        var lines = env.Candidates.Take(3)
            .Select(c => $"T{c.Row + 1} (R{c.Row + 1}) — {c.Cover} ед." + (env.SelectedRow == c.Row ? "  ← выбрана" : ""))
            .ToList();
        if (env.Candidates.Count > 3) lines.Add("…");
        _candidates.Text = string.Join("\n", lines);
    }

    private static string BuildFrameText(LzsEnvironment env)
    {
        var bottom = Enumerable.Range(0, env.Columns).Where(c => env.ColumnExtra[c]).ToList();
        var right = Enumerable.Range(0, env.Rows).Where(r => env.RowExtra[r]).ToList();
        string bottomText;
        if (env.SelectedColumn >= 0 && bottom.Contains(env.SelectedColumn))
        {
            var alt = bottom.Where(c => c != env.SelectedColumn).Select(c => $"C{c + 1}").ToList();
            bottomText = $"C{env.SelectedColumn + 1} выбран" +
                         (alt.Count > 0 ? "; отсечены: " + string.Join(", ", alt) : "");
        }
        else
        {
            bottomText = bottom.Count > 0 ? string.Join(", ", bottom.Select(c => $"C{c + 1}")) : "—";
        }

        string rightText;
        if (env.SelectedRow >= 0 && right.Contains(env.SelectedRow))
        {
            var alt = right.Where(r => r != env.SelectedRow).Select(r => $"T{r + 1}").ToList();
            rightText = $"T{env.SelectedRow + 1} выбран" +
                        (alt.Count > 0 ? "; отсечены: " + string.Join(", ", alt) : "");
        }
        else
        {
            rightText = right.Count > 0 ? string.Join(", ", right.Select(r => $"T{r + 1}")) : "—";
        }
        return $"Нижнее обрамление: {bottomText}\nПравое обрамление: {rightText}";
    }

    internal void SetPanelVisibleForShot(bool visible)
    {
        if (_panelVisible != visible) TogglePanel();
    }

    private void TogglePanel()
    {
        _panelVisible = !_panelVisible;
        _focus.Text = _panelVisible ? "Скрыть панель" : "Показать панель";
        foreach (Control c in new Control[] { _minInfo, _candidatesTitle, _candidates,
                     _register, _frameInfo, _step, _auto, _pause, _reset, _back,
                     _traceTitle, _trace })
            c.Visible = _panelVisible;
        OnResize(EventArgs.Empty);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        int w = Width, h = Height;
        if (w < 400 || h < 300) return;
        int right = _panelVisible ? 440 : 0;
        _title.SetBounds(24, 18, 300, 28);
        _help.SetBounds(326, 16, 30, 30);
        _helpPanel.SetBounds(24, 80, w - right - 48, h - 200);
        _state.SetBounds(24, 48, w - right - 40, 34);
        _canvas.SetBounds(26, 86, w - right - 52, h - 108);
        _focus.SetBounds(Math.Max(360, w - right - 170), 16, 150, 30);
        int x = w - right;
        int shift = _host.State.Semi ? 40 : _host.State.LzsOnly ? 150 : 0;
        _minInfo.SetBounds(x, 10, right - 20, _host.State.Semi ? 200 : _host.State.LzsOnly ? 100 : 250);
        _candidatesTitle.SetBounds(x, 262 - shift, right - 20, 22);
        _candidates.SetBounds(x, 286 - shift, right - 20, 60);
        _register.SetBounds(x, 352 - shift, right - 20, 40);
        _frameInfo.SetBounds(x, 398 - shift, right - 20, 56);
        _step.SetBounds(x, 460 - shift, 80, 36);
        _auto.SetBounds(x + 86, 460 - shift, 96, 36);
        _pause.SetBounds(x + 188, 460 - shift, 126, 36);
        _reset.SetBounds(x + 320, 460 - shift, 90, 36);
        _back.SetBounds(x, 504 - shift, 190, 34);
        _traceTitle.SetBounds(x, 548 - shift, right - 20, 22);
        _trace.SetBounds(x, 572 - shift, right - 20, h - (594 - shift));
        UpdateTraceHeight();
    }

    private static string Imp(int n) => n % 10 == 1 && n % 100 != 11 ? "импликанта" :
        n % 10 >= 2 && n % 10 <= 4 && !(n % 100 >= 10 && n % 100 <= 20) ? "импликанты" : "импликант";

    private static string Lit(int n) => n % 10 == 1 && n % 100 != 11 ? "буква" :
        n % 10 >= 2 && n % 10 <= 4 && !(n % 100 >= 10 && n % 100 <= 20) ? "буквы" : "букв";

    private void UpdateTraceHeight()
    {
        if (_trace.IsDisposed) return;
        int lines = Math.Max(1, _env?.Steps.Count ?? 0);
        int lineH = (int)Math.Ceiling(_trace.Font.GetHeight()) + 2;
        int maxH = Math.Max(44, Height - _trace.Top - 24);
        int want = Math.Clamp(lines * lineH + 10, 44, maxH);
        if (_trace.Height != want) _trace.Height = want;
    }

    private static string CompareText(int dt, int dl)
    {
        if (dt == 0 && dl == 0) return "совпадает с минимальным";
        if (dt >= 0 && dl >= 0) return $"хуже на {dt} {ImpAcc(dt)} и {dl} {Lit(dl)}";
        if (dt <= 0 && dl <= 0) return $"лучше на {-dt} {ImpAcc(-dt)} и {-dl} {Lit(-dl)}";
        return "отличается от минимального";
    }

    private void UpdateResultText()
    {
        if (_host.State.LzsOnly || _env == null || _autoGreedy == null) return;
        var sb = new System.Text.StringBuilder();
        if (!_host.State.Semi && _exactSol is { } sol)
        {
            bool same = _autoGreedy.Terms == sol.Terms && _autoGreedy.Literals == sol.Literals;
            if (same)
            {
                sb.AppendLine($"Результат: {sol.Terms} {Imp(sol.Terms)}, {sol.Literals} {Lit(sol.Literals)}" +
                              (sol.Proven ? "" : " (лимит)"));
                sb.AppendLine("Авто-прогон = минимум");
                sb.AppendLine(_exactFormula);
            }
            else
            {
                sb.AppendLine($"Авто-прогон: {_autoGreedy.Terms} {Imp(_autoGreedy.Terms)}, {_autoGreedy.Literals} {Lit(_autoGreedy.Literals)}");
                sb.AppendLine($"Минимум: {sol.Terms} {Imp(sol.Terms)}, {sol.Literals} {Lit(sol.Literals)}" +
                              (sol.Proven ? "" : " (лимит)"));
                sb.AppendLine("Авто-прогон " + CompareText(_autoGreedy.Terms - sol.Terms, _autoGreedy.Literals - sol.Literals));
                sb.AppendLine(_exactFormula);
            }
        }
        else
        {
            sb.AppendLine($"Авто-прогон: {_autoGreedy.Terms} {Imp(_autoGreedy.Terms)}, {_autoGreedy.Literals} {Lit(_autoGreedy.Literals)}");
            sb.AppendLine(_autoFormula);
        }

        if (_env.IsComplete && _env.Steps.Count > 0)
        {
            int terms = _env.Steps.Count;
            int lits = _env.Steps.Sum(st => _env.Matrix.Rows[st.Row].Literals);
            string mformula = _env.BuildFormula();
            if (terms != _autoGreedy.Terms || lits != _autoGreedy.Literals || mformula != _autoFormula)
            {
                sb.AppendLine($"Ваше покрытие: {terms} {Imp(terms)}, {lits} {Lit(lits)}");
                sb.AppendLine(mformula);
                if (!_host.State.Semi && _exactSol is { } ex)
                    sb.AppendLine("Ваше покрытие " + CompareText(terms - ex.Terms, lits - ex.Literals));
            }
        }
        _minInfo.Text = sb.ToString();
    }

    private static string ImpAcc(int n) => n % 10 == 1 && n % 100 != 11 ? "импликанту" :
        n % 10 >= 2 && n % 10 <= 4 && !(n % 100 >= 10 && n % 100 <= 20) ? "импликанты" : "импликант";
}
