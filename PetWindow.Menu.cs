using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

internal sealed partial class PetWindow
{
    private StackPanel primaryMenuItems, controlMenuItems;
    private DockPanel classicMenuContent;
    private Style baseMenuStyle;
    private Button menuPageFocus;
    private int menuPage;
    private FanMenuPlan fanPlan;
    private static readonly Point FanAnchor = new Point(BaseWidth / 2, BaseHeight - 96);

    private CustomPopupPlacement[] PlaceFunctionMenu(Size popup, Size target, Point offset)
    {
        if (settings.Menu.Layout != MenuLayout.Fan || fanPlan == null)
            return PlaceMenu(popup, target, offset);
        var anchor = new Point(target.Width * FanAnchor.X / BaseWidth, target.Height * FanAnchor.Y / BaseHeight);
        Vector displacement = (Vector)fanPlan.Bounds.Location;
        PresentationSource source = PresentationSource.FromVisual(stage);
        if (source != null && source.CompositionTarget != null)
            displacement = source.CompositionTarget.TransformToDevice.Transform(displacement);
        return new[] { new CustomPopupPlacement(anchor + displacement, PopupPrimaryAxis.None) };
    }

    private IList<MenuEntry> MenuEntries(IList<PetShortcut> draftShortcuts = null)
    {
        var entries = new List<MenuEntry>();
        foreach (Button button in primaryMenuItems.Children.OfType<Button>()) entries.Add(DescribeMenuButton(button));

        var liveButtons = customMenu.Children.OfType<Button>().ToArray();
        IList<PetShortcut> shortcuts = draftShortcuts ?? settings.Shortcuts;
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < shortcuts.Count; i++)
        {
            PetShortcut shortcut = shortcuts[i];
            string prefix = shortcut.Kind + ":" + shortcut.Name;
            int occurrence;
            seen.TryGetValue(prefix, out occurrence);
            seen[prefix] = occurrence + 1;
            Button source = draftShortcuts == null && i < liveButtons.Length ? liveButtons[i] : null;
            entries.Add(new MenuEntry
            {
                Key = "shortcut:" + occurrence + ":" + prefix,
                Label = shortcut.Name, Shortcut = shortcut,
                Icon = shortcut.Kind == ShortcutKind.Website ? "\uE774" : "\uE8A7",
                Activate = source == null ? null : (Action)(() => InvokeMenuButton(source))
            });
        }
        foreach (Button button in controlMenuItems.Children.OfType<Button>()) entries.Add(DescribeMenuButton(button));
        return entries;
    }

    private MenuEntry DescribeMenuButton(Button button)
    {
        string name = localizedMenu[button];
        return new MenuEntry
        {
            Key = "builtin:" + name,
            Label = (string)button.Content, Icon = MenuGlyph(name),
            CompactLabel = name == "打开 ChatGPT" ? "ChatGPT" : name == "登录 ChatGPT" ? UiText.T("登录") : null,
            Activate = () => InvokeMenuButton(button)
        };
    }

    private static string MenuGlyph(string name)
    {
        switch (name)
        {
            case "打开 ChatGPT": return "\uE774";
            case "临时聊天": return "\uE8BD";
            case "截图问 GPT": return "\uE722";
            case "文字问 GPT": return "\uE70F";
            case "登录 ChatGPT": return "\uE77B";
            case "图像创作": return "\uEB9F";
            case "闹钟与待办": return "\uE823";
            case "邮件提醒": return "\uE715";
            case "ChatGPT 定时任务": return "\uE8BD";
            case "GitHub 同步": return "\uE895";
            case "桌宠设置": return "\uE713";
            case "暂停悬停动画": return "\uE768";
            case "取消置顶": return "\uE718";
            case "隐藏到托盘": return "\uE73F";
            case "退出桌宠": return "\uE8BB";
            default: return "\uE8A7";
        }
    }

    private static void InvokeMenuButton(Button button)
    {
        button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
    }

    private void ChangeFunctionMenuPage(int direction)
    {
        if (settings.Menu.Layout != MenuLayout.Cards) return;
        int last = (MenuEntries().Count - 1) / PetMenuVisuals.CardsPageSize;
        int page = Math.Max(0, Math.Min(last, menuPage + direction));
        if (page == menuPage) return;
        menuPage = page;
        RenderFunctionMenu();
        if (menuPageFocus != null)
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (menu.IsOpen && menuPageFocus != null) menuPageFocus.Focus();
            }));
    }

    private void RenderFunctionMenu()
    {
        MenuPalette palette = MenuPalette.Get(settings.Menu.Tone);
        bool fan = settings.Menu.Layout == MenuLayout.Fan;
        bool list = settings.Menu.Layout == MenuLayout.List;
        menuHeading.Foreground = palette.Ink;
        menuSurface.BorderBrush = palette.Edge;
        menuSurface.Background = fan ? null : palette.Surface;
        menuSurface.Padding = fan ? new Thickness(0) : new Thickness(8);
        menuSurface.BorderThickness = fan ? new Thickness(0) : new Thickness(1);
        menuSurface.Width = list ? 220 : double.NaN;
        menuSurface.LayoutTransform = list || fan ? Transform.Identity : CardsFit();
        menuSurface.RenderTransformOrigin = new Point(0.5, 0.85);
        menuPageFocus = null;
        if (list)
        {
            var style = palette.ListStyle(baseMenuStyle);
            foreach (var panel in new[] { primaryMenuItems, customMenu, controlMenuItems })
            {
                foreach (var button in panel.Children.OfType<Button>()) button.Style = style;
                foreach (var divider in panel.Children.OfType<Border>()) divider.Background = palette.Edge;
            }
            if (menuSurface.Child != classicMenuContent) menuSurface.Child = classicMenuContent;
            return;
        }

        var entries = MenuEntries();
        if (fan)
        {
            double clearance = spriteViewport.Width * displayedSize / 200.0 + 7;
            fanPlan = FanMenuPlan.Create(entries.Count, settings.Menu, FanWorkArea(), clearance);
            double originY = Math.Max(0, Math.Min(1, -fanPlan.Bounds.Top / fanPlan.Bounds.Height));
            menuSurface.RenderTransformOrigin = new Point(fanPlan.Direction < 0 ? 1 : 0, originY);
            menuSurface.Child = PetMenuVisuals.MakeFan(entries, settings.Menu, fanPlan, out menuPageFocus);
            return;
        }

        menuSurface.Child = PetMenuVisuals.MakeCardsPage(entries, settings.Menu, menuPage,
            ChangeFunctionMenuPage, out menuPageFocus, () =>
            {
                menu.IsOpen = false;
                OpenSettings(baseMenuStyle);
            });
    }

    private Rect FanWorkArea()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var source = HwndSource.FromHwnd(handle);
        var monitor = new MonitorInformation { Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MonitorInformation)) };
        if (source != null && source.CompositionTarget != null && GetMonitorInfo(MonitorFromWindow(handle, 2), ref monitor))
        {
            Point anchor = stage.PointToScreen(FanAnchor);
            var toDips = source.CompositionTarget.TransformFromDevice;
            Vector start = toDips.Transform(new Point(monitor.Work.Left, monitor.Work.Top) - anchor);
            Vector end = toDips.Transform(new Point(monitor.Work.Right, monitor.Work.Bottom) - anchor);
            var inset = new Vector(6, 6);
            return new Rect((Point)(start + inset), (Point)(end - inset));
        }

        Rect work = SystemParameters.WorkArea;
        double scale = displayedSize / 100.0;
        return new Rect(work.Left - Left - FanAnchor.X * scale, work.Top - Top - FanAnchor.Y * scale,
            work.Width, work.Height);
    }

    private Transform CardsFit()
    {
        Rect available = SystemParameters.WorkArea;
        var handle = new WindowInteropHelper(this).Handle;
        var source = HwndSource.FromHwnd(handle);
        var monitor = new MonitorInformation { Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MonitorInformation)) };
        if (source != null && source.CompositionTarget != null && GetMonitorInfo(MonitorFromWindow(handle, 2), ref monitor))
        {
            var inDips = source.CompositionTarget.TransformFromDevice;
            var size = inDips.Transform(new Vector(monitor.Work.Right - monitor.Work.Left, monitor.Work.Bottom - monitor.Work.Top));
            available = new Rect(0, 0, size.X, size.Y);
        }
        double scale = Math.Min(1, Math.Min((available.Width - 16) / 382, (available.Height - 16) / 369));
        return scale < 1 ? (Transform)new ScaleTransform(Math.Max(0.1, scale), Math.Max(0.1, scale)) : Transform.Identity;
    }
}
