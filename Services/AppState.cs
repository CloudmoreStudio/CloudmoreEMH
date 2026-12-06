using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using CloudmoreEMH.Models;

namespace CloudmoreEMH.Services;

public sealed class AppState
{
    private static readonly JsonSerializerOptions JsonOptions = CreateOptions();

    public static AppState Current { get; } = new();

    public ObservableCollection<QuestionItem> Questions { get; } = [];
    public ObservableCollection<CountdownItem> Countdowns { get; } = [];
    public ObservableCollection<ExamPaper> Papers { get; } = [];
    public AppSettings Settings { get; private set; } = new();

    public event EventHandler? QuestionsChanged;
    public event EventHandler? CountdownsChanged;
    public event EventHandler? PapersChanged;
    public event EventHandler? SettingsChanged;

    private AppState()
    {
    }

    public static JsonSerializerOptions CreateOptions() => new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public void LoadInitial()
    {
        Settings = Load<AppSettings>(AppPaths.SettingsFile) ?? new AppSettings();
        NormalizeSettings();

        var questions = Load<List<QuestionItem>>(AppPaths.QuestionsFile) ?? [];
        foreach (var question in questions.Where(q => !string.IsNullOrWhiteSpace(q.Id)))
        {
            question.Options ??= [];
            question.ImagePaths ??= [];
            Questions.Add(question);
        }

        var countdowns = Load<List<CountdownItem>>(AppPaths.CountdownsFile) ?? [];
        foreach (var item in countdowns.Where(c => !string.IsNullOrWhiteSpace(c.Title))) Countdowns.Add(item);

        var papers = Load<List<ExamPaper>>(AppPaths.PapersFile) ?? [];
        foreach (var paper in papers.Where(p => !string.IsNullOrWhiteSpace(p.Id)))
        {
            paper.Questions ??= [];
            Papers.Add(paper);
        }
    }

    public QuestionItem? FindQuestion(string? id) =>
        string.IsNullOrWhiteSpace(id) ? null : Questions.FirstOrDefault(q => q.Id == id);

    public ExamPaper? FindPaper(string? id) =>
        string.IsNullOrWhiteSpace(id) ? null : Papers.FirstOrDefault(p => p.Id == id);

    public IReadOnlyList<QuestionItem> DueReviewQuestions(DateTime today)
    {
        var end = today.Date.AddDays(1);
        return Questions
            .Where(q => q.ReviewEnabled && q.CanReview && q.NextReviewAt is not null && q.NextReviewAt.Value < end)
            .OrderBy(q => q.NextReviewAt)
            .ToList();
    }

    public void AddQuestion(QuestionItem question)
    {
        Questions.Insert(0, question);
        SaveQuestions();
        AddRecentVersion(question.TextbookVersion);
        AddRecentStage(question.Stage);
        QuestionsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SaveQuestion(QuestionItem question)
    {
        if (!Questions.Contains(question)) Questions.Add(question);
        SaveQuestions();
        QuestionsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void DeleteQuestion(QuestionItem question)
    {
        if (!Questions.Remove(question)) return;
        SaveQuestions();
        QuestionsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ToggleFavorite(QuestionItem question)
    {
        question.IsFavorite = !question.IsFavorite;
        SaveQuestions();
        QuestionsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void RecordReview(QuestionItem question, double accuracy)
    {
        var intervalDays = question.ReviewCount switch
        {
            <= 0 => 1,
            1 => 2,
            2 => 4,
            3 => 7,
            4 => 15,
            5 => 30,
            6 => 60,
            _ => 120
        };
        question.ReviewCount++;
        question.LastReviewedAt = DateTime.Now;
        question.LastAccuracy = Math.Clamp(accuracy, 0, 100);
        question.NextReviewAt = question.ReviewEnabled ? DateTime.Today.AddDays(intervalDays) : null;
        SaveQuestions();
        QuestionsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void RateQuestion(QuestionItem question, int rating)
    {
        question.LastRating = Math.Clamp(rating, 1, 5);
        SaveQuestions();
        QuestionsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SaveQuestions() => Save(AppPaths.QuestionsFile, Questions.ToList());

    public void AddCountdown(CountdownItem countdown)
    {
        Countdowns.Add(countdown);
        SaveCountdowns();
    }

    public void UpdateCountdown(CountdownItem countdown)
    {
        SaveCountdowns();
        CountdownsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void DeleteCountdown(CountdownItem countdown)
    {
        Countdowns.Remove(countdown);
        SaveCountdowns();
    }

    public void SaveCountdowns()
    {
        Save(AppPaths.CountdownsFile, Countdowns.ToList());
        CountdownsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void AddPaper(ExamPaper paper)
    {
        Papers.Insert(0, paper);
        SavePapers();
        PapersChanged?.Invoke(this, EventArgs.Empty);
    }

    public void UpdatePaper(ExamPaper paper)
    {
        SavePapers();
        PapersChanged?.Invoke(this, EventArgs.Empty);
    }

    public void DeletePaper(ExamPaper paper)
    {
        Papers.Remove(paper);
        SavePapers();
    }

    public void SavePapers()
    {
        Save(AppPaths.PapersFile, Papers.ToList());
        PapersChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SaveSettings()
    {
        NormalizeSettings();
        Save(AppPaths.SettingsFile, Settings);
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetDefaultStage(string stage)
    {
        if (string.IsNullOrWhiteSpace(stage)) return;
        Settings.DefaultStage = StageProgression.Canonicalize(stage);
        Settings.StageAnchorDate = DateTime.Today;
        SaveSettings();
    }

    public void AddRecentStage(string? stage)
    {
        if (string.IsNullOrWhiteSpace(stage)) return;
        var canonical = StageProgression.Canonicalize(stage);
        Settings.RecentStages.RemoveAll(x => string.Equals(x, canonical, StringComparison.OrdinalIgnoreCase));
        Settings.RecentStages.Insert(0, canonical);
        if (Settings.RecentStages.Count > 6) Settings.RecentStages.RemoveRange(6, Settings.RecentStages.Count - 6);
        SaveSettings();
    }

    public void AddRecentVersion(string? version)
    {
        if (string.IsNullOrWhiteSpace(version)) return;
        version = version.Trim();
        Settings.RecentVersions.RemoveAll(x => string.Equals(x, version, StringComparison.OrdinalIgnoreCase));
        Settings.RecentVersions.Insert(0, version);
        if (Settings.RecentVersions.Count > 6) Settings.RecentVersions.RemoveRange(6, Settings.RecentVersions.Count - 6);
        SaveSettings();
    }

    private void NormalizeSettings()
    {
        Settings.RecentStages ??= [];
        Settings.RecentVersions ??= [];
        if (string.IsNullOrWhiteSpace(Settings.DefaultStage)) Settings.DefaultStage = "初三上";
        Settings.DefaultStage = StageProgression.Canonicalize(Settings.DefaultStage);
        if (Settings.StageAnchorDate == default) Settings.StageAnchorDate = DateTime.Today;
        if (string.IsNullOrWhiteSpace(Settings.DefaultTextbookVersion)) Settings.DefaultTextbookVersion = "人教版";
        if (!ThemeManager.IsValidColor(Settings.AccentColor)) Settings.AccentColor = ThemeManager.DefaultAccent;
        if (!ThemeManager.IsValidColor(Settings.CountdownColor)) Settings.CountdownColor = ThemeManager.DefaultCountdown;
        Settings.FocusMinutes = Math.Clamp(Settings.FocusMinutes, 1, 180);
        Settings.ShortBreakMinutes = Math.Clamp(Settings.ShortBreakMinutes, 1, 60);
        Settings.LongBreakMinutes = Math.Clamp(Settings.LongBreakMinutes, 1, 120);
        Settings.PomodoroRoundsBeforeLongBreak = Math.Clamp(Settings.PomodoroRoundsBeforeLongBreak, 1, 12);
    }

    private static T? Load<T>(string path) where T : class
    {
        try
        {
            if (!File.Exists(path)) return null;
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), JsonOptions);
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("load", ex);
            return null;
        }
    }

    private static void Save<T>(string path, T value)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(value, JsonOptions));
            File.Move(temp, path, true);
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("save", ex);
        }
    }
}
