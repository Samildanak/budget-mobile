using Budget.Mobile.Helpers;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Budget.Mobile.Services;

public enum UpdateCheckStatus
{
    UpdateAvailable,
    UpToDate,
    Unreachable
}

public sealed record UpdateCheckResult(
    UpdateCheckStatus Status,
    string LocalVersionDisplay,
    int LocalVersionCode,
    string? RemoteVersion = null,
    int RemoteVersionCode = 0,
    string? DownloadUrl = null);

public sealed class UpdateCheckService
{
    private const string UpdateServerBaseUrl = "http://192.168.2.63:8080/";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;

    public UpdateCheckService()
    {
        _httpClient = new HttpClient
        {
            BaseAddress = new Uri(UpdateServerBaseUrl),
            Timeout = TimeSpan.FromSeconds(3)
        };
        _httpClient.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue
        {
            NoCache = true,
            NoStore = true
        };
    }

    public (string DisplayVersion, int VersionCode) GetLocalVersionInfo()
    {
        try
        {
            int versionCode = 0;
            if (!int.TryParse(AppInfo.Current.BuildString, out versionCode) || versionCode <= 0)
            {
                var v = AppInfo.Current.Version;
                if (v.Revision > 0)
                    versionCode = v.Revision;
                else if (v.Build > 0)
                    versionCode = v.Build;
            }

            string display = DeviceInfo.Platform == DevicePlatform.WinUI
                ? AppInfo.Current.Version.ToString()
                : AppInfo.Current.VersionString;

            if (string.IsNullOrWhiteSpace(display))
                display = $"1.0.{versionCode}";

            return (display, versionCode);
        }
        catch
        {
            return ("1.0.0", 0);
        }
    }

    public async Task<UpdateCheckResult> CheckForUpdateAsync(CancellationToken cancellationToken = default)
    {
        var (localDisplay, localCode) = GetLocalVersionInfo();

        string? manifestFile = GetManifestFileForCurrentPlatform();
        if (string.IsNullOrEmpty(manifestFile))
            return new UpdateCheckResult(UpdateCheckStatus.UpToDate, localDisplay, localCode);

        try
        {
            long cacheBuster = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            using var response = await _httpClient.GetAsync($"{manifestFile}?t={cacheBuster}", cancellationToken);
            if (!response.IsSuccessStatusCode)
                return new UpdateCheckResult(UpdateCheckStatus.Unreachable, localDisplay, localCode);

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            var remote = await JsonSerializer.DeserializeAsync<RemoteVersionInfo>(stream, JsonOptions, cancellationToken);
            if (remote == null || remote.VersionCode <= 0)
                return new UpdateCheckResult(UpdateCheckStatus.Unreachable, localDisplay, localCode);

            bool isNewer = VersionComparisonHelper.IsRemoteNewer(localDisplay, localCode, remote.Version, remote.VersionCode);
            if (!isNewer)
            {
                return new UpdateCheckResult(
                    UpdateCheckStatus.UpToDate,
                    localDisplay,
                    localCode,
                    remote.Version,
                    remote.VersionCode);
            }

            string fileName = DeviceInfo.Platform == DevicePlatform.Android
                ? (!string.IsNullOrWhiteSpace(remote.ApkFile) ? remote.ApkFile : "BudgetApp.apk")
                : (!string.IsNullOrWhiteSpace(remote.MsixFile) ? remote.MsixFile : "BudgetApp.msix");

            string downloadUrl = new Uri(new Uri(UpdateServerBaseUrl), fileName).ToString();

            return new UpdateCheckResult(
                UpdateCheckStatus.UpdateAvailable,
                localDisplay,
                localCode,
                string.IsNullOrWhiteSpace(remote.Version) ? $"1.0.{remote.VersionCode}" : remote.Version,
                remote.VersionCode,
                downloadUrl);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"UpdateCheckService : serveur injoignable ({ex.Message})");
            return new UpdateCheckResult(UpdateCheckStatus.Unreachable, localDisplay, localCode);
        }
    }

    public async Task<bool> LaunchUpdateAsync(UpdateCheckResult updateInfo)
    {
        if (string.IsNullOrWhiteSpace(updateInfo.DownloadUrl))
            return false;

        try
        {
            if (DeviceInfo.Platform == DevicePlatform.WinUI)
            {
                // Le protocole ms-appinstaller: est désactivé par Microsoft sur Windows.
                // On télécharge donc directement le .msix en local puis on l'ouvre via WinRT LaunchFileAsync.
                try
                {
                    using var downloadClient = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
                    long cacheBuster = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    var msixUrl = $"{updateInfo.DownloadUrl}?t={cacheBuster}";

                    var localDir = Path.Combine(FileSystem.CacheDirectory, "updates");
                    Directory.CreateDirectory(localDir);
                    var localMsixPath = Path.Combine(localDir, "BudgetApp.msix");

                    using (var response = await downloadClient.GetAsync(msixUrl, HttpCompletionOption.ResponseHeadersRead))
                    {
                        response.EnsureSuccessStatusCode();
                        await using var remoteStream = await response.Content.ReadAsStreamAsync();
                        await using var fileStream = File.Create(localMsixPath);
                        await remoteStream.CopyToAsync(fileStream);
                    }

                    bool launched = await Launcher.Default.OpenAsync(new OpenFileRequest
                    {
                        Title = "Mise à jour Budget Tracker",
                        File = new ReadOnlyFile(localMsixPath)
                    });

                    if (launched)
                        return true;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Téléchargement/ouverture MSIX local échoué ({ex.Message}), repli navigateur...");
                }
            }

            // Android (BudgetApp.apk) ou repli navigateur Windows (téléchargement direct BudgetApp.msix)
            return await Launcher.Default.OpenAsync(updateInfo.DownloadUrl);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Erreur lancement mise à jour : {ex.Message}");
            return false;
        }
    }

    private static string? GetManifestFileForCurrentPlatform()
    {
        if (DeviceInfo.Platform == DevicePlatform.Android)
            return "android-version.json";
        if (DeviceInfo.Platform == DevicePlatform.WinUI)
            return "windows-version.json";
        return null;
    }

    private sealed class RemoteVersionInfo
    {
        [JsonPropertyName("version")]
        public string? Version { get; set; }

        [JsonPropertyName("versionCode")]
        public int VersionCode { get; set; }

        [JsonPropertyName("apkFile")]
        public string? ApkFile { get; set; }

        [JsonPropertyName("installerFile")]
        public string? InstallerFile { get; set; }

        [JsonPropertyName("msixFile")]
        public string? MsixFile { get; set; }
    }
}
