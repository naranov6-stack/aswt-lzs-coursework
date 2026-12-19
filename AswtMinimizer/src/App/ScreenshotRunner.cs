using System.Drawing.Imaging;
using Aswt.Core;

namespace Aswt.App;

/// <summary>
/// Служебный режим для подготовки иллюстраций к пояснительной записке:
/// последовательно открывает разделы программы и сохраняет их в PNG.
/// Запуск: AswtMinimizer.exe --shot <папка>
/// </summary>
internal static class ScreenshotRunner
{
    private static StreamWriter? _log;

    private static void Log(string message)
    {
        _log?.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {message}");
        _log?.Flush();
    }

    public static void Run(string directory, bool light = false)
    {
        Directory.CreateDirectory(directory);
        _log = new StreamWriter(Path.Combine(directory, "shot.log"), false);
        try
        {
            Log("start light=" + light);
            var form = new MainForm
            {
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-6000, 100),
                Size = new Size(1600, 1000),
                FormBorderStyle = FormBorderStyle.None
            };
            Log("form created");
            form.Show();
            Log("shown");
            Application.DoEvents();

            form.State.NVars = 4;
            form.State.Minterms = new List<int> { 1, 2, 3, 9, 10, 12, 13, 14 };
            var result = Minimizer.Run(4, form.State.Minterms, CoverMode.LiteralsFirst);
            form.State.Result = result;
            form.BindDemo(result);
            Log("demo bound");
            Application.DoEvents();

            if (light)
            {
                Save(form, Path.Combine(directory, "01_input_light.png"));
                form.Navigate(2);
                form.PlayDemoSteps();
                Application.DoEvents();
                Thread.Sleep(200);
                Save(form, Path.Combine(directory, "02_solution_light.png"));

                form.Navigate(3);
                var lightConfigs = new List<BenchConfig>
                {
                    new() { NVars = 4, Density = 0.5, Instances = 10 },
                    new() { NVars = 5, Density = 0.5, Instances = 10 },
                    new() { NVars = 6, Density = 0.5, Instances = 10 }
                };
                form.BindBench(Benchmark.Run(lightConfigs));
                Application.DoEvents();
                Thread.Sleep(200);
                Save(form, Path.Combine(directory, "03_experiment_light.png"));

                form.Navigate(3);
                Application.DoEvents();
                Save(form, Path.Combine(directory, "04_help_light.png"));

                form.Close();
                Log("done light");
                return;
            }

            Save(form, Path.Combine(directory, "01_input.png"));

            form.Navigate(2);
            form.PlayDemoSteps();
            Application.DoEvents();
            Thread.Sleep(250);
            Log("solution ready");
            Save(form, Path.Combine(directory, "02_solution.png"));

            form.Navigate(3);
            var configs = new List<BenchConfig>
            {
                new() { NVars = 3, Density = 0.5, Instances = 20 },
                new() { NVars = 4, Density = 0.5, Instances = 20 },
                new() { NVars = 5, Density = 0.5, Instances = 20 }
            };
            var benchRows = Benchmark.Run(configs, seed: 12345);
            form.BindBench(benchRows);
            WriteBenchCsv(benchRows, Path.Combine(directory, "bench_shots.csv"));
            Log("bench bound");
            Application.DoEvents();
            Thread.Sleep(250);
            Save(form, Path.Combine(directory, "03_experiment.png"));

            form.Navigate(4);
            Application.DoEvents();
            Save(form, Path.Combine(directory, "04_help.png"));

            form.Navigate(0);
            form.ApplyDemoFunction(5, new[]
            {
                0, 1, 2, 3, 5, 7, 9, 11, 13, 15, 17, 19, 21, 23, 27, 31
            });
            Application.DoEvents();
            Thread.Sleep(250);
            Save(form, Path.Combine(directory, "06_input5.png"));

            form.Navigate(2);
            form.StepDemo(4);
            Application.DoEvents();
            Thread.Sleep(250);
            Save(form, Path.Combine(directory, "05_solution_step.png"));

            form.Navigate(0);
            form.ApplyDemoFunction(2, new[] { 0, 1, 3 });
            Application.DoEvents();
            Thread.Sleep(250);
            Save(form, Path.Combine(directory, "07_input2.png"));

            form.Close();
            Log("done");
        }
        catch (Exception ex)
        {
            Log("ERROR " + ex);
        }
        finally
        {
            _log?.Dispose();
        }
    }

    /// <summary>Снимок раздела «Эксперимент» с заполненной шкалой прогресса.</summary>
    public static void RunProgress(string directory)
    {
        Directory.CreateDirectory(directory);
        var form = new MainForm
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-6000, 100),
            Size = new Size(1600, 1000),
            FormBorderStyle = FormBorderStyle.None
        };
        form.Show();
        Application.DoEvents();
        form.Navigate(3);
        form.ShowBenchProgressDemo();
        Application.DoEvents();
        Thread.Sleep(200);
        Save(form, Path.Combine(directory, "08_progress.png"));
        form.Close();
    }

    /// <summary>Проверка перекраски раздела «Эксперимент» после смены темы.</summary>
    public static void RunThemeCheck(string directory)
    {
        Directory.CreateDirectory(directory);
        var form = new MainForm
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-6000, 100),
            Size = new Size(1600, 1000),
            FormBorderStyle = FormBorderStyle.None
        };
        form.Show();
        Application.DoEvents();
        form.Navigate(3);
        form.BindBench(Benchmark.Run(new List<BenchConfig>
        {
            new() { NVars = 4, Density = 0.5, Instances = 10 },
            new() { NVars = 5, Density = 0.5, Instances = 10 },
            new() { NVars = 6, Density = 0.5, Instances = 10 }
        }));
        Application.DoEvents();
        Thread.Sleep(200);
        Save(form, Path.Combine(directory, "09_theme_before.png"));
        form.ToggleThemeForTest();
        Application.DoEvents();
        Thread.Sleep(300);
        Save(form, Path.Combine(directory, "09_theme_after.png"));
        form.Close();
    }

    /// <summary>Выгрузка замеров в CSV в том же формате, что и в тестах.</summary>
    private static void WriteBenchCsv(List<BenchRow> rows, string path)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("n;density;minterms;primes;qm_us;greedy_us;exact_us;exact_max_us;greedy_terms;exact_terms;greedy_worse_percent;instances;planned");
        foreach (var r in rows)
            sb.AppendLine(string.Join(';',
                r.NVars, r.Density.ToString("F1", inv), r.AvgMinterms.ToString("F1", inv), r.AvgPrimes.ToString("F1", inv),
                r.QmUs.ToString("F2", inv), r.GreedyUs.ToString("F2", inv), r.ExactUs.ToString("F2", inv),
                r.MaxExactUs.ToString("F2", inv), r.AvgGreedyTerms.ToString("F2", inv), r.AvgExactTerms.ToString("F2", inv),
                r.GreedyWorsePercent.ToString("F1", inv), r.Total, r.Planned));
        File.WriteAllText(path, sb.ToString(), System.Text.Encoding.UTF8);
    }

    /// <summary>Предпросмотр аппаратной канвы среды ЛЗС.</summary>
    public static void RunLzsPreview(string directory)
    {
        Directory.CreateDirectory(directory);
        var r = Core.Minimizer.Run(4, new[] { 1, 2, 3, 9, 10, 12, 13, 14 }, withExact: false);
        var env = new Core.LzsEnvironment(r.Matrix!);
        int guard = 0;
        while (env.SelectedColumn < 0 && !env.IsComplete && guard++ < 500)
            env.Step();
        if (env.Phase == Core.LzsPhase.RowSearch)
            env.Step();

        var form = new Form
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-6000, 100),
            Size = new Size(1280, 820),
            FormBorderStyle = FormBorderStyle.None,
            BackColor = Theme.Bg
        };
        var canvas = new Controls.LzsCanvas { Dock = DockStyle.Fill, Environment = env };
        canvas.PulsePhase(env.Phase != Core.LzsPhase.RowSearch, 3000);
        form.Controls.Add(canvas);
        form.Show();
        Application.DoEvents();
        Thread.Sleep(300);
        Save(form, Path.Combine(directory, "09_lzs.png"));
        form.Close();
    }

    /// <summary>Снимок среды ЛЗС для функции от пяти переменных.</summary>
    public static void RunLzsFive(string directory)
    {
        Directory.CreateDirectory(directory);
        var form = new MainForm
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-6000, 100),
            Size = new Size(1600, 1000),
            FormBorderStyle = FormBorderStyle.None
        };
        form.Show();
        form.ApplyDemoFunction(5, new[]
        {
            0, 1, 2, 3, 5, 7, 9, 11, 13, 15, 17, 19, 21, 23, 27, 31
        });
        Application.DoEvents();
        form.Navigate(1);
        Application.DoEvents();
        form.ShowLzsDemoState();
        Application.DoEvents();
        Thread.Sleep(400);
        Save(form, Path.Combine(directory, "10_lzs_view5.png"));
        form.Close();
    }

    /// <summary>Снимок экрана «Среда ЛЗС».</summary>
    public static void RunLzsView(string directory)
    {
        Directory.CreateDirectory(directory);
        var form = new MainForm
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-6000, 100),
            Size = new Size(1600, 1000),
            FormBorderStyle = FormBorderStyle.None
        };
        form.Show();
        form.ApplyDemoFunction(4, new[] { 1, 2, 3, 9, 10, 12, 13, 14 });
        Application.DoEvents();
        form.Navigate(1);
        Application.DoEvents();
        form.ShowLzsDemoState();
        Application.DoEvents();
        Thread.Sleep(400);
        Save(form, Path.Combine(directory, "10_lzs_view.png"));
        form.Close();
    }

    public static void RunLzsFocus(string directory)
    {
        Directory.CreateDirectory(directory);
        var form = new MainForm
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-6000, 100),
            Size = new Size(1600, 1000),
            FormBorderStyle = FormBorderStyle.None
        };
        form.Show();
        form.ApplyDemoFunction(4, new[] { 1, 2, 3, 9, 10, 12, 13, 14 });
        Application.DoEvents();
        form.Navigate(1);
        Application.DoEvents();
        form.HideLzsPanelForShot();
        form.ShowLzsDemoState();
        Application.DoEvents();
        Thread.Sleep(400);
        Save(form, Path.Combine(directory, "focus_view.png"));
        form.Close();
    }

    public static void RunExactView(string directory)
    {
        Directory.CreateDirectory(directory);
        var form = new MainForm
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-6000, 100),
            Size = new Size(1600, 1000),
            FormBorderStyle = FormBorderStyle.None
        };
        form.Show();
        form.ApplyDemoFunction(4, new[] { 1, 2, 3, 9, 10, 12, 13, 14 });
        Application.DoEvents();
        var result = Minimizer.Run(4, new[] { 1, 2, 3, 9, 10, 12, 13, 14 }, CoverMode.TermsFirst);
        form.BindDemo(result);
        form.Navigate(1);
        Application.DoEvents();
        Thread.Sleep(400);
        Save(form, Path.Combine(directory, "exact_view.png"));
        form.ShowExactFinal();
        Application.DoEvents();
        Thread.Sleep(250);
        Save(form, Path.Combine(directory, "exact_final.png"));
        form.Close();
    }

    public static void RunLzsManual(string directory)
    {
        Directory.CreateDirectory(directory);
        var form = new MainForm
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-6000, 100),
            Size = new Size(1600, 1000),
            FormBorderStyle = FormBorderStyle.None
        };
        form.Show();
        form.ApplyDemoFunction(4, new[] { 1, 2, 3, 9, 10, 12, 13, 14 });
        Application.DoEvents();
        form.Navigate(1);
        Application.DoEvents();
        form.ShowLzsManual();
        Application.DoEvents();
        Thread.Sleep(400);
        Save(form, Path.Combine(directory, "10_lzs_manual.png"));
        form.Close();
    }

    public static void RunLzsTip(string directory)
    {
        Directory.CreateDirectory(directory);
        var form = new MainForm
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-6000, 100),
            Size = new Size(1600, 1000),
            FormBorderStyle = FormBorderStyle.None
        };
        form.Show();
        form.ApplyDemoFunction(4, new[] { 1, 2, 3, 9, 10, 12, 13, 14 });
        Application.DoEvents();
        form.Navigate(1);
        Application.DoEvents();
        form.ShowLzsDemoState();
        Application.DoEvents();
        form.ShowLzsTipState();
        Application.DoEvents();
        Thread.Sleep(200);
        Save(form, Path.Combine(directory, "10_lzs_tip.png"));
        form.Close();
    }

    public static void RunLzsPulse(string directory)
    {
        Directory.CreateDirectory(directory);
        var form = new MainForm
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-6000, 100),
            Size = new Size(1600, 1000),
            FormBorderStyle = FormBorderStyle.None
        };
        form.Show();
        form.ApplyDemoFunction(4, new[] { 1, 2, 3, 9, 10, 12, 13, 14 });
        Application.DoEvents();
        form.Navigate(1);
        Application.DoEvents();
        form.ShowLzsDemoState();
        Application.DoEvents();
        form.ShowLzsPulseState();
        Application.DoEvents();
        Thread.Sleep(120);
        form.ShowLzsPulseState();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 500)
        {
            Application.DoEvents();
            Thread.Sleep(15);
        }
        Save(form, Path.Combine(directory, "pulse_view.png"));
        form.Close();
    }

    private static void Save(Form form, string path)
    {
        using var bmp = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
        bmp.Save(path, ImageFormat.Png);
        Log("saved " + path);
    }
}