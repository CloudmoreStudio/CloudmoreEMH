using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using CloudmoreEMH.Models;
using CloudmoreEMH.Services;
using Windows.UI;

namespace CloudmoreEMH.Pages;

public sealed partial class QuestionDetailPage : Page
{
    private QuestionItem? _question;

    public QuestionDetailPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Disabled;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _question = e.Parameter as string is { } id ? App.State.FindQuestion(id) : null;
        Render();
    }

    private void Render()
    {
        if (_question is null)
        {
            MissingPanel.Visibility = Visibility.Visible;
            DetailScroll.Visibility = Visibility.Collapsed;
            FavoriteButton.IsEnabled = false;
            PaperButton.IsEnabled = false;
            ReviewButton.IsEnabled = false;
            return;
        }
        MissingPanel.Visibility = Visibility.Collapsed;
        DetailScroll.Visibility = Visibility.Visible;
        FavoriteButton.IsEnabled = true;
        PaperButton.IsEnabled = true;
        var q = _question;
        var color = ThemeManager.Parse(SubjectPalette.HexFor(q.Subject));
        SubjectChip.Background = new SolidColorBrush(ThemeManager.Parse(SubjectPalette.SoftHexFor(q.Subject)));
        SubjectText.Text = q.Subject;
        SubjectText.Foreground = new SolidColorBrush(color);
        TypeText.Text = q.TypeText;
        CreatedText.Text = $"添加于 {q.CreatedText}";
        ContentText.Text = q.Content;
        AnswerText.Text = q.Answer;
        ExplanationCard.Visibility = q.HasExplanation ? Visibility.Visible : Visibility.Collapsed;
        ExplanationText.Text = q.Explanation;
        FavoriteIcon.Glyph = q.IsFavorite ? "\uE735" : "\uE734";
        FavoriteText.Text = q.IsFavorite ? "已收藏" : "收藏";
        ReviewButton.IsEnabled = q.CanReview;
        ReviewButton.Content = q.CanReview ? "开始复习" : "大题不开放复习";
        PaperButton.IsEnabled = true;

        BuildImages();
        BuildMeta();
        ReviewCountText.Text = $"{q.ReviewCount} 次";
        RatingText.Text = q.LastRating is { } rating
            ? $"{new string('★', rating)}{new string('☆', 5 - rating)}  {rating} 星"
            : "尚未评分";
        NextReviewText.Text = q.ReviewEnabled
            ? q.NextReviewAt is { } next ? $"下次复习提醒：{next:yyyy年M月d日}" : "定期复习已开启，尚未安排下一次。"
            : "未开启定期复习计划。";
        AccuracyText.Text = q.LastAccuracy is { } accuracy
            ? $"上次复习正确度：{SimilarityService.AccuracyText(accuracy)}"
            : "还没有复习记录。";
        ReviewHintText.Text = q.CanReview
            ? "复习时先自己作答，再查看逐字比对结果。"
            : "大题重在完整书写，不进入快速复习流程。";
    }

    private void BuildImages()
    {
        ImagePanel.Children.Clear();
        if (_question is null) return;
        foreach (var path in _question.ImagePaths.Where(File.Exists))
        {
            var image = new Image
            {
                Source = new BitmapImage(new Uri(path)),
                Width = 236,
                Height = 168,
                Stretch = Stretch.UniformToFill
            };
            var border = new Border
            {
                Width = 240,
                Height = 172,
                CornerRadius = new CornerRadius(10),
                BorderBrush = new SolidColorBrush(Color.FromArgb(255, 228, 232, 240)),
                BorderThickness = new Thickness(1),
                Child = image,
                Tag = path
            };
            border.Tapped += (_, _) => FilePickerHelper.OpenPath(path);
            ToolTipService.SetToolTip(border, "点击查看原图");
            ImagePanel.Children.Add(border);
        }
    }

    private void BuildMeta()
    {
        MetaPanel.Children.Clear();
        if (_question is null) return;
        AddMeta("阶段对应", _question.Stage, true);
        AddMeta("教材版本", _question.TextbookVersion, true);
        AddMeta("单元对应", _question.Unit, true);
        AddMeta("考点", _question.KnowledgePoint, true);
        AddMeta("定期复习", _question.ReviewEnabled ? "已开启" : "未开启", false);
        AddMeta("题目 ID", _question.Id[..Math.Min(8, _question.Id.Length)], false);
    }

    private void AddMeta(string label, string value, bool hideWhenEmpty)
    {
        if (hideWhenEmpty && string.IsNullOrWhiteSpace(value)) return;
        var panel = new StackPanel { Spacing = 1, Margin = new Thickness(0, 2, 0, 9) };
        panel.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 10,
            Foreground = (Brush)Application.Current.Resources["SubtleBrush"]
        });
        panel.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(value) ? "未填写" : value,
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Brush)Application.Current.Resources["InkBrush"]
        });
        MetaPanel.Children.Add(panel);
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (Frame.CanGoBack) Frame.GoBack();
        else (App.MainWindow as MainWindow)?.NavigateTo("library");
    }

    private void Favorite_Click(object sender, RoutedEventArgs e)
    {
        if (_question is null) return;
        App.State.ToggleFavorite(_question);
        Render();
    }

    private void Review_Click(object sender, RoutedEventArgs e)
    {
        if (_question is null || !_question.CanReview) return;
        Frame.Navigate(typeof(ReviewPage), _question.Id);
    }

    private void Paper_Click(object sender, RoutedEventArgs e)
    {
        if (_question is null) return;
        (App.MainWindow as MainWindow)?.OpenPaperWithQuestion(_question.Id);
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_question is null || XamlRoot is null) return;
        var dialog = new ContentDialog
        {
            Title = "删除这道题？",
            Content = "删除后无法恢复。已经生成过的历史试卷不受影响。",
            PrimaryButtonText = "删除",
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        App.State.DeleteQuestion(_question);
        (App.MainWindow as MainWindow)?.NavigateTo("library");
    }
}
