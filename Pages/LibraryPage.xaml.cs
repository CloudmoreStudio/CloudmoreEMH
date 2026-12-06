using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Navigation;
using CloudmoreEMH.Models;
using CloudmoreEMH.Services;

namespace CloudmoreEMH.Pages;

public sealed partial class LibraryPage : Page
{
    private bool _initialized;

    public LibraryPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Disabled;
        Loaded += LibraryPage_Loaded;
        Unloaded += LibraryPage_Unloaded;
        App.State.QuestionsChanged += State_QuestionsChanged;
    }

    private void LibraryPage_Loaded(object sender, RoutedEventArgs e)
    {
        if (!_initialized)
        {
            _initialized = true;
            FilterSubjectBox.ItemsSource = new[] { "全部科目" }.Concat(SubjectPalette.Subjects).ToList();
            FilterSubjectBox.SelectedIndex = 0;
            FilterTypeBox.ItemsSource = new[] { "全部题型", "大题", "填空题", "选择题", "判断题" };
            FilterTypeBox.SelectedIndex = 0;
            FilterStageBox.ItemsSource = new[] { "全部阶段" };
            FilterStageBox.SelectedIndex = 0;
            FilterVersionBox.ItemsSource = new[] { "全部版本" };
            FilterVersionBox.SelectedIndex = 0;
        }
        ApplyFilters();
        DispatcherQueue.TryEnqueue(ConsumePendingQuestion);
    }

    private void LibraryPage_Unloaded(object sender, RoutedEventArgs e)
    {
        App.State.QuestionsChanged -= State_QuestionsChanged;
    }

    public void ActivatePendingQuestion() => DispatcherQueue.TryEnqueue(ConsumePendingQuestion);

    private void ConsumePendingQuestion()
    {
        if (App.MainWindow is not MainWindow main) return;
        var pending = main.ConsumePendingQuestion();
        if (pending is null) return;
        if (pending.Value.Review && App.State.FindQuestion(pending.Value.QuestionId)?.CanReview == true)
            Frame.Navigate(typeof(ReviewPage), pending.Value.QuestionId, new DrillInNavigationTransitionInfo());
        else
            Frame.Navigate(typeof(QuestionDetailPage), pending.Value.QuestionId, new DrillInNavigationTransitionInfo());
    }

    private void State_QuestionsChanged(object? sender, EventArgs e) =>
        DispatcherQueue.TryEnqueue(ApplyFilters);

    private void FilterSubject_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_initialized) return;
        if (FilterSubjectBox.SelectedItem is string subject && subject != "全部科目")
        {
            FilterStageBox.ItemsSource = new[] { "全部阶段" }.Concat(StageProgression.Stages).ToList();
            FilterStageBox.SelectedIndex = 0;
            FilterStageBox.IsEnabled = true;
            var versions = new List<string> { "全部版本" };
            versions.AddRange(CurriculumCatalog.VersionsFor(subject));
            FilterVersionBox.ItemsSource = versions;
            FilterVersionBox.SelectedIndex = 0;
            FilterVersionBox.IsEnabled = true;
            FilterHintText.Text = "已按科目启用阶段和教材版本筛选。";
        }
        else
        {
            FilterStageBox.ItemsSource = new[] { "全部阶段" };
            FilterStageBox.SelectedIndex = 0;
            FilterStageBox.IsEnabled = false;
            FilterVersionBox.ItemsSource = new[] { "全部版本" };
            FilterVersionBox.SelectedIndex = 0;
            FilterVersionBox.IsEnabled = false;
            FilterHintText.Text = "选择科目后才能筛选阶段和教材版本。";
        }
        ApplyFilters();
    }

    private void Filter_SelectionChanged(object sender, SelectionChangedEventArgs e) => ApplyFilters();

    private void Favorite_Changed(object sender, RoutedEventArgs e) => ApplyFilters();

    private void Search_Changed(object sender, TextChangedEventArgs e) => ApplyFilters();

    private void ApplyFilters()
    {
        if (!_initialized) return;
        var subject = FilterSubjectBox.SelectedItem as string;
        if (subject == "全部科目") subject = null;
        var stage = FilterStageBox.IsEnabled ? FilterStageBox.SelectedItem as string : null;
        if (stage == "全部阶段") stage = null;
        var version = FilterVersionBox.IsEnabled ? FilterVersionBox.SelectedItem as string : null;
        if (version == "全部版本") version = null;
        var typeIndex = Math.Max(0, FilterTypeBox.SelectedIndex);
        var search = SimilarityService.NormalizeForCompare(SearchBox.Text);
        var favoriteOnly = FavoriteOnlyToggle.IsChecked == true;

        var filtered = App.State.Questions
            .Where(q => subject is null || q.Subject == subject)
            .Where(q => stage is null || q.Stage == stage)
            .Where(q => version is null || q.TextbookVersion == version)
            .Where(q => typeIndex == 0 || (int)q.Type + 1 == typeIndex)
            .Where(q => !favoriteOnly || q.IsFavorite)
            .Where(q => string.IsNullOrWhiteSpace(search)
                        || SimilarityService.NormalizeForCompare(q.Content).Contains(search)
                        || SimilarityService.NormalizeForCompare(q.KnowledgePoint).Contains(search)
                        || SimilarityService.NormalizeForCompare(q.Unit).Contains(search))
            .OrderByDescending(q => q.CreatedAt)
            .ToList();

        QuestionRepeater.ItemsSource = filtered;
        HeaderCountText.Text = $"{App.State.Questions.Count} 道题";
        FavoriteCountText.Text = $"收藏 {App.State.Questions.Count(q => q.IsFavorite)}";
        ResultCountText.Text = $"显示 {filtered.Count} / {App.State.Questions.Count} 道";
        EmptyPanel.Visibility = filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (filtered.Count == 0)
        {
            if (App.State.Questions.Count == 0)
            {
                EmptyTitleText.Text = "题目库还是空的";
                EmptyBodyText.Text = "先导入第一道错题吧。每记录一道，你就多一次真正弄懂它的机会。";
            }
            else
            {
                EmptyTitleText.Text = "没有找到符合条件的题目";
                EmptyBodyText.Text = "试试重置筛选，或者换一个科目、阶段和关键词。";
            }
        }
    }

    private void ResetFilters_Click(object sender, RoutedEventArgs e)
    {
        _initialized = false;
        FilterSubjectBox.SelectedIndex = 0;
        FilterTypeBox.SelectedIndex = 0;
        FilterStageBox.ItemsSource = new[] { "全部阶段" };
        FilterStageBox.SelectedIndex = 0;
        FilterStageBox.IsEnabled = false;
        FilterVersionBox.ItemsSource = new[] { "全部版本" };
        FilterVersionBox.SelectedIndex = 0;
        FilterVersionBox.IsEnabled = false;
        SearchBox.Text = "";
        FavoriteOnlyToggle.IsChecked = false;
        FilterHintText.Text = "选择科目后才能筛选阶段和教材版本。";
        _initialized = true;
        ApplyFilters();
    }

    private void Favorite_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string id) return;
        var question = App.State.FindQuestion(id);
        if (question is null) return;
        App.State.ToggleFavorite(question);
        ApplyFilters();
    }

    private void View_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string id) return;
        Frame.Navigate(typeof(QuestionDetailPage), id, new DrillInNavigationTransitionInfo());
    }

    private void Review_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string id) return;
        var question = App.State.FindQuestion(id);
        if (question is null) return;
        if (!question.CanReview)
        {
            FilterHintText.Text = "大题不开放复习；可以先查看答案与解析。";
            return;
        }
        Frame.Navigate(typeof(ReviewPage), id, new DrillInNavigationTransitionInfo());
    }

    private void Paper_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string id) return;
        (App.MainWindow as MainWindow)?.OpenPaperWithQuestion(id);
    }

    private void GoImport_Click(object sender, RoutedEventArgs e) =>
        (App.MainWindow as MainWindow)?.NavigateTo("import");
}
