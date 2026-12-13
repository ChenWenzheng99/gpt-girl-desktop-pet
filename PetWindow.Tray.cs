using System;
using System.Drawing;
using System.Reflection;
using Forms = System.Windows.Forms;

internal sealed partial class PetWindow
{
    private enum TrayNotice { None, Mail, Reminder, ChatTask }

    private Forms.NotifyIcon trayIcon;
    private Forms.ContextMenuStrip trayMenu;
    private Forms.ToolStripMenuItem trayVisibility, trayExit;
    private TrayNotice lastTrayNotice;

    private void InitializeTray()
    {
        trayVisibility = new Forms.ToolStripMenuItem();
        trayVisibility.Click += (_, __) => ToggleTrayVisibility();
        trayExit = new Forms.ToolStripMenuItem();
        trayExit.Click += (_, __) => Close();
        trayMenu = new Forms.ContextMenuStrip();
        trayMenu.Items.AddRange(new Forms.ToolStripItem[] { trayVisibility, new Forms.ToolStripSeparator(), trayExit });
        trayMenu.Opening += (_, __) => UpdateTrayLabels();

        Icon icon;
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("PetArt.pet.ico"))
        using (var source = new Icon(stream))
            icon = (Icon)source.Clone();
        trayIcon = new Forms.NotifyIcon { ContextMenuStrip = trayMenu, Icon = icon };
        trayIcon.MouseClick += (_, click) =>
        {
            if (click.Button == Forms.MouseButtons.Left) ToggleTrayVisibility();
        };
        trayIcon.BalloonTipClicked += (_, __) => OpenTrayNotice();
        UpdateTrayLabels();
        trayIcon.Visible = true;
        Closed += (_, __) =>
        {
            trayIcon.Visible = false;
            trayIcon.Dispose();
            trayMenu.Dispose();
            icon.Dispose();
        };
    }

    private void UpdateTrayLabels()
    {
        if (trayIcon == null) return;
        trayIcon.Text = UiText.T("GPT 娘桌宠");
        trayVisibility.Text = UiText.T(IsVisible ? "隐藏到托盘" : "显示桌宠");
        trayExit.Text = UiText.T("退出桌宠");
    }

    private void ToggleTrayVisibility()
    {
        if (IsVisible) HideToTray();
        else RestoreFromTray();
    }

    private void HideToTray()
    {
        if (!IsVisible || settingsOpen || quickPromptOpen) return;
        menu.IsOpen = false;
        mailPopup.IsOpen = false;
        reminderBusyPopup.IsOpen = false;
        singleClickTimer.Stop();
        pressed = dragging = false;
        if (petButton.IsMouseCaptured) petButton.ReleaseMouseCapture();
        HideBoard();
        ExitEdgeDock();
        ClearMailPose(true);
        ClearHover();
        Hide();
        if (requestedMail == 0 && taskOpening == null) mailTimer.Stop();
        UpdateTrayLabels();
    }

    internal void RestoreFromTray()
    {
        if (Dispatcher.HasShutdownStarted) return;
        if (!IsVisible)
        {
            Show();
            StartMailTimer();
        }
        ExitEdgeDock();
        if (!settingsOpen && !quickPromptOpen) Activate();
        UpdateTrayLabels();
    }

    private void NotifyInTray(TrayNotice notice, string title, string detail)
    {
        if (trayIcon == null || (IsVisible && !EdgeDockActive)) return;
        lastTrayNotice = notice;
        trayIcon.ShowBalloonTip(6000, title, detail.Length > 200 ? detail.Substring(0, 197) + "…" : detail,
            Forms.ToolTipIcon.Info);
    }

    private void OpenTrayNotice()
    {
        TrayNotice notice = lastTrayNotice;
        lastTrayNotice = TrayNotice.None;
        if (IsVisible && edgeDockAnchor.HasValue) RevealEdgeForAction();
        else RestoreFromTray();
        if (notice == TrayNotice.Mail && mailNotices.Count > 0 && !BoardVisible)
            ShowMailbox();
        if (notice == TrayNotice.ChatTask && taskNotices.Count > 0)
            OpenTaskNotice(taskNotices[0]);
        if (notice == TrayNotice.Reminder && reminderTimer.IsEnabled)
            TickReminders();
    }
}
