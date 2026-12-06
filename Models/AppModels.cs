using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace CloudmoreEMH.Models;

public enum QuestionType
{
    Essay = 0,
    FillBlank = 1,
    MultipleChoice = 2,
    TrueFalse = 3
}

public static class QuestionTypeExtensions
{
    public static string ToDisplay(this QuestionType type) => type switch
    {
        QuestionType.Essay => "大题",
        QuestionType.FillBlank => "填空题",
        QuestionType.MultipleChoice => "选择题",
        QuestionType.TrueFalse => "判断题",
        _ => "填空题"
    };

    public static bool AllowsReview(this QuestionType type) => type != QuestionType.Essay;
}

public static class SubjectPalette
{
    public static readonly string[] Subjects =
    [
        "语文", "数学", "英语", "政治", "历史", "生物", "地理", "物理", "化学"
    ];

    public static string HexFor(string? subject) => subject switch
    {
        "语文" => "#C2410C",
        "数学" => "#2F6FE4",
        "英语" => "#7C3AED",
        "政治" => "#B91C1C",
        "历史" => "#A16207",
        "生物" => "#15803D",
        "地理" => "#0E7490",
        "物理" => "#4338CA",
        "化学" => "#BE185D",
        _ => "#475569"
    };

    public static string SoftHexFor(string? subject) => subject switch
    {
        "语文" => "#FFF1E8",
        "数学" => "#EAF1FF",
        "英语" => "#F3ECFF",
        "政治" => "#FDECEC",
        "历史" => "#FBF3DE",
        "生物" => "#EAF8EE",
        "地理" => "#E7F7F8",
        "物理" => "#EEEDFF",
        "化学" => "#FDECF3",
        _ => "#F1F5F9"
    };
}

public sealed class QuestionItem : INotifyPropertyChanged
{
    private int _reviewCount;
    private int? _lastRating;
    private bool _isFavorite;
    private DateTime? _lastReviewedAt;
    private DateTime? _nextReviewAt;
    private double? _lastAccuracy;

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Subject { get; set; } = "";
    public string Stage { get; set; } = "";
    public string TextbookVersion { get; set; } = "";
    public string Unit { get; set; } = "";
    public string KnowledgePoint { get; set; } = "";
    public string Content { get; set; } = "";
    public string Answer { get; set; } = "";
    public string Explanation { get; set; } = "";
    public QuestionType Type { get; set; } = QuestionType.FillBlank;
    public List<string> Options { get; set; } = [];
    public int CorrectOptionIndex { get; set; } = -1;
    public List<string> ImagePaths { get; set; } = [];
    public bool ReviewEnabled { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public int ReviewCount
    {
        get => _reviewCount;
        set
        {
            if (SetField(ref _reviewCount, value)) OnPropertyChanged(nameof(ReviewCountText));
        }
    }

    public DateTime? LastReviewedAt
    {
        get => _lastReviewedAt;
        set => SetField(ref _lastReviewedAt, value);
    }

    public DateTime? NextReviewAt
    {
        get => _nextReviewAt;
        set
        {
            if (SetField(ref _nextReviewAt, value)) OnPropertyChanged(nameof(NextReviewText));
        }
    }

    public int? LastRating
    {
        get => _lastRating;
        set
        {
            if (SetField(ref _lastRating, value)) OnPropertyChanged(nameof(RatingText));
        }
    }

    public double? LastAccuracy
    {
        get => _lastAccuracy;
        set => SetField(ref _lastAccuracy, value);
    }

    public bool IsFavorite
    {
        get => _isFavorite;
        set
        {
            if (SetField(ref _isFavorite, value)) OnPropertyChanged(nameof(FavoriteGlyph));
        }
    }

    [JsonIgnore] public string TypeText => Type.ToDisplay();
    [JsonIgnore] public string SubjectColor => SubjectPalette.HexFor(Subject);
    [JsonIgnore] public string SubjectSoftColor => SubjectPalette.SoftHexFor(Subject);
    [JsonIgnore] public string CreatedText => CreatedAt.ToString("yyyy-MM-dd HH:mm");
    [JsonIgnore] public string ReviewCountText => $"复习 {ReviewCount} 次";
    [JsonIgnore] public string FavoriteGlyph => IsFavorite ? "\uE735" : "\uE734";
    [JsonIgnore] public string RatingText => LastRating is null ? "尚未评分" : $"自我评分 {LastRating} 星";
    [JsonIgnore] public bool CanReview => Type.AllowsReview();
    [JsonIgnore] public string ReviewButtonHint => CanReview ? "开始复习" : "大题不开放复习";
    [JsonIgnore] public string NextReviewText => NextReviewAt is null ? "未开启复习计划" : $"下次复习：{NextReviewAt:yyyy-MM-dd}";
    [JsonIgnore] public bool HasOptions => Options.Count > 0;
    [JsonIgnore] public bool HasImages => ImagePaths.Count > 0;
    [JsonIgnore] public bool HasExplanation => !string.IsNullOrWhiteSpace(Explanation);
    [JsonIgnore] public string MetaLine => string.Join(" · ", new[] { Stage, TextbookVersion, Unit }.Where(x => !string.IsNullOrWhiteSpace(x)));
    [JsonIgnore] public string OptionsText => Options.Count == 0 ? "" : string.Join("\n", Options.Select((x, i) => $"{(char)('A' + i)}. {x}"));

    public event PropertyChangedEventHandler? PropertyChanged;

    public QuestionItem CloneForPaper()
    {
        return new QuestionItem
        {
            Id = Id,
            Subject = Subject,
            Stage = Stage,
            TextbookVersion = TextbookVersion,
            Unit = Unit,
            KnowledgePoint = KnowledgePoint,
            Content = Content,
            Answer = Answer,
            Explanation = Explanation,
            Type = Type,
            Options = [.. Options],
            CorrectOptionIndex = CorrectOptionIndex,
            ImagePaths = [.. ImagePaths],
            ReviewEnabled = ReviewEnabled,
            CreatedAt = CreatedAt,
            ReviewCount = ReviewCount,
            LastReviewedAt = LastReviewedAt,
            NextReviewAt = NextReviewAt,
            LastRating = LastRating,
            LastAccuracy = LastAccuracy,
            IsFavorite = IsFavorite
        };
    }

    private bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class CountdownItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = "";
    public DateTime TargetDate { get; set; } = DateTime.Today.AddDays(30);
}

public sealed class ExamPaper
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "";
    public string Subject { get; set; } = "综合";
    public string Stage { get; set; } = "";
    public string TextbookVersion { get; set; } = "";
    public string Unit { get; set; } = "";
    public string KnowledgePoint { get; set; } = "";
    public bool IncludeStudentInfo { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? LastGeneratedAt { get; set; }
    public string LastGeneratedPath { get; set; } = "";
    public int DownloadCount { get; set; }
    public List<QuestionItem> Questions { get; set; } = [];

    [JsonIgnore] public int QuestionCount => Questions.Count;
    [JsonIgnore] public string QuestionCountText => $"{QuestionCount} 道题";
    [JsonIgnore] public string SubjectText => string.IsNullOrWhiteSpace(Subject) ? "综合" : Subject;
    [JsonIgnore] public string CreatedText => CreatedAt.ToString("yyyy-MM-dd HH:mm");
    [JsonIgnore] public string MetaLine => string.Join(" · ", new[] { SubjectText, Stage, TextbookVersion, Unit }.Where(x => !string.IsNullOrWhiteSpace(x)));
    [JsonIgnore] public string GeneratedText => LastGeneratedAt is null ? "已保存，尚未生成 Word" : $"最近生成：{LastGeneratedAt:yyyy-MM-dd HH:mm}";
    [JsonIgnore] public string DownloadText => DownloadCount == 0 ? "未下载" : $"已下载 {DownloadCount} 次";
    [JsonIgnore] public string SubjectColor => SubjectPalette.HexFor(Subject);
    [JsonIgnore] public string SubjectSoftColor => SubjectPalette.SoftHexFor(Subject);
    [JsonIgnore] public string StudentInfoText => IncludeStudentInfo ? "含班级 / 姓名 / 座号栏" : "不含学生信息栏";
}

public sealed class AppSettings
{
    public bool OnboardingCompleted { get; set; }
    public string DefaultTextbookVersion { get; set; } = "人教版";
    public string DefaultStage { get; set; } = "初三上";
    public DateTime StageAnchorDate { get; set; } = DateTime.Today;
    public string AccentColor { get; set; } = "#2F6FE4";
    public string CountdownColor { get; set; } = "#D97706";
    public List<string> RecentStages { get; set; } = [];
    public List<string> RecentVersions { get; set; } = [];
    public int FocusMinutes { get; set; } = 25;
    public int ShortBreakMinutes { get; set; } = 5;
    public int LongBreakMinutes { get; set; } = 15;
    public int PomodoroRoundsBeforeLongBreak { get; set; } = 4;
}

public sealed record UpdateLogEntry(string Version, string Date, string Description);
