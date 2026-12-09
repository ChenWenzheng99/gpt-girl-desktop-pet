using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Xml.Linq;

internal enum BoardField { Time, Date, Weekday, Upload, Download, Cpu, Memory }

internal sealed class BoardPreferences
{
    internal static readonly BoardField[] Fields = (BoardField[])Enum.GetValues(typeof(BoardField));
    internal static readonly string[] FieldLabels = { "时间", "日期", "星期", "上传", "下载", "CPU", "内存" };
    internal static readonly string[][] Options =
    {
        new[] { "24 小时 · 14:05:09", "24 小时 · 14:05", "12 小时 · 下午 2:05:09", "12 小时 · 下午 2:05" },
        new[] { "2026-12-09", "2026年12月9日", "2026/12/09", "2026.12.09" },
        new[] { "星期三", "周三", "Wednesday", "Wed", "跟随界面语言" },
        new[] { "自动 B/s、KiB/s、MiB/s", "固定 KiB/s", "固定 MiB/s", "自动 bit/s、Mbit/s" },
        new[] { "自动 B/s、KiB/s、MiB/s", "固定 KiB/s", "固定 MiB/s", "自动 bit/s、Mbit/s" },
        new[] { "整数百分比 · 23%", "一位小数 · 23.5%" },
        new[] { "百分比", "已用 / 总量（GiB）", "百分比 + 已用 / 总量" }
    };
    internal static readonly string[] Shapes = { "圆角", "方角", "描边牌匾" };
    internal static readonly string[] Patterns = { "纯色", "圆点", "斜纹", "星光" };
    internal readonly bool[] Visible = { true, true, true, true, true, true, true };
    internal readonly int[] Formats = { 0, 0, 4, 0, 0, 0, 0 };
    internal int Seconds = 3;
    internal int Shape;
    internal int Pattern = 1;
    internal int FontSize = 13;
    internal int TextOpacity = 100;
    internal int PlateOpacity = 96;
    internal string Font = "Microsoft YaHei UI";
    internal string TextColor = "#2E2146";
    internal string PlateColor = "#F1E7FF";

    internal BoardPreferences Copy()
    {
        var copy = new BoardPreferences
        {
            Seconds = Seconds, Shape = Shape, Pattern = Pattern, Font = Font, FontSize = FontSize,
            TextColor = TextColor, PlateColor = PlateColor, TextOpacity = TextOpacity, PlateOpacity = PlateOpacity
        };
        Array.Copy(Visible, copy.Visible, Visible.Length);
        Array.Copy(Formats, copy.Formats, Formats.Length);
        return copy;
    }

    internal XElement ToXml()
    {
        var root = new XElement("board", new XAttribute("seconds", Seconds), new XAttribute("shape", Shape),
            new XAttribute("pattern", Pattern), new XAttribute("font", Font), new XAttribute("font-size", FontSize),
            new XAttribute("text-color", TextColor), new XAttribute("text-opacity", TextOpacity),
            new XAttribute("plate-color", PlateColor), new XAttribute("plate-opacity", PlateOpacity));
        foreach (BoardField field in Fields)
        {
            int i = (int)field;
            root.Add(new XElement("field", new XAttribute("name", field),
                new XAttribute("visible", Visible[i]), new XAttribute("format", Formats[i])));
        }
        return root;
    }

    internal static BoardPreferences FromXml(XElement root)
    {
        var board = new BoardPreferences();
        if (root == null)
            return board;
        board.Seconds = Number(root, "seconds", 1, 60, board.Seconds);
        board.Shape = Number(root, "shape", 0, Shapes.Length - 1, board.Shape);
        board.Pattern = Number(root, "pattern", 0, Patterns.Length - 1, board.Pattern);
        board.FontSize = Number(root, "font-size", 10, 19, board.FontSize);
        board.TextOpacity = Number(root, "text-opacity", 0, 100, board.TextOpacity);
        board.PlateOpacity = Number(root, "plate-opacity", 0, 100, board.PlateOpacity);
        string font = (string)root.Attribute("font");
        if (!string.IsNullOrWhiteSpace(font))
            board.Font = font;
        string color = (string)root.Attribute("text-color");
        if (IsColor(color)) board.TextColor = color;
        color = (string)root.Attribute("plate-color");
        if (IsColor(color)) board.PlateColor = color;
        foreach (XElement item in root.Elements("field"))
        {
            BoardField field;
            if (!Enum.TryParse((string)item.Attribute("name"), out field) || !Enum.IsDefined(typeof(BoardField), field))
                continue;
            int i = (int)field;
            bool visible;
            if (bool.TryParse((string)item.Attribute("visible"), out visible)) board.Visible[i] = visible;
            board.Formats[i] = Number(item, "format", 0, Options[i].Length - 1, board.Formats[i]);
        }
        return board;
    }

    internal static bool IsColor(string text)
    {
        return text != null && text.Length == 7 && text[0] == '#' && text.Skip(1).All(Uri.IsHexDigit);
    }

    private static int Number(XElement element, string key, int minimum, int maximum, int fallback)
    {
        int value;
        return int.TryParse((string)element.Attribute(key), out value) ? Math.Max(minimum, Math.Min(maximum, value)) : fallback;
    }
}

internal struct BoardReadings
{
    internal double? Upload, Download, Cpu, Memory;
    internal ulong UsedBytes, TotalBytes;
    internal static BoardReadings Example()
    {
        return new BoardReadings { Upload = 58624, Download = 2359296, Cpu = 23.5, Memory = 58.3,
            UsedBytes = 10009198592, TotalBytes = 17179869184 };
    }
}

internal sealed class BoardSampler
{
    private ulong previousIdle, previousTotal;
    private long measuredAt;
    private bool hasCpu;
    private Dictionary<string, Counters> previousNetwork = new Dictionary<string, Counters>();
    private BoardReadings readings;

    internal BoardReadings Capture(BoardPreferences display)
    {
        if (display.Visible[(int)BoardField.Memory])
        {
            var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
            if (GlobalMemoryStatusEx(ref memory) && memory.TotalPhysical != 0)
            {
                readings.TotalBytes = memory.TotalPhysical;
                readings.UsedBytes = memory.TotalPhysical - Math.Min(memory.TotalPhysical, memory.AvailablePhysical);
                readings.Memory = 100.0 * readings.UsedBytes / readings.TotalBytes;
            }
        }
        if (display.Visible[(int)BoardField.Cpu])
        {
            ulong idle, kernel, user;
            if (GetSystemTimes(out idle, out kernel, out user))
            {
                ulong total = kernel + user;
                if (hasCpu && total > previousTotal && idle >= previousIdle)
                    readings.Cpu = Math.Max(0, Math.Min(100, 100 * (1 - (double)(idle - previousIdle) / (total - previousTotal))));
                previousTotal = total;
                previousIdle = idle;
                hasCpu = true;
            }
        }
        if (display.Visible[(int)BoardField.Upload] || display.Visible[(int)BoardField.Download])
            SampleNetwork();
        return readings;
    }

    private void SampleNetwork()
    {
        try
        {
            var active = NetworkInterface.GetAllNetworkInterfaces().Where(adapter => adapter.OperationalStatus == OperationalStatus.Up &&
                adapter.NetworkInterfaceType != NetworkInterfaceType.Loopback && adapter.NetworkInterfaceType != NetworkInterfaceType.Tunnel).ToArray();
            var routed = active.Where(HasGateway).ToArray();
            var current = new Dictionary<string, Counters>();
            foreach (NetworkInterface adapter in routed.Length == 0 ? active : routed)
            {
                try
                {
                    var stats = adapter.GetIPStatistics();
                    current[adapter.Id] = new Counters { Sent = stats.BytesSent, Received = stats.BytesReceived };
                }
                catch (NetworkInformationException) { }
            }
            long now = Stopwatch.GetTimestamp();
            if (measuredAt != 0)
            {
                double seconds = (now - measuredAt) / (double)Stopwatch.Frequency;
                long sent = 0, received = 0;
                bool haveDelta = false;
                foreach (var adapter in current)
                {
                    Counters previous;
                    if (!previousNetwork.TryGetValue(adapter.Key, out previous))
                        continue;
                    if (adapter.Value.Sent < previous.Sent || adapter.Value.Received < previous.Received)
                        continue;
                    sent += adapter.Value.Sent - previous.Sent;
                    received += adapter.Value.Received - previous.Received;
                    haveDelta = true;
                }
                if (seconds > 0 && haveDelta)
                {
                    readings.Upload = sent / seconds;
                    readings.Download = received / seconds;
                }
                else if (current.Count == 0)
                {
                    readings.Upload = readings.Download = null;
                }
            }
            previousNetwork = current;
            measuredAt = now;
        }
        catch (NetworkInformationException) { readings.Upload = readings.Download = null; }
    }

    private static bool HasGateway(NetworkInterface adapter)
    {
        try
        {
            return adapter.GetIPProperties().GatewayAddresses.Any(gateway =>
                !gateway.Address.Equals(IPAddress.Any) && !gateway.Address.Equals(IPAddress.IPv6Any));
        }
        catch (NetworkInformationException) { return false; }
    }

    private struct Counters { internal long Sent, Received; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        internal uint Length, Load;
        internal ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile;
        internal ulong TotalVirtual, AvailableVirtual, AvailableExtended;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus memory);

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
}

internal sealed class PetBoardView : Grid
{
    private static readonly CultureInfo Chinese = CultureInfo.GetCultureInfo("zh-CN");
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");
    private static readonly string[] TimeFormats = { "HH:mm:ss", "HH:mm", "tt h:mm:ss", "tt h:mm" };
    private static readonly string[] DateFormats = { "yyyy-MM-dd", "yyyy年M月d日", "yyyy/MM/dd", "yyyy.MM.dd" };
    private readonly Border plate;
    private readonly StackPanel contents;
    private readonly Rectangle[] grips;
    private readonly TextBlock[] values = new TextBlock[7];
    private BoardPreferences display;
    internal const double CardWidth = 234;
    internal const double GripHeight = 10;

    internal PetBoardView()
    {
        Width = CardWidth;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Bottom;
        IsHitTestVisible = false;
        UseLayoutRounding = true;
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(GripHeight) });
        contents = new StackPanel();
        plate = new Border { Child = contents, MinHeight = 38, Padding = new Thickness(10, 7, 10, 8) };
        Children.Add(plate);
        grips = new Rectangle[2];
        for (int i = 0; i < grips.Length; i++)
        {
            double center = i == 0 ? -42 : 42;
            var grip = new Rectangle
            {
                Width = 5, Height = GripHeight, RadiusX = 2, RadiusY = 2,
                HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(center, 0, -center, 0)
            };
            grips[i] = grip;
            SetRow(grip, 1);
            Children.Add(grip);
        }
    }

    internal void Apply(BoardPreferences preferences)
    {
        display = preferences;
        var ink = MakeBrush(display.TextColor, display.TextOpacity);
        var accent = new SolidColorBrush(Color.FromArgb((byte)(255 * display.PlateOpacity / 100), 104, 76, 146));
        plate.Background = BoardBackground();
        plate.BorderBrush = accent;
        plate.BorderThickness = new Thickness(display.Shape == 2 ? 3 : 1.5);
        plate.CornerRadius = new CornerRadius(display.Shape == 1 ? 1 : display.Shape == 2 ? 21 : 11);
        foreach (var grip in grips) grip.Fill = accent;
        contents.Children.Clear();
        Array.Clear(values, 0, values.Length);
        if (VisibleField(BoardField.Time))
            contents.Children.Add(CreateValue(BoardField.Time, ink, display.FontSize + 6, true));
        var date = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        foreach (BoardField field in new[] { BoardField.Date, BoardField.Weekday })
        {
            if (VisibleField(field))
            {
                var text = CreateValue(field, ink, display.FontSize, false);
                text.Margin = new Thickness(3, 0, 3, 1);
                date.Children.Add(text);
            }
        }
        if (date.Children.Count > 0) contents.Children.Add(date);

        var metrics = new UniformGrid { Columns = 2 };
        foreach (BoardField field in new[] { BoardField.Upload, BoardField.Download, BoardField.Cpu, BoardField.Memory })
        {
            if (!VisibleField(field)) continue;
            var metric = new StackPanel { Margin = new Thickness(3, 2, 3, 0) };
            metric.Children.Add(Text(UiText.T(BoardPreferences.FieldLabels[(int)field]), ink, Math.Max(10, display.FontSize - 2), false));
            metric.Children.Add(CreateValue(field, ink, display.FontSize, true));
            metrics.Children.Add(metric);
        }
        if (metrics.Children.Count > 0)
        {
            if (contents.Children.Count > 0)
                contents.Children.Add(new Border { Height = 1, Background = accent, Opacity = 0.44, Margin = new Thickness(4, 4, 4, 1) });
            contents.Children.Add(metrics);
        }
    }

    internal void Update(DateTime now, BoardReadings readings)
    {
        Set(BoardField.Time, now.ToString(TimeFormats[Format(BoardField.Time)], UiText.Culture));
        Set(BoardField.Date, now.ToString(DateFormats[Format(BoardField.Date)], Chinese));
        string weekday = now.ToString("dddd", Chinese);
        switch (Format(BoardField.Weekday))
        {
            case 1: weekday = "周" + weekday.Substring(weekday.Length - 1); break;
            case 2: weekday = now.ToString("dddd", English); break;
            case 3: weekday = now.ToString("ddd", English); break;
            case 4: weekday = now.ToString("dddd", UiText.Culture); break;
        }
        Set(BoardField.Weekday, weekday);
        Set(BoardField.Upload, Speed(readings.Upload, Format(BoardField.Upload)));
        Set(BoardField.Download, Speed(readings.Download, Format(BoardField.Download)));
        Set(BoardField.Cpu, Percent(readings.Cpu, Format(BoardField.Cpu) == 1));
        string memory = Percent(readings.Memory, false);
        if (Format(BoardField.Memory) > 0 && readings.TotalBytes > 0)
        {
            const double gib = 1073741824;
            string bytes = string.Format(CultureInfo.InvariantCulture, "{0:0.0} / {1:0.0} GiB", readings.UsedBytes / gib, readings.TotalBytes / gib);
            memory = Format(BoardField.Memory) == 1 ? bytes : memory + "\n" + bytes;
        }
        Set(BoardField.Memory, memory);
    }

    internal static string Speed(double? value, int format)
    {
        if (!value.HasValue) return "—";
        double quantity = Math.Max(0, value.Value);
        if (format == 1) return Number(quantity / 1024) + " KiB/s";
        if (format == 2) return Number(quantity / 1048576) + " MiB/s";
        int scale = format == 3 ? 1000 : 1024;
        string[] units = format == 3 ? new[] { "bit/s", "kbit/s", "Mbit/s", "Gbit/s" } : new[] { "B/s", "KiB/s", "MiB/s", "GiB/s" };
        if (format == 3) quantity *= 8;
        int unit = 0;
        while (unit < units.Length - 1 && quantity >= scale) { quantity /= scale; unit++; }
        return Number(quantity) + " " + units[unit];
    }

    private static string Number(double number) { return number.ToString(number >= 100 ? "0" : "0.0", CultureInfo.InvariantCulture); }
    private static string Percent(double? value, bool decimalPlace)
    {
        return value.HasValue ? value.Value.ToString(decimalPlace ? "0.0" : "0", CultureInfo.InvariantCulture) + "%" : "—";
    }
    private bool VisibleField(BoardField field) { return display.Visible[(int)field]; }
    private int Format(BoardField field) { return display.Formats[(int)field]; }

    private void Set(BoardField field, string text)
    {
        var item = values[(int)field];
        if (item != null) item.Text = text;
    }

    private TextBlock CreateValue(BoardField field, Brush ink, double size, bool strong)
    {
        var text = Text("—", ink, size, strong);
        values[(int)field] = text;
        return text;
    }

    private TextBlock Text(string text, Brush ink, double size, bool strong)
    {
        return new TextBlock
        {
            Text = text, Foreground = ink, FontSize = size,
            FontFamily = new FontFamily(display.Font + ", Microsoft YaHei UI, Segoe UI"),
            FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
            TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap
        };
    }

    private Brush BoardBackground()
    {
        Brush fill = MakeBrush(display.PlateColor, display.PlateOpacity);
        if (display.Pattern == 0)
            return fill;
        var group = new DrawingGroup();
        var tile = new Rect(0, 0, 19, 19);
        group.Children.Add(new GeometryDrawing(fill, null, new RectangleGeometry(tile)));
        var tint = new SolidColorBrush(Color.FromArgb((byte)(35 * display.PlateOpacity / 100), 105, 70, 148));
        if (display.Pattern == 1)
            group.Children.Add(new GeometryDrawing(tint, null, new EllipseGeometry(new Point(5, 5), 1.4, 1.4)));
        else if (display.Pattern == 2)
            group.Children.Add(new GeometryDrawing(null, new Pen(tint, 1), Geometry.Parse("M -1,8 L 8,-1 M -1,27 L 27,-1 M 11,20 L 20,11")));
        else
            group.Children.Add(new GeometryDrawing(tint, null, Geometry.Parse("M 8,2 L 9,6 L 13,8 L 9,9 L 8,13 L 7,9 L 3,8 L 7,6 Z")));
        return new DrawingBrush(group) { Viewport = tile, ViewportUnits = BrushMappingMode.Absolute, TileMode = TileMode.Tile };
    }

    private static SolidColorBrush MakeBrush(string hex, int opacity)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        color.A = (byte)(255 * opacity / 100);
        return new SolidColorBrush(color);
    }
}
