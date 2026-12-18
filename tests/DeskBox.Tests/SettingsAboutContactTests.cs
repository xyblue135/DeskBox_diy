namespace DeskBox.Tests;

public sealed class SettingsAboutContactTests
{
    [Fact]
    public void AboutSection_OmitsFeedbackDiagnosticsSupportAndDonationSurfaces()
    {
        string root = FindRepositoryRoot();
        string xaml = File.ReadAllText(Path.Combine(
            root,
            "src/DeskBox/Views/SettingsWindow.xaml"));

        // Core About surfaces that remain.
        Assert.Contains("x:Name=\"AboutRightPanel\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"AboutMeDialog\"", xaml, StringComparison.Ordinal);
        Assert.Contains("x:Name=\"AboutMaintenancePanel\"", xaml, StringComparison.Ordinal);

        // Fork removes in-app feedback, diagnostics, Store support and donation surfaces.
        Assert.DoesNotContain("ShowFeedbackDialogButton_Click", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Settings.About.FeedbackTitle", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Settings.About.FeedbackSendButton", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("SupportDeskBoxDialog", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("ShowStoreSupportDialogButton_Click", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("StoreSupportCardVisibility", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("Settings.About.StoreSupportTitle", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("AboutDiagnosticsEntryCard", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("AboutDiagnosticsSubPagePanel", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("wechat-qrcode", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("FeedbackEmail", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("mailto:", xaml, StringComparison.Ordinal);

        // The feedback code-behind file is deleted entirely.
        Assert.False(File.Exists(Path.Combine(
            root,
            "src/DeskBox/Views/SettingsWindow.Feedback.cs")));
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(
                    current.FullName,
                    "src",
                    "DeskBox",
                    "DeskBox.csproj")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException(
            "DeskBox repository root was not found.");
    }
}
