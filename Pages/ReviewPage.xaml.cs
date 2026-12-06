using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using CloudmoreEMH.Models;
using CloudmoreEMH.Services;
using Windows.UI;

namespace CloudmoreEMH.Pages;

public sealed partial class ReviewPage : Page
{
    private QuestionItem? _question;
    private bool _submitted;
    private bool _useChoice;
    private bool _useTrueFalse;
    private bool _useText;
    private int _rating;
    private readonly List<FontIcon> _starIcons = [];

    public ReviewPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Disabled;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _question = e.Parameter as string is { } id ? App.State.FindQuestion(id) : null;
        Setup();
    }

    private void Setup()
    {
        if (_question is null)
        {
            MissingPanel.Visibility = Visibility.Visible;
            ReviewScroll.Visibility = Visibility.Collapsed;
            return;
        }
        MissingPanel.Visibility = Visibility.Collapsed;
        ReviewScroll.Visibility = Visibility.Visible;
        var q = _question;
        HeaderTypeText.Text = $"{q.TypeText}复习";
        HeaderHintText.Text = q.ReviewEnabled ? "完成后会自动安排下一次复习" : "本次复习不进入定期计划";
        var color = ThemeManager.Parse(SubjectPalette.HexFor(q.Subject));
        SubjectChip.Background = new SolidColorBrush(ThemeManager.Parse(SubjectPalette.SoftHexFor(q.Subject)));
        SubjectText.Text = q.Subject;
        SubjectText.Foreground = new SolidColorBrush(color);
        TypeText.Text = q.TypeText;
        ReviewMetaText.Text = $"已复习 {q.ReviewCount} 次 · 下次 {q.NextReviewAt:MM-dd}";
        ContentText.Text = q.Content;
        BuildImages();
        BuildStars(q.LastRating ?? 0, enabled: false);
        RatingHintText.Text = q.LastRating is { } rating ? $"上次评分 {rating} 星 · 提交后可更新" : "提交答案后可评分";

        _useChoice = q.Type == QuestionType.MultipleChoice && q.Options.Count >= 2;
        _useTrueFalse = q.Type == QuestionType.TrueFalse;
        _useText = !_useChoice && !_useTrueFalse && q.Type != QuestionType.Essay;
        FillPanel.Visibility = _useText ? Visibility.Visible : Visibility.Collapsed;
        ChoicePanel.Visibility = _useChoice ? Visibility.Visible : Visibility.Collapsed;
        TrueFalsePanel.Visibility = _useTrueFalse ? Visibility.Visible : Visibility.Collapsed;
        EssayPanel.Visibility = q.Type == QuestionType.Essay ? Visibility.Visible : Visibility.Collapsed;
        SubmitRow.Visibility = q.Type == QuestionType.Essay ? Visibility.Collapsed : Visibility.Visible;
        InputHintText.Text = q.Type switch
        {
            QuestionType.Essay => "大题请完整书写，这里只展示题目与答案。",
            QuestionType.MultipleChoice => "选项顺序已随机打乱，凭记忆选择。",
            QuestionType.TrueFalse => "判断正误，选完再提交。",
            _ => "不用逐字背诵，尽量把关键意思写完整。"
        };
        InputCard.Visibility = Visibility.Visible;
        ResultPanel.Visibility = Visibility.Collapsed;
        SubmitButton.IsEnabled = q.Type != QuestionType.Essay;
        HintText.Text = "";

        if (_useChoice) BuildChoiceOptions();
        if (_useTrueFalse)
        {
            TrueRadio.Foreground = (Brush)Application.Current.Resources["InkBrush"];
            FalseRadio.Foreground = (Brush)Application.Current.Resources["InkBrush"];
        }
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
                Child = image
            };
            border.Tapped += (_, _) => FilePickerHelper.OpenPath(path);
            ImagePanel.Children.Add(border);
        }
    }

    private void BuildChoiceOptions()
    {
        ChoiceOptionsPanel.Children.Clear();
        if (_question is null) return;
        var order = Enumerable.Range(0, _question.Options.Count)
            .OrderBy(_ => Random.Shared.Next())
            .ToList();
        for (var displayIndex = 0; displayIndex < order.Count; displayIndex++)
        {
            var originalIndex = order[displayIndex];
            var text = _question.Options[originalIndex];
            var radio = new RadioButton
            {
                Content = $"{(char)('A' + displayIndex)}. {text}",
                GroupName = $"review-{_question.Id}",
                Tag = originalIndex,
                FontSize = 15,
                Padding = new Thickness(8, 4, 8, 4)
            };
            ChoiceOptionsPanel.Children.Add(radio);
        }
    }

    private void BuildStars(int rating, bool enabled)
    {
        StarsPanel.Children.Clear();
        _starIcons.Clear();
        for (var i = 1; i <= 5; i++)
        {
            var icon = new FontIcon
            {
                Glyph = i <= rating ? "\uE735" : "\uE734",
                FontSize = 22,
                Foreground = new SolidColorBrush(Color.FromArgb(255,
                    (byte)(rating >= i ? 217 : 152),
                    (byte)(rating >= i ? 119 : 162),
                    (byte)(rating >= i ? 6 : 179)))
            };
            _starIcons.Add(icon);
            var button = new Button
            {
                Content = icon,
                Tag = i,
                Style = (Style)Application.Current.Resources["IconButtonStyle"],
                Padding = new Thickness(4),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                MinWidth = 34,
                MinHeight = 34,
                IsEnabled = enabled
            };
            ToolTipService.SetToolTip(button, $"{i} 星");
            button.Click += (_, _) => SetRating((int)button.Tag);
            StarsPanel.Children.Add(button);
        }
        _rating = rating;
    }

    private void SetRating(int rating)
    {
        _rating = rating;
        for (var i = 0; i < _starIcons.Count; i++)
        {
            _starIcons[i].Glyph = i < rating ? "\uE735" : "\uE734";
            _starIcons[i].Foreground = new SolidColorBrush(i < rating
                ? Color.FromArgb(255, 217, 119, 6)
                : Color.FromArgb(255, 152, 162, 179));
        }
        if (_question is not null)
        {
            App.State.RateQuestion(_question, rating);
            RatingHintText.Text = $"已记录自我评分：{rating} 星";
        }
    }

    private void Submit_Click(object sender, RoutedEventArgs e)
    {
        if (_question is null || _submitted) return;
        HintText.Text = "";
        if (_useChoice) CheckChoice();
        else if (_useTrueFalse) CheckTrueFalse();
        else CheckText();
    }

    private void CheckChoice()
    {
        if (_question is null) return;
        var selected = ChoiceOptionsPanel.Children.OfType<RadioButton>().FirstOrDefault(x => x.IsChecked == true);
        if (selected is null)
        {
            HintText.Text = "请先选择一个选项。";
            return;
        }
        var selectedIndex = (int)selected.Tag;
        var correct = selectedIndex == _question.CorrectOptionIndex;
        foreach (var radio in ChoiceOptionsPanel.Children.OfType<RadioButton>())
        {
            var index = (int)radio.Tag;
            if (index == _question.CorrectOptionIndex)
                radio.Foreground = new SolidColorBrush(Color.FromArgb(255, 21, 128, 61));
            else if (radio == selected && !correct)
                radio.Foreground = new SolidColorBrush(Color.FromArgb(255, 180, 35, 24));
        }
        var accuracy = correct ? 100 : 0;
        var correctText = _question.CorrectOptionIndex >= 0 && _question.CorrectOptionIndex < _question.Options.Count
            ? $"{(char)('A' + _question.CorrectOptionIndex)}. {_question.Options[_question.CorrectOptionIndex]}"
            : _question.Answer;
        ChoiceVerdictText.Visibility = Visibility.Visible;
        ChoiceVerdictText.Text = correct
            ? "选择正确。"
            : $"选择错误。正确选项是：{correctText}";
        ChoiceVerdictText.Foreground = new SolidColorBrush(correct
            ? Color.FromArgb(255, 21, 128, 61)
            : Color.FromArgb(255, 180, 35, 24));
        CompleteReview(accuracy, showDiff: false);
    }

    private void CheckTrueFalse()
    {
        if (_question is null) return;
        if (TrueRadio.IsChecked != true && FalseRadio.IsChecked != true)
        {
            HintText.Text = "请选择“正确”或“错误”。";
            return;
        }
        var user = TrueRadio.IsChecked == true;
        var expected = SimilarityService.ParseTruthValue(_question.Answer);
        var correct = expected is not null && user == expected.Value;
        var green = Color.FromArgb(255, 21, 128, 61);
        var red = Color.FromArgb(255, 180, 35, 24);
        var ink = Color.FromArgb(255, 16, 24, 40);
        TrueRadio.Foreground = new SolidColorBrush(expected == true ? green : !correct && user ? red : ink);
        FalseRadio.Foreground = new SolidColorBrush(expected == false ? green : !correct && !user ? red : ink);
        ChoiceVerdictText.Visibility = Visibility.Visible;
        ChoiceVerdictText.Text = correct ? "判断正确。" : $"判断错误。正确答案是：{(expected == true ? "正确" : "错误")}";
        ChoiceVerdictText.Foreground = new SolidColorBrush(correct ? green : red);
        CompleteReview(correct ? 100 : 0, showDiff: false);
    }

    private void CheckText()
    {
        if (_question is null) return;
        var user = AnswerInput.Text;
        if (string.IsNullOrWhiteSpace(user))
        {
            HintText.Text = "先写下你的答案，再提交检查。";
            return;
        }
        var diff = SimilarityService.Compare(user, _question.Answer);
        ChoiceVerdictText.Visibility = Visibility.Collapsed;
        BuildDiff(diff);
        CompleteReview(diff.Accuracy, showDiff: true);
    }

    private void BuildDiff(DiffResult diff)
    {
        DiffText.Blocks.Clear();
        var paragraph = new Paragraph { LineHeight = 28 };
        foreach (var span in diff.UserSpans)
        {
            var run = new Run { Text = span.Text };
            if (!span.Ignored)
                run.Foreground = new SolidColorBrush(span.Correct
                    ? Color.FromArgb(255, 21, 128, 61)
                    : Color.FromArgb(255, 180, 35, 24));
            paragraph.Inlines.Add(run);
        }
        DiffText.Blocks.Add(paragraph);
    }

    private void CompleteReview(double accuracy, bool showDiff)
    {
        if (_question is null || _submitted) return;
        _submitted = true;
        App.State.RecordReview(_question, accuracy);
        AccuracyText.Text = SimilarityService.AccuracyText(accuracy);
        AccuracyBar.Value = Math.Clamp(accuracy, 0, 100);
        FeedbackText.Text = SimilarityService.GradeHint(accuracy);
        ReferenceAnswerText.Text = _question.Answer;
        DiffPanel.Visibility = showDiff ? Visibility.Visible : Visibility.Collapsed;
        InputCard.Visibility = Visibility.Collapsed;
        ResultPanel.Visibility = Visibility.Visible;
        NextReviewText.Text = _question.NextReviewAt is { } next
            ? $"下一次复习提醒：{next:yyyy年M月d日}（复习次数 {_question.ReviewCount}）"
            : $"已完成本次复习（复习次数 {_question.ReviewCount}）。这道题未开启定期复习计划。";
        BuildStars(_rating, enabled: true);
        RatingHintText.Text = "给这次表现打个分吧";
        HeaderHintText.Text = "已完成本次复习";
        ReviewMetaText.Text = $"已复习 {_question.ReviewCount} 次";
        ReviewScroll.ChangeView(null, 0, null);
    }

    private void ReviewAgain_Click(object sender, RoutedEventArgs e)
    {
        if (_question is null) return;
        _submitted = false;
        InputCard.Visibility = Visibility.Visible;
        ResultPanel.Visibility = Visibility.Collapsed;
        ChoiceVerdictText.Visibility = Visibility.Collapsed;
        HintText.Text = "";
        AnswerInput.Text = "";
        TrueRadio.IsChecked = false;
        FalseRadio.IsChecked = false;
        foreach (var radio in ChoiceOptionsPanel.Children.OfType<RadioButton>())
        {
            radio.IsChecked = false;
            radio.Foreground = (Brush)Application.Current.Resources["InkBrush"];
        }
        BuildChoiceOptions();
        SubmitButton.IsEnabled = _question.Type != QuestionType.Essay;
        if (_question.Type != QuestionType.Essay)
        {
            BuildStars(_question.LastRating ?? 0, enabled: false);
            RatingHintText.Text = _question.LastRating is { } rating ? $"上次评分 {rating} 星 · 提交后可更新" : "提交答案后可评分";
        }
        ReviewScroll.ChangeView(null, 0, null);
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (Frame.CanGoBack) Frame.GoBack();
        else (App.MainWindow as MainWindow)?.NavigateTo("library");
    }
}
