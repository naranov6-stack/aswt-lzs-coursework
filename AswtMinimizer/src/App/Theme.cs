using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Aswt.App;

/// <summary>Набор цветов оформления приложения (тёмная и светлая темы).</summary>
public sealed class Palette
{
    public Color Bg { get; init; }
    public Color BgSoft { get; init; }
    public Color Card { get; init; }
    public Color CardHover { get; init; }
    public Color Border { get; init; }
    public Color BorderSoft { get; init; }
    public Color Text { get; init; }
    public Color Muted { get; init; }
    public Color Dim { get; init; }
    public Color Accent { get; init; }
    public Color AccentDeep { get; init; }
    public Color Violet { get; init; }
    public Color Good { get; init; }
    public Color Warn { get; init; }
    public Color Bad { get; init; }
    public Color Chip { get; init; }
    public Color Disabled { get; init; }
    public Color Track { get; init; }
    public Color ScrollThumb { get; init; }
    public Color ScrollThumbHover { get; init; }
    public Color NavSelected { get; init; }
    public Color OnAccent { get; init; }
    public Color CellOn { get; init; }
}

/// <summary>Оформление приложения: переключаемая палитра, шрифты, вспомогательная графика.</summary>
public static class Theme
{
    public static readonly Palette Dark = new()
    {
        Bg = Color.FromArgb(9, 13, 20),
        BgSoft = Color.FromArgb(13, 19, 28),
        Card = Color.FromArgb(17, 25, 37),
        CardHover = Color.FromArgb(23, 33, 48),
        Border = Color.FromArgb(48, 64, 86),
        BorderSoft = Color.FromArgb(34, 48, 66),
        Text = Color.FromArgb(228, 234, 243),
        Muted = Color.FromArgb(195, 205, 220),
        Dim = Color.FromArgb(170, 182, 200),
        Accent = Color.FromArgb(56, 189, 248),
        AccentDeep = Color.FromArgb(14, 116, 144),
        Violet = Color.FromArgb(167, 139, 250),
        Good = Color.FromArgb(52, 211, 153),
        Warn = Color.FromArgb(251, 191, 36),
        Bad = Color.FromArgb(248, 113, 113),
        Chip = Color.FromArgb(20, 32, 46),
        Disabled = Color.FromArgb(45, 55, 70),
        Track = Color.FromArgb(14, 22, 32),
        ScrollThumb = Color.FromArgb(90, 108, 130),
        ScrollThumbHover = Color.FromArgb(140, 160, 185),
        NavSelected = Color.FromArgb(24, 44, 62),
        OnAccent = Color.FromArgb(255, 255, 255),
        CellOn = Color.FromArgb(79, 179, 232)
    };

    public static readonly Palette Light = new()
    {
        Bg = Color.FromArgb(245, 247, 251),
        BgSoft = Color.FromArgb(234, 238, 246),
        Card = Color.FromArgb(255, 255, 255),
        CardHover = Color.FromArgb(240, 244, 250),
        Border = Color.FromArgb(196, 208, 224),
        BorderSoft = Color.FromArgb(214, 224, 238),
        Text = Color.FromArgb(27, 37, 51),
        Muted = Color.FromArgb(91, 107, 128),
        Dim = Color.FromArgb(139, 153, 172),
        Accent = Color.FromArgb(11, 111, 164),
        AccentDeep = Color.FromArgb(7, 89, 133),
        Violet = Color.FromArgb(109, 40, 217),
        Good = Color.FromArgb(4, 120, 87),
        Warn = Color.FromArgb(180, 83, 9),
        Bad = Color.FromArgb(185, 28, 28),
        Chip = Color.FromArgb(233, 239, 247),
        Disabled = Color.FromArgb(199, 210, 224),
        Track = Color.FromArgb(227, 233, 242),
        ScrollThumb = Color.FromArgb(182, 195, 212),
        ScrollThumbHover = Color.FromArgb(147, 165, 187),
        NavSelected = Color.FromArgb(220, 235, 247),
        OnAccent = Color.FromArgb(255, 255, 255),
        CellOn = Color.FromArgb(46, 134, 184)
    };

    private static Palette _palette = Dark;

    public static Palette P => _palette;
    public static bool IsLight => ReferenceEquals(_palette, Light);

    public static Color Bg => _palette.Bg;
    public static Color BgSoft => _palette.BgSoft;
    public static Color Card => _palette.Card;
    public static Color CardHover => _palette.CardHover;
    public static Color Border => _palette.Border;
    public static Color BorderSoft => _palette.BorderSoft;
    public static Color Text => _palette.Text;
    public static Color Muted => _palette.Muted;
    public static Color Dim => _palette.Dim;
    public static Color Accent => _palette.Accent;
    public static Color AccentDeep => _palette.AccentDeep;
    public static Color Violet => _palette.Violet;
    public static Color Good => _palette.Good;
    public static Color Warn => _palette.Warn;
    public static Color Bad => _palette.Bad;
    public static Color Chip => _palette.Chip;
    public static Color Disabled => _palette.Disabled;
    public static Color Track => _palette.Track;
    public static Color ScrollThumb => _palette.ScrollThumb;
    public static Color ScrollThumbHover => _palette.ScrollThumbHover;
    public static Color NavSelected => _palette.NavSelected;
    public static Color OnAccent => _palette.OnAccent;
    public static Color CellOn => _palette.CellOn;

    /// <summary>Событие смены темы: подписчики перекрашивают свои элементы.</summary>
    public static event Action? Changed;

    public static void Set(bool light)
    {
        var next = light ? Light : Dark;
        if (ReferenceEquals(_palette, next)) return;
        _palette = next;
        Changed?.Invoke();
    }

    public static void Toggle() => Set(!IsLight);

    private static readonly Dictionary<(string, float, FontStyle), Font> FontCache = new();
    private static readonly PrivateFontCollection CustomFonts = new();
    public static string UiFamily = "IBM Plex Sans";
    public static string DisplayFamily = "IBM Plex Sans SemiBold";
    public static string MonoFamily = "IBM Plex Mono";

    static Theme()
    {
        try
        {
            var dir = System.IO.Path.Combine(AppContext.BaseDirectory, "fonts");
            if (System.IO.Directory.Exists(dir))
                foreach (var f in System.IO.Directory.GetFiles(dir, "*.ttf"))
                {
                    try { CustomFonts.AddFontFile(f); } catch { }
                }
        }
        catch { }
    }

    public static Font Ui(float size, FontStyle style = FontStyle.Regular) =>
        Get(UiFamily, size, style);

    public static Font Display(float size, FontStyle style = FontStyle.Bold) =>
        Get(DisplayFamily, size, style);

    public static Font Mono(float size, FontStyle style = FontStyle.Regular) =>
        Get(MonoFamily, size, style);

    private static Font Get(string family, float size, FontStyle style)
    {
        var key = (family, size, style);
        if (FontCache.TryGetValue(key, out var f)) return f;
        try
        {
            foreach (var ff in CustomFonts.Families)
            {
                if (string.Equals(ff.Name, family, StringComparison.OrdinalIgnoreCase))
                {
                    var st = style;
                    if (!ff.IsStyleAvailable(st)) st = FontStyle.Regular;
                    f = new Font(ff, size, st, GraphicsUnit.Point);
                    FontCache[key] = f;
                    return f;
                }
            }
        }
        catch { }
        try { f = new Font(family, size, style, GraphicsUnit.Point); }
        catch { f = new Font("Segoe UI", size, style, GraphicsUnit.Point); }
        FontCache[key] = f;
        return f;
    }

    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = radius * 2;
        if (radius <= 0.5f)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void FillRounded(Graphics g, RectangleF r, float radius, Color color)
    {
        using var path = RoundedRect(r, radius);
        using var brush = new SolidBrush(color);
        g.FillPath(brush, path);
    }

    public static void DrawRounded(Graphics g, RectangleF r, float radius, Color color, float width = 1f)
    {
        using var path = RoundedRect(r, radius);
        using var pen = new Pen(color, width);
        g.DrawPath(pen, path);
    }

    public static void FillRoundedGradient(Graphics g, RectangleF r, float radius, Color c1, Color c2, float angle = 45f)
    {
        using var path = RoundedRect(r, radius);
        using var brush = new LinearGradientBrush(r, c1, c2, angle);
        g.FillPath(brush, path);
    }

    /// <summary>Мягкое свечение вокруг прямоугольника (несколько полупрозрачных обводок).</summary>
    public static void Glow(Graphics g, RectangleF r, float radius, Color color, int strength = 3)
    {
        for (int i = strength; i >= 1; i--)
        {
            int alpha = 26 / i;
            using var pen = new Pen(Color.FromArgb(alpha, color), i * 2f);
            using var path = RoundedRect(r, radius);
            g.DrawPath(pen, path);
        }
    }

    public static void DrawText(Graphics g, string text, Font font, Color color, PointF at,
        StringAlignment align = StringAlignment.Near, float width = 0)
    {
        using var brush = new SolidBrush(color);
        using var format = new StringFormat
        {
            Alignment = align,
            LineAlignment = StringAlignment.Center,
            FormatFlags = StringFormatFlags.NoWrap,
            Trimming = StringTrimming.EllipsisCharacter
        };
        var rect = new RectangleF(at.X, at.Y, width <= 0 ? 4000 : width, font.Height + 4);
        if (width > 0) g.DrawString(text, font, brush, rect, format);
        else g.DrawString(text, font, brush, at, format);
    }

    public static void TextMultiline(Graphics g, string text, Font font, Color color, RectangleF rect,
        StringAlignment align = StringAlignment.Near)
    {
        using var brush = new SolidBrush(color);
        using var format = new StringFormat
        {
            Alignment = align,
            LineAlignment = StringAlignment.Near,
            Trimming = StringTrimming.EllipsisWord
        };
        g.DrawString(text, font, brush, rect, format);
    }

    public static Color WithAlpha(Color c, int alpha) => Color.FromArgb(alpha, c);
}
