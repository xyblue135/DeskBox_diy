using DeskBox.Controls;
using DeskBox.Controls.WidgetContents;
using DeskBox.Models;
using DeskBox.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace DeskBox.Views;

public sealed partial class ContentWidgetWindow
{
    private StackPanel BuildDeemphasizeStylePage(
        LocalizationService localization,
        WidgetQuickSettings owner)
    {
        string T(string key) => localization.T(key);
        var panel = new StackPanel { Spacing = 10, Width = 312 };
        panel.Children.Add(new TextBlock
        {
            Text = T("Widget.Deemphasize.Title"),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });
        panel.Children.Add(new TextBlock
        {
            Text = T("Widget.Deemphasize.Description"),
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12
        });

        bool CanEdit() => owner.IsActive && panel.IsLoaded;

        // Read/write the live graph instance: a grouped window can still hold
        // a config object the settings graph has replaced, and the low-key
        // state lives in that object's metadata.
        WidgetConfig LiveConfig()
        {
            AppSettings appSettings = SettingsService.Settings;
            return appSettings.Widgets.FirstOrDefault(
                widget => string.Equals(widget.Id, Config.Id, StringComparison.Ordinal))
            ?? Config;
        }

        void Commit()
        {
            SettingsService.UpdateWidget(LiveConfig(), notifySubscribers: false);
            if (CurrentContent is FileWidgetContentAdapter fileAdapter)
            {
                fileAdapter.RefreshDeemphasizedPresentation();
            }
        }

        bool syncing = false;
        var caption = new TextBlock();
        var opacity = new Slider
        {
            Minimum = Math.Round(WidgetDeemphasizeSettings.MinimumOpacity * 100),
            Maximum = Math.Round(WidgetDeemphasizeSettings.MaximumOpacity * 100),
            StepFrequency = 1,
            Value = Math.Round(WidgetDeemphasizeSettings.GetOpacity(LiveConfig()) * 100)
        };
        string label = T("Widget.Deemphasize.Opacity");
        AutomationProperties.SetName(opacity, label);
        void ShowOpacity() => caption.Text = $"{label}  {opacity.Value:0}%";
        ShowOpacity();
        opacity.ValueChanged += (_, _) =>
        {
            ShowOpacity();
            if (syncing || !CanEdit())
            {
                return;
            }

            WidgetDeemphasizeSettings.SetOpacityOverride(LiveConfig(), opacity.Value / 100);
            Commit();
        };
        panel.Children.Add(caption);
        panel.Children.Add(opacity);

        var reset = new Button
        {
            Content = localization.Format(
                "Widget.Deemphasize.Reset",
                $"{Math.Round(WidgetDeemphasizeSettings.DefaultOpacity * 100):0}"),
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        reset.Click += (_, _) =>
        {
            if (!CanEdit())
            {
                return;
            }

            syncing = true;
            opacity.Value = Math.Round(WidgetDeemphasizeSettings.DefaultOpacity * 100);
            syncing = false;
            WidgetDeemphasizeSettings.SetOpacityOverride(LiveConfig(), null);
            ShowOpacity();
            Commit();
            owner.GoBack();
        };
        panel.Children.Add(reset);
        return panel;
    }
}
