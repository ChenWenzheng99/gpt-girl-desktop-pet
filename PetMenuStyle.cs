using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Xml.Linq;

internal enum MenuLayout { List, Fan, Cards }
internal enum MenuTone { Amethyst, Moonlight, Jade, Rose, Midnight }
internal enum FanItemShape { Orb, Leaf }
internal enum FanSide { Automatic, Left, Right }
internal enum ClickExpression { SillyDragon, Drooling }

internal sealed class MenuPreferences
{
    internal MenuLayout Layout;
    internal MenuTone Tone;
    internal FanItemShape FanShape;
    internal FanSide Side;
    internal ClickExpression Expression;
    internal const int MinimumFanSize = 30;
    internal const int MaximumFanSize = 76;
    internal int FanSize = 52;
    internal readonly Dictionary<string, FanItemShape> Overrides = new Dictionary<string, FanItemShape>(StringComparer.Ordinal);

    internal MenuPreferences Copy()
    {
        return FromXml(ToXml());
    }

    internal XElement ToXml()
    {
        return new XElement("menu", new XAttribute("layout", Layout), new XAttribute("tone", Tone),
            new XAttribute("shape", FanShape), new XAttribute("side", Side), new XAttribute("size", FanSize),
            new XAttribute("expression", Expression),
            Overrides.OrderBy(item => item.Key, StringComparer.Ordinal)
                .Select(item => new XElement("item", new XAttribute("key", item.Key), new XAttribute("shape", item.Value))));
    }

    internal static MenuPreferences FromXml(XElement xml)
    {
        var result = new MenuPreferences();
        if (xml == null) return result;
        TryOption((string)xml.Attribute("layout"), out result.Layout);
        TryOption((string)xml.Attribute("tone"), out result.Tone);
        TryOption((string)xml.Attribute("shape"), out result.FanShape);
        TryOption((string)xml.Attribute("side"), out result.Side);
        TryOption((string)xml.Attribute("expression"), out result.Expression);
        int size;
        if (int.TryParse((string)xml.Attribute("size"), NumberStyles.Integer, CultureInfo.InvariantCulture, out size))
            result.FanSize = Math.Max(MinimumFanSize, Math.Min(MaximumFanSize, size));
        foreach (var item in xml.Elements("item"))
        {
            string key = (string)item.Attribute("key");
            FanItemShape shape;
            if (!string.IsNullOrWhiteSpace(key) && TryOption((string)item.Attribute("shape"), out shape))
                result.Overrides[key] = shape;
        }
        return result;
    }

    private static bool TryOption<T>(string value, out T option) where T : struct
    {
        if (Enum.TryParse(value, out option) && Enum.IsDefined(typeof(T), option)) return true;
        option = default(T);
        return false;
    }

    internal FanItemShape Shape(string key)
    {
        FanItemShape shape;
        return Overrides.TryGetValue(key, out shape) ? shape : FanShape;
    }
}

internal sealed class MenuEntry
{
    internal string Key, Label, Icon, CompactLabel;
    internal PetShortcut Shortcut;
    internal Action Activate;
}

internal sealed class MenuPalette
{
    internal readonly Brush Surface, Tile, Alternate, Hover, Pressed, Ink, Accent, Edge;

    private MenuPalette(string surface, string tile, string alternate, string hover, string pressed, string ink, string accent, string edge)
    {
        Surface = Paint(surface); Tile = Paint(tile); Alternate = Paint(alternate); Hover = Paint(hover);
        Pressed = Paint(pressed); Ink = Paint(ink); Accent = Paint(accent); Edge = Paint(edge);
    }

    private static readonly MenuPalette[] Palettes =
    {
        new MenuPalette("#30233F", "#423051", "#4C365D", "#66457B", "#76528E", "#FFF4FF", "#F2C6FF", "#9E73B3"),
        new MenuPalette("#F4F5FF", "#FFFFFF", "#E9EDFF", "#DCE4FF", "#CBD6FA", "#252D52", "#4454A7", "#B9C4EC"),
        new MenuPalette("#EAF5EC", "#F7FFF8", "#DDF0E4", "#CCE9DA", "#B4DECA", "#183E33", "#1C634F", "#99C6B1"),
        new MenuPalette("#FFF0EE", "#FFF9F6", "#FFE3E4", "#FFD5D8", "#F5BAC5", "#522638", "#9B3C60", "#DFA4B2"),
        new MenuPalette("#16263A", "#243C56", "#284865", "#345D7F", "#3A6E94", "#EFF8FF", "#A1E8F7", "#5987A6")
    };

    internal static MenuPalette Get(MenuTone tone) { return Palettes[(int)tone]; }

    private static Brush Paint(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    internal Style ListStyle(Style basis)
    {
        var style = basis == null ? new Style(typeof(Button)) : new Style(typeof(Button), basis);
        style.Setters.Add(new Setter(Control.ForegroundProperty, Ink));
        style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(12, 6, 12, 6)));
        var row = new FrameworkElementFactory(typeof(Border), "Row");
        row.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
        row.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        row.SetBinding(Border.PaddingProperty, new Binding("Padding") { RelativeSource = RelativeSource.TemplatedParent });
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        row.AppendChild(content);
        var template = new ControlTemplate(typeof(Button)) { VisualTree = row };
        foreach (var property in new[] { UIElement.IsMouseOverProperty, UIElement.IsKeyboardFocusedProperty, ButtonBase.IsPressedProperty })
        {
            var trigger = new Trigger { Property = property, Value = true };
            trigger.Setters.Add(new Setter(Border.BackgroundProperty, property == ButtonBase.IsPressedProperty ? Pressed : Hover, "Row"));
            template.Triggers.Add(trigger);
        }
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        return style;
    }
}

internal static class PetMenuVisuals
{
    internal const int CardsPageSize = 8;

    private static readonly ControlTemplate BareButton = new ControlTemplate(typeof(Button))
    {
        VisualTree = new FrameworkElementFactory(typeof(ContentPresenter))
    };

    internal static FrameworkElement MakeFan(IList<MenuEntry> entries, MenuPreferences prefs, FanMenuPlan plan,
        out Button first)
    {
        MenuPalette palette = MenuPalette.Get(prefs.Tone);
        var canvas = new Canvas { Width = plan.Bounds.Width, Height = plan.Bounds.Height };
        first = null;
        double diameter = plan.Diameter;
        double padding = Math.Min(1, diameter * 0.1);
        for (int i = 0; i < entries.Count; i++)
        {
            MenuEntry entry = entries[i];
            FanSlot slot = plan.Slots[i];
            Point center = slot.Center;
            double radius = diameter / 2;
            Geometry shape = prefs.Shape(entry.Key) == FanItemShape.Orb
                ? (Geometry)new EllipseGeometry(center, radius, radius)
                : Leaf(slot, diameter);
            Rect bounds = shape.Bounds;
            shape.Transform = new TranslateTransform(padding - bounds.X, padding - bounds.Y);
            shape.Freeze();
            Button button = Tile(entry, palette, i % 2 == 1, shape, bounds.Width + 2 * padding,
                bounds.Height + 2 * padding, new Point(center.X - bounds.X + padding, center.Y - bounds.Y + padding),
                diameter);
            Canvas.SetLeft(button, bounds.X - plan.Bounds.X - padding);
            Canvas.SetTop(button, bounds.Y - plan.Bounds.Y - padding);
            canvas.Children.Add(button);
            if (first == null) first = button;
        }
        return canvas;
    }

    internal static FrameworkElement MakeCardsPage(IList<MenuEntry> entries, MenuPreferences prefs, int page,
        Action<int> changePage, out Button first, Action openSettings = null)
    {
        var palette = MenuPalette.Get(prefs.Tone);
        int pages = Math.Max(1, (entries.Count + CardsPageSize - 1) / CardsPageSize);
        page = Math.Max(0, Math.Min(pages - 1, page));
        var items = entries.Skip(page * CardsPageSize).Take(CardsPageSize).ToArray();
        var panel = new StackPanel();
        var grid = new UniformGrid { Columns = 2, Width = 364 };
        panel.Children.Add(grid);
        first = null;
        for (int i = 0; i < items.Length; i++)
        {
            Button button = Tile(items[i], palette, i % 2 == 1, null, 174, 71, new Point(87, 35));
            button.Margin = new Thickness(4, 3, 4, 3);
            grid.Children.Add(button);
            if (first == null) first = button;
        }
        if (pages > 1 || openSettings != null)
        {
            var footer = new Grid
            {
                Width = 218, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 7, 0, 3)
            };
            if (pages > 1)
            {
                var pager = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                pager.Children.Add(PageButton("‹", "上一页", page > 0, () => changePage(-1), palette));
                pager.Children.Add(new TextBlock
                {
                    Text = string.Format(CultureInfo.InvariantCulture, "{0} / {1}", page + 1, pages),
                    Foreground = palette.Ink, Background = palette.Surface, Padding = new Thickness(9, 5, 9, 5),
                    VerticalAlignment = VerticalAlignment.Center
                });
                pager.Children.Add(PageButton("›", "下一页", page + 1 < pages, () => changePage(1), palette));
                footer.Children.Add(pager);
            }
            if (openSettings != null)
            {
                var settings = PageButton("\uE713", "桌宠设置", true, openSettings, palette);
                settings.FontFamily = new FontFamily("Segoe MDL2 Assets");
                settings.FontSize = 15;
                settings.HorizontalAlignment = HorizontalAlignment.Right;
                footer.Children.Add(settings);
            }
            panel.Children.Add(footer);
        }
        return panel;
    }

    private static Button PageButton(string glyph, string label, bool enabled, Action change, MenuPalette palette)
    {
        var button = new Button
        {
            Width = 35, Height = 30, Margin = new Thickness(3, 0, 3, 0), Style = palette.ListStyle(null),
            Content = glyph, Background = palette.Surface, BorderBrush = palette.Edge,
            IsEnabled = enabled, Opacity = enabled ? 1 : 0.4, FontSize = 19, Cursor = Cursors.Hand,
            Padding = new Thickness(11, 0, 0, 2), ToolTip = UiText.T(label)
        };
        AutomationProperties.SetName(button, UiText.T(label));
        button.Click += (_, __) => change();
        return button;
    }

    private static Geometry Leaf(FanSlot slot, double diameter)
    {
        double outer = slot.Radius + diameter / 2;
        double inner = slot.Radius - diameter / 2;
        // Offset both edges of neighboring sectors by half the gap, at both radii.
        double halfGap = FanMenuPlan.Gap(diameter) / 2;
        double outerSweep = slot.HalfSweep - Math.Asin(halfGap / outer);
        double innerSweep = Math.Max(0, slot.HalfSweep - Math.Asin(Math.Min(1, halfGap / inner)));
        var outline = new StreamGeometry();
        using (var path = outline.Open())
        {
            path.BeginFigure(Polar(slot.Angle - outerSweep, outer), true, true);
            path.ArcTo(Polar(slot.Angle + outerSweep, outer), new Size(outer, outer), 0, false, SweepDirection.Clockwise, true, false);
            path.LineTo(Polar(slot.Angle + innerSweep, inner), true, false);
            path.ArcTo(Polar(slot.Angle - innerSweep, inner), new Size(inner, inner), 0, false, SweepDirection.Counterclockwise, true, false);
        }
        return outline;
    }

    private static Point Polar(double angle, double radius)
    {
        return new Point(radius * Math.Cos(angle), radius * Math.Sin(angle));
    }

    private static Button Tile(MenuEntry item, MenuPalette palette, bool alternate, Geometry geometry,
        double width, double height, Point center, double diameter = 0)
    {
        var button = new Button
        {
            Width = width, Height = height, Template = BareButton, Cursor = Cursors.Hand,
            ToolTip = item.Label
        };
        AutomationProperties.SetName(button, item.Label);
        var tile = new Canvas { Width = width, Height = height };
        Shape area;
        if (geometry == null)
            area = new Rectangle { Width = width, Height = height, RadiusX = 13, RadiusY = 13 };
        else
            area = new Path { Data = geometry, Stretch = Stretch.None };
        area.StrokeThickness = geometry == null ? 1.1 : Math.Min(1.1, diameter * 0.08);
        var interaction = new Style(typeof(Shape));
        interaction.Setters.Add(new Setter(Shape.FillProperty, alternate ? palette.Alternate : palette.Tile));
        interaction.Setters.Add(new Setter(Shape.StrokeProperty, palette.Edge));
        foreach (string property in new[] { "IsMouseOver", "IsKeyboardFocused", "IsPressed" })
        {
            var trigger = new DataTrigger { Binding = new Binding(property) { Source = button }, Value = true };
            trigger.Setters.Add(new Setter(Shape.FillProperty, property == "IsPressed" ? palette.Pressed : palette.Hover));
            trigger.Setters.Add(new Setter(Shape.StrokeProperty, palette.Accent));
            interaction.Triggers.Add(trigger);
        }
        area.Style = interaction;
        tile.Children.Add(area);

        bool showText = geometry == null || diameter >= 33;
        double labelWidth = geometry == null ? width - 20 : diameter * 0.82;
        double iconSize = geometry == null ? 18 : Math.Min(18, diameter * (showText ? 0.27 : 0.48));
        double textSize = geometry == null ? 13 : Math.Min(12, Math.Max(8.5, diameter * 0.188));
        double lineHeight = textSize * 1.18;
        double labelHeight = geometry == null ? 55 : iconSize + (showText ? 2 * lineHeight + 1 : 0);
        var label = new Grid { Width = labelWidth, Height = labelHeight, IsHitTestVisible = false };
        label.RowDefinitions.Add(new RowDefinition { Height = new GridLength(geometry == null ? 22 : iconSize) });
        label.RowDefinitions.Add(new RowDefinition());
        var glyph = new Grid { Width = iconSize, Height = iconSize, HorizontalAlignment = HorizontalAlignment.Center };
        glyph.Children.Add(new TextBlock
        {
            Text = item.Icon, Foreground = palette.Accent, FontSize = iconSize * 0.84,
            FontFamily = new FontFamily("Segoe MDL2 Assets"), HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        });
        if (item.Shortcut != null && item.Shortcut.Kind != ShortcutKind.Website)
        {
            var icon = new Image { Width = iconSize, Height = iconSize };
            icon.SetBinding(Image.SourceProperty, new Binding("Icon") { Source = item.Shortcut });
            var fallback = (TextBlock)glyph.Children[0];
            var hideFallback = new DataTrigger { Binding = new Binding("Source") { Source = icon }, Value = null };
            hideFallback.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible));
            var glyphStyle = new Style(typeof(TextBlock));
            glyphStyle.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Collapsed));
            glyphStyle.Triggers.Add(hideFallback);
            fallback.Style = glyphStyle;
            glyph.Children.Add(icon);
        }
        label.Children.Add(glyph);
        var text = new TextBlock
        {
            Text = geometry == null ? item.Label : item.CompactLabel ?? item.Label,
            Foreground = palette.Ink, FontSize = textSize,
            Visibility = showText ? Visibility.Visible : Visibility.Collapsed,
            FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
            LineHeight = lineHeight, LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            VerticalAlignment = VerticalAlignment.Top, MaxHeight = 2 * lineHeight, Margin = new Thickness(0, 1, 0, 0)
        };
        Grid.SetRow(text, 1);
        label.Children.Add(text);
        Canvas.SetLeft(label, center.X - labelWidth / 2);
        Canvas.SetTop(label, center.Y - label.Height / 2 + (geometry == null ? 3 : 0));
        tile.Children.Add(label);
        button.Content = tile;
        if (item.Activate != null) button.Click += (_, __) => item.Activate();
        return button;
    }
}
