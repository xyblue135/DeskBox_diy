using DeskBox.Services;

namespace DeskBox.Controls.WidgetContents;

public sealed partial class FileSurfaceContent
{
    /// <summary>
    /// Re-applies item surface visuals after the low-key (deemphasized) state
    /// or its opacity changed. Opacity is computed in
    /// <see cref="FileItemSurfaceStyleCache.Apply"/>, so no XAML or per-item
    /// bindings need to change.
    /// </summary>
    internal void RefreshDeemphasizedPresentation()
    {
        if (_isDisposed)
        {
            return;
        }

        // Both main views plus an open stack popover: the hidden view keeps
        // its realized containers alive while a group member sits in the
        // cache, and ListView re-attachment does not always replay Loaded for
        // every recycled tile.
        UpdateItemSurfaceVisualsForView(ItemsGrid);
        UpdateItemSurfaceVisualsForView(ItemsList);
        if (_stackPopoverItemsView is { } popoverView)
        {
            UpdateItemSurfaceVisualsForView(popoverView);
        }
    }

    /// <summary>
    /// Lifecycle refresh (group member switch, activation, reuse): skips the
    /// walk entirely when this box carries no low-key state at all.
    /// </summary>
    internal void RefreshDeemphasizedPresentationOnLifecycle()
    {
        if (_isDisposed)
        {
            return;
        }

        if (!ViewModel.IsBoxDeemphasized &&
            WidgetDeemphasizeSettings.GetDeemphasizedPaths(ViewModel.Config).Count == 0)
        {
            return;
        }

        RefreshDeemphasizedPresentation();
    }
}
