using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace CloudmoreEMH.Services;

public static class ThemeManager
{
    public const string DefaultAccent = "#2F6FE4";
    public const string DefaultCountdown = "#D97706";

    public static event EventHandler? AccentChanged;

    public static Color CurrentColor { get; private set; } = Parse(DefaultAccent);
    public static string CurrentHex => ToHex(CurrentColor);

    public static bool IsValidColor(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var text = value.Trim();
        if (!text.StartsWith('#')) text = "#" + text;
        return text.Length == 7 && text.Skip(1).All(Uri.IsHexDigit);
    }

    public static Color Parse(string? value)
    {
        if (!IsValidColor(value)) value = DefaultAccent;
        var text = value!.Trim().TrimStart('#');
        return Color.FromArgb(255,
            Convert.ToByte(text[..2], 16),
            Convert.ToByte(text[2..4], 16),
            Convert.ToByte(text[4..6], 16));
    }

    public static string ToHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    public static Color GetReadableForeground(Color background)
    {
        var luminance = (0.299 * background.R + 0.587 * background.G + 0.114 * background.B) / 255.0;
        return luminance > 0.62 ? Color.FromArgb(255, 21, 31, 46) : Colors.White;
    }

    public static void Apply(string? accentColor)
    {
        var color = Parse(accentColor);
        CurrentColor = color;
        var resources = Application.Current.Resources;
        SetBrush(resources, "AppAccentBrush", color);
        SetBrush(resources, "AppAccentSoftBrush", Color.FromArgb(34, color.R, color.G, color.B));
        SetBrush(resources, "AppAccentMidBrush", Color.FromArgb(88, color.R, color.G, color.B));
        SetBrush(resources, "AppAccentDarkBrush", Color.FromArgb(255,
            (byte)(color.R * 0.72), (byte)(color.G * 0.72), (byte)(color.B * 0.72)));
        SetBrush(resources, "AppAccentForegroundBrush", GetReadableForeground(color));
        var foreground = GetReadableForeground(color);
        SetBrush(resources, "AccentFillColorDefaultBrush", color);
        SetBrush(resources, "AccentFillColorSecondaryBrush", Color.FromArgb(230, color.R, color.G, color.B));
        SetBrush(resources, "AccentFillColorTertiaryBrush", Color.FromArgb(204, color.R, color.G, color.B));
        SetBrush(resources, "AccentFillColorDisabledBrush", Color.FromArgb(102, color.R, color.G, color.B));
        SetBrush(resources, "TextOnAccentFillColorPrimaryBrush", foreground);
        SetBrush(resources, "TextOnAccentFillColorSecondaryBrush", Color.FromArgb(230, foreground.R, foreground.G, foreground.B));
        SetBrush(resources, "TextOnAccentFillColorDisabledBrush", Color.FromArgb(128, foreground.R, foreground.G, foreground.B));
        SetBrush(resources, "AccentTextFillColorPrimaryBrush", color);
        SetBrush(resources, "AccentTextFillColorSecondaryBrush", color);
        SetBrush(resources, "AccentTextFillColorTertiaryBrush", color);
        SetBrush(resources, "SystemControlHighlightAccentBrush", color);
        SetBrush(resources, "SystemControlBackgroundAccentBrush", color);
        SetBrush(resources, "SystemControlForegroundAccentBrush", color);
        SetColor(resources, "SystemAccentColor", color);
        SetColor(resources, "SystemAccentColorLight1", Lighten(color, 0.18));
        SetColor(resources, "SystemAccentColorLight2", Lighten(color, 0.34));
        SetColor(resources, "SystemAccentColorLight3", Lighten(color, 0.50));
        SetColor(resources, "SystemAccentColorDark1", Darken(color, 0.18));
        SetColor(resources, "SystemAccentColorDark2", Darken(color, 0.34));
        SetColor(resources, "SystemAccentColorDark3", Darken(color, 0.50));
        AccentChanged?.Invoke(null, EventArgs.Empty);
    }

    private static void SetBrush(ResourceDictionary resources, string key, Color color)
    {
        if (resources.TryGetValue(key, out var value) && value is SolidColorBrush brush)
        {
            brush.Color = color;
            return;
        }
        resources[key] = new SolidColorBrush(color);
    }

    private static void SetColor(ResourceDictionary resources, string key, Color color) =>
        resources[key] = color;

    private static Color Lighten(Color color, double amount)
    {
        byte Mix(byte value) => (byte)Math.Clamp(value + (255 - value) * amount, 0, 255);
        return Color.FromArgb(255, Mix(color.R), Mix(color.G), Mix(color.B));
    }

    private static Color Darken(Color color, double amount)
    {
        byte Mix(byte value) => (byte)Math.Clamp(value * (1 - amount), 0, 255);
        return Color.FromArgb(255, Mix(color.R), Mix(color.G), Mix(color.B));
    }
}
