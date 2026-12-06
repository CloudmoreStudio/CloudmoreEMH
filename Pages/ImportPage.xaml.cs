using System.Text.RegularExpressions;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using CloudmoreEMH.Models;
using CloudmoreEMH.Services;
using Windows.UI;

namespace CloudmoreEMH.Pages;

public sealed partial class ImportPage : Page
{
    private readonly List<string> _images = [];
    private bool _loading;

    public ImportPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Disabled;
        Loaded += ImportPage_Loaded;
    }

    private void ImportPage_Loaded(object sender, RoutedEventArgs e)
    {
        _loading = true;
        SubjectBox.ItemsSource = SubjectPalette.Subjects;
        TypeBox.ItemsSource = new[] { "大题", "填空题", "选择题", "判断题" };
        TypeBox.SelectedIndex = 1;
        StageBox.ItemsSource = StageProgression.Stages;
        VersionBox.ItemsSource = new[] { "不指定教材" };
        UnitBox.ItemsSource = new[] { "不指定单元" };
        LibraryCountText.Text = $"题库 {App.State.Questions.Count} 道";
        RefreshRecentChips();
        _loading = false;
        UpdateSelectionHint();
        UpdatePreview();
    }

    private void Subject_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (SubjectBox.SelectedItem is not string subject)
        {
            StageBox.IsEnabled = false;
            VersionBox.IsEnabled = false;
            UnitBox.IsEnabled = false;
            StageBox.SelectedItem = null;
            VersionBox.ItemsSource = new[] { "不指定教材" };
            VersionBox.SelectedItem = null;
            UnitBox.ItemsSource = new[] { "不指定单元" };
            UnitBox.SelectedItem = null;
            SelectionHintText.Text = "请先选择科目。未选择科目时，阶段、教材版本和单元都不可用。";
            UpdatePreview();
            return;
        }

        StageBox.IsEnabled = true;
        if (StageBox.SelectedItem is null)
        {
            var currentStage = StageProgression.CurrentAutoStage(
                App.State.Settings.DefaultStage, App.State.Settings.StageAnchorDate);
            var defaultStage = StageProgression.Canonicalize(currentStage);
            StageBox.SelectedItem = StageProgression.Stages.Contains(defaultStage) ? defaultStage : null;
        }

        var versions = new List<string> { "不指定教材" };
        versions.AddRange(CurriculumCatalog.VersionsFor(subject));
        VersionBox.ItemsSource = versions;
        VersionBox.IsEnabled = true;
        if (VersionBox.SelectedItem is not string currentVersion || !versions.Contains(currentVersion))
        {
            var preferred = App.State.Settings.DefaultTextbookVersion;
            VersionBox.SelectedItem = versions.Contains(preferred) ? preferred : "不指定教材";
        }

        UnitBox.ItemsSource = new[] { "不指定单元" };
        UnitBox.SelectedItem = null;
        UnitBox.IsEnabled = false;
        RefreshRecentChips();
        RefreshUnits();
        UpdateSelectionHint();
        UpdatePreview();
    }

    private void Stage_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        RefreshUnits();
        UpdateSelectionHint();
        UpdatePreview();
    }

    private void Version_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        RefreshUnits();
        UpdateSelectionHint();
        UpdatePreview();
    }

    private void Type_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (OptionsPanel is null) return;
        OptionsPanel.Visibility = SelectedType == QuestionType.MultipleChoice ? Visibility.Visible : Visibility.Collapsed;
        UpdatePreview();
    }

    private void Content_Changed(object sender, TextChangedEventArgs e) => UpdatePreview();

    private void RefreshUnits()
    {
        if (SubjectBox.SelectedItem is not string subject || StageBox.SelectedItem is not string stage ||
            VersionBox.SelectedItem is not string version || version == "不指定教材")
        {
            UnitBox.IsEnabled = false;
            UnitBox.ItemsSource = new[] { "不指定单元" };
            UnitBox.SelectedItem = null;
            return;
        }
        var units = new List<string> { "不指定单元" };
        units.AddRange(CurriculumCatalog.UnitsFor(subject, stage, version));
        var old = UnitBox.SelectedItem as string;
        UnitBox.ItemsSource = units;
        UnitBox.IsEnabled = units.Count > 1;
        UnitBox.SelectedItem = old is not null && units.Contains(old) ? old : "不指定单元";
    }

    private void UpdateSelectionHint()
    {
        if (SubjectBox.SelectedItem is not string subject)
        {
            SelectionHintText.Text = "请先选择科目。未选择科目时，阶段、教材版本和单元都不可用。";
            return;
        }
        if (VersionBox.SelectedItem is not string version || version == "不指定教材")
        {
            SelectionHintText.Text = $"已选择 {subject}。教材版本可以留空；选择版本后会加载内置单元目录。";
            return;
        }
        var count = CurriculumCatalog.UnitsFor(subject, StageBox.SelectedItem as string, version).Count;
        SelectionHintText.Text = $"已加载 {version} · {StageBox.SelectedItem} 的 {count} 个内置单元。单元可留空。";
    }

    private void RefreshRecentChips()
    {
        StripPanel(StageRecentPanel);
        StripPanel(VersionRecentPanel);

        var stages = App.State.Settings.RecentStages;
        if (stages.Count == 0)
            StageRecentPanel.Children.Add(new TextBlock { Text = "暂无记录", Style = (Style)Application.Current.Resources["MetaStyle"], VerticalAlignment = VerticalAlignment.Center });
        foreach (var stage in stages.Take(6))
        {
            var button = RecentButton(stage);
            button.Click += (_, _) =>
            {
                if (!StageBox.IsEnabled) return;
                if (StageProgression.Stages.Contains(stage)) StageBox.SelectedItem = stage;
            };
            StageRecentPanel.Children.Add(button);
        }

        var available = SubjectBox.SelectedItem is string subject
            ? CurriculumCatalog.VersionsFor(subject)
            : CurriculumCatalog.AllVersions;
        var versions = App.State.Settings.RecentVersions.Where(available.Contains).ToList();
        if (versions.Count == 0)
            VersionRecentPanel.Children.Add(new TextBlock { Text = "暂无记录", Style = (Style)Application.Current.Resources["MetaStyle"], VerticalAlignment = VerticalAlignment.Center });
        foreach (var version in versions.Take(6))
        {
            var button = RecentButton(version);
            button.Click += (_, _) =>
            {
                if (!VersionBox.IsEnabled) return;
                if (VersionBox.ItemsSource is IEnumerable<string> items && items.Contains(version)) VersionBox.SelectedItem = version;
            };
            VersionRecentPanel.Children.Add(button);
        }
    }

    private static void StripPanel(Panel panel)
    {
        panel.Children.Clear();
    }

    private static Button RecentButton(string text) => new()
    {
        Content = text,
        FontSize = 11,
        Padding = new Thickness(8, 3, 8, 3),
        Background = new SolidColorBrush(Color.FromArgb(255, 248, 250, 252)),
        BorderBrush = new SolidColorBrush(Color.FromArgb(255, 228, 232, 240)),
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(6)
    };

    private QuestionType SelectedType => TypeBox.SelectedIndex switch
    {
        0 => QuestionType.Essay,
        2 => QuestionType.MultipleChoice,
        3 => QuestionType.TrueFalse,
        _ => QuestionType.FillBlank
    };

    private void UpdatePreview()
    {
        if (PreviewSubjectText is null) return;
        var subject = SubjectBox.SelectedItem as string ?? "科目";
        var color = ThemeManager.Parse(SubjectPalette.HexFor(subject));
        var soft = ThemeManager.Parse(SubjectPalette.SoftHexFor(subject));
        PreviewSubjectText.Text = subject;
        PreviewSubjectText.Foreground = new SolidColorBrush(color);
        PreviewSubjectChip.Background = new SolidColorBrush(soft);
        PreviewTypeText.Text = TypeBox.SelectedItem as string ?? "填空题";
        var content = ContentBox.Text.Trim();
        PreviewContentText.Text = string.IsNullOrWhiteSpace(content) ? "题目内容会显示在这里……" : content;
        var stage = StageBox.SelectedItem as string ?? "";
        var version = VersionBox.SelectedItem as string;
        if (version == "不指定教材") version = "";
        var unit = UnitBox.SelectedItem as string;
        if (unit == "不指定单元") unit = "";
        var bits = new[] { stage, version, unit }.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        PreviewMetaText.Text = bits.Count == 0 ? "选择科目和阶段后，卡片信息会更完整。" : string.Join(" · ", bits);
    }

    private async void AddPhoto_Click(object sender, RoutedEventArgs e)
    {
        var files = await FilePickerHelper.PickImagesAsync();
        if (files.Count == 0) return;
        foreach (var file in files)
        {
            try
            {
                _images.Add(FilePickerHelper.CopyImageToLibrary(file));
            }
            catch (Exception ex)
            {
                AppPaths.WriteCrashLog("import-image", ex);
                ShowStatus("有图片复制失败", "请确认图片没有被其他程序占用。", InfoBarSeverity.Warning);
            }
        }
        BuildImageList();
    }

    private void BuildImageList()
    {
        ImageList.Children.Clear();
        foreach (var path in _images.ToList())
        {
            var image = new Image
            {
                Source = new BitmapImage(new Uri(path)),
                Stretch = Stretch.UniformToFill,
                Width = 112,
                Height = 78
            };
            var remove = new Button
            {
                Content = new FontIcon { Glyph = "\uE711", FontSize = 10 },
                Background = new SolidColorBrush(Color.FromArgb(220, 17, 24, 39)),
                Foreground = new SolidColorBrush(Colors.White),
                Padding = new Thickness(4),
                CornerRadius = new CornerRadius(12),
                MinWidth = 24,
                MinHeight = 24,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 4, 4, 0)
            };
            remove.Click += (_, _) =>
            {
                _images.Remove(path);
                BuildImageList();
            };
            var grid = new Grid();
            grid.Children.Add(image);
            grid.Children.Add(remove);
            var border = new Border
            {
                CornerRadius = new CornerRadius(9),
                BorderBrush = new SolidColorBrush(Color.FromArgb(255, 228, 232, 240)),
                BorderThickness = new Thickness(1),
                Child = grid
            };
            ImageList.Children.Add(border);
        }
        ImageCountText.Text = _images.Count == 0 ? "未添加图片" : $"已添加 {_images.Count} 张图片";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        StatusBar.IsOpen = false;
        if (SubjectBox.SelectedItem is not string subject)
        {
            ShowStatus("还差一步", "请先选择科目。科目是必选项。", InfoBarSeverity.Warning);
            return;
        }
        if (StageBox.SelectedItem is not string stage)
        {
            ShowStatus("还差一步", "请选择阶段对应（例如：初三上）。", InfoBarSeverity.Warning);
            return;
        }
        var content = ContentBox.Text.Trim();
        var answer = AnswerBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(content))
        {
            ShowStatus("题目不能为空", "请填写题目内容。", InfoBarSeverity.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(answer))
        {
            ShowStatus("答案不能为空", "请填写答案。", InfoBarSeverity.Warning);
            return;
        }

        var type = SelectedType;
        var options = new List<string>();
        var correctIndex = -1;
        if (type == QuestionType.MultipleChoice)
        {
            options = ParseOptions(OptionsBox.Text);
            if (options.Count < 2)
            {
                ShowStatus("选择题需要选项", "请至少填写两个选项，每行一个。", InfoBarSeverity.Warning);
                return;
            }
            correctIndex = ResolveCorrectOption(answer, options);
            if (correctIndex < 0)
            {
                ShowStatus("无法确定正确选项", "请把答案写成选项字母（如 A），或与某个选项内容完全一致。", InfoBarSeverity.Warning);
                return;
            }
        }
        else if (type == QuestionType.TrueFalse)
        {
            var truth = SimilarityService.ParseTruthValue(answer);
            if (truth is null)
            {
                ShowStatus("判断题答案不明确", "请填写“正确”或“错误”（也接受“对 / 错”）。", InfoBarSeverity.Warning);
                return;
            }
            answer = truth.Value ? "正确" : "错误";
        }

        var versionValue = VersionBox.SelectedItem as string;
        if (versionValue == "不指定教材") versionValue = "";
        var unitValue = UnitBox.SelectedItem as string;
        if (unitValue == "不指定单元") unitValue = "";
        var reviewEnabled = ReviewPlanCheckBox.IsChecked == true;

        var question = new QuestionItem
        {
            Subject = subject,
            Stage = stage,
            TextbookVersion = versionValue ?? "",
            Unit = unitValue ?? "",
            KnowledgePoint = KnowledgeBox.Text.Trim(),
            Content = content,
            Answer = answer,
            Explanation = ExplanationBox.Text.Trim(),
            Type = type,
            Options = options,
            CorrectOptionIndex = correctIndex,
            ImagePaths = [.. _images],
            ReviewEnabled = reviewEnabled,
            NextReviewAt = reviewEnabled ? DateTime.Today.AddDays(1) : null,
            CreatedAt = DateTime.Now
        };
        App.State.AddQuestion(question);
        LibraryCountText.Text = $"题库 {App.State.Questions.Count} 道";
        SaveHintText.Text = $"已保存 {DateTime.Now:HH:mm:ss}";
        ShowStatus("已加入题库", "这道题已经保存。你可以继续录入，或去题目库看看。", InfoBarSeverity.Success);
        var openLibrary = new HyperlinkButton { Content = "打开题目库" };
        openLibrary.Click += (_, _) => (App.MainWindow as MainWindow)?.NavigateTo("library");
        StatusBar.ActionButton = openLibrary;
        ResetContentFields();
        RefreshRecentChips();
        UpdatePreview();
    }

    private static List<string> ParseOptions(string text)
    {
        var options = new List<string>();
        foreach (var raw in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var line = raw.Trim();
            if (string.IsNullOrWhiteSpace(line)) continue;
            line = Regex.Replace(line, @"^[A-Ha-h]\s*[.、:：)）]\s*", "");
            line = Regex.Replace(line, @"^[A-Ha-h]\s+", "");
            if (!string.IsNullOrWhiteSpace(line)) options.Add(line.Trim());
        }
        return options;
    }

    private static int ResolveCorrectOption(string answer, List<string> options)
    {
        var match = Regex.Match(answer.Trim(), @"^([A-Ha-h])(?:\s*[.、:：)）])?");
        if (match.Success)
        {
            var index = char.ToUpperInvariant(match.Groups[1].Value[0]) - 'A';
            if (index >= 0 && index < options.Count) return index;
        }
        var normalized = SimilarityService.NormalizeForCompare(answer);
        for (var i = 0; i < options.Count; i++)
        {
            if (SimilarityService.NormalizeForCompare(options[i]) == normalized) return i;
        }
        return -1;
    }

    private void ResetContentFields()
    {
        ContentBox.Text = "";
        OptionsBox.Text = "";
        AnswerBox.Text = "";
        ExplanationBox.Text = "";
        KnowledgeBox.Text = "";
        _images.Clear();
        BuildImageList();
        UpdatePreview();
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        _loading = true;
        SubjectBox.SelectedIndex = -1;
        TypeBox.SelectedIndex = 1;
        StageBox.SelectedItem = null;
        StageBox.IsEnabled = false;
        VersionBox.ItemsSource = new[] { "不指定教材" };
        VersionBox.SelectedItem = null;
        VersionBox.IsEnabled = false;
        UnitBox.ItemsSource = new[] { "不指定单元" };
        UnitBox.SelectedItem = null;
        UnitBox.IsEnabled = false;
        ReviewPlanCheckBox.IsChecked = true;
        ResetContentFields();
        SaveHintText.Text = "";
        StatusBar.IsOpen = false;
        _loading = false;
        RefreshRecentChips();
        UpdateSelectionHint();
        UpdatePreview();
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
