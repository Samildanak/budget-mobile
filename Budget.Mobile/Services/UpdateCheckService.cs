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

            bool isNewer = IsRemoteNewer(localDisplay, localCode, remote.Version, remote.VersionCode);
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
                : (!string.IsNullOrWhiteSpace(remote.InstallerFile) ? remote.InstallerFile : "BudgetApp.appinstaller");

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
                // Ouvre directement le programme d'installation natif Windows App Installer
                var appInstallerUri = $"ms-appinstaller:?source={updateInfo.DownloadUrl}";
                try
                {
                    if (await Launcher.Default.OpenAsync(appInstallerUri))
                        return true;
                }
                catch
                {
                    // Repli vers le navigateur par défaut ci-dessous
                }
            }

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

    private static bool IsRemoteNewer(string localDisplay, int localCode, string? remoteVersion, int remoteCode)
    {
        if (localCode > 0 && remoteCode > 0)
            return remoteCode > localCode;

        if (Version.TryParse(localDisplay, out var vLocal) &&
            Version.TryParse(remoteVersion, out var vRemote))
        {
            return vRemote > vLocal;
        }

        return false;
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
    }
}
