using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

internal sealed class PetSettingsWindow : PetDialog
{
    private readonly PetSettings draft;
    private readonly ObservableCollection<PetShortcut> shortcuts;
    private readonly ListBox shortcutList;
    private readonly Slider sizeSlider;
    private readonly Slider transparencySlider;

    internal PreparedPetUpdate PreparedUpdate { get; private set; }

    internal PetSettingsWindow(PetSettings settings, Action<PetSettings> preview, Action<PetSettings> save)
        : this(settings, preview, save, null)
    {
    }

    internal PetSettingsWindow(PetSettings settings, Action<PetSettings> preview, Action<PetSettings> save,
        Func<IList<PetShortcut>, IList<MenuEntry>> menuEntries)
        : base("桌宠设置", 670, 555)
    {
        MinWidth = 595;
        MinHeight = 510;
        draft = settings.Copy();
        shortcuts = new ObservableCollection<PetShortcut>(draft.Shortcuts);

        var root = new DockPanel { Margin = new Thickness(22, 19, 22, 18) };
        Content = root;
        var header = new DockPanel();
        AddDocked(header, ActionButton("软件更新", () =>
        {
            var update = new PetUpdateWindow(owner => SaveDraft(save, owner)) { Owner = this };
            if (update.ShowDialog() == true)
            {
                PreparedUpdate = update.PreparedUpdate;
                DialogResult = true;
            }
        }), Dock.Right);
        if (menuEntries != null)
            AddDocked(header, ActionButton("菜单风格", () =>
            {
                var styles = new PetMenuSettingsWindow(draft.Menu, menuEntries(shortcuts)) { Owner = this };
                if (styles.ShowDialog() == true)
                    draft.Menu = styles.Draft.Copy();
            }), Dock.Right);
        AddDocked(header, ActionButton("举牌设置", () =>
        {
            var boardSettings = new PetBoardSettingsWindow(draft.Board) { Owner = this };
            if (boardSettings.ShowDialog() == true)
                draft.Board = boardSettings.Draft.Copy();
        }), Dock.Right);
        header.Children.Add(Label("桌宠设置", 24, true));
        AddDocked(root, header, Dock.Top);
        AddDocked(root, Footer("保存", () =>
        {
            if (SaveDraft(save, this))
                DialogResult = true;
        }), Dock.Bottom);

        var body = new DockPanel { Margin = new Thickness(0, 15, 0, 8) };
        root.Children.Add(body);
        var appearance = new StackPanel();
        appearance.Children.Add(Label("外观", 16, true));
        var languageRow = new DockPanel { Margin = new Thickness(0, 7, 0, 2) };
        var languageLabel = Label("界面语言", 14, false);
        languageLabel.Width = 102;
        languageLabel.VerticalAlignment = VerticalAlignment.Center;
        AddDocked(languageRow, languageLabel, Dock.Left);
        var languages = new ComboBox
        {
            ItemsSource = new[] { "简体中文", "English" },
            SelectedIndex = draft.Language == UiText.English ? 1 : 0,
            HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 145
        };
        AutomationProperties.SetName(languages, UiText.T("界面语言"));
        languages.SelectionChanged += (_, __) => draft.Language = languages.SelectedIndex == 1 ? UiText.English : UiText.Chinese;
        languageRow.Children.Add(languages);
        appearance.Children.Add(languageRow);
        appearance.Children.Add(CreateClickExpressionRow());
        sizeSlider = AddSlider(appearance, "桌宠大小", PetSettings.MinimumSize, PetSettings.MaximumSize, draft.Size);
        transparencySlider = AddSlider(appearance, "透明度", 0, 100 - PetSettings.MinimumOpacity, 100 - draft.Opacity);
        sizeSlider.ValueChanged += (_, e) => { draft.Size = (int)e.NewValue; preview(draft); };
        transparencySlider.ValueChanged += (_, e) => { draft.Opacity = 100 - (int)e.NewValue; preview(draft); };
        AddDocked(body, appearance, Dock.Top);
        AddDocked(body, new Border { Height = 1, Background = Rule, Margin = new Thickness(0, 13, 0, 13) }, Dock.Top);

        var shortcutsHeader = Label("自定义快捷项", 16, true);
        AddDocked(body, shortcutsHeader, Dock.Top);
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 9, 0, 8) };
        toolbar.Children.Add(ActionButton("添加网址", () => EditShortcut(true, -1)));
        toolbar.Children.Add(ActionButton("添加应用", () => EditShortcut(false, -1)));
        var edit = ActionButton("编辑", EditSelected);
        var delete = ActionButton("删除", () =>
        {
            int index = shortcutList.SelectedIndex;
            if (index >= 0)
                shortcuts.RemoveAt(index);
        });
        var up = ActionButton("上移", () => MoveShortcut(-1));
        var down = ActionButton("下移", () => MoveShortcut(1));
        toolbar.Children.Add(edit);
        toolbar.Children.Add(delete);
        toolbar.Children.Add(up);
        toolbar.Children.Add(down);
        AddDocked(body, toolbar, Dock.Top);

        shortcutList = new ListBox
        {
            ItemTemplate = ShortcutRows.Settings, ItemsSource = shortcuts,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(6), Background = Brushes.White, BorderBrush = Rule,
            Foreground = Ink, BorderThickness = new Thickness(1)
        };
        AutomationProperties.SetName(shortcutList, UiText.T("自定义快捷项"));
        Action updateButtons = () =>
        {
            int i = shortcutList.SelectedIndex;
            edit.IsEnabled = delete.IsEnabled = i >= 0;
            up.IsEnabled = i > 0;
            down.IsEnabled = i >= 0 && i < shortcuts.Count - 1;
        };
        updateButtons();
        shortcutList.SelectionChanged += (_, __) => updateButtons();
        shortcutList.MouseDoubleClick += (_, __) => EditSelected();
        var listArea = new Grid();
        listArea.Children.Add(shortcutList);
        var empty = Label("通过上方按钮添加网址或 Windows 应用", 13, false);
        empty.Margin = new Thickness(12, 10, 12, 10);
        empty.Foreground = Muted;
        empty.IsHitTestVisible = false;
        empty.Visibility = shortcuts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        shortcuts.CollectionChanged += (_, __) =>
        {
            empty.Visibility = shortcuts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            updateButtons();
        };
        listArea.Children.Add(empty);
        body.Children.Add(listArea);
    }

    private bool SaveDraft(Action<PetSettings> save, Window owner)
    {
        draft.Shortcuts.Clear();
        draft.Shortcuts.AddRange(shortcuts);
        try
        {
            save(draft);
            return true;
        }
        catch (Exception error)
        {
            MessageBox.Show(owner, UiText.T("保存设置失败。\n") + error.Message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    private DockPanel CreateClickExpressionRow()
    {
        var row = new DockPanel { Margin = new Thickness(0, 4, 0, 2) };
        var label = Label("单击表情", 14, false);
        label.Width = 102;
        label.VerticalAlignment = VerticalAlignment.Center;
        AddDocked(row, label, Dock.Left);
        var choices = new ComboBox
        {
            ItemsSource = new[] { UiText.T("傻子龙"), UiText.T("呆呆流口水") },
            SelectedIndex = (int)draft.Menu.Expression, MinWidth = 145,
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(choices, UiText.T("单击表情"));
        AddDocked(row, choices, Dock.Left);
        var thumbnail = new Image
        {
            Width = 51, Height = 32, Margin = new Thickness(10, 0, 0, 0),
            Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left
        };
        Action update = () =>
        {
            string frame = PetWindow.ClickExpressionArt(draft.Menu.Expression) + "-" + PetWindow.ClickExpressionFrames;
            var face = new CroppedBitmap(PetWindow.LoadArt(frame), new Int32Rect(94, 159, 184, 123));
            face.Freeze();
            thumbnail.Source = face;
        };
        choices.SelectionChanged += (_, __) =>
        {
            if (choices.SelectedIndex < 0) return;
            draft.Menu.Expression = (ClickExpression)choices.SelectedIndex;
            update();
        };
        row.Children.Add(thumbnail);
        update();
        return row;
    }

    private void MoveShortcut(int direction)
    {
        int from = shortcutList.SelectedIndex;
        int to = from + direction;
        if (from < 0 || to < 0 || to >= shortcuts.Count)
            return;
        PetShortcut item = shortcuts[from];
        shortcuts.Move(from, to);
        shortcutList.SelectedItem = item;
        shortcutList.ScrollIntoView(item);
    }

    private void EditSelected()
    {
        int i = shortcutList.SelectedIndex;
        if (i >= 0)
            EditShortcut(shortcuts[i].Kind == ShortcutKind.Website, i);
    }

    private void EditShortcut(bool website, int index)
    {
        var editor = new ShortcutEditor(website, index < 0 ? null : shortcuts[index]) { Owner = this };
        if (editor.ShowDialog() != true)
            return;
        if (index < 0)
        {
            shortcuts.Add(editor.Result);
            shortcutList.SelectedIndex = shortcuts.Count - 1;
        }
        else
        {
            shortcuts[index] = editor.Result;
            shortcutList.SelectedIndex = index;
        }
    }

    private static Slider AddSlider(Panel parent, string title, int minimum, int maximum, int initial)
    {
        var row = new DockPanel { Margin = new Thickness(0, 8, 0, 3) };
        var name = Label(title, 14, false);
        name.Width = 102;
        name.VerticalAlignment = VerticalAlignment.Center;
        AddDocked(row, name, Dock.Left);
        var value = Label(initial + "%", 14, true);
        value.Width = 52;
        value.TextAlignment = TextAlignment.Right;
        value.VerticalAlignment = VerticalAlignment.Center;
        AddDocked(row, value, Dock.Right);
        var slider = new Slider
        {
            Minimum = minimum, Maximum = maximum, Value = initial, TickFrequency = 1,
            IsSnapToTickEnabled = true, SmallChange = 1, LargeChange = 10,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0)
        };
        AutomationProperties.SetName(slider, UiText.T(title));
        slider.ValueChanged += (_, e) => value.Text = (int)e.NewValue + "%";
        row.Children.Add(slider);
        parent.Children.Add(row);
        return slider;
    }
}

internal sealed class ShortcutEditor : PetDialog
{
    private readonly bool website;
    private readonly TextBox name;
    private readonly TextBox target;
    private readonly TextBlock validation;
    private PetShortcut selectedApp;
    internal PetShortcut Result { get; private set; }

    internal ShortcutEditor(bool website, PetShortcut previous)
        : base(website ? "网址快捷项" : "Windows 应用快捷项", 510, website ? 305 : 350)
    {
        this.website = website;
        ResizeMode = ResizeMode.NoResize;
        var root = new DockPanel { Margin = new Thickness(22, 18, 22, 16) };
        Content = root;
        AddDocked(root, Label(previous == null ? (website ? "添加网址" : "添加 Windows 应用") : "编辑快捷项", 21, true), Dock.Top);
        AddDocked(root, Footer("确定", Accept), Dock.Bottom);
        var fields = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
        root.Children.Add(fields);
        name = AddTextBox(fields, "菜单名称", previous == null ? "" : previous.Name);
        target = AddTextBox(fields, website ? "网址" : "应用路径或已安装应用", previous == null ? "" : previous.Target);
        if (previous != null && previous.Kind == ShortcutKind.InstalledApp)
            UseAppChoice(previous);
        if (!website)
        {
            var options = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 9, 0, 0) };
            options.Children.Add(ActionButton("选择已安装应用", PickInstalled));
            options.Children.Add(ActionButton("浏览文件", PickFile));
            fields.Children.Add(options);
        }
        validation = Label("", 13, false);
        validation.Foreground = ErrorColor;
        validation.Margin = new Thickness(0, 7, 0, 0);
        fields.Children.Add(validation);
        Loaded += (_, __) => name.Focus();
    }

    private void Accept()
    {
        string label = name.Text.Trim();
        if (label.Length == 0)
        {
            validation.Text = UiText.T("请输入菜单上显示的名称。");
            name.Focus();
            return;
        }
        if (website)
        {
            string address;
            if (!PetShortcut.TryWebsite(target.Text, out address))
            {
                validation.Text = UiText.T("请输入有效的网页地址，例如 https://example.com。");
                target.Focus();
                return;
            }
            Result = new PetShortcut(label, ShortcutKind.Website, address);
        }
        else if (selectedApp != null)
        {
            Result = new PetShortcut(label, selectedApp.Kind, selectedApp.Target);
        }
        else
        {
            string path = Environment.ExpandEnvironmentVariables(target.Text.Trim().Trim('"'));
            if (!PetShortcut.IsProgramPath(path) || !File.Exists(path))
            {
                validation.Text = UiText.T("请选择已安装的应用，或现有的程序文件和快捷方式。");
                target.Focus();
                return;
            }
            Result = new PetShortcut(label, ShortcutKind.File, Path.GetFullPath(path));
        }
        DialogResult = true;
    }

    private void UseAppChoice(PetShortcut app)
    {
        selectedApp = app;
        target.Text = app.Name;
        target.IsReadOnly = true;
        if (string.IsNullOrWhiteSpace(name.Text))
            name.Text = app.Name;
    }

    private void PickInstalled()
    {
        try
        {
            var picker = new InstalledAppPicker { Owner = this };
            if (picker.ShowDialog() == true && picker.Selected != null)
                UseAppChoice(picker.Selected);
        }
        catch (Exception error)
        {
            validation.Text = UiText.T("应用列表暂时不可用。你可以从文件选择应用。");
            validation.ToolTip = error.Message;
        }
    }

    private void PickFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = UiText.T("选择 Windows 应用"), CheckFileExists = true,
            Filter = UiText.T("Windows 程序和快捷方式") + " (*.exe;*.lnk;*.appref-ms;*.msc)|*.exe;*.lnk;*.appref-ms;*.msc"
        };
        if (dialog.ShowDialog(this) != true)
            return;
        selectedApp = null;
        target.IsReadOnly = false;
        target.Text = dialog.FileName;
        if (string.IsNullOrWhiteSpace(name.Text))
            name.Text = Path.GetFileNameWithoutExtension(dialog.FileName);
    }
}

internal sealed class InstalledAppPicker : PetDialog
{
    internal PetShortcut Selected { get; private set; }

    internal InstalledAppPicker() : base("选择已安装应用", 450, 535)
    {
        var root = new DockPanel { Margin = new Thickness(19) };
        Content = root;
        AddDocked(root, Label("选择已安装应用", 20, true), Dock.Top);
        var searchArea = new StackPanel { Margin = new Thickness(0, 8, 0, 8) };
        var search = AddTextBox(searchArea, "搜索名称", "");
        AddDocked(root, searchArea, Dock.Top);
        ICollectionView entries = CollectionViewSource.GetDefaultView(DesktopLauncher.InstalledApps());
        var list = new ListBox { ItemsSource = entries, DisplayMemberPath = "Name", Foreground = Ink, BorderBrush = Rule };
        AutomationProperties.SetName(list, UiText.T("Windows 已安装应用"));
        Action accept = () =>
        {
            Selected = list.SelectedItem as PetShortcut;
            if (Selected != null)
                DialogResult = true;
        };
        AddDocked(root, Footer("选择", accept), Dock.Bottom);
        root.Children.Add(list);
        search.TextChanged += (_, __) =>
        {
            string query = search.Text.Trim();
            entries.Filter = entry => ((PetShortcut)entry).Name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0;
            if (!list.Items.IsEmpty)
                list.SelectedIndex = 0;
        };
        list.MouseDoubleClick += (_, __) => accept();
        if (!list.Items.IsEmpty)
            list.SelectedIndex = 0;
        Loaded += (_, __) => search.Focus();
    }
}

internal abstract class PetDialog : Window
{
    protected static readonly Brush Ink = BrushFor("#2B223D");
    protected static readonly Brush Muted = BrushFor("#5F5273");
    protected static readonly Brush Rule = BrushFor("#D7CBE8");
    protected static readonly Brush ErrorColor = BrushFor("#A03156");
    private static readonly Brush Accent = BrushFor("#5C4280");

    protected PetDialog(string title, int width, int height)
    {
        Title = UiText.T(title);
        Width = width;
        Height = height;
        Background = BrushFor("#F6F1FB");
        Foreground = Ink;
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
        FontSize = 14;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
    }

    protected static void AddDocked(DockPanel panel, UIElement child, Dock edge)
    {
        DockPanel.SetDock(child, edge);
        panel.Children.Add(child);
    }

    protected static TextBlock Label(string text, double fontSize, bool strong)
    {
        return new TextBlock
        {
            Text = UiText.T(text), FontSize = fontSize, Foreground = Ink, TextWrapping = TextWrapping.Wrap,
            FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal
        };
    }

    protected static TextBox AddTextBox(Panel parent, string title, string content)
    {
        var label = Label(title, 13, true);
        label.Margin = new Thickness(0, 5, 0, 4);
        parent.Children.Add(label);
        var box = new TextBox
        {
            Text = content, FontSize = 14, Padding = new Thickness(7, 5, 7, 5),
            BorderBrush = Rule, Background = Brushes.White, Foreground = Ink
        };
        AutomationProperties.SetName(box, UiText.T(title));
        parent.Children.Add(box);
        return box;
    }

    protected static Button ActionButton(string caption, Action action)
    {
        var button = new Button
        {
            Content = UiText.T(caption), Foreground = Ink, BorderBrush = Rule, Background = Brushes.White,
            Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0), MinHeight = 31
        };
        button.Click += (_, __) => action();
        return button;
    }

    protected StackPanel Footer(string acceptText, Action accept)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 7, 0, 0)
        };
        var cancel = ActionButton("取消", () => DialogResult = false);
        cancel.IsCancel = true;
        row.Children.Add(cancel);
        var confirm = ActionButton(acceptText, accept);
        confirm.IsDefault = true;
        confirm.Foreground = Brushes.White;
        confirm.Background = Accent;
        confirm.BorderBrush = Accent;
        confirm.Margin = new Thickness(0);
        row.Children.Add(confirm);
        return row;
    }

    private static SolidColorBrush BrushFor(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
