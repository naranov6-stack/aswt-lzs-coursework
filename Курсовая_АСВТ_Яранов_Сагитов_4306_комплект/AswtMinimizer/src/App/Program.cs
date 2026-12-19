using Aswt.App.Views;

namespace Aswt.App;

public sealed class AppState
{
    public int NVars { get; set; } = 4;
    public List<int> Minterms { get; set; } = new() { 1, 2, 3, 9, 10, 12, 13, 14 };
    public Core.CoverMode Mode { get; set; } = Core.CoverMode.TermsFirst;

    /// <summary>Быстрый режим: точный перебор не выполняется, ответ — жадное покрытие.</summary>
    public bool FastMode { get; set; }

    /// <summary>Отдельная сборка «только ЛЗС»: без сравнения, с минимальным покрытием.</summary>
    public bool LzsOnly { get; set; }

    /// <summary>Отдельная сборка с пошаговым точным поиском вместо среды ЛЗС.</summary>
    public bool ExactOnly { get; set; }

    /// <summary>Полуфинальная сборка: среда ЛЗС, но без сравнения с минимумом.</summary>
    public bool Semi { get; set; }

    /// <summary>Вариант с двумя слоями элементов (верхний Cв и нижний Cн).</summary>
    public bool TwoLayer { get; set; }
    public Core.MinimizationResult? Result { get; set; }
}

public interface IAppHost
{
    AppState State { get; }
    void Navigate(int index);
    void SetStatus(string text);
    void RunSolve();
}

internal static class Program
{
    /// <summary>Файл для замера «показ окна → первый результат» (служебный режим).</summary>
    public static string? TimingUiOut = Environment.GetEnvironmentVariable("ASWT_TIMING_UI");

    /// <summary>Служебный замер: холодный и прогретый первый расчёт.</summary>
    private static void RunTiming(string path)
    {
        var all = System.Diagnostics.Stopwatch.StartNew();
        var set = new[] { 1, 2, 3, 5, 7, 11, 13, 17, 19, 23, 29, 31 };
        bool warm = Environment.GetEnvironmentVariable("ASWT_NOWARM") != "1";
        if (warm) Core.Minimizer.Run(5, set);
        var solve = System.Diagnostics.Stopwatch.StartNew();
        Core.Minimizer.Run(5, set);
        solve.Stop();
        all.Stop();
        File.WriteAllText(path,
            $"{all.Elapsed.TotalMilliseconds:F1};{solve.Elapsed.TotalMilliseconds:F2};{(warm ? "warm" : "cold")}");
    }

    [STAThread]
    private static void Main(string[] args)
    {
        try
        {
            if (args.Length >= 2 && args[0] == "--timing")
            {
                RunTiming(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--timing-ui")
            {
                Environment.SetEnvironmentVariable("ASWT_TIMING_UI", args[1]);
                TimingUiOut = args[1];
            }

            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args.Length >= 2 && args[0] == "--shot")
            {
                ScreenshotRunner.Run(args[1], light: false);
                return;
            }
            if (args.Length >= 2 && args[0] == "--shot-lzsview")
            {
                ScreenshotRunner.RunLzsView(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--shot-lzs5")
            {
                ScreenshotRunner.RunLzsFive(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--shot-exactview")
            {
                ScreenshotRunner.RunExactView(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--shot-lzs")
            {
                ScreenshotRunner.RunLzsPreview(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--shot-lzs-manual")
            {
                ScreenshotRunner.RunLzsManual(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--shot-lzs-tip")
            {
                ScreenshotRunner.RunLzsTip(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--shot-lzs-pulse")
            {
                ScreenshotRunner.RunLzsPulse(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--shot-lzs-focus")
            {
                ScreenshotRunner.RunLzsFocus(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--shot-theme")
            {
                ScreenshotRunner.RunThemeCheck(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--shot-progress")
            {
                ScreenshotRunner.RunProgress(args[1]);
                return;
            }
            if (args.Length >= 2 && args[0] == "--shot-light")
            {
                Environment.SetEnvironmentVariable("ASWT_LIGHT", "1");
                ScreenshotRunner.Run(args[1], light: true);
                return;
            }
            if (args.Length >= 2 && args[0] == "--smoke")
            {
                var f = new MainForm { StartPosition = FormStartPosition.Manual, Location = new Point(-6000, 100), Size = new Size(1600, 1000), FormBorderStyle = FormBorderStyle.None };
                f.Show();
                f.ApplyDemoFunction(4, new[] { 1, 2, 3, 9, 10, 12, 13, 14 });
                Application.DoEvents();
                File.WriteAllText(args[1], f.SmokeLzs());
                f.Close();
                return;
            }
            if (args.Length >= 2 && args[0] == "--probe")
            {
                File.WriteAllText(args[1], "probe ok " + Environment.Version);
                return;
            }

            Application.Run(new MainForm());
        }
        catch (Exception ex)
        {
            try
            {
                File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "crash.log"), ex.ToString());
            }
            catch { }
            throw;
        }
    }
}
