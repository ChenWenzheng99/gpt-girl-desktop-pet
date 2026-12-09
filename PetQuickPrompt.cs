using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;
using Media = System.Windows.Media;
using Point = System.Windows.Point;

internal sealed class PetQuickPrompt : PetDialog
{
    private readonly TextBox text;
    private readonly ComboBox mode;
    private readonly BitmapSource screenshot;

    internal PetQuickPrompt(BitmapSource image, string copiedText, bool textMode)
        : base(textMode ? "文字问 GPT" : "截图问 GPT", 520, 415)
    {
        screenshot = image;
        var root = new DockPanel { Margin = new Thickness(21) };
        Content = root;
        AddDocked(root, Label(textMode ? "文字问 GPT" : "截图问 GPT", 22, true), Dock.Top);
        var help = Label("确认后，在牌子的输入框按 Ctrl+V，编辑后再发送。", 14, false);
        help.Margin = new Thickness(0, 8, 0, 9);
        AddDocked(root, help, Dock.Top);
        AddDocked(root, Footer("复制并打开临时聊天", () => DialogResult = true), Dock.Bottom);

        if (textMode)
        {
            mode = new ComboBox
            {
                ItemsSource = new[] { UiText.T("提问"), UiText.T("翻译"), UiText.T("解释"), UiText.T("润色") },
                SelectedIndex = 0, Margin = new Thickness(0, 0, 0, 8)
            };
            AutomationProperties.SetName(mode, UiText.T("问答操作"));
            AddDocked(root, mode, Dock.Top);
            text = new TextBox
            {
                Text = copiedText, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(9)
            };
            AutomationProperties.SetName(text, UiText.T("提问"));
            root.Children.Add(text);
        }
        else
        {
            root.Children.Add(new Border
            {
                Background = Media.Brushes.White, BorderBrush = Rule, BorderThickness = new Thickness(1),
                Child = new System.Windows.Controls.Image { Source = image, Stretch = Stretch.Uniform, Margin = new Thickness(6) }
            });
        }
    }

    internal void CopyToClipboard()
    {
        if (screenshot != null)
        {
            Clipboard.SetImage(screenshot);
            return;
        }
        if (string.IsNullOrWhiteSpace(text.Text))
            throw new InvalidOperationException(UiText.T("没有可提问的文字。"));
        string prefix = new[] { "", "请翻译这段文字。", "请解释这段文字。", "请润色这段文字。" }[mode.SelectedIndex];
        Clipboard.SetText(prefix.Length == 0 ? text.Text : UiText.T(prefix) + "\n\n" + text.Text);
    }
}

internal sealed class DesktopSnipWindow : Window
{
    private readonly BitmapSource screen;
    private readonly Drawing.Rectangle screenBounds;
    private readonly Grid area;
    private readonly System.Windows.Shapes.Path shade;
    private readonly RectangleGeometry hole = new RectangleGeometry();
    private readonly RectangleGeometry full = new RectangleGeometry();
    private readonly System.Windows.Shapes.Path outline;
    private Point anchor;
    internal BitmapSource Selection { get; private set; }

    internal DesktopSnipWindow()
    {
        screenBounds = Forms.SystemInformation.VirtualScreen;
        using (var bitmap = new Bitmap(screenBounds.Width, screenBounds.Height, Drawing.Imaging.PixelFormat.Format32bppArgb))
        {
            using (var graphics = Graphics.FromImage(bitmap))
                graphics.CopyFromScreen(screenBounds.Left, screenBounds.Top, 0, 0, bitmap.Size, CopyPixelOperation.SourceCopy);
            IntPtr handle = bitmap.GetHbitmap();
            try
            {
                screen = Imaging.CreateBitmapSourceFromHBitmap(handle, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                screen.Freeze();
            }
            finally { DeleteObject(handle); }
        }

        Width = screenBounds.Width;
        Height = screenBounds.Height;
        Left = screenBounds.Left;
        Top = screenBounds.Top;
        WindowStartupLocation = WindowStartupLocation.Manual;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        Cursor = Cursors.Cross;
        area = new Grid { Background = Media.Brushes.Black, ClipToBounds = true };
        Content = area;
        area.Children.Add(new System.Windows.Controls.Image { Source = screen, Stretch = Stretch.Fill });
        shade = new System.Windows.Shapes.Path
        {
            Fill = new SolidColorBrush(Media.Color.FromArgb(137, 15, 12, 24)), IsHitTestVisible = false,
            Data = new CombinedGeometry(GeometryCombineMode.Exclude, full, hole)
        };
        area.Children.Add(shade);
        outline = new System.Windows.Shapes.Path
        {
            Data = hole, Stroke = Media.Brushes.White, StrokeThickness = 1.6, IsHitTestVisible = false
        };
        area.Children.Add(outline);
        area.Children.Add(new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(10, 24, 10, 0), CornerRadius = new CornerRadius(9), Padding = new Thickness(13, 8, 13, 8),
            Background = new SolidColorBrush(Media.Color.FromRgb(51, 39, 69)), IsHitTestVisible = false,
            Child = new TextBlock { Text = UiText.T("拖动框选区域 · Esc 取消"), Foreground = Media.Brushes.White, FontSize = 16 }
        });

        SourceInitialized += (_, __) => PositionSnip(new WindowInteropHelper(this).Handle, new IntPtr(-1),
            screenBounds.Left, screenBounds.Top, screenBounds.Width, screenBounds.Height, 0);
        area.SizeChanged += (_, __) => full.Rect = new Rect(new System.Windows.Size(area.ActualWidth, area.ActualHeight));
        area.MouseLeftButtonDown += (_, e) =>
        {
            anchor = Clamp(e.GetPosition(area));
            hole.Rect = new Rect(anchor, anchor);
            e.Handled = area.CaptureMouse();
        };
        area.MouseMove += (_, e) =>
        {
            if (area.IsMouseCaptured)
                hole.Rect = new Rect(anchor, Clamp(e.GetPosition(area)));
        };
        area.MouseLeftButtonUp += (_, e) =>
        {
            if (!area.IsMouseCaptured) return;
            Rect region = new Rect(anchor, Clamp(e.GetPosition(area)));
            area.ReleaseMouseCapture();
            if (region.Width < 4 || region.Height < 4) return;
            Selection = Crop(screen, region, area.ActualWidth, area.ActualHeight);
            DialogResult = true;
        };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            DialogResult = false;
        };
        area.MouseRightButtonUp += (_, __) => DialogResult = false;
    }

    internal static BitmapSource Crop(BitmapSource desktop, Rect region, double width, double height)
    {
        int left = (int)Math.Floor(region.Left * desktop.PixelWidth / width);
        int top = (int)Math.Floor(region.Top * desktop.PixelHeight / height);
        int right = Math.Min(desktop.PixelWidth, (int)Math.Ceiling(region.Right * desktop.PixelWidth / width));
        int bottom = Math.Min(desktop.PixelHeight, (int)Math.Ceiling(region.Bottom * desktop.PixelHeight / height));
        var result = new CroppedBitmap(desktop, new Int32Rect(left, top, right - left, bottom - top));
        result.Freeze();
        return result;
    }

    private Point Clamp(Point point)
    {
        return new Point(Math.Max(0, Math.Min(area.ActualWidth, point.X)), Math.Max(0, Math.Min(area.ActualHeight, point.Y)));
    }

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr objectHandle);

    [DllImport("user32.dll", EntryPoint = "SetWindowPos")]
    private static extern bool PositionSnip(IntPtr window, IntPtr order, int left, int top, int width, int height, uint flags);
}
