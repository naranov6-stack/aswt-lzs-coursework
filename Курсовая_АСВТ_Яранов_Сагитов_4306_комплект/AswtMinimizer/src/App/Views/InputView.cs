using Aswt.App.Controls;
using Aswt.Core;

namespace Aswt.App.Views;

public class InputView : UserControl
{
    private readonly IAppHost _host;
    private readonly CardPanel _tableCard = new();
    private readonly CardPanel _actionCard = new();
    private readonly TruthTableCanvas _table = new();
    private readonly SegmentedControl _vars = new();
    private readonly SegmentedControl _criterion = new();
    private readonly SegmentedControl _runMode = new();
    private readonly FlatButton _solve = new();
    private readonly FlatButton _random = new();
    private readonly FlatButton _example = new();
    private readonly FlatButton _clear = new();
    private readonly FlatButton _apply = new();
    private readonly TextBox _mintermInput = new();
    private readonly Label _hint = new();
    private readonly Label _counter = new();
    private readonly Label _tableTitle = new();
    private readonly Label _varsLabel = new();
    private readonly CardPanel _previewCard = new();
    private readonly Label _sdnfTitle = new();
    private readonly Label _sdnf = new();
    private readonly KarnaughCanvas _kmap = new();
    private readonly Label _kmapTitle = new();
    private readonly SmoothScrollPanel _tableScroll = new();

    public InputView(IAppHost host)
    {
        _host = host;
        BackColor = Theme.Bg;
        DoubleBuffered = true;

        _tableCard.Padding = new Padding(20, 18, 20, 18);
        _actionCard.Padding = new Padding(20, 18, 20, 18);
        Controls.Add(_tableCard);
        Controls.Add(_actionCard);

        _tableTitle.Text = "Таблица истинности";
        _tableTitle.Font = Theme.Display(12f);
        _tableTitle.ForeColor = Theme.Text;
        _tableTitle.AutoSize = true;
        _tableCard.Controls.Add(_tableTitle);

        _counter.Font = Theme.Ui(8.5f);
        _counter.ForeColor = Theme.Dim;
        _counter.AutoSize = true;
        _tableCard.Controls.Add(_counter);

        _varsLabel.Text = "Переменных:";
        _varsLabel.Font = Theme.Ui(9f);
        _varsLabel.ForeColor = Theme.Muted;
        _varsLabel.AutoSize = true;
        _tableCard.Controls.Add(_varsLabel);

        _vars.Items = new[] { "2", "3", "4", "5", "6", "7", "8" };
        _vars.SelectedIndex = 2;
        _vars.SelectionChanged += (_, _) =>
        {
            _table.Variables = _vars.SelectedIndex + 2;
            _host.State.NVars = _table.Variables;
            SyncState();
            LayoutCard();
        };
        _tableCard.Controls.Add(_vars);

        _table.Variables = 4;
        _table.SelectionChanged += (_, _) => SyncState();
        _tableScroll.BackColor = Theme.Card;
        _tableScroll.Resize += (_, _) => LayoutTable();
        _tableCard.Controls.Add(_tableScroll);
        _tableScroll.SetContent(_table);

        _kmap.BackColor = Theme.Card;
        _tableCard.Controls.Add(_kmap);
        _kmapTitle.Text = "Карта Карно · фиолетовые группы — простые импликанты (1…5)";
        _kmapTitle.Font = Theme.Ui(10f, FontStyle.Bold);
        _kmapTitle.ForeColor = Theme.Muted;
        _kmapTitle.AutoSize = false;
        _kmapTitle.TextAlign = ContentAlignment.MiddleLeft;
        _tableCard.Controls.Add(_kmapTitle);

        _random.Text = "Случайная";
        _random.Outline = true;
        _random.Click += (_, _) => RandomFill();
        _example.Text = "Пример: ЛЗС ошибается";
        _example.Outline = true;
        _example.Click += (_, _) => LoadExample();
        _clear.Text = "Очистить";
        _clear.Outline = true;
        _clear.Click += (_, _) => { _table.SetAll(false); _mintermInput.Text = ""; SyncState(); };
        _tableCard.Controls.Add(_random);
        _tableCard.Controls.Add(_example);
        _tableCard.Controls.Add(_clear);

        _mintermInput.BackColor = Theme.BgSoft;
        _mintermInput.ForeColor = Theme.Text;
        _mintermInput.BorderStyle = BorderStyle.FixedSingle;
        _mintermInput.Font = Theme.Mono(10f);
        _mintermInput.PlaceholderText = "наборы: 1, 2, 3, 9-14";
        _tableCard.Controls.Add(_mintermInput);

        _apply.Text = "Применить";
        _apply.Outline = true;
        _apply.Click += (_, _) => ApplyMintermText();
        _tableCard.Controls.Add(_apply);

        // предпросмотр совершенной ДНФ
        _previewCard.BackColor = Theme.BgSoft;
        _previewCard.Radius = 10;
        _previewCard.Padding = new Padding(16, 12, 16, 12);
        _tableCard.Controls.Add(_previewCard);

        _sdnfTitle.Text = "Совершенная ДНФ";
        _sdnfTitle.Font = Theme.Ui(10f, FontStyle.Bold);
        _sdnfTitle.ForeColor = Theme.Dim;
        _sdnfTitle.AutoSize = true;
        _previewCard.Controls.Add(_sdnfTitle);

        _sdnf.Font = Theme.Mono(11.5f);
        _sdnf.ForeColor = Theme.Muted;
        _sdnf.AutoSize = false;
        _previewCard.Controls.Add(_sdnf);

        // правая карточка
        var title = new Label
        {
            Text = "Параметры расчёта",
            Font = Theme.Display(12f),
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(20, 18)
        };
        _actionCard.Controls.Add(title);

        var modeLabel = new Label
        {
            Text = "Критерий: буквы / импликанты",
            Font = Theme.Ui(8.5f, FontStyle.Bold),
            ForeColor = Theme.Dim,
            AutoSize = true,
            Location = new Point(20, 54)
        };
        _actionCard.Controls.Add(modeLabel);

        _criterion.Items = new[] { "По буквам", "По числу импликант" };
        _criterion.SelectedIndex = 1;
        _criterion.SelectionChanged += (_, _) =>
        {
            _host.State.Mode = _criterion.SelectedIndex == 0 ? CoverMode.LiteralsFirst : CoverMode.TermsFirst;
        };
        _actionCard.Controls.Add(_criterion);

        var runLabel = new Label
        {
            Text = "Режим расчёта",
            Font = Theme.Ui(8.5f, FontStyle.Bold),
            ForeColor = Theme.Dim,
            AutoSize = true,
            Location = new Point(20, 122)
        };
        runLabel.Visible = false;
        _actionCard.Controls.Add(runLabel);

        _runMode.Items = new[] { "Потактовый выбор", "Минимальное покрытие" };
        _runMode.Visible = false;
        _runMode.SelectedIndex = 1;
        _runMode.SelectionChanged += (_, _) => _host.State.FastMode = _runMode.SelectedIndex == 0;
        _actionCard.Controls.Add(_runMode);

        _solve.Text = "Минимизировать";
        _solve.Font = Theme.Ui(10.5f, FontStyle.Bold);
        _solve.Height = 46;
        _solve.Click += (_, _) => _host.RunSolve();
        _actionCard.Controls.Add(_solve);

        _hint.Text = "Выберите единичные наборы функции и нажмите «Минимизировать».\n" +
                     "Программа построит сокращённую ДНФ, импликантную матрицу и найдёт минимальное покрытие.\n" +
                     "Критерий: «По буквам» — минимум букв; «По числу импликант» — минимум импликант.\n" +
                     "X1 — младший разряд.";
        if (_host.State.ExactOnly)
            _hint.Text = "Выберите единичные наборы функции и нажмите «Минимизировать».\n" +
                         "Программа построит сокращённую ДНФ, импликантную матрицу и выполнит точный поиск покрытия.\n" +
                         "Критерий: «По буквам» — минимум букв; «По числу импликант» — минимум импликант.\n" +
                         "X1 — младший разряд.";
        _hint.Font = Theme.Ui(8.5f);
        _hint.ForeColor = Theme.Dim;
        _actionCard.Controls.Add(_hint);

        var hot = new Label
        {
            Text = "Горячие клавиши\nF5 — запуск расчёта\nCtrl+1…2 — разделы",
            Font = Theme.Ui(8.5f),
            ForeColor = Theme.Dim,
            AutoSize = true
        };
        _actionCard.Controls.Add(hot);
        _hotKeys = hot;

        Load += (_, _) =>
        {
            _table.SetMinterms(_host.State.Minterms);
            SyncState();
        };
        Resize += (_, _) => LayoutAll();
    }

    private readonly Label _hotKeys;

    /// <summary>Загрузить функцию извне (демонстрация, снимки экрана).</summary>
    public void ApplyState(int n, IEnumerable<int> minterms)
    {
        _vars.SelectedIndex = Math.Clamp(n, 2, 8) - 2;
        _table.Variables = Math.Clamp(n, 2, 8);
        _table.SetMinterms(minterms);
        _host.State.NVars = _table.Variables;
        SyncState();
        LayoutAll();
    }

    public void SetBusy(bool busy)
    {
        _solve.Enabled = true;
        _solve.Text = busy ? "Отмена" : "Минимизировать";
        UseWaitCursor = false;
    }

    private void SyncState()
    {
        _host.State.Minterms = _table.SelectedMinterms.OrderBy(x => x).ToList();
        _host.State.Result = null;
        _host.SetStatus("Готово");
        _mintermInput.Text = string.Join(", ", _host.State.Minterms);
        _counter.Text = $"наборов: {_host.State.Minterms.Count} из {(1 << _table.Variables)}";
        _counter.Location = new Point(_tableTitle.Right + 12, _tableTitle.Top + 4);

        int n = _table.Variables;
        if (_host.State.Minterms.Count == 0)
        {
            _sdnf.Text = "функция не задана";
            _kmap.SetFunction(n, Array.Empty<int>());
            _kmap.SetSolution(Array.Empty<Implicant>());
            return;
        }
        var formula = Core.Minimizer.BuildDnf(n, _host.State.Minterms.Select(m => (m, (1 << n) - 1)));
        _sdnf.Text = formula.Length > 900 ? formula[..900] + " …" : formula;
        _kmap.SetFunction(n, _host.State.Minterms);
        _kmap.SetSolution(Array.Empty<Implicant>());
    }

    /// <summary>Показать на карте Карно найденное минимальное покрытие.</summary>
    public void ShowSolution(MinimizationResult result)
    {
        _kmap.SetFunction(result.NVars, result.Minterms);
        var chosen = result.Exact?.Rows ?? result.Greedy?.Rows ?? new List<int>();
        _kmap.SetSolution(chosen.Select(i => result.Primes[i]));
    }

    private void RandomFill()
    {
        var rng = new Random();
        var list = new List<int>();
        int total = 1 << _table.Variables;
        for (int i = 0; i < total; i++)
            if (rng.NextDouble() < 0.5) list.Add(i);
        if (list.Count == 0) list.Add(0);
        if (list.Count == total) list.RemoveAt(0);
        _table.SetMinterms(list);
        SyncState();
    }

    private void LoadExample()
    {
        _vars.SelectedIndex = 2;
        _table.Variables = 4;
        _host.State.NVars = 4;
        _table.SetMinterms(new[] { 1, 2, 3, 9, 10, 12, 13, 14 });
        _mintermInput.Text = "1, 2, 3, 9, 10, 12, 13, 14";
        SyncState();
    }

    private void ApplyMintermText()
    {
        int limit = 1 << _table.Variables;
        var set = new HashSet<int>();
        var bad = new List<string>();
        foreach (var part in _mintermInput.Text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var token = part.Trim();
            bool badToken = false;
            if (token.Contains('-'))
            {
                var bounds = token.Split('-');
                if (bounds.Length == 2 && int.TryParse(bounds[0], out int a) && int.TryParse(bounds[1], out int b))
                {
                    for (int i = Math.Min(a, b); i <= Math.Max(a, b); i++)
                    {
                        if (i >= 0 && i < limit) set.Add(i);
                        else badToken = true;
                    }
                }
                else badToken = true;
            }
            else if (int.TryParse(token, out int v))
            {
                if (v >= 0 && v < limit) set.Add(v);
                else badToken = true;
            }
            else badToken = true;
            if (badToken) bad.Add(token);
        }
        if (bad.Count > 0)
            MessageBox.Show("Пропущены неверные или выходящие за диапазон значения: " + string.Join(", ", bad),
                "Проверьте наборы", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        _table.SetMinterms(set);
        SyncState();
    }

    private void LayoutTable()
    {
        if (_tableScroll.ClientSize.Width < 50) return;
        int contentHeight = Math.Max(_tableScroll.ViewportHeight, _table.PreferredHeight);
        int barSpace = _table.PreferredHeight > _tableScroll.ViewportHeight ? 12 : 0;
        int width = Math.Max(200, _tableScroll.ClientSize.Width - barSpace - 2);
        _tableScroll.SetContentSize(width, contentHeight);
    }

    private void LayoutCard()
    {
        LayoutAll();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutAll();
    }

    private void LayoutAll()
    {
        if (Width < 50 || Height < 50) return;
        int pad = 18;
        int rightW = Math.Min(340, Math.Max(300, Width / 4));
        int leftW = Width - rightW - pad * 3;

        _tableCard.SetBounds(pad, pad, leftW, Height - pad * 2);
        _actionCard.SetBounds(pad * 2 + leftW, pad, rightW, Height - pad * 2);

        int w = _tableCard.Width - _tableCard.Padding.Horizontal;
        int x0 = _tableCard.Padding.Left;
        int y0 = _tableCard.Padding.Top;

        _tableTitle.Location = new Point(x0, y0);
        _counter.Location = new Point(x0 + _tableTitle.Width + 12, y0 + 4);

        _varsLabel.Location = new Point(x0, y0 + 40);
        _vars.SetBounds(x0 + 100, y0 + 34, 250, 34);
        _vars.Items = new[] { "2", "3", "4", "5", "6", "7", "8" };
        _vars.Height = 34;

        int buttonsY = _tableCard.Height - _tableCard.Padding.Bottom - 40;
        _random.SetBounds(x0, buttonsY, 120, 34);
        _example.SetBounds(x0 + 128, buttonsY, 150, 34);
        _clear.SetBounds(x0 + 286, buttonsY, 100, 34);
        _apply.SetBounds(_tableCard.Width - _tableCard.Padding.Right - 110, buttonsY, 110, 34);
        _mintermInput.SetBounds(x0 + 394, buttonsY + 3, Math.Max(120, _apply.Left - x0 - 404), 28);

        int tableTop = y0 + 78;
        int tableBottom = buttonsY - 16;
        int totalH = Math.Max(220, tableBottom - tableTop);
        int previewH = _table.Variables <= 4 ? 112 : 92;
        int previewTop = tableBottom - previewH;

        // одна таблица истинности; карта Карно убрана
        int areaTop = tableTop;
        int areaH = Math.Max(120, previewTop - 10 - areaTop);
        int nv = _table.Variables;
        int total = 1 << nv;
        int cols = total <= 2 ? 2 : (total <= 4 ? 2 : (total <= 16 ? 4 : (total <= 64 ? 8 : 16)));
        int rows = Math.Max(1, total / cols);
        float rawH = (areaH - 40) / rows - 6;
        _table.CellHeightOverride = (int)Math.Clamp(rawH, 29, rows <= 2 ? 220 : 160);
        _tableScroll.SetBounds(x0, areaTop, w, areaH);
        _kmap.Visible = false;
        _kmapTitle.Visible = false;
        int previewW = w;
        LayoutTable();

        _previewCard.SetBounds(x0, previewTop, previewW, previewH);
        _sdnfTitle.Location = new Point(16, 8);
        _sdnf.SetBounds(16, 28, Math.Max(60, _previewCard.Width - 32), Math.Max(30, previewH - 38));

        // правая колонка
        int px = _actionCard.Padding.Left;
        int pw = _actionCard.Width - _actionCard.Padding.Horizontal;
        _tableTitle.Parent?.Invalidate();

        _criterion.SetBounds(px, 78, pw, 36);
        _runMode.SetBounds(px, 146, pw, 36);
        _solve.SetBounds(px, 142, pw, 46);
        _hint.SetBounds(px, 204, pw, 140);
        _hotKeys.Location = new Point(px, _actionCard.Height - 86);
    }
}
