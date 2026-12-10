using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

internal sealed class SyncRecord
{
    internal long Stamp;
    internal string Device;
    internal XElement Value;
}

internal sealed class SyncSnapshot
{
    private const int CurrentVersion = 2;
    private const string ShortcutKey = "s:shortcuts";
    private static readonly string[] SettingFields = { "size", "opacity", "language", "topmost", "hover" };
    private static readonly Regex ItemKey = new Regex(@"^[iam]:[0-9a-f]{32}$", RegexOptions.CultureInvariant);
    internal readonly Dictionary<string, SyncRecord> Records = new Dictionary<string, SyncRecord>(StringComparer.Ordinal);

    internal static bool IsLegacy(XElement root)
    {
        return root != null && (int?)root.Attribute("version") == 1;
    }

    internal static SyncSnapshot FromXml(XElement root)
    {
        var output = new SyncSnapshot();
        if (root == null) return output;
        bool legacy = IsLegacy(root);
        if (root.Name != "Sync" || !legacy && (int?)root.Attribute("version") != CurrentVersion)
            throw new InvalidDataException(UiText.T("同步数据格式不受支持。"));
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in root.Elements())
        {
            string key = (string)row.Attribute("key");
            long stamp = (long)row.Attribute("stamp");
            string device = (string)row.Attribute("device");
            Guid id;
            if (key == null || !Guid.TryParseExact(device, "N", out id) || stamp < 0 || stamp >= DateTime.MaxValue.Ticks ||
                row.Name != "Record" || !keys.Add(key) || row.Elements().Skip(1).Any())
                throw new InvalidDataException(UiText.T("同步数据格式不受支持。"));
            var value = row.Elements().FirstOrDefault();
            if (key == ShortcutKey && legacy)
            {
                // Old records described the whole menu; an empty projection cannot establish a website deletion.
                value = value == null ? null : SharedShortcuts(value);
                if (value == null) continue;
            }
            Validate(key, value);
            output.Records.Add(key, new SyncRecord { Stamp = stamp, Device = device, Value = value });
        }
        return output;
    }

    internal XElement ToXml()
    {
        return new XElement("Sync", new XAttribute("version", CurrentVersion),
            Records.OrderBy(record => record.Key, StringComparer.Ordinal).Select(record =>
                new XElement("Record", new XAttribute("key", record.Key), new XAttribute("stamp", record.Value.Stamp),
                    new XAttribute("device", record.Value.Device), record.Value.Value)));
    }

    internal SyncSnapshot IncludeLocal(XElement settings, long settingsStamp, XElement reminders, long reminderStamp, string device)
    {
        var local = new Dictionary<string, XElement>(StringComparer.Ordinal);
        if (settings != null)
        {
            foreach (string name in SettingFields)
            {
                var attr = settings.Attribute(name);
                if (attr != null) local.Add("s:" + name, new XElement("Value", attr.Value));
            }
            var board = settings.Element("board");
            if (board != null) local.Add("s:board", board);
            var shortcuts = SharedShortcuts(settings);
            if (shortcuts != null) local.Add(ShortcutKey, shortcuts);
        }
        if (reminders != null)
        {
            foreach (var item in reminders.Elements())
            {
                string kind = item.Name == "Item" ? "i:" : item.Name == "Alert" ? "a:" : "m:";
                string key = kind + (string)item.Attribute("id");
                Validate(key, item);
                local.Add(key, item);
            }
        }

        var result = new SyncSnapshot();
        foreach (string key in Records.Keys.Union(local.Keys, StringComparer.Ordinal))
        {
            XElement value;
            SyncRecord known;
            local.TryGetValue(key, out value);
            Records.TryGetValue(key, out known);
            if (known != null && XElement.DeepEquals(known.Value, value))
                result.Records.Add(key, known);
            else
            {
                long stamp = key.StartsWith("s:", StringComparison.Ordinal) ? settingsStamp : reminderStamp;
                if (known != null) stamp = Math.Max(stamp, known.Stamp + 1);
                result.Records.Add(key, new SyncRecord { Device = device, Stamp = stamp, Value = value });
            }
        }
        return result;
    }

    internal SyncSnapshot Merge(SyncSnapshot other, SyncSnapshot baseline)
    {
        var output = new SyncSnapshot();
        foreach (string key in Records.Keys.Union(other.Records.Keys, StringComparer.Ordinal))
        {
            SyncRecord a, b;
            Records.TryGetValue(key, out a);
            other.Records.TryGetValue(key, out b);
            bool firstSettingSync = b != null && key.StartsWith("s:", StringComparison.Ordinal) &&
                !baseline.Records.ContainsKey(key);
            output.Records.Add(key, firstSettingSync ? b : Winner(key, a, b));
        }
        return output;
    }

    private static SyncRecord Winner(string key, SyncRecord a, SyncRecord b)
    {
        if (a == null) return b;
        if (b == null) return a;
        // Reminder IDs are never reused, so an old offline copy cannot undo a deletion.
        if (key.StartsWith("i:", StringComparison.Ordinal) && (a.Value == null) != (b.Value == null))
            return a.Value == null ? a : b;
        // Each device retains the most recent alert it has already acknowledged.
        if (key.StartsWith("m:", StringComparison.Ordinal) && a.Value != null && b.Value != null)
        {
            long x = (long)a.Value.Attribute("due");
            long y = (long)b.Value.Attribute("due");
            if (x != y) return x > y ? a : b;
        }
        if (a.Stamp != b.Stamp) return a.Stamp > b.Stamp ? a : b;
        return string.CompareOrdinal(a.Device, b.Device) >= 0 ? a : b;
    }

    internal XElement Settings(XElement current)
    {
        var root = new XElement("pet-settings");
        if (current != null)
            root.Add(current.Attributes().Where(attribute => !SettingFields.Contains(attribute.Name.LocalName)));
        foreach (string name in SettingFields)
        {
            XElement value = Get("s:" + name);
            if (value != null) root.SetAttributeValue(name, value.Value);
        }
        XElement sharedBoard = Get("s:board");
        if (sharedBoard != null)
        {
            var board = new XElement(sharedBoard);
            // Older versions can save a board without menu preferences.
            XElement localBoard = current == null ? null : current.Element("board");
            if (board.Element("menu") == null && localBoard != null)
                board.Add(localBoard.Element("menu"));
            root.Add(board);
        }

        var shortcuts = Get(ShortcutKey);
        var shared = new Queue<XElement>(shortcuts == null ? Enumerable.Empty<XElement>() : shortcuts.Elements("shortcut"));
        if (current != null)
        {
            foreach (var item in current.Elements())
            {
                if (item.Name == "board") continue;
                if (IsWebsiteShortcut(item))
                {
                    if (shared.Count != 0) root.Add(shared.Dequeue());
                }
                else root.Add(item);
            }
        }
        root.Add(shared);
        return root;
    }

    private static XElement SharedShortcuts(XElement container)
    {
        var shared = new XElement("Shortcuts");
        foreach (var item in container.Elements().Where(IsWebsiteShortcut))
        {
            string name = (string)item.Attribute("name");
            string address;
            if (!string.IsNullOrWhiteSpace(name) && PetShortcut.TryWebsite(item.Value, out address))
                shared.Add(new XElement("shortcut", new XAttribute("name", name),
                    new XAttribute("kind", ShortcutKind.Website), address));
        }
        return shared.HasElements ? shared : null;
    }

    private static bool IsWebsiteShortcut(XElement item)
    {
        return item.Name == "shortcut" && (string)item.Attribute("kind") == ShortcutKind.Website.ToString();
    }

    internal XElement Reminders()
    {
        var root = new XElement("Reminders");
        foreach (var item in Records.Where(pair => pair.Key.StartsWith("i:", StringComparison.Ordinal) && pair.Value.Value != null)
            .OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            string id = item.Key.Substring(2);
            root.Add(item.Value.Value);
            XElement seen = Get("m:" + id);
            XElement alert = Get("a:" + id);
            if (seen != null) root.Add(seen);
            if (alert != null && (seen == null || (long)alert.Attribute("due") > (long)seen.Attribute("due")))
                root.Add(alert);
        }
        return root;
    }

    private XElement Get(string key)
    {
        SyncRecord record;
        return Records.TryGetValue(key, out record) ? record.Value : null;
    }

    private static void Validate(string key, XElement value)
    {
        if (key != null && key.StartsWith("s:", StringComparison.Ordinal))
        {
            string name = key.Substring(2);
            if (SettingFields.Contains(name) && (value == null || value.Name == "Value") ||
                name == "board" && (value == null || value.Name == "board") ||
                name == "shortcuts" && (value == null || value.Name == "Shortcuts" &&
                    value.HasElements && XElement.DeepEquals(value, SharedShortcuts(value))))
                return;
        }
        else if (key != null && ItemKey.IsMatch(key))
        {
            if (value == null) return;
            string elementName = key[0] == 'i' ? "Item" : key[0] == 'a' ? "Alert" : "Seen";
            long due;
            if (value.Name == elementName && (string)value.Attribute("id") == key.Substring(2) &&
                long.TryParse((string)value.Attribute("due"), NumberStyles.None, CultureInfo.InvariantCulture, out due) &&
                due >= 0 && due <= DateTime.MaxValue.Ticks)
            {
                if (elementName == "Seen")
                {
                    if (due > 0) return;
                }
                else if (value.Attribute("subject") != null && Enum.IsDefined(typeof(ReminderKind), (int)value.Attribute("kind")))
                {
                    if (elementName == "Item")
                    {
                        var item = ReminderStore.ReadItem(value);
                        if (Enum.IsDefined(typeof(ReminderRepeat), item.Repeat)) return;
                    }
                    else if (due > 0) return;
                }
            }
        }
        throw new InvalidDataException(UiText.T("同步数据格式不受支持。"));
    }
}

internal sealed class LocalSyncStore
{
    private readonly string directory, settingsPath, remindersPath, metadataPath, pendingPath;

    internal LocalSyncStore(string settingsPath)
    {
        this.settingsPath = settingsPath;
        directory = Path.GetDirectoryName(settingsPath);
        remindersPath = Path.Combine(directory, "Reminders.xml");
        metadataPath = Path.Combine(directory, "GitHubSync.xml");
        pendingPath = Path.Combine(directory, "GitHubSync.pending.xml");
    }

    internal XElement Metadata
    {
        get
        {
            var metadata = ReadMetadata(metadataPath);
            var state = metadata == null ? null : metadata.Element("Sync");
            if (SyncSnapshot.IsLegacy(state))
            {
                state.ReplaceWith(SyncSnapshot.FromXml(state).ToXml());
                Remember(metadata);
            }
            return metadata;
        }
    }

    internal void Remember(XElement metadata)
    {
        Write(metadataPath, metadata);
    }

    internal SyncSnapshot Capture(SyncSnapshot baseline, string device)
    {
        long now = DateTime.UtcNow.Ticks;
        XElement prefs = Read(settingsPath, "pet-settings");
        XElement reminders = Read(remindersPath, "Reminders");
        return baseline.IncludeLocal(prefs, prefs == null ? now : File.GetLastWriteTimeUtc(settingsPath).Ticks,
            reminders, reminders == null ? now : File.GetLastWriteTimeUtc(remindersPath).Ticks, device);
    }

    internal void Apply(XElement metadata)
    {
        Write(pendingPath, metadata);
        Recover();
    }

    internal void Recover()
    {
        XElement journal = ReadMetadata(pendingPath);
        if (journal == null) return;
        var state = journal.Element("Sync");
        SyncSnapshot merged = SyncSnapshot.FromXml(state);
        WriteIfChanged(settingsPath, merged.Settings(Read(settingsPath, "pet-settings")));
        WriteIfChanged(remindersPath, merged.Reminders());
        if (SyncSnapshot.IsLegacy(state)) state.ReplaceWith(merged.ToXml());
        Remember(journal);
        File.Delete(pendingPath);
    }

    private static XElement ReadMetadata(string path)
    {
        var value = Read(path, "GitHubSync");
        if (value == null) return null;
        Guid device;
        bool state;
        if (!GitHubSyncClient.IsLogin((string)value.Attribute("account")) ||
            !Guid.TryParseExact((string)value.Attribute("device"), "N", out device) ||
            !bool.TryParse((string)value.Attribute("enabled"), out state) ||
            !bool.TryParse((string)value.Attribute("auto"), out state))
            throw new InvalidDataException(UiText.T("本机同步数据无法读取。"));
        return value;
    }

    internal static XElement Parse(Stream stream)
    {
        using (var reader = XmlReader.Create(stream,
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreWhitespace = true, MaxCharactersInDocument = 2000000 }))
            return XElement.Load(reader);
    }

    private static XElement Read(string path, string kind)
    {
        if (!File.Exists(path)) return null;
        using (var stream = File.OpenRead(path))
        {
            var root = Parse(stream);
            if (root.Name != kind) throw new InvalidDataException(UiText.T("本机同步数据无法读取。"));
            return root;
        }
    }

    private void WriteIfChanged(string path, XElement next)
    {
        var original = Read(path, next.Name.LocalName);
        if (original == null && !next.HasAttributes && !next.HasElements || XElement.DeepEquals(original, next))
            return;
        Write(path, next);
    }

    private void Write(string path, XElement next)
    {
        Directory.CreateDirectory(directory);
        string temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            next.Save(temp);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
