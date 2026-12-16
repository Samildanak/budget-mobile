using System.Text.Json;

namespace Budget.Mobile.Helpers;

public sealed class CachedEnvelope<T>
{
    public DateTime SavedAtUtc { get; set; }
    public T? Data { get; set; }
}

/// <summary>
/// Cache disque JSON léger (écriture atomique) permettant la lecture hors-ligne
/// lorsque l'API Cloud Run est momentanément injoignable.
/// </summary>
public static class LocalJsonCacheHelper
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    public static void Save<T>(string cacheDirectory, string key, T data, DateTime? utcNow = null)
    {
        if (string.IsNullOrWhiteSpace(cacheDirectory) || string.IsNullOrWhiteSpace(key))
            return;

        try
        {
            Directory.CreateDirectory(cacheDirectory);
            string targetPath = GetCacheFilePath(cacheDirectory, key);
            string tempPath = targetPath + ".tmp";

            var envelope = new CachedEnvelope<T>
            {
                SavedAtUtc = utcNow ?? DateTime.UtcNow,
                Data = data
            };

            string json = JsonSerializer.Serialize(envelope, JsonOptions);
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, targetPath, overwrite: true);
        }
        catch
        {
            // Le cache ne doit jamais bloquer l'application en cas d'erreur I/O
        }
    }

    public static bool TryLoad<T>(string cacheDirectory, string key, out T? data, out DateTime? savedAtUtc)
    {
        data = default;
        savedAtUtc = null;

        if (string.IsNullOrWhiteSpace(cacheDirectory) || string.IsNullOrWhiteSpace(key))
            return false;

        try
        {
            string targetPath = GetCacheFilePath(cacheDirectory, key);
            if (!File.Exists(targetPath))
                return false;

            string json = File.ReadAllText(targetPath);
            var envelope = JsonSerializer.Deserialize<CachedEnvelope<T>>(json, JsonOptions);
            if (envelope == null || envelope.Data == null)
                return false;

            data = envelope.Data;
            savedAtUtc = envelope.SavedAtUtc;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string GetCacheFilePath(string cacheDirectory, string key)
    {
        string safeKey = string.Concat(key.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_'));
        return Path.Combine(cacheDirectory, $"{safeKey}.json");
    }
}
