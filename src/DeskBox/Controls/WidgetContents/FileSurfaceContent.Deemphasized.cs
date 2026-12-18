namespace DeskBox.Controls.WidgetContents;

public sealed partial class FileSurfaceContent
{
    /// <summary>
    /// Re-applies item surface visuals after the low-key (deemphasized) state
    /// changed. Opacity is computed in <see cref="FileItemSurfaceStyleCache.Apply"/>,
    /// so no XAML or per-item bindings need to change.
    /// </summary>
    internal void RefreshDeemphasizedPresentation()
    {
        UpdateItemSurfaceVisuals();
    }
}
