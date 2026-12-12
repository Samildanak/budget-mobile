namespace Budget.Mobile.Helpers;

public static class PdfPickerHelper
{
    public static async Task<(string LocalPath, string DisplayFileName)?> PickPdfAsync()
    {
        var pdfFileType = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
        {
            { DevicePlatform.WinUI, new[] { ".pdf" } },
            { DevicePlatform.Android, new[] { "application/pdf" } },
            { DevicePlatform.iOS, new[] { "com.adobe.pdf" } },
            { DevicePlatform.MacCatalyst, new[] { "com.adobe.pdf" } }
        });

        var result = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Sélectionner un relevé bancaire PDF",
            FileTypes = pdfFileType
        });

        if (result == null)
            return null;

        string displayFileName = string.IsNullOrWhiteSpace(result.FileName)
            ? "releve.pdf"
            : result.FileName;

        // Sur Android (SAF / content://), result.FullPath n'est pas toujours un chemin lisible directement par File.OpenRead.
        // On copie donc dans le cache local via OpenReadAsync() dès que la plateforme est mobile ou que le chemin direct n'existe pas.
        if (DeviceInfo.Platform == DevicePlatform.Android ||
            string.IsNullOrWhiteSpace(result.FullPath) ||
            !File.Exists(result.FullPath))
        {
            string cacheDir = Path.Combine(FileSystem.CacheDirectory, "pdf_imports");
            Directory.CreateDirectory(cacheDir);

            // Nettoyage des anciens imports temporaires (> 1 jour)
            try
            {
                foreach (var oldFile in Directory.GetFiles(cacheDir, "*.pdf"))
                {
                    if (File.GetLastWriteTimeUtc(oldFile) < DateTime.UtcNow.AddDays(-1))
                        File.Delete(oldFile);
                }
            }
            catch
            {
                // Non bloquant
            }

            string localPath = Path.Combine(cacheDir, $"import_{Guid.NewGuid():N}.pdf");
            await using var sourceStream = await result.OpenReadAsync();
            await using var destStream = File.Create(localPath);
            await sourceStream.CopyToAsync(destStream);

            return (localPath, displayFileName);
        }

        return (result.FullPath, displayFileName);
    }
}
