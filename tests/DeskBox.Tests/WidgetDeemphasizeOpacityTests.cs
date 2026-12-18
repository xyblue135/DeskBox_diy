using System.Globalization;
using DeskBox.Models;
using DeskBox.Services;

namespace DeskBox.Tests;

public sealed class WidgetDeemphasizeOpacityTests
{
    [Fact]
    public void GetOpacity_FallsBackToDefault_WhenMetadataMissingOrInvalid()
    {
        var widget = new WidgetConfig();
        Assert.Equal(WidgetDeemphasizeSettings.DefaultOpacity, WidgetDeemphasizeSettings.GetOpacity(widget));
        Assert.Equal(WidgetDeemphasizeSettings.DefaultOpacity, WidgetDeemphasizeSettings.GetOpacity(null));

        widget.Metadata[WidgetDeemphasizeSettings.OpacityMetadataKey] = "not-a-number";
        Assert.Equal(WidgetDeemphasizeSettings.DefaultOpacity, WidgetDeemphasizeSettings.GetOpacity(widget));

        widget.Metadata[WidgetDeemphasizeSettings.OpacityMetadataKey] = "NaN";
        Assert.Equal(WidgetDeemphasizeSettings.DefaultOpacity, WidgetDeemphasizeSettings.GetOpacity(widget));
    }

    [Fact]
    public void GetOpacity_ClampsStoredValues_ToSupportedRange()
    {
        var widget = new WidgetConfig();

        widget.Metadata[WidgetDeemphasizeSettings.OpacityMetadataKey] = "0";
        Assert.Equal(WidgetDeemphasizeSettings.MinimumOpacity, WidgetDeemphasizeSettings.GetOpacity(widget));

        widget.Metadata[WidgetDeemphasizeSettings.OpacityMetadataKey] = "1.5";
        Assert.Equal(WidgetDeemphasizeSettings.MaximumOpacity, WidgetDeemphasizeSettings.GetOpacity(widget));
    }

    [Fact]
    public void SetOpacityOverride_RoundTripsInvariantly_AndNullRestoresDefault()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        try
        {
            // A comma-decimal culture must not alter the persisted value.
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var widget = new WidgetConfig();

            WidgetDeemphasizeSettings.SetOpacityOverride(widget, 0.55);
            Assert.Equal(
                "0.55",
                widget.Metadata[WidgetDeemphasizeSettings.OpacityMetadataKey]);
            Assert.Equal(0.55, WidgetDeemphasizeSettings.GetOpacity(widget), 3);

            WidgetDeemphasizeSettings.SetOpacityOverride(widget, null);
            Assert.False(widget.Metadata.ContainsKey(WidgetDeemphasizeSettings.OpacityMetadataKey));
            Assert.Equal(WidgetDeemphasizeSettings.DefaultOpacity, WidgetDeemphasizeSettings.GetOpacity(widget));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void SetOpacityOverride_ClampsOutOfRangeValues()
    {
        var widget = new WidgetConfig();

        WidgetDeemphasizeSettings.SetOpacityOverride(widget, 0.0);
        Assert.Equal(WidgetDeemphasizeSettings.MinimumOpacity, WidgetDeemphasizeSettings.GetOpacity(widget));

        WidgetDeemphasizeSettings.SetOpacityOverride(widget, 2.0);
        Assert.Equal(WidgetDeemphasizeSettings.MaximumOpacity, WidgetDeemphasizeSettings.GetOpacity(widget));
    }
}
