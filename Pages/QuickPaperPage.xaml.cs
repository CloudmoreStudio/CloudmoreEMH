using System.Collections.ObjectModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using CloudmoreEMH.Models;
using CloudmoreEMH.Services;
using Windows.UI;

namespace CloudmoreEMH.Pages;

public sealed partial class QuickPaperPage : Page
{
    private readonly ObservableCollection<QuestionItem> _selected = [];
    private ExamPaper? _savedPaper;
    private bool _initialized;

    public QuickPaperPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Disabled;
        Loaded += QuickPaperPage_Loaded;
        SelectedItems.ItemsSource = _selected;
    }

    private void QuickPaperPage_Loaded(object sender, RoutedEventArgs e)
    {
        if (_initialized) return;
        _initialized = true;
        PaperSubjectBox.ItemsSource = new[] { "综合" }.Concat(SubjectPalette.Subjects).ToList();
        PaperSubjectBox.SelectedIndex = 0;
        PaperStageBox.ItemsSource = StageProgression.Stages;
        var currentStage = StageProgression.CurrentAutoStage(
            App.State.Settings.DefaultStage, App.State.Settings.StageAnchorDate);
        var defaultStage = StageProgression.Canonicalize(currentStage);
        PaperStageBox.SelectedItem = StageProgression.Stages.Contains(defaultStage) ? defaultStage : StageProgression.Stages[0];
        PaperVersionBox.ItemsSource = new[] { "不指定教材" };
        PaperVersionBox.SelectedItem = "不指定教材";
        PaperVersionBox.IsEnabled = false;
        PaperUnitBox.ItemsSource = new[] { "不指定单元" };
        PaperUnitBox.SelectedItem = null;
        PaperUnitBox.IsEnabled = false;
        AvailableSubjectBox.ItemsSource = new[] { "全部科目" }.Concat(SubjectPalette.Subjects).ToList();
        AvailableSubjectBox.SelectedIndex = 0;
        RefreshSelected();
        RefreshAvailable();
        DispatcherQueue.TryEnqueue(ConsumePendingQuestion);
    }

    public void ActivatePendingQuestion() => DispatcherQueue.TryEnqueue(ConsumePendingQuestion);

    private void ConsumePendingQuestion()
    {
        if (App.MainWindow is not MainWindow main) return;
        var id = main.ConsumePendingPaperQuestion();
        if (string.IsNullOrWhiteSpace(id)) return;
        AddQuestionById(id);
    }

    private void PaperSubject_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_initialized) return;
        if (PaperSubjectBox.SelectedItem is string subject && subject != "综合")
        {
            var versions = new List<string> { "不指定教材" };
            versions.AddRange(CurriculumCatalog.VersionsFor(subject));
            PaperVersionBox.ItemsSource = versions;
            var preferred = App.State.Settings.DefaultTextbookVersion;
            PaperVersionBox.SelectedItem = versions.Contains(preferred) ? preferred : "不指定教材";
            PaperVersionBox.IsEnabled = true;
        }
        else
        {
            PaperVersionBox.ItemsSource = new[] { "不指定教材" };
            PaperVersionBox.SelectedItem = "不指定教材";
            PaperVersionBox.IsEnabled = false;
            PaperUnitBox.ItemsSource = new[] { "不指定单元" };
            PaperUnitBox.SelectedItem = null;
            PaperUnitBox.IsEnabled = false;
        }
        RefreshUnits();
    }

    private void PaperStage_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_initialized) RefreshUnits();
    }

    private void PaperVersion_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_initialized) RefreshUnits();
    }

    private void RefreshUnits()
    {
        if (PaperSubjectBox.SelectedItem is not string subject || subject == "综合" ||
            PaperStageBox.SelectedItem is not string stage ||
            PaperVersionBox.SelectedItem is not string version || version == "不指定教材")
        {
            PaperUnitBox.ItemsSource = new[] { "不指定单元" };
            PaperUnitBox.SelectedItem = null;
            PaperUnitBox.IsEnabled = false;
            return;
        }
        var units = new List<string> { "不指定单元" };
        units.AddRange(CurriculumCatalog.UnitsFor(subject, stage, version));
        var old = PaperUnitBox.SelectedItem as string;
        PaperUnitBox.ItemsSource = units;
        PaperUnitBox.IsEnabled = units.Count > 1;
        PaperUnitBox.SelectedItem = old is not null && units.Contains(old) ? old : "不指定单元";
    }

    private void RefreshSelected()
    {
        SelectedCountText.Text = $"{_selected.Count} 道";
        SelectedCountBadge.Text = $"已选 {_selected.Count} 题";
        SelectedEmptyPanel.Visibility = _selected.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RefreshAvailable()
    {
        var subject = AvailableSubjectBox.SelectedItem as string;
        if (subject == "全部科目") subject = null;
        var search = SimilarityService.NormalizeForCompare(QuestionSearchBox.Text);
        var selectedIds = _selected.Select(x => x.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var list = App.State.Questions
            .Where(q => !selectedIds.Contains(q.Id))
            .Where(q => subject is null || q.Subject == subject)
            .Where(q => string.IsNullOrWhiteSpace(search)
                        || SimilarityService.NormalizeForCompare(q.Content).Contains(search)
                        || SimilarityService.NormalizeForCompare(q.KnowledgePoint).Contains(search))
            .OrderByDescending(q => q.CreatedAt)
            .ToList();
        AvailableList.ItemsSource = list;
        AvailableCountText.Text = $"可从题库添加 {list.Count} 道题";
    }

    private void AvailableSubject_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_initialized) RefreshAvailable();
    }

    private void QuestionSearch_Changed(object sender, TextChangedEventArgs e)
    {
        if (_initialized) RefreshAvailable();
    }

    private void AddQuestion_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string id) AddQuestionById(id);
    }

    private void AddQuestionById(string id)
    {
        var question = App.State.FindQuestion(id);
        if (question is null || _selected.Any(x => x.Id == id)) return;
        _selected.Add(question);
        RefreshSelected();
        RefreshAvailable();
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string id) return;
        var question = _selected.FirstOrDefault(x => x.Id == id);
        if (question is null) return;
        _selected.Remove(question);
        RefreshSelected();
        RefreshAvailable();
    }

    private void MoveUp_Click(object sender, RoutedEventArgs e) => MoveQuestion(sender, -1);

    private void MoveDown_Click(object sender, RoutedEventArgs e) => MoveQuestion(sender, 1);

    private void MoveQuestion(object sender, int delta)
    {
        if ((sender as FrameworkElement)?.Tag is not string id) return;
        var index = _selected.ToList().FindIndex(x => x.Id == id);
        if (index < 0) return;
        var target = index + delta;
        if (target < 0 || target >= _selected.Count) return;
        _selected.Move(index, target);
    }

    private void Shuffle_Click(object sender, RoutedEventArgs e)
    {
        if (_selected.Count < 2)
        {
            ShowStatus("无需排序", "至少添加两道题后才能随机排序。", InfoBarSeverity.Informational);
            return;
        }
        var shuffled = _selected.OrderBy(_ => Random.Shared.Next()).ToList();
        _selected.Clear();
        foreach (var question in shuffled) _selected.Add(question);
        ShowStatus("已随机排序", $"已重新排列 {_selected.Count} 道题。", InfoBarSeverity.Success);
    }

    private void GoAdd_Click(object sender, RoutedEventArgs e)
    {
        QuestionSearchBox.Focus(FocusState.Programmatic);
    }

    private void SaveOnly_Click(object sender, RoutedEventArgs e)
    {
        if (!PersistPaper(showStatus: false)) return;
        ShowStatus("已保存到历史组卷", "试卷配置已保存，可以稍后在历史组卷中再次下载 Word 文档。", InfoBarSeverity.Success,
            "查看历史组卷", () => (App.MainWindow as MainWindow)?.NavigateTo("history"));
    }

    private async void Generate_Click(object sender, RoutedEventArgs e)
    {
        if (!PersistPaper(showStatus: false) || _savedPaper is null) return;
        var safeName = AppPaths.SafeFileName(_savedPaper.Name);
        var path = Path.Combine(AppPaths.PapersFolder, $"{safeName}_{DateTime.Now:yyyyMMdd-HHmmssfff}.docx");
        try
        {
            DocxExporter.Generate(_savedPaper, path);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            AppPaths.WriteCrashLog("generate-paper-access", ex);
            var fallback = await FilePickerHelper.PickSaveDocxAsync(_savedPaper.Name);
            if (string.IsNullOrWhiteSpace(fallback))
            {
                ShowStatus("保存目录不可写", $"无法写入 {AppPaths.PapersFolder}。请检查杀毒软件/受控文件夹访问权限，或使用“另存为”选择其他目录。", InfoBarSeverity.Error);
                return;
            }
            try
            {
                DocxExporter.Generate(_savedPaper, fallback);
                path = fallback;
                ShowStatus("Word 试卷已生成", $"默认目录不可写，已保存到你选择的文件：{path}", InfoBarSeverity.Success,
                    "打开试卷", () => FilePickerHelper.OpenPath(path));
            }
            catch (Exception saveEx)
            {
                AppPaths.WriteCrashLog("generate-paper-fallback", saveEx);
                ShowStatus("生成失败", saveEx.Message, InfoBarSeverity.Error);
                return;
            }
            _savedPaper.LastGeneratedAt = DateTime.Now;
            _savedPaper.LastGeneratedPath = path;
            App.State.UpdatePaper(_savedPaper);
            return;
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("generate-paper", ex);
            ShowStatus("生成失败", ex.Message, InfoBarSeverity.Error);
            return;
        }

        _savedPaper.LastGeneratedAt = DateTime.Now;
        _savedPaper.LastGeneratedPath = path;
        App.State.UpdatePaper(_savedPaper);
        ShowStatus("Word 试卷已生成", $"文件已保存到：{path}", InfoBarSeverity.Success,
            "打开试卷", () => FilePickerHelper.OpenPath(path));
    }

    private bool PersistPaper(bool showStatus)
    {
        if (PaperNameBox.Text.Trim().Length == 0)
        {
            ShowStatus("请填写试卷名称", "试卷名称会显示在 Word 文档第一行。", InfoBarSeverity.Warning);
            return false;
        }
        if (_selected.Count == 0)
        {
            ShowStatus("还没有题目", "请先从题库添加至少一道题。", InfoBarSeverity.Warning);
            return false;
        }
        if (PaperSubjectBox.SelectedItem is not string subject)
        {
            ShowStatus("请选择科目", "科目可以选择“综合”。", InfoBarSeverity.Warning);
            return false;
        }

        var stage = PaperStageBox.SelectedItem as string ?? "";
        var version = PaperSubjectBox.SelectedItem as string == "综合" ? "" : PaperVersionBox.SelectedItem as string;
        if (version == "不指定教材") version = "";
        var unit = PaperSubjectBox.SelectedItem as string == "综合" ? "" : PaperUnitBox.SelectedItem as string;
        if (unit == "不指定单元") unit = "";

        if (_savedPaper is null)
        {
            _savedPaper = new ExamPaper();
            ApplyEditor(_savedPaper, subject, stage, version ?? "", unit ?? "");
            App.State.AddPaper(_savedPaper);
        }
        else
        {
            ApplyEditor(_savedPaper, subject, stage, version ?? "", unit ?? "");
            App.State.UpdatePaper(_savedPaper);
        }
        if (showStatus)
            ShowStatus("已保存", "试卷已保存到历史组卷。", InfoBarSeverity.Success);
        return true;
    }

    private void ApplyEditor(ExamPaper paper, string subject, string stage, string version, string unit)
    {
        paper.Name = PaperNameBox.Text.Trim();
        paper.Subject = subject;
        paper.Stage = stage;
        paper.TextbookVersion = version;
        paper.Unit = unit;
        paper.KnowledgePoint = KnowledgeBox.Text.Trim();
        paper.IncludeStudentInfo = StudentInfoCheck.IsChecked == true;
        paper.Questions = _selected.Select(x => x.CloneForPaper()).ToList();
        if (paper.CreatedAt == default) paper.CreatedAt = DateTime.Now;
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
