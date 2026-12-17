using System.Text.Json;

namespace Aswt.App;

/// <summary>
/// Настройки приложения. Хранятся рядом с exe (портативный режим), при ошибке записи —
/// в %APPDATA%\AswtMinimizer\settings.json.
/// </summary>
public static class AppSettings
{
    public static bool Light { get; set; }

    private static string PrimaryPath =>
        Path.Combine(AppContext.BaseDirectory, "settings.json");

    private static string FallbackPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "AswtMinimizer", "settings.json");

    public static void Load()
    {
        // переменная окружения нужна для служебных снимков экрана
        if (Environment.GetEnvironmentVariable("ASWT_LIGHT") == "1")
        {
            Light = true;
            return;
        }
        foreach (var path in new[] { PrimaryPath, FallbackPath })
        {
            try
            {
                if (!File.Exists(path)) continue;
                var doc = JsonDocument.Parse(File.ReadAllText(path));
                if (doc.RootElement.TryGetProperty("light", out var v) && v.ValueKind == JsonValueKind.True)
                {
                    Light = true;
                    return;
                }
                if (doc.RootElement.TryGetProperty("light", out v) && v.ValueKind == JsonValueKind.False)
                {
                    Light = false;
                    return;
                }
            }
            catch
            {
                // повреждённый файл настроек игнорируем
            }
        }
    }

    public static void Save()
    {
        var json = "{\"light\": " + (Light ? "true" : "false") + "}";
        try
        {
            File.WriteAllText(PrimaryPath, json);
            return;
        }
        catch
        {
            // папка с exe может быть доступна только для чтения — пробуем профиль пользователя
        }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FallbackPath)!);
            File.WriteAllText(FallbackPath, json);
        }
        catch
        {
            // настройки не сохранились — не критично
        }
    }
}
