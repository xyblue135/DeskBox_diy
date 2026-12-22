using DeskBox.Models;
using DeskBox.Services;

namespace DeskBox.ViewModels;

public sealed partial class WidgetViewModel
{
    private string? _deemphasizedPathsRawCache;
    private HashSet<string> _deemphasizedPathsCache =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Live configuration for this widget. A window or cached group member can
    /// hold a <see cref="WidgetConfig"/> instance the settings graph has since
    /// replaced (external snapshot, settings-host commit); the low-key flags
    /// live in metadata, so reading the graph keeps the presentation in sync
    /// instead of resurrecting a stale instance's state.
    /// </summary>
    private WidgetConfig LiveConfig
    {
        get
        {
            AppSettings appSettings = _settingsService.Settings;
            List<WidgetConfig> widgets = appSettings.Widgets;
            for (int index = 0; index < widgets.Count; index++)
            {
                WidgetConfig candidate = widgets[index];
                if (ReferenceEquals(candidate, Config))
                {
                    return Config;
                }

                if (string.Equals(candidate.Id, Config.Id, StringComparison.Ordinal))
                {
                    return candidate;
                }
            }

            return Config;
        }
    }

    /// <summary>True when the whole widget is rendered in low-key (dimmed) mode.</summary>
    public bool IsBoxDeemphasized => WidgetDeemphasizeSettings.IsBoxDeemphasized(LiveConfig);

    /// <summary>
    /// Per-item cold palace membership. The whole-box flag is deliberately
    /// excluded here: the item menu and the ordering care about this item only.
    /// </summary>
    public bool IsPathDeemphasized(string? path) =>
        !string.IsNullOrWhiteSpace(path) &&
        DeemphasizedPaths.Contains(WidgetDeemphasizeSettings.NormalizePath(path));

    /// <summary>Opacity used to render low-key (deemphasized) items of this widget.</summary>
    public double DeemphasizedOpacity =>
        WidgetDeemphasizeSettings.GetOpacity(LiveConfig);

    /// <summary>
    /// Global opacity used to render cold-palace items (Settings → 外观).
    /// </summary>
    private double ColdPalaceOpacity
    {
        get
        {
            AppSettings appSettings = _settingsService.Settings;
            return Math.Clamp(
                appSettings.WidgetShell.ColdPalaceOpacity,
                WidgetDeemphasizeSettings.MinimumOpacity,
                WidgetDeemphasizeSettings.MaximumOpacity);
        }
    }

    /// <summary>
    /// Opacity style for a painted tile: the whole-box low-key mode dims every
    /// item with its per-widget opacity; a cold-palace item dims with the
    /// global cold-palace opacity. <paramref name="isColdPalaceItem"/> comes
    /// from the item itself so group member switches cannot evaluate another
    /// member's path set.
    /// </summary>
    public (bool IsDeemphasized, double Opacity) GetDeemphasizeStyle(
        string? path,
        bool isColdPalaceItem = false)
    {
        WidgetConfig config = LiveConfig;
        if (WidgetDeemphasizeSettings.IsBoxDeemphasized(config))
        {
            return (true, WidgetDeemphasizeSettings.GetOpacity(config));
        }

        return isColdPalaceItem || IsPathDeemphasized(path)
            ? (true, ColdPalaceOpacity)
            : (false, 1.0);
    }

    /// <summary>Paths dimmed individually in this widget (live config).</summary>
    public HashSet<string> DeemphasizedPaths
    {
        get
        {
            WidgetConfig config = LiveConfig;
            string? raw = null;
            config.Metadata?.TryGetValue(WidgetDeemphasizeSettings.PathsMetadataKey, out raw);
            if (!string.Equals(raw, _deemphasizedPathsRawCache, StringComparison.Ordinal))
            {
                _deemphasizedPathsRawCache = raw;
                _deemphasizedPathsCache =
                    WidgetDeemphasizeSettings.GetDeemphasizedPaths(config);
            }

            return _deemphasizedPathsCache;
        }
    }

    /// <summary>
    /// True when this widget carries any low-key state (whole box or single
    /// paths). Lifecycle refreshes use it to skip a full tile walk.
    /// </summary>
    public bool HasDeemphasizedItems =>
        IsBoxDeemphasized || DeemphasizedPaths.Count > 0;

    public bool IsItemDeemphasized(WidgetItem? item) =>
        item is not null && IsPathDeemphasized(item.Path);

    /// <summary>
    /// Re-applies the "cold palace" order after an item was pushed in or
    /// released: automatic sort modes re-sort, manual order keeps the user's
    /// sequence and only moves the cold block to the tail (then persists it).
    /// </summary>
    internal void ApplyColdPalaceOrdering()
    {
        SortItems();
        if (UsesStackProjection)
        {
            // A flag change can affect a saved display order without moving
            // any source items. Rebuild even if no collection event fired.
            RebuildStackDisplayItems();
        }
        else
        {
            PersistManualOrderSnapshotIfChanged();
        }
    }

    private IEnumerable<StackDisplayUnit> OrderDisplayUnits(IReadOnlyList<StackDisplayUnit> units)
    {
        var ordered = ApplySavedDisplayOrder(units);
        var paths = DeemphasizedPaths;
        // Stable partition after restoring manual positions. Keep expanded
        // stacks together and only move a stack if all its members are dim.
        return paths.Count == 0 ? ordered : ordered.OrderBy(unit =>
            unit.LooseItem is { } item
                ? IsColdPalaceItem(paths, item)
                : unit.StackGroup!.Items.All(member => IsColdPalaceItem(paths, member)));
    }

    /// <summary>
    /// Toggles one item's low-key state, persists it into
    /// <see cref="WidgetConfig.Metadata"/> and returns the new state.
    /// </summary>
    public bool ToggleItemDeemphasized(WidgetItem item)
    {
        if (item is null || string.IsNullOrWhiteSpace(item.Path))
        {
            return false;
        }

        WidgetConfig config = LiveConfig;
        bool enabled = WidgetDeemphasizeSettings.ToggleItemDeemphasized(config, item.Path);
        _settingsService.UpdateWidget(config, notifySubscribers: false);
        ApplyColdPalaceOrdering();
        return enabled;
    }

    /// <summary>Toggles the whole-widget low-key flag and returns the new state.</summary>
    public bool ToggleBoxDeemphasized()
    {
        WidgetConfig config = LiveConfig;
        bool enabled = !WidgetDeemphasizeSettings.IsBoxDeemphasized(config);
        WidgetDeemphasizeSettings.SetBoxDeemphasized(config, enabled);
        _settingsService.UpdateWidget(config, notifySubscribers: false);
        return enabled;
    }
}
