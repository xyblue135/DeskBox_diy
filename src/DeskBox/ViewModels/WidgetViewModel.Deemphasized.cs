using DeskBox.Models;
using DeskBox.Services;

namespace DeskBox.ViewModels;

public sealed partial class WidgetViewModel
{
    /// <summary>True when the whole widget is rendered in low-key (dimmed) mode.</summary>
    public bool IsBoxDeemphasized => WidgetDeemphasizeSettings.IsBoxDeemphasized(Config);

    public bool IsPathDeemphasized(string? path) =>
        WidgetDeemphasizeSettings.IsItemDeemphasized(Config, path);

    /// <summary>Opacity used to render low-key (deemphasized) items of this widget.</summary>
    public double DeemphasizedOpacity =>
        WidgetDeemphasizeSettings.GetOpacity(Config);

    public bool IsItemDeemphasized(WidgetItem? item) =>
        item is not null && IsPathDeemphasized(item.Path);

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

        bool enabled = WidgetDeemphasizeSettings.ToggleItemDeemphasized(Config, item.Path);
        _settingsService.UpdateWidget(Config, notifySubscribers: false);
        return enabled;
    }

    /// <summary>Toggles the whole-widget low-key flag and returns the new state.</summary>
    public bool ToggleBoxDeemphasized()
    {
        bool enabled = !WidgetDeemphasizeSettings.IsBoxDeemphasized(Config);
        WidgetDeemphasizeSettings.SetBoxDeemphasized(Config, enabled);
        _settingsService.UpdateWidget(Config, notifySubscribers: false);
        return enabled;
    }
}
