using DeskBox.Models;
using DeskBox.Services;
using DeskBox.ViewModels;
using Microsoft.UI.Xaml;

namespace DeskBox.Tests;

public sealed class TodoClipboardFormatterTests
{
    [Fact]
    public void FormatSingleText_TrimsText()
    {
        var item = new TodoItemViewModel(new TodoItem
        {
            Text = "  review release notes  "
        });

        string formatted = TodoClipboardFormatter.FormatSingleText(item);

        Assert.Equal("review release notes", formatted);
    }

    [Fact]
    public void FormatBatch_UsesMarkdownFriendlyLines()
    {
        var localization = TestServices.CreateLocalizationService();
        var active = new TodoItemViewModel(new TodoItem
        {
            Text = "review release notes",
            ColorMarker = TodoItem.RedColorMarker,
            DueDate = DateTimeOffset.Now.AddHours(1)
        }, localization);
        var noDue = new TodoItemViewModel(new TodoItem
        {
            Text = "clean inbox"
        }, localization);
        var completed = new TodoItemViewModel(new TodoItem
        {
            Text = "send build",
            IsCompleted = true,
            CompletedAt = DateTimeOffset.Now.AddMinutes(-10)
        }, localization);

        string formatted = TodoClipboardFormatter.FormatBatch([active, noDue, completed], localization);

        Assert.Contains("待办 1", formatted, StringComparison.Ordinal);
        Assert.Contains("- [ ] \U0001F534 review release notes", formatted, StringComparison.Ordinal);
        Assert.Contains("截止:", formatted, StringComparison.Ordinal);
        Assert.Contains("待办 2", formatted, StringComparison.Ordinal);
        Assert.Contains("- [ ] clean inbox", formatted, StringComparison.Ordinal);
        Assert.Contains("无截止时间", formatted, StringComparison.Ordinal);
        Assert.Contains("待办 3", formatted, StringComparison.Ordinal);
        Assert.Contains("- [x] \u2705 send build", formatted, StringComparison.Ordinal);
        Assert.Contains("完成:", formatted, StringComparison.Ordinal);
        Assert.Contains("---", formatted, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatSingle_WithAttachments_IncludesContentNamesAndPaths()
    {
        var localization = TestServices.CreateLocalizationService();
        var item = new TodoItemViewModel(new TodoItem
        {
            Text = "review contract",
            Attachments =
            [
                new TodoAttachment
                {
                    FilePath = @"C:\docs\contract.pdf",
                    DisplayName = "contract.pdf"
                },
                new TodoAttachment
                {
                    FilePath = @"D:\images\markup.png",
                    DisplayName = "markup.png",
                    Type = "image"
                }
            ]
        }, localization);

        string formatted = TodoClipboardFormatter.FormatSingle(item, localization);

        Assert.Contains("内容", formatted, StringComparison.Ordinal);
        Assert.Contains("review contract", formatted, StringComparison.Ordinal);
        Assert.Contains("附件(2)", formatted, StringComparison.Ordinal);
        Assert.Contains("- contract.pdf", formatted, StringComparison.Ordinal);
        Assert.Contains(@"路径: C:\docs\contract.pdf", formatted, StringComparison.Ordinal);
        Assert.Contains(@"路径: D:\images\markup.png", formatted, StringComparison.Ordinal);
    }

    [Fact]
    public void DueStatusVisibility_SeparatesOverdueFromNormalDueDate()
    {
        var overdue = new TodoItemViewModel(new TodoItem
        {
            Text = "overdue",
            DueDate = DateTimeOffset.Now.AddMinutes(-5)
        });
        var upcoming = new TodoItemViewModel(new TodoItem
        {
            Text = "upcoming",
            DueDate = DateTimeOffset.Now.AddMinutes(5)
        });

        Assert.Equal(Visibility.Collapsed, overdue.DueStatusNormalVisibility);
        Assert.Equal(Visibility.Visible, overdue.DueStatusOverdueVisibility);
        Assert.Equal(Visibility.Visible, upcoming.DueStatusNormalVisibility);
        Assert.Equal(Visibility.Collapsed, upcoming.DueStatusOverdueVisibility);
    }

    [Fact]
    public void DueStatusText_AppendsOverdueSuffixAfterTime()
    {
        var localization = TestServices.CreateLocalizationService();
        var item = new TodoItemViewModel(new TodoItem
        {
            Text = "overdue",
            DueDate = DateTimeOffset.Now.AddMinutes(-5)
        }, localization);

        Assert.Contains(localization.T("Todo.Due.OverdueSuffix"), item.DueStatusText, StringComparison.Ordinal);
        Assert.Contains("\u00B7", item.DueStatusText, StringComparison.Ordinal);
    }

    [Fact]
    public void FormatBatch_IncludesTealAndPinkColorMarkers()
    {
        var localization = TestServices.CreateLocalizationService();
        var tealItem = new TodoItemViewModel(new TodoItem
        {
            Text = "teal task",
            ColorMarker = TodoItem.TealColorMarker
        }, localization);
        var pinkItem = new TodoItemViewModel(new TodoItem
        {
            Text = "pink task",
            ColorMarker = TodoItem.PinkColorMarker
        }, localization);

        string formatted = TodoClipboardFormatter.FormatBatch([tealItem, pinkItem], localization);

        Assert.Contains("- [ ] \U0001F7E6 teal task", formatted, StringComparison.Ordinal);
        Assert.Contains("- [ ] \U0001F497 pink task", formatted, StringComparison.Ordinal);
    }
}
