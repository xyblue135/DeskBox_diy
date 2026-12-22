using DeskBox.Models;
using DeskBox.Services;
using DeskBox.ViewModels;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml.Controls;

namespace DeskBox.Controls.WidgetContents;

public sealed partial class FileSurfaceContent
{
    private bool _deemphasizedRefreshQueued;

    /// <summary>
    /// Re-applies item surface visuals after the low-key (deemphasized) state
    /// or its opacity changed. The tile owns the opacity value
    /// (<see cref="FileItemSurface.RefreshLowKeyOpacity"/>) and this pass only
    /// asks the containers already realized to recompute it, so no XAML or
    /// per-item bindings need to change.
    /// </summary>
    internal void RefreshDeemphasizedPresentation()
    {
        if (_isDisposed)
        {
            return;
        }

        // Stamp the item-local cold-palace flag before painting: after a group
        // member switch the incoming content can be re-hosted before its items
        // were re-stamped, and a stale flag paints a cold tile opaque.
        ViewModel.RefreshColdPalaceFlags();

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

        LogDeemphasizedPresentation();
    }

    /// <summary>
    /// One-line state report for low-key widgets only. It distinguishes "no
    /// state stored" from "state stored but the live tiles carry no matching
    /// path", which is the only way an intact config can still paint opaque.
    /// </summary>
    private void LogDeemphasizedPresentation()
    {
        if (!ViewModel.HasDeemphasizedItems)
        {
            return;
        }

        HashSet<string> paths = ViewModel.DeemphasizedPaths;
        int resolvedTiles = 0;
        int matchingTiles = 0;
        int flaggedTiles = 0;
        int dimmedTiles = 0;
        foreach (Border border in _itemSurfaces)
        {
            if (border.Opacity < 0.99)
            {
                dimmedTiles++;
            }

            if ((FileItemSurface.FindOwner(border)?.DataContext ??
                 border.DataContext) is not WidgetItem item ||
                item is WidgetStackItem)
            {
                continue;
            }

            resolvedTiles++;
            if (item.IsColdPalace)
            {
                flaggedTiles++;
            }

            if (paths.Count > 0 &&
                paths.Contains(WidgetDeemphasizeSettings.NormalizePath(item.Path)))
            {
                matchingTiles++;
            }
        }

        App.LogVerbose(
            $"[FileLowKey] refresh widget={WidgetId} box={ViewModel.IsBoxDeemphasized} " +
            $"paths={paths.Count} resolvedTiles={resolvedTiles} matches={matchingTiles} " +
            $"flags={flaggedTiles} dimmed={dimmedTiles} " +
            $"popover={_stackPopoverItemsView is not null}");
    }

    /// <summary>
    /// Deferred re-assert for a freshly re-attached surface. A group switch
    /// re-hosts a cached member before its recycled containers settle, so the
    /// immediate pass can walk an ItemsPanelRoot that has no tile yet; the low
    /// priority pass runs after layout and paints the containers ListView
    /// realized without replaying Loaded.
    /// </summary>
    internal void QueueDeemphasizedPresentationRefresh()
    {
        if (_isDisposed || _deemphasizedRefreshQueued)
        {
            return;
        }

        _deemphasizedRefreshQueued = true;
        if (!DispatcherQueue.TryEnqueue(
                DispatcherQueuePriority.Low,
                () =>
                {
                    _deemphasizedRefreshQueued = false;
                    RefreshDeemphasizedPresentationOnLifecycle();
                }))
        {
            _deemphasizedRefreshQueued = false;
        }
    }

    /// <summary>
    /// Lifecycle refresh (group member switch, activation, reuse): skips the
    /// walk entirely when this box carries no low-key state at all.
    /// </summary>
    internal void RefreshDeemphasizedPresentationOnLifecycle()
    {
        if (_isDisposed || !ViewModel.HasDeemphasizedItems)
        {
            return;
        }

        RefreshDeemphasizedPresentation();
    }
}
