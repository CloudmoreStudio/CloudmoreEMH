using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using CloudmoreEMH.Models;
using CloudmoreEMH.Services;
using Windows.UI;

namespace CloudmoreEMH.Pages;

public sealed partial class HistoryPage : Page
{
    public HistoryPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Disabled;
        Loaded += HistoryPage_Loaded;
        Unloaded += HistoryPage_Unloaded;
        App.State.PapersChanged += State_PapersChanged;
    }

    private void HistoryPage_Loaded(object sender, RoutedEventArgs e) => RefreshList();

    private void HistoryPage_Unloaded(object sender, RoutedEventArgs e)
    {
        App.State.PapersChanged -= State_PapersChanged;
    }

    private void State_PapersChanged(object? sender, EventArgs e) => DispatcherQueue.TryEnqueue(RefreshList);

    private void RefreshList()
    {
        var papers = App.State.Papers.OrderByDescending(x => x.CreatedAt).ToList();
        PaperRepeater.ItemsSource = papers;
        PaperCountText.Text = $"{papers.Count} 份试卷";
        EmptyPanel.Visibility = papers.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        PapersScroll.Visibility = papers.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void GoQuickPaper_Click(object sender, RoutedEventArgs e) =>
        (App.MainWindow as MainWindow)?.NavigateTo("paper");

    private void OpenFolder_Click(object sender, RoutedEventArgs e) => FilePickerHelper.OpenFolder(AppPaths.PapersFolder);

    private async void Download_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string id) return;
        var paper = App.State.FindPaper(id);
        if (paper is null) return;
        var target = await FilePickerHelper.PickSaveDocxAsync(paper.Name);
        if (string.IsNullOrWhiteSpace(target)) return;
        try
        {
            DocxExporter.Generate(paper, target);
            paper.LastGeneratedAt = DateTime.Now;
            paper.LastGeneratedPath = target;
            paper.DownloadCount++;
            App.State.UpdatePaper(paper);
            ShowStatus("重新下载完成", $"Word 试卷已保存到：{target}", InfoBarSeverity.Success,
                "打开试卷", () => FilePickerHelper.OpenPath(target));
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("redownload-paper", ex);
            ShowStatus("下载失败", ex.Message, InfoBarSeverity.Error);
        }
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string id) return;
        var paper = App.State.FindPaper(id);
        if (paper is null) return;
        if (File.Exists(paper.LastGeneratedPath))
        {
            FilePickerHelper.OpenPath(paper.LastGeneratedPath);
            return;
        }
        try
        {
            var path = Path.Combine(AppPaths.PapersFolder,
                $"{AppPaths.SafeFileName(paper.Name)}_{DateTime.Now:yyyyMMdd-HHmmssfff}.docx");
            DocxExporter.Generate(paper, path);
            paper.LastGeneratedAt = DateTime.Now;
            paper.LastGeneratedPath = path;
            App.State.UpdatePaper(paper);
            FilePickerHelper.OpenPath(path);
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("open-paper", ex);
            ShowStatus("打开失败", ex.Message, InfoBarSeverity.Error);
        }
    }

    private async void ViewQuestions_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string id || XamlRoot is null) return;
        var paper = App.State.FindPaper(id);
        if (paper is null) return;
        var panel = new StackPanel { Spacing = 8, MinWidth = 520 };
        if (paper.Questions.Count == 0)
            panel.Children.Add(new TextBlock { Text = "这份试卷没有保存题目快照。", Style = (Style)Application.Current.Resources["CaptionStyle"] });
        for (var i = 0; i < paper.Questions.Count; i++)
        {
            var question = paper.Questions[i];
            var border = new Border
            {
                Background = (Brush)Application.Current.Resources["PanelBrush"],
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(12)
            };
            var stack = new StackPanel { Spacing = 4 };
            stack.Children.Add(new TextBlock
            {
                Text = $"{i + 1}. {question.Content}",
                TextWrapping = TextWrapping.Wrap,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold
            });
            stack.Children.Add(new TextBlock
            {
                Text = $"{question.Subject} · {question.TypeText}",
                FontSize = 10,
                Foreground = (Brush)Application.Current.Resources["MutedBrush"]
            });
            border.Child = stack;
            panel.Children.Add(border);
        }
        var dialog = new ContentDialog
        {
            Title = $"{paper.Name} · 题目清单",
            Content = new ScrollViewer
            {
                Content = panel,
                MaxHeight = 520,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            },
            CloseButtonText = "关闭",
            XamlRoot = XamlRoot
        };
        await dialog.ShowAsync();
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string id || XamlRoot is null) return;
        var paper = App.State.FindPaper(id);
        if (paper is null) return;
        var dialog = new ContentDialog
        {
            Title = "删除这份试卷？",
            Content = $"「{paper.Name}」将从历史组卷中移除。已经下载到电脑上的 Word 文件不会被删除。",
            PrimaryButtonText = "删除",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        App.State.DeletePaper(paper);
        RefreshList();
    }

    private void ShowStatus(string title, string message, InfoBarSeverity severity,
        string? actionText = null, Action? action = null)
    {
        StatusBar.Title = title;
        StatusBar.Message = message;
        StatusBar.Severity = severity;
        StatusBar.ActionButton = null;
        if (!string.IsNullOrWhiteSpace(actionText) && action is not null)
        {
            var button = new HyperlinkButton { Content = actionText };
            button.Click += (_, _) => action();
            StatusBar.ActionButton = button;
        }
        StatusBar.IsOpen = true;
    }
}
