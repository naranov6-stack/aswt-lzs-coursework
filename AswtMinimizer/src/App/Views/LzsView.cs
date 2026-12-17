using System.Runtime.InteropServices;
using Aswt.App.Controls;
using Aswt.Core;

namespace Aswt.App.Views;

/// <summary>Экран «Среда ЛЗС»: аппаратная модель, ручной режим и трассировка тактов.</summary>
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
    private readonly Label _implicant = new();
    private readonly Label _elementInfo = new();
    private readonly FlatButton _help = new();
    private readonly Label _helpPanel = new();
    private readonly Label _traceTitle = new();
    private readonly TextBox _trace = new();
    private readonly FlatButton _step = new();
    private readonly FlatButton _auto = new();
    private readonly FlatButton _reset = new();
    private readonly FlatButton _back = new();
    private readonly SegmentedControl _speed = new();
    private int _pulseMs = 6500;
    private int _autoMs = 4800;
    private int _autoPulseMs = 4000;
    private bool _autoRun;
    private CancellationTokenSource? _autoCts;

    private LzsEnvironment? _env;
    private int _targetSteps = 1;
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
        _canvas.ColumnClicked += col =>
        {
            if (_env == null) return;
            if (!_env.SelectColumn(col))
            {
                _state.Text = "Этот столбец уже закрыт или в нём нет живых единиц — выберите другой";
                return;
            }
            Sync();
        };
        _canvas.RowClicked += row =>
        {
            if (_env == null) return;
            if (_env.SelectedColumn < 0)
            {
                _state.Text = "Сначала выберите столбец";
                return;
            }
            if (!_env.SelectRow(row))
            {
                _state.Text = "Эта строка не покрывает выбранный столбец — выберите из кандидатов";
                return;
            }
            Sync();
        };
        Controls.Add(_canvas);

        _candidatesTitle.Text = "Кандидаты";
        _candidatesTitle.Font = Theme.Display(12.5f);
        _candidatesTitle.ForeColor = Theme.Muted;
        _candidatesTitle.AutoSize = true;
        Controls.Add(_candidatesTitle);

        _candidates.Font = Theme.Mono(12f);
        _candidates.ForeColor = Theme.Text;
        _candidates.AutoSize = false;
        _candidates.Cursor = Cursors.Hand;
        _candidates.MouseClick += (_, e) =>
        {
            if (_env == null || _env.SelectedColumn < 0) return;
            var list = _env.Candidates.ToList();
            if (list.Count == 0) return;
            int lineH = Math.Max(12, (int)_candidates.Font.GetHeight());
            int idx = Math.Clamp(e.Y / lineH, 0, list.Count - 1);
            if (!_env.SelectRow(list[idx].Row)) return;
            Sync();
        };
        Controls.Add(_candidates);

        _implicant.Font = Theme.Ui(12f);
        _implicant.ForeColor = Theme.Text;
        _implicant.AutoSize = false;
        Controls.Add(_implicant);

        _elementInfo.Font = Theme.Ui(11f);
        _elementInfo.ForeColor = Theme.Muted;
        _elementInfo.AutoSize = false;
        Controls.Add(_elementInfo);

        _help.Text = "?"; _help.Outline = true; _help.Font = Theme.Ui(12f, FontStyle.Bold);
        _help.Click += (_, _) => { _helpPanel.Visible = !_helpPanel.Visible; };
        Controls.Add(_help);
        _canvas.PhaseChanged += msg =>
        {
            _state.Text = string.IsNullOrEmpty(msg) ? IdlePhaseText() : msg;
        };

        _helpPanel.Visible = false;
        _helpPanel.BackColor = Theme.Card;
        _helpPanel.ForeColor = Theme.Text;
        _helpPanel.Font = Theme.Ui(11f);
        _helpPanel.BorderStyle = BorderStyle.FixedSingle;
        _helpPanel.Click += (_, _) => { _helpPanel.Visible = false; };
        _helpPanel.Cursor = Cursors.Hand;
        _helpPanel.Text = "Как читать схему (T1 ↔ R1 — строка и её выход)\n" +
            "• Кружки — маски MX (столбцы) и MY (строки): 1 — столбец открыт или строка участвует, 0 — закрыт/не участвует.\n" +
            "• В методичке это обозначают α (разрешение столбца) и β (разрешение строки).\n" +
            "• C — столбец-единичный набор (в скобках номер набора), s — вход столбца; T — строка-импликанта; R — выход.\n" +
            "• Нижний ряд квадратов — дополнительные элементы столбцов (обрамление снизу); зелёный — столбец покрыт, серый — открыт. В упрощённой модели это индикатор, а не пересчёт приоритета.\n" +
            "• Пара квадратов: левый — a (1 — единица матрицы), правый — триггер A/B.\n\n" +
            "Критерий на вкладке «Исходная функция»\n" +
            "• «По буквам» — сначала минимум букв, затем импликант.\n" +
            "• «По числу импликант» — сначала минимум импликант, затем букв.\n\n" +
            "Как идёт такт\n" +
            "1. Выбирается столбец с наименьшим числом единиц.\n" +
            "2. Среди строк с единицей в нём — строка с наибольшим покрытием.\n" +
            "3. Её единицы вычёркиваются, триггеры меняют B→A.\n\n" +
            "ЛЗС и минимальное покрытие\n" +
            "• ЛЗС выбирает потактово (быстро), минимальное покрытие не гарантировано.\n" +
            "• Минимальное покрытие ищет точный перебор; оба результата видны сверху справа.\n\n" +
            "Нажмите «?» ещё раз или щёлкните по этой панели, чтобы закрыть.";
        if (_host.State.TwoLayer)
        {
            _helpPanel.Text = _helpPanel.Text.Replace(
                "• Пара квадратов: левый — a (1 — единица матрицы), правый — триггер A/B.",
                "• У элемента два слоя: верхний Cв и нижний Cн. Оба квадрата — их триггеры A/B; число a — жёлтое.");
        }
        if (_host.State.LzsOnly)
        {
            int ha = _helpPanel.Text.IndexOf("ЛЗС и минимальное покрытие", StringComparison.Ordinal);
            int hb = _helpPanel.Text.IndexOf("Нажмите «?»", StringComparison.Ordinal);
            if (ha >= 0 && hb > ha)
                _helpPanel.Text = _helpPanel.Text[..ha] + "Результат\n• В этом варианте показан только результат среды.\n\n" + _helpPanel.Text[hb..];
        }
        Controls.Add(_helpPanel);
        _helpPanel.BringToFront();

        _canvas.ElementClicked += (r, c) =>
        {
            if (_env == null) return;
            _canvas.HighlightElement = (r, c);
            var el = _env.Elements[r, c];
            string alpha = _env.ColumnMask[c] ? "1" : "0";
            string beta = _env.RowMask[r] ? "1" : "0";
            string was = el.PreviousTrigger == 1 ? "B" : "A";
            string now = el.Trigger == 1 ? "B" : "A";
            if (_host.State.TwoLayer)
            {
                string upperState = el.UpperTrigger == 1 ? "B" : "A";
                string lowerState = el.LowerTrigger == 1 ? "B" : "A";
                _elementInfo.Text =
                    $"Элемент T{r + 1}, C{c + 1}: a={el.Bit switch { true => 1, false => 0 }}; " +
                    $"верхний слой Cв — {upperState}, нижний слой Cн — {lowerState}; " +
                    $"столбец C{c + 1} — {(alpha == "1" ? "открыт" : "закрыт")}, строка T{r + 1} — {(beta == "1" ? "участвует" : "не участвует")}; " +
                    $"выход={(el.Struck ? 0 : el.Bit ? 1 : 0)}";
            }
            else
            {
                _elementInfo.Text =
                    $"Элемент T{r + 1}, C{c + 1}: значение {el.Bit switch { true => 1, false => 0 }}; триггер {(el.Trigger == 1 ? "B" : "A")}; " +
                    $"столбец C{c + 1} — {(alpha == "1" ? "открыт" : "закрыт")}, строка T{r + 1} — {(beta == "1" ? "участвует" : "не участвует")}; " +
                    $"было {was} → стало {now}; выход={(el.Struck ? 0 : el.Bit ? 1 : 0)}";
            }
        };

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

        _reset.Text = "Сброс";
        _reset.Font = Theme.Ui(11f);
        _reset.Outline = true;
        _reset.Click += (_, _) => { StopAuto(); _canvas.StopPulse(); _env?.Reset(); _canvas.HighlightElement = null; _elementInfo.Text = ""; Sync(); };
        Controls.Add(_reset);

        _speed.Items = new[] { "Медленно", "Обычно", "Быстро" };
        _speed.SelectedIndex = 1;
        _speed.Visible = false;
        _speed.SelectionChanged += (_, _) =>
        {
            switch (_speed.SelectedIndex)
            {
                case 0: _pulseMs = 4500; _autoMs = 4800; break;
                case 2: _pulseMs = 1500; _autoMs = 1800; break;
                default: _pulseMs = 2800; _autoMs = 3100; break;
            }
        };
        Controls.Add(_speed);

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
        _trace.ReadOnly = true;
        _trace.ScrollBars = ScrollBars.Vertical;
        _trace.BorderStyle = BorderStyle.None;
        _trace.BackColor = Theme.Card;
        _trace.ForeColor = Theme.Text;
        _trace.Font = Theme.Mono(12f);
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
        _targetSteps = 1;
        _autoGreedy = null;
        _exactSol = null;
        _autoFormula = "";
        _exactFormula = "";
        try
        {
            var g = GreedyCover.Solve(matrix);
            string gdnf = string.Join(" ∨ ", g.Rows.Select(i => matrix.Rows[i].ToConjunction(matrix.NVars)));
            var sol = ExactCover.Solve(matrix, _host.State.Mode, TimeSpan.FromSeconds(2));
            _autoGreedy = g;
            _autoFormula = gdnf;
            _exactSol = sol;
            _exactFormula = sol.Rows.Count > 0
                ? string.Join(" ∨ ", sol.Rows.Select(i => matrix.Rows[i].ToConjunction(matrix.NVars)))
                : "";
            if (_host.State.LzsOnly && sol.Rows.Count > 0)
            {
                _env.SetExactRows(sol.Rows);
                _targetSteps = sol.Terms;
                _minInfo.Text = $"ЛЗС: {sol.Terms} {Imp(sol.Terms)}, {sol.Literals} {Lit(sol.Literals)}\n{_exactFormula}";
            }
            else if (_host.State.LzsOnly)
            {
                _targetSteps = g.Terms;
                _minInfo.Text = "ЛЗС: —";
            }
            else
            {
                _targetSteps = g.Terms;
            }
        }
        catch
        {
            _minInfo.Text = (_host.State.LzsOnly || _host.State.Semi) ? "ЛЗС: —" : "Минимальное покрытие: —";
        }
        Sync();
    }

    /// <summary>Для снимка: ручной выбор C3/T5, затем завершение по правилам.</summary>
    public void ManualDemoForShot()
    {
        Rebuild();
        if (_env == null) return;
        if (_env.SelectColumn(2) && _env.SelectRow(4)) _env.Commit();
        while (!_env.IsComplete)
        {
            if (!_env.SelectByRules()) break;
            _env.Commit();
        }
        Sync();
    }

    /// <summary>Демонстрационное состояние для снимка: два такта и выбранный столбец.</summary>
    public void DemoState()
    {
        Rebuild();
        if (_env == null) return;
        for (int i = 0; i < 2 && !_env.IsComplete; i++)
        {
            if (!_env.SelectByRules()) break;
            _env.Commit();
        }
        if (!_env.IsComplete)
        {
            for (int c = 0; c < _env.Columns; c++)
            {
                if (_env.ColumnOnes(c) == 0) continue;
                _env.SelectColumn(c);
                if (_env.Candidates.Count > 0) _env.SelectRow(_env.Candidates[0].Row);
                break;
            }
        }
        Sync();
    }

    /// <summary>Автопроверка сценариев среды (выбор, такт, авто, сброс).</summary>
    public string SelfTest()
    {
        Rebuild();
        if (_env == null) return "FAIL: среда не построена";
        var log = new System.Text.StringBuilder();

        int col = Enumerable.Range(0, _env.Columns).FirstOrDefault(c => _env.ColumnOnes(c) > 0, -1);
        if (col < 0) return "FAIL: нет столбцов с единицами";
        if (!_env.SelectColumn(col)) return "FAIL: столбец не выбрался";
        if (_env.Candidates.Count == 0) return "FAIL: нет кандидатов";
        log.AppendLine($"column {col}: candidates {_env.Candidates.Count}");

        int row = _env.Candidates[0].Row;
        if (!_env.SelectRow(row)) return "FAIL: строка не выбралась";
        var step = _env.Commit();
        if (step == null) return "FAIL: такт не зафиксирован";
        if (_env.Steps.Count != 1) return "FAIL: трассировка не пополнилась";
        if (_env.Elements[step.Row, step.Column].Trigger != 0) return "FAIL: триггер не сброшен";
        log.AppendLine($"step 1: R{step.Row}, вычеркнуто {step.Struck}, осталось {step.Remaining}");

        _env.Reset();
        if (_env.Steps.Count != 0 || _env.UncoveredCount != _env.Columns) return "FAIL: сброс не вернул состояние";
        log.AppendLine("reset ok");

        _env.RunAll();
        if (!_env.IsComplete) return "FAIL: авто не закрыл покрытие";
        log.AppendLine($"auto: {_env.Steps.Count} тактов, формула {_env.BuildFormula()}");

        _env.Reset();
        _env.SelectByRules();
        if (_env.SelectedColumn < 0 || _env.SelectedRow < 0) return "FAIL: авто-выбор не сработал";
        log.AppendLine("rules ok");
        return "OK\n" + log;
    }

    private void UndoLast()
    {
        StopAuto();
        _canvas.StopPulse();
        if (_env == null || _env.Steps.Count == 0) return;
        var steps = _env.Steps.ToList();
        var fresh = new LzsEnvironment(_env.Matrix);
        for (int i = 0; i < steps.Count - 1; i++)
        {
            if (!fresh.SelectColumn(steps[i].Column)) break;
            if (!fresh.SelectRow(steps[i].Row)) break;
            fresh.Commit();
        }
        _env = fresh;
        _canvas.HighlightElement = null;
        _elementInfo.Text = "";
        Sync();
    }

    private void DoStep()
    {
        if (_env == null) { Rebuild(); if (_env == null) return; }
        if (_env.IsComplete) return;
        if (_env.SelectedColumn < 0)
        {
            if (!_env.SelectByRules()) return;
        }
        else if (_env.SelectedRow < 0)
        {
            if (_env.Candidates.Count == 0) return;
            _env.SelectRow(_env.Candidates[0].Row);
        }
        var step = _env.Commit();
        Sync();
        if (step != null) _canvas.Pulse(step.Column, step.Row, _autoRun ? _autoPulseMs : _pulseMs);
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
        _autoRun = true;
        // Адаптивная скорость: при большом числе тактов — короче, но не больше ~20 с на весь прогон.
        try
        {
            int totalSteps = Math.Max(1, _targetSteps);
            int remaining = Math.Max(1, totalSteps - _env.Steps.Count);
            int per = Math.Clamp(20000 / remaining, 250, 4000);
            _autoPulseMs = per;
            _autoMs = per + 350;
        }
        catch { _autoPulseMs = 4000; _autoMs = 4800; }
        try
        {
            int guard = 0;
            while (!token.IsCancellationRequested && _env != null && !_env.IsComplete && guard++ < _env.Columns + 2)
            {
                DoStep();
                await Task.Delay(_autoMs, token);
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            _autoRun = false;
            _autoCts?.Dispose();
            _autoCts = null;
            bool canStep = _env != null && !_env.IsComplete;
            if (_env != null) { _auto.Enabled = canStep; _step.Enabled = canStep; }
        }
    }

    private void StopAuto()
    {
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
            _implicant.Text = "";
            _trace.Text = "";
            return;
        }

        _state.Text = IdlePhaseText();

        if (_env.SelectedColumn >= 0)
        {
            int autoRow = (!_host.State.LzsOnly && _env.Candidates.Count > 0) ? _env.Candidates[0].Row : -1;
            var cand = _env.Candidates.Select(c =>
                $"T{c.Row + 1} (R{c.Row + 1}) — {c.Cover} ед." + (c.Row == autoRow ? "  ← авто" : "")).ToList();
            if (cand.Count > 3) { cand = cand.Take(3).ToList(); cand.Add("…"); }
            _candidates.Text = string.Join("\n", cand);
            _implicant.Text = _env.SelectedRow >= 0
                ? $"Выбранная импликанта: T{_env.SelectedRow + 1} (R{_env.SelectedRow + 1}) — {_env.Matrix.Rows[_env.SelectedRow].ToConjunction(_env.Matrix.NVars)}"
                : "Выбранная импликанта: —";
        }
        else
        {
            if (_env.Steps.Count > 0 && _env.IsComplete)
                _candidates.Text = "Покрытие построено";
            else
                _candidates.Text = "";
            _implicant.Text = _env.Steps.Count > 0
                ? $"Последняя импликанта: T{_env.Steps[^1].Row + 1} (R{_env.Steps[^1].Row + 1}) — {_env.Matrix.Rows[_env.Steps[^1].Row].ToConjunction(_env.Matrix.NVars)}"
                : "Выберите столбец на схеме или нажмите «Такт»";
        }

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
        _step.Enabled = !_env.IsComplete && !_autoRun;
        _auto.Enabled = !_env.IsComplete && !_autoRun;
        _back.Enabled = _env.Steps.Count > 0;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        int w = Width, h = Height;
        if (w < 400 || h < 300) return;
        int right = 440;
        _title.SetBounds(24, 18, 300, 28);
        _help.SetBounds(326, 16, 30, 30);
        _helpPanel.SetBounds(24, 80, w - right - 48, h - 200);
        _state.SetBounds(24, 48, w - right - 40, 34);
        _canvas.SetBounds(24, 86, w - right - 48, h - 108);
        int x = w - right;
        int shift = _host.State.Semi ? 40 : _host.State.LzsOnly ? 150 : 0;
        _minInfo.SetBounds(x, 10, right - 20, _host.State.Semi ? 200 : _host.State.LzsOnly ? 100 : 250);
        _candidatesTitle.SetBounds(x, 262 - shift, right - 20, 22);
        _candidates.SetBounds(x, 286 - shift, right - 20, 60);
        _implicant.SetBounds(x, 352 - shift, right - 20, 46);
        _elementInfo.SetBounds(x, 404 - shift, right - 20, 52);
        _step.SetBounds(x, 460 - shift, 118, 36);
        _auto.SetBounds(x + 126, 460 - shift, 118, 36);
        _reset.SetBounds(x + 252, 460 - shift, 118, 36);
        _back.SetBounds(x, 504 - shift, 190, 34);
        _speed.SetBounds(x, 322 - shift, right - 20, 32);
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

    private string IdlePhaseText()
    {
        if (_env == null) return "";
        if (_env.IsComplete) return "Готово: все столбцы покрыты";
        if (_env.SelectedColumn >= 0 && _env.SelectedRow >= 0) return "Строка выбрана — нажмите «Такт»";
        if (_env.SelectedColumn >= 0) return "Столбец выбран — выберите строку";
        if (_env.Steps.Count > 0)
        {
            var last = _env.Steps[^1];
            return $"Такт {last.Index} завершён: набор {last.ColumnLabel} (C{last.Column + 1}) → T{last.Row + 1} (R{last.Row + 1})";
        }
        return "Такт: выберите столбец или нажмите «Такт»";
    }

    private static string ImpAcc(int n) => n % 10 == 1 && n % 100 != 11 ? "импликанту" :
        n % 10 >= 2 && n % 10 <= 4 && !(n % 100 >= 10 && n % 100 <= 20) ? "импликанты" : "импликант";
}
