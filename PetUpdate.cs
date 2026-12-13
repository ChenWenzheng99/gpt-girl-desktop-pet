using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Cache;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

[assembly: AssemblyVersion("1.5.2.0")]

internal sealed class PetUpdate
{
    private const string ReleasesUrl = "https://github.com/ChenWenzheng99/gpt-girl-desktop-pet/releases/";
    private const string Executable = "GPT-Girl-Desktop-Pet.exe";
    private const int ChecksumFileLimit = 64 * 1024;
    private const long PackageLimit = 128L * 1024 * 1024;
    private const long ExpandedLimit = 256L * 1024 * 1024;
    private static readonly string[] PackageFiles =
    {
        Executable, "LICENSE-Artwork.txt", "scripts/Install.ps1",
        "mail/Enable-MailReminders.cmd", "mail/Register-MailBridge.ps1", "mail/GPT-Girl-Mail-Reminders.xpi",
        "browser/Enable-ChatGPT-Tasks.cmd", "browser/Register-ChatGptTaskBridge.ps1",
        "browser/chatgpt-tasks/manifest.json", "browser/chatgpt-tasks/background.js",
        "browser/chatgpt-tasks/popup.html", "browser/chatgpt-tasks/popup.js"
    };

    internal static readonly Version InstalledVersion =
        new Version(typeof(PetUpdate).Assembly.GetName().Version.ToString(3));

    internal readonly Version Version;
    private readonly string digest;

    private PetUpdate(Version version, string digest)
    {
        Version = version;
        this.digest = digest;
    }

    private string PackageName { get { return PackageNameFor(Version); } }

    private static string PackageNameFor(Version version)
    {
        return "GPT-Girl-Desktop-Pet-v" + version.ToString(3) + "-win.zip";
    }

    internal static Task<PetUpdate> CheckAsync()
    {
        return Task.Run(() =>
        {
            Version version;
            // A cache can retain the previous release redirect even when a client requests revalidation.
            var latestUrl = new Uri(ReleasesUrl + "latest?check=" + DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture));
            using (var response = (HttpWebResponse)Request(latestUrl, "text/html").GetResponse())
            {
                if ((int)response.StatusCode < 300 || (int)response.StatusCode >= 400)
                    throw new InvalidDataException(UiText.T("GitHub 返回了无法识别的正式版本。"));
                version = ReadReleaseVersion(response.Headers["Location"], InstalledVersion);
            }
            if (version == null)
                return null;

            using (var response = OpenReleaseAsset(version, "SHA256SUMS.txt"))
            using (var stream = response.GetResponseStream())
            using (var checksums = new MemoryStream())
            {
                CopyLimited(stream, checksums, ChecksumFileLimit);
                return ReadChecksums(version, Encoding.UTF8.GetString(checksums.ToArray()));
            }
        });
    }

    internal static Version ReadReleaseVersion(string location, Version installedVersion)
    {
        var baseUri = new Uri(ReleasesUrl);
        Uri target;
        Version version;
        if (string.IsNullOrEmpty(location) || !Uri.TryCreate(baseUri, location, out target) ||
            !target.AbsoluteUri.StartsWith(ReleasesUrl + "tag/v", StringComparison.Ordinal) ||
            !System.Version.TryParse(target.Segments.Last().TrimStart('v'), out version) ||
            version.Build < 0 || version.Revision >= 0 || target.AbsoluteUri != ReleasesUrl + "tag/v" + version.ToString(3))
            throw new InvalidDataException(UiText.T("GitHub 返回了无法识别的正式版本。"));

        return version > installedVersion ? version : null;
    }

    internal static PetUpdate ReadChecksums(Version version, string checksums)
    {
        var pattern = @"(?m)^([a-fA-F0-9]{64})[ \t]+\*?" + Regex.Escape(PackageNameFor(version)) + @"\r?$";
        var lines = Regex.Matches(checksums, pattern, RegexOptions.CultureInvariant);
        if (lines.Count != 1)
            throw new InvalidDataException(UiText.T("该版本缺少有效的 Windows 更新包或校验值。"));

        return new PetUpdate(version, lines[0].Groups[1].Value);
    }

    internal Task<PreparedPetUpdate> PrepareAsync(IProgress<int> progress)
    {
        return Task.Run(() =>
        {
            string executablePath = typeof(PetUpdate).Assembly.Location;
            if (!string.Equals(Path.GetFileName(executablePath), Executable, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(UiText.T("请将桌宠程序恢复为 GPT-Girl-Desktop-Pet.exe 后再更新。"));

            var prepared = new PreparedPetUpdate(Path.GetDirectoryName(executablePath));
            try
            {
                Directory.CreateDirectory(prepared.DirectoryPath);
                var archivePath = Path.Combine(prepared.DirectoryPath, "update.zip");
                Download(archivePath, progress);
                VerifyAndExtract(archivePath, prepared.DirectoryPath);
                File.Delete(archivePath);
                using (var script = typeof(PetUpdate).Assembly.GetManifestResourceStream("PetApp.ApplyUpdate.ps1"))
                using (var file = File.Create(prepared.ScriptPath))
                    script.CopyTo(file);
                return prepared;
            }
            catch
            {
                prepared.Dispose();
                throw;
            }
        });
    }

    private void Download(string path, IProgress<int> progress)
    {
        using (var response = OpenReleaseAsset(Version, PackageName))
        using (var stream = response.GetResponseStream())
        using (var file = new FileStream(path, FileMode.CreateNew))
        {
            var size = response.ContentLength;
            if (size == 0 || size > PackageLimit)
                throw new InvalidDataException(UiText.T("更新包大小无效。"));
            int lastPercent = 0;
            long count = CopyLimited(stream, file, size > 0 ? size : PackageLimit, bytes =>
            {
                if (size <= 0)
                    return;
                int percent = Math.Min(99, (int)(bytes * 100 / size));
                if (percent != lastPercent)
                {
                    lastPercent = percent;
                    progress.Report(percent);
                }
            });
            if (count == 0 || (size > 0 && count != size))
                throw new InvalidDataException(UiText.T("更新包下载不完整。"));
        }
        progress.Report(100);
    }

    private static HttpWebResponse OpenReleaseAsset(Version version, string filename)
    {
        Uri url = new Uri(ReleasesUrl + "download/v" + version.ToString(3) + "/" + filename);
        for (int redirect = 0; redirect < 5; redirect++)
        {
            var response = (HttpWebResponse)Request(url, "application/octet-stream").GetResponse();
            if (response.StatusCode == HttpStatusCode.OK)
                return response;

            using (response)
            {
                Uri next;
                var location = response.Headers["Location"];
                if ((int)response.StatusCode < 300 || (int)response.StatusCode >= 400 ||
                    string.IsNullOrEmpty(location) || !Uri.TryCreate(url, location, out next) ||
                    next.Scheme != Uri.UriSchemeHttps || !next.IsDefaultPort || next.UserInfo.Length != 0 ||
                    (next.Host != "github.com" && next.Host != "release-assets.githubusercontent.com" &&
                     next.Host != "objects.githubusercontent.com" && next.Host != "github-releases.githubusercontent.com"))
                    break;
                url = next;
            }
        }
        throw new InvalidDataException(UiText.T("更新下载地址无效。"));
    }

    internal void VerifyAndExtract(string archivePath, string destination)
    {
        using (var sha256 = SHA256.Create())
        using (var file = File.OpenRead(archivePath))
        {
            var actual = BitConverter.ToString(sha256.ComputeHash(file)).Replace("-", "");
            if (!string.Equals(digest, actual, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(UiText.T("更新包的 SHA-256 校验失败。"));

            file.Position = 0;
            using (var archive = new ZipArchive(file, ZipArchiveMode.Read))
            {
                long expanded = 0;
                foreach (var name in PackageFiles)
                {
                    var entries = archive.Entries.Where(candidate => candidate.FullName == name).ToArray();
                    if (entries.Length != 1 || entries[0].Length <= 0 || entries[0].Length > ExpandedLimit - expanded)
                        throw new InvalidDataException(UiText.T("更新包内的文件缺失或无效。"));
                    var entry = entries[0];
                    expanded += entry.Length;
                    var target = Path.Combine(destination, name.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    using (var input = entry.Open())
                    using (var output = new FileStream(target, FileMode.CreateNew))
                        if (CopyLimited(input, output, entry.Length) != entry.Length)
                            throw new InvalidDataException(UiText.T("更新包内的文件缺失或无效。"));
                }
            }
        }
        var version = AssemblyName.GetAssemblyName(Path.Combine(destination, Executable)).Version;
        if (version.Revision != 0 || version.ToString(3) != Version.ToString(3))
            throw new InvalidDataException(UiText.T("程序版本与发布信息不符。"));
    }

    private static HttpWebRequest Request(Uri url, string accept)
    {
        var request = (HttpWebRequest)WebRequest.Create(url);
        request.AllowAutoRedirect = false;
        request.CachePolicy = new RequestCachePolicy(RequestCacheLevel.NoCacheNoStore);
        request.UserAgent = "GPT-Girl-Desktop-Pet/" + InstalledVersion;
        request.Accept = accept;
        request.Timeout = 15000;
        request.ReadWriteTimeout = 15000;
        return request;
    }

    private static long CopyLimited(Stream input, Stream output, long limit, Action<long> progress = null)
    {
        var timer = Stopwatch.StartNew();
        var buffer = new byte[64 * 1024];
        long total = 0;
        int count;
        while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
        {
            total += count;
            if (total > limit)
                throw new InvalidDataException(UiText.T("更新数据超过预期大小。"));
            if (timer.Elapsed > TimeSpan.FromMinutes(5))
                throw new TimeoutException(UiText.T("下载更新超时，请重试。"));
            output.Write(buffer, 0, count);
            if (progress != null)
                progress(total);
        }
        return total;
    }

}

internal sealed class PreparedPetUpdate : IDisposable
{
    internal readonly string DirectoryPath = Path.Combine(Path.GetTempPath(), "GptGirlUpdate-" + Guid.NewGuid().ToString("N"));
    private readonly string installDirectory;
    private bool handedOff;

    internal PreparedPetUpdate(string installDirectory)
    {
        this.installDirectory = installDirectory;
    }

    internal string ScriptPath { get { return Path.Combine(DirectoryPath, "ApplyUpdate.ps1"); } }

    internal void Start()
    {
        var powershell = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
            @"WindowsPowerShell\v1.0\powershell.exe");
        var arguments = "-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + ScriptPath +
            "\" -InstallDirectory \"" + Path.Combine(installDirectory, ".") + "\" -Language " + UiText.Language;
        using (var process = Process.Start(new ProcessStartInfo(powershell, arguments)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.System)
        }))
        {
            if (process == null)
                throw new InvalidOperationException(UiText.T("无法启动更新程序。"));
            handedOff = true;
        }
    }

    public void Dispose()
    {
        if (handedOff)
            return;
        try { Directory.Delete(DirectoryPath, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
