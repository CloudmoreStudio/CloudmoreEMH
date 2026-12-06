using System.Text.Json;

namespace CloudmoreEMH.Services;

public sealed class CurriculumCatalogData
{
    public List<string> Subjects { get; set; } = [];
    public Dictionary<string, List<string>> Versions { get; set; } = [];
    public Dictionary<string, List<string>> Units { get; set; } = [];
}

public static class CurriculumCatalog
{
    private static readonly Lazy<CurriculumCatalogData> Data = new(Load);
    private static readonly Dictionary<string, string[]> FallbackTopics = new()
    {
        ["语文"] = ["语言文字积累", "阅读理解", "古诗文赏析", "写作表达", "名著阅读", "综合性学习"],
        ["数学"] = ["数与式", "方程与不等式", "函数", "几何图形", "统计与概率", "综合实践"],
        ["英语"] = ["词汇与语音", "语法聚焦", "阅读理解", "听说训练", "写作表达", "综合复习"],
        ["政治"] = ["成长的节拍", "友谊与成长", "师长情谊", "生命的思考", "法治教育", "社会责任"],
        ["历史"] = ["史前时期", "夏商周时期", "秦汉时期", "三国两晋南北朝", "隋唐时期", "近代中国"],
        ["生物"] = ["生物体的结构", "生物与环境", "生物圈中的绿色植物", "人体生理", "动物的行为", "生物的多样性"],
        ["地理"] = ["地球与地图", "陆地和海洋", "天气与气候", "居民与聚落", "区域地理", "乡土地理"],
        ["物理"] = ["机械运动", "声现象", "物态变化", "光现象", "质量与密度", "电与磁"],
        ["化学"] = ["走进化学世界", "空气与氧气", "物质构成的奥秘", "水与溶液", "化学方程式", "酸碱盐"]
    };

    public static string[] Subjects => Data.Value.Subjects.Count > 0
        ? [.. Data.Value.Subjects]
        : Models.SubjectPalette.Subjects;

    public static string[] Stages => StageProgression.Stages;

    public static IReadOnlyList<string> VersionsFor(string? subject)
    {
        if (string.IsNullOrWhiteSpace(subject))
        {
            return Data.Value.Versions.Values.SelectMany(x => x)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x)
                .ToList();
        }
        if (Data.Value.Versions.TryGetValue(subject, out var list)) return list;
        return [];
    }

    public static IReadOnlyList<string> AllVersions => Data.Value.Versions.Values.SelectMany(x => x)
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .OrderBy(x => x)
        .ToList();

    public static IReadOnlyList<string> UnitsFor(string? subject, string? stage, string? version)
    {
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(stage) || string.IsNullOrWhiteSpace(version))
            return [];
        var canonicalStage = StageProgression.Canonicalize(stage);
        foreach (var key in new[] { $"{subject}|{stage}|{version}", $"{subject}|{canonicalStage}|{version}" })
        {
            if (Data.Value.Units.TryGetValue(key, out var units) && units.Count > 0) return units;
        }
        var topics = FallbackTopics.TryGetValue(subject, out var value) ? value : FallbackTopics["数学"];
        return topics.Select((topic, i) => $"第{ToChineseNumber(i + 1)}单元 {topic}").ToList();
    }

    public static string DefaultVersionFor(string? subject)
    {
        var versions = VersionsFor(subject);
        if (versions.Count == 0) return "人教版";
        return versions.Contains("人教版") ? "人教版" : versions[0];
    }

    public static bool IsVersionAvailable(string? subject, string? version)
    {
        if (string.IsNullOrWhiteSpace(version)) return false;
        var versions = VersionsFor(subject);
        return versions.Count == 0 || versions.Contains(version);
    }

    public static string ToChineseNumber(int value)
    {
        string[] digits = ["零", "一", "二", "三", "四", "五", "六", "七", "八", "九"];
        if (value <= 0) return "零";
        if (value < 10) return digits[value];
        if (value == 10) return "十";
        if (value < 20) return "十" + digits[value % 10];
        return digits[value / 10] + "十" + (value % 10 == 0 ? "" : digits[value % 10]);
    }

    private static CurriculumCatalogData Load()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Data", "curriculum.json");
            if (File.Exists(path))
            {
                var data = JsonSerializer.Deserialize<CurriculumCatalogData>(File.ReadAllText(path),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (data is not null && data.Versions.Count > 0) return data;
            }
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("curriculum", ex);
        }
        return BuildFallback();
    }

    private static CurriculumCatalogData BuildFallback()
    {
        var subjects = Models.SubjectPalette.Subjects.ToList();
        var versions = subjects.ToDictionary(s => s, _ => new List<string> { "人教版" });
        var units = new Dictionary<string, List<string>>();
        foreach (var subject in subjects)
        {
            foreach (var stage in StageProgression.Stages)
            {
                var topics = FallbackTopics[subject];
                units[$"{subject}|{stage}|人教版"] = topics.Select((topic, i) =>
                    $"第{ToChineseNumber(i + 1)}单元 {topic}").ToList();
            }
        }
        return new CurriculumCatalogData { Subjects = subjects, Versions = versions, Units = units };
    }
}
