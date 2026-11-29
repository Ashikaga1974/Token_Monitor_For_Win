using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using TokenMonitorForCcInWin.App.Localization;

namespace TokenMonitorForCcInWin.App;

/// <summary>
/// Wraps the system tray icon (notification area). The icon is drawn at runtime and
/// uses color to show whether Claude instances are active, with the count as a badge.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    // Status colors matching the widget (green = active, gray = inactive)
    private static readonly Color ActiveColor = Color.FromArgb(0x3D, 0xD6, 0x8C);
    private static readonly Color IdleColor = Color.FromArgb(0x5A, 0x5A, 0x66);

    private readonly NotifyIcon _notifyIcon;
    private readonly TrayMenuActions _actions;

    /// <summary>
    /// Creates the minimal tray icon with a context menu (Show/Settings/Exit) and double-click
    /// to show. All other options are in the settings dialog.
    /// </summary>
    public TrayIcon(TrayMenuActions actions)
    {
        _actions = actions;

        var menu = new ContextMenuStrip();
        // Rebuild on every open so the entries are correct after the language is changed at runtime
        menu.Opening += (_, _) => RebuildMenu(menu);
        RebuildMenu(menu);

        _notifyIcon = new NotifyIcon
        {
            Visible = true,
            ContextMenuStrip = menu,
            Text = Loc.T("App.Title"),
        };
        _notifyIcon.DoubleClick += (_, _) => actions.OnShow();

        Update(0, Loc.T("Common.NoValue"), Loc.T("Common.NoValue"));
    }

    private void RebuildMenu(ContextMenuStrip menu)
    {
        menu.Items.Clear();
        menu.Items.Add(Loc.T("Tray.Show"), null, (_, _) => _actions.OnShow());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Loc.T("Tray.Settings"), null, (_, _) => _actions.OnShowSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Loc.T("Tray.Exit"), null, (_, _) => _actions.OnExit());
    }

    /// <summary>
    /// Shows a notification as a tray balloon.
    /// </summary>
    public void ShowBalloon(string title, string message) =>
        _notifyIcon.ShowBalloonTip(5000, title, message, ToolTipIcon.Warning);

    /// <summary>
    /// Updates icon color, badge number and tooltip based on the active instances and the current
    /// usage. The usage values are passed in already formatted (e.g. "62%" or "–").
    /// </summary>
    public void Update(int activeSessionCount, string sessionPercent, string weeklyPercent)
    {
        Icon previous = _notifyIcon.Icon;
        _notifyIcon.Icon = RenderIcon(activeSessionCount);
        previous?.Dispose();

        string status = activeSessionCount switch
        {
            <= 0 => Loc.T("Tray.Tooltip.None"),
            1 => Loc.T("Tray.Tooltip.One"),
            _ => Loc.T("Tray.Tooltip.Many", activeSessionCount),
        };
        string usage = Loc.T("Tray.Tooltip.Usage",
            Loc.T("Limit.Session.Title"), sessionPercent, Loc.T("Limit.Weekly.Title"), weeklyPercent);

        // Combine status line and usage line (NotifyIcon.Text allows up to 127 characters on .NET)
        _notifyIcon.Text = $"{status}\n{usage}";
    }

    /// <summary>
    /// Draws a round status icon: green with a number when instances are active, gray otherwise.
    /// </summary>
    private static Icon RenderIcon(int count)
    {
        using var bitmap = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.Clear(Color.Transparent);

            Color fill = count > 0 ? ActiveColor : IdleColor;
            using var circleBrush = new SolidBrush(fill);
            graphics.FillEllipse(circleBrush, 1, 1, 30, 30);

            if (count > 0)
            {
                // Show more than 9 instances as "9+" so the number stays readable
                string text = count > 9 ? "9+" : count.ToString();
                float fontSize = count > 9 ? 13f : 17f;
                using var font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel);
                using var textBrush = new SolidBrush(Color.White);
                using var format = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center,
                };
                graphics.DrawString(text, font, textBrush, new RectangleF(0, 0, 32, 32), format);
            }
        }

        // Icon.FromHandle does not take ownership of the handle. Create a copy and free the GDI handle
        IntPtr hicon = bitmap.GetHicon();
        try
        {
            using Icon temporary = Icon.FromHandle(hicon);
            return (Icon)temporary.Clone();
        }
        finally
        {
            DestroyIcon(hicon);
        }
    }

    /// <summary>
    /// Removes the tray icon and releases its resources.
    /// </summary>
    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Icon?.Dispose();
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);
}
