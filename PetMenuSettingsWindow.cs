using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

internal sealed class PetMenuSettingsWindow : PetDialog
{
    private readonly IList<MenuEntry> entries;
    private readonly Border preview;
    private readonly ComboBox item, itemShape;
    private readonly StackPanel fanOptions;
    private ImageSource previewPet;
    private int previewPage;
    private bool updating;
    internal MenuPreferences Draft { get; private set; }

    internal PetMenuSettingsWindow(MenuPreferences draft, IList<MenuEntry> entries) : base("菜单风格", 600, 640)
    {
        this.entries = entries;
        Draft = draft.Copy();
        MinWidth = 535;
        MinHeight = 505;
        var root = new DockPanel { Margin = new Thickness(22, 17, 22, 15) };
        Content = root;
        AddDocked(root, Label("菜单风格", 24, true), Dock.Top);
        AddDocked(root, Footer("应用更改", () => DialogResult = true), Dock.Bottom);

        var body = new StackPanel { Margin = new Thickness(0, 11, 0, 10) };
        root.Children.Add(new ScrollViewer
        {
            Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        });
        var layout = AddChoice(body, "菜单布局", new[] { "紧凑列表", "扇形", "双列卡片" }, (int)Draft.Layout);
        var tone = AddChoice(body, "配色主题", new[] { "紫晶暮色", "月光瓷白", "青玉薄荷", "樱花奶霜", "深海极光" }, (int)Draft.Tone);
        fanOptions = new StackPanel();
        body.Children.Add(fanOptions);
        var shape = AddChoice(fanOptions, "默认形状", new[] { "圆球", "扇叶" }, (int)Draft.FanShape);
        var side = AddChoice(fanOptions, "展开方向", new[] { "自动选择", "左侧", "右侧" }, (int)Draft.Side);
        AddSizeSlider(fanOptions);
        item = AddChoice(fanOptions, "单项菜单", entries.Select(entry => entry.Label), entries.Count == 0 ? -1 : 0, false);
        itemShape = AddChoice(fanOptions, "单项形状", new[] { "跟随默认", "圆球", "扇叶" }, 0);
        var hint = Label("可为任意菜单项单独选择形状。", 12, false);
        hint.Foreground = Muted;
        hint.Margin = new Thickness(140, 0, 0, 4);
        fanOptions.Children.Add(hint);
        var title = Label("预览", 15, true);
        title.Margin = new Thickness(0, 9, 0, 7);
        body.Children.Add(title);
        preview = new Border
        {
            Padding = new Thickness(8, 10, 8, 10), CornerRadius = new CornerRadius(13),
            BorderThickness = new Thickness(1)
        };
        body.Children.Add(preview);

        layout.SelectionChanged += (_, __) => { Draft.Layout = (MenuLayout)layout.SelectedIndex; previewPage = 0; RenderPreview(); };
        tone.SelectionChanged += (_, __) => { Draft.Tone = (MenuTone)tone.SelectedIndex; RenderPreview(); };
        shape.SelectionChanged += (_, __) => { Draft.FanShape = (FanItemShape)shape.SelectedIndex; RenderPreview(); };
        side.SelectionChanged += (_, __) => { Draft.Side = (FanSide)side.SelectedIndex; RenderPreview(); };
        item.SelectionChanged += (_, __) => { ReadItemSelection(); };
        itemShape.SelectionChanged += (_, __) =>
        {
            if (updating || item.SelectedIndex < 0) return;
            string key = entries[item.SelectedIndex].Key;
            if (itemShape.SelectedIndex == 0) Draft.Overrides.Remove(key);
            else Draft.Overrides[key] = (FanItemShape)(itemShape.SelectedIndex - 1);
            RenderPreview();
        };
        ReadItemSelection();
    }

    private void ReadItemSelection()
    {
        updating = true;
        bool selected = item.SelectedIndex >= 0;
        itemShape.IsEnabled = selected;
        FanItemShape shape;
        itemShape.SelectedIndex = selected && Draft.Overrides.TryGetValue(entries[item.SelectedIndex].Key, out shape)
            ? (int)shape + 1 : 0;
        updating = false;
        RenderPreview();
    }

    private void RenderPreview()
    {
        fanOptions.Visibility = Draft.Layout == MenuLayout.Fan ? Visibility.Visible : Visibility.Collapsed;
        MenuPalette palette = MenuPalette.Get(Draft.Tone);
        preview.Background = palette.Surface;
        preview.BorderBrush = palette.Edge;
        if (Draft.Layout == MenuLayout.List)
        {
            var rows = new StackPanel { Width = 225 };
            Style style = palette.ListStyle(null);
            foreach (var entry in entries.Take(5))
                rows.Children.Add(new Button { Content = entry.Label, Style = style, IsHitTestVisible = false, Focusable = false });
            preview.Child = rows;
        }
        else
        {
            Button unused;
            var examples = entries.Select(entry => new MenuEntry
            {
                Key = entry.Key, Label = entry.Label, Icon = entry.Icon, Shortcut = entry.Shortcut,
                CompactLabel = entry.CompactLabel
            }).ToArray();
            if (Draft.Layout == MenuLayout.Fan)
            {
                preview.Child = MakeFanPreview(examples);
            }
            else
            {
                preview.Child = PetMenuVisuals.MakeCardsPage(examples, Draft, previewPage, direction =>
                {
                    previewPage += direction;
                    RenderPreview();
                }, out unused);
            }
        }
    }

    private FrameworkElement MakeFanPreview(IList<MenuEntry> examples)
    {
        const double horizontal = 350, vertical = 175;
        var scene = new Canvas { Width = horizontal * 2, Height = vertical * 2 };
        if (previewPet == null) previewPet = PetWindow.LoadArt("standing");
        var pet = new Image { Source = previewPet, Width = 104, Height = 150, IsHitTestVisible = false };
        Canvas.SetLeft(pet, horizontal - pet.Width / 2);
        Canvas.SetTop(pet, vertical - pet.Height / 2);
        scene.Children.Add(pet);
        var room = new Rect(-horizontal + 6, -vertical + 6, horizontal * 2 - 12, vertical * 2 - 12);
        var plan = FanMenuPlan.Create(examples.Count, Draft, room, 54);
        Button first;
        FrameworkElement fan = PetMenuVisuals.MakeFan(examples, Draft, plan, out first);
        Canvas.SetLeft(fan, horizontal + plan.Bounds.Left);
        Canvas.SetTop(fan, vertical + plan.Bounds.Top);
        scene.Children.Add(fan);
        return new Viewbox { Child = scene, MaxHeight = 280, StretchDirection = StretchDirection.DownOnly };
    }

    private void AddSizeSlider(Panel owner)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var label = Label("按钮大小", 13, true);
        label.Width = 140;
        label.VerticalAlignment = VerticalAlignment.Center;
        AddDocked(row, label, Dock.Left);
        var value = new TextBlock
        {
            Text = Draft.FanSize.ToString(UiText.Culture), Width = 31, Foreground = Ink,
            TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center
        };
        AddDocked(row, value, Dock.Right);
        var size = new Slider
        {
            Minimum = MenuPreferences.MinimumFanSize, Maximum = MenuPreferences.MaximumFanSize,
            Value = Draft.FanSize, TickFrequency = 2, IsSnapToTickEnabled = true,
            MinHeight = 28, VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(size, UiText.T("按钮大小"));
        size.ValueChanged += (_, args) =>
        {
            Draft.FanSize = (int)args.NewValue;
            value.Text = Draft.FanSize.ToString(UiText.Culture);
            RenderPreview();
        };
        row.Children.Add(size);
        owner.Children.Add(row);
    }

    private static ComboBox AddChoice(Panel owner, string caption, IEnumerable<string> labels, int index, bool translate = true)
    {
        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var label = Label(caption, 13, true);
        label.Width = 140;
        label.VerticalAlignment = VerticalAlignment.Center;
        AddDocked(row, label, Dock.Left);
        var box = new ComboBox
        {
            ItemsSource = labels.Select(value => translate ? UiText.T(value) : value).ToArray(),
            SelectedIndex = index, MinHeight = 29, MaxDropDownHeight = 275
        };
        AutomationProperties.SetName(box, UiText.T(caption));
        row.Children.Add(box);
        owner.Children.Add(row);
        return box;
    }
}
