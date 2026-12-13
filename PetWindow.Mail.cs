using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

internal sealed partial class PetWindow
{
    private const int MailWaveCount = 3;
    private const double MailWavePeriod = 0.70;
    private const double MailWaveDuration = MailWaveCount * MailWavePeriod;
    private const int MailHandWidth = 82;
    private const int MailHandHeight = 122;

    private sealed class MailNotice
    {
        internal int Id;
        internal string Source;
        internal DateTime Arrived;
    }

    private readonly List<MailNotice> mailNotices = new List<MailNotice>();
    private readonly Point[] mailGrip =
    {
        new Point(104, 366), new Point(95, 320), new Point(82, 282),
        new Point(50, 261), new Point(38, 230), new Point(36, 168),
        new Point(44, 122), new Point(38, 80), new Point(44, 54)
    };
    private PetMailConnection mailConnection;
    private Popup mailPopup;
    private Style mailButtonStyle;
    private StackPanel mailRows;
    private Button mailEnvelope;
    private readonly RotateTransform mailEnvelopeTilt = new RotateTransform();
    private BitmapSource[] mailFrames;
    private WriteableBitmap mailWaveFrame;
    private byte[] mailHandPixels;
    private byte[] mailMovedPixels;
    private DispatcherTimer mailTimer;
    private double mailProgress;
    private double mailWaveElapsed = MailWaveDuration;
    private bool mailWaveRequested;
    private long mailLastFrame;
    private string mailSession;
    private bool mailConnected;
    private string mailStatus;
    private int requestedMail;
    private DateTime mailOpenDeadline;

    private bool MailPoseActive { get { return mailProgress > 0; } }

    private void InitializeMail(Style style)
    {
        mailButtonStyle = style;
        mailRows = new StackPanel();
        var scroll = new ScrollViewer
        {
            Content = mailRows, MaxHeight = 295,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        mailPopup = new Popup
        {
            AllowsTransparency = true, Placement = PlacementMode.Custom, PlacementTarget = stage,
            CustomPopupPlacementCallback = PlaceMenu, StaysOpen = false,
            Child = new Border
            {
                Width = 256, Padding = new Thickness(10), Child = scroll,
                Background = Brush("#2B223B"), BorderBrush = Brush("#746198"),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12)
            }
        };
        mailPopup.Child.PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            mailPopup.IsOpen = false;
            e.Handled = true;
        };
        var outline = new Pen(Brush("#654778"), 1.35);
        var envelopeArt = new DrawingGroup();
        envelopeArt.Children.Add(new GeometryDrawing(Brush("#FFF4D7"), outline,
            new RectangleGeometry(new Rect(1, 4, 26, 17), 2, 2)));
        envelopeArt.Children.Add(new GeometryDrawing(null, outline,
            Geometry.Parse("M 2,5 L 14,14 L 26,5 M 2,20 L 11,12 M 26,20 L 17,12")));
        envelopeArt.Freeze();
        envelopeArtwork = new DrawingImage(envelopeArt);
        envelopeArtwork.Freeze();
        mailEnvelope = new Button
        {
            Content = new Image { Source = envelopeArtwork, Width = 32, Height = 24 },
            Width = 34, Height = 27, HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top, Template = petButton.Template,
            RenderTransform = mailEnvelopeTilt, RenderTransformOrigin = new Point(0.5, 0.90),
            Visibility = Visibility.Collapsed, Cursor = Cursors.Hand
        };
        AutomationProperties.SetName(mailEnvelope, UiText.T("邮件提醒"));
        mailEnvelope.Click += (_, __) => OpenRaisedNotice();
        stage.Children.Add(mailEnvelope);

        mailTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(20) };
        mailTimer.Tick += (_, __) => TickMail();
        Closed += (_, __) =>
        {
            mailConnection.Dispose();
            mailTimer.Stop();
            mailPopup.IsOpen = false;
        };
        mailConnection = new PetMailConnection(packet =>
        {
            if (!Dispatcher.HasShutdownStarted)
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => OnMailPacket(packet)));
        });
        InitializeChatTasks();
    }

    private void OnMailPacket(MailPacket packet)
    {
        if (packet == null)
        {
            mailConnected = false;
            requestedMail = 0;
        }
        else if (packet.type == "ready")
        {
            Guid sender;
            if (!Guid.TryParseExact(packet.session, "D", out sender)) return;
            if (mailSession != packet.session)
            {
                mailNotices.Clear();
                mailWaveRequested = false;
                requestedMail = 0;
                mailStatus = null;
                mailSession = packet.session;
            }
            mailConnected = true;
        }
        else if (mailConnected && packet.session == mailSession && packet.id > 0)
        {
            if (packet.type == "mail" && (packet.source == "Gmail" || packet.source == "IHEP"))
            {
                if (!mailNotices.Exists(notice => notice.Id == packet.id))
                {
                    mailNotices.Insert(0, new MailNotice { Id = packet.id, Source = packet.source, Arrived = DateTime.Now });
                    if (mailNotices.Count > 32) mailNotices.RemoveAt(mailNotices.Count - 1);
                    mailStatus = null;
                    mailWaveRequested = true;
                    NotifyInTray(TrayNotice.Mail, UiText.T("新邮件") + " · " + packet.source, UiText.T("你收到了一封新邮件。"));
                }
                mailConnection.Send(new MailPacket { type = "seen", session = mailSession, id = packet.id });
            }
            else if (packet.id == requestedMail && (packet.type == "opened" || packet.type == "unavailable"))
            {
                requestedMail = 0;
                mailNotices.RemoveAll(notice => notice.Id == packet.id);
                mailStatus = packet.type == "unavailable" ? "这封邮件已无法打开。" : null;
                if (packet.type == "opened") mailPopup.IsOpen = false;
            }
        }
        if (mailPopup.IsOpen) PopulateMailbox();
        StartMailTimer();
    }

    private void ShowMailbox()
    {
        ShowNoticePopup(false);
    }

    private void ShowChatTasks()
    {
        ShowNoticePopup(true);
    }

    private void ShowNoticePopup(bool tasks)
    {
        taskPopup = tasks;
        menu.IsOpen = false;
        PopulateMailbox();
        mailPopup.IsOpen = true;
        mailRows.Children[0].Focus();
    }

    private void PopulateMailbox()
    {
        mailRows.Children.Clear();
        var heading = new TextBlock
        {
            Text = UiText.T(taskPopup ? "ChatGPT 定时任务" : "邮件提醒"), Foreground = Brush("#FAF6FF"), FontWeight = FontWeights.SemiBold,
            FontSize = 15, Margin = new Thickness(10, 4, 8, 6), Focusable = true
        };
        mailRows.Children.Add(heading);
        string status = taskPopup
            ? taskNotices.Count == 0 ? (taskConnected ? "暂无定时任务更新。" : "等待 ChatGPT 浏览器扩展连接。") : null
            : !mailConnected ? "等待 Thunderbird 邮件扩展连接。" :
                mailStatus ?? (mailNotices.Count == 0 ? "暂无新邮件。" : null);
        if (status != null)
        {
            mailRows.Children.Add(new TextBlock
            {
                Text = UiText.T(status), Foreground = Brush("#DAD0EA"), TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(10, 4, 8, 8)
            });
        }
        if (taskPopup) AppendTaskNoticeRows();
        foreach (var notice in taskPopup ? Enumerable.Empty<MailNotice>() : mailNotices)
        {
            int id = notice.Id;
            var link = new Button
            {
                Content = string.Format(UiText.Culture, UiText.T("{0} · {1:t} · 打开邮件"), notice.Source, notice.Arrived),
                Style = mailButtonStyle, IsEnabled = mailConnected && requestedMail == 0, Cursor = Cursors.Hand
            };
            link.Click += (_, __) =>
            {
                requestedMail = id;
                mailOpenDeadline = DateTime.UtcNow.AddSeconds(8);
                mailConnection.Send(new MailPacket { type = "open", session = mailSession, id = id });
                PopulateMailbox();
                StartMailTimer();
            };
            mailRows.Children.Add(link);
        }
        if (mailNotices.Count > 0 || taskNotices.Count > 0)
        {
            var functions = new Button { Content = UiText.T("功能菜单"), Style = mailButtonStyle };
            functions.Click += (_, __) =>
            {
                mailPopup.IsOpen = false;
                ClearMailPose(true);
                ShowPetMenu();
                StartMailTimer();
            };
            mailRows.Children.Add(functions);
        }
    }

    private void StartMailTimer()
    {
        if (mailTimer.IsEnabled || !IsVisible && requestedMail == 0 && taskOpening == null) return;
        mailLastFrame = Stopwatch.GetTimestamp();
        mailTimer.Start();
    }

    private void TickMail()
    {
        long now = Stopwatch.GetTimestamp();
        double elapsed = Math.Min(0.065, (now - mailLastFrame) / (double)Stopwatch.Frequency);
        mailLastFrame = now;
        if (taskOpening != null && (!taskConnected || DateTime.UtcNow >= taskOpenDeadline))
            OpenTaskInDefaultBrowser(taskOpening);
        if (requestedMail != 0 && DateTime.UtcNow >= mailOpenDeadline)
        {
            requestedMail = 0;
            mailStatus = "未能打开邮件，请重试。";
            if (mailPopup.IsOpen) PopulateMailbox();
        }
        if (mailNotices.Count == 0)
            mailWaveRequested = false;

        if (!IsVisible)
        {
            if (requestedMail == 0 && taskOpening == null) mailTimer.Stop();
            return;
        }

        if (EdgeDockActive)
        {
            if (requestedMail == 0 && taskOpening == null) mailTimer.Stop();
            return;
        }

        if (BoardVisible || dragging || menu.IsOpen || settingsOpen || quickPromptOpen)
        {
            if (MailPoseActive || mailEnvelope.Visibility == Visibility.Visible)
                ClearMailPose(false);
            if (mailNotices.Count == 0 && taskNotices.Count == 0 && requestedMail == 0 && taskOpening == null) mailTimer.Stop();
            return;
        }

        bool waving = mailWaveElapsed < MailWaveDuration;
        var nextTask = taskNotices.LastOrDefault(task => task.Wave);
        if ((mailWaveRequested || nextTask != null) && mailProgress == 0)
        {
            if (pressed || singleClickTimer.IsEnabled || IsMenuMotion(motion))
                return;
            if (motion != Motion.Still)
                ClearHover();
            taskPose = nextTask;
        }

        bool wantWave = taskPose != null ? taskPose.Wave && taskNotices.Contains(taskPose) : mailWaveRequested;
        if ((wantWave || waving) && mailProgress < 1)
        {
            DrawMailPose(Math.Min(1, mailProgress + elapsed / 0.75));
            return;
        }
        if (wantWave || waving)
        {
            if (!waving)
            {
                if (taskPose != null) taskPose.Wave = false;
                else mailWaveRequested = false;
                mailWaveElapsed = 0;
            }
            bool stillUnread = taskPose != null ? taskNotices.Contains(taskPose) : mailNotices.Count > 0;
            double waveEnd = !stillUnread ?
                Math.Ceiling(mailWaveElapsed / MailWavePeriod) * MailWavePeriod : MailWaveDuration;
            mailWaveElapsed += elapsed;
            if (mailWaveElapsed >= waveEnd)
                mailWaveElapsed = MailWaveDuration;
            double wave = 0.5 - 0.5 * Math.Cos(2 * Math.PI * mailWaveElapsed / MailWavePeriod);
            DrawMailPose(1, wave);
            return;
        }
        if (MailPoseActive)
            DrawMailPose(Math.Max(0, mailProgress - elapsed / 0.54));
        if (!MailPoseActive)
        {
            ShowMailBadge();
            if (requestedMail == 0 && taskOpening == null && !mailWaveRequested && !taskNotices.Any(task => task.Wave))
                mailTimer.Stop();
        }
    }

    private void ClearMailPose(bool restoreStanding)
    {
        if (mailWaveElapsed < MailWaveDuration)
        {
            if (taskPose != null && taskNotices.Contains(taskPose)) taskPose.Wave = true;
            else if (taskPose == null && mailNotices.Count > 0) mailWaveRequested = true;
        }
        taskPose = null;
        mailWaveElapsed = MailWaveDuration;
        mailProgress = 0;
        mailEnvelope.Visibility = Visibility.Collapsed;
        if (restoreStanding) StandStill();
    }

    private void ShowMailBadge()
    {
        SetRaisedNoticeArtwork(taskNotices.Count > 0 &&
            (mailNotices.Count == 0 || taskNotices[0].Arrived >= mailNotices[0].Arrived));
        mailEnvelopeTilt.Angle = 0;
        mailEnvelope.Margin = new Thickness(BaseWidth / 2 + spriteViewport.Width / 2 - 9, 91, 0, 0);
        mailEnvelope.Opacity = settings.Opacity / 100.0;
        mailEnvelope.Visibility = mailNotices.Count > 0 || taskNotices.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void DrawMailPose(double progress, double wave = 0)
    {
        mailProgress = progress;
        if (progress == 0)
        {
            ClearMailPose(true);
            return;
        }
        if (mailFrames == null) mailFrames = MakeSingleArmFrames();
        SetRaisedNoticeArtwork(taskPose != null);
        double position = Ease(progress) * (mailFrames.Length - 1);
        if (wave > 0)
            DrawWavingHand(wave);
        else
            DrawSequence(mailFrames, position);
        int index = Math.Min((int)position, mailGrip.Length - 2);
        double fraction = position - index;
        Point grip = mailGrip[index] + (mailGrip[index + 1] - mailGrip[index]) * fraction;
        grip.X -= MailHandTravel((int)grip.Y, wave);
        double spriteScale = spriteViewport.Height / standing.PixelHeight;
        double left = (BaseWidth - standing.PixelWidth * spriteScale) / 2;
        double top = BaseHeight - 6 - (180 + spriteViewport.Height + 1) / 2;
        mailEnvelope.Margin = new Thickness(left + grip.X * spriteScale - mailEnvelope.Width / 2,
            top + grip.Y * spriteScale - mailEnvelope.Height * 0.90, 0, 0);
        mailEnvelopeTilt.Angle = -36 * wave;
        mailEnvelope.Opacity = Ease(progress / 0.30) * settings.Opacity / 100.0;
        mailEnvelope.Visibility = Visibility.Visible;
    }

    private static double MailHandTravel(int y, double wave)
    {
        return 30 * wave * Ease((MailHandHeight - y) / (double)(MailHandHeight - 54));
    }

    private void DrawWavingHand(double wave)
    {
        // Bend only the part of the raised forearm outside the horn. The elbow and body stay fixed.
        const int channels = 4;
        const int stride = MailHandWidth * channels;
        var bounds = new Int32Rect(0, 0, MailHandWidth, MailHandHeight);
        if (mailWaveFrame == null)
        {
            var raised = mailFrames[mailFrames.Length - 1];
            mailWaveFrame = new WriteableBitmap(raised);
            mailHandPixels = new byte[stride * MailHandHeight];
            mailMovedPixels = new byte[mailHandPixels.Length];
            raised.CopyPixels(bounds, mailHandPixels, stride, 0);
        }
        for (int y = 0; y < MailHandHeight; y++)
        {
            int row = y * stride;
            int edge = Math.Max(78, 81 - Math.Max(0, y - 90) / 6);
            double travel = MailHandTravel(y, wave);
            int offset = (int)travel;
            double fraction = travel - offset;
            for (int x = 0; x < edge; x++)
            {
                int sample = x + offset;
                for (int channel = 0; channel < channels; channel++)
                {
                    int from = row + sample * channels + channel;
                    int current = sample < edge ? mailHandPixels[from] : 0;
                    int next = sample + 1 < edge ? mailHandPixels[from + channels] : 0;
                    mailMovedPixels[row + x * channels + channel] =
                        (byte)(current + (next - current) * fraction + 0.5);
                }
            }
            int edgeOffset = edge * channels;
            Buffer.BlockCopy(mailHandPixels, row + edgeOffset, mailMovedPixels, row + edgeOffset, stride - edgeOffset);
        }
        mailWaveFrame.WritePixels(bounds, mailMovedPixels, stride, 0);
        Pose(mailWaveFrame);
    }

    private BitmapSource[] MakeSingleArmFrames(bool right = false)
    {
        // The existing lift sequence supplies the left sleeve and hand. Keep the standing figure on the right.
        var arm = Geometry.Parse("M 0,0 L 117,0 L 116,105 L 100,160 L 105,219 L 116,258 L 147,279 L 153,321 L 133,356 L 127,386 L 0,386 Z");
        if (right)
        {
            arm = arm.CloneCurrentValue();
            arm.Transform = new MatrixTransform(-1, 0, 0, 1, standing.PixelWidth, 0);
        }
        var frame = new Rect(0, 0, standing.PixelWidth, standing.PixelHeight);
        var outsideArm = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(frame), arm);
        var result = new BitmapSource[mailGrip.Length];
        result[0] = standing;
        for (int i = 1; i < result.Length; i++)
        {
            var visual = new DrawingVisual();
            using (var drawing = visual.RenderOpen())
            {
                drawing.PushClip(outsideArm);
                drawing.DrawImage(standing, frame);
                drawing.Pop();
                drawing.PushClip(arm);
                drawing.DrawImage(boardFrames[6 + i], frame);
                drawing.Pop();
            }
            var bitmap = new RenderTargetBitmap(standing.PixelWidth, standing.PixelHeight, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            result[i] = bitmap;
        }
        return result;
    }
}
