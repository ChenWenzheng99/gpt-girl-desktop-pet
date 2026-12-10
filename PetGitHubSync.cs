using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Xml.Linq;

internal sealed class GitHubSnapshot
{
    internal string Sha;
    internal bool RequiresUpgrade;
    internal SyncSnapshot Snapshot;
}

internal sealed class GitHubSyncClient
{
    internal const string Repository = "gpt-girl-desktop-pet-sync";
    private const string RecordFile = "desktop-pet-sync-v1.xml";
    private static readonly Regex LoginPattern = new Regex(@"^[A-Za-z0-9][A-Za-z0-9-]{0,38}$", RegexOptions.CultureInvariant);
    private static readonly Regex ShaPattern = new Regex(@"^[a-f0-9]{40}$", RegexOptions.CultureInvariant);
    private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 3000000 };
    private readonly string executable;

    internal GitHubSyncClient(string profileDirectory)
    {
        var candidates = new[]
        {
            Path.Combine(profileDirectory, @"Tools\gh.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"GitHub CLI\gh.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"GitHub CLI\gh.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WinGet\Links\gh.exe")
        };
        foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
        {
            string root = folder.Trim().Trim('"');
            if (!Path.IsPathRooted(root)) continue;
            try
            {
                var candidate = Path.Combine(root, "gh.exe");
                if (File.Exists(candidate)) { executable = candidate; return; }
            }
            catch (ArgumentException) { }
        }
        foreach (string candidate in candidates)
            if (File.Exists(candidate)) { executable = candidate; return; }
        throw new InvalidOperationException(UiText.T("需要先安装 Windows 版 GitHub CLI。"));
    }

    internal void OpenLogin()
    {
        using (Process.Start(new ProcessStartInfo(executable, "auth login --hostname github.com --web")
        {
            UseShellExecute = true
        })) { }
    }

    internal string Account()
    {
        var answer = Api("user");
        var login = answer == null ? null : StringValue(answer, "login");
        if (login == null || !LoginPattern.IsMatch(login))
            throw new InvalidOperationException(UiText.T("请先用 Windows 版 GitHub CLI 登录。"));
        return login;
    }

    internal void Prepare(string account)
    {
        CheckAccount(account);
        var path = RepoPath(account);
        var repo = Api(path, allowMissing: true);
        if (repo == null)
        {
            repo = Api("user/repos", new Dictionary<string, object>
            {
                { "name", Repository }, { "private", true }, { "auto_init", true },
                { "description", "Private synchronization storage for GPT Girl Desktop Pet" }
            }, method: "POST");
        }
        VerifyPrivate(account, repo);
    }

    internal GitHubSnapshot Read(string account)
    {
        CheckAccount(account);
        var path = RepoPath(account);
        VerifyPrivate(account, Api(path));
        var file = Api(path + "/contents/" + RecordFile, allowMissing: true);
        if (file == null) return new GitHubSnapshot { Snapshot = new SyncSnapshot() };

        string hash = StringValue(file, "sha");
        string encoded = StringValue(file, "content");
        if (hash == null || !ShaPattern.IsMatch(hash) || encoded == null || StringValue(file, "encoding") != "base64")
            throw new InvalidDataException(UiText.T("同步数据格式不受支持。"));
        var bytes = Convert.FromBase64String(encoded);
        using (var stream = new MemoryStream(bytes))
        {
            XElement root = LocalSyncStore.Parse(stream);
            return new GitHubSnapshot
            {
                Sha = hash, RequiresUpgrade = SyncSnapshot.IsLegacy(root), Snapshot = SyncSnapshot.FromXml(root)
            };
        }
    }

    internal void Write(string account, string expectedSha, SyncSnapshot snapshot)
    {
        CheckAccount(account);
        var path = RepoPath(account);
        VerifyPrivate(account, Api(path));
        byte[] bytes = Encoding.UTF8.GetBytes(snapshot.ToXml().ToString(SaveOptions.DisableFormatting));
        if (bytes.Length > 900000)
            throw new InvalidDataException(UiText.T("同步数据超过 GitHub 单文件同步上限。"));
        var payload = new Dictionary<string, object>
        {
            { "message", "Sync desktop pet settings and reminders" }, { "content", Convert.ToBase64String(bytes) }
        };
        if (expectedSha != null) payload.Add("sha", expectedSha);
        Api(path + "/contents/" + RecordFile, payload, method: "PUT");
    }

    private void CheckAccount(string account)
    {
        if (!string.Equals(account, Account(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(UiText.T("GitHub CLI 当前账号与你连接的同步账号不同。"));
    }

    internal static bool IsLogin(string login)
    {
        return login != null && LoginPattern.IsMatch(login);
    }

    private static string RepoPath(string login)
    {
        if (!IsLogin(login))
            throw new InvalidDataException(UiText.T("本机同步数据无法读取。"));
        return "repos/" + login + "/" + Repository;
    }

    private static void VerifyPrivate(string account, IDictionary<string, object> repo)
    {
        object owner, visible;
        if (repo == null || !repo.TryGetValue("owner", out owner) || !repo.TryGetValue("private", out visible) ||
            !Equals(visible, true) || StringValue(repo, "visibility") != "private" ||
            !string.Equals(StringValue(owner as IDictionary<string, object>, "login"), account, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(UiText.T("同步仓库必须是当前账号拥有的私有仓库。"));
    }

    private static string StringValue(IDictionary<string, object> result, string key)
    {
        object value;
        return result != null && result.TryGetValue(key, out value) ? value as string : null;
    }

    private IDictionary<string, object> Api(string path, IDictionary<string, object> payload = null,
        string method = null, bool allowMissing = false)
    {
        string arguments = "api --hostname github.com " + path;
        if (method != null) arguments += " --method " + method + " --input -";
        var options = new ProcessStartInfo(executable, arguments)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = payload != null, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        foreach (string name in new[] { "GH_TOKEN", "GITHUB_TOKEN", "GH_ENTERPRISE_TOKEN", "GITHUB_ENTERPRISE_TOKEN", "GH_HOST", "GH_DEBUG" })
            options.EnvironmentVariables.Remove(name);
        options.EnvironmentVariables["GH_PROMPT_DISABLED"] = "true";
        try
        {
            using (var process = Process.Start(options))
            {
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                if (payload != null)
                {
                    process.StandardInput.Write(json.Serialize(payload));
                    process.StandardInput.Close();
                }
                if (!process.WaitForExit(25000))
                {
                    try { process.Kill(); } catch (InvalidOperationException) { }
                    throw new TimeoutException(UiText.T("连接 GitHub 超时，请稍后重试。"));
                }
                if (process.ExitCode == 0)
                    return json.Deserialize<Dictionary<string, object>>(output.GetAwaiter().GetResult());
                string message = error.GetAwaiter().GetResult();
                if (allowMissing && message.Contains("HTTP 404")) return null;
                if (message.Contains("HTTP 409") || method == "PUT" && message.Contains("HTTP 422") &&
                    message.IndexOf("sha", StringComparison.OrdinalIgnoreCase) >= 0)
                    throw new SyncConflictException();
                if (message.Contains("HTTP 401") || message.IndexOf("gh auth login", StringComparison.OrdinalIgnoreCase) >= 0)
                    throw new InvalidOperationException(UiText.T("请先用 Windows 版 GitHub CLI 登录。"));
                throw new IOException(UiText.T("GitHub 同步失败，请检查网络与私有仓库权限。"));
            }
        }
        catch (Win32Exception)
        {
            throw new InvalidOperationException(UiText.T("无法启动 GitHub CLI。"));
        }
    }
}

internal sealed class SyncConflictException : Exception
{
    internal SyncConflictException() : base(UiText.T("另一台设备正在同步，请稍后重试。")) { }
}
