using System.Text.Json;

namespace CloudmoreEMH.Services;

public static class QuoteService
{
    private static readonly Lazy<string[]> Quotes = new(Load);
    private static string? _last;

    public static int Count => Quotes.Value.Length;

    public static string Next()
    {
        var quotes = Quotes.Value;
        if (quotes.Length == 0) return "今天的努力，会在未来某一天回馈你。";
        if (quotes.Length == 1) return quotes[0];
        string value;
        do
        {
            value = quotes[Random.Shared.Next(quotes.Length)];
        } while (value == _last);
        _last = value;
        return value;
    }

    private static string[] Load()
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "Data", "quotes.json");
            if (File.Exists(path))
            {
                var list = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(path));
                if (list is { Count: > 0 })
                    return list.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToArray();
            }
        }
        catch (Exception ex)
        {
            AppPaths.WriteCrashLog("quotes", ex);
        }
        return
        [
            "今天的努力，会在未来某一天回馈你。",
            "把每一道错题，变成向上的台阶。",
            "慢慢来，比较快；坚持下去，你会看见答案。",
            "你走过的每一步，都算数。",
            "星光不问赶路人，时光不负有心人。"
        ];
    }
}
