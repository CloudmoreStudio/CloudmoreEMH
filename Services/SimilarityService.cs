using System.Globalization;
using System.Text;

namespace CloudmoreEMH.Services;

public sealed record DiffSpan(string Text, bool Correct, bool Ignored);

public sealed record DiffResult(
    string UserText,
    string AnswerText,
    double Accuracy,
    int MatchedCount,
    int UserCount,
    int AnswerCount,
    IReadOnlyList<DiffSpan> UserSpans)
{
    public bool IsExact => UserCount > 0 && MatchedCount == UserCount && MatchedCount == AnswerCount;
    public bool IsPerfect => Accuracy >= 99.999;
}

public static class SimilarityService
{
    public static DiffResult Compare(string? userText, string? answerText)
    {
        var user = userText ?? "";
        var answer = answerText ?? "";
        var userElements = ToElements(user);
        var answerElements = ToElements(answer);
        var n = userElements.Count;
        var m = answerElements.Count;

        var dp = new int[n + 1, m + 1];
        for (var i = 1; i <= n; i++)
        {
            for (var j = 1; j <= m; j++)
            {
                dp[i, j] = string.Equals(userElements[i - 1], answerElements[j - 1], StringComparison.OrdinalIgnoreCase)
                    ? dp[i - 1, j - 1] + 1
                    : Math.Max(dp[i - 1, j], dp[i, j - 1]);
            }
        }

        var matched = new bool[n];
        var x = n;
        var y = m;
        while (x > 0 && y > 0)
        {
            if (string.Equals(userElements[x - 1], answerElements[y - 1], StringComparison.OrdinalIgnoreCase))
            {
                matched[x - 1] = true;
                x--;
                y--;
            }
            else if (dp[x - 1, y] >= dp[x, y - 1])
            {
                x--;
            }
            else
            {
                y--;
            }
        }

        var lcs = dp[n, m];
        var accuracy = n + m == 0 ? 100 : Math.Round(2.0 * lcs / (n + m) * 100, 1);

        var spans = new List<DiffSpan>();
        var elementIndex = 0;
        var buffer = new StringBuilder();
        bool? current = null;
        foreach (var element in userElements)
        {
            if (element is "\r" or "\n")
            {
                if (buffer.Length > 0)
                {
                    spans.Add(new DiffSpan(buffer.ToString(), current == true, false));
                    buffer.Clear();
                }
                spans.Add(new DiffSpan("\n", true, true));
                continue;
            }
            if (string.IsNullOrWhiteSpace(element))
            {
                if (buffer.Length > 0)
                {
                    spans.Add(new DiffSpan(buffer.ToString(), current == true, false));
                    buffer.Clear();
                }
                spans.Add(new DiffSpan(element, true, true));
                current = null;
                continue;
            }
            var correct = matched[elementIndex];
            elementIndex++;
            if (current is null || current == correct)
            {
                buffer.Append(element);
                current = correct;
            }
            else
            {
                spans.Add(new DiffSpan(buffer.ToString(), current == true, false));
                buffer.Clear();
                buffer.Append(element);
                current = correct;
            }
        }
        if (buffer.Length > 0) spans.Add(new DiffSpan(buffer.ToString(), current == true, false));

        return new DiffResult(user, answer, accuracy, lcs, n, m, spans);
    }

    public static string NormalizeForCompare(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var builder = new StringBuilder();
        foreach (var element in ToElements(text.Trim()))
        {
            if (string.IsNullOrWhiteSpace(element)) continue;
            builder.Append(element.ToLowerInvariant());
        }
        return builder.ToString();
    }

    public static bool? ParseTruthValue(string? text)
    {
        var normalized = NormalizeForCompare(text)
            .Replace("。", "").Replace(".", "").Replace("！", "").Replace("!", "");
        if (normalized is "正确" or "对" or "是" or "true" or "t" or "√" or "yes" or "y" or "√正确")
            return true;
        if (normalized is "错误" or "错" or "否" or "false" or "f" or "×" or "x" or "no" or "n" or "不正确")
            return false;
        return null;
    }

    public static string AccuracyText(double accuracy) => $"{accuracy:0.#}%";

    public static string GradeHint(double accuracy) => accuracy switch
    {
        >= 99.9 => "完全正确，答得漂亮！",
        >= 80 => "掌握得不错，再检查一下细节。",
        >= 60 => "思路接近了，把遗漏的部分补齐。",
        >= 30 => "还有明显差距，回到知识点重新梳理。",
        _ => "别灰心，先把答案拆成几个关键词再试一次。"
    };

    private static List<string> ToElements(string text)
    {
        var list = new List<string>(text.Length);
        var enumerator = StringInfo.GetTextElementEnumerator(text);
        while (enumerator.MoveNext()) list.Add(enumerator.GetTextElement());
        return list;
    }
}
