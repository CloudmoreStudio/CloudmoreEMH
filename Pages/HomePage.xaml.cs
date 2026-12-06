using System.Globalization;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using CloudmoreEMH.Models;
using CloudmoreEMH.Services;
using Windows.UI;

namespace CloudmoreEMH.Pages;

public sealed partial class HomePage : Page
{
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };

    public HomePage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Disabled;
        _clock.Tick += (_, _) => UpdateClock();
        Loaded += HomePage_Loaded;
        Unloaded += HomePage_Unloaded;
        App.State.QuestionsChanged += State_DataChanged;
        App.State.CountdownsChanged += State_DataChanged;
        App.State.PapersChanged += State_DataChanged;
        App.State.SettingsChanged += State_SettingsChanged;
    }

    private void HomePage_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateClock();
        _clock.Start();
        RefreshQuote();
        RefreshAll();
    }

    private void HomePage_Unloaded(object sender, RoutedEventArgs e)
    {
        _clock.Stop();
        App.State.QuestionsChanged -= State_DataChanged;
        App.State.CountdownsChanged -= State_DataChanged;
        App.State.PapersChanged -= State_DataChanged;
        App.State.SettingsChanged -= State_SettingsChanged;
    }

    private void State_DataChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(RefreshAll);

    private void State_SettingsChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            RefreshAll();
            RefreshQuote();
        });

    private void UpdateClock()
    {
        var now = DateTime.Now;
        var hour = now.Hour;
        var greeting = hour < 5 ? "夜深了" : hour < 11 ? "早上好" : hour < 13 ? "中午好" : hour < 18 ? "下午好" : "晚上好";
        GreetingText.Text = $"{greeting}，今天也要稳稳向前。";
        TimeText.Text = now.ToString("HH:mm:ss");
        HeroTimeText.Text = now.ToString("HH:mm");
        var culture = CultureInfo.GetCultureInfo("zh-CN");
        DateText.Text = now.ToString("yyyy年M月d日 dddd", culture) + " · 把注意力放回当下";
        WeekText.Text = now.ToString("yyyy-MM-dd · dddd", culture);
        HeroDateText.Text = now.ToString("M月d日 dddd", culture);
        HeroVersionText.Text = $"{AppInfo.ChineseName} · v{AppInfo.Version}";
    }

    private void RefreshQuote()
    {
        QuoteText.Text = QuoteService.Next();
        QuoteCountText.Text = $"内置 {QuoteService.Count:N0} 句励志语";
        FooterText.Text = $"{AppInfo.ChineseName} · 本地离线学习工具 · 内置 {QuoteService.Count:N0} 句励志语 · 数据仅保存在你的电脑上";
    }

    private void RefreshAll()
    {
        var due = App.State.DueReviewQuestions(DateTime.Today);
        HeroQuestionCountText.Text = $"{App.State.Questions.Count} 道";
        HeroDueCountText.Text = $"{due.Count} 道";
        StatQuestionText.Text = App.State.Questions.Count.ToString();
        StatDueText.Text = due.Count.ToString();
        StatPaperText.Text = App.State.Papers.Count.ToString();
        DueBadgeText.Text = $"{due.Count} 道到期";
        DueBadge.Background = due.Count > 0
            ? (Brush)Application.Current.Resources["WarningSoftBrush"]
            : (Brush)Application.Current.Resources["SuccessSoftBrush"];
        BuildReminderCards(due);
        BuildCountdownCards();
    }

    private void BuildReminderCards(IReadOnlyList<QuestionItem> due)
    {
        ReminderList.Children.Clear();
        ReminderEmpty.Visibility = due.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var shown = due.Take(4).ToList();
        foreach (var question in shown)
        {
            var days = question.NextReviewAt is null ? 0 : Math.Max(0, (DateTime.Today - question.NextReviewAt.Value.Date).Days);
            var title = days <= 0 ? "今天该复习这道题啦！" : $"你已经有 {days} 天没复习这道题啦！";
            var snippet = question.Content.Replace("\r", " ").Replace("\n", " ").Trim();
            if (snippet.Length > 90) snippet = snippet[..90] + "……";

            var border = new Border
            {
                Background = (Brush)Application.Current.Resources["WarningSoftBrush"],
                BorderBrush = Color.FromArgb(255, 253, 230, 138).ToBrush(),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 12, 12, 12)
            };
            var grid = new Grid { ColumnSpacing = 10 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var icon = new Border
            {
                Width = 36,
                Height = 36,
                CornerRadius = new CornerRadius(18),
                Background = new SolidColorBrush(Color.FromArgb(255, 254, 243, 199)),
                Child = new FontIcon { Glyph = "\uE81C", FontSize = 16, Foreground = new SolidColorBrush(Color.FromArgb(255, 181, 71, 8)) }
            };
            grid.Children.Add(icon);

            var text = new StackPanel { Spacing = 3, VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromArgb(255, 124, 45, 18)),
                TextWrapping = TextWrapping.Wrap
            });
            text.Children.Add(new TextBlock
            {
                Text = $"{question.Subject} · {question.TypeText} · {snippet}",
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromArgb(255, 102, 112, 133)),
                TextWrapping = TextWrapping.Wrap,
                MaxLines = 2,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(text, 1);
            grid.Children.Add(text);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            var view = new Button
            {
                Content = "查看",
                Tag = question.Id,
                Style = (Style)Application.Current.Resources["QuietButtonStyle"],
                Padding = new Thickness(11, 6, 11, 6),
                FontSize = 12
            };
            view.Click += (_, _) => (App.MainWindow as MainWindow)?.OpenQuestion(question.Id);
            var review = new Button
            {
                Content = "去复习",
                Tag = question.Id,
                Style = (Style)Application.Current.Resources["AccentButtonStyle"],
                Padding = new Thickness(11, 6, 11, 6),
                FontSize = 12
            };
            review.Click += (_, _) => (App.MainWindow as MainWindow)?.OpenQuestion(question.Id, true);
            actions.Children.Add(view);
            actions.Children.Add(review);
            Grid.SetColumn(actions, 2);
            grid.Children.Add(actions);
            border.Child = grid;
            ReminderList.Children.Add(border);
        }
        if (due.Count > shown.Count)
        {
            var more = new TextBlock
            {
                Text = $"还有 {due.Count - shown.Count} 道题等待复习，可到题目库按科目筛选。",
                FontSize = 12,
                Foreground = (Brush)Application.Current.Resources["MutedBrush"],
                Margin = new Thickness(2, 2, 0, 0)
            };
            ReminderList.Children.Add(more);
        }
    }

    private void BuildCountdownCards()
    {
        CountdownList.Children.Clear();
        CountdownEmpty.Visibility = App.State.Countdowns.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var color = ThemeManager.Parse(App.State.Settings.CountdownColor);
        var soft = Color.FromArgb(28, color.R, color.G, color.B);
        foreach (var countdown in App.State.Countdowns.OrderBy(x => x.TargetDate))
        {
            var days = (countdown.TargetDate.Date - DateTime.Today).Days;
            var daysText = days switch
            {
                > 0 => $"还有 {days} 天",
                0 => "就是今天",
                _ => $"已过去 {-days} 天"
            };
            var border = new Border
            {
                Background = new SolidColorBrush(soft),
                BorderBrush = new SolidColorBrush(Color.FromArgb(70, color.R, color.G, color.B)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12)
            };
            var grid = new Grid { ColumnSpacing = 10 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(4) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.Children.Add(new Border
            {
                Background = new SolidColorBrush(color),
                CornerRadius = new CornerRadius(2),
                Width = 4,
                HorizontalAlignment = HorizontalAlignment.Left
            });
            var info = new StackPanel { Spacing = 2 };
            info.Children.Add(new TextBlock
            {
                Text = countdown.Title,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            });
            info.Children.Add(new TextBlock
            {
                Text = $"{daysText} · {countdown.TargetDate:yyyy年M月d日}",
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromArgb(255, 102, 112, 133))
            });
            Grid.SetColumn(info, 1);
            grid.Children.Add(info);

            var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 0, VerticalAlignment = VerticalAlignment.Center };
            var edit = new Button
            {
                Content = new FontIcon { Glyph = "\uE70F", FontSize = 12 },
                Style = (Style)Application.Current.Resources["IconButtonStyle"],
                Tag = countdown,
                MinWidth = 28,
                MinHeight = 28,
                Padding = new Thickness(5)
            };
            edit.Click += async (_, _) => await EditCountdownAsync(countdown);
            var delete = new Button
            {
                Content = new FontIcon { Glyph = "\uE74D", FontSize = 12 },
                Style = (Style)Application.Current.Resources["IconButtonStyle"],
                Tag = countdown,
                MinWidth = 28,
                MinHeight = 28,
                Padding = new Thickness(5)
            };
            delete.Click += async (_, _) => await DeleteCountdownAsync(countdown);
            actions.Children.Add(edit);
            actions.Children.Add(delete);
            Grid.SetColumn(actions, 2);
            grid.Children.Add(actions);
            border.Child = grid;
            CountdownList.Children.Add(border);
        }
    }

    private async void AddCountdown_Click(object sender, RoutedEventArgs e) => await EditCountdownAsync(null);

    private async Task EditCountdownAsync(CountdownItem? existing)
    {
        if (XamlRoot is null) return;
        var titleBox = new TextBox
        {
            Header = "名称",
            PlaceholderText = "例如：期末考试",
            Text = existing?.Title ?? "",
            MaxLength = 30
        };
        var datePicker = new CalendarDatePicker
        {
            Header = "目标日期",
            Date = existing is null ? DateTimeOffset.Now.AddDays(30) : new DateTimeOffset(existing.TargetDate),
            IsTodayHighlighted = true,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var error = new TextBlock
        {
            Foreground = (Brush)Application.Current.Resources["DangerBrush"],
            FontSize = 12,
            Visibility = Visibility.Collapsed,
            TextWrapping = TextWrapping.Wrap
        };
        var panel = new StackPanel { Spacing = 12, Width = 360 };
        panel.Children.Add(titleBox);
        panel.Children.Add(datePicker);
        panel.Children.Add(error);
        var dialog = new ContentDialog
        {
            Title = existing is null ? "添加倒数日" : "编辑倒数日",
            Content = panel,
            PrimaryButtonText = "保存",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot
        };
        dialog.PrimaryButtonClick += (_, args) =>
        {
            if (string.IsNullOrWhiteSpace(titleBox.Text))
            {
                error.Text = "请填写倒数日名称。";
                error.Visibility = Visibility.Visible;
                args.Cancel = true;
                return;
            }
            if (datePicker.Date is null)
            {
                error.Text = "请选择目标日期。";
                error.Visibility = Visibility.Visible;
                args.Cancel = true;
            }
        };
        var result = await dialog.ShowAsync();
        if (result != ContentDialogResult.Primary) return;
        var target = datePicker.Date?.Date ?? DateTime.Today.AddDays(30);
        if (existing is null)
        {
            App.State.AddCountdown(new CountdownItem { Title = titleBox.Text.Trim(), TargetDate = target });
        }
        else
        {
            existing.Title = titleBox.Text.Trim();
            existing.TargetDate = target;
            App.State.UpdateCountdown(existing);
        }
    }

    private async Task DeleteCountdownAsync(CountdownItem countdown)
    {
        if (XamlRoot is null) return;
        var dialog = new ContentDialog
        {
            Title = "删除倒数日",
            Content = $"确定删除「{countdown.Title}」吗？",
            PrimaryButtonText = "删除",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary) App.State.DeleteCountdown(countdown);
    }

    private void QuoteNext_Click(object sender, RoutedEventArgs e) => RefreshQuote();

    private void RefreshReminders_Click(object sender, RoutedEventArgs e) => RefreshAll();

    private void GoLibrary_Click(object sender, RoutedEventArgs e) => (App.MainWindow as MainWindow)?.NavigateTo("library");

    private void GoImport_Click(object sender, RoutedEventArgs e) => (App.MainWindow as MainWindow)?.NavigateTo("import");

    private void GoPaper_Click(object sender, RoutedEventArgs e) => (App.MainWindow as MainWindow)?.NavigateTo("paper");

    private void GoTools_Click(object sender, RoutedEventArgs e) => (App.MainWindow as MainWindow)?.NavigateTo("tools");
}

internal static class ColorBrushExtensions
{
    public static SolidColorBrush ToBrush(this Color color) => new(color);
}
