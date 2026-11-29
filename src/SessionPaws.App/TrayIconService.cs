using Forms = System.Windows.Forms;

namespace SessionPaws.App;

public sealed class TrayIconService : IDisposable
{
    private readonly Forms.ContextMenuStrip _contextMenu;
    private readonly Forms.NotifyIcon _notifyIcon;
    private bool _disposed;

    public TrayIconService(Action showPet, Action refresh, Action settings, Action exit)
    {
        _contextMenu = new Forms.ContextMenuStrip();
        _contextMenu.Items.Add("显示桌宠", null, (_, _) => showPet());
        _contextMenu.Items.Add("立即刷新", null, (_, _) => refresh());
        _contextMenu.Items.Add("设置...", null, (_, _) => settings());
        _contextMenu.Items.Add(new Forms.ToolStripSeparator());
        _contextMenu.Items.Add("退出", null, (_, _) => exit());

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "SessionPaws",
            Visible = true,
            ContextMenuStrip = _contextMenu,
        };
        _notifyIcon.DoubleClick += (_, _) => showPet();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip = null;
        _notifyIcon.Dispose();
        _contextMenu.Dispose();
    }
}
