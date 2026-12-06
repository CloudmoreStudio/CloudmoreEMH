using System.Reflection;
using CloudmoreEMH.Models;

namespace CloudmoreEMH.Services;

public static class AppInfo
{
    public const string ChineseName = "云墨研题";
    public const string EnglishName = "CloudmoreEMH";
    public const string FullEnglishName = "CloudmoreExamMistakeHelper";
    public const string Company = "SangMoL · Cloudmore Studio";
    public const string Copyright = "© 2026 SangMoL · Cloudmore Studio";

    public static string Version
    {
        get
        {
            var value = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
            return $"{value.Major}.{value.Minor}.{value.Build}";
        }
    }

    public static string Title => $"{ChineseName} · {EnglishName} · v{Version}";

    public static IReadOnlyList<UpdateLogEntry> UpdateLogs { get; } =
    [
        new("1.0.2", "2026-12-06", "开发者信息固定为 SangMoL 并加入 SangMoL 代码签名与本地信任证书；成品改为固定文件夹交付，避免 zip 再次被下载标记拦截；启动时自动预创建数据/试卷目录，并在试卷目录不可写时自动回退到“文档”或临时目录，同时提供另存为 Word 的兜底。"),
        new("1.0.1", "2026-12-06", "修复部分电脑首次启动时被 SmartScreen 拦截后闪退的问题：窗口定位延后到界面加载完成，关闭 Release ReadyToRun，补充启动日志与一键启动脚本，并完善“先完整解压再运行”的说明。"),
        new("1.0.0", "2026-12-06", "首个正式版本：完成主页、导入题目、题目库、快速组卷、历史组卷、番茄钟与设置；内置 1210 句励志语和教材单元目录；支持费曼复习提醒、选择题选项乱序、答案逐字比对与 Word 试卷生成。")
    ];
}

public static class AppPaths
{
    public const string FolderName = "CloudmoreEMH";
    private static readonly object Sync = new();
    private static string? _root;
    private static string? _papers;
    private static string? _images;
    private static string? _logs;

    public static string Root
    {
        get
        {
            lock (Sync)
            {
                if (_root is not null) return _root;
                _root = ResolveWritableRoot();
                return _root;
            }
        }
    }

    public static string SettingsFile => Path.Combine(Root, "settings.json");
    public static string QuestionsFile => Path.Combine(Root, "questions.json");
    public static string PapersFile => Path.Combine(Root, "papers.json");
    public static string CountdownsFile => Path.Combine(Root, "countdowns.json");
    public static string ImagesFolder => ResolveSubfolder("Images", ref _images);
    public static string PapersFolder => ResolveSubfolder("Papers", ref _papers);
    public static string LogsFolder => ResolveSubfolder("Logs", ref _logs);
    public static string TemplateFile => Path.Combine(AppContext.BaseDirectory, "Assets", "试卷模板.docx");
    public static string DataFolder => Path.Combine(AppContext.BaseDirectory, "Assets", "Data");

    public static string EnsureFolder(string path)
    {
        Directory.CreateDirectory(path);
        return path;
    }

    public static void WriteCrashLog(string name, Exception exception)
    {
        try
        {
            var path = Path.Combine(LogsFolder, $"{name}-{DateTime.Now:yyyyMMdd-HHmmss}.log");
            File.WriteAllText(path, exception.ToString());
        }
        catch
        {
            // Logging must never break the app.
        }
    }

    public static void StartupTrace(string message)
    {
        try
        {
            File.AppendAllText(Path.Combine(Root, "startup.log"),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  {message}{Environment.NewLine}");
        }
        catch
        {
            // Tracing is best-effort.
        }
    }

    public static string SafeFileName(string? name, string fallback = "试卷")
    {
        var value = string.IsNullOrWhiteSpace(name) ? fallback : name.Trim();
        foreach (var invalid in Path.GetInvalidFileNameChars()) value = value.Replace(invalid, '_');
        value = value.Replace('\\', '_').Replace('/', '_').Trim();
        if (value.Length > 60) value = value[..60];
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    private static string ResolveWritableRoot()
    {
        var candidates = new List<string>();
        var overridden = Environment.GetEnvironmentVariable("CLOUDMORE_EMH_HOME");
        if (!string.IsNullOrWhiteSpace(overridden))
        {
            try { candidates.Add(Path.GetFullPath(overridden)); }
            catch { /* Ignore malformed overrides. */ }
        }

        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(local)) candidates.Add(Path.Combine(local, FolderName));
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (!string.IsNullOrWhiteSpace(documents)) candidates.Add(Path.Combine(documents, FolderName));
        candidates.Add(Path.Combine(Path.GetTempPath(), FolderName));
        candidates.Add(Path.Combine(AppContext.BaseDirectory, "Data"));

        foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (CanWrite(candidate)) return candidate;
        }
        return Path.Combine(Path.GetTempPath(), FolderName);
    }

    private static string ResolveSubfolder(string name, ref string? cache)
    {
        lock (Sync)
        {
            if (cache is not null) return cache;
            var candidates = new List<string> { Path.Combine(Root, name) };
            var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (!string.IsNullOrWhiteSpace(documents))
                candidates.Add(Path.Combine(documents, FolderName, name));
            candidates.Add(Path.Combine(Path.GetTempPath(), FolderName, name));

            foreach (var candidate in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (CanWrite(candidate))
                {
                    cache = candidate;
                    return candidate;
                }
            }

            cache = candidates[^1];
            try { Directory.CreateDirectory(cache); } catch { }
            return cache;
        }
    }

    private static bool CanWrite(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            var probe = Path.Combine(path, $".write-test-{Guid.NewGuid():N}");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
