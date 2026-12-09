using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    private BitmapSource[] mailFrames;
    private DispatcherTimer mailTimer;
    private double mailProgress;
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
        var envelope = new DrawingImage(new GeometryDrawing(Brush("#FFF4D7"),
            new Pen(Brush("#654778"), 1.45),
            Geometry.Parse("M 1,4 L 25,4 Q 27,4 27,6 L 27,19 Q 27,21 25,21 L 3,21 Q 1,21 1,19 Z M 2,5 L 14,14 L 26,5 M 2,20 L 10,12 M 26,20 L 18,12")));
        mailEnvelope = new Button
        {
            Content = new Image { Source = envelope, Width = 27, Height = 20 },
            Width = 29, Height = 23, HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top, Template = petButton.Template,
            Visibility = Visibility.Collapsed, Cursor = Cursors.Hand
        };
        AutomationProperties.SetName(mailEnvelope, UiText.T("邮件提醒"));
        mailEnvelope.Click += (_, __) => ShowMailbox();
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
            Text = UiText.T("邮件提醒"), Foreground = Brush("#FAF6FF"), FontWeight = FontWeights.SemiBold,
            FontSize = 15, Margin = new Thickness(10, 4, 8, 6), Focusable = true
        };
        mailRows.Children.Add(heading);
        string status = !mailConnected ? "等待 Thunderbird 邮件扩展连接。" :
            mailStatus ?? (mailNotices.Count == 0 ? "暂无新邮件。" : null);
        if (status != null)
        {
            mailRows.Children.Add(new TextBlock
            {
                Text = UiText.T(status), Foreground = Brush("#DAD0EA"), TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(10, 4, 8, 8)
            });
        }
        foreach (var notice in mailNotices)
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
        if (MailPoseActive)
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
        if (mailTimer.IsEnabled) return;
        mailLastFrame = Stopwatch.GetTimestamp();
        mailTimer.Start();
    }

    private void TickMail()
    {
        long now = Stopwatch.GetTimestamp();
        double elapsed = Math.Min(0.065, (now - mailLastFrame) / (double)Stopwatch.Frequency);
        mailLastFrame = now;
        if (requestedMail != 0 && DateTime.UtcNow >= mailOpenDeadline)
        {
            requestedMail = 0;
            mailStatus = "未能打开邮件，请重试。";
            if (mailPopup.IsOpen) PopulateMailbox();
        }
        if (BoardVisible || dragging)
        {
            if (mailProgress > 0) ClearMailPose(false);
            if (mailNotices.Count == 0 && requestedMail == 0) mailTimer.Stop();
            return;
        }

        bool raise = mailNotices.Count > 0 && !menu.IsOpen && !settingsOpen;
        if (raise && mailProgress == 0)
        {
            if (pressed || singleClickTimer.IsEnabled || IsMenuMotion(motion))
                return;
            if (motion != Motion.Still)
                ClearHover();
        }

        double target = raise ? 1 : 0;
        double next = raise ? Math.Min(target, mailProgress + elapsed / 0.75) :
            Math.Max(target, mailProgress - elapsed / 0.54);
        if (next != mailProgress)
            DrawMailPose(next);
        if ((mailNotices.Count == 0 && mailProgress == 0 || mailProgress == 1) && requestedMail == 0)
            mailTimer.Stop();
    }

    private void ClearMailPose(bool restoreStanding)
    {
        mailProgress = 0;
        mailEnvelope.Visibility = Visibility.Collapsed;
        if (restoreStanding) StandStill();
    }

    private void DrawMailPose(double progress)
    {
        mailProgress = progress;
        if (progress == 0)
        {
            ClearMailPose(true);
            return;
        }
        if (mailFrames == null) mailFrames = MakeMailFrames();
        double position = Ease(progress) * (mailFrames.Length - 1);
        DrawSequence(mailFrames, position);
        int index = Math.Min((int)position, mailGrip.Length - 2);
        double fraction = position - index;
        Point grip = mailGrip[index] + (mailGrip[index + 1] - mailGrip[index]) * fraction;
        double spriteScale = spriteViewport.Height / standing.PixelHeight;
        double left = (BaseWidth - standing.PixelWidth * spriteScale) / 2;
        double top = BaseHeight - 6 - (180 + spriteViewport.Height + 1) / 2;
        mailEnvelope.Margin = new Thickness(left + grip.X * spriteScale - 14.5,
            top + grip.Y * spriteScale - 21, 0, 0);
        mailEnvelope.Opacity = Ease(progress / 0.30) * settings.Opacity / 100.0;
        mailEnvelope.Visibility = Visibility.Visible;
    }

    private BitmapSource[] MakeMailFrames()
    {
        // The existing lift sequence supplies the left sleeve and hand. Keep the standing figure on the right.
        var arm = Geometry.Parse("M 0,0 L 117,0 L 116,105 L 100,160 L 105,219 L 116,258 L 147,279 L 153,321 L 133,356 L 127,386 L 0,386 Z");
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
