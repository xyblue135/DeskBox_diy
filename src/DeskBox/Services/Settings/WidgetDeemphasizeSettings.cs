using System.Globalization;
using System.Text.Json;
using DeskBox.Models;

namespace DeskBox.Services;

/// <summary>
/// Per-widget "low-key" presentation state stored inside
/// <see cref="WidgetConfig.Metadata"/> (no schema change, no migration):
/// <list type="bullet">
/// <item><c>DeemphasizeBox</c>: <c>"true"</c> dims every item in the widget.</item>
/// <item><c>DeemphasizedPaths</c>: JSON string array of normalized item paths
/// dimmed individually via the item context menu.</item>
/// <item><c>DeemphasizeOpacity</c>: optional invariant-culture opacity value
/// (for example <c>"0.38"</c>) overriding the built-in
/// <see cref="DefaultOpacity"/> for this widget.</item>
/// </list>
/// The renderer only lowers opacity, so the state works on every file-surface
/// view (icons, list, stack popover, desktop/overlay) without XAML changes.
/// </summary>
public static class WidgetDeemphasizeSettings
{
    public const string BoxMetadataKey = "DeemphasizeBox";
    public const string PathsMetadataKey = "DeemphasizedPaths";
    public const string OpacityMetadataKey = "DeemphasizeOpacity";

    /// <summary>Opacity applied when a widget has no explicit override.</summary>
    public const double DefaultOpacity = 0.38;

    /// <summary>Default global opacity for cold-palace (打入冷宫) items.</summary>
    public const double DefaultColdPalaceOpacity = 0.4;

    /// <summary>Range accepted for the adjustable low-key opacity.</summary>
    public const double MinimumOpacity = 0.05;
    public const double MaximumOpacity = 0.90;

    /// <summary>
    /// Clamps the global cold-palace opacity in place and reports whether it
    /// moved, so the settings normalization pass can flag the change.
    /// </summary>
    public static bool NormalizeColdPalaceOpacity(WidgetShellSettingsSlice shell)
    {
        ArgumentNullException.ThrowIfNull(shell);
        double clamped = double.IsFinite(shell.ColdPalaceOpacity)
            ? Math.Clamp(shell.ColdPalaceOpacity, MinimumOpacity, MaximumOpacity)
            : DefaultColdPalaceOpacity;
        if (Math.Abs(shell.ColdPalaceOpacity - clamped) <= 0.0001)
        {
            return false;
        }

        shell.ColdPalaceOpacity = clamped;
        return true;
    }

    /// <summary>
    /// Resolves the opacity used to render low-key items in this widget:
    /// the stored override when valid, otherwise <see cref="DefaultOpacity"/>.
    /// </summary>
    public static double GetOpacity(WidgetConfig? config)
    {
        if (config?.Metadata is { } metadata &&
            metadata.TryGetValue(OpacityMetadataKey, out string? raw) &&
            double.TryParse(
                raw,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out double value) &&
            double.IsFinite(value))
        {
            return Math.Clamp(value, MinimumOpacity, MaximumOpacity);
        }

        return DefaultOpacity;
    }

    /// <summary>
    /// Stores the per-widget low-key opacity override. Null (or a
    /// non-finite value) removes the key so the widget follows
    /// <see cref="DefaultOpacity"/> again.
    /// </summary>
    public static void SetOpacityOverride(WidgetConfig config, double? opacity)
    {
        config.Metadata ??= [];
        if (opacity is double value && double.IsFinite(value))
        {
            double clamped = Math.Clamp(value, MinimumOpacity, MaximumOpacity);
            config.Metadata[OpacityMetadataKey] = clamped.ToString(
                "0.###",
                CultureInfo.InvariantCulture);
        }
        else
        {
            config.Metadata.Remove(OpacityMetadataKey);
        }
    }

    public static bool IsBoxDeemphasized(WidgetConfig? config)
    {
        return config?.Metadata is { } metadata &&
            metadata.TryGetValue(BoxMetadataKey, out string? value) &&
            bool.TryParse(value, out bool enabled) &&
            enabled;
    }

    public static bool IsItemDeemphasized(WidgetConfig? config, string? path)
    {
        if (config is null)
        {
            return false;
        }

        if (IsBoxDeemphasized(config))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        return GetDeemphasizedPaths(config).Contains(NormalizePath(path));
    }

    public static HashSet<string> GetDeemphasizedPaths(WidgetConfig? config)
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (config?.Metadata is null ||
            !config.Metadata.TryGetValue(PathsMetadataKey, out string? raw) ||
            string.IsNullOrWhiteSpace(raw))
        {
            return paths;
        }

        try
        {
            List<string>? decoded = JsonSerializer.Deserialize(
                raw,
                WidgetMetadataJsonContext.Default.StringList);
            if (decoded is not null)
            {
                foreach (string path in decoded)
                {
                    if (!string.IsNullOrWhiteSpace(path))
                    {
                        paths.Add(NormalizePath(path));
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Corrupt metadata must never break menu building or rendering.
        }

        return paths;
    }

    public static void SetBoxDeemphasized(WidgetConfig config, bool enabled)
    {
        config.Metadata ??= [];
        if (enabled)
        {
            config.Metadata[BoxMetadataKey] = "true";
        }
        else
        {
            config.Metadata.Remove(BoxMetadataKey);
        }
    }

    /// <summary>Toggles one item's low-key state and returns the new state.</summary>
    public static bool ToggleItemDeemphasized(WidgetConfig config, string path)
    {
        HashSet<string> paths = GetDeemphasizedPaths(config);
        string key = NormalizePath(path);
        bool enabled;
        if (paths.Remove(key))
        {
            enabled = false;
        }
        else
        {
            paths.Add(key);
            enabled = true;
        }

        StorePaths(config, paths);
        return enabled;
    }

    public static void StorePaths(WidgetConfig config, IEnumerable<string> paths)
    {
        config.Metadata ??= [];
        List<string> list = paths
            .Where(static path => !string.IsNullOrWhiteSpace(path))
            .Select(NormalizePath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(static path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (list.Count == 0)
        {
            config.Metadata.Remove(PathsMetadataKey);
        }
        else
        {
            config.Metadata[PathsMetadataKey] = JsonSerializer.Serialize(
                list,
                WidgetMetadataJsonContext.Default.StringList);
        }
    }

    public static string NormalizePath(string path)
    {
        try
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        }
        catch
        {
            return Path.TrimEndingDirectorySeparator(path);
        }
    }
}
