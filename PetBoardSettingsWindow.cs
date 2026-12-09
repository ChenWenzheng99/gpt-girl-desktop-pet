using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

internal sealed class PetBoardSettingsWindow : PetDialog
{
    private readonly PetBoardView preview = new PetBoardView();
    private readonly TextBox textColor;
    private readonly TextBox plateColor;
    internal BoardPreferences Draft { get; private set; }

    internal PetBoardSettingsWindow(BoardPreferences preferences) : base("举牌设置", 739, 685)
    {
        MinWidth = 705;
        MinHeight = 490;
        Draft = preferences.Copy();
        var root = new DockPanel { Margin = new Thickness(20, 17, 20, 16) };
        Content = root;
        AddDocked(root, Label("举牌设置", 23, true), Dock.Top);
        AddDocked(root, Footer("确定", () =>
        {
            if (!BoardPreferences.IsColor(textColor.Text.Trim()) || !BoardPreferences.IsColor(plateColor.Text.Trim()))
            {
                MessageBox.Show(this, UiText.T("颜色请输入 #RRGGBB 格式，例如 #E8D5FF。"), Title);
                return;
            }
            DialogResult = true;
        }), Dock.Bottom);

        var columns = new Grid { Margin = new Thickness(0, 11, 0, 7) };
        columns.ColumnDefinitions.Add(new ColumnDefinition());
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(261) });
        root.Children.Add(columns);

        var options = new StackPanel { Margin = new Thickness(0, 0, 12, 4) };
        columns.Children.Add(new ScrollViewer
        {
            Content = options, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        });
        Range(options, "展示时长", 1, 60, Draft.Seconds, UiText.T(" 秒"), value => Draft.Seconds = value);
        Section(options, "显示内容与格式");
        foreach (BoardField field in BoardPreferences.Fields)
        {
            int i = (int)field;
            var row = OptionRow();
            var check = new CheckBox { Content = UiText.T(BoardPreferences.FieldLabels[i]), IsChecked = Draft.Visible[i], VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(check);
            var format = MakeChoice(BoardPreferences.Options[i], Draft.Formats[i], BoardPreferences.FieldLabels[i] + "格式");
            format.IsEnabled = Draft.Visible[i];
            format.SelectionChanged += (_, __) => { Draft.Formats[i] = Math.Max(0, format.SelectedIndex); Refresh(); };
            RoutedEventHandler setVisible = (_, __) =>
            {
                Draft.Visible[i] = check.IsChecked == true;
                format.IsEnabled = Draft.Visible[i];
                Refresh();
            };
            check.Checked += setVisible;
            check.Unchecked += setVisible;
            PutValue(row, format);
            options.Children.Add(row);
        }
        Section(options, "字体与牌面");
        var fonts = Fonts.SystemFontFamilies.Select(font => font.Source).Concat(new[] { Draft.Font })
            .Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy(font => font, StringComparer.CurrentCultureIgnoreCase).ToArray();
        var fontFamily = MakeChoice(fonts, Array.IndexOf(fonts, Draft.Font), "字体");
        fontFamily.SelectionChanged += (_, __) => { Draft.Font = (string)fontFamily.SelectedItem; Refresh(); };
        Labeled(options, "字体", fontFamily);
        Range(options, "字号", 10, 19, Draft.FontSize, "", value => { Draft.FontSize = value; Refresh(); });
        textColor = ColorRow(options, "文字颜色", Draft.TextColor, value => { Draft.TextColor = value; Refresh(); });
        Range(options, "文字不透明度", 0, 100, Draft.TextOpacity, "%", value => { Draft.TextOpacity = value; Refresh(); });
        var shape = MakeChoice(BoardPreferences.Shapes, Draft.Shape, "牌子形状");
        shape.SelectionChanged += (_, __) => { Draft.Shape = Math.Max(0, shape.SelectedIndex); Refresh(); };
        Labeled(options, "牌子形状", shape);
        var pattern = MakeChoice(BoardPreferences.Patterns, Draft.Pattern, "牌面花样");
        pattern.SelectionChanged += (_, __) => { Draft.Pattern = Math.Max(0, pattern.SelectedIndex); Refresh(); };
        Labeled(options, "牌面花样", pattern);
        plateColor = ColorRow(options, "牌面颜色", Draft.PlateColor, value => { Draft.PlateColor = value; Refresh(); });
        Range(options, "牌面不透明度", 0, 100, Draft.PlateOpacity, "%", value => { Draft.PlateOpacity = value; Refresh(); });

        var previewArea = new StackPanel { Margin = new Thickness(10, 0, 0, 0) };
        previewArea.Children.Add(Label("牌面预览", 16, true));
        preview.VerticalAlignment = VerticalAlignment.Top;
        preview.Margin = new Thickness(0, 12, 0, 0);
        previewArea.Children.Add(preview);
        Grid.SetColumn(previewArea, 1);
        columns.Children.Add(previewArea);
        Refresh();
    }

    private void Refresh()
    {
        preview.Apply(Draft);
        preview.Update(DateTime.Now, BoardReadings.Example());
    }

    private static void Section(Panel panel, string label)
    {
        panel.Children.Add(new Border { Height = 1, Background = Rule, Margin = new Thickness(0, 9, 0, 9) });
        panel.Children.Add(Label(label, 16, true));
    }

    private static Grid OptionRow()
    {
        var row = new Grid { Margin = new Thickness(0, 5, 0, 0), MinHeight = 26 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(105) });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        return row;
    }

    private static void PutValue(Grid row, UIElement value)
    {
        Grid.SetColumn(value, 1);
        row.Children.Add(value);
    }

    private static void Labeled(Panel container, string label, UIElement value)
    {
        var row = OptionRow();
        var caption = Label(label, 13, false);
        caption.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(caption);
        PutValue(row, value);
        container.Children.Add(row);
    }

    private static ComboBox MakeChoice(string[] items, int selected, string label)
    {
        var box = new ComboBox { ItemsSource = items.Select(UiText.T).ToArray(), SelectedIndex = selected, MinHeight = 25 };
        AutomationProperties.SetName(box, UiText.T(label));
        return box;
    }

    private static void Range(Panel parent, string title, int minimum, int maximum, int current, string unit, Action<int> change)
    {
        var content = new DockPanel();
        var label = Label(current + unit, 13, false);
        label.TextAlignment = TextAlignment.Right;
        label.Width = 48;
        label.VerticalAlignment = VerticalAlignment.Center;
        AddDocked(content, label, Dock.Right);
        var control = new Slider
        {
            Minimum = minimum, Maximum = maximum, Value = current, TickFrequency = 1, IsSnapToTickEnabled = true,
            VerticalAlignment = VerticalAlignment.Center, SmallChange = 1, LargeChange = 5
        };
        AutomationProperties.SetName(control, UiText.T(title));
        control.ValueChanged += (_, e) => { int value = (int)e.NewValue; label.Text = value + unit; change(value); };
        content.Children.Add(control);
        Labeled(parent, title, content);
    }

    private TextBox ColorRow(Panel parent, string title, string initial, Action<string> change)
    {
        var controls = new DockPanel();
        var text = new TextBox { Text = initial, Padding = new Thickness(6, 3, 6, 3), BorderBrush = Rule, MaxLength = 7 };
        AutomationProperties.SetName(text, UiText.T(title));
        var pick = ActionButton("选色", () =>
        {
            using (var dialog = new Forms.ColorDialog { FullOpen = true })
            {
                if (BoardPreferences.IsColor(text.Text))
                    dialog.Color = System.Drawing.ColorTranslator.FromHtml(text.Text);
                var owner = new NativeOwner(new WindowInteropHelper(this).Handle);
                if (dialog.ShowDialog(owner) == Forms.DialogResult.OK)
                    text.Text = string.Format("#{0:X2}{1:X2}{2:X2}", dialog.Color.R, dialog.Color.G, dialog.Color.B);
            }
        });
        pick.Margin = new Thickness(6, 0, 0, 0);
        AddDocked(controls, pick, Dock.Right);
        controls.Children.Add(text);
        text.TextChanged += (_, __) =>
        {
            string value = text.Text.Trim();
            bool valid = BoardPreferences.IsColor(value);
            text.BorderBrush = valid ? Rule : ErrorColor;
            if (valid) change(value);
        };
        Labeled(parent, title, controls);
        return text;
    }

    private sealed class NativeOwner : Forms.IWin32Window
    {
        public IntPtr Handle { get; private set; }
        internal NativeOwner(IntPtr handle) { Handle = handle; }
    }
}
