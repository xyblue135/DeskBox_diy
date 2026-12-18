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
/// </list>
/// The renderer only lowers opacity, so the state works on every file-surface
/// view (icons, list, stack popover, desktop/overlay) without XAML changes.
/// </summary>
public static class WidgetDeemphasizeSettings
{
    public const string BoxMetadataKey = "DeemphasizeBox";
    public const string PathsMetadataKey = "DeemphasizedPaths";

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
