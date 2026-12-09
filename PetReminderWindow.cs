using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

internal sealed class PetReminderWindow : PetDialog
{
    private readonly ReminderStore store;
    private readonly ListBox list;
    private readonly TextBlock empty;
    private readonly Button edit, delete, pause, extend, show;
    internal string CountdownToShow { get; private set; }
    private readonly DispatcherTimer timer;

    internal PetReminderWindow(ReminderStore store) : base("闹钟与待办", 660, 490)
    {
        this.store = store;
        MinWidth = 560;
        MinHeight = 405;
        var root = new DockPanel { Margin = new Thickness(22) };
        Content = root;
        AddDocked(root, Label("闹钟与待办", 24, true), Dock.Top);
        var add = new WrapPanel { Margin = new Thickness(0, 14, 0, 10) };
        add.Children.Add(ActionButton("添加闹钟", () => OpenEditor(ReminderKind.Alarm, null)));
        add.Children.Add(ActionButton("添加待办", () => OpenEditor(ReminderKind.Task, null)));
        add.Children.Add(ActionButton("添加倒计时", () => OpenEditor(ReminderKind.Countdown, null)));
        AddDocked(root, add, Dock.Top);

        list = new ListBox
        {
            BorderBrush = Rule, BorderThickness = new Thickness(1), Padding = new Thickness(5),
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        AutomationProperties.SetName(list, UiText.T("提醒列表"));
        list.SelectionChanged += (_, __) => UpdateButtons();
        list.MouseDoubleClick += (_, __) => Edit();
        var tools = new WrapPanel { Margin = new Thickness(0, 11, 0, 0) };
        edit = ActionButton("编辑", Edit);
        delete = ActionButton("删除", () => ApplyToSelection(item =>
        {
            if (MessageBox.Show(this, UiText.T("删除此提醒？"), Title, MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                store.Delete(item.Id);
        }));
        pause = ActionButton("暂停", () => ApplyToSelection(item => { item.TogglePause(DateTime.UtcNow); store.Put(item); }));
        extend = ActionButton("+5 分钟", () => ApplyToSelection(item => { item.Extend(DateTime.UtcNow, TimeSpan.FromMinutes(5)); store.Put(item); }));
        show = ActionButton("显示倒计时牌", () =>
        {
            CountdownToShow = SelectedId();
            DialogResult = true;
        });
        foreach (var button in new[] { edit, delete, pause, extend, show }) tools.Children.Add(button);
        AddDocked(root, tools, Dock.Bottom);

        var content = new Grid();
        content.Children.Add(list);
        empty = Label("暂无提醒", 14, false);
        empty.Foreground = Muted;
        empty.IsHitTestVisible = false;
        empty.HorizontalAlignment = HorizontalAlignment.Center;
        empty.VerticalAlignment = VerticalAlignment.Center;
        content.Children.Add(empty);
        root.Children.Add(content);

        timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, __) => Refresh();
        Loaded += (_, __) => timer.Start();
        Closed += (_, __) => timer.Stop();
        Refresh();
    }

    private string SelectedId()
    {
        var row = list.SelectedItem as ListBoxItem;
        return row == null ? null : row.Tag as string;
    }

    private void Refresh(string requestedId = null)
    {
        string selected = requestedId ?? SelectedId();
        var entries = store.Entries();
        if (!entries.Select(item => item.Id).SequenceEqual(list.Items.Cast<ListBoxItem>().Select(row => row.Tag as string)))
        {
            list.Items.Clear();
            foreach (var item in entries)
            {
                var text = new StackPanel { Margin = new Thickness(6, 4, 6, 4) };
                text.Children.Add(Label(item.Subject, 15, true));
                text.Children.Add(Label("", 13, false));
                var row = new ListBoxItem { Tag = item.Id, Content = text };
                list.Items.Add(row);
                if (item.Id == selected) list.SelectedItem = row;
            }
        }
        for (int i = 0; i < entries.Count; i++)
        {
            var item = entries[i];
            var panel = (StackPanel)((ListBoxItem)list.Items[i]).Content;
            ((TextBlock)panel.Children[0]).Text = item.Subject;
            ((TextBlock)panel.Children[1]).Text = UiText.T(PetReminder.KindLabel(item.Kind)) + "  ·  " +
                ActionTime(item) + "  ·  " + UiText.T(PetReminder.RepeatLabel(item.Repeat));
            if (item.Id == selected && requestedId != null) list.SelectedIndex = i;
        }
        empty.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateButtons();
    }

    private static string ActionTime(PetReminder item)
    {
        if (item.Paused.HasValue) return UiText.T("已暂停") + " " + FormatTime(item.Paused.Value);
        if (!item.DueUtc.HasValue) return UiText.T("已结束");
        if (item.Kind == ReminderKind.Countdown) return FormatTime(item.DueUtc.Value - DateTime.UtcNow);
        return item.DueUtc.Value.ToLocalTime().ToString("g", UiText.Culture);
    }

    internal static string FormatTime(TimeSpan span)
    {
        long seconds = Math.Max(0, (long)Math.Ceiling(span.TotalSeconds));
        return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", seconds / 3600, seconds / 60 % 60, seconds % 60);
    }

    private PetReminder Selection()
    {
        return store.Entries().FirstOrDefault(item => item.Id == SelectedId());
    }

    private void UpdateButtons()
    {
        var item = Selection();
        edit.IsEnabled = delete.IsEnabled = item != null;
        pause.IsEnabled = extend.IsEnabled = show.IsEnabled = item != null && item.Kind == ReminderKind.Countdown &&
            (item.DueUtc.HasValue || item.Paused.HasValue);
        pause.Content = UiText.T(item != null && item.Paused.HasValue ? "继续" : "暂停");
    }

    private void Edit()
    {
        var item = Selection();
        if (item != null) OpenEditor(item.Kind, item);
    }

    private void ApplyToSelection(Action<PetReminder> action)
    {
        var item = Selection();
        if (item == null) return;
        try { action(item); Refresh(); }
        catch (Exception error) { ShowError(error); }
    }

    private void OpenEditor(ReminderKind kind, PetReminder existing)
    {
        var editor = new PetReminderEditor(kind, existing) { Owner = this };
        if (editor.ShowDialog() != true) return;
        try { store.Put(editor.Result); Refresh(editor.Result.Id); }
        catch (Exception error) { ShowError(error); }
    }

    private void ShowError(Exception error)
    {
        MessageBox.Show(this, error.Message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
    }
}

internal sealed class PetReminderEditor : PetDialog
{
    private readonly ReminderKind kind;
    private readonly PetReminder original;
    private readonly TextBox subject, time, link;
    private readonly DatePicker date;
    private readonly ComboBox repeat;
    private readonly ReminderRepeat[] choices;
    private readonly TextBlock error;
    internal PetReminder Result { get; private set; }

    internal PetReminderEditor(ReminderKind kind, PetReminder original)
        : base(original == null ? PetReminder.KindLabel(kind) : "编辑提醒", 460, kind == ReminderKind.Task ? 455 : 390)
    {
        this.kind = kind;
        this.original = original;
        MinHeight = 340;
        var root = new DockPanel { Margin = new Thickness(22) };
        Content = root;
        AddDocked(root, Label(PetReminder.KindLabel(kind), 22, true), Dock.Top);
        AddDocked(root, Footer("保存", Save), Dock.Bottom);
        error = Label("", 13, false);
        error.Foreground = ErrorColor;
        AddDocked(root, error, Dock.Bottom);

        var fields = new StackPanel { Margin = new Thickness(0, 9, 0, 0) };
        root.Children.Add(new ScrollViewer { Content = fields, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        subject = AddTextBox(fields, "提醒内容", original == null ? "" : original.Subject);
        subject.MaxLength = 200;
        var start = original != null && original.DueUtc.HasValue ? original.DueUtc.Value.ToLocalTime() : DateTime.Now.AddMinutes(5);
        if (kind == ReminderKind.Countdown)
        {
            time = AddTextBox(fields, "时长（小时:分钟:秒）", PetReminderWindow.FormatTime(original == null
                ? TimeSpan.FromMinutes(25) : original.Duration));
            choices = new[] { ReminderRepeat.None, ReminderRepeat.Interval };
        }
        else
        {
            fields.Children.Add(Label("日期", 13, true));
            date = new DatePicker { SelectedDate = start.Date };
            AutomationProperties.SetName(date, UiText.T("日期"));
            fields.Children.Add(date);
            time = AddTextBox(fields, "时间（24 小时制）", start.ToString("HH:mm", CultureInfo.InvariantCulture));
            choices = new[] { ReminderRepeat.None, ReminderRepeat.Daily, ReminderRepeat.Weekdays, ReminderRepeat.Weekly };
        }
        fields.Children.Add(Label("循环", 13, true));
        repeat = new ComboBox
        {
            ItemsSource = choices.Select(value => UiText.T(PetReminder.RepeatLabel(value))),
            SelectedIndex = Math.Max(0, Array.IndexOf(choices, original == null ? ReminderRepeat.None : original.Repeat))
        };
        AutomationProperties.SetName(repeat, UiText.T("循环"));
        fields.Children.Add(repeat);
        if (kind == ReminderKind.Task)
            link = AddTextBox(fields, "会议或事项网址（可选）", original == null ? "" : original.Link);
        Loaded += (_, __) => subject.Focus();
    }

    private void Save()
    {
        try
        {
            var item = new PetReminder { Kind = kind, Subject = subject.Text.Trim(), Repeat = choices[repeat.SelectedIndex] };
            if (original != null) item.Id = original.Id;
            if (item.Subject.Length == 0) throw new InvalidOperationException(UiText.T("请输入提醒内容。"));
            if (kind == ReminderKind.Countdown)
            {
                int hours, minutes, seconds;
                var parts = time.Text.Trim().Split(':');
                if (parts.Length != 3 || !int.TryParse(parts[0], out hours) || !int.TryParse(parts[1], out minutes) ||
                    !int.TryParse(parts[2], out seconds) || hours < 0 || hours > 8760 ||
                    minutes < 0 || minutes >= 60 || seconds < 0 || seconds >= 60)
                    throw new InvalidOperationException(UiText.T("请输入有效时长，例如 00:25:00。"));
                item.Duration = new TimeSpan(hours, minutes, seconds);
                if (item.Duration == TimeSpan.Zero)
                    throw new InvalidOperationException(UiText.T("请输入有效时长，例如 00:25:00。"));
            }
            else
            {
                DateTime parsed;
                if (!date.SelectedDate.HasValue || !DateTime.TryParseExact(time.Text.Trim(),
                    new[] { "H:mm", "HH:mm", "H:mm:ss", "HH:mm:ss" }, CultureInfo.InvariantCulture,
                    DateTimeStyles.NoCurrentDateDefault, out parsed))
                    throw new InvalidOperationException(UiText.T("请选择日期并输入有效时间，例如 09:30。"));
                item.WallTime = date.SelectedDate.Value.Date + parsed.TimeOfDay;
            }
            if (link != null && !string.IsNullOrWhiteSpace(link.Text))
            {
                string normalized;
                if (!PetShortcut.TryWebsite(link.Text, out normalized))
                    throw new InvalidOperationException(UiText.T("请输入有效的网页地址。"));
                item.Link = normalized;
            }
            item.Schedule(DateTime.UtcNow);
            Result = item;
            DialogResult = true;
        }
        catch (InvalidOperationException failure) { error.Text = failure.Message; }
    }
}
