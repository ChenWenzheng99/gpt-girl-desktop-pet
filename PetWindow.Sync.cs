using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Windows.Controls;
using System.Xml.Linq;

internal sealed partial class PetWindow
{
    private LocalSyncStore syncFiles;
    private XElement syncMetadata;
    private PetSyncWindow syncWindow;
    private DispatcherTimer syncTimer;
    private Style syncMenuStyle;
    private bool syncBusy, syncRefreshPending;
    private volatile bool syncClosing;
    private string syncStatus;
    private DateTime nextSync;

    private string SyncAccount { get { return (string)(syncMetadata == null ? null : syncMetadata.Attribute("account")); } }
    private bool SyncEnabled { get { return syncMetadata != null && (bool?)syncMetadata.Attribute("enabled") == true; } }
    private bool SyncAutomatic { get { return syncMetadata != null && (bool?)syncMetadata.Attribute("auto") == true; } }

    private void RestoreSyncFiles()
    {
        syncFiles = new LocalSyncStore(settingsStore.FilePath);
        try
        {
            syncFiles.Recover();
            syncMetadata = syncFiles.Metadata;
        }
        catch (Exception error) { syncStatus = error.Message; }
    }

    private void InitializeSync(Style menuStyle)
    {
        syncMenuStyle = menuStyle;
        nextSync = DateTime.UtcNow.AddSeconds(2);
        syncTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        syncTimer.Tick += (_, __) =>
        {
            RefreshSyncedSettings();
            if (SyncEnabled && SyncAutomatic && !syncBusy && !settingsOpen && DateTime.UtcNow >= nextSync)
                StartSync();
        };
        if (SyncEnabled) syncTimer.Start();
        Closing += (_, __) =>
        {
            syncClosing = true;
            syncTimer.Stop();
        };
    }

    private void OpenSyncWindow()
    {
        if (syncWindow != null) { syncWindow.Activate(); return; }
        syncWindow = new PetSyncWindow(
            () => RunMenuAction(() => CreateGitHubClient().OpenLogin()),
            ConnectSyncAccount, StartSync, DisconnectSync, ChangeAutoSync,
            () => OpenWebsite("https://cli.github.com/")) { Owner = this };
        syncWindow.Closed += (_, __) => syncWindow = null;
        RenderSync();
        syncWindow.Show();
    }

    private GitHubSyncClient CreateGitHubClient()
    {
        return new GitHubSyncClient(settingsStore.ProfileDirectory);
    }

    private async void ConnectSyncAccount()
    {
        if (syncBusy || SyncEnabled) return;
        SetSyncStatus(true, UiText.T("正在检查 GitHub 账号…"));
        try
        {
            var client = CreateGitHubClient();
            string account = await Task.Run(() => client.Account());
            if (syncClosing || syncWindow == null) return;
            string consent = string.Format(UiText.T("将全局设置、网址、待办和闹钟同步到 @{0} 的私有仓库。应用快捷项保存在本机。是否启用？"), account);
            if (MessageBox.Show(syncWindow, consent, UiText.T("GitHub 同步"), MessageBoxButton.YesNo) != MessageBoxResult.Yes)
            {
                syncStatus = null;
                return;
            }
            await Task.Run(() => client.Prepare(account));
            if (syncClosing) return;
            XElement connected = string.Equals(account, SyncAccount, StringComparison.OrdinalIgnoreCase)
                ? new XElement(syncMetadata)
                : new XElement("GitHubSync", new XAttribute("account", account),
                    new XAttribute("device", Guid.NewGuid().ToString("N")));
            connected.SetAttributeValue("enabled", true);
            connected.SetAttributeValue("auto", true);
            syncFiles.Remember(connected);
            syncMetadata = connected;
            syncTimer.Start();
            await Synchronize(client);
        }
        catch (Exception error) { syncStatus = error.Message; }
        finally { SetSyncStatus(false, syncStatus); }
    }

    private async void StartSync()
    {
        if (syncBusy || !SyncEnabled || syncClosing) return;
        SetSyncStatus(true, UiText.T("正在同步…"));
        try { await Synchronize(CreateGitHubClient()); }
        catch (Exception error) { syncStatus = error.Message; }
        finally { SetSyncStatus(false, syncStatus); }
    }

    private async Task Synchronize(GitHubSyncClient client)
    {
        string account = SyncAccount;
        string device = (string)syncMetadata.Attribute("device");
        Guid parsed;
        if (!Guid.TryParseExact(device, "N", out parsed))
            throw new InvalidOperationException(UiText.T("本机同步数据无法读取。"));

        for (int attempt = 0; ; attempt++)
        {
            var cloud = await Task.Run(() => client.Read(account));
            SyncSnapshot merged;
            do
            {
                if (syncClosing) return;
                merged = await Dispatcher.InvokeAsync(() => settingsOpen ? null : ApplySyncSnapshot(device, cloud.Snapshot));
                if (merged == null) await Task.Delay(350);
            } while (merged == null);
            XElement mergedXml = merged.ToXml();
            try
            {
                if (cloud.RequiresUpgrade || !XElement.DeepEquals(cloud.Snapshot.ToXml(), mergedXml))
                    await Task.Run(() => client.Write(account, cloud.Sha, merged));
                break;
            }
            catch (SyncConflictException)
            {
                if (attempt >= 3) throw;
            }
            await Task.Delay(300 * (attempt + 1));
        }
        if (syncClosing) return;
        await Dispatcher.InvokeAsync(() =>
        {
            var receipt = new XElement(syncMetadata);
            receipt.SetAttributeValue("last", DateTime.UtcNow.Ticks);
            syncFiles.Remember(receipt);
            syncMetadata = receipt;
            syncStatus = null;
        });
    }

    private SyncSnapshot ApplySyncSnapshot(string device, SyncSnapshot cloud)
    {
        XElement previous = syncMetadata.Element("Sync");
        var baseline = SyncSnapshot.FromXml(previous);
        var local = syncFiles.Capture(baseline, device);
        // Prefer the cloud for preferences this device has never seen.
        var merged = local.Merge(cloud, baseline);
        XElement mergedXml = merged.ToXml();
        if (XElement.DeepEquals(baseline.ToXml(), mergedXml) && XElement.DeepEquals(local.ToXml(), mergedXml))
            return merged;

        var updated = new XElement(syncMetadata);
        updated.RemoveNodes();
        updated.Add(mergedXml);
        syncFiles.Apply(updated);
        syncMetadata = updated;
        reminderStore = new ReminderStore(settingsStore.ProfileDirectory);
        reminderStoreError = null;
        if (!reminderTimer.IsEnabled) reminderTimer.Start();
        if (isReminderBoard && currentReminder != null && !reminderStore.Alerts().Any(alert =>
            alert.Id == currentReminder.Id && alert.DueUtc == currentReminder.DueUtc))
            LowerBoard();
        syncRefreshPending = true;
        RefreshSyncedSettings();
        return merged;
    }

    private void RefreshSyncedSettings()
    {
        if (!syncRefreshPending || settingsOpen || BoardVisible || pressed || dragging || quickPromptOpen) return;
        syncRefreshPending = false;
        NativeRectangle rectangle;
        var handle = new WindowInteropHelper(this).Handle;
        NativeRectangle? anchor = GetWindowRect(handle, out rectangle) ? (NativeRectangle?)rectangle : null;
        settings = settingsStore.Load();
        hoverEnabled = settings.HoverAnimations;
        Topmost = settings.OnTop;
        ApplyLanguage();
        ApplyAppearance(settings, anchor);
        PopulateCustomMenu(syncMenuStyle);
    }

    private void DisconnectSync()
    {
        if (syncBusy || !SyncEnabled) return;
        RunMenuAction(() =>
        {
            var disabled = new XElement(syncMetadata);
            disabled.SetAttributeValue("enabled", false);
            syncFiles.Remember(disabled);
            syncMetadata = disabled;
            syncStatus = null;
            RenderSync();
        });
    }

    private void ChangeAutoSync(bool enabled)
    {
        if (syncBusy || !SyncEnabled) return;
        RunMenuAction(() =>
        {
            var next = new XElement(syncMetadata);
            next.SetAttributeValue("auto", enabled);
            syncFiles.Remember(next);
            syncMetadata = next;
            nextSync = DateTime.UtcNow.AddSeconds(90);
        });
        RenderSync();
    }

    private void SetSyncStatus(bool busy, string message)
    {
        syncBusy = busy;
        syncStatus = message;
        if (!busy) nextSync = DateTime.UtcNow.AddSeconds(90);
        RenderSync();
    }

    private void RenderSync()
    {
        if (syncWindow == null) return;
        string message = syncStatus;
        long? last = syncMetadata == null ? null : (long?)syncMetadata.Attribute("last");
        if (message == null && SyncEnabled && last.HasValue && last > 0 && last < DateTime.MaxValue.Ticks)
            message = string.Format(UiText.T("上次同步 {0:g}"), new DateTime(last.Value, DateTimeKind.Utc).ToLocalTime());
        syncWindow.Render(SyncAccount, SyncEnabled, SyncAutomatic, syncBusy, message ?? "");
    }
}
