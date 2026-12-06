using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using CloudmoreEMH.Services;

namespace CloudmoreEMH.Pages;

public sealed partial class SettingsPage : Page
{
    private bool _ready;

    public SettingsPage()
    {
        InitializeComponent();
        Loaded += SettingsPage_Loaded;
    }

    private void SettingsPage_Loaded(object sender, RoutedEventArgs e)
    {
        if (_ready) return;
        _ready = true;
        VersionText.Text = $"v{AppInfo.Version}";
        AccentEditor.SetColor(ThemeManager.Parse(App.State.Settings.AccentColor));
        CountdownEditor.SetColor(ThemeManager.Parse(App.State.Settings.CountdownColor));
        var versions = CurriculumCatalog.AllVersions.ToList();
        var selectedVersion = App.State.Settings.DefaultTextbookVersion;
        if (!versions.Contains(selectedVersion)) versions.Insert(0, selectedVersion);
        DefaultVersionBox.ItemsSource = versions;
        DefaultVersionBox.SelectedItem = selectedVersion;
        DefaultStageBox.ItemsSource = StageProgression.Stages;
        var currentStage = StageProgression.CurrentAutoStage(
            App.State.Settings.DefaultStage, App.State.Settings.StageAnchorDate);
        var stage = StageProgression.Canonicalize(currentStage);
        DefaultStageBox.SelectedItem = StageProgression.Stages.Contains(stage) ? stage : StageProgression.Stages[0];
        CopyrightText.Text = AppInfo.Copyright;
        DataPathText.Text = AppPaths.Root;
        UpdateAutoStageText();
        BuildUpdateLogs();
    }

    private void UpdateAutoStageText()
    {
        var current = StageProgression.CurrentAutoStage(App.State.Settings.DefaultStage, App.State.Settings.StageAnchorDate);
        var next = StageProgression.NextTransition(current);
        AutoStageText.Text = next is { } transition
            ? $"当前学期：{current}。{transition.Date:yyyy年M月d日} 起自动变为 {transition.Stage}。"
            : $"当前学期：{current}。";
    }

    private void ApplyAccent_Click(object sender, RoutedEventArgs e)
    {
        var hex = ThemeManager.ToHex(AccentEditor.SelectedColor);
        App.State.Settings.AccentColor = hex;
        App.State.SaveSettings();
        ThemeManager.Apply(hex);
        ShowStatus("主题色已应用", $"当前主题色：{hex}。界面已立即更新。", InfoBarSeverity.Success);
    }

    private void AccentPreset_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string hex) return;
        AccentEditor.SetColor(ThemeManager.Parse(hex));
        ApplyAccent_Click(sender, e);
    }

    private void CountdownPreset_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string hex) return;
        CountdownEditor.SetColor(ThemeManager.Parse(hex));
    }

    private void ApplyCountdown_Click(object sender, RoutedEventArgs e)
    {
        var hex = ThemeManager.ToHex(CountdownEditor.SelectedColor);
        App.State.Settings.CountdownColor = hex;
        App.State.SaveSettings();
        ShowStatus("倒数日颜色已保存", $"主页倒数日卡片将使用 {hex}。", InfoBarSeverity.Success);
    }

    private void SaveDefaults_Click(object sender, RoutedEventArgs e)
    {
        if (DefaultVersionBox.SelectedItem is string version) App.State.Settings.DefaultTextbookVersion = version;
        if (DefaultStageBox.SelectedItem is string stage)
        {
            App.State.Settings.DefaultStage = StageProgression.Canonicalize(stage);
            App.State.Settings.StageAnchorDate = DateTime.Today;
        }
        App.State.SaveSettings();
        UpdateAutoStageText();
        ShowStatus("默认学习信息已保存", "以后导入题目会自动带入这些选择。年级会随学期自动推进。", InfoBarSeverity.Success);
    }

    private void OpenDataFolder_Click(object sender, RoutedEventArgs e) => FilePickerHelper.OpenFolder(AppPaths.Root);

    private void OpenPaperFolder_Click(object sender, RoutedEventArgs e) => FilePickerHelper.OpenFolder(AppPaths.PapersFolder);

    private void ResetOnboarding_Click(object sender, RoutedEventArgs e)
    {
        App.State.Settings.OnboardingCompleted = false;
        App.State.SaveSettings();
        ShowStatus("已重新开启引导", "下次启动云墨研题时，会再次显示初始化浮窗。", InfoBarSeverity.Informational);
    }

    private async void ShowCopyright_Click(object sender, RoutedEventArgs e)
    {
        if (XamlRoot is null) return;
        var panel = new StackPanel { Spacing = 10, MaxWidth = 500 };
        panel.Children.Add(new TextBlock { Text = "云墨研题 CloudmoreEMH", FontSize = 18, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        panel.Children.Add(new TextBlock { Text = "CloudmoreExamMistakeHelper", FontSize = 12, Foreground = (Brush)Application.Current.Resources["MutedBrush"] });
        panel.Children.Add(new TextBlock
        {
            Text = $"{AppInfo.Copyright}\n保留所有权利。",
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 23
        });
        panel.Children.Add(new TextBlock
        {
            Text = "本软件是一款本地离线学习工具，题目、答案、图片和试卷均保存在你的电脑上。软件不收集、不上传个人学习数据。\n\n技术栈：.NET 8、Windows App SDK、WinUI 3。\n字体与界面图标来自 Windows 系统。\n\n感谢每一位认真订正错题的同学。",
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 23
        });
        var dialog = new ContentDialog
        {
            Title = "版权与许可",
            Content = new ScrollViewer { Content = panel, MaxHeight = 520 },
            CloseButtonText = "关闭",
            XamlRoot = XamlRoot
        };
        await dialog.ShowAsync();
    }

    private void BuildUpdateLogs()
    {
        UpdateLogList.Children.Clear();
        foreach (var log in AppInfo.UpdateLogs)
        {
            var panel = new StackPanel { Spacing = 3 };
            panel.Children.Add(new TextBlock
            {
                Text = $"v{log.Version}  ·  {log.Date}",
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
            });
            panel.Children.Add(new TextBlock
            {
                Text = log.Description,
                TextWrapping = TextWrapping.Wrap,
                FontSize = 11,
                Foreground = (Brush)Application.Current.Resources["MutedBrush"],
                LineHeight = 19
            });
            UpdateLogList.Children.Add(panel);
        }
    }

    private void ShowStatus(string title, string message, InfoBarSeverity severity)
    {
        StatusBar.Title = title;
        StatusBar.Message = message;
        StatusBar.Severity = severity;
        StatusBar.ActionButton = null;
        StatusBar.IsOpen = true;
    }
}
