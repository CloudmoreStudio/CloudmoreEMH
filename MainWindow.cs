using System.Numerics;
using System.Runtime.InteropServices;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using CloudmoreEMH.Models;
using CloudmoreEMH.Pages;
using CloudmoreEMH.Services;
using Windows.UI;

namespace CloudmoreEMH;

public sealed class MainWindow : Window
{
    private readonly Grid _rootGrid = new();
    private readonly NavigationView _navigation = new();
    private readonly Frame _frame = new();
    private readonly List<(string Tag, NavigationViewItem Item, Type Page)> _routes = [];
    private bool _suppressSelection;
    private Grid? _onboardingOverlay;
    private string? _pendingQuestionId;
    private bool _pendingQuestionReview;
    private string? _pendingPaperQuestionId;

    public MainWindow()
    {
        AppPaths.StartupTrace("MainWindow ctor start");
        SystemBackdrop = new MicaBackdrop();
        Title = AppInfo.Title;
        AppWindow.Title = Title;
        var appIcon = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        if (File.Exists(appIcon)) AppWindow.SetIcon(appIcon);

        Content = _rootGrid;
        BuildShell();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar((UIElement)_rootGrid.Children[0]);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Standard;
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1280, 820));

        _rootGrid.Loaded += RootGrid_Loaded;
        App.State.SettingsChanged += (_, _) => DispatcherQueue.TryEnqueue(UpdateTitleBarVersion);
        UpdateTitleBarVersion();
        AppPaths.StartupTrace("MainWindow ctor complete");
    }

    public void ApplyStartupWindowState()
    {
        try
        {
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var scale = GetDpiForWindow(hwnd) / 96.0;
            if (scale <= 0) scale = 1.0;
            var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
            var work = area.WorkArea;
            // DisplayArea reports the work area scaled by the monitor DPI; normalize it back
            // to both logical and physical coordinates before positioning the window.
            var availableWidthDip = (int)Math.Floor(work.Width / (scale * scale));
            var availableHeightDip = (int)Math.Floor(work.Height / (scale * scale));
            var physicalWorkWidth = (int)Math.Floor(work.Width / scale);
            var physicalWorkHeight = (int)Math.Floor(work.Height / scale);
            var widthDip = Math.Min(1400, Math.Max(960, availableWidthDip - 48));
            var heightDip = Math.Min(900, Math.Max(640, availableHeightDip - 48));
            var width = (int)Math.Round(widthDip * scale);
            var height = (int)Math.Round(heightDip * scale);
            var x = (int)Math.Round(work.X / scale) + Math.Max(0, (physicalWorkWidth - width) / 2);
            var y = (int)Math.Round(work.Y / scale) + Math.Max(0, (physicalWorkHeight - height) / 2);
            SetWindowPos(hwnd, IntPtr.Zero, x, y, width, height, 0x0004 | 0x0010);
        }
        catch
        {
            // Keep the default size if the display area is unavailable.
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    private void BuildShell()
    {
        _rootGrid.RequestedTheme = ElementTheme.Light;
        _rootGrid.Background = new SolidColorBrush(Color.FromArgb(255, 244, 246, 250));
        _rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
        _rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var titleBar = BuildTitleBar();
        _rootGrid.Children.Add(titleBar);

        _navigation.PaneDisplayMode = NavigationViewPaneDisplayMode.Left;
        _navigation.IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed;
        _navigation.IsSettingsVisible = false;
        _navigation.OpenPaneLength = 232;
        _navigation.CompactPaneLength = 54;
        _navigation.IsTitleBarAutoPaddingEnabled = false;
        _navigation.AlwaysShowHeader = false;
        _navigation.IsPaneOpen = true;
        _navigation.Background = new SolidColorBrush(Color.FromArgb(255, 251, 252, 254));
        _navigation.PaneHeader = new StackPanel
        {
            Margin = new Thickness(12, 8, 12, 18),
            Spacing = 2,
            Children =
            {
                new TextBlock
                {
                    Text = AppInfo.ChineseName,
                    FontSize = 22,
                    FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromArgb(255, 16, 24, 40))
                },
                new TextBlock
                {
                    Text = AppInfo.EnglishName.ToUpperInvariant(),
                    FontSize = 10,
                    CharacterSpacing = 90,
                    Foreground = new SolidColorBrush(Color.FromArgb(255, 102, 112, 133))
                }
            }
        };

        AddRoute("home", "主页", "\uE80F");
        AddRoute("import", "导入题目", "\uE710");
        AddRoute("library", "题目库", "\uE8A5");
        AddRoute("paper", "快速组卷", "\uE8F1");
        AddRoute("history", "历史组卷", "\uE81C");
        AddRoute("tools", "小工具", "\uE8EF");

        var settings = new NavigationViewItem
        {
            Content = "设置",
            Tag = "settings",
            Icon = new FontIcon { Glyph = "\uE713" }
        };
        _navigation.FooterMenuItems.Add(settings);
        _routes.Add(("settings", settings, typeof(SettingsPage)));

        foreach (var item in _navigation.MenuItems.OfType<NavigationViewItem>())
            item.Margin = new Thickness(4, 1, 4, 1);
        settings.Margin = new Thickness(4, 1, 4, 8);

        _navigation.Content = _frame;
        _navigation.SelectionChanged += Navigation_SelectionChanged;
        Grid.SetRow(_navigation, 1);
        _rootGrid.Children.Add(_navigation);

        _navigation.SelectedItem = _routes[0].Item;
        _frame.Navigate(typeof(HomePage), null, new EntranceNavigationTransitionInfo());
    }

    private Grid BuildTitleBar()
    {
        var titleBar = new Grid { Background = new SolidColorBrush(Colors.Transparent) };
        var titleContent = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 0, 16, 0),
            Spacing = 10
        };
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.png");
        if (File.Exists(iconPath))
        {
            titleContent.Children.Add(new Image
            {
                Source = new BitmapImage(new Uri(iconPath)),
                Width = 28,
                Height = 28,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center
            });
        }
        else
        {
            titleContent.Children.Add(new FontIcon { Glyph = "\uE8A5", FontSize = 18 });
        }
        titleContent.Children.Add(new TextBlock
        {
            Text = AppInfo.ChineseName,
            FontSize = 14,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center
        });
        titleContent.Children.Add(new TextBlock
        {
            Text = AppInfo.EnglishName,
            Foreground = new SolidColorBrush(Color.FromArgb(255, 102, 112, 133)),
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        });
        var version = new TextBlock
        {
            Text = $"v{AppInfo.Version}",
            Foreground = new SolidColorBrush(Color.FromArgb(255, 102, 112, 133)),
            FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center,
            Tag = "version"
        };
        titleContent.Children.Add(version);
        titleBar.Children.Add(titleContent);
        return titleBar;
    }

    private void UpdateTitleBarVersion()
    {
        if (_rootGrid.Children[0] is Grid titleBar
            && titleBar.Children[0] is StackPanel panel
            && panel.Children.OfType<TextBlock>().FirstOrDefault(x => x.Tag as string == "version") is { } version)
        {
            version.Text = $"v{AppInfo.Version}";
        }
    }

    private void AddRoute(string tag, string label, string glyph)
    {
        var item = new NavigationViewItem
        {
            Content = label,
            Tag = tag,
            Icon = new FontIcon { Glyph = glyph }
        };
        _navigation.MenuItems.Add(item);
        _routes.Add((tag, item, tag switch
        {
            "home" => typeof(HomePage),
            "import" => typeof(ImportPage),
            "library" => typeof(LibraryPage),
            "paper" => typeof(QuickPaperPage),
            "history" => typeof(HistoryPage),
            "tools" => typeof(ToolsPage),
            _ => typeof(HomePage)
        }));
    }

    private void Navigation_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (_suppressSelection) return;
        if (args.SelectedItem is not NavigationViewItem item || item.Tag is not string tag) return;
        NavigateTo(tag);
    }

    public void NavigateTo(string tag, object? parameter = null)
    {
        var route = _routes.FirstOrDefault(x => x.Tag == tag);
        if (route.Item is null) return;
        _suppressSelection = true;
        _navigation.SelectedItem = route.Item;
        _suppressSelection = false;
        if (parameter is not null || _frame.CurrentSourcePageType != route.Page)
            _frame.Navigate(route.Page, parameter, new EntranceNavigationTransitionInfo());
    }

    public void OpenQuestion(string questionId, bool review = false)
    {
        _pendingQuestionId = questionId;
        _pendingQuestionReview = review;
        SelectTag("library");
        if (_frame.CurrentSourcePageType == typeof(LibraryPage) && _frame.Content is LibraryPage library)
            library.ActivatePendingQuestion();
        else
            _frame.Navigate(typeof(LibraryPage), null, new EntranceNavigationTransitionInfo());
    }

    public void OpenPaperWithQuestion(string questionId)
    {
        _pendingPaperQuestionId = questionId;
        SelectTag("paper");
        if (_frame.CurrentSourcePageType == typeof(QuickPaperPage) && _frame.Content is QuickPaperPage paper)
            paper.ActivatePendingQuestion();
        else
            _frame.Navigate(typeof(QuickPaperPage), null, new EntranceNavigationTransitionInfo());
    }

    public (string QuestionId, bool Review)? ConsumePendingQuestion()
    {
        if (string.IsNullOrWhiteSpace(_pendingQuestionId)) return null;
        var result = (_pendingQuestionId, _pendingQuestionReview);
        _pendingQuestionId = null;
        _pendingQuestionReview = false;
        return result;
    }

    public string? ConsumePendingPaperQuestion()
    {
        var value = _pendingPaperQuestionId;
        _pendingPaperQuestionId = null;
        return value;
    }

    private void SelectTag(string tag)
    {
        var route = _routes.FirstOrDefault(x => x.Tag == tag);
        if (route.Item is null) return;
        _suppressSelection = true;
        _navigation.SelectedItem = route.Item;
        _suppressSelection = false;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    private async void RootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        _rootGrid.Loaded -= RootGrid_Loaded;
        AppPaths.StartupTrace("RootGrid loaded; sizing window");
        await Task.Delay(220);
        ApplyStartupWindowState();
        AppPaths.StartupTrace("Window sizing complete");
        await Task.Delay(60);
        if (!App.State.Settings.OnboardingCompleted)
        {
            AppPaths.StartupTrace("Showing onboarding");
            await ShowOnboardingAsync();
        }
        AppPaths.StartupTrace("Startup complete");
    }

    private async Task ShowOnboardingAsync()
    {
        _onboardingOverlay = BuildOnboardingOverlay();
        Grid.SetRow(_onboardingOverlay, 1);
        _rootGrid.Children.Add(_onboardingOverlay);
        await Task.CompletedTask;
    }

    private Grid BuildOnboardingOverlay()
    {
        var overlay = new Grid
        {
            Background = new SolidColorBrush(Color.FromArgb(138, 9, 18, 33)),
            Opacity = 0
        };
        var card = new Border
        {
            Background = new SolidColorBrush(Colors.White),
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(28),
            Width = 540,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 48, 42),
            BorderBrush = new SolidColorBrush(Color.FromArgb(32, 15, 23, 42)),
            BorderThickness = new Thickness(1),
            Translation = new Vector3(0, 0, 32),
            Shadow = new ThemeShadow()
        };
        var content = new StackPanel { Spacing = 14 };
        content.Children.Add(new Border
        {
            Background = (Brush)Application.Current.Resources["AppAccentSoftBrush"],
            CornerRadius = new CornerRadius(12),
            Width = 48,
            Height = 48,
            Child = new FontIcon
            {
                Glyph = "\uE8A5",
                FontSize = 22,
                Foreground = (Brush)Application.Current.Resources["AppAccentBrush"]
            }
        });
        content.Children.Add(new TextBlock
        {
            Text = "先完成初始设置",
            FontSize = 24,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromArgb(255, 16, 24, 40))
        });
        content.Children.Add(new TextBlock
        {
            Text = "选择你常用的教材版本和当前年级。以后导入题目会自动带入，也可以在设置中随时修改。年级会随学期自动推进。",
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Color.FromArgb(255, 71, 84, 103)),
            LineHeight = 22
        });

        var versions = CurriculumCatalog.AllVersions;
        var versionBox = new ComboBox
        {
            Header = "默认教材版本",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = versions
        };
        versionBox.SelectedItem = versions.Contains(App.State.Settings.DefaultTextbookVersion)
            ? App.State.Settings.DefaultTextbookVersion
            : versions.FirstOrDefault();
        var stages = StageProgression.Stages;
        var stageBox = new ComboBox
        {
            Header = "当前年级",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemsSource = stages
        };
        var canonical = StageProgression.Canonicalize(App.State.Settings.DefaultStage);
        stageBox.SelectedItem = stages.Contains(canonical) ? canonical : stages.FirstOrDefault();
        content.Children.Add(versionBox);
        content.Children.Add(stageBox);
        content.Children.Add(new TextBlock
        {
            Text = $"当前学期提示：{StageProgression.CurrentAutoStage(canonical, DateTime.Today)}。每年 1 月、3 月、7 月、9 月会自动推进。",
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Color.FromArgb(255, 102, 112, 133))
        });

        var buttons = new Grid { Margin = new Thickness(0, 6, 0, 0) };
        buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        buttons.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var later = new Button
        {
            Content = "跳过",
            Style = (Style)Application.Current.Resources["QuietButtonStyle"],
            HorizontalAlignment = HorizontalAlignment.Left
        };
        var start = new Button
        {
            Content = "开始使用",
            Style = (Style)Application.Current.Resources["AccentButtonStyle"],
            Margin = new Thickness(10, 0, 0, 0)
        };
        Grid.SetColumn(start, 2);
        buttons.Children.Add(later);
        buttons.Children.Add(start);
        content.Children.Add(buttons);
        content.Children.Add(new TextBlock
        {
            Text = "提示：完成后会显示欢迎页；跳过也会保存当前选择。",
            FontSize = 11,
            Foreground = new SolidColorBrush(Color.FromArgb(255, 152, 162, 179))
        });
        card.Child = content;
        overlay.Children.Add(card);

        later.Click += async (_, _) =>
        {
            ApplyOnboarding(versionBox, stageBox);
            await CloseOnboardingAsync();
        };
        start.Click += async (_, _) =>
        {
            ApplyOnboarding(versionBox, stageBox);
            await CloseOnboardingAsync();
            await ShowWelcomeAsync();
        };
        overlay.Loaded += (_, _) =>
        {
            var animation = new DoubleAnimation { To = 1, Duration = new Duration(TimeSpan.FromMilliseconds(220)) };
            Storyboard.SetTarget(animation, overlay);
            Storyboard.SetTargetProperty(animation, "Opacity");
            var storyboard = new Storyboard();
            storyboard.Children.Add(animation);
            storyboard.Begin();
        };
        return overlay;
    }

    private void ApplyOnboarding(ComboBox versionBox, ComboBox stageBox)
    {
        if (versionBox.SelectedItem is string version) App.State.Settings.DefaultTextbookVersion = version;
        if (stageBox.SelectedItem is string stage)
        {
            App.State.Settings.DefaultStage = StageProgression.Canonicalize(stage);
            App.State.Settings.StageAnchorDate = DateTime.Today;
        }
        App.State.Settings.OnboardingCompleted = true;
        App.State.SaveSettings();
    }

    private async Task CloseOnboardingAsync()
    {
        if (_onboardingOverlay is null) return;
        _onboardingOverlay.IsHitTestVisible = false;
        var animation = new DoubleAnimation { To = 0, Duration = new Duration(TimeSpan.FromMilliseconds(160)) };
        Storyboard.SetTarget(animation, _onboardingOverlay);
        Storyboard.SetTargetProperty(animation, "Opacity");
        var storyboard = new Storyboard();
        storyboard.Children.Add(animation);
        storyboard.Begin();
        await Task.Delay(180);
        _rootGrid.Children.Remove(_onboardingOverlay);
        _onboardingOverlay = null;
    }

    private async Task ShowWelcomeAsync()
    {
        if (_rootGrid.XamlRoot is null) return;
        var panel = new StackPanel { Spacing = 12, MaxWidth = 420 };
        panel.Children.Add(new TextBlock
        {
            Text = $"欢迎使用{AppInfo.ChineseName}。",
            FontSize = 18,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });
        panel.Children.Add(new TextBlock
        {
            Text = "从今天开始，把每一道错题都变成一次进步。你可以先在「导入题目」里记录第一道题，也可以去「题目库」看看。",
            TextWrapping = TextWrapping.Wrap,
            LineHeight = 22
        });
        panel.Children.Add(new TextBlock
        {
            Text = $"当前版本 v{AppInfo.Version} · 本地离线保存 · 数据只属于你",
            FontSize = 12,
            Foreground = (Brush)Application.Current.Resources["MutedBrush"]
        });
        var dialog = new ContentDialog
        {
            Title = "你好，同学",
            Content = panel,
            CloseButtonText = "开始学习",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = _rootGrid.XamlRoot
        };
        try { await dialog.ShowAsync(); }
        catch (Exception ex) { AppPaths.WriteCrashLog("welcome", ex); }
    }
}
