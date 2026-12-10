using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Xml;
using System.Xml.Linq;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

internal enum ShortcutKind { Website, File, InstalledApp }

internal sealed class PetShortcut : INotifyPropertyChanged
{
    private BitmapSource icon;
    private bool iconRequested;

    public event PropertyChangedEventHandler PropertyChanged;

    internal PetShortcut(string name, ShortcutKind kind, string target)
    {
        Name = name;
        Kind = kind;
        Target = target;
    }

    public string Name { get; private set; }
    internal ShortcutKind Kind { get; private set; }
    internal string Target { get; private set; }
    public string Summary { get { return Name + "  ·  " + UiText.T(Kind == ShortcutKind.Website ? "网址" : "应用"); } }

    public BitmapSource Icon
    {
        get
        {
            if (Kind != ShortcutKind.Website && !iconRequested)
            {
                iconRequested = true;
                WindowsAppIcons.Request(Target, image =>
                {
                    icon = image;
                    var handler = PropertyChanged;
                    if (handler != null)
                        handler(this, new PropertyChangedEventArgs("Icon"));
                });
            }
            return icon;
        }
    }

    internal static bool TryWebsite(string input, out string normalized)
    {
        normalized = null;
        string value = (input ?? "").Trim();
        if (value.Length == 0 || value.Any(char.IsWhiteSpace))
            return false;
        if (!value.Contains("://"))
            value = "https://" + value;
        Uri uri;
        if (!Uri.TryCreate(value, UriKind.Absolute, out uri) || string.IsNullOrEmpty(uri.Host) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return false;
        normalized = uri.AbsoluteUri;
        return true;
    }

    internal static bool IsProgramPath(string target)
    {
        if (string.IsNullOrWhiteSpace(target) || !Path.IsPathRooted(target) ||
            target.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            return false;
        string extension = Path.GetExtension(target).ToLowerInvariant();
        return extension == ".exe" || extension == ".lnk" || extension == ".appref-ms" || extension == ".msc";
    }
}

internal sealed class PetSettings
{
    internal const int MinimumSize = 50;
    internal const int MaximumSize = 175;
    internal const int MinimumOpacity = 20;
    internal int Size = 100;
    internal int Opacity = 100;
    internal BoardPreferences Board = new BoardPreferences();
    internal MenuPreferences Menu = new MenuPreferences();
    internal string Language = UiText.Normalize(null);
    internal bool OnTop = true;
    internal bool HoverAnimations = true;
    internal readonly List<PetShortcut> Shortcuts = new List<PetShortcut>();

    internal PetSettings Copy()
    {
        var copy = new PetSettings { Size = Size, Opacity = Opacity, Board = Board.Copy(), Language = Language,
            OnTop = OnTop, HoverAnimations = HoverAnimations, Menu = Menu.Copy() };
        copy.Shortcuts.AddRange(Shortcuts);
        return copy;
    }
}

internal sealed class SettingsStore
{
    private readonly string path;

    internal SettingsStore(string path)
    {
        this.path = path;
    }

    internal string FilePath { get { return path; } }
    internal string ProfileDirectory { get { return Path.GetDirectoryName(path); } }

    internal static SettingsStore ForCurrentUser()
    {
        string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new SettingsStore(Path.Combine(root, "ChatGPTDesktopPet", "GptGirl", "Settings.xml"));
    }

    internal PetSettings Load()
    {
        var settings = new PetSettings();
        if (!File.Exists(path))
            return settings;
        try
        {
            using (var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
            {
                var root = XDocument.Load(reader).Root;
                if (root == null || root.Name != "pet-settings")
                    return settings;
                settings.Size = ReadPercent(root, "size", PetSettings.MinimumSize, PetSettings.MaximumSize);
                settings.Opacity = ReadPercent(root, "opacity", PetSettings.MinimumOpacity, 100);
                settings.Board = BoardPreferences.FromXml(root.Element("board"));
                settings.Menu = MenuPreferences.FromXml(root.Element("board") == null ? null : root.Element("board").Element("menu"));
                settings.Language = UiText.Normalize((string)root.Attribute("language"));
                settings.OnTop = ReadSwitch(root, "topmost");
                settings.HoverAnimations = ReadSwitch(root, "hover");
                foreach (XElement item in root.Elements("shortcut"))
                {
                    string name = (string)item.Attribute("name");
                    string target = item.Value;
                    ShortcutKind kind;
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(target) ||
                        !Enum.TryParse((string)item.Attribute("kind"), out kind) || !Enum.IsDefined(typeof(ShortcutKind), kind))
                        continue;
                    settings.Shortcuts.Add(new PetShortcut(name, kind, target));
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (XmlException) { }
        return settings;
    }

    internal void Save(PetSettings settings)
    {
        string directory = Path.GetDirectoryName(path);
        Directory.CreateDirectory(directory);
        string temporary = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
        var root = new XElement("pet-settings", new XAttribute("size", settings.Size), new XAttribute("opacity", settings.Opacity),
            new XAttribute("language", settings.Language), new XAttribute("topmost", settings.OnTop),
            new XAttribute("hover", settings.HoverAnimations));
        var board = settings.Board.ToXml();
        board.Add(settings.Menu.ToXml());
        root.Add(board);
        foreach (var item in settings.Shortcuts)
            root.Add(new XElement("shortcut", new XAttribute("name", item.Name), new XAttribute("kind", item.Kind), item.Target));
        try
        {
            new XDocument(root).Save(temporary);
            if (File.Exists(path))
                File.Replace(temporary, path, null);
            else
                File.Move(temporary, path);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    private static bool ReadSwitch(XElement element, string name)
    {
        bool value;
        return !bool.TryParse((string)element.Attribute(name), out value) || value;
    }

    private static int ReadPercent(XElement element, string attribute, int minimum, int maximum)
    {
        int value;
        return int.TryParse((string)element.Attribute(attribute), NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
            ? Math.Max(minimum, Math.Min(maximum, value)) : 100;
    }
}

internal static class DesktopLauncher
{
    private const string CodexId = "OpenAI.Codex_2p2nqsd0c76g0!App";

    internal static string ChatBrowserExecutable()
    {
        return FindBrowser("chrome.exe", @"Google\Chrome\Application\chrome.exe") ??
            FindBrowser("msedge.exe", @"Microsoft\Edge\Application\msedge.exe");
    }

    private static string FindBrowser(string executable, string relativePath)
    {
        string browser = RegisteredProgram(executable);
        if (browser == null)
        {
            var roots = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            };
            browser = roots.Where(root => !string.IsNullOrEmpty(root))
                .Select(root => Path.Combine(root, relativePath)).FirstOrDefault(File.Exists);
        }
        return browser;
    }

    internal static List<PetShortcut> InstalledApps()
    {
        dynamic folder = OpenAppsFolder();
        var apps = new List<PetShortcut>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (dynamic item in folder.Items())
        {
            string name = item.Name;
            string id = item.Path;
            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(id) &&
                !(bool)item.IsFolder && seen.Add(id))
                apps.Add(new PetShortcut(name, ShortcutKind.InstalledApp, id));
        }
        var choices = new List<PetShortcut>();
        AddAppChoice(choices, apps, UiText.T("Codex 桌面版"), null, CodexId);
        AddAppChoice(choices, apps, "Microsoft Edge", RegisteredProgram("msedge.exe"), null, "Microsoft Edge");
        AddAppChoice(choices, apps, UiText.T("微信"), StartShortcut(@"微信\微信.lnk", "微信.lnk", @"WeChat\WeChat.lnk", "WeChat.lnk"),
            null, "微信", "WeChat", "Weixin");
        AddAppChoice(choices, apps, "WPS Office", StartShortcut("WPS Office.lnk", @"WPS Office\WPS Office.lnk"),
            "Kingsoft.Office.KPrometheus", "WPS Office");
        choices.AddRange(apps.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase));
        return choices;
    }

    internal static void Start(PetShortcut app)
    {
        if (app.Kind == ShortcutKind.File)
        {
            if (!PetShortcut.IsProgramPath(app.Target) || !File.Exists(app.Target))
                throw new InvalidOperationException(UiText.T("找不到此应用文件。可以在桌宠设置中更新路径。"));
            Process.Start(new ProcessStartInfo(app.Target) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(app.Target) });
            return;
        }
        if (app.Kind != ShortcutKind.InstalledApp)
            throw new ArgumentException(UiText.T("请选择一个 Windows 应用。"), "app");

        dynamic folder = OpenAppsFolder();
        foreach (dynamic item in folder.Items())
        {
            if (!string.Equals((string)item.Path, app.Target, StringComparison.OrdinalIgnoreCase))
                continue;
            // Packaged apps use Windows activation. Classic apps retain their shell launch verb.
            if (app.Target.IndexOf('!') >= 0 && !Path.IsPathRooted(app.Target))
            {
                var activation = (IApplicationActivationManager)new ApplicationActivationManager();
                try
                {
                    uint processId;
                    Marshal.ThrowExceptionForHR(activation.ActivateApplication(app.Target, null, 0, out processId));
                }
                finally { Marshal.ReleaseComObject(activation); }
            }
            else
            {
                item.InvokeVerb();
            }
            return;
        }
        throw new InvalidOperationException(UiText.T("Windows 找不到此应用。可以在桌宠设置中重新选择。"));
    }

    private static dynamic OpenAppsFolder()
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true));
        dynamic folder = shell.NameSpace("shell:AppsFolder");
        if (folder == null)
            throw new InvalidOperationException(UiText.T("无法读取 Windows 已安装应用列表。"));
        return folder;
    }

    private static void AddAppChoice(List<PetShortcut> choices, List<PetShortcut> remaining,
        string label, string path, string id, params string[] names)
    {
        var match = remaining.FirstOrDefault(item => string.Equals(item.Target, id, StringComparison.OrdinalIgnoreCase) ||
            names.Any(name => string.Equals(name, item.Name, StringComparison.OrdinalIgnoreCase)));
        if (File.Exists(path))
            choices.Add(new PetShortcut(label, ShortcutKind.File, path));
        else if (match != null)
            choices.Add(new PetShortcut(label, match.Kind, match.Target));
        if (match != null)
            remaining.Remove(match);
    }

    private static string StartShortcut(params string[] alternatives)
    {
        var roots = new[] { Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms) };
        foreach (string root in roots)
        {
            foreach (string alternative in alternatives)
            {
                string path = Path.Combine(root, alternative);
                if (File.Exists(path))
                    return path;
            }
        }
        return null;
    }

    private static string RegisteredProgram(string name)
    {
        const string baseKey = @"Software\Microsoft\Windows\CurrentVersion\App Paths\";
        foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
        {
            foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
            {
                using (var root = RegistryKey.OpenBaseKey(hive, view))
                using (var key = root.OpenSubKey(baseKey + name))
                {
                    if (key == null)
                        continue;
                    var path = key.GetValue(null) as string;
                    if (!string.IsNullOrEmpty(path) && File.Exists(path.Trim('"')))
                        return path.Trim('"');
                }
            }
        }
        return null;
    }

    [ComImport, Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
    private class ApplicationActivationManager { }

    [ComImport, Guid("2E941141-7F97-4756-BA1D-9DECDE894A3D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IApplicationActivationManager
    {
        [PreserveSig]
        int ActivateApplication([MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
            [MarshalAs(UnmanagedType.LPWStr)] string arguments, uint options, out uint processId);
    }
}
