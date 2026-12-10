using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

internal sealed partial class PetWindow
{
    private const string ChatSchedules = "https://chatgpt.com/schedules";
    private static readonly Regex TaskToken = new Regex(@"^[a-f0-9]{64}\z", RegexOptions.CultureInvariant);
    private static readonly Regex ChatConversation = new Regex(
        @"^/(?:g/g-(?:p-)?[a-z0-9_-]{6,100}/)?c/[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex ChatQuery = new Regex(
        @"^\?(?:message_id|messageId|workspace_id|task_id)=[a-zA-Z0-9_-]{1,100}(?:&(?:message_id|messageId|workspace_id|task_id)=[a-zA-Z0-9_-]{1,100})*\z",
        RegexOptions.CultureInvariant);

    private sealed class ChatTaskNotice
    {
        internal string Token, Url;
        internal DateTime Arrived;
        internal bool Wave = true;
    }

    private readonly List<ChatTaskNotice> taskNotices = new List<ChatTaskNotice>();
    private readonly Queue<string> openedTasks = new Queue<string>();
    private PetMailConnection taskConnection;
    private bool taskConnected, taskPopup;
    private DrawingImage envelopeArtwork, taskArtwork;
    private ChatTaskNotice taskPose, taskOpening;
    private DateTime taskOpenDeadline;

    private void InitializeChatTasks()
    {
        var border = new Pen(Brush("#295B60"), 1.45);
        var bubble = new DrawingGroup();
        bubble.Children.Add(new GeometryDrawing(Brush("#D8FFF3"), border,
            Geometry.Parse("M 3,2 L 25,2 Q 28,2 28,5 L 28,16 Q 28,19 25,19 L 16,19 L 10,24 L 10,19 L 3,19 Q 0,19 0,16 L 0,5 Q 0,2 3,2 Z")));
        foreach (double x in new[] { 7.0, 14.0, 21.0 })
            bubble.Children.Add(new GeometryDrawing(Brush("#297276"), null,
                new EllipseGeometry(new Point(x, 10.5), 1.45, 1.45)));
        bubble.Freeze();
        taskArtwork = new DrawingImage(bubble);
        taskArtwork.Freeze();

        taskConnection = new PetMailConnection(packet =>
        {
            if (!Dispatcher.HasShutdownStarted)
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => OnChatTaskPacket(packet)));
        }, true);
        Closed += (_, __) => taskConnection.Dispose();
    }

    private static bool IsSafeTaskUrl(string link)
    {
        Uri url;
        return link != null && link.Length <= 2048 && Uri.TryCreate(link, UriKind.Absolute, out url) &&
            url.Scheme == Uri.UriSchemeHttps && url.Host == "chatgpt.com" && url.IsDefaultPort &&
            url.UserInfo.Length == 0 && url.Fragment.Length == 0 &&
            (link == ChatSchedules || ChatConversation.IsMatch(url.AbsolutePath) &&
                (url.Query.Length == 0 || ChatQuery.IsMatch(url.Query)));
    }

    private void OnChatTaskPacket(MailPacket packet)
    {
        if (packet == null) taskConnected = false;
        else if (packet.type == "ready")
        {
            taskConnected = true;
            taskConnection.Send(new MailPacket { type = "ready" });
        }
        else if (taskConnected && packet.token != null && TaskToken.IsMatch(packet.token))
        {
            if (packet.type == "task" && IsSafeTaskUrl(packet.url))
            {
                if (openedTasks.Contains(packet.token))
                    taskConnection.Send(new MailPacket { type = "forgetTask", token = packet.token });
                else if (!taskNotices.Any(task => task.Token == packet.token))
                {
                    taskNotices.Insert(0, new ChatTaskNotice { Token = packet.token, Url = packet.url, Arrived = DateTime.Now });
                    if (taskNotices.Count > 64) taskNotices.RemoveAt(taskNotices.Count - 1);
                    NotifyInTray(TrayNotice.ChatTask, UiText.T("ChatGPT 定时任务"),
                        UiText.T("你有新的 ChatGPT 定时任务更新。"));
                }
            }
            else if (taskOpening != null && taskOpening.Token == packet.token)
            {
                if (packet.type == "openedTask") FinishTaskOpen(taskOpening);
                else if (packet.type == "openTaskFailed") OpenTaskInDefaultBrowser(taskOpening);
            }
        }
        if (mailPopup.IsOpen && taskPopup) PopulateMailbox();
        StartMailTimer();
    }

    private void OpenRaisedNotice()
    {
        var task = taskPose ?? (MailPoseActive ? null : taskNotices.FirstOrDefault(
            notice => mailNotices.Count == 0 || notice.Arrived >= mailNotices[0].Arrived));
        if (task != null && taskNotices.Contains(task))
            OpenTaskNotice(task);
        else
            ShowMailbox();
    }

    private void OpenTaskNotice(ChatTaskNotice task)
    {
        if (taskOpening != null || !taskNotices.Contains(task)) return;
        if (!taskConnected)
        {
            OpenTaskInDefaultBrowser(task);
            return;
        }
        taskOpening = task;
        taskOpenDeadline = DateTime.UtcNow.AddSeconds(5);
        taskConnection.Send(new MailPacket { type = "openTask", token = task.Token, url = task.Url });
        StartMailTimer();
    }

    private void OpenTaskInDefaultBrowser(ChatTaskNotice task)
    {
        taskOpening = null;
        RunMenuAction(() =>
        {
            openLink(task.Url);
            FinishTaskOpen(task);
        });
    }

    private void FinishTaskOpen(ChatTaskNotice task)
    {
        taskOpening = null;
        taskNotices.Remove(task);
        openedTasks.Enqueue(task.Token);
        if (openedTasks.Count > 128) openedTasks.Dequeue();
        if (taskConnected) taskConnection.Send(new MailPacket { type = "forgetTask", token = task.Token });
        if (mailPopup.IsOpen && taskPopup) mailPopup.IsOpen = false;
        StartMailTimer();
    }

    private void AppendTaskNoticeRows()
    {
        foreach (var task in taskNotices)
        {
            var button = new Button
            {
                Content = string.Format(UiText.Culture, UiText.T("{0:t} · {1}"), task.Arrived,
                    UiText.T(task.Url == ChatSchedules ? "打开任务列表" : "打开任务对话")),
                Style = mailButtonStyle, IsEnabled = taskOpening == null
            };
            button.Click += (_, __) => OpenTaskNotice(task);
            mailRows.Children.Add(button);
        }
        if (taskNotices.Count != 0) return;
        var overview = new Button { Content = UiText.T("打开任务列表"), Style = mailButtonStyle };
        overview.Click += (_, __) => { mailPopup.IsOpen = false; OpenWebsite(ChatSchedules); };
        mailRows.Children.Add(overview);
    }

    private void SetRaisedNoticeArtwork(bool task)
    {
        var image = (Image)mailEnvelope.Content;
        var artwork = task ? taskArtwork : envelopeArtwork;
        if (image.Source != artwork) image.Source = artwork;
        string name = UiText.T(task ? "ChatGPT 定时任务" : "邮件提醒");
        AutomationProperties.SetName(mailEnvelope, name);
        mailEnvelope.ToolTip = name;
    }
}
