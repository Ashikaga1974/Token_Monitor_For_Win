using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using TokenMonitorForCcInWin.App.Configuration;
using TokenMonitorForCcInWin.App.ViewModels;

namespace TokenMonitorForCcInWin.App;

/// <summary>
/// The freely placeable desktop widget window (borderless, movable).
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly WidgetSettings _settings;
    private readonly WidgetSettingsStore _settingsStore;
    private readonly Action? _showSettings;
    private readonly Action<bool>? _setAutoHide;
    private readonly Action? _showAbout;
    private bool _positionRestored;

    /// <summary>
    /// Minimum distance between the widget's bottom edge and the taskbar (or the work area edge).
    /// </summary>
    private const double BottomMargin = 20;

    /// <summary>
    /// Desired bottom edge of the widget (in device-independent pixels), unclamped. The window
    /// is anchored at the bottom and grows upwards (see <see cref="ApplyAnchor"/>). For display,
    /// this value is clamped to the work area so the widget does not disappear behind the taskbar.
    /// The value that gets saved is always the unclamped desired value, though.
    /// </summary>
    private double? _anchorBottom;

    // --- Auto-hide at the right screen edge ---

    /// <summary>Width of the visible tab that stays at the edge while the window is hidden.</summary>
    private const double PeekWidth = 6;

    /// <summary>How close (in DIP) the cursor has to get to the right edge to reveal the window.</summary>
    private const double EdgeTriggerWidth = 6;

    /// <summary>Buffer around the revealed window within which it stays open.</summary>
    private const double HideBuffer = 8;

    /// <summary>Delay before hiding after the cursor leaves the window (prevents flickering).</summary>
    private static readonly TimeSpan HideDelay = TimeSpan.FromMilliseconds(400);

    /// <summary>Duration of the reveal/hide animation (sliding the left edge).</summary>
    private const int SlideMs = 340;

    // Polls the system-wide cursor position to reveal/hide at the edge.
    private readonly DispatcherTimer _autoHideTimer = new() { Interval = TimeSpan.FromMilliseconds(75) };

    /// <summary>Whether the window is currently hidden at the edge.</summary>
    private bool _autoHidden;

    /// <summary>While true, auto-hiding is suppressed (e.g. an open settings/about dialog keeps the widget revealed).</summary>
    private bool _autoHideSuspended;

    /// <summary>Left position of the window while it is revealed.</summary>
    private double _shownLeft;

    /// <summary>Time since the cursor left the revealed window (used for the delay).</summary>
    private DateTime? _leftWindowAt;

    /// <summary>Is a slide animation running? If so, the edge tracking must not set the left edge.</summary>
    private bool _isSliding;

    /// <summary>Generation of the current animation, so a stale Completed handler has no effect.</summary>
    private int _slideToken;

    /// <summary>
    /// Device name of the monitor the widget belongs to (null = primary). Starts with the setting, follows a
    /// manual drag for the running session.
    /// </summary>
    private string? _homeDeviceName;


    /// <summary>
    /// Creates the window with view model and settings. <paramref name="showSettings"/> opens or
    /// closes the settings dialog (gear in the header). null makes the button do nothing.
    /// <paramref name="setAutoHide"/> toggles hiding at the edge (pin button). Pinned = auto-hide off.
    /// <paramref name="showAbout"/> opens the About dialog (click on the version label).
    /// </summary>
    public MainWindow(MainViewModel viewModel, WidgetSettings settings, WidgetSettingsStore settingsStore, Action? showSettings = null, Action<bool>? setAutoHide = null, Action? showAbout = null)
    {
        _viewModel = viewModel;
        _settings = settings;
        _settingsStore = settingsStore;
        _showSettings = showSettings;
        _setAutoHide = setAutoHide;
        _showAbout = showAbout;

        InitializeComponent();
        DataContext = viewModel;

        _homeDeviceName = settings.DisplayMonitor;
        Topmost = settings.Topmost;
        Opacity = Math.Clamp(settings.Opacity, 0.3, 1.0);

        _autoHideTimer.Tick += (_, _) => OnAutoHideTick();

        Loaded += OnLoaded;
        Closing += OnClosing;
        SizeChanged += OnSizeChanged;
        // A width change (e.g. while hidden) changes the clamping of the window inside the monitor.
        SizeChanged += (_, e) =>
        {
            if (e.WidthChanged && !_isSliding)
            {
                ApplySlideLeft(SlideLeft);
            }
        };
        ContentRendered += OnContentRendered;

        // React to work area changes (taskbar shown/hidden, resolution). In that case
        // the clamped position has to be recalculated.
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        RestorePosition();
        ApplyAutoHide(_settings.AutoHide);
        SyncPinState();
        await _viewModel.StartAsync();
    }

    /// <summary>
    /// Keeps the pin button state in sync with the setting: pinned (pressed) = auto-hide off.
    /// Called after changes made via settings/tray so the button does not go stale. Sets
    /// <see cref="System.Windows.Controls.Primitives.ToggleButton.IsChecked"/> only programmatically,
    /// which on purpose does not raise a Click event.
    /// </summary>
    public void SyncPinState()
    {
        if (PinButton is not null)
        {
            PinButton.IsChecked = !_settings.AutoHide;
        }
    }

    // Pin button: pinning turns off hiding at the edge, unpinning turns it back on
    private void OnTogglePin(object sender, RoutedEventArgs e) => _setAutoHide?.Invoke(PinButton.IsChecked != true);

    /// <summary>
    /// Applies reset settings to the running window: Topmost, opacity and the
    /// default position. Resets the position anchor so RestorePosition takes the
    /// default branch (bottom right). At runtime the height is final, so no ContentRendered is needed.
    /// </summary>
    public void ResetToDefaults()
    {
        // Clear the auto-hide state first so RestorePosition starts from a clean state.
        _autoHideTimer.Stop();
        _autoHidden = false;
        _leftWindowAt = null;

        Topmost = _settings.Topmost;
        Opacity = Math.Clamp(_settings.Opacity, 0.3, 1.0);

        _anchorBottom = null;
        _positionRestored = false;
        RestorePosition();
        ApplyAutoHide(_settings.AutoHide);
        SyncPinState();
    }

    /// <summary>
    /// Places the widget at the bottom right with a <see cref="BottomMargin"/> gap to both edges.
    /// The bottom edge is the anchor.
    /// </summary>
    private void RestorePosition()
    {
        Rect workArea = GetWorkArea();

        // Always the default position on purpose (like the VSCode Workspace Switcher): a moved
        // position is NOT restored across restarts, so both widgets line up at the same
        // edge distance and the Switcher can stack cleanly on top.
        SlideLeft = workArea.Right - ActualWidth - BottomMargin;
        _anchorBottom = workArea.Bottom - BottomMargin;

        EnsureOnScreen();
        ApplyAnchor();
        _positionRestored = true;
    }

    /// <summary>
    /// Checks whether the stored position is still on a reachable monitor (e.g. after a
    /// monitor change or a changed arrangement) and otherwise resets it to the
    /// default placement. Without this the widget could end up invisible outside all screens
    /// and could no longer be grabbed.
    /// </summary>
    private void EnsureOnScreen()
    {
        double top = (_anchorBottom ?? SystemParameters.VirtualScreenHeight) - ActualHeight;
        var widget = new Rect(SlideLeft, top, ActualWidth, ActualHeight);
        var virtualScreen = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);

        Rect visible = Rect.Intersect(widget, virtualScreen);

        // At least a part large enough to grab must be visible, otherwise go back to the default position.
        bool enoughVisible = visible != Rect.Empty
            && visible.Width >= Math.Min(ActualWidth, 2 * BottomMargin)
            && visible.Height >= Math.Min(ActualHeight, 2 * BottomMargin);

        if (!enoughVisible)
        {
            Rect workArea = GetWorkArea();
            SlideLeft = workArea.Right - ActualWidth - BottomMargin;
            _anchorBottom = workArea.Bottom - BottomMargin;
        }
    }

    /// <summary>
    /// Runs the one-time legacy migration once the layout is done and the height is final.
    /// </summary>
    private void OnContentRendered(object? sender, EventArgs e)
    {
        if (_anchorBottom is null)
        {
            _anchorBottom = Top + ActualHeight;
            EnsureOnScreen();
            _positionRestored = true;
            ApplyAnchor();

            // Auto-hide could not start in OnLoaded yet (position was not final) -> do it now.
            ApplyAutoHide(_settings.AutoHide);
        }
    }

    /// <summary>
    /// Sets <see cref="Window.Top"/> from the desired bottom edge and the current height. The
    /// bottom edge is clamped to the work area (<see cref="BottomMargin"/> gap)
    /// so the widget does not slide behind the taskbar. When the taskbar is hidden,
    /// the work area gets larger and the widget moves back down.
    /// </summary>
    private void ApplyAnchor()
    {
        if (_anchorBottom is double bottom)
        {
            double limit = GetWorkArea().Bottom - BottomMargin;
            Top = Math.Min(bottom, limit) - ActualHeight;
        }
    }

    /// <summary>
    /// Returns the work area (without taskbar) of the home monitor, in device-independent pixels.
    /// Deliberately not the monitor the widget currently lies on: hidden at an inner monitor edge, most of the
    /// window sits on the neighboring monitor, which would otherwise pull it over there.
    /// </summary>
    private Rect GetWorkArea() => HomeMonitor.GetWorkArea(this, _homeDeviceName);

    /// <summary>
    /// Logical left edge of the widget, including any part pushed beyond the monitor edge while hiding. All
    /// positioning and the slide animation go through this property instead of <see cref="Window.Left"/>.
    /// </summary>
    private static readonly DependencyProperty SlideLeftProperty = DependencyProperty.Register(
        nameof(SlideLeft), typeof(double), typeof(MainWindow),
        new PropertyMetadata(double.NaN, (d, e) => ((MainWindow)d).ApplySlideLeft((double)e.NewValue)));

    /// <inheritdoc cref="SlideLeftProperty"/>
    private double SlideLeft
    {
        get => (double)GetValue(SlideLeftProperty);
        set => SetValue(SlideLeftProperty, value);
    }

    /// <summary>
    /// Maps the logical left edge onto the real window: the window itself stays clamped inside the home
    /// monitor, only the content is shifted by the remainder. The window never reaches onto a neighboring
    /// monitor – otherwise Windows would move it into that monitor's DPI context (e.g. 150 % laptop next to a
    /// 125 % main monitor) and the tab would end up in the wrong place. Content shifted beyond the window bounds
    /// is cut off; the transparent rest of the layered window is click-through.
    /// </summary>
    private void ApplySlideLeft(double logicalLeft)
    {
        if (double.IsNaN(logicalLeft) || Content is not UIElement root)
        {
            return;
        }

        Rect workArea = GetWorkArea();
        double windowLeft = Math.Clamp(
            logicalLeft, workArea.Left, Math.Max(workArea.Left, workArea.Right - ActualWidth));

        if (Math.Abs(windowLeft - Left) > 0.01)
        {
            Left = windowLeft;
        }

        if (root.RenderTransform is not TranslateTransform shift)
        {
            shift = new TranslateTransform();
            root.RenderTransform = shift;
        }

        shift.X = logicalLeft - windowLeft;
    }

    /// <summary>
    /// Applies a changed monitor setting: adopts it as the new home monitor and places the widget at its
    /// default position there, then sets up auto-hide afresh.
    /// </summary>
    public void ApplyDisplayMonitor()
    {
        if (!_positionRestored)
        {
            return;
        }

        _homeDeviceName = _settings.DisplayMonitor;

        BeginAnimation(SlideLeftProperty, null);
        _isSliding = false;
        _autoHideTimer.Stop();
        _autoHidden = false;
        _leftWindowAt = null;

        RestorePosition();
        ApplyAutoHide(_settings.AutoHide);

        // The property callback does not fire for an unchanged value -> map onto the new monitor explicitly.
        ApplySlideLeft(SlideLeft);
    }

    /// <summary>
    /// Reacts to work area changes (e.g. taskbar shown/hidden) and updates the
    /// clamped position. Marshals to the UI thread to be safe.
    /// </summary>
    private void OnSystemParametersChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_positionRestored && e.PropertyName == nameof(SystemParameters.WorkArea))
        {
            Dispatcher.BeginInvoke(() => ApplyAnchor());
        }
    }

    /// <summary>
    /// Keeps the widget's bottom edge fixed when SizeToContent changes the height (controls that
    /// are shown/hidden dynamically). Without this the window would grow downwards from a fixed Top
    /// and visibly "slide away". The anchor does not apply before the first RestorePosition.
    /// </summary>
    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_positionRestored || !e.HeightChanged)
        {
            return;
        }

        ApplyAnchor();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        _autoHideTimer.Stop();
        _viewModel.Stop();
        SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
        SavePosition();
    }

    /// <summary>
    /// Lets the user move the borderless window by dragging the card. DragMove blocks
    /// until the mouse button is released. After that the new position is saved right away so it
    /// survives a later crash or a hard kill.
    /// </summary>
    private void OnDragWindow(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed)
        {
            return;
        }

        DragMove();

        // The monitor the widget was dropped on becomes its home for this session (the setting stays as is).
        // DragMove moved the real window directly -> take it over as the logical position.
        _homeDeviceName = HomeMonitor.CurrentDeviceName(this) ?? _homeDeviceName;
        BeginAnimation(SlideLeftProperty, null);
        _isSliding = false;
        double droppedLeft = Left;
        SlideLeft = droppedLeft;
        ApplySlideLeft(droppedLeft);

        // Dragging sets a new desired bottom edge. Clamp and save it right away.
        _anchorBottom = Top + ActualHeight;
        ApplyAnchor();

        // The new left edge is also the revealed target position for auto-hide.
        if (!_autoHidden)
        {
            _shownLeft = SlideLeft;
        }

        SavePosition();
    }

    /// <summary>
    /// Saves the current window position in the settings. What gets saved is the unclamped
    /// desired bottom edge (<see cref="_anchorBottom"/>), not the display position that may be clamped
    /// to the taskbar. Otherwise the widget would not move back down when the taskbar is hidden.
    /// </summary>
    private void SavePosition()
    {
        // When hidden, Left is at the edge -> save the revealed target position, not the tab.
        _settings.Left = _autoHidden ? _shownLeft : SlideLeft;
        _settings.Bottom = _anchorBottom;
        _settings.Top = null; // Legacy field, no longer maintained
        _settingsStore.Save(_settings);
    }

    // The X only hides the widget to the tray. Actually quitting goes through the tray menu
    private void OnClose(object sender, RoutedEventArgs e) => Hide();

    // Gear in the header: opens or closes the settings directly from the widget
    private void OnSettings(object sender, RoutedEventArgs e) => _showSettings?.Invoke();

    /// <summary>
    /// A click on the version label opens the About dialog. Handled stops the click from bubbling up to the
    /// card afterwards, where it would start dragging the window (DragMove).
    /// </summary>
    private void OnVersionClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        _showAbout?.Invoke();
    }

    // --- Auto-hide at the right screen edge ---

    /// <summary>
    /// Enables or disables hiding at the edge. Enabling starts the cursor poll.
    /// Disabling slides the window back in (if it is hidden).
    /// </summary>
    public void ApplyAutoHide(bool enabled)
    {
        if (!_positionRestored)
        {
            return;
        }

        if (enabled)
        {
            _shownLeft = SlideLeft;
            _leftWindowAt = null;
            _autoHideTimer.Start();
            OnAutoHideTick();
        }
        else
        {
            _autoHideTimer.Stop();
            RevealFromAutoHide();
            _leftWindowAt = null;
        }
    }

    /// <summary>
    /// Slides the window back in (if hidden) and restores the on-top state. Also used
    /// by the tray command "Show" so the window does not stay hidden at the edge.
    /// </summary>
    public void RevealFromAutoHide()
    {
        if (!_autoHidden)
        {
            return;
        }

        _autoHidden = false;
        Topmost = true;
        AnimateLeftTo(_shownLeft);
    }

    /// <summary>
    /// Suppresses or reactivates automatic hiding. When suppressing, the widget is revealed immediately (if
    /// hidden) — used so it stays visible while a settings/about dialog is open. When reactivating, the
    /// auto-hide tick takes over again (hides once the cursor is away).
    /// </summary>
    public void SetAutoHideSuspended(bool suspended)
    {
        _autoHideSuspended = suspended;

        if (suspended)
        {
            RevealFromAutoHide();
        }
    }

    /// <summary>
    /// Checks the system-wide cursor position on every tick. While hidden, the window slides in as soon as the
    /// cursor touches the edge. While shown, it slides back to the edge after a short delay once the cursor
    /// has left the window.
    /// </summary>
    private void OnAutoHideTick()
    {
        if (!_positionRestored || !GetCursorPos(out POINT raw))
        {
            return;
        }

        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        var cursor = new Point(raw.X / dpi.DpiScaleX, raw.Y / dpi.DpiScaleY);
        Rect workArea = GetWorkArea();

        if (_autoHidden)
        {
            // Keep the tab at the right edge (e.g. after a resolution change), but do not disturb a running animation.
            if (!_isSliding)
            {
                double edge = workArea.Right - PeekWidth;
                if (Math.Abs(SlideLeft - edge) > 0.5)
                {
                    SlideLeft = edge;
                }
            }

            // Reveal as soon as the cursor touches the right edge within the window's height.
            if (IsInEdgeTrigger(cursor, workArea))
            {
                RevealFromAutoHide();
            }

            return;
        }

        // Hiding is suppressed (e.g. an open settings/about dialog) -> keep the widget revealed.
        if (_autoHideSuspended)
        {
            _leftWindowAt = null;
            return;
        }

        // Stay open while the cursor is over the window (with buffer) or still in the edge trigger zone,
        // or while the window is active. The edge zone has to count too, because the window jumps away from
        // the edge when revealed. Otherwise we get a flicker loop if the mouse stays on the tab.
        var windowRect = new Rect(SlideLeft, Top, ActualWidth, ActualHeight);
        windowRect.Inflate(HideBuffer, HideBuffer);

        if (windowRect.Contains(cursor) || IsInEdgeTrigger(cursor, workArea) || IsActive)
        {
            _leftWindowAt = null;
            return;
        }

        // Hide with a delay so briefly leaving the window does not hide it right away.
        _leftWindowAt ??= DateTime.UtcNow;
        if (DateTime.UtcNow - _leftWindowAt >= HideDelay)
        {
            HideToAutoHide(workArea);
        }
    }

    /// <summary>
    /// Whether the cursor touches the reveal zone at the right edge (within the window's height). The same zone
    /// triggers the reveal and keeps the window open while the mouse stays there.
    /// </summary>
    private bool IsInEdgeTrigger(Point cursor, Rect workArea)
    {
        // Bounded on both sides: at an inner monitor edge the cursor can move on to the neighboring monitor,
        // which must not count as touching the edge.
        return cursor.X >= workArea.Right - EdgeTriggerWidth
            && cursor.X <= workArea.Right
            && cursor.Y >= Top && cursor.Y <= Top + ActualHeight;
    }

    /// <summary>
    /// Pushes the window to the right edge until only a narrow tab is left and drops the temporary
    /// on-top state (Topmost as per the setting).
    /// </summary>
    private void HideToAutoHide(Rect workArea)
    {
        _shownLeft = SlideLeft;
        Topmost = _settings.Topmost;
        _autoHidden = true;
        _leftWindowAt = null;
        AnimateLeftTo(workArea.Right - PeekWidth);
    }

    /// <summary>
    /// Animates the left window edge to <paramref name="target"/>. A running animation is taken over
    /// cleanly from the current (possibly still animating) value, so even reversing direction
    /// mid-slide stays smooth. The <see cref="_slideToken"/> prevents a stale
    /// Completed handler from corrupting the result of a newer animation.
    /// </summary>
    private void AnimateLeftTo(double target)
    {
        if (Math.Abs(SlideLeft - target) < 0.5)
        {
            BeginAnimation(SlideLeftProperty, null);
            SlideLeft = target;
            _isSliding = false;
            return;
        }

        int token = ++_slideToken;
        _isSliding = true;

        var animation = new DoubleAnimation
        {
            To = target,
            Duration = TimeSpan.FromMilliseconds(SlideMs),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
        };

        animation.Completed += (_, _) =>
        {
            if (token != _slideToken)
            {
                return;
            }

            // Remove the animation and keep the target as a fixed base value, so setting Left directly
            // later works again.
            BeginAnimation(SlideLeftProperty, null);
            SlideLeft = target;
            _isSliding = false;
        };

        BeginAnimation(SlideLeftProperty, animation);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT point);
}
