using System;
using System.Linq;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

internal sealed partial class PetWindow
{
    private const double ReminderCardGrip = 190;
    private const double ReminderGestureSeconds = 1.20;
    private const int ReminderPoseFrames = 7;

    private ReminderStore reminderStore;
    private Exception reminderStoreError;
    private DispatcherTimer reminderTimer;
    private Border reminderCard;
    private BitmapSource[] reminderFrames;
    private double reminderTilt, reminderLift;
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
                NotifyInTray(TrayNotice.Reminder, UiText.T(PetReminder.KindLabel(first.Kind)),
                    first.Subject + "\n" + first.DueUtc.ToLocalTime().ToString("g", UiText.Culture));
            }
        }
        if (!IsVisible || EdgeDockActive)
        {
            reminderBusyPopup.IsOpen = false;
            return;
        }
        if (isReminderBoard)
        {
            if (currentReminder == null && first != null)
            {
                currentReminder = first;
                viewedCountdown = null;
                if (boardPhase == BoardPhase.Holding)
                {
                    boardClock.Restart();
                    boardMotionTimer.Start();
                }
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

    private void DrawReminderPose(double progress)
    {
        if (reminderFrames == null)
            reminderFrames = LoadSequence("reminder", ReminderPoseFrames);
        double gesture = Ease((progress - 0.70) / 0.30);
        DrawSequence(reminderFrames, progress * ReminderPoseFrames,
            y: reminderLift * gesture, angle: reminderTilt * gesture);
    }

    private bool AnimateReminderPose(double elapsed)
    {
        if (currentReminder == null) return false;
        double phase = Math.Min(1, elapsed / ReminderGestureSeconds);
        double nod = Math.Sin(2 * Math.PI * phase);
        double strength = Ease(phase / 0.18) * Ease((1 - phase) / 0.32);
        reminderTilt = -4 * nod * strength;
        reminderLift = -6 * nod * nod * strength;
        DrawReminderPose(1);
        return phase < 1;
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
        reminderTilt = reminderLift = 0;
        currentReminder = null;
        viewedCountdown = null;
    }
}
