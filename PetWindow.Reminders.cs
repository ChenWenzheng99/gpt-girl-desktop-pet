using System;
using System.Linq;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

internal sealed partial class PetWindow
{
    private ReminderStore reminderStore;
    private Exception reminderStoreError;
    private DispatcherTimer reminderTimer;
    private Border reminderCard;
    private Path reminderClock;
    private readonly RotateTransform reminderClockTilt = new RotateTransform();
    private TextBlock reminderKind, reminderTime, reminderSubject, reminderBusyText;
    private Button reminderJoin, reminderPause, reminderExtend, reminderClose;
    private Popup reminderBusyPopup;
    private Style reminderButtonStyle;
    private ReminderAlert currentReminder;
    private string viewedCountdown;
    private string lastReminderNotified;
    private DateTime reminderPreviewUntil;

    private void InitializeReminders(Style style)
    {
        reminderButtonStyle = style;
        try { reminderStore = new ReminderStore(settingsStore.ProfileDirectory); }
        catch (Exception error) { reminderStoreError = error; }

        reminderCard = CreateReminderCard();
        stage.Children.Add(reminderCard);
        reminderClock = CreateReminderClock();
        stage.Children.Add(reminderClock);
        reminderBusyText = new TextBlock
        {
            Foreground = Brush("#FCF7FF"), FontSize = 14, TextWrapping = TextWrapping.Wrap
        };
        reminderBusyPopup = new Popup
        {
            Placement = PlacementMode.Custom, PlacementTarget = stage, CustomPopupPlacementCallback = PlaceMenu,
            AllowsTransparency = true, StaysOpen = true, IsHitTestVisible = false,
            Child = new Border
            {
                Width = 238, Padding = new Thickness(14, 10, 14, 10), CornerRadius = new CornerRadius(11),
                Background = Brush("#3B2951"), Child = reminderBusyText, IsHitTestVisible = false
            }
        };

        reminderTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(450) };
        reminderTimer.Tick += (_, __) => TickReminders();
        if (reminderStore != null) reminderTimer.Start();
        Closed += (_, __) => { reminderTimer.Stop(); reminderBusyPopup.IsOpen = false; };
    }

    private void OpenReminderPage()
    {
        if (settingsOpen) return;
        if (reminderStore == null)
        {
            MessageBox.Show(this, UiText.T("无法读取提醒列表。") + "\n" + reminderStoreError.Message, Title);
            return;
        }
        settingsOpen = true;
        string countdown = null;
        try
        {
            var window = new PetReminderWindow(reminderStore) { Owner = this };
            window.ShowDialog();
            countdown = window.CountdownToShow;
        }
        finally { settingsOpen = false; }
        if (countdown != null)
        {
            viewedCountdown = countdown;
            RefreshReminderCard();
            RaiseBoard(false, true);
        }
    }

    private void TickReminders()
    {
        DateTime now = DateTime.UtcNow;
        try { reminderStore.ClaimDue(now); }
        catch (Exception error)
        {
            reminderTimer.Stop();
            RunMenuAction(() => { throw new InvalidOperationException(UiText.T("无法保存提醒状态。"), error); });
            return;
        }
        var pending = reminderStore.Alerts();
        var first = pending.FirstOrDefault();
        if (first != null)
        {
            string token = first.Id + ":" + first.DueUtc.Ticks;
            if (token != lastReminderNotified)
            {
                lastReminderNotified = token;
                SystemSounds.Exclamation.Play();
                reminderPreviewUntil = now.AddSeconds(8);
                reminderBusyText.Text = "⏰  " + first.Subject + "\n" + first.DueUtc.ToLocalTime().ToString("g", UiText.Culture);
            }
        }
        if (isReminderBoard)
        {
            if (currentReminder == null && first != null)
            {
                currentReminder = first;
                viewedCountdown = null;
                if (boardPhase == BoardPhase.Holding) RingReminderClock();
            }
            reminderBusyPopup.IsOpen = false;
            if (boardPhase != BoardPhase.Lowering) RefreshReminderCard();
            return;
        }
        bool ready = !BoardVisible && !menu.IsOpen && !settingsOpen && !quickPromptOpen &&
            !pressed && !singleClickTimer.IsEnabled && !mailPopup.IsOpen;
        reminderBusyPopup.IsOpen = first != null && !ready && now < reminderPreviewUntil;
        if (first == null || !ready) return;

        currentReminder = first;
        viewedCountdown = null;
        RefreshReminderCard();
        RaiseBoard(false, true);
    }

    private Border CreateReminderCard()
    {
        var body = new StackPanel();
        reminderKind = ReminderLabel(13, false);
        reminderTime = ReminderLabel(17, true);
        body.Children.Add(reminderKind);
        body.Children.Add(reminderTime);
        reminderSubject = ReminderLabel(15, true);
        reminderSubject.Margin = new Thickness(0, 8, 0, 6);
        reminderSubject.MaxHeight = 67;
        reminderSubject.TextTrimming = TextTrimming.CharacterEllipsis;
        body.Children.Add(reminderSubject);
        var actions = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
        reminderJoin = ReminderAction("打开会议或事项", () =>
        {
            if (currentReminder == null) return;
            OpenWebsite(currentReminder.Link);
            DismissReminderBoard();
        });
        reminderPause = ReminderAction("暂停", () => ChangeCountdown(item => item.TogglePause(DateTime.UtcNow)));
        reminderExtend = ReminderAction("+5 分钟", () => ChangeCountdown(item => item.Extend(DateTime.UtcNow, TimeSpan.FromMinutes(5))));
        reminderClose = ReminderAction("知道了", DismissReminderBoard);
        foreach (var button in new[] { reminderJoin, reminderPause, reminderExtend, reminderClose })
            actions.Children.Add(button);
        body.Children.Add(actions);
        return new Border
        {
            Child = body, Width = PetBoardView.CardWidth, Padding = new Thickness(12, 9, 12, 8),
            BorderThickness = new Thickness(1.4), BorderBrush = Brush("#8461A1"), Background = Brush("#FFF5E6"),
            CornerRadius = new CornerRadius(13), Visibility = Visibility.Collapsed,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
            RenderTransformOrigin = new Point(0.5, 1), RenderTransform = Combine(boardScale, boardScreenShift)
        };
    }

    private Path CreateReminderClock()
    {
        return new Path
        {
            Width = 44, Height = 45, Stretch = Stretch.Uniform,
            Fill = Brush("#FAE8C4"), Stroke = Brush("#4B3268"), StrokeThickness = 1.8,
            Data = Geometry.Parse("M 5,10 Q 3,4 11,3 L 14,6 Z M 26,6 L 29,3 Q 37,4 35,10 Z " +
                "M 20,7 A 14,14 0 1 1 20,35 A 14,14 0 0 1 20,7 Z " +
                "M 20,12 L 20,21 L 26,25 M 10,32 L 7,37 M 30,32 L 33,37"),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
            RenderTransformOrigin = new Point(0.5, 0.8), RenderTransform = Combine(reminderClockTilt, boardScreenShift),
            Visibility = Visibility.Collapsed, IsHitTestVisible = false
        };
    }

    private void DrawReminderClock(double grip, double opacity)
    {
        reminderClock.Visibility = Visibility.Visible;
        reminderClock.Opacity = opacity;
        reminderClock.Margin = new Thickness(BaseWidth / 2 - 63, 0, 0, grip - 13);
    }

    private void RingReminderClock()
    {
        if (currentReminder == null) return;
        var animation = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        double[] angles = { 0, -10, 8, -5, 3, 0 };
        for (int i = 0; i < angles.Length; i++)
            animation.KeyFrames.Add(new LinearDoubleKeyFrame(angles[i], KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(75 * i))));
        reminderClockTilt.BeginAnimation(RotateTransform.AngleProperty, animation);
    }

    private static TextBlock ReminderLabel(double font, bool bold)
    {
        return new TextBlock
        {
            FontSize = font, Foreground = Brush("#3D2951"), TextWrapping = TextWrapping.Wrap,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal
        };
    }

    private Button ReminderAction(string caption, Action action)
    {
        var button = new Button
        {
            Content = UiText.T(caption), Style = reminderButtonStyle,
            Foreground = Brush("#443060"), Margin = new Thickness(3, 2, 0, 0)
        };
        button.Click += (_, __) => action();
        return button;
    }

    private void RefreshReminderCard()
    {
        var item = currentReminder != null ? null : reminderStore.Entries().FirstOrDefault(entry => entry.Id == viewedCountdown);
        if (currentReminder == null && item == null)
        {
            LowerBoard();
            return;
        }
        bool alert = currentReminder != null;
        reminderKind.Text = UiText.T(PetReminder.KindLabel(alert ? currentReminder.Kind : item.Kind));
        reminderSubject.Text = alert ? currentReminder.Subject : item.Subject;
        reminderSubject.ToolTip = reminderSubject.Text;
        reminderTime.Text = alert ? currentReminder.DueUtc.ToLocalTime().ToString("g", UiText.Culture) :
            PetReminderWindow.FormatTime(item.Paused.GetValueOrDefault(item.DueUtc.GetValueOrDefault(DateTime.UtcNow) - DateTime.UtcNow));
        reminderJoin.Visibility = alert && !string.IsNullOrWhiteSpace(currentReminder.Link) ? Visibility.Visible : Visibility.Collapsed;
        reminderJoin.Content = UiText.T("打开会议或事项");
        reminderPause.Visibility = reminderExtend.Visibility = alert ? Visibility.Collapsed : Visibility.Visible;
        reminderPause.Content = UiText.T(item != null && item.Paused.HasValue ? "继续" : "暂停");
        reminderExtend.Content = UiText.T("+5 分钟");
        reminderClose.Content = UiText.T(alert ? "知道了" : "收起");
    }

    private void DismissReminderBoard()
    {
        RunMenuAction(() =>
        {
            if (currentReminder != null) reminderStore.Acknowledge(currentReminder.Id);
            LowerBoard();
        });
    }

    private void ChangeCountdown(Action<PetReminder> change)
    {
        RunMenuAction(() =>
        {
            var item = reminderStore.Entries().FirstOrDefault(entry => entry.Id == viewedCountdown);
            if (item == null) return;
            change(item);
            reminderStore.Put(item);
            RefreshReminderCard();
        });
    }

    private void ResetReminderBoard()
    {
        reminderCard.Visibility = Visibility.Collapsed;
        reminderClock.Visibility = Visibility.Collapsed;
        currentReminder = null;
        viewedCountdown = null;
    }
}
