using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;

internal enum ReminderKind { Alarm, Task, Countdown }
internal enum ReminderRepeat { None, Daily, Weekdays, Weekly, Interval }

internal sealed class PetReminder
{
    internal string Id = Guid.NewGuid().ToString("N");
    internal string Subject;
    internal ReminderKind Kind;
    internal ReminderRepeat Repeat;
    internal DateTime WallTime;
    internal DateTime? DueUtc;
    internal TimeSpan Duration;
    internal TimeSpan? Paused;
    internal string Link;

    internal static string KindLabel(ReminderKind kind)
    {
        switch (kind)
        {
            case ReminderKind.Alarm: return "闹钟";
            case ReminderKind.Task: return "待办事项";
            default: return "倒计时";
        }
    }

    internal static string RepeatLabel(ReminderRepeat repeat)
    {
        switch (repeat)
        {
            case ReminderRepeat.Daily: return "每天";
            case ReminderRepeat.Weekdays: return "工作日";
            case ReminderRepeat.Weekly: return "每周";
            case ReminderRepeat.Interval: return "按时长循环";
            default: return "仅一次";
        }
    }

    internal void Schedule(DateTime now)
    {
        Paused = null;
        if (Kind == ReminderKind.Countdown)
        {
            DueUtc = now + Duration;
            return;
        }
        DateTime first = WallToUtc(WallTime);
        if (first > now && OccursOn(WallTime))
        {
            DueUtc = first;
            return;
        }
        if (Repeat == ReminderRepeat.None)
            throw new InvalidOperationException(UiText.T("提醒时间必须晚于现在。"));
        DueUtc = NextOccurrence(now);
    }

    internal DateTime? NextOccurrence(DateTime now)
    {
        if (Repeat == ReminderRepeat.None) return null;
        if (Repeat == ReminderRepeat.Interval)
        {
            DateTime previous = DueUtc.GetValueOrDefault(now);
            if (Duration <= TimeSpan.Zero) return null;
            long periods = Math.Max(0, (now.Ticks - previous.Ticks) / Duration.Ticks) + 1;
            return new DateTime(previous.Ticks + periods * Duration.Ticks, DateTimeKind.Utc);
        }
        DateTime localNow = TimeZoneInfo.ConvertTimeFromUtc(now, TimeZoneInfo.Local);
        DateTime day = localNow.Date > WallTime.Date ? localNow.Date : WallTime.Date;
        for (int i = 0; i <= 7; i++, day = day.AddDays(1))
        {
            DateTime candidate = day + WallTime.TimeOfDay;
            if (!OccursOn(candidate)) continue;
            DateTime utc = WallToUtc(candidate);
            if (utc > now) return utc;
        }
        return null;
    }

    private bool OccursOn(DateTime local)
    {
        if (Repeat == ReminderRepeat.Weekly) return local.DayOfWeek == WallTime.DayOfWeek;
        if (Repeat == ReminderRepeat.Weekdays)
            return local.DayOfWeek != DayOfWeek.Saturday && local.DayOfWeek != DayOfWeek.Sunday;
        return true;
    }

    private static DateTime WallToUtc(DateTime local)
    {
        local = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        while (TimeZoneInfo.Local.IsInvalidTime(local)) local = local.AddMinutes(1);
        return TimeZoneInfo.ConvertTimeToUtc(local);
    }

    internal void TogglePause(DateTime now)
    {
        if (Kind != ReminderKind.Countdown) return;
        if (Paused.HasValue)
        {
            DueUtc = now + Paused.Value;
            Paused = null;
        }
        else if (DueUtc.HasValue && DueUtc.Value > now)
        {
            Paused = DueUtc.Value - now;
            DueUtc = null;
        }
    }

    internal void Extend(DateTime now, TimeSpan extra)
    {
        if (Kind != ReminderKind.Countdown) return;
        if (Paused.HasValue) Paused += extra;
        else if (DueUtc.HasValue) DueUtc = (DueUtc.Value > now ? DueUtc.Value : now) + extra;
    }
}

internal sealed class ReminderAlert
{
    internal string Id, Subject, Link;
    internal ReminderKind Kind;
    internal DateTime DueUtc;
}

internal sealed class ReminderStore
{
    private readonly string path;
    private XElement data;

    internal ReminderStore(string directory)
    {
        path = Path.Combine(directory, "Reminders.xml");
        Reload();
    }

    internal void Reload()
    {
        if (File.Exists(path))
        {
            using (var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                data = XElement.Load(reader);
            if (data.Name != "Reminders") throw new InvalidDataException(path);
        }
        else data = new XElement("Reminders");
    }

    internal List<PetReminder> Entries()
    {
        return data.Elements("Item").Select(ReadItem).OrderBy(item => item.DueUtc ?? DateTime.MaxValue).ToList();
    }

    internal List<ReminderAlert> Alerts()
    {
        return data.Elements("Alert").Select(element => new ReminderAlert
        {
            Id = (string)element.Attribute("id"),
            Subject = (string)element.Attribute("subject"),
            Link = (string)element.Attribute("link"),
            DueUtc = Utc((long)element.Attribute("due")),
            Kind = (ReminderKind)(int)element.Attribute("kind")
        }).OrderBy(alert => alert.DueUtc).ToList();
    }

    internal void Put(PetReminder item)
    {
        var next = new XElement(data);
        XElement element = next.Elements("Item").FirstOrDefault(value => (string)value.Attribute("id") == item.Id);
        if (element != null) element.ReplaceWith(Write(item));
        else next.Add(Write(item));
        Commit(next);
    }

    internal void Delete(string id)
    {
        var next = new XElement(data);
        next.Elements().Where(value => (string)value.Attribute("id") == id).Remove();
        Commit(next);
    }

    internal void Acknowledge(string id)
    {
        var next = new XElement(data);
        var alert = next.Elements("Alert").FirstOrDefault(value => (string)value.Attribute("id") == id);
        if (alert == null) return;
        long due = (long)alert.Attribute("due");
        var seen = next.Elements("Seen").FirstOrDefault(value => (string)value.Attribute("id") == id);
        if (seen == null)
            next.Add(new XElement("Seen", new XAttribute("id", id), new XAttribute("due", due)));
        else if ((long)seen.Attribute("due") < due)
            seen.SetAttributeValue("due", due);
        alert.Remove();
        Commit(next);
    }

    internal bool ClaimDue(DateTime now)
    {
        var due = Entries().Where(item => item.DueUtc.HasValue && item.DueUtc.Value <= now).ToList();
        if (due.Count == 0) return false;

        var next = new XElement(data);
        var pending = new HashSet<string>(next.Elements("Alert").Select(value => (string)value.Attribute("id")));
        var items = next.Elements("Item").ToDictionary(value => (string)value.Attribute("id"), StringComparer.Ordinal);
        var seen = next.Elements("Seen").ToDictionary(value => (string)value.Attribute("id"), value => (long)value.Attribute("due"));
        bool delivered = false;
        foreach (var item in due)
        {
            long acknowledged;
            if ((!seen.TryGetValue(item.Id, out acknowledged) || acknowledged < item.DueUtc.Value.Ticks) && pending.Add(item.Id))
            {
                next.Add(new XElement("Alert", new XAttribute("id", item.Id), new XAttribute("subject", item.Subject),
                    new XAttribute("kind", (int)item.Kind), new XAttribute("due", item.DueUtc.Value.Ticks),
                    new XAttribute("link", item.Link ?? "")));
                delivered = true;
            }
            item.DueUtc = item.NextOccurrence(now);
            items[item.Id].ReplaceWith(Write(item));
        }
        Commit(next);
        return delivered;
    }

    private void Commit(XElement next)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string scratch = path + ".new";
        try
        {
            next.Save(scratch);
            if (File.Exists(path)) File.Replace(scratch, path, null);
            else File.Move(scratch, path);
            data = next;
        }
        finally
        {
            if (File.Exists(scratch)) File.Delete(scratch);
        }
    }

    private static XElement Write(PetReminder item)
    {
        return new XElement("Item", new XAttribute("id", item.Id), new XAttribute("subject", item.Subject),
            new XAttribute("kind", (int)item.Kind), new XAttribute("repeat", (int)item.Repeat),
            new XAttribute("wall", item.WallTime.Ticks), new XAttribute("duration", item.Duration.Ticks),
            new XAttribute("due", item.DueUtc.HasValue ? item.DueUtc.Value.Ticks : 0L),
            new XAttribute("paused", item.Paused.HasValue ? item.Paused.Value.Ticks : 0L),
            new XAttribute("link", item.Link ?? ""));
    }

    internal static PetReminder ReadItem(XElement element)
    {
        long ticks = (long?)element.Attribute("due") ?? 0L;
        long paused = (long?)element.Attribute("paused") ?? 0L;
        return new PetReminder
        {
            Id = (string)element.Attribute("id"),
            Subject = (string)element.Attribute("subject"),
            Kind = (ReminderKind)(int)element.Attribute("kind"),
            Repeat = (ReminderRepeat)(int)element.Attribute("repeat"),
            WallTime = new DateTime((long)element.Attribute("wall")),
            Duration = TimeSpan.FromTicks((long)element.Attribute("duration")),
            DueUtc = ticks > 0L ? (DateTime?)Utc(ticks) : null,
            Paused = paused > 0L ? (TimeSpan?)TimeSpan.FromTicks(paused) : null,
            Link = (string)element.Attribute("link")
        };
    }

    private static DateTime Utc(long ticks)
    {
        return new DateTime(ticks, DateTimeKind.Utc);
    }
}
