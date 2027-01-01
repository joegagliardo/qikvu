using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QikVu.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly Icon _icon;
    private readonly ToolStripMenuItem _hotkeyInfoItem;

    public event Action? OpenSettingsRequested;
    public event Action? OpenImageFileRequested;
    public event Action? OpenImageFolderRequested;
    public event Action? QuitRequested;

    public TrayIconService()
    {
        _icon = CreateAppIcon();

        var menu = new ContextMenuStrip();
        _hotkeyInfoItem = new ToolStripMenuItem("Trigger Key: Space") { Enabled = false };
        menu.Items.Add(_hotkeyInfoItem);
        menu.Items.Add(new ToolStripSeparator());

        var openImageItem = new ToolStripMenuItem("Open Image in QikVu Viewer...");
        openImageItem.Click += (_, _) => OpenImageFileRequested?.Invoke();
        menu.Items.Add(openImageItem);

        var openFolderItem = new ToolStripMenuItem("Open Image Folder as Tiles...");
        openFolderItem.Click += (_, _) => OpenImageFolderRequested?.Invoke();
        menu.Items.Add(openFolderItem);

        var settingsItem = new ToolStripMenuItem("Settings...");
        settingsItem.Click += (_, _) => OpenSettingsRequested?.Invoke();
        menu.Items.Add(settingsItem);

        menu.Items.Add(new ToolStripSeparator());

        var quitItem = new ToolStripMenuItem("Quit QikVu");
        quitItem.Click += (_, _) => QuitRequested?.Invoke();
        menu.Items.Add(quitItem);

        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = "QikVu — Press Space in Explorer to preview",
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => OpenSettingsRequested?.Invoke();
    }

    public void UpdateTriggerKeyLabel(string displayText)
    {
        _hotkeyInfoItem.Text = $"Trigger Key: {displayText}";
        string tip = $"QikVu — Press {displayText} in Explorer";
        _notifyIcon.Text = tip.Length > 63 ? tip[..63] : tip;
    }

    public void ShowStartupBalloon(string triggerKeyDisplay)
    {
        _notifyIcon.ShowBalloonTip(
            2800,
            "QikVu is running",
            $"Select a file in Explorer and press {triggerKeyDisplay} to preview. Right-click this tray icon for Settings.",
            ToolTipIcon.Info);
    }

    private static Icon CreateAppIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var bgBrush = new SolidBrush(Color.FromArgb(255, 10, 132, 255));
        g.FillEllipse(bgBrush, 1, 1, 30, 30);

        // Stylized eye / magnifying glass emblem
        using var whitePen = new Pen(Color.White, 2.4f);
        g.DrawEllipse(whitePen, 7, 7, 13, 13);
        g.DrawLine(whitePen, 18, 18, 25, 25);

        IntPtr hIcon = bmp.GetHicon();
        return Icon.FromHandle(hIcon);
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _icon.Dispose();
    }
}
