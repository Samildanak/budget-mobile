using System.Text;

namespace Budget.Mobile.Helpers;

public static class FileExportHelper
{
    /// <summary>
    /// Enregistre un fichier texte (CSV ou JSON) et l'ouvre (Windows) ou lance la feuille de partage native (Android).
    /// </summary>
    public static async Task<(bool Success, string? FilePath, string? ErrorMessage)> SaveAndShareTextFileAsync(
        string fileName,
        string content,
        string shareTitle)
    {
        try
        {
            string targetDir;

#if WINDOWS
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            targetDir = !string.IsNullOrWhiteSpace(docs)
                ? Path.Combine(docs, "BudgetApp")
                : Path.Combine(FileSystem.CacheDirectory, "exports");
#else
            targetDir = Path.Combine(FileSystem.CacheDirectory, "exports");
#endif

            Directory.CreateDirectory(targetDir);
            string fullPath = Path.Combine(targetDir, fileName);

            await File.WriteAllTextAsync(fullPath, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

#if WINDOWS
            try
            {
                await Launcher.Default.OpenAsync(new OpenFileRequest(shareTitle, new ReadOnlyFile(fullPath)));
            }
            catch
            {
                // Même si aucune app par défaut n'ouvre le fichier, le fichier est bien enregistré dans Documents\BudgetApp
            }
#else
            await Share.Default.RequestAsync(new ShareFileRequest
            {
                Title = shareTitle,
                File = new ShareFile(fullPath)
            });
#endif

            return (true, fullPath, null);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Erreur SaveAndShareTextFileAsync : {ex.Message}");
            return (false, null, $"Impossible d'exporter le fichier : {ex.Message}");
        }
    }
}
