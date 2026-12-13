using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

internal sealed partial class PetWindow
{
    private const int TextPromptHotkey = 1001, SnipPromptHotkey = 1002;
    private bool quickPromptOpen, quickAfterBoard;

    private void InitializeQuickPrompts()
    {
        SourceInitialized += (_, __) =>
        {
            var source = PresentationSource.FromVisual(this) as HwndSource;
            if (source == null) return;
            source.AddHook(HandlePromptHotkey);
            // Ctrl+Alt+G and Ctrl+Alt+S. Menu items remain available if another application owns a shortcut.
            RegisterPromptHotkey(source.Handle, TextPromptHotkey, 0x4003, 'G');
            RegisterPromptHotkey(source.Handle, SnipPromptHotkey, 0x4003, 'S');
            Closed += (sender, args) =>
            {
                if (source.IsDisposed) return;
                UnregisterPromptHotkey(source.Handle, TextPromptHotkey);
                UnregisterPromptHotkey(source.Handle, SnipPromptHotkey);
                source.RemoveHook(HandlePromptHotkey);
            };
        };
    }

    private IntPtr HandlePromptHotkey(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message != 0x0312) return IntPtr.Zero;
        int id = wParam.ToInt32();
        if (id != TextPromptHotkey && id != SnipPromptHotkey) return IntPtr.Zero;
        handled = true;
        Dispatcher.BeginInvoke(new Action(() => StartQuickPrompt(id == TextPromptHotkey)));
        return IntPtr.Zero;
    }

    private void StartQuickPrompt(bool text)
    {
        if (quickPromptOpen || settingsOpen ||
            (BoardVisible && boardPhase != BoardPhase.Lowering && (!isChatBoard || chatBrowser == IntPtr.Zero)))
            return;

        if (!IsVisible) RestoreFromTray();
        else RevealEdgeForAction();
        menu.IsOpen = false;
        quickPromptOpen = true;
        if (text) FinishQuickPrompt(true);
        else
        {
            // Let the menu HWND disappear before taking the desktop snapshot.
            var captureDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
            captureDelay.Tick += (_, __) =>
            {
                captureDelay.Stop();
                if (IsVisible) FinishQuickPrompt(false);
                else quickPromptOpen = false;
            };
            captureDelay.Start();
        }
    }

    private void FinishQuickPrompt(bool text)
    {
        try
        {
            string selected = null;
            BitmapSource screenshot = null;
            if (text)
            {
                selected = WithClipboard(() => Clipboard.GetText());
                if (string.IsNullOrWhiteSpace(selected))
                    throw new InvalidOperationException(UiText.T("请先复制要提问的文字。"));
            }
            else
            {
                var capture = new DesktopSnipWindow();
                if (capture.ShowDialog() != true) return;
                screenshot = capture.Selection;
            }

            var review = new PetQuickPrompt(screenshot, selected, text) { Owner = this, Topmost = Topmost || chatBrowser != IntPtr.Zero };
            if (review.ShowDialog() != true) return;
            WithClipboard(() => { review.CopyToClipboard(); return true; });
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(OpenReviewedPrompt));
        }
        catch (Exception error)
        {
            MessageBox.Show(this, error.Message, Title, MessageBoxButton.OK, MessageBoxImage.Information);
        }
        finally { quickPromptOpen = false; }
    }

    private void OpenReviewedPrompt()
    {
        if (!IsVisible) return;
        if (isChatBoard && chatBrowser != IntPtr.Zero && chatPage == TemporaryChatUrl)
            FocusQuickChat(chatBrowser);
        else if (BoardVisible)
        {
            quickAfterBoard = true;
            LowerBoard();
        }
        else ShowTemporaryChat();
    }

    private static T WithClipboard<T>(Func<T> operation)
    {
        for (int attempt = 0; ; attempt++)
        {
            try { return operation(); }
            catch (COMException error)
            {
                if (error.ErrorCode != unchecked((int)0x800401D0) || attempt == 7) throw;
                Thread.Sleep(25);
            }
        }
    }

    [DllImport("user32.dll", EntryPoint = "RegisterHotKey")]
    private static extern bool RegisterPromptHotkey(IntPtr window, int id, uint modifiers, uint key);

    [DllImport("user32.dll", EntryPoint = "UnregisterHotKey")]
    private static extern bool UnregisterPromptHotkey(IntPtr window, int id);

    [DllImport("user32.dll", EntryPoint = "SetForegroundWindow")]
    private static extern bool FocusQuickChat(IntPtr window);
}
