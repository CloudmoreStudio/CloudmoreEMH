using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace CloudmoreEMH.Pages;

public sealed partial class ToolsPage : Page
{
    private enum PomodoroPhase
    {
        Focus,
        ShortBreak,
        LongBreak
    }

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private PomodoroPhase _phase = PomodoroPhase.Focus;
    private TimeSpan _total = TimeSpan.FromMinutes(25);
    private TimeSpan _remaining = TimeSpan.FromMinutes(25);
    private DateTime _lastTick;
    private bool _running;
    private bool _initialized;
    private int _completedFocusSessions;
    private int _focusMinutesToday;

    [DllImport("user32.dll")]
    private static extern bool MessageBeep(uint uType);

    public ToolsPage()
    {
        InitializeComponent();
        NavigationCacheMode = NavigationCacheMode.Required;
        _timer.Tick += Timer_Tick;
        Loaded += ToolsPage_Loaded;
    }

    private void ToolsPage_Loaded(object sender, RoutedEventArgs e)
    {
        if (!_initialized)
        {
            _initialized = true;
            var settings = App.State.Settings;
            FocusMinutesBox.Value = settings.FocusMinutes;
            ShortBreakMinutesBox.Value = settings.ShortBreakMinutes;
            LongBreakMinutesBox.Value = settings.LongBreakMinutes;
            RoundsBox.Value = settings.PomodoroRoundsBeforeLongBreak;
            SetPhase(PomodoroPhase.Focus);
        }
        UpdateDisplay();
    }

    private void StartPause_Click(object sender, RoutedEventArgs e)
    {
        if (_running)
        {
            Pause();
            TimerStatusText.Text = "已暂停。准备好后继续。";
            return;
        }
        if (_remaining <= TimeSpan.Zero) SetPhase(_phase);
        _running = true;
        _lastTick = DateTime.Now;
        _timer.Start();
        TimerStatusText.Text = _phase == PomodoroPhase.Focus ? "专注进行中，先只做这一件事。" : "休息一下，让大脑恢复。";
        UpdateDisplay();
    }

    private void Pause()
    {
        _running = false;
        _timer.Stop();
        UpdateDisplay();
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        _running = false;
        _timer.Stop();
        SetPhase(_phase);
        TimerStatusText.Text = "已重置当前阶段。";
    }

    private void Skip_Click(object sender, RoutedEventArgs e)
    {
        _running = false;
        _timer.Stop();
        if (_phase == PomodoroPhase.Focus)
            SetPhase(PomodoroPhase.ShortBreak);
        else
            SetPhase(PomodoroPhase.Focus);
        TimerStatusText.Text = "已跳过当前阶段，下一阶段等你开始。";
    }

    private void ApplyDuration_Click(object sender, RoutedEventArgs e)
    {
        var settings = App.State.Settings;
        settings.FocusMinutes = Normalize(FocusMinutesBox.Value, settings.FocusMinutes, 1, 180);
        settings.ShortBreakMinutes = Normalize(ShortBreakMinutesBox.Value, settings.ShortBreakMinutes, 1, 60);
        settings.LongBreakMinutes = Normalize(LongBreakMinutesBox.Value, settings.LongBreakMinutes, 1, 120);
        settings.PomodoroRoundsBeforeLongBreak = Normalize(RoundsBox.Value, settings.PomodoroRoundsBeforeLongBreak, 1, 12);
        App.State.SaveSettings();
        _running = false;
        _timer.Stop();
        SetPhase(PomodoroPhase.Focus);
        TimerStatusText.Text = "时长已保存，从专注阶段重新开始。";
    }

    private static int Normalize(double value, int fallback, int min, int max)
    {
        if (double.IsNaN(value) || double.IsInfinity(value)) return fallback;
        return Math.Clamp((int)Math.Round(value), min, max);
    }

    private void Timer_Tick(object? sender, object e)
    {
        if (!_running) return;
        var now = DateTime.Now;
        var elapsed = now - _lastTick;
        _lastTick = now;
        _remaining -= elapsed;
        if (_remaining <= TimeSpan.Zero)
        {
            CompleteCurrentPhase();
            return;
        }
        UpdateDisplay();
    }

    private void CompleteCurrentPhase()
    {
        _running = false;
        _timer.Stop();
        try { MessageBeep(0xFFFFFFFF); } catch { }
        if (_phase == PomodoroPhase.Focus)
        {
            _completedFocusSessions++;
            _focusMinutesToday += Math.Max(1, (int)Math.Round(_total.TotalMinutes));
            var next = _completedFocusSessions % Math.Max(1, App.State.Settings.PomodoroRoundsBeforeLongBreak) == 0
                ? PomodoroPhase.LongBreak
                : PomodoroPhase.ShortBreak;
            SetPhase(next);
            TimerStatusText.Text = next == PomodoroPhase.LongBreak
                ? "完成一组专注，去做一次长休息吧。"
                : "完成一个番茄，起来活动一下。";
        }
        else
        {
            SetPhase(PomodoroPhase.Focus);
            TimerStatusText.Text = "休息结束，准备好就继续专注。";
        }
    }

    private void SetPhase(PomodoroPhase phase)
    {
        _phase = phase;
        _remaining = DurationFor(phase);
        _total = _remaining;
        UpdateDisplay();
    }

    private TimeSpan DurationFor(PomodoroPhase phase) => TimeSpan.FromMinutes(phase switch
    {
        PomodoroPhase.Focus => App.State.Settings.FocusMinutes,
        PomodoroPhase.ShortBreak => App.State.Settings.ShortBreakMinutes,
        _ => App.State.Settings.LongBreakMinutes
    });

    private void UpdateDisplay()
    {
        if (TimeText is null) return;
        var totalSeconds = Math.Max(0, (int)Math.Ceiling(_remaining.TotalSeconds));
        TimeText.Text = $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
        TimerRing.Value = _total.TotalSeconds <= 0 ? 0 : Math.Clamp(_remaining.TotalSeconds / _total.TotalSeconds * 100, 0, 100);
        PhaseText.Text = _phase switch
        {
            PomodoroPhase.Focus => "专注时间",
            PomodoroPhase.ShortBreak => "短休息",
            _ => "长休息"
        };
        PhaseHintText.Text = _phase switch
        {
            PomodoroPhase.Focus => "把手机放远一点，只做眼前这件事。",
            PomodoroPhase.ShortBreak => "站起来走一走，看看远处，喝口水。",
            _ => "给大脑一次完整的恢复，再回来继续。"
        };
        RoundText.Text = _phase == PomodoroPhase.Focus
            ? $"第 {_completedFocusSessions + 1} 个专注段"
            : $"已完成 {_completedFocusSessions} 个番茄";
        StartPauseButton.Content = _running ? "暂停" : _remaining < _total ? "继续" : _phase == PomodoroPhase.Focus ? "开始专注" : "开始休息";
        SessionCountText.Text = $"今日完成 {_completedFocusSessions} 个番茄";
        SessionDetailText.Text = _running ? "专注进行中" : _completedFocusSessions == 0 ? "尚未开始" : $"已完成 {_completedFocusSessions} 个专注段";
        FocusTotalText.Text = $"{_focusMinutesToday} 分钟";
    }
}
