using System.Windows;

namespace AttackSharkR6;

public partial class App : Application
{
    private System.Windows.Forms.NotifyIcon? _notifyIcon;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _notifyIcon = new System.Windows.Forms.NotifyIcon
        {
            Text    = "Attack Shark R6",
            Visible = true,
            Icon    = CreateIcon(),
        };

        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("Abrir", null, (_, _) => MostrarJanela());
        menu.Items.Add("-");
        menu.Items.Add("Sair", null, (_, _) =>
        {
            _notifyIcon?.Dispose();
            _notifyIcon = null;
            Shutdown();
        });
        _notifyIcon.ContextMenuStrip = menu;
        _notifyIcon.DoubleClick += (_, _) => MostrarJanela();
    }

    private void MostrarJanela()
    {
        if (MainWindow == null) return;
        MainWindow.Show();
        MainWindow.WindowState = WindowState.Normal;
        MainWindow.Activate();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _notifyIcon?.Dispose();
        base.OnExit(e);
    }

    public void MostrarNotificacao(string titulo, string texto)
        => _notifyIcon?.ShowBalloonTip(4000, titulo, texto, System.Windows.Forms.ToolTipIcon.Info);

    private static System.Drawing.Icon CreateIcon()
    {
        var bmp = new System.Drawing.Bitmap(16, 16);
        using var g = System.Drawing.Graphics.FromImage(bmp);
        g.Clear(System.Drawing.Color.Transparent);
        g.FillEllipse(
            new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(0xA7, 0x8B, 0xFA)),
            1, 1, 14, 14);
        return System.Drawing.Icon.FromHandle(bmp.GetHicon());
    }
}
