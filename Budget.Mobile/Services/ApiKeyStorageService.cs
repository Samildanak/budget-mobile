using System.Text;
#if WINDOWS
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Security.Cryptography.DataProtection;
#endif

namespace Budget.Mobile.Services;

public sealed class ApiKeyStorageService
{
    private const string StorageKey = "budget_api_key";

    private readonly SemaphoreSlim _lock = new(1, 1);
    private string? _cachedKey;
    private bool _isLoaded;

    public async Task<string?> GetApiKeyAsync()
    {
        if (_isLoaded)
            return _cachedKey;

        await _lock.WaitAsync();
        try
        {
            if (_isLoaded)
                return _cachedKey;

            _cachedKey = await ReadFromSecureStorageAsync();
            _isLoaded = true;
            return _cachedKey;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task<bool> HasApiKeyAsync()
    {
        var key = await GetApiKeyAsync();
        return !string.IsNullOrWhiteSpace(key);
    }

    public async Task SetApiKeyAsync(string apiKey)
    {
        var trimmed = (apiKey ?? string.Empty).Trim();
        await _lock.WaitAsync();
        try
        {
            await WriteToSecureStorageAsync(trimmed);
            _cachedKey = string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
            _isLoaded = true;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async Task ClearApiKeyAsync()
    {
        await _lock.WaitAsync();
        try
        {
            try
            {
                SecureStorage.Default.Remove(StorageKey);
            }
            catch
            {
                // Peut échouer sur Windows non packagé : nettoyé via fallback ci-dessous
            }

#if WINDOWS
            var fallbackPath = GetWindowsFallbackPath();
            if (File.Exists(fallbackPath))
                File.Delete(fallbackPath);
#endif

            _cachedKey = null;
            _isLoaded = true;
        }
        finally
        {
            _lock.Release();
        }
    }

    private static async Task<string?> ReadFromSecureStorageAsync()
    {
        try
        {
            var value = await SecureStorage.Default.GetAsync(StorageKey);
            if (!string.IsNullOrWhiteSpace(value))
                return value.Trim();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"SecureStorage.GetAsync indisponible ({ex.Message}), tentative fallback...");
        }

#if WINDOWS
        try
        {
            var path = GetWindowsFallbackPath();
            if (!File.Exists(path))
                return null;

            var protectedBytes = await File.ReadAllBytesAsync(path);
            if (protectedBytes.Length == 0)
                return null;

            var provider = new DataProtectionProvider("LOCAL=user");
            var unprotectedBuffer = await provider.UnprotectAsync(protectedBytes.AsBuffer());
            var plainText = Encoding.UTF8.GetString(unprotectedBuffer.ToArray()).Trim();
            return string.IsNullOrWhiteSpace(plainText) ? null : plainText;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Fallback DPAPI lecture échoué : {ex.Message}");
        }
#endif

        return null;
    }

    private static async Task WriteToSecureStorageAsync(string value)
    {
        try
        {
            await SecureStorage.Default.SetAsync(StorageKey, value);
            return;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"SecureStorage.SetAsync indisponible ({ex.Message}), utilisation fallback DPAPI...");
        }

#if WINDOWS
        var path = GetWindowsFallbackPath();
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var provider = new DataProtectionProvider("LOCAL=user");
        var plainBytes = Encoding.UTF8.GetBytes(value);
        var protectedBuffer = await provider.ProtectAsync(plainBytes.AsBuffer());
        await File.WriteAllBytesAsync(path, protectedBuffer.ToArray());
#else
        throw new InvalidOperationException("Impossible d'enregistrer la clé API dans le stockage sécurisé de cet appareil.");
#endif
    }

#if WINDOWS
    private static string GetWindowsFallbackPath()
        => Path.Combine(FileSystem.AppDataDirectory, "api_key.dpapi");
#endif
}
