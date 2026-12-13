using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

internal static class GptGirlPet
{
    [STAThread]
    private static int Main(string[] arguments)
    {
        if (PetMailConnection.IsNativeHostLaunch(arguments))
            return PetMailConnection.RunNativeHost();
        if (PetMailConnection.IsTaskHostLaunch(arguments))
            return PetMailConnection.RunNativeHost(true);
        // The standalone compiler does not set the framework target used for TLS defaults.
        AppContext.SetSwitch("Switch.System.Net.DontEnableSchUseStrongCrypto", false);
        AppContext.SetSwitch("Switch.System.Net.DontEnableSystemDefaultTlsVersions", false);
        bool firstInstance;
        using (var restore = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\WindowsChatGptDragonGirl.Restore"))
        using (var instance = new Mutex(true, @"Local\WindowsChatGptDragonGirl", out firstInstance))
        {
            if (!firstInstance)
            {
                restore.Set();
                return 0;
            }

            try
            {
                var application = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                var pet = new PetWindow(OpenLink);
                application.MainWindow = pet;
                var listener = ThreadPool.RegisterWaitForSingleObject(restore, (_, __) =>
                {
                    if (!pet.Dispatcher.HasShutdownStarted)
                        pet.Dispatcher.BeginInvoke(new Action(pet.RestoreFromTray));
                }, null, Timeout.Infinite, false);
                try
                {
                    if (Array.IndexOf(arguments, "--hidden") >= 0)
                        new WindowInteropHelper(pet).EnsureHandle();
                    else
                        pet.Show();
                    return application.Run();
                }
                finally { listener.Unregister(null); }
            }
            catch (Exception error)
            {
                MessageBox.Show(error.Message, UiText.T("GPT 娘桌宠"), MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
    }

    private static void OpenLink(string url)
    {
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}

internal sealed partial class PetWindow : Window
{
    private enum Motion { Still, Spring, MenuSilly, MenuReturn, Hop, Run, LookLeft, LookRight, LookCenter, Tuft, Tail, Wings, WingLanding }

    // These silhouettes use the coordinates of the full-size standing source art.
    private static readonly Geometry TuftArea = Geometry.Parse(
        "M 383,317 C 376,248 397,189 436,160 C 468,135 533,133 579,180 L 576,221 C 522,181 468,215 475,254 L 495,330 Z");
    private static readonly Geometry HeadArea = Geometry.Parse(
        "M 185,640 C 181,526 227,397 306,344 C 396,291 550,294 643,341 C 750,400 802,545 793,657 L 744,755 L 651,789 L 298,789 L 201,741 Z");
    private static readonly Geometry WingArea = Geometry.Parse(
        "M 39,978 C 81,901 153,844 245,812 L 266,825 C 235,884 225,954 204,980 L 153,1017 L 109,968 L 71,978 Z " +
        "M 903,978 C 861,901 789,844 697,812 L 676,825 C 707,884 717,954 738,980 L 789,1017 L 833,968 L 871,978 Z");
    private static readonly Geometry TailArea = Geometry.Parse(
        "M 57,1274 C 48,1207 89,1141 154,1117 L 191,1125 C 140,1159 124,1194 130,1227 C 148,1244 178,1246 202,1224 L 215,1260 L 182,1358 C 116,1352 75,1324 57,1274 Z");
    private static readonly Geometry LegArea = Geometry.Parse(
        "M 350,1127 L 409,1094 L 448,1248 L 455,1337 L 464,1442 L 444,1471 L 376,1471 L 356,1437 L 369,1313 Z " +
        "M 517,1332 L 584,1333 L 589,1373 L 604,1439 L 579,1471 L 519,1471 L 504,1445 Z");

    private const double BaseWidth = 270;
    private const double BaseHeight = 224;
    private readonly Grid stage = new Grid { Width = BaseWidth, Height = BaseHeight };
    private readonly Ellipse shadow;
    private readonly StackPanel customMenu = new StackPanel();
    private readonly Action<string> openLink;
    private readonly Action<PetShortcut> openApp;
    private readonly SettingsStore settingsStore;
    private PetSettings settings;
    private int displayedSize;
    private bool settingsOpen;
    private readonly Grid spriteViewport = new Grid { Width = 125, Height = 173, Margin = new Thickness(0, 0, 0, 1) };
    private readonly Image character = new Image();
    private readonly Button petButton;
    private readonly Popup menu;
    private readonly Border menuSurface;
    private readonly Button firstMenuButton;
    private readonly Button hoverMenuButton;
    private readonly Button topmostMenuButton;
    private readonly TextBlock menuHeading;
    private readonly Dictionary<Button, string> localizedMenu = new Dictionary<Button, string>();
    private readonly ScaleTransform characterScale = new ScaleTransform();
    private readonly RotateTransform characterTilt = new RotateTransform();
    private readonly TranslateTransform characterMove = new TranslateTransform();
    private readonly ScaleTransform menuScale = new ScaleTransform();
    private readonly TranslateTransform menuMove = new TranslateTransform();
    private readonly DispatcherTimer hoverDelay;
    private readonly DispatcherTimer motionTimer;
    private readonly Stopwatch motionClock = new Stopwatch();
    private readonly BitmapSource standing = LoadArt("standing");
    private readonly BitmapSource[] running = { LoadArt("run-1"), LoadArt("run-2") };
    private readonly BitmapSource[] turnLeft;
    private readonly BitmapSource[] turnRight;
    private readonly SpriteFrameBlender blender;
    private double headPosition;
    private double headStart;
    private double headDestination;
    private double headDuration;
    private readonly BitmapSource[] tuft;
    private readonly BitmapSource[] tail;
    private readonly BitmapSource[] wings;
    private readonly BitmapSource[] lift;
    private readonly BitmapSource[] expressions;
    private BitmapSource[] droolingExpressions, activeExpressions;
    internal const int ClickExpressionFrames = 8;
    private double menuExpression;
    private double expressionFrom;
    private double springClosedAt = -1;
    private FlightPose flight;
    private FlightPose landingStart;
    private const uint KeepSizeOrderAndActivation = 0x0001 | 0x0004 | 0x0010;
    private Motion motion;
    private Motion hoverPart;
    private bool hoverEnabled = true;
    private bool pressed;
    private bool dragging;
    private Point pressPoint;
    private Point dragOrigin;
    private Point dragPointer;
    private Point previousDragPointer;
    private int runDirection;
    private long lastHorizontalMove;

    internal PetWindow(Action<string> openLink) : this(openLink, DesktopLauncher.Start, SettingsStore.ForCurrentUser()) { }

    internal PetWindow(Action<string> openLink, Action<PetShortcut> openApp, SettingsStore settingsStore)
    {
        this.openLink = openLink;
        this.openApp = openApp;
        this.settingsStore = settingsStore;
        RestoreSyncFiles();
        settings = settingsStore.Load();
        hoverEnabled = settings.HoverAnimations;
        UiText.Language = settings.Language;
        Title = UiText.T("GPT 娘桌宠");
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = settings.OnTop;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Content = stage;

        shadow = new Ellipse
        {
            Width = 72, Height = 12, IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 9),
            Fill = new RadialGradientBrush(Color.FromArgb(64, 43, 24, 83), Colors.Transparent)
        };
        stage.Children.Add(shadow);
        ApplyAppearance(settings, null);
        var work = SystemParameters.WorkArea;
        Left = Math.Max(work.Left, work.Right - Width - 12);
        Top = Math.Max(work.Top, work.Bottom - Height - 6);

        blender = new SpriteFrameBlender(standing);
        turnLeft = LoadSequence("turn-left", 8);
        turnRight = LoadSequence("turn-right", 8);
        tuft = LoadDetail("tuft", standing);
        tail = LoadDetail("tail", standing);
        wings = LoadDetail("wings", LoadArt("wings-3"));
        lift = LoadLift(standing, wings[3]);
        expressions = LoadSequence(ClickExpressionArt(ClickExpression.SillyDragon), ClickExpressionFrames);
        activeExpressions = expressions;
        character.Source = standing;
        var sprite = new Grid
        {
            RenderTransformOrigin = new Point(0.5, 0.95),
            RenderTransform = Combine(characterScale, characterTilt, characterMove)
        };
        RenderOptions.SetBitmapScalingMode(character, BitmapScalingMode.HighQuality);
        sprite.Children.Add(character);
        spriteViewport.Children.Add(sprite);

        petButton = new Button
        {
            Content = spriteViewport, Width = 140, Height = 180,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 6),
            Cursor = Cursors.Hand,
            Template = (ControlTemplate)XamlReader.Parse(PetTemplate)
        };
        AutomationProperties.SetName(petButton, UiText.T("GPT 娘功能菜单"));
        stage.Children.Add(petButton);

        var menuContent = new DockPanel();
        var menuStyle = (Style)XamlReader.Parse(MenuButtonStyle);
        menuHeading = new TextBlock
        {
            Text = UiText.T("GPT 娘"), FontSize = 15, FontWeight = FontWeights.SemiBold,
            Foreground = Brush("#FAF6FF"), Margin = new Thickness(12, 5, 8, 7)
        };
        DockPanel.SetDock(menuHeading, Dock.Top);
        menuContent.Children.Add(menuHeading);

        var menuItems = new StackPanel();
        primaryMenuItems = menuItems;
        baseMenuStyle = menuStyle;
        firstMenuButton = AddMenuItem(menuItems, menuStyle, "打开 ChatGPT", _ => OpenWebsite("https://chatgpt.com/"));
        AddMenuItem(menuItems, menuStyle, "临时聊天", _ => ShowTemporaryChat());
        AddMenuItem(menuItems, menuStyle, "截图问 GPT", _ => StartQuickPrompt(false)).ToolTip = "Ctrl+Alt+S";
        AddMenuItem(menuItems, menuStyle, "文字问 GPT", _ => StartQuickPrompt(true)).ToolTip = "Ctrl+Alt+G";
        AddMenuItem(menuItems, menuStyle, "登录 ChatGPT", _ => ShowChatLogin());
        AddMenuItem(menuItems, menuStyle, "图像创作", _ => OpenWebsite("https://chatgpt.com/images/"));
        menuItems.Children.Add(customMenu);
        PopulateCustomMenu(menuStyle);

        var controls = new StackPanel();
        controlMenuItems = controls;
        controls.Children.Add(MenuDivider());
        AddMenuItem(controls, menuStyle, "闹钟与待办", _ => OpenReminderPage());
        AddMenuItem(controls, menuStyle, "邮件提醒", _ => ShowMailbox());
        AddMenuItem(controls, menuStyle, "ChatGPT 定时任务", _ => ShowChatTasks());
        AddMenuItem(controls, menuStyle, "GitHub 同步", _ => OpenSyncWindow());
        AddMenuItem(controls, menuStyle, "桌宠设置", _ => OpenSettings(menuStyle));
        hoverMenuButton = AddMenuItem(controls, menuStyle, "暂停悬停动画", button =>
        {
            RunMenuAction(() =>
            {
                var next = settings.Copy();
                next.HoverAnimations = !hoverEnabled;
                settingsStore.Save(next);
                settings = next;
                hoverEnabled = settings.HoverAnimations;
                button.Content = UiText.T(hoverEnabled ? "暂停悬停动画" : "启用悬停动画");
            });
        });
        topmostMenuButton = AddMenuItem(controls, menuStyle, "取消置顶", button =>
        {
            RunMenuAction(() =>
            {
                var next = settings.Copy();
                next.OnTop = !Topmost;
                settingsStore.Save(next);
                settings = next;
                Topmost = settings.OnTop;
                button.Content = UiText.T(Topmost ? "取消置顶" : "保持置顶");
            });
        });
        hoverMenuButton.Content = UiText.T(hoverEnabled ? "暂停悬停动画" : "启用悬停动画");
        topmostMenuButton.Content = UiText.T(Topmost ? "取消置顶" : "保持置顶");
        AddMenuItem(controls, menuStyle, "隐藏到托盘", _ => HideToTray());
        AddMenuItem(controls, menuStyle, "退出桌宠", _ => Close());
        DockPanel.SetDock(controls, Dock.Bottom);
        menuContent.Children.Add(controls);
        menuContent.Children.Add(new ScrollViewer
        {
            Content = menuItems, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = Math.Max(160, Math.Min(365, SystemParameters.WorkArea.Height - 185))
        });

        menuSurface = new Border
        {
            Child = menuContent, Width = 220, Padding = new Thickness(8),
            Background = Brush("#2B223B"), BorderBrush = Brush("#746198"),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
            RenderTransform = Combine(menuScale, menuMove), RenderTransformOrigin = new Point(0.5, 0.85)
        };
        classicMenuContent = menuContent;
        menu = new Popup
        {
            AllowsTransparency = true, Placement = PlacementMode.Custom, PlacementTarget = stage,
            StaysOpen = false, Child = menuSurface,
            CustomPopupPlacementCallback = PlaceFunctionMenu
        };

        var menuOpenProperty = DependencyPropertyDescriptor.FromProperty(Popup.IsOpenProperty, typeof(Popup));
        menuOpenProperty.AddValueChanged(menu, OnMenuOpenChanged);
        hoverDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(170) };
        hoverDelay.Tick += (_, __) =>
        {
            hoverDelay.Stop();
            StartHoveredMotion();
        };
        motionTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
        motionTimer.Tick += (_, __) => TickMotion();
        InitializeBoard();
        InitializeChatBoard();
        InitializeMail(menuStyle);
        InitializeReminders(menuStyle);
        InitializeQuickPrompts();
        InitializeSync(menuStyle);
        InitializeTray();
        InitializeEdgeDock();
        petButton.MouseEnter += (_, e) => TrackHover(PartAt(e.GetPosition(spriteViewport)));
        petButton.MouseLeave += (_, __) => TrackHover(Motion.Still);
        petButton.PreviewMouseLeftButtonDown += OnPointerDown;
        petButton.PreviewMouseMove += OnPointerMove;
        petButton.PreviewMouseLeftButtonUp += OnPointerUp;
        petButton.LostMouseCapture += (_, __) =>
        {
            if (!pressed)
                return;
            pressed = dragging = false;
            if (!BoardVisible && !MailPoseActive) StandStill();
        };
        petButton.Click += (_, __) => OnPetClick();
        PreviewKeyDown += CloseOnEscape;
        menuSurface.PreviewKeyDown += CloseOnEscape;
        Closed += (_, __) =>
        {
            menuOpenProperty.RemoveValueChanged(menu, OnMenuOpenChanged);
            hoverDelay.Stop();
            motionTimer.Stop();
            singleClickTimer.Stop();
            boardMotionTimer.Stop();
            boardReadingsTimer.Stop();
            menu.IsOpen = false;
        };
    }

    private void OnPetClick()
    {
        if (edgeDockAnchor.HasValue) edgePreviewUsed = true;
        if (isReminderBoard)
        {
            DismissReminderBoard();
            return;
        }
        if (BoardVisible)
        {
            showMenuAfterBoard = true;
            LowerBoard();
            return;
        }
        if (menu.IsOpen)
        {
            menu.IsOpen = false;
            return;
        }
        if (mailNotices.Count > 0 || taskNotices.Count > 0 || MailPoseActive)
        {
            OpenRaisedNotice();
            return;
        }
        ShowPetMenu();
    }

    private void ShowPetMenu()
    {
        double currentExpression = menuExpression;
        ClearHover();
        var nextExpressions = expressions;
        if (settings.Menu.Expression == ClickExpression.Drooling)
        {
            if (droolingExpressions == null)
                droolingExpressions = LoadSequence(ClickExpressionArt(ClickExpression.Drooling), ClickExpressionFrames);
            nextExpressions = droolingExpressions;
        }
        if (activeExpressions != nextExpressions)
            currentExpression = 0;
        activeExpressions = nextExpressions;
        expressionFrom = currentExpression;
        springClosedAt = -1;
        menuPage = 0;
        RenderFunctionMenu();
        menu.IsOpen = true;
        Play(Motion.Spring);
        Animate(menuScale, ScaleTransform.ScaleXProperty, 0.88, 1.04, 1);
        Animate(menuScale, ScaleTransform.ScaleYProperty, 0.77, 1.05, 1);
        Animate(menuMove, TranslateTransform.YProperty, 16, -3, 0);
        menuSurface.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(170)) { FillBehavior = FillBehavior.Stop });
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (menu.IsOpen)
                (menuPageFocus ?? firstMenuButton).Focus();
        }));
    }

    private void OnMenuOpenChanged(object sender, EventArgs e)
    {
        if (menu.IsOpen)
            return;
        if (motion == Motion.Spring)
        {
            // Let a jump already in the air finish while the face relaxes.
            springClosedAt = motionClock.Elapsed.TotalSeconds;
            expressionFrom = menuExpression;
        }
        else if (motion == Motion.MenuSilly)
        {
            Play(Motion.MenuReturn);
        }
    }

    private static void Animate(Animatable target, DependencyProperty property, double start, double overshoot, double end)
    {
        var track = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        track.KeyFrames.Add(new LinearDoubleKeyFrame(start, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        track.KeyFrames.Add(new EasingDoubleKeyFrame(overshoot, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(170)),
            new CubicEase { EasingMode = EasingMode.EaseOut }));
        track.KeyFrames.Add(new EasingDoubleKeyFrame(end, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(280)),
            new QuadraticEase { EasingMode = EasingMode.EaseOut }));
        target.BeginAnimation(property, track);
    }

    private CustomPopupPlacement[] PlaceMenu(Size popup, Size target, Point offset)
    {
        double y = target.Height - popup.Height - 12;
        double side = 62 * displayedSize / 100.0;
        return new[]
        {
            new CustomPopupPlacement(new Point(target.Width / 2 - side - popup.Width, y), PopupPrimaryAxis.Vertical),
            new CustomPopupPlacement(new Point(target.Width / 2 + side, y), PopupPrimaryAxis.Vertical),
            new CustomPopupPlacement(new Point((target.Width - popup.Width) / 2, -popup.Height + 42), PopupPrimaryAxis.Horizontal)
        };
    }

    private static Border MenuDivider()
    {
        return new Border { Height = 1, Margin = new Thickness(8, 6, 8, 6), Background = Brush("#564773") };
    }

    private void PopulateCustomMenu(Style menuStyle)
    {
        customMenu.Children.Clear();
        if (settings.Shortcuts.Count == 0)
            return;
        customMenu.Children.Add(MenuDivider());
        foreach (var entry in settings.Shortcuts)
        {
            var shortcut = entry;
            var button = AddMenuItem(customMenu, menuStyle, shortcut.Name, _ => LaunchShortcut(shortcut), false);
            button.Content = shortcut;
            button.ContentTemplate = ShortcutRows.Menu;
            AutomationProperties.SetName(button, shortcut.Name);
        }
    }

    private void LaunchShortcut(PetShortcut shortcut)
    {
        if (shortcut.Kind == ShortcutKind.Website)
            OpenWebsite(shortcut.Target);
        else
            RunMenuAction(() => openApp(shortcut));
    }

    private void OpenWebsite(string address)
    {
        RunMenuAction(() =>
        {
            string url;
            if (!PetShortcut.TryWebsite(address, out url))
                throw new InvalidOperationException(UiText.T("网址格式无效。请在桌宠设置中修改。"));
            openLink(url);
        });
    }

    private void RunMenuAction(Action action)
    {
        try { action(); }
        catch (Exception error) { MessageBox.Show(this, error.Message, Title, MessageBoxButton.OK, MessageBoxImage.Information); }
    }

    private void OpenSettings(Style menuStyle)
    {
        if (settingsOpen)
            return;
        RefreshSyncedSettings();
        var handle = new WindowInteropHelper(this).Handle;
        NativeRectangle rectangle;
        NativeRectangle? anchor = GetWindowRect(handle, out rectangle) ? (NativeRectangle?)rectangle : null;
        settingsOpen = true;
        PreparedPetUpdate update = null;
        try
        {
            var window = new PetSettingsWindow(settings, draft => ApplyAppearance(draft, anchor), draft =>
            {
                settingsStore.Save(draft);
                settings = draft.Copy();
                ApplyLanguage();
                ApplyAppearance(settings, anchor);
                PopulateCustomMenu(menuStyle);
            }, shortcuts => MenuEntries(shortcuts)) { Owner = this };
            window.ShowDialog();
            update = window.PreparedUpdate;
        }
        finally
        {
            settingsOpen = false;
            ApplyAppearance(settings, anchor);
        }
        if (update != null)
        {
            using (update)
            {
                try { update.Start(); }
                catch (Exception error)
                {
                    MessageBox.Show(this, UiText.T("无法启动更新程序。") + Environment.NewLine + error.Message,
                        Title, MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }
    }

    private void ApplyLanguage()
    {
        UiText.Language = settings.Language;
        Title = UiText.T("GPT 娘桌宠");
        UpdateTrayLabels();
        UpdateEdgeDockLanguage();
        AutomationProperties.SetName(mailEnvelope, UiText.T("邮件提醒"));
        if (mailPopup.IsOpen) PopulateMailbox();
        menuHeading.Text = UiText.T("GPT 娘");
        AutomationProperties.SetName(petButton, UiText.T("GPT 娘功能菜单"));
        foreach (var item in localizedMenu)
            item.Key.Content = UiText.T(item.Value);
        hoverMenuButton.Content = UiText.T(hoverEnabled ? "暂停悬停动画" : "启用悬停动画");
        topmostMenuButton.Content = UiText.T(Topmost ? "取消置顶" : "保持置顶");
    }

    private void ApplyAppearance(PetSettings appearance, NativeRectangle? anchor)
    {
        double opacity = appearance.Opacity / 100.0;
        petOpacity = opacity;
        if (EdgeDockActive && displayedSize != appearance.Size)
            ExitEdgeDock();
        if (edgePhase == EdgeDockPhase.Tucked)
            edgeLayer.Opacity = opacity;
        else if (!EdgeDockActive)
            spriteViewport.Opacity = shadow.Opacity = opacity;
        if (mailEnvelope != null)
            mailEnvelope.Opacity = opacity * (MailPoseActive ? Ease(mailProgress / 0.30) : 1);
        if (displayedSize == appearance.Size)
            return;
        displayedSize = appearance.Size;
        double scale = displayedSize / 100.0;
        stage.LayoutTransform = new ScaleTransform(scale, scale);
        Width = BaseWidth * scale;
        Height = BaseHeight * scale;
        if (!anchor.HasValue)
            return;

        var handle = new WindowInteropHelper(this).Handle;
        var source = HwndSource.FromHwnd(handle);
        if (source == null || source.CompositionTarget == null)
            return;
        var nativeScale = source.CompositionTarget.TransformToDevice;
        int width = (int)Math.Round(Width * nativeScale.M11);
        int height = (int)Math.Round(Height * nativeScale.M22);
        int left = anchor.Value.Right - width;
        int top = anchor.Value.Bottom - height;
        var monitor = new MonitorInformation { Size = Marshal.SizeOf(typeof(MonitorInformation)) };
        if (GetMonitorInfo(MonitorFromWindow(handle, 2), ref monitor))
        {
            left = Math.Max(monitor.Work.Left, Math.Min(monitor.Work.Right - width, left));
            top = Math.Max(monitor.Work.Top, Math.Min(monitor.Work.Bottom - height, top));
        }
        SetWindowPos(handle, IntPtr.Zero, left, top, width, height, 0x0004 | 0x0010);
    }

    private Button AddMenuItem(Panel panel, Style style, string text, Action<Button> action, bool localize = true)
    {
        var button = new Button { Content = localize ? UiText.T(text) : text, Style = style };
        if (localize)
            localizedMenu.Add(button, text);
        button.Click += (_, __) =>
        {
            menu.IsOpen = false;
            action(button);
        };
        panel.Children.Add(button);
        return button;
    }

    private void CloseOnEscape(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && menu.IsOpen)
        {
            menu.IsOpen = false;
            e.Handled = true;
        }
        else if (menu.IsOpen && settings.Menu.Layout == MenuLayout.Cards && (e.Key == Key.PageUp || e.Key == Key.PageDown))
        {
            ChangeFunctionMenuPage(e.Key == Key.PageDown ? 1 : -1);
            e.Handled = true;
        }
    }

    private Motion PartAt(Point viewportPoint)
    {
        double scale = Math.Min(spriteViewport.ActualWidth / standing.PixelWidth,
            spriteViewport.ActualHeight / standing.PixelHeight);
        if (scale <= 0)
            return Motion.Still;
        double artWidth = standing.PixelWidth * scale;
        double artHeight = standing.PixelHeight * scale;
        var point = new Point(4 + (viewportPoint.X - (spriteViewport.ActualWidth - artWidth) / 2) / artWidth * 929,
            132 + (viewportPoint.Y - (spriteViewport.ActualHeight - artHeight) / 2) / artHeight * 1361);
        return PartAtArtwork(point);
    }

    private static Motion PartAtArtwork(Point point)
    {
        if (TuftArea.FillContains(point))
            return Motion.Tuft;
        if (HeadArea.FillContains(point))
        {
            if (point.X < 464)
                return Motion.LookLeft;
            if (point.X > 480)
                return Motion.LookRight;
        }
        if (WingArea.FillContains(point))
            return Motion.Wings;
        if (TailArea.FillContains(point))
            return Motion.Tail;
        if (LegArea.FillContains(point))
            return Motion.Hop;
        return Motion.Still;
    }

    private void TrackHover(Motion part)
    {
        if (EdgeDockActive || pressed || hoverPart == part)
            return;
        hoverDelay.Stop();
        if (!hoverEnabled || menu.IsOpen || settingsOpen || quickPromptOpen || BoardVisible || MailPoseActive || singleClickTimer.IsEnabled || IsMenuMotion(motion))
        {
            hoverPart = Motion.Still;
            return;
        }
        hoverPart = part;

        if (IsHeadTurn(motion))
        {
            if (part == Motion.LookLeft || part == Motion.LookRight)
            {
                Play(part);
                return;
            }
            if (motion != Motion.LookCenter)
                Play(Motion.LookCenter);
        }
        else if (motion == Motion.Wings)
        {
            Play(Motion.WingLanding);
        }
        else if (motion != Motion.WingLanding)
        {
            StandStill();
        }
        if (part != Motion.Still)
            hoverDelay.Start();
    }

    private void StartHoveredMotion()
    {
        if (petButton.IsMouseOver && hoverEnabled && !pressed && !menu.IsOpen && !settingsOpen && !quickPromptOpen &&
            !BoardVisible && !MailPoseActive && !singleClickTimer.IsEnabled && motion == Motion.Still && hoverPart != Motion.Still)
            Play(hoverPart);
    }

    private static bool IsMenuMotion(Motion current)
    {
        return current == Motion.Spring || current == Motion.MenuSilly || current == Motion.MenuReturn;
    }

    private static bool IsHeadTurn(Motion current)
    {
        return current == Motion.LookLeft || current == Motion.LookRight || current == Motion.LookCenter;
    }

    private void ClearHover()
    {
        hoverDelay.Stop();
        hoverPart = Motion.Still;
        if (motion != Motion.Spring && motion != Motion.Run)
            StandStill();
    }

    private void OnPointerDown(object sender, MouseButtonEventArgs e)
    {
        NativeRectangle rectangle;
        NativePoint pointer;
        if (!GetWindowRect(new WindowInteropHelper(this).Handle, out rectangle) ||
            !GetCursorPos(out pointer) || !petButton.CaptureMouse())
            return;
        if (!BoardVisible && !MailPoseActive && !IsMenuMotion(motion))
        {
            ClearHover();
            StandStill();
        }
        pressed = true;
        pressPoint = e.GetPosition(this);
        dragOrigin = new Point(rectangle.Left, rectangle.Top);
        dragPointer = previousDragPointer = new Point(pointer.X, pointer.Y);
        e.Handled = true;
    }

    private void OnPointerMove(object sender, MouseEventArgs e)
    {
        if (!pressed)
        {
            TrackHover(PartAt(e.GetPosition(spriteViewport)));
            return;
        }
        if (e.LeftButton != MouseButtonState.Pressed)
            return;
        if (!dragging)
        {
            var distance = e.GetPosition(this) - pressPoint;
            if (Math.Abs(distance.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(distance.Y) < SystemParameters.MinimumVerticalDragDistance)
                return;
            dragging = true;
            mailPopup.IsOpen = false;
            ClearMailPose(false);
            StartMailTimer();
            singleClickTimer.Stop();
            menu.IsOpen = false;
            if (BoardVisible)
            {
                HideBoard();
                NativeRectangle resized;
                if (GetWindowRect(new WindowInteropHelper(this).Handle, out resized))
                    dragOrigin = new Point(resized.Left, resized.Top);
            }
            ClearHover();
            StandStill();
        }
        NativePoint pointer;
        if (GetCursorPos(out pointer))
            MoveDrag(new Point(pointer.X, pointer.Y));
        e.Handled = true;
    }

    private void MoveDrag(Point pointer)
    {
        var distance = pointer - dragPointer;
        if (pointer == previousDragPointer)
            return;
        if (!SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero,
            (int)(dragOrigin.X + distance.X), (int)(dragOrigin.Y + distance.Y), 0, 0, KeepSizeOrderAndActivation))
            return;
        if (edgeDockAnchor.HasValue) ForgetEdgeDock();
        int direction = Math.Sign(pointer.X - previousDragPointer.X);
        previousDragPointer = pointer;
        if (direction == 0)
            return;

        lastHorizontalMove = Stopwatch.GetTimestamp();
        runDirection = direction;
        if (motion != Motion.Run)
            Play(Motion.Run);
        else
            DrawMotion(motionClock.Elapsed.TotalSeconds);
    }

    private void OnPointerUp(object sender, MouseButtonEventArgs e)
    {
        if (!pressed)
            return;
        bool wasDragging = dragging;
        bool click = !wasDragging && petButton.IsMouseOver;
        pressed = dragging = false;
        petButton.ReleaseMouseCapture();
        if (click)
            QueuePointerClick();
        else if ((!wasDragging || !TryDockAfterDrag()) && !BoardVisible && !MailPoseActive)
            StandStill();
        e.Handled = true;
    }

    private void Play(Motion next)
    {
        if (IsHeadTurn(next))
        {
            headStart = headPosition;
            headDestination = next == Motion.LookLeft ? -1 : next == Motion.LookRight ? 1 : 0;
            headDuration = 0.20 + 0.34 * Math.Abs(headDestination - headStart);
        }
        if (next == Motion.WingLanding)
            landingStart = flight;
        if (next == Motion.MenuReturn)
            expressionFrom = menuExpression;
        motion = next;
        motionClock.Restart();
        DrawMotion(0);
        motionTimer.Start();
    }

    private void StandStill()
    {
        motionTimer.Stop();
        motionClock.Reset();
        motion = Motion.Still;
        headPosition = 0;
        menuExpression = 0;
        flight = new FlightPose();
        Pose(standing);
    }

    private void TickMotion()
    {
        double elapsed = motionClock.Elapsed.TotalSeconds;
        if (motion == Motion.Run)
        {
            if (!dragging || (Stopwatch.GetTimestamp() - lastHorizontalMove) > Stopwatch.Frequency * 0.18)
                StandStill();
            else
                DrawMotion(elapsed);
            return;
        }
        if (IsHeadTurn(motion))
        {
            DrawMotion(Math.Min(elapsed, headDuration));
            if (elapsed >= headDuration)
            {
                motionTimer.Stop();
                motionClock.Stop();
                if (motion == Motion.LookCenter)
                {
                    StandStill();
                    if (!hoverDelay.IsEnabled)
                        StartHoveredMotion();
                }
            }
            return;
        }
        double length = MotionLength(motion);
        if (elapsed < length)
        {
            DrawMotion(elapsed);
        }
        else if (motion == Motion.Spring)
        {
            DrawMotion(length);
            if (menu.IsOpen)
            {
                motion = Motion.MenuSilly;
                motionTimer.Stop();
                motionClock.Stop();
                DrawExpression(1);
            }
            else if (menuExpression > 0)
            {
                Play(Motion.MenuReturn);
            }
            else
            {
                StandStill();
            }
        }
        else
        {
            bool landed = motion == Motion.WingLanding;
            StandStill();
            if (landed && !hoverDelay.IsEnabled)
                StartHoveredMotion();
        }
    }

    private static double MotionLength(Motion current)
    {
        switch (current)
        {
            case Motion.Spring: return 0.57;
            case Motion.MenuReturn: return 0.36;
            case Motion.Hop: return 0.68;
            case Motion.Tuft: return 2.85;
            case Motion.Tail: return 2.65;
            case Motion.Wings: return 3.55;
            case Motion.WingLanding: return 0.61;
            default: return 0;
        }
    }

    private void DrawMotion(double seconds)
    {
        switch (motion)
        {
            case Motion.Spring:
                double jump = seconds / MotionLength(motion);
                double expression = springClosedAt < 0
                    ? expressionFrom + (1 - expressionFrom) * Ease((jump - 0.13) / 0.62)
                    : expressionFrom * (1 - Ease((seconds - springClosedAt) / MotionLength(Motion.MenuReturn)));
                DrawBounce(jump, 37, expression);
                break;
            case Motion.MenuReturn:
                double returnTime = seconds / MotionLength(motion);
                double settle = 0.026 * Math.Sin(Math.PI * returnTime);
                DrawExpression(expressionFrom * (1 - Ease(returnTime)), 1 + settle, 1 - settle);
                break;
            case Motion.Hop:
                DrawBounce(seconds / MotionLength(motion), 26);
                break;
            case Motion.Run:
                double stride = seconds * 7.1;
                Pose(running[(int)stride % running.Length], runDirection, 1,
                    runDirection * 4, 0, -3 - 5 * Math.Abs(Math.Sin(stride * Math.PI)));
                break;
            case Motion.LookLeft:
            case Motion.LookRight:
            case Motion.LookCenter:
                headPosition = headStart + (headDestination - headStart) * Ease(seconds / headDuration);
                var turn = headPosition < 0 ? turnLeft : turnRight;
                DrawSequence(turn, Math.Abs(headPosition) * (turn.Length - 1));
                break;
            case Motion.Tuft:
            case Motion.Tail:
                double progress = seconds / MotionLength(motion);
                double wave = Math.Sin(progress * Math.PI * 4) * Math.Pow(Math.Sin(progress * Math.PI), 0.45);
                DrawDetail(motion == Motion.Tuft ? tuft : tail, wave);
                break;
            case Motion.Wings:
                DrawTakeoff(seconds / MotionLength(motion));
                break;
            case Motion.WingLanding:
                DrawInterruptedLanding(seconds / MotionLength(motion));
                break;
        }
    }

    private void DrawTakeoff(double progress)
    {
        const double preparationEnd = 0.25;
        const double flappingEnd = 0.76;
        if (progress < preparationEnd)
        {
            double phase = progress / preparationEnd;
            double height = 12 * Ease((phase - 0.54) / 0.46);
            DrawFlightPose(new FlightPose(Ease(phase), height, 0));
        }
        else if (progress < flappingEnd)
        {
            double phase = (progress - preparationEnd) / (flappingEnd - preparationEnd);
            double envelope = Ease(phase / 0.14) * Ease((1 - phase) / 0.14);
            double flap = Math.Sin(phase * 4 * Math.PI) * envelope;
            DrawFlightPose(new FlightPose(1, 12 + 3.4 * flap, flap));
        }
        else
        {
            double phase = (progress - flappingEnd) / (1 - flappingEnd);
            double height = 12 * (1 - Ease(phase / 0.72));
            DrawFlightPose(new FlightPose(1 - Ease(phase), height, 0));
        }
    }

    private void DrawInterruptedLanding(double progress)
    {
        // Bring the current wing stroke toward neutral without starting a new flap.
        // This first frame matches the actual pose at pointer departure.
        double folded = Math.Abs(landingStart.Flap) > 0.001 ? 0.26 : 0;
        double readiness = landingStart.Readiness * (1 - Ease((progress - folded) / (1 - folded)));
        double flap = landingStart.Flap * (1 - Ease(progress / 0.24));
        double height = landingStart.Height * (1 - Ease(progress / 0.74));
        DrawFlightPose(new FlightPose(readiness, height, flap));
    }

    private void DrawFlightPose(FlightPose pose)
    {
        flight = pose;
        if (pose.Readiness >= 1)
            DrawDetail(wings, pose.Flap, -pose.Height);
        else
            DrawSequence(lift, pose.Readiness * (lift.Length - 1), -pose.Height);
    }

    private struct FlightPose
    {
        internal readonly double Readiness;
        internal readonly double Height;
        internal readonly double Flap;

        internal FlightPose(double readiness, double height, double flap)
        {
            Readiness = readiness;
            Height = height;
            Flap = flap;
        }
    }

    private void DrawDetail(BitmapSource[] frames, double wave, double y = 0)
    {
        DrawSequence(frames, 3 + 3 * wave, y);
    }

    private void DrawSequence(BitmapSource[] frames, double position, double y = 0,
        double scaleX = 1, double scaleY = 1, double angle = 0)
    {
        double sample = Math.Max(0, Math.Min(frames.Length - 1, position));
        int index = (int)sample;
        if (index == frames.Length - 1)
            Pose(frames[index], scaleX, scaleY, angle, y: y);
        else
            Pose(frames[index], scaleX, scaleY, angle, y: y, blend: frames[index + 1], blendOpacity: sample - index);
    }

    private static double Ease(double value)
    {
        double clamped = Math.Max(0, Math.Min(1, value));
        return clamped * clamped * (3 - 2 * clamped);
    }

    private void DrawExpression(double expression, double scaleX = 1, double scaleY = 1,
        double angle = 0, double y = 0)
    {
        menuExpression = expression;
        DrawSequence(activeExpressions, expression * (activeExpressions.Length - 1), y, scaleX, scaleY, angle);
    }

    private void DrawBounce(double t, double height, double expression = 0)
    {
        if (t < 0.16)
        {
            double squash = t / 0.16;
            DrawExpression(expression, 1 + 0.17 * squash, 1 - 0.20 * squash);
        }
        else if (t < 0.65)
        {
            double arc = (t - 0.16) / 0.49;
            double lift = 4 * arc * (1 - arc);
            double stretch = Math.Sin(arc * Math.PI * 2) * 0.10;
            DrawExpression(expression, 1 - stretch, 1 + stretch, 5 * (0.5 - arc) * lift, -height * lift);
        }
        else
        {
            double settle = (t - 0.65) / 0.35;
            double decays = 1 - settle;
            double overshoot = Math.Cos(settle * Math.PI * 3) * decays;
            DrawExpression(expression, 1 + 0.12 * overshoot, 1 - 0.16 * overshoot,
                0, -Math.Max(0, -overshoot) * height * 0.24);
        }
    }

    private void Pose(BitmapSource frame, double scaleX = 1, double scaleY = 1,
        double angle = 0, double x = 0, double y = 0, BitmapSource blend = null, double blendOpacity = 0)
    {
        var visible = blend == null ? frame : blender.Blend(frame, blend, blendOpacity);
        if (character.Source != visible)
            character.Source = visible;
        characterScale.ScaleX = scaleX;
        characterScale.ScaleY = scaleY;
        characterTilt.Angle = angle;
        characterMove.X = x;
        characterMove.Y = y;
    }

    private BitmapSource[] LoadSequence(string name, int frameCount)
    {
        var frames = new BitmapSource[frameCount + 1];
        frames[0] = standing;
        for (int i = 1; i < frames.Length; i++)
            frames[i] = LoadArt(name + "-" + i);
        return frames;
    }

    private static BitmapSource[] LoadLift(BitmapSource resting, BitmapSource raised)
    {
        var frames = new BitmapSource[13];
        frames[0] = resting;
        for (int i = 1; i < frames.Length - 1; i++)
            frames[i] = LoadArt("lift-" + i);
        frames[frames.Length - 1] = raised;
        return frames;
    }

    private static BitmapSource[] LoadDetail(string name, BitmapSource center)
    {
        var frames = new BitmapSource[7];
        for (int i = 0; i < frames.Length; i++)
            frames[i] = i == 3 ? center : LoadArt(name + "-" + i);
        return frames;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint { internal int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRectangle { internal int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInformation
    {
        internal int Size;
        internal NativeRectangle Monitor;
        internal NativeRectangle Work;
        internal uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInformation information);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out NativePoint point);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out NativeRectangle rectangle);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    internal static string ClickExpressionArt(ClickExpression expression)
    {
        return expression == ClickExpression.Drooling ? "drool" : "silly";
    }

    internal static BitmapSource LoadArt(string name)
    {
        using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("PetArt." + name + ".png"))
        {
            if (stream == null)
                throw new FileNotFoundException("Missing character frame: " + name);
            var image = BitmapFrame.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            image.Freeze();
            return image;
        }
    }

    private static TransformGroup Combine(params Transform[] transforms)
    {
        var group = new TransformGroup();
        foreach (Transform transform in transforms)
            group.Children.Add(transform);
        return group;
    }

    private static Brush Brush(string value)
    {
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(value));
    }

    private const string PetTemplate = @"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
  <Grid Background='#01000000'>
    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Bottom'/>
  </Grid>
</ControlTemplate>";

    private const string MenuButtonStyle = @"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
  <Setter Property='Foreground' Value='#F9F3FF'/>
  <Setter Property='FontFamily' Value='Microsoft YaHei UI, Segoe UI'/>
  <Setter Property='FontSize' Value='13'/>
  <Setter Property='Background' Value='Transparent'/>
  <Setter Property='Cursor' Value='Hand'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border Name='Row' Background='{TemplateBinding Background}' CornerRadius='7' Padding='12,6'>
          <ContentPresenter VerticalAlignment='Center'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Row' Property='Background' Value='#54426D'/></Trigger>
          <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Row' Property='Background' Value='#54426D'/></Trigger>
          <Trigger Property='IsPressed' Value='True'><Setter TargetName='Row' Property='Background' Value='#685182'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";
}

internal sealed class SpriteFrameBlender
{
    private readonly Dictionary<BitmapSource, byte[]> sources = new Dictionary<BitmapSource, byte[]>();
    private readonly WriteableBitmap result;
    private readonly Int32Rect bounds;
    private readonly int stride;
    private readonly byte[] mixedPixels;

    internal SpriteFrameBlender(BitmapSource canvas)
    {
        bounds = new Int32Rect(0, 0, canvas.PixelWidth, canvas.PixelHeight);
        stride = bounds.Width * 4;
        mixedPixels = new byte[stride * bounds.Height];
        result = new WriteableBitmap(bounds.Width, bounds.Height, canvas.DpiX, canvas.DpiY,
            PixelFormats.Pbgra32, null);
    }

    internal BitmapSource Blend(BitmapSource first, BitmapSource second, double amount)
    {
        int secondWeight = (int)Math.Round(amount * 256);
        if (secondWeight <= 0 || first == second)
            return first;
        if (secondWeight >= 256)
            return second;
        int firstWeight = 256 - secondWeight;
        byte[] firstPixels = Pixels(first);
        byte[] secondPixels = Pixels(second);

        // Interpolate premultiplied color and alpha once. Layering two translucent
        // controls would make their shared opaque area turn translucent mid-frame.
        for (int i = 0; i < mixedPixels.Length; i++)
            mixedPixels[i] = (byte)((firstPixels[i] * firstWeight + secondPixels[i] * secondWeight + 128) >> 8);
        result.WritePixels(bounds, mixedPixels, stride, 0);
        return result;
    }

    private byte[] Pixels(BitmapSource source)
    {
        byte[] pixels;
        if (sources.TryGetValue(source, out pixels))
            return pixels;
        if (source.PixelWidth != bounds.Width || source.PixelHeight != bounds.Height)
            throw new ArgumentException("Blended sprites must use the same canvas.", "source");
        BitmapSource premultiplied = source;
        if (source.Format != PixelFormats.Pbgra32)
            premultiplied = new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0);
        pixels = new byte[mixedPixels.Length];
        premultiplied.CopyPixels(pixels, stride, 0);
        sources.Add(source, pixels);
        return pixels;
    }
}
