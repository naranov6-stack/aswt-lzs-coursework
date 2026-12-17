using System.Text;
using Aswt.App.Controls;
using Aswt.Core;

namespace Aswt.App.Views;

public class BenchView : UserControl
{
    private readonly IAppHost _host;
    private readonly CardPanel _cardParams = new();
    private readonly CardPanel _cardChart = new();
    private readonly CardPanel _cardTable = new();
    private readonly SegmentedControl _maxVars = new();
    private readonly SegmentedControl _instances = new();
    private readonly FlatButton _run = new();
    private readonly FlatButton _export = new();
    private readonly ChartCanvas _chart = new();
    private readonly DataGridView _grid = new();
    private readonly Label _status = new();
    private readonly Label _method = new();
    private readonly ProgressBarView _progress = new();
    private readonly Label _title = new();
    private List<BenchRow> _rows = new();

    public BenchView(IAppHost host)
    {
        _host = host;
        BackColor = Theme.Bg;
        DoubleBuffered = true;

        foreach (var c in new[] { _cardParams, _cardChart, _cardTable })
        {
            c.Padding = new Padding(18, 14, 18, 14);
            Controls.Add(c);
        }

        _title.Text = "Эксперимент";
        _title.Font = Theme.Display(11.5f);
        _title.ForeColor = Theme.Text;
        _title.AutoSize = true;
        _cardParams.Controls.Add(_title);

        AddCaption(_cardParams, "Переменных (до)", 46);
        _maxVars.Items = new[] { "4", "5", "6", "7", "8" };
        _maxVars.SelectedIndex = 4;
        _cardParams.Controls.Add(_maxVars);

        AddCaption(_cardParams, "Задач на точку", 120);
        _instances.Items = new[] { "10", "20", "40" };
        _instances.SelectedIndex = 1;
        _cardParams.Controls.Add(_instances);

        _run.Text = "Запустить";
        _run.Click += async (_, _) =>
        {
            if (_running)
            {
                _cts?.Cancel();
                _run.Enabled = false;
                return;
            }
            await RunAsync();
        };
        _cardParams.Controls.Add(_run);

        _export.Text = "Экспорт CSV";
        _export.Outline = true;
        _export.Click += (_, _) => ExportCsv();
        _cardParams.Controls.Add(_export);

        _status.Text = "Сравниваются три алгоритма: построение сокращённой ДНФ,\n" +
                       "покрытие, выбранное в ЛЗС, и поиск минимального покрытия.";
        _progress.BackColor = Color.Transparent;
        _progress.Visible = false;
        _cardParams.Controls.Add(_progress);

        _status.Font = Theme.Ui(8.5f);
        _status.ForeColor = Theme.Dim;
        _cardParams.Controls.Add(_status);

        _method.Text = "Методика\nДля каждого n генерируются случайные функции с плотностью 0,5.\n" +
                       "Замеряется время построения сокращённой ДНФ, покрытия в ЛЗС " +
                       "и поиска минимального покрытия, а также сравнивается число букв.\n\n" +
                       "Логарифмическая шкала времени позволяет увидеть разницу в порядке величин.";
        _method.Font = Theme.Ui(8.5f);
        _method.ForeColor = Theme.Dim;
        _cardParams.Controls.Add(_method);

        var chartTitle = new Label
        {
            Text = "Время работы",
            Font = Theme.Display(11.5f),
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(18, 14)
        };
        _cardChart.Controls.Add(chartTitle);
        _chart.LogScale = true;
        _chart.YUnit = "мкс";
        _cardChart.Controls.Add(_chart);

        var tableTitle = new Label
        {
            Text = "Результаты",
            Font = Theme.Display(11.5f),
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(18, 10)
        };
        _cardTable.Controls.Add(tableTitle);
        ConfigureGrid();
        _cardTable.Controls.Add(_grid);

        Resize += (_, _) => LayoutAll();
    }

    private static void AddCaption(CardPanel card, string text, int y)
    {
        card.Controls.Add(new Label
        {
            Text = text,
            Font = Theme.Ui(8.5f, FontStyle.Bold),
            ForeColor = Theme.Dim,
            AutoSize = true,
            Location = new Point(18, y)
        });
    }

    /// <summary>Перекрасить таблицу и график после смены темы.</summary>
    public void RefreshTheme()
    {
        ApplyGridTheme();
        _chart.BackColor = Theme.Card;
        if (_rows.Count > 0) SetRows(_rows);
        Invalidate(true);
    }

    /// <summary>Применяет цвета текущей темы к таблице результатов.</summary>
    private void ApplyGridTheme()
    {
        _grid.BackgroundColor = Theme.Card;
        _grid.GridColor = Theme.BorderSoft;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.BgSoft;
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
        _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.BgSoft;
        _grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.Muted;
        _grid.DefaultCellStyle.BackColor = Theme.Card;
        _grid.DefaultCellStyle.ForeColor = Theme.Text;
        _grid.DefaultCellStyle.SelectionBackColor = Blend(Theme.Accent, Theme.Card, 0.20);
        _grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
        _grid.Invalidate();
    }

    /// <summary>Непрозрачное смешение цветов: GDI не поддерживает альфа-канал в кистях.</summary>
    private static Color Blend(Color fg, Color bg, double alpha) => Color.FromArgb(
        (int)(fg.R * alpha + bg.R * (1 - alpha)),
        (int)(fg.G * alpha + bg.G * (1 - alpha)),
        (int)(fg.B * alpha + bg.B * (1 - alpha)));

    private void ConfigureGrid()
    {
        // двойная буферизация убирает «призрачные» цифры при перерисовке
        typeof(DataGridView)
            .GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?
            .SetValue(_grid, true);
        typeof(DataGridView)
            .GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?
            .SetValue(_grid, true);
        _grid.BackgroundColor = Theme.Card;
        _grid.GridColor = Theme.BorderSoft;
        _grid.BorderStyle = BorderStyle.None;
        _grid.EnableHeadersVisualStyles = false;
        _grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.BgSoft;
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
        _grid.ColumnHeadersDefaultCellStyle.Font = Theme.Ui(8.5f, FontStyle.Bold);
        _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.BgSoft;
        _grid.ColumnHeadersHeight = 34;
        _grid.RowHeadersVisible = false;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.ReadOnly = true;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.DefaultCellStyle.BackColor = Theme.Card;
        _grid.DefaultCellStyle.ForeColor = Theme.Text;
        _grid.DefaultCellStyle.SelectionBackColor = Blend(Theme.Accent, Theme.Card, 0.20);
        _grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
        _grid.DefaultCellStyle.Font = Theme.Mono(9f);
        _grid.RowTemplate.Height = 28;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.ScrollBars = ScrollBars.None;

        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "n", FillWeight = 8 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "наборов", FillWeight = 12 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "импликант", FillWeight = 12 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Квайн, мкс", FillWeight = 16 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ЛЗС, мкс", FillWeight = 16 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "мин. покрытие, мкс", FillWeight = 16 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "хуже, %", FillWeight = 12 });
    }

    private CancellationTokenSource? _cts;
    private bool _running;

    public async Task RunAsync()
    {
        if (_running) return;
        _running = true;
        _cts = new CancellationTokenSource();
        _run.Text = "Отмена";
        _export.Enabled = false;
        _progress.Value = 0;
        _progress.Maximum = 1;
        _progress.Caption = "подготовка…";
        _progress.Visible = true;
        _host.SetStatus("Эксперимент: идёт замер производительности…");
        try
        {
            int maxN = _maxVars.SelectedIndex + 4;
            int instances = new[] { 10, 20, 40 }[_instances.SelectedIndex];
            var configs = new List<BenchConfig>();
            for (int n = 3; n <= maxN; n++)
                configs.Add(new BenchConfig { NVars = n, Density = 0.5, Instances = instances });

            var token = _cts.Token;
            var progress = new Progress<BenchProgress>(p =>
            {
                _progress.Maximum = p.Total;
                _progress.Value = p.Done;
                _progress.Caption = p.Text;
                _host.SetStatus($"Эксперимент: {p.Done} из {p.Total} · {p.Text}");
            });

            var rows = await Task.Run(() => Benchmark.Run(configs, 12345, progress, token), token);
            SetRows(rows);
            _host.SetStatus($"Эксперимент завершён: {rows.Count} точек");
        }
        catch (OperationCanceledException)
        {
            _status.Text = "Эксперимент отменён.";
            _host.SetStatus("Эксперимент отменён");
        }
        catch (Exception ex)
        {
            _host.SetStatus("Ошибка эксперимента");
            MessageBox.Show("Ошибка: " + ex.Message);
        }
        finally
        {
            _running = false;
            _cts?.Dispose();
            _cts = null;
            _run.Enabled = true;
            _run.Text = "Запустить";
            _export.Enabled = true;
            _progress.Visible = false;
        }
    }

    /// <summary>Демонстрация шкалы для снимков экрана.</summary>
    public void ShowProgressDemo(int value, int max, string caption)
    {
        _progress.Maximum = max;
        _progress.Value = value;
        _progress.Caption = caption;
        _progress.Visible = true;
    }

    public void SetRows(List<BenchRow> rows)
    {
        _rows = rows;
        _grid.Rows.Clear();
        foreach (var r in rows)
        {
            _grid.Rows.Add(
                r.NVars,
                r.AvgMinterms.ToString("F0"),
                r.AvgPrimes.ToString("F0"),
                r.QmUs.ToString("F1"),
                r.GreedyUs.ToString("F1"),
                r.ExactUs.ToString("F1"),
                r.GreedyWorsePercent.ToString("F0"));
        }

        _grid.ClearSelection();
        _grid.CurrentCell = null;

        _chart.Labels = rows.Select(r => r.NVars.ToString()).ToArray();
        _chart.SetData(new[]
        {
            new ChartSeries { Name = "ЛЗС", Color = Theme.Warn, Values = rows.Select(r => r.GreedyUs).ToArray() },
            new ChartSeries { Name = "поиск минимума", Color = Theme.Good, Values = rows.Select(r => r.ExactUs).ToArray() },
            new ChartSeries { Name = "Квайн — Мак-Класки", Color = Theme.Accent, Values = rows.Select(r => r.QmUs).ToArray(), Dashed = true }
        });

        bool anyWorse = rows.Any(r => r.GreedyWorsePercent > 0);
        _status.Text = anyWorse
            ? "Среда ЛЗС не всегда даёт минимальную ДНФ — расхождение показано в последнем столбце."
            : "Запустите эксперимент, чтобы сравнить время и качество алгоритмов.";
    }

    private void ExportCsv()
    {
        if (_rows.Count == 0)
        {
            MessageBox.Show("Сначала выполните эксперимент.");
            return;
        }
        using var dialog = new SaveFileDialog
        {
            Filter = "CSV (*.csv)|*.csv",
            FileName = "benchmark.csv"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        var sb = new StringBuilder();
        sb.AppendLine("n;minterms;primes;qm_us;greedy_us;exact_us;greedy_terms;exact_terms;greedy_worse_percent");
        foreach (var r in _rows)
            sb.AppendLine(string.Join(';', r.NVars, r.AvgMinterms.ToString("F1"), r.AvgPrimes.ToString("F1"),
                r.QmUs.ToString("F2"), r.GreedyUs.ToString("F2"), r.ExactUs.ToString("F2"),
                r.AvgGreedyTerms.ToString("F2"), r.AvgExactTerms.ToString("F2"), r.GreedyWorsePercent.ToString("F1")));
        File.WriteAllText(dialog.FileName, sb.ToString(), Encoding.UTF8);
        _host.SetStatus("Сохранено: " + dialog.FileName);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutAll();
    }

    private void LayoutAll()
    {
        if (Width < 100 || Height < 100) return;
        int pad = 18, gap = 14;
        int leftW = Math.Min(330, Math.Max(290, Width / 4));
        int rightW = Width - leftW - pad * 3;

        _cardParams.SetBounds(pad, pad, leftW, Height - pad * 2);

        int chartH = Math.Max(180, (Height - pad * 2 - gap) / 2);
        _cardChart.SetBounds(pad * 2 + leftW, pad, rightW, chartH);
        _cardTable.SetBounds(pad * 2 + leftW, pad + chartH + gap, rightW,
            Height - pad * 2 - chartH - gap);

        int x = _cardParams.Padding.Left;
        int w = _cardParams.Width - _cardParams.Padding.Horizontal;
        _maxVars.SetBounds(x, 74, w, 34);
        _instances.SetBounds(x, 148, w, 34);
        _run.SetBounds(x, 200, w, 42);
        _export.SetBounds(x, 250, w, 36);
        _progress.SetBounds(x, 296, w, 38);
        _status.SetBounds(x, 340, w, 76);
        _method.SetBounds(x, 424, w, _cardParams.Height - 440);

        _chart.SetBounds(_cardChart.Padding.Left - 6, 40,
            _cardChart.Width - _cardChart.Padding.Horizontal + 12,
            _cardChart.Height - 52);

        _grid.SetBounds(_cardTable.Padding.Left - 4, 34,
            _cardTable.Width - _cardTable.Padding.Horizontal + 8,
            _cardTable.Height - 44);
    }
}
