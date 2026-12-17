using System.Text;

namespace Aswt.App;

/// <summary>Простой журнал для диагностики интерфейса (пишется рядом с exe).</summary>
public static class UiLog
{
    private static readonly object Sync = new();
    private static readonly string Path = System.IO.Path.Combine(AppContext.BaseDirectory, "ui.log");

    public static void Write(string message)
    {
        try
        {
            lock (Sync)
                File.AppendAllText(Path, $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}", Encoding.UTF8);
        }
        catch { }
    }
}
