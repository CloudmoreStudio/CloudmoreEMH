using System.Globalization;

namespace CloudmoreEMH.Services;

public static class StageProgression
{
    public static readonly string[] Grades =
    [
        "一年级", "二年级", "三年级", "四年级", "五年级", "六年级",
        "初一", "初二", "初三", "高一", "高二", "高三"
    ];

    public static readonly string[] Stages = BuildStages();

    private static string[] BuildStages()
    {
        var list = new List<string>(24);
        foreach (var grade in Grades)
        {
            list.Add(grade + "上");
            list.Add(grade + "下");
        }
        return [.. list];
    }

    public static bool IsValidStage(string? stage) => Parse(stage) is not null;

    public static string Canonicalize(string? stage)
    {
        var state = Parse(stage);
        return state is null ? "初三上" : Format(state.Value.Grade, state.Value.Term, false);
    }

    public static string CurrentAutoStage(string anchorStage, DateTime anchorDate, DateTime? now = null)
    {
        var state = Parse(anchorStage);
        if (state is null) return anchorStage;
        var from = anchorDate.Date;
        var to = (now ?? DateTime.Today).Date;
        if (to <= from) return Format(state.Value);
        state = Advance(state.Value, from, to);
        return Format(state.Value);
    }

    public static string SuggestInitialStage(DateTime? now = null)
    {
        var date = now ?? DateTime.Today;
        var month = date.Month;
        // A sensible first-run default that matches the school calendar.
        var grade = month switch
        {
            >= 9 => 8,   // 初三上
            >= 3 => 8,   // 初三下
            _ => 8
        };
        var term = month is >= 9 or 1 or 2 ? 0 : 1;
        return Format(new StageState(grade, term, false));
    }

    public static (DateTime Date, string Stage)? NextTransition(string stage, DateTime? now = null)
    {
        var parsed = Parse(stage);
        if (parsed is null) return null;
        var state = parsed.Value;
        var today = (now ?? DateTime.Today).Date;
        var cursor = new DateTime(today.Year, today.Month, 1);
        for (var i = 0; i < 24; i++)
        {
            cursor = cursor.AddMonths(1);
            var next = ApplyMonth(state, cursor.Month);
            if (!next.Equals(state))
                return (cursor, Format(next));
            state = next;
        }
        return null;
    }

    public static (DateTime Date, string Stage) DescribeSemester(string anchorStage, DateTime anchorDate, DateTime? now = null)
    {
        var current = CurrentAutoStage(anchorStage, anchorDate, now);
        var transition = NextTransition(current, now);
        return transition is null ? (DateTime.MaxValue, current) : transition.Value;
    }

    private static StageState Advance(StageState state, DateTime from, DateTime to)
    {
        var cursor = new DateTime(from.Year, from.Month, 1);
        while (true)
        {
            cursor = cursor.AddMonths(1);
            if (cursor > to) break;
            state = ApplyMonth(state, cursor.Month);
        }
        return state;
    }

    private static StageState ApplyMonth(StageState state, int month)
    {
        return month switch
        {
            1 when !state.Prep && state.Term == 0 => state with { Term = 1, Prep = true },
            3 when state.Prep && state.Term == 1 => state with { Prep = false },
            7 when !state.Prep && state.Term == 1 => state.Grade >= Grades.Length - 1
                ? state with { Term = 0, Prep = true }
                : state with { Grade = state.Grade + 1, Term = 0, Prep = true },
            9 when state.Prep && state.Term == 0 => state with { Prep = false },
            _ => state
        };
    }

    private static StageState? Parse(string? stage)
    {
        if (string.IsNullOrWhiteSpace(stage)) return null;
        var text = stage.Trim();
        var prep = text.StartsWith('准');
        if (prep) text = text[1..];
        var term = text.EndsWith('上') ? 0 : text.EndsWith('下') ? 1 : -1;
        if (term < 0) return null;
        var gradeText = text[..^1];
        for (var i = 0; i < Grades.Length; i++)
        {
            if (string.Equals(Grades[i], gradeText, StringComparison.OrdinalIgnoreCase))
                return new StageState(i, term, prep);
        }
        // Accept shorthand such as 九上 / 9上 / 九年级上.
        gradeText = gradeText.Replace("年级", "").Replace("级", "");
        var aliases = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["一"] = 0, ["二"] = 1, ["三"] = 2, ["四"] = 3, ["五"] = 4, ["六"] = 5,
            ["七"] = 6, ["八"] = 7, ["九"] = 8, ["初"] = 6, ["高"] = 9,
            ["1"] = 0, ["2"] = 1, ["3"] = 2, ["4"] = 3, ["5"] = 4, ["6"] = 5,
            ["7"] = 6, ["8"] = 7, ["9"] = 8
        };
        if (gradeText.StartsWith('高'))
        {
            var highOffset = gradeText.Length > 1
                ? gradeText[1] switch
                {
                    '一' or '1' => 0,
                    '二' or '2' => 1,
                    '三' or '3' => 2,
                    _ => 0
                }
                : 0;
            return new StageState(9 + highOffset, term, prep);
        }
        if (gradeText.Length > 0 && aliases.TryGetValue(gradeText[..1], out var grade))
            return new StageState(Math.Clamp(grade, 0, Grades.Length - 1), term, prep);
        return null;
    }

    private static string Format(StageState state) => Format(state.Grade, state.Term, state.Prep);

    private static string Format(int grade, int term, bool prep)
    {
        grade = Math.Clamp(grade, 0, Grades.Length - 1);
        return (prep ? "准" : "") + Grades[grade] + (term == 0 ? "上" : "下");
    }

    private readonly record struct StageState(int Grade, int Term, bool Prep);
}
