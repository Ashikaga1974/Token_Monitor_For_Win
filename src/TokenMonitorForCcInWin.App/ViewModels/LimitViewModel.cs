using System.Globalization;
using System.Windows.Media;
using TokenMonitorForCcInWin.App.Localization;
using TokenMonitorForCcInWin.App.Mvvm;
using TokenMonitorForCcInWin.Core.Calculation;
using TokenMonitorForCcInWin.Core.Models;

namespace TokenMonitorForCcInWin.App.ViewModels;

/// <summary>
/// Display data of a single limit (session or week).
/// </summary>
public sealed class LimitViewModel : ObservableObject
{
    // Traffic light colors for the usage bars
    private static readonly Brush GreenBrush = CreateFrozenBrush(0x3D, 0xD6, 0x8C);
    private static readonly Brush AmberBrush = CreateFrozenBrush(0xE0, 0xA3, 0x3E);
    private static readonly Brush RedBrush = CreateFrozenBrush(0xE0, 0x57, 0x4B);

    // Tinted backgrounds of the alarm row (semi-transparent over the dark card background)
    private static readonly Brush AmberTintBrush = CreateFrozenBrush(0x33, 0xE0, 0xA3, 0x3E);
    private static readonly Brush RedTintBrush = CreateFrozenBrush(0x40, 0xE0, 0x57, 0x4B);
    private static readonly Brush TransparentBrush = CreateFrozenBrush(0x00, 0x00, 0x00, 0x00);

    // Default timeframe matches the original (weeklyTimeframe: "7d")
    private const string DefaultTimeframe = "7d";

    // Number of equal-length segments for the chart separator lines with a fixed window (e.g. session 5h = 5).
    // With the switcher (week), the count is derived from the active timeframe instead.
    private readonly int _fixedSeparatorCount;

    private double _percent;
    private string _percentText = Loc.T("Common.NoValue");
    private string _detailText = string.Empty;
    private string _resetText = string.Empty;
    private Brush _barBrush = GreenBrush;
    private bool _hasData;
    private ChartSeries? _activeChart;
    private string _selectedTimeframe = DefaultTimeframe;
    private bool _showPaceLine = true;
    private bool _autoScaleY;
    private bool _stepDownOnly;
    private int _separatorCount;
    private ChartSeverity _severity = ChartSeverity.Normal;
    private bool _hits100;
    private PaceStatus _paceStatus = PaceStatus.OnPace;
    private double _elapsedRatio;
    private string _startLabel = Loc.T("Chart.StartLabel");
    private string _endLabel = Loc.T("Chart.ResetLabel");
    private bool _hasAlarm;
    private string _alarmText = string.Empty;
    private string _alarmIcon = string.Empty;
    private Brush _alarmForeground = RedBrush;
    private Brush _alarmBackground = TransparentBrush;

    // Primary and alternative series of the last update, source for the timeframe selection
    private ChartSeries? _primaryChart;
    private IReadOnlyDictionary<string, ChartSeries>? _charts;

    // Translation key of the title and last metrics, used to re-render after a language change
    private readonly string _titleKey;
    private BurnMetrics? _lastMetrics;

    /// <summary>
    /// Creates the view model with a fixed title as translation key (e.g. "Limit.Session.Title").
    /// The 7h/24h/7d switcher is only available if supportsTimeframes is set.
    /// fixedSeparatorCount sets the number of chart segments for a fixed window
    /// (e.g. 5 for the 5h session window, 0 = no separator lines).
    /// </summary>
    public LimitViewModel(string titleKey, bool supportsTimeframes = false, int fixedSeparatorCount = 0)
    {
        _titleKey = titleKey;
        SupportsTimeframes = supportsTimeframes;
        _fixedSeparatorCount = fixedSeparatorCount;
        SelectTimeframeCommand = new RelayCommand<string>(SelectTimeframe);
    }

    /// <summary>
    /// Display title of the limit in the active language.
    /// </summary>
    public string Title => Loc.T(_titleKey);

    /// <summary>
    /// Rebuilds all language-dependent texts (title, percent, detail, reset, alarm, axes) from the
    /// last applied metrics after a language change.
    /// </summary>
    public void RefreshLocalizedTexts()
    {
        OnPropertyChanged(nameof(Title));
        Update(_lastMetrics);
    }

    /// <summary>
    /// Whether the 7h/24h/7d switcher is offered for this limit.
    /// </summary>
    public bool SupportsTimeframes { get; }

    /// <summary>
    /// Command to switch the displayed timeframe (parameter "7h"/"24h"/"7d").
    /// </summary>
    public RelayCommand<string> SelectTimeframeCommand { get; }

    /// <summary>
    /// Usage in percent (0 to 100) for the bar.
    /// </summary>
    public double Percent
    {
        get => _percent;
        private set => SetProperty(ref _percent, value);
    }

    /// <summary>
    /// Usage as text (e.g. "62%").
    /// </summary>
    public string PercentText
    {
        get => _percentText;
        private set => SetProperty(ref _percentText, value);
    }

    /// <summary>
    /// Extra info such as burn rate and ETA.
    /// </summary>
    public string DetailText
    {
        get => _detailText;
        private set => SetProperty(ref _detailText, value);
    }

    /// <summary>
    /// Reset countdown as text.
    /// </summary>
    public string ResetText
    {
        get => _resetText;
        private set => SetProperty(ref _resetText, value);
    }

    /// <summary>
    /// Color of the usage bar based on traffic light logic.
    /// </summary>
    public Brush BarBrush
    {
        get => _barBrush;
        private set => SetProperty(ref _barBrush, value);
    }

    /// <summary>
    /// Whether valid data is available.
    /// </summary>
    public bool HasData
    {
        get => _hasData;
        private set => SetProperty(ref _hasData, value);
    }

    /// <summary>
    /// Chart series currently shown for the selected timeframe.
    /// </summary>
    public ChartSeries? ActiveChart
    {
        get => _activeChart;
        private set => SetProperty(ref _activeChart, value);
    }

    /// <summary>
    /// Currently selected timeframe ("7h"/"24h"/"7d").
    /// </summary>
    public string SelectedTimeframe
    {
        get => _selectedTimeframe;
        private set => SetProperty(ref _selectedTimeframe, value);
    }

    /// <summary>
    /// Whether the target pace diagonal is drawn (only for the 7d window).
    /// </summary>
    public bool ShowPaceLine
    {
        get => _showPaceLine;
        private set => SetProperty(ref _showPaceLine, value);
    }

    /// <summary>
    /// Whether the Y axis zooms to the value range dynamically (lookback views 7h/24h/30d).
    /// The 7d window keeps the fixed 0 to 100 scale for the target pace diagonal.
    /// </summary>
    public bool AutoScaleY
    {
        get => _autoScaleY;
        private set => SetProperty(ref _autoScaleY, value);
    }

    /// <summary>
    /// Whether falling transitions are drawn as a vertical step instead of a slanted downward diagonal
    /// (lookback views 7h/24h/1M). The 7d window keeps the direct connection.
    /// </summary>
    public bool StepDownOnly
    {
        get => _stepDownOnly;
        private set => SetProperty(ref _stepDownOnly, value);
    }

    /// <summary>
    /// Number of equal-length segments the chart derives its separator lines from
    /// (week: 7 for the 7d window, otherwise 0; fixed window: fixedSeparatorCount, e.g. 5 for session).
    /// </summary>
    public int SeparatorCount
    {
        get => _separatorCount;
        private set => SetProperty(ref _separatorCount, value);
    }

    /// <summary>
    /// Warning level of the chart (neutral/amber/red) from the projection and the target pace comparison.
    /// </summary>
    public ChartSeverity Severity
    {
        get => _severity;
        private set => SetProperty(ref _severity, value);
    }

    /// <summary>
    /// Position of the current time in the window (0.0 to 1.0) for the "now" marker.
    /// </summary>
    public double ElapsedRatio
    {
        get => _elapsedRatio;
        private set => SetProperty(ref _elapsedRatio, value);
    }

    /// <summary>
    /// Label at the start of the active chart's axis.
    /// </summary>
    public string StartLabel
    {
        get => _startLabel;
        private set => SetProperty(ref _startLabel, value);
    }

    /// <summary>
    /// Label at the end of the active chart's axis.
    /// </summary>
    public string EndLabel
    {
        get => _endLabel;
        private set => SetProperty(ref _endLabel, value);
    }

    /// <summary>
    /// Whether an "exhausted before reset" alarm (warning or critical) is currently active.
    /// </summary>
    public bool HasAlarm
    {
        get => _hasAlarm;
        private set => SetProperty(ref _hasAlarm, value);
    }

    /// <summary>
    /// Text of the alarm row (e.g. "Limit reached in 20m · reset only in 1h 10m").
    /// </summary>
    public string AlarmText
    {
        get => _alarmText;
        private set => SetProperty(ref _alarmText, value);
    }

    /// <summary>
    /// Symbol before the alarm text (warning triangle for a critical alarm, otherwise empty).
    /// </summary>
    public string AlarmIcon
    {
        get => _alarmIcon;
        private set => SetProperty(ref _alarmIcon, value);
    }

    /// <summary>
    /// Foreground color of the alarm row (amber for a warning, red for a critical alarm).
    /// </summary>
    public Brush AlarmForeground
    {
        get => _alarmForeground;
        private set => SetProperty(ref _alarmForeground, value);
    }

    /// <summary>
    /// Tinted background of the alarm row matching the warning level.
    /// </summary>
    public Brush AlarmBackground
    {
        get => _alarmBackground;
        private set => SetProperty(ref _alarmBackground, value);
    }

    /// <summary>
    /// Copies calculated metrics into the display properties.
    /// </summary>
    public void Update(BurnMetrics? metrics)
    {
        _lastMetrics = metrics;

        if (metrics is null)
        {
            HasData = false;
            PercentText = Loc.T("Common.NoValue");
            DetailText = string.Empty;
            ResetText = string.Empty;
            Percent = 0;
            _primaryChart = null;
            _charts = null;
            _hits100 = false;
            _paceStatus = PaceStatus.OnPace;
            Severity = ChartSeverity.Normal;
            ActiveChart = null;
            ClearAlarm();
            return;
        }

        HasData = true;
        Percent = metrics.Utilization;
        PercentText = $"{metrics.Utilization:0.#}%";
        BarBrush = SelectBrush(metrics.Utilization);
        DetailText = BuildDetailText(metrics);
        ResetText = BuildResetText(metrics.ResetsAt, metrics.ResetsInMinutes);

        _primaryChart = metrics.Chart;
        _charts = metrics.Charts;
        _hits100 = metrics.Hits100BeforeReset;
        _paceStatus = metrics.PaceStatus;
        ApplyAlarm(metrics);
        ApplyTimeframe();
    }

    /// <summary>
    /// Derives the "exhausted before reset" alarm from the metrics and sets text, icon and colors.
    /// </summary>
    private void ApplyAlarm(BurnMetrics metrics)
    {
        ChartSeverity severity = ExhaustionAlarmResolver.Resolve(metrics);
        if (severity == ChartSeverity.Normal)
        {
            ClearAlarm();
            return;
        }

        bool critical = severity == ChartSeverity.Critical;
        HasAlarm = true;
        AlarmIcon = critical ? "⚠" : string.Empty; // Warning triangle only for a critical alarm
        AlarmText = BuildAlarmText(metrics, critical);
        AlarmForeground = critical ? RedBrush : AmberBrush;
        AlarmBackground = critical ? RedTintBrush : AmberTintBrush;
    }

    /// <summary>
    /// Resets the alarm display (no alarm).
    /// </summary>
    private void ClearAlarm()
    {
        HasAlarm = false;
        AlarmText = string.Empty;
        AlarmIcon = string.Empty;
        AlarmBackground = TransparentBrush;
    }

    /// <summary>
    /// Builds the alarm text: for a critical alarm with the time left until the limit and until the reset,
    /// for a warning as a pace hint with optional time left until the limit.
    /// </summary>
    private static string BuildAlarmText(BurnMetrics metrics, bool critical)
    {
        int? eta = metrics.EstimatedMinutesTo100;

        if (critical)
        {
            return eta is int minutes
                ? Loc.T("Alarm.Critical.WithEta", FormatDuration(minutes), FormatDuration(metrics.ResetsInMinutes))
                : Loc.T("Alarm.Critical.NoEta");
        }

        return eta is int warnMinutes
            ? Loc.T("Alarm.Warn.WithEta", FormatDuration(warnMinutes))
            : Loc.T("Alarm.Warn.NoEta");
    }

    /// <summary>
    /// Applies a new timeframe and updates the chart display.
    /// </summary>
    private void SelectTimeframe(string? timeframe)
    {
        if (!SupportsTimeframes || string.IsNullOrEmpty(timeframe) || timeframe == SelectedTimeframe)
        {
            return;
        }

        SelectedTimeframe = timeframe;
        ApplyTimeframe();
    }

    /// <summary>
    /// Resolves the active chart series and its labels from the primary and alternative series.
    /// </summary>
    private void ApplyTimeframe()
    {
        if (_primaryChart is null)
        {
            ActiveChart = null;
            return;
        }

        ChartSeries active = ChartTimeframeResolver.Resolve(_charts, _primaryChart, SelectedTimeframe);

        ElapsedRatio = active.ElapsedRatio;
        StartLabel = active.LabelStart ?? Loc.T("Chart.StartLabel");
        EndLabel = active.LabelEnd ?? Loc.T("Chart.ResetLabel");
        ShowPaceLine = SelectedTimeframe == DefaultTimeframe;
        // Zoom lookback views (7h/24h/30d) to the value range; 7d keeps 0 to 100 for the pace diagonal
        AutoScaleY = SupportsTimeframes && SelectedTimeframe != DefaultTimeframe;
        // In the same lookback views, draw resets as a vertical step instead of a slanted downward diagonal
        StepDownOnly = SupportsTimeframes && SelectedTimeframe != DefaultTimeframe;
        SeparatorCount = SupportsTimeframes
            ? (SelectedTimeframe == DefaultTimeframe ? 7 : 0)
            : _fixedSeparatorCount;
        Severity = ChartSeverityResolver.Resolve(_hits100, _paceStatus);
        ActiveChart = active;
    }

    /// <summary>
    /// Builds the detail line from the burn rate and the estimated time left.
    /// </summary>
    private static string BuildDetailText(BurnMetrics metrics)
    {
        if (!metrics.IsActive)
        {
            return Loc.T("Detail.Inactive");
        }

        string burn = Loc.T("Detail.Burn", metrics.BurnRatePctPerHour);
        if (metrics.EstimatedMinutesTo100 is int eta)
        {
            return Loc.T("Detail.BurnEta", burn, FormatDuration(eta));
        }

        return burn;
    }

    /// <summary>
    /// Builds the reset text with the exact time and a countdown (e.g. "Reset at 12:19 (in 3h 20m)").
    /// If the reset is not today, the weekday and date are added.
    /// </summary>
    private static string BuildResetText(DateTimeOffset? resetsAt, int resetsInMinutes)
    {
        if (resetsInMinutes <= 0 || resetsAt is null)
        {
            return string.Empty;
        }

        DateTime local = resetsAt.Value.ToLocalTime().DateTime;
        bool today = local.Date == DateTime.Now.Date;
        string timePart = today
            ? Loc.T("Reset.Today", local.ToString(Loc.T("Reset.TimeFormat"), CultureInfo.CurrentCulture))
            : Loc.T("Reset.OtherDay", local.ToString(Loc.T("Reset.DateFormat"), CultureInfo.CurrentCulture));

        return Loc.T("Reset.Frame", timePart, FormatDuration(resetsInMinutes));
    }

    /// <summary>
    /// Formats a duration in minutes as "Xd Yh", "Xh Ym" or "Ym".
    /// </summary>
    private static string FormatDuration(int minutes)
    {
        if (minutes >= 1440)
        {
            int days = minutes / 1440;
            int restHours = (minutes % 1440) / 60;
            return restHours > 0 ? Loc.T("Duration.DaysHours", days, restHours) : Loc.T("Duration.Days", days);
        }

        if (minutes >= 60)
        {
            int hours = minutes / 60;
            int rest = minutes % 60;
            return rest > 0 ? Loc.T("Duration.HoursMinutes", hours, rest) : Loc.T("Duration.Hours", hours);
        }

        return Loc.T("Duration.Minutes", minutes);
    }

    /// <summary>
    /// Picks the bar color based on usage thresholds (green/amber/red).
    /// </summary>
    private static Brush SelectBrush(double percent) => percent switch
    {
        < 70.0 => GreenBrush,
        < 90.0 => AmberBrush,
        _ => RedBrush,
    };

    private static Brush CreateFrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static Brush CreateFrozenBrush(byte a, byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}
