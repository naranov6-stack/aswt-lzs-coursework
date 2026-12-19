using System.Drawing.Drawing2D;
using Aswt.App.Controls;
using Aswt.App.Views;

namespace Aswt.App;

public class MainForm : Form, IAppHost
{
    private readonly NavItem[] _nav;
    private readonly Panel _content = new();
    private readonly Panel _sidebar = new();
    private readonly Panel _header = new();
    private readonly Panel _status = new();
    private readonly Label _statusLeft = new();
    private readonly Label _statusRight = new();
    private readonly InputView _inputView;
    private readonly SolveView _solveView;
    private readonly LzsView _lzsView;
    private readonly ExactView _exactView;
    private readonly BenchView _benchView;
    private readonly HelpView _helpView;
    private readonly FlatButton _themeButton = new();
    private readonly ToolTip _tip = new();
    private int _current = -1;

    public AppState State { get; } = new();

    private static DateTime _shownAt;
    private bool _timingDone;

    public MainForm()
    {
        AppSettings.Load();
        Theme.Set(AppSettings.Light);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        try
        {
            string exeName = Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? Environment.GetCommandLineArgs()[0]);
            bool flag = exeName.Contains("Lzs", StringComparison.OrdinalIgnoreCase);
            bool exact = exeName.Contains("Exact", StringComparison.OrdinalIgnoreCase);
            bool semi = exeName.Contains("Semi", StringComparison.OrdinalIgnoreCase);
            bool two = exeName.Contains("Two", StringComparison.OrdinalIgnoreCase);
            foreach (string a in Environment.GetCommandLineArgs())
            {
                if (string.Equals(a, "--lzs-only", StringComparison.OrdinalIgnoreCase)) flag = true;
                if (string.Equals(a, "--exact-only", StringComparison.OrdinalIgnoreCase)) exact = true;
                if (string.Equals(a, "--semi", StringComparison.OrdinalIgnoreCase)) semi = true;
                if (string.Equals(a, "--two-layer", StringComparison.OrdinalIgnoreCase)) two = true;
            }
            // Финальная сборка по умолчанию двухслойная. Страховочные режимы
            // (--lzs-only, --semi, --exact-only) остаются однослойными.
            if (!two && !exact && !semi && !flag) two = true;
            State.ExactOnly = exact;
            State.TwoLayer = two && !exact;
            State.Semi = semi && !exact && !two;
            State.LzsOnly = flag && !exact && !semi && !two;
        }
        catch { }

        Text = "";
        ShowIcon = false;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(1180, 760);
        Size = new Size(1440, 900);
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.Ui(9.5f);
        DoubleBuffered = true;
        KeyPreview = true;

        _inputView = new InputView(this);
        _solveView = new SolveView(this);
        _lzsView = new LzsView(this);
        _exactView = new ExactView(this);
        _benchView = new BenchView(this);
        _helpView = new HelpView(this);

        // ручная раскладка: см. LayoutAll
        _sidebar.BackColor = Theme.BgSoft;
        _sidebar.Paint += SidebarPaint;
        Controls.Add(_sidebar);

        
        _header.BackColor = Theme.Bg;
        _header.Paint += HeaderPaint;
        Controls.Add(_header);

        
        _content.BackColor = Theme.Bg;
        Controls.Add(_content);

        
        _status.BackColor = Theme.BgSoft;
        _status.Paint += StatusPaint;
        Controls.Add(_status);

        foreach (var v in new Control[] { _inputView, _lzsView, _exactView })
        {
            v.Dock = DockStyle.Fill;
            v.Visible = false;
            _content.Controls.Add(v);
        }

        _nav = new[]
        {
            new NavItem { Text = "Исходная функция", Icon = NavItem.IconKind.Table },
            new NavItem { Text = State.ExactOnly ? "Точный поиск" : "Среда ЛЗС", Icon = NavItem.IconKind.Chip }
        };
        for (int i = _nav.Length - 1; i >= 0; i--)
        {
            int index = i;
            _nav[i].Click += (_, _) => Navigate(index);
            _sidebar.Controls.Add(_nav[i]);
        }

        _statusLeft.AutoSize = true;
        _statusLeft.ForeColor = Theme.Dim;
        _statusLeft.Font = Theme.Ui(8.5f);
        _statusLeft.Text = "Готово";
        _statusLeft.Location = new Point(14, 6);
        _status.Controls.Add(_statusLeft);

        _statusRight.AutoSize = true;
        _statusRight.ForeColor = Theme.Dim;
        _statusRight.Font = Theme.Ui(8.5f);
        _statusRight.Text = "Яранов Н.С., Сагитов И.И. · гр. 4306 · КНИТУ-КАИ";
        _status.Controls.Add(_statusRight);

        // переключатель темы в шапке
        _themeButton.Text = Theme.IsLight ? "☾" : "☀";
        _themeButton.Outline = true;
        _themeButton.Radius = 8;
        _themeButton.Font = Theme.Ui(11f);
        _themeButton.Size = new Size(38, 28);
        _themeButton.Click += (_, _) => ToggleTheme();
        _tip.SetToolTip(_themeButton, "Переключить светлую / тёмную тему");
        _header.Controls.Add(_themeButton);

        Navigate(0);
        Resize += (_, _) => LayoutAll();
        Shown += (_, _) =>
        {
            LayoutAll();
            _shownAt = DateTime.Now;
            WarmUp();
            if (Program.TimingUiOut != null)
                _ = Task.Delay(1500).ContinueWith(_ => BeginInvoke(() => RunSolve()));
        };
        KeyDown += OnKeyDown;
    }

    /// <summary>Фоновый прогрев ядра, чтобы первый F5 не включал JIT-компиляцию.</summary>
    private static void WarmUp()
    {
        if (Environment.GetEnvironmentVariable("ASWT_NOWARM") == "1") return;
        Task.Run(() =>
        {
            try
            {
                Core.Minimizer.Run(5, new[] { 1, 2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31 });
            }
            catch
            {
                // прогрев не должен влиять на работу программы
            }
        });
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.D1) Navigate(0);
        else if (e.Control && e.KeyCode == Keys.D2) Navigate(1);
        else if (e.Control && e.KeyCode == Keys.D3) Navigate(2);
        else if (e.Control && e.KeyCode == Keys.D4) Navigate(3);
            else if (e.Control && e.KeyCode == Keys.D5) Navigate(4);
        else if (e.KeyCode == Keys.F5) RunSolve();
    }

    public void Navigate(int index)
    {
        if (index < 0 || index >= _nav.Length || index == _current) return;
        _current = index;
        for (int i = 0; i < _nav.Length; i++) _nav[i].Selected = i == index;

        Control target = index switch
        {
            0 => _inputView,
            _ => State.ExactOnly ? _exactView : _lzsView
        };
        if (target == _lzsView && (_lzsView.EnvironmentIsEmpty || State.Result == null)) _lzsView.Rebuild();
        if (target == _exactView && State.Result != null) _exactView.Rebuild();
        foreach (Control c in _content.Controls) c.Visible = c == target;
        target.Visible = true;
        _sidebar.Invalidate();
        _content.Invalidate(true);
    }

    public void SetStatus(string text)
    {
        _statusLeft.Text = text;
    }

    internal void BindDemo(Core.MinimizationResult result)
    {
        State.Result = result;
        _solveView.Bind(result);
        _inputView.ShowSolution(result);
    }

    internal void PlayDemoSteps() => _solveView.StepDemo(2);

    internal void StepDemo(int step) => _solveView.StepDemo(step);

    internal void BindBench(IEnumerable<Core.BenchRow> rows) => _benchView.SetRows(rows.ToList());

    internal void ApplyDemoFunction(int n, IEnumerable<int> minterms) => _inputView.ApplyState(n, minterms);

    internal string SmokeLzs() => _lzsView.SelfTest();

    internal void ShowLzsDemoState() => _lzsView.DemoState();

    internal void ShowLzsTipState() => _lzsView.TipForShot();

    internal void ShowLzsPulseState() => _lzsView.PulseForShot();

    internal void ShowExactFinal() => _exactView.ShowFinalForShot();

    internal void ShowLzsManual() => _lzsView.ManualDemoForShot();
    internal void HideLzsPanelForShot() => _lzsView.SetPanelVisibleForShot(false);

    internal void ShowBenchProgressDemo() => _benchView.ShowProgressDemo(209, 240, "n = 8: задача 9 из 40");

    internal void ToggleThemeForTest() => ToggleTheme();

    private System.Threading.CancellationTokenSource? _solveCts;

    public async void RunSolve()
    {
        if (_solveCts != null)
        {
            _solveCts.Cancel();
            return;
        }
        if (State.Minterms.Count == 0)
        {
            MessageBox.Show(this, "Задайте хотя бы один единичный набор функции.", "Нет данных",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _solveCts = new System.Threading.CancellationTokenSource();
        var token = _solveCts.Token;
        SetStatus("Идёт минимизация…");
        _inputView.SetBusy(true);
        try
        {
            int n = State.NVars;
            var minterms = State.Minterms.ToList();
            var mode = State.Mode;
            bool fast = State.FastMode;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var result = await Task.Run(() => Core.Minimizer.Run(n, minterms, mode,
                withGreedy: true, withExact: !fast, token: token), token);
            watch.Stop();
            if (token.IsCancellationRequested)
            {
                SetStatus("Расчёт отменён");
                return;
            }
            State.Result = result;
            _solveView.Bind(result);
            if (State.ExactOnly) _exactView.Rebuild(); else _lzsView.Rebuild();
            _inputView.ShowSolution(result);
            Navigate(1);

            if (Program.TimingUiOut != null)
            {
                double shownMs = (DateTime.Now - _shownAt).TotalMilliseconds;
                string runMode = Environment.GetEnvironmentVariable("ASWT_NOWARM") == "1" ? "cold" : "warm";
                try { File.WriteAllText(Program.TimingUiOut, $"{shownMs:F1};{watch.Elapsed.TotalMilliseconds:F2};{runMode}"); } catch { }
                Close();
                return;
            }

            if (State.LzsOnly && result.Exact is { } exL)
                SetStatus($"ЛЗС: {exL.Terms} {Imp(exL.Terms)}, {exL.Literals} {Lit(exL.Literals)}");
            else if (State.Semi || fast)
                SetStatus($"ЛЗС: {result.Greedy!.Terms} {Imp(result.Greedy.Terms)}, {result.Greedy.Literals} {Lit(result.Greedy.Literals)}");
            else if (result.Exact is { } ex)
                SetStatus($"Минимальное покрытие (точный перебор): {ex.Terms} {Imp(ex.Terms)}, {ex.Literals} {Lit(ex.Literals)}");
            else
                SetStatus("Готово (минимальное покрытие не рассчитано)");
        }
        catch (OperationCanceledException)
        {
            SetStatus("Расчёт отменён");
        }
        catch (Exception ex)
        {
            SetStatus("Ошибка");
            MessageBox.Show(this, "Не удалось выполнить минимизацию:\n" + ex.Message, "Ошибка",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _solveCts?.Dispose();
            _solveCts = null;
            _inputView.SetBusy(false);
        }
    }

    private void LayoutAll()
    {
        if (WindowState == FormWindowState.Minimized) return;

        int headerH = 80;
        int statusH = 28;
        int sideW = 232;
        var client = ClientSize;

        _header.SetBounds(0, 0, client.Width, headerH);
        _sidebar.SetBounds(0, headerH, sideW, Math.Max(0, client.Height - headerH - statusH));
        _status.SetBounds(0, Math.Max(0, client.Height - statusH), client.Width, statusH);
        _content.SetBounds(sideW, headerH,
            Math.Max(0, client.Width - sideW), Math.Max(0, client.Height - headerH - statusH));

        int y = 38;
        foreach (var item in _nav)
        {
            item.Location = new Point(12, y);
            item.Width = sideW - 24;
            y += 50;
        }

        _statusRight.Location = new Point(Math.Max(10, client.Width - _statusRight.Width - 16), 6);
        _themeButton.Location = new Point(Math.Max(10, client.Width - 198), 26);
        _header.Invalidate();
        _sidebar.Invalidate();
        _status.Invalidate();
    }

    /// <summary>Переключение светлой и тёмной темы с сохранением выбора.</summary>
    private void ToggleTheme()
    {
        var oldPalette = Theme.P;
        Theme.Toggle();
        AppSettings.Light = Theme.IsLight;
        AppSettings.Save();

        RecolorTree(this, oldPalette, Theme.P);
        _themeButton.Text = Theme.IsLight ? "☾" : "☀";
        _benchView.RefreshTheme();
        _lzsView.RefreshTheme();
        _exactView.RefreshTheme();
        SetStatus(Theme.IsLight ? "Включена светлая тема" : "Включена тёмная тема");
        Invalidate(true);
        _header.Invalidate();
        _sidebar.Invalidate();
        _status.Invalidate();
    }

    private static Color MapColor(Color color, Palette old, Palette now)
    {
        if (color.A == 0) return color;
        int v = color.ToArgb();
        if (v == old.Bg.ToArgb()) return now.Bg;
        if (v == old.BgSoft.ToArgb()) return now.BgSoft;
        if (v == old.Card.ToArgb()) return now.Card;
        if (v == old.CardHover.ToArgb()) return now.CardHover;
        if (v == old.Border.ToArgb()) return now.Border;
        if (v == old.BorderSoft.ToArgb()) return now.BorderSoft;
        if (v == old.Text.ToArgb()) return now.Text;
        if (v == old.Muted.ToArgb()) return now.Muted;
        if (v == old.Dim.ToArgb()) return now.Dim;
        if (v == old.Accent.ToArgb()) return now.Accent;
        if (v == old.AccentDeep.ToArgb()) return now.AccentDeep;
        if (v == old.Violet.ToArgb()) return now.Violet;
        if (v == old.Good.ToArgb()) return now.Good;
        if (v == old.Warn.ToArgb()) return now.Warn;
        if (v == old.Bad.ToArgb()) return now.Bad;
        if (v == old.Chip.ToArgb()) return now.Chip;
        if (v == old.Disabled.ToArgb()) return now.Disabled;
        if (v == old.Track.ToArgb()) return now.Track;
        if (v == old.NavSelected.ToArgb()) return now.NavSelected;
        if (v == old.OnAccent.ToArgb()) return now.OnAccent;
        return color;
    }

    private static void RecolorTree(Control root, Palette old, Palette now)
    {
        root.BackColor = MapColor(root.BackColor, old, now);
        root.ForeColor = MapColor(root.ForeColor, old, now);
        if (root is FlatButton fb)
        {
            fb.Fill = MapColor(fb.Fill, old, now);
            fb.HoverFill = MapColor(fb.HoverFill, old, now);
            fb.OutlineColor = MapColor(fb.OutlineColor, old, now);
        }
        if (root is PillLabel pill) pill.PillColor = MapColor(pill.PillColor, old, now);
        foreach (Control child in root.Controls) RecolorTree(child, old, now);
    }

    private void HeaderPaint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        // логотип: стилизованная матрица 3×3
        var logo = new RectangleF(26, 18, 40, 40);
        Theme.FillRoundedGradient(g, logo, 11, Theme.Accent, Theme.Violet, 45f);
        using var white = new SolidBrush(Color.FromArgb(235, 250, 255));
        for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
                if ((r + c) % 2 == 0)
                    g.FillEllipse(white, logo.X + 9 + c * 8.5f, logo.Y + 9 + r * 8.5f, 4.6f, 4.6f);
                else
                {
                    using var b = new SolidBrush(Color.FromArgb(150, 240, 250, 255));
                    g.FillEllipse(b, logo.X + 9 + c * 8.5f, logo.Y + 9 + r * 8.5f, 4.6f, 4.6f);
                }

        g.DrawString(State.ExactOnly ? "Точный поиск" : "Модель ЛЗС", Theme.Display(16f), new SolidBrush(Theme.Text), 80, 12);
        string subtitle = State.ExactOnly ? "Пошаговый точный поиск минимального покрытия"
            : State.TwoLayer ? ""
            : (State.LzsOnly || State.Semi) ? "Потактовый выбор в среде" : "Потактовый выбор в среде и минимальное покрытие";
        g.DrawString(subtitle, Theme.Ui(9f), new SolidBrush(Theme.Muted), 80, 40);

        using var line = new Pen(Theme.BorderSoft, 1f);
        g.DrawLine(line, 0, _header.Height - 1, _header.Width, _header.Height - 1);
    }

    private void SidebarPaint(object? sender, PaintEventArgs e)
    {
        using var pen = new Pen(Theme.BorderSoft, 1f);
        e.Graphics.DrawLine(pen, _sidebar.Width - 1, 0, _sidebar.Width - 1, _sidebar.Height);

        var f = Theme.Ui(7.5f, FontStyle.Bold);
        using var b = new SolidBrush(Theme.Dim);
        e.Graphics.DrawString("РАЗДЕЛЫ", f, b, 24, 14);
    }

    private void StatusPaint(object? sender, PaintEventArgs e)
    {
        using var pen = new Pen(Theme.BorderSoft, 1f);
        e.Graphics.DrawLine(pen, 0, 0, _status.Width, 0);
    }

    private static string Imp(int n) => n % 10 == 1 && n % 100 != 11 ? "импликанта" :
        n % 10 >= 2 && n % 10 <= 4 && !(n % 100 >= 10 && n % 100 <= 20) ? "импликанты" : "импликант";

    private static string Lit(int n) => n % 10 == 1 && n % 100 != 11 ? "буква" :
        n % 10 >= 2 && n % 10 <= 4 && !(n % 100 >= 10 && n % 100 <= 20) ? "буквы" : "букв";
}
