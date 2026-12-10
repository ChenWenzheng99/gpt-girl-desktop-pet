using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

internal sealed partial class PetWindow
{
    private enum BoardPhase { Hidden, Raising, Holding, Lowering }
    private const double BoardUpSeconds = 0.76;
    private const double BoardDownSeconds = 0.62;
    private const double RaisedGrip = 165;
    private readonly Stopwatch boardClock = new Stopwatch();
    private readonly Stopwatch clickClock = new Stopwatch();
    private readonly TranslateTransform boardScreenShift = new TranslateTransform();
    private readonly ScaleTransform boardScale = new ScaleTransform();
    private DispatcherTimer singleClickTimer, boardMotionTimer, boardReadingsTimer;
    private BitmapSource[] boardFrames;
    private PetBoardView board;
    private BoardSampler boardSampler;
    private BoardPhase boardPhase;
    private NativePoint firstClick;
    private NativeRectangle? savedBoardWindow;
    private double boardScreenOffset, boardProgress, boardStart;
    private bool showMenuAfterBoard;
    private bool isChatBoard, isReminderBoard;

    private bool BoardVisible { get { return boardPhase != BoardPhase.Hidden; } }

    private void InitializeBoard()
    {
        boardFrames = new BitmapSource[15];
        for (int i = 0; i <= 6; i++) boardFrames[i] = lift[i];
        for (int i = 1; i <= 8; i++) boardFrames[6 + i] = LoadArt("board-" + i);
        board = new PetBoardView
        {
            Visibility = Visibility.Collapsed, RenderTransformOrigin = new Point(0.5, 1),
            RenderTransform = Combine(boardScale, boardScreenShift)
        };
        stage.Children.Add(board);
        petButton.RenderTransform = boardScreenShift;
        shadow.RenderTransform = boardScreenShift;
        singleClickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(Math.Max(1, GetDoubleClickTime())) };
        singleClickTimer.Tick += (_, __) => { singleClickTimer.Stop(); OnPetClick(); };
        boardMotionTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
        boardMotionTimer.Tick += (_, __) => TickBoard();
        boardReadingsTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(620) };
        boardReadingsTimer.Tick += (_, __) => RefreshBoardReadings();
    }

    private void QueuePointerClick()
    {
        NativePoint point;
        if (!GetCursorPos(out point))
        {
            singleClickTimer.Stop();
            OnPetClick();
            return;
        }
        QueuePointerClickAt(point);
    }

    private void QueuePointerClickAt(NativePoint point)
    {
        uint limit = Math.Max(1, GetDoubleClickTime());
        if (singleClickTimer.IsEnabled)
        {
            singleClickTimer.Stop();
            if (clickClock.Elapsed.TotalMilliseconds <= limit &&
                Math.Abs(point.X - firstClick.X) <= Math.Max(2, GetSystemMetrics(36)) / 2 &&
                Math.Abs(point.Y - firstClick.Y) <= Math.Max(2, GetSystemMetrics(37)) / 2)
            {
                ShowBoard();
                return;
            }
            OnPetClick();
        }
        firstClick = point;
        clickClock.Restart();
        singleClickTimer.Interval = TimeSpan.FromMilliseconds(limit);
        singleClickTimer.Start();
    }

    private void ShowBoard()
    {
        RaiseBoard(false);
    }

    private void RaiseBoard(bool chat, bool reminder = false)
    {
        if (settingsOpen || (BoardVisible && (isChatBoard != chat || isReminderBoard != reminder)))
            return;
        showMenuAfterBoard = false;
        mailPopup.IsOpen = false;
        if (MailPoseActive) ClearMailPose(false);
        StartMailTimer();
        if (boardPhase == BoardPhase.Holding)
        {
            boardClock.Restart();
            RefreshBoardReadings();
            return;
        }
        if (boardPhase == BoardPhase.Raising)
            return;
        if (!BoardVisible)
        {
            menu.IsOpen = false;
            ClearHover();
            StandStill();
            isChatBoard = chat;
            isReminderBoard = reminder;
            if (reminder)
            {
                reminderCard.Visibility = Visibility.Visible;
                reminderCard.Opacity = 0;
                ReserveBoardSpace(reminderCard, ReminderCardGrip);
            }
            else if (!chat)
            {
                board.Apply(settings.Board);
                boardSampler = new BoardSampler();
                RefreshBoardReadings();
                board.Visibility = Visibility.Visible;
                board.Opacity = 0;
                ReserveBoardSpace(board);
                boardReadingsTimer.Start();
            }
        }
        boardStart = boardProgress;
        boardPhase = BoardPhase.Raising;
        boardClock.Restart();
        DrawBoard(boardProgress);
        boardMotionTimer.Start();
    }

    private void LowerBoard()
    {
        if (!BoardVisible || boardPhase == BoardPhase.Lowering)
            return;
        if (isChatBoard) CloseChatBrowser();
        if (isReminderBoard) reminderCard.IsHitTestVisible = false;
        boardStart = boardProgress;
        boardPhase = BoardPhase.Lowering;
        boardClock.Restart();
        boardMotionTimer.Start();
    }

    private void TickBoard()
    {
        double elapsed = boardClock.Elapsed.TotalSeconds;
        switch (boardPhase)
        {
            case BoardPhase.Raising:
                double up = BoardUpSeconds * Math.Max(0.35, 1 - boardStart);
                DrawBoard(boardStart + (1 - boardStart) * Ease(elapsed / up));
                if (elapsed >= up)
                {
                    boardPhase = BoardPhase.Holding;
                    boardClock.Restart();
                    if (isChatBoard) LaunchChatBrowser();
                    else if (!isReminderBoard) RefreshBoardReadings();
                }
                break;
            case BoardPhase.Holding:
                if (isReminderBoard)
                {
                    if (!AnimateReminderPose(elapsed)) boardMotionTimer.Stop();
                }
                else if (isChatBoard)
                    boardMotionTimer.Stop();
                else if (elapsed >= settings.Board.Seconds)
                    LowerBoard();
                break;
            case BoardPhase.Lowering:
                double down = BoardDownSeconds * Math.Max(0.35, boardStart);
                if (elapsed >= down)
                {
                    bool showMenu = showMenuAfterBoard;
                    HideBoard();
                    if (quickAfterBoard)
                    {
                        quickAfterBoard = false;
                        ShowTemporaryChat();
                    }
                    else if (showMenu) OnPetClick();
                }
                else
                {
                    DrawBoard(boardStart * (1 - Ease(elapsed / down)));
                }
                break;
        }
    }

    private void DrawBoard(double progress)
    {
        boardProgress = progress;
        if (isReminderBoard) DrawReminderPose(progress);
        else DrawSequence(boardFrames, progress * (boardFrames.Length - 1));
        if (isChatBoard)
        {
            DrawChatBoard(progress);
            return;
        }
        boardScreenShift.Y = -boardScreenOffset * (1 - progress);
        boardScale.ScaleX = boardScale.ScaleY = 0.90 + 0.10 * progress;
        FrameworkElement card = isReminderBoard ? (FrameworkElement)reminderCard : board;
        card.Opacity = isReminderBoard ? Ease((progress - 0.37) / 0.52) : Ease((progress - 0.16) / 0.34);
        double grip = isReminderBoard ? ReminderCardGrip - 15 * (1 - progress) :
            60 + (RaisedGrip - 60) * Math.Pow(progress, 1.12);
        card.Margin = new Thickness(0, 0, 0, grip);
        if (isReminderBoard)
            card.IsHitTestVisible = progress >= 0.90 && boardPhase != BoardPhase.Lowering;
    }

    private void RefreshBoardReadings()
    {
        if (boardSampler != null)
            board.Update(DateTime.Now, boardSampler.Capture(settings.Board));
    }

    private void ReserveBoardSpace(FrameworkElement card, double grip = RaisedGrip)
    {
        card.LayoutTransform = Transform.Identity;
        card.Margin = new Thickness(0);
        card.Measure(new Size(PetBoardView.CardWidth, double.PositiveInfinity));
        double normalizedHeight = card.DesiredSize.Height;
        double size = displayedSize / 100.0;
        var handle = new WindowInteropHelper(this).Handle;
        var source = HwndSource.FromHwnd(handle);
        NativeRectangle old;
        if (source == null || source.CompositionTarget == null || !GetWindowRect(handle, out old))
            return;
        savedBoardWindow = old;
        double deviceScale = source.CompositionTarget.TransformToDevice.M22 * size;
        var monitor = new MonitorInformation { Size = Marshal.SizeOf(typeof(MonitorInformation)) };
        bool hasWorkArea = GetMonitorInfo(MonitorFromWindow(handle, 2), ref monitor);
        if (hasWorkArea && normalizedHeight > 0)
        {
            double available = (monitor.Work.Bottom - monitor.Work.Top) / deviceScale - grip - 10;
            double layoutScale = Math.Max(0.32, Math.Min(1, available / normalizedHeight));
            if (layoutScale < 1)
            {
                card.LayoutTransform = new ScaleTransform(layoutScale, layoutScale);
                normalizedHeight *= layoutScale;
            }
        }
        double height = Math.Max(BaseHeight, grip + normalizedHeight + 16);
        int pixels = (int)Math.Ceiling(height * deviceScale);
        int top = old.Bottom - pixels;
        if (hasWorkArea) top = Math.Max(monitor.Work.Top, top);
        boardScreenOffset = Math.Max(0, top + pixels - old.Bottom) / deviceScale;
        stage.Height = height;
        Height = height * size;
        SetWindowPos(handle, IntPtr.Zero, old.Left, top, old.Right - old.Left, pixels, 0x0004 | 0x0010);
    }

    private void HideBoard()
    {
        if (!BoardVisible)
            return;
        if (isChatBoard) ReleaseChatBoard();
        if (isReminderBoard) ResetReminderBoard();
        isChatBoard = isReminderBoard = false;
        boardPhase = BoardPhase.Hidden;
        boardMotionTimer.Stop();
        boardReadingsTimer.Stop();
        boardSampler = null;
        boardClock.Reset();
        board.Visibility = Visibility.Collapsed;
        boardScreenShift.Y = 0;
        boardProgress = boardScreenOffset = 0;
        showMenuAfterBoard = false;
        stage.Height = BaseHeight;
        Height = BaseHeight * displayedSize / 100.0;
        if (savedBoardWindow.HasValue)
        {
            NativeRectangle old = savedBoardWindow.Value;
            SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero, old.Left, old.Top,
                old.Right - old.Left, old.Bottom - old.Top, 0x0004 | 0x0010);
            savedBoardWindow = null;
        }
        StandStill();
    }

    [DllImport("user32.dll")]
    private static extern uint GetDoubleClickTime();

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);
}
