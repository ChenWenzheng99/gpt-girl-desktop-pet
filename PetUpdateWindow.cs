using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

internal sealed class PetUpdateWindow : PetDialog
{
    private readonly Button check;
    private readonly Button install;
    private readonly Button close;
    private readonly TextBlock status;
    private readonly Func<Window, bool> saveSettings;
    private PetUpdate update;
    private bool downloading;
    private bool closed;

    internal PreparedPetUpdate PreparedUpdate { get; private set; }

    internal PetUpdateWindow(Func<Window, bool> saveSettings) : base("软件更新", 465, 240)
    {
        this.saveSettings = saveSettings;
        ResizeMode = ResizeMode.NoResize;
        var panel = new DockPanel { Margin = new Thickness(22, 18, 22, 20) };
        Content = panel;
        AddDocked(panel, Label("软件更新", 22, true), Dock.Top);
        var current = Label("", 14, false);
        current.Text = string.Format(UiText.T("当前版本 v{0}"), PetUpdate.InstalledVersion);
        current.Margin = new Thickness(0, 8, 0, 10);
        AddDocked(panel, current, Dock.Top);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        check = ActionButton("检查更新", async () => await CheckAsync());
        install = ActionButton("一键更新", async () => await InstallAsync());
        close = ActionButton("关闭", () => DialogResult = false);
        install.IsEnabled = false;
        actions.Children.Add(check);
        actions.Children.Add(install);
        actions.Children.Add(close);
        AddDocked(panel, actions, Dock.Bottom);

        status = Label("检查 GitHub 上的最新正式版。", 14, false);
        status.Foreground = Muted;
        status.Margin = new Thickness(0, 0, 0, 10);
        panel.Children.Add(new ScrollViewer { Content = status, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Closing += (_, e) => e.Cancel = downloading;
        Closed += (_, __) => closed = true;
    }

    private async Task CheckAsync()
    {
        update = null;
        check.IsEnabled = false;
        install.IsEnabled = false;
        status.Text = UiText.T("正在检查更新…");
        try
        {
            update = await PetUpdate.CheckAsync();
            if (closed)
                return;
            status.Text = update == null ? UiText.T("当前已是最新版本。") :
                string.Format(UiText.T("发现新版 v{0}。下载校验后，桌宠会自动重启。"), update.Version);
            install.IsEnabled = update != null;
        }
        catch (Exception error)
        {
            if (!closed)
                status.Text = UiText.T("检查更新失败。") + Environment.NewLine + error.Message;
        }
        finally
        {
            if (!closed)
                check.IsEnabled = true;
        }
    }

    private async Task InstallAsync()
    {
        downloading = true;
        check.IsEnabled = false;
        install.IsEnabled = false;
        close.IsEnabled = false;
        status.Text = UiText.T("正在下载更新…");
        try
        {
            var progress = new Progress<int>(percent =>
            {
                if (downloading)
                    status.Text = percent < 100 ? string.Format(UiText.T("正在下载更新… {0}%"), percent) : UiText.T("正在校验更新包…");
            });
            var prepared = await update.PrepareAsync(progress);
            try
            {
                if (saveSettings(this))
                    PreparedUpdate = prepared;
                else
                    status.Text = UiText.T("保存设置失败。请重试。");
            }
            finally
            {
                if (PreparedUpdate == null)
                    prepared.Dispose();
            }
        }
        catch (Exception error)
        {
            status.Text = UiText.T("准备更新失败。") + Environment.NewLine + error.Message;
        }
        finally
        {
            downloading = false;
            check.IsEnabled = true;
            install.IsEnabled = true;
            close.IsEnabled = true;
        }
        if (PreparedUpdate != null)
            DialogResult = true;
    }
}
