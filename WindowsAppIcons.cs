using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

internal static class WindowsAppIcons
{
    private const uint Icon = 0x00000100;
    private const uint Pidl = 0x00000008;
    private const uint UseFileAttributes = 0x00000010;
    private const uint NormalFile = 0x00000080;
    private static readonly BlockingCollection<Action> Requests = new BlockingCollection<Action>();
    private static readonly Dictionary<string, BitmapSource> Cache = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);
    private static readonly uint InformationSize = (uint)Marshal.SizeOf(typeof(ShellFileInformation));

    static WindowsAppIcons()
    {
        var worker = new Thread(() =>
        {
            int status = CoInitializeEx(IntPtr.Zero, 2);
            try
            {
                foreach (var request in Requests.GetConsumingEnumerable())
                    request();
            }
            finally
            {
                if (status >= 0)
                    CoUninitialize();
            }
        }) { IsBackground = true, Name = "Windows shortcut icons" };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
    }

    internal static void Request(string target, Action<BitmapSource> receive)
    {
        Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        Requests.Add(() =>
        {
            BitmapSource icon;
            if (!Cache.TryGetValue(target, out icon))
            {
                icon = ReadSafely(target);
                Cache[target] = icon;
            }
            if (!dispatcher.HasShutdownStarted)
                dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => receive(icon)));
        });
    }

    private static BitmapSource ReadSafely(string target)
    {
        try
        {
            var result = ReadIcon(target);
            if (result != null)
                return result;
            ShellFileInformation fallback;
            GetFileIcon("application.exe", NormalFile, out fallback, InformationSize, Icon | UseFileAttributes);
            return CopyIcon(fallback.Handle);
        }
        catch (ArgumentException) { return null; }
        catch (ExternalException) { return null; }
        catch (InvalidOperationException) { return null; }
    }

    private static BitmapSource ReadIcon(string target)
    {
        ShellFileInformation info;
        if (Path.IsPathRooted(target))
        {
            if (!File.Exists(target))
                return null;
            GetFileIcon(target, 0, out info, InformationSize, Icon);
            return CopyIcon(info.Handle);
        }

        IntPtr item;
        uint attributes;
        if (SHParseDisplayName(@"shell:AppsFolder\" + target, IntPtr.Zero, out item, 0, out attributes) < 0 || item == IntPtr.Zero)
            return null;
        try
        {
            GetItemIcon(item, 0, out info, InformationSize, Icon | Pidl);
            return CopyIcon(info.Handle);
        }
        finally { Marshal.FreeCoTaskMem(item); }
    }

    private static BitmapSource CopyIcon(IntPtr handle)
    {
        if (handle == IntPtr.Zero)
            return null;
        try
        {
            var bitmap = Imaging.CreateBitmapSourceFromHIcon(handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            bitmap.Freeze();
            return bitmap;
        }
        finally { DestroyIcon(handle); }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShellFileInformation
    {
        internal IntPtr Handle;
        internal int IconIndex;
        internal uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] internal string DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] internal string TypeName;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHGetFileInfoW", ExactSpelling = true)]
    private static extern IntPtr GetFileIcon(string path, uint attributes, out ShellFileInformation info, uint size, uint flags);

    [DllImport("shell32.dll", EntryPoint = "SHGetFileInfoW", ExactSpelling = true)]
    private static extern IntPtr GetItemIcon(IntPtr item, uint attributes, out ShellFileInformation info, uint size, uint flags);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHParseDisplayName(string name, IntPtr bind, out IntPtr item, uint requested, out uint attributes);

    [DllImport("ole32.dll")]
    private static extern int CoInitializeEx(IntPtr reserved, uint apartment);

    [DllImport("ole32.dll")]
    private static extern void CoUninitialize();

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);
}

internal static class ShortcutRows
{
    internal static readonly DataTemplate Menu = Create("Name", "Transparent");
    internal static readonly DataTemplate Settings = Create("Summary", "#544565");

    private static DataTemplate Create(string label, string iconBackground)
    {
        return (DataTemplate)XamlReader.Parse(@"
<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
              xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <DockPanel LastChildFill='True'>
    <Border x:Name='AppIcon' DockPanel.Dock='Left' Width='18' Height='18' Margin='0,0,8,0'
            VerticalAlignment='Center' CornerRadius='3' Background='" + iconBackground + @"'>
      <Image Source='{Binding Icon}' Width='16' Height='16' RenderOptions.BitmapScalingMode='HighQuality'/>
    </Border>
    <TextBlock Text='{Binding " + label + @"}' VerticalAlignment='Center' TextTrimming='CharacterEllipsis'/>
  </DockPanel>
  <DataTemplate.Triggers>
    <DataTrigger Binding='{Binding Icon}' Value='{x:Null}'>
      <Setter TargetName='AppIcon' Property='Visibility' Value='Hidden'/>
    </DataTrigger>
  </DataTemplate.Triggers>
</DataTemplate>");
    }
}
