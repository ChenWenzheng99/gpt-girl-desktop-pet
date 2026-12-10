using System;
using System.Windows;
using System.Windows.Controls;

internal sealed class PetSyncWindow : PetDialog
{
    private readonly TextBlock account, status;
    private readonly Button connect, sync, disconnect, login;
    private readonly CheckBox automatic;
    private readonly Action<bool> changeAutomatic;
    private bool rendering;

    internal PetSyncWindow(Action openLogin, Action connectAccount, Action syncNow, Action disconnectAccount,
        Action<bool> changeAutomatic, Action install)
        : base("GitHub 同步", 570, 364)
    {
        this.changeAutomatic = changeAutomatic;
        MinWidth = 485;
        MinHeight = 340;
        var root = new DockPanel { Margin = new Thickness(22) };
        Content = root;
        AddDocked(root, Label("GitHub 同步", 24, true), Dock.Top);

        var actions = new WrapPanel { Margin = new Thickness(0, 13, 0, 0) };
        var close = ActionButton("关闭", Close);
        close.IsCancel = true;
        sync = ActionButton("立即同步", syncNow);
        disconnect = ActionButton("断开本机同步", disconnectAccount);
        actions.Children.Add(sync);
        actions.Children.Add(disconnect);
        actions.Children.Add(close);
        AddDocked(root, actions, Dock.Bottom);

        var body = new StackPanel { Margin = new Thickness(0, 14, 0, 0) };
        root.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        account = Label("", 16, true);
        body.Children.Add(account);
        var help = Label("全局设置、网址和提醒跨设备同步。应用快捷项及其路径由各设备保存。各设备使用同一 GitHub 账号。", 14, false);
        help.Margin = new Thickness(0, 7, 0, 10);
        body.Children.Add(help);
        var setup = new WrapPanel();
        login = ActionButton("在浏览器登录 GitHub", openLogin);
        connect = ActionButton("连接当前账号并同步", connectAccount);
        setup.Children.Add(login);
        setup.Children.Add(connect);
        setup.Children.Add(ActionButton("安装 GitHub CLI", install));
        body.Children.Add(setup);
        automatic = new CheckBox { Content = UiText.T("桌宠运行时自动同步"), Margin = new Thickness(0, 14, 0, 8) };
        automatic.Checked += (_, __) => SetAutomatic(true);
        automatic.Unchecked += (_, __) => SetAutomatic(false);
        body.Children.Add(automatic);
        status = Label("", 13, false);
        status.Foreground = Muted;
        body.Children.Add(status);
    }

    internal void Render(string loginName, bool enabled, bool auto, bool busy, string message)
    {
        rendering = true;
        account.Text = enabled ? string.Format(UiText.T("已连接 GitHub 账号 @{0}"), loginName) : UiText.T("本机尚未启用同步");
        status.Text = message;
        login.IsEnabled = !busy;
        connect.IsEnabled = !enabled && !busy;
        sync.IsEnabled = disconnect.IsEnabled = automatic.IsEnabled = enabled && !busy;
        automatic.IsChecked = auto && enabled;
        rendering = false;
    }

    private void SetAutomatic(bool value)
    {
        if (!rendering) changeAutomatic(value);
    }
}
