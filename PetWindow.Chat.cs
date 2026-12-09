using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

internal sealed partial class PetWindow
{
    private const string ChatHomeUrl = "https://chatgpt.com/";
    private const string TemporaryChatUrl = ChatHomeUrl + "?temporary-chat=true";
    private readonly Dictionary<uint, bool> chatProcesses = new Dictionary<uint, bool>();
    private readonly Stopwatch chatOpening = new Stopwatch();
    private DispatcherTimer chatPoll;
    private Window chatSign;
    private TextBlock chatLabel;
    private string chatExecutable, chatProcessName, chatProfile, chatPage, minimizedChatPage;
    private IntPtr chatBrowser, minimizedChatBrowser;
    private NativeRectangle chatPetOriginal, chatPetAnchor, chatWork, chatTarget, chatWindowBounds;
    private double chatDpi;
    private int chatPetOffset;
    private int chatGrip;

    private void InitializeChatBoard()
    {
        chatPoll = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(115) };
        chatPoll.Tick += (_, __) => PollChatWindow();
        Closing += (_, __) =>
        {
            ReleaseChatBoard();
            chatPoll.Stop();
            CloseNativeChatWindow(minimizedChatBrowser);
        };
    }

    private void ShowTemporaryChat()
    {
        ShowChatBoard(TemporaryChatUrl);
    }

    private void ShowChatLogin()
    {
        ShowChatBoard(ChatHomeUrl);
    }

    private void ShowChatBoard(string address)
    {
        if (BoardVisible || settingsOpen)
            return;

        chatExecutable = DesktopLauncher.ChatBrowserExecutable();
        if (chatExecutable == null)
        {
            MessageBox.Show(this, UiText.T("需要 Chrome 或 Microsoft Edge 才能在牌子里打开 ChatGPT。"), Title);
            return;
        }
        chatProcessName = Path.GetFileNameWithoutExtension(chatExecutable);
        chatPage = address;
        var hwnd = new WindowInteropHelper(this).Handle;
        var source = HwndSource.FromHwnd(hwnd);
        var monitor = new MonitorInformation { Size = Marshal.SizeOf(typeof(MonitorInformation)) };
        if (source == null || source.CompositionTarget == null || !GetWindowRect(hwnd, out chatPetOriginal) ||
            !GetMonitorInfo(MonitorFromWindow(hwnd, 2), ref monitor))
            return;

        chatWork = monitor.Work;
        chatDpi = source.CompositionTarget.TransformToDevice.M22;
        int petHeight = chatPetOriginal.Bottom - chatPetOriginal.Top;
        chatGrip = (int)Math.Round((RaisedGrip - PetBoardView.GripHeight) * chatDpi * displayedSize / 100.0);
        int gap = (int)Math.Round(8 * chatDpi);
        int width = Math.Min((int)Math.Round(535 * chatDpi), chatWork.Right - chatWork.Left - gap * 2);
        int height = Math.Min((int)Math.Round(510 * chatDpi), chatWork.Bottom - chatWork.Top - petHeight - gap * 2);
        if (width < 150 || height < 100)
            return;

        chatPetAnchor = chatPetOriginal;
        chatPetAnchor.Bottom = Math.Min(chatWork.Bottom, Math.Max(chatPetOriginal.Bottom, chatWork.Top + height + chatGrip + gap));
        chatPetAnchor.Top = chatPetAnchor.Bottom - petHeight;
        int petCenter = (chatPetAnchor.Left + chatPetAnchor.Right) / 2;
        chatTarget.Left = ClampPixel(petCenter - width / 2, chatWork.Left + gap, chatWork.Right - width - gap);
        chatTarget.Right = chatTarget.Left + width;
        chatTarget.Bottom = chatPetAnchor.Bottom - chatGrip;
        chatTarget.Top = chatTarget.Bottom - height;
        chatPetOffset = petCenter - chatTarget.Left;

        chatSign = CreateChatSign();
        chatSign.Show();
        RaiseBoard(true);
    }

    private Window CreateChatSign()
    {
        var dismiss = new Button
        {
            Content = "×", Width = 28, Height = 26, FontSize = 18,
            Foreground = Brush("#382753"), Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            ToolTip = UiText.T("收起临时聊天")
        };
        AutomationProperties.SetName(dismiss, UiText.T("收起临时聊天"));
        dismiss.Click += (_, __) => LowerBoard();
        DockPanel.SetDock(dismiss, Dock.Right);
        var content = new DockPanel();
        content.Children.Add(dismiss);
        chatLabel = new TextBlock
        {
            Text = UiText.T("正在打开 ChatGPT…"), Foreground = Brush("#322247"),
            FontSize = 15, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12)
        };
        content.Children.Add(chatLabel);
        var frame = new Border
        {
            Child = content, Background = Brush("#F4ECFF"), BorderBrush = Brush("#957CB0"),
            BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(13)
        };
        return new Window
        {
            Content = frame, Owner = this, Width = 1, Height = 1,
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.Manual, ShowActivated = false, ShowInTaskbar = false,
            AllowsTransparency = true, Background = Brushes.Transparent, Opacity = 0, Topmost = Topmost
        };
    }

    private void DrawChatBoard(double progress)
    {
        if (chatSign == null) return;
        MovePetToChatHeight(progress);
        double ramp = Math.Pow(progress, 1.10);
        int width = BlendPixels((int)(220 * chatDpi), chatTarget.Right - chatTarget.Left, ramp);
        int height = BlendPixels((int)(42 * chatDpi), chatTarget.Bottom - chatTarget.Top, ramp);
        int bottom = BlendPixels(chatPetOriginal.Bottom - (int)(60 * chatDpi * displayedSize / 100.0), chatTarget.Bottom, ramp);
        int startLeft = (chatPetOriginal.Left + chatPetOriginal.Right - width) / 2;
        int left = BlendPixels(ClampPixel(startLeft, chatWork.Left, chatWork.Right - width), chatTarget.Left, ramp);
        var handle = new WindowInteropHelper(chatSign).Handle;
        chatSign.Opacity = Ease((progress - 0.15) / 0.35);
        SetWindowPos(handle, IntPtr.Zero, left, Math.Max(chatWork.Top, bottom - height), width, height, 0x0004 | 0x0010);
    }

    private void MovePetToChatHeight(double progress)
    {
        int top = BlendPixels(chatPetOriginal.Top, chatPetAnchor.Top, progress);
        var handle = new WindowInteropHelper(this).Handle;
        SetWindowPos(handle, IntPtr.Zero, chatPetAnchor.Left, top, 0, 0, KeepSizeOrderAndActivation);
    }

    private void LaunchChatBrowser()
    {
        try
        {
            if (minimizedChatBrowser != IntPtr.Zero)
            {
                var previous = minimizedChatBrowser;
                minimizedChatBrowser = IntPtr.Zero;
                uint previousProcess;
                GetChatProcessId(previous, out previousProcess);
                if (minimizedChatPage == chatPage && IsWindowVisible(previous) && IsChatProcess(previousProcess))
                {
                    if (IsIconic(previous)) RestoreChatWindow(previous, 9);
                    AttachChatWindow(previous);
                    chatPoll.Start();
                    return;
                }
                CloseNativeChatWindow(previous);
            }
            chatProfile = Path.Combine(settingsStore.ProfileDirectory, "ChatBrowser-" + chatProcessName);
            var arguments = string.Format(CultureInfo.InvariantCulture,
                "--user-data-dir=\"{0}\" --no-first-run --no-default-browser-check --disable-sync --app={1} --window-position={2},{3} --window-size={4},{5}",
                chatProfile, chatPage, chatTarget.Left, chatTarget.Top,
                chatTarget.Right - chatTarget.Left, chatTarget.Bottom - chatTarget.Top);
            chatProcesses.Clear();
            using (var browser = Process.Start(new ProcessStartInfo(chatExecutable, arguments) { UseShellExecute = false }))
            {
                if (browser != null) chatProcesses[(uint)browser.Id] = true;
            }
            chatOpening.Restart();
            chatPoll.Start();
        }
        catch (Exception error)
        {
            LowerBoard();
            MessageBox.Show(this, error.Message, Title);
        }
    }

    private void PollChatWindow()
    {
        if (chatBrowser == IntPtr.Zero)
        {
            IntPtr window = FindChatBrowser();
            bool holding = isChatBoard && boardPhase == BoardPhase.Holding;
            if (window != IntPtr.Zero)
            {
                chatOpening.Stop();
                if (holding) AttachChatWindow(window);
                else
                {
                    CloseNativeChatWindow(window);
                    chatPoll.Stop();
                }
            }
            else if (chatOpening.Elapsed.TotalSeconds >= 15)
            {
                chatOpening.Stop();
                chatPoll.Stop();
                if (holding)
                {
                    LowerBoard();
                    MessageBox.Show(this, UiText.T("未能打开临时聊天窗口。"), Title);
                }
            }
            return;
        }

        if (IsIconic(chatBrowser))
        {
            minimizedChatBrowser = chatBrowser;
            minimizedChatPage = chatPage;
            chatBrowser = IntPtr.Zero;
            chatLabel.Text = chatPage == TemporaryChatUrl ? "ChatGPT · " + UiText.T("临时聊天") : UiText.T("登录 ChatGPT");
            chatSign.Show();
            LowerBoard();
            return;
        }

        NativeRectangle bounds;
        if (!IsWindowVisible(chatBrowser) || !GetWindowRect(chatBrowser, out bounds))
        {
            LowerBoard();
            return;
        }

        if (bounds.Left != chatWindowBounds.Left || bounds.Bottom != chatWindowBounds.Bottom ||
            bounds.Right != chatWindowBounds.Right)
        {
            chatWindowBounds = bounds;
            int width = chatPetAnchor.Right - chatPetAnchor.Left;
            int height = chatPetAnchor.Bottom - chatPetAnchor.Top;
            int center = bounds.Left + ClampPixel(chatPetOffset, 0, bounds.Right - bounds.Left);
            chatPetAnchor.Left = center - width / 2;
            chatPetAnchor.Right = chatPetAnchor.Left + width;
            chatPetAnchor.Bottom = bounds.Bottom + chatGrip;
            chatPetAnchor.Top = chatPetAnchor.Bottom - height;
            chatPetOriginal = chatPetAnchor;
            MovePetToChatHeight(1);
        }
    }

    private void AttachChatWindow(IntPtr handle)
    {
        chatBrowser = handle;
        // The official browser surface shares the screen position of the raised sign.
        if (IsZoomed(handle)) RestoreChatWindow(handle, 9);
        var order = new IntPtr(Topmost ? -1 : -2);
        SetWindowPos(handle, order, chatTarget.Left, chatTarget.Top,
            chatTarget.Right - chatTarget.Left, chatTarget.Bottom - chatTarget.Top, 0x0040);
        if (!GetWindowRect(handle, out chatWindowBounds)) chatWindowBounds = chatTarget;
        chatLabel.Text = chatPage == TemporaryChatUrl ? "ChatGPT · " + UiText.T("临时聊天") : UiText.T("登录 ChatGPT");
        chatSign.Hide();
    }

    private IntPtr FindChatBrowser()
    {
        IntPtr match = IntPtr.Zero;
        EnumerateChatWindows((handle, _) =>
        {
            if (!IsWindowVisible(handle)) return true;
            var name = new StringBuilder(64);
            if (GetChatClassName(handle, name, name.Capacity) == 0 || name.ToString() != "Chrome_WidgetWin_1")
                return true;
            NativeRectangle bounds;
            if (!GetWindowRect(handle, out bounds) || bounds.Right - bounds.Left < 180 || bounds.Bottom - bounds.Top < 160)
                return true;
            uint owner;
            GetChatProcessId(handle, out owner);
            if (!IsChatProcess(owner)) return true;
            match = handle;
            return false;
        }, IntPtr.Zero);
        return match;
    }

    private bool IsChatProcess(uint processId)
    {
        bool matches;
        if (chatProcesses.TryGetValue(processId, out matches)) return matches;
        matches = false;
        try
        {
            using (var process = Process.GetProcessById((int)processId))
                if (!string.Equals(process.ProcessName, chatProcessName, StringComparison.OrdinalIgnoreCase))
                    return false;
            // The browser may hand the launch request to an existing process for the same profile.
            using (var search = new ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId=" +
                processId.ToString(CultureInfo.InvariantCulture)))
            using (var results = search.Get())
                foreach (ManagementObject result in results)
                    using (result)
                    {
                        string command = result["CommandLine"] as string;
                        matches = command != null && command.IndexOf(chatProfile, StringComparison.OrdinalIgnoreCase) >= 0;
                    }
        }
        catch (ArgumentException) { }
        catch (ManagementException) { }
        catch (UnauthorizedAccessException) { }
        chatProcesses[processId] = matches;
        return matches;
    }

    private void CloseChatBrowser()
    {
        if (!chatOpening.IsRunning) chatPoll.Stop();
        var browser = chatBrowser;
        chatBrowser = IntPtr.Zero;
        if (browser == IntPtr.Zero) return;
        CloseNativeChatWindow(browser);
        if (chatSign != null) chatSign.Show();
    }

    private void CloseNativeChatWindow(IntPtr browser)
    {
        if (browser == IntPtr.Zero || !IsWindowVisible(browser)) return;
        uint processId;
        GetChatProcessId(browser, out processId);
        if (IsChatProcess(processId)) PostChatMessage(browser, 0x0010, IntPtr.Zero, IntPtr.Zero);
    }

    private void ReleaseChatBoard()
    {
        CloseChatBrowser();
        if (chatSign == null) return;
        chatSign.Close();
        chatSign = null;
        if (IsVisible)
        {
            var handle = new WindowInteropHelper(this).Handle;
            SetWindowPos(handle, IntPtr.Zero, chatPetOriginal.Left, chatPetOriginal.Top, 0, 0, KeepSizeOrderAndActivation);
        }
    }

    private static int BlendPixels(int start, int end, double fraction)
    {
        return (int)Math.Round(start + (end - start) * fraction);
    }

    private static int ClampPixel(int value, int minimum, int maximum)
    {
        return Math.Max(minimum, Math.Min(maximum, value));
    }

    private delegate bool ChatWindowEnumerator(IntPtr window, IntPtr state);

    [DllImport("user32.dll", EntryPoint = "EnumWindows")]
    private static extern bool EnumerateChatWindows(ChatWindowEnumerator callback, IntPtr state);

    [DllImport("user32.dll", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int GetChatClassName(IntPtr window, StringBuilder name, int length);

    [DllImport("user32.dll", EntryPoint = "GetWindowThreadProcessId")]
    private static extern uint GetChatProcessId(IntPtr window, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr window);

    [DllImport("user32.dll", EntryPoint = "ShowWindow")]
    private static extern bool RestoreChatWindow(IntPtr window, int command);

    [DllImport("user32.dll", EntryPoint = "PostMessageW")]
    private static extern bool PostChatMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
}
