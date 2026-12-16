using System.Globalization;
using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using Xunit;

namespace Budget.Mobile.Tests;

public sealed class CsvAndOfflineCacheTests
{
    [Fact]
    public void BuildTransactionsCsv_ProducesExcelFrenchBomSemicolonSignedAmountsAndEscaping()
    {
        var items = new List<Depense>
        {
            new()
            {
                Id = 1,
                Date_Depense = new DateTime(2026, 12, 5),
                Description = "Épicerie; \"Maxi\"",
                Categorie = TypeCategorie.Alimentation,
                Montant = 42.50m,
                Est_Revenu = false,
                Est_Fantome = false
            },
            new()
            {
                Id = 2,
                Date_Depense = new DateTime(2026, 12, 10),
                Description = "=CMD()",
                Categorie = TypeCategorie.Salaire,
                Montant = 2500.00m,
                Est_Revenu = true,
                Est_Fantome = true
            }
        };

        string csv = CsvExportHelper.BuildTransactionsCsv(items, new CultureInfo("fr-CA"));

        Assert.StartsWith("\uFEFFDate;Description;Catégorie;Type;Fantôme;Montant", csv);

        var lines = csv.TrimStart('\uFEFF').Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length);

        // Ligne 1 : échappement ';' et '"' + montant négatif
        Assert.Equal("2026-12-05;\"Épicerie; \"\"Maxi\"\"\";Alimentation;Dépense;Non;-42,50", lines[1]);

        // Ligne 2 : neutralisation injection formule Excel + revenu positif + fantôme Oui
        Assert.Equal("2026-12-10;'=CMD();Salaire / Revenus;Revenu;Oui;2500,00", lines[2]);
    }

    [Fact]
    public void LocalJsonCacheHelper_SaveAndLoadRoundTrip_AndHandlesCorruptFileGracefully()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"budget-cache-test-{Guid.NewGuid():N}");
        try
        {
            var expectedTime = new DateTime(2026, 12, 15, 20, 0, 0, DateTimeKind.Utc);
            var payload = new List<Depense>
            {
                new() { Id = 42, Description = "Café", Montant = 5.75m, Categorie = TypeCategorie.Restaurant, Date_Depense = new DateTime(2026, 12, 15) }
            };

            LocalJsonCacheHelper.Save(tempDir, "depenses", payload, expectedTime);

            bool loaded = LocalJsonCacheHelper.TryLoad<List<Depense>>(tempDir, "depenses", out var restored, out var savedAt);
            Assert.True(loaded);
            Assert.NotNull(restored);
            Assert.Single(restored!);
            Assert.Equal("Café", restored![0].Description);
            Assert.Equal(5.75m, restored[0].Montant);
            Assert.Equal(expectedTime, savedAt);

            // Clé absente -> false sans exception
            Assert.False(LocalJsonCacheHelper.TryLoad<List<Depense>>(tempDir, "inexistant", out _, out _));

            // Fichier corrompu -> false sans exception
            File.WriteAllText(Path.Combine(tempDir, "corrupt.json"), "{ invalid json !!!");
            Assert.False(LocalJsonCacheHelper.TryLoad<List<Depense>>(tempDir, "corrupt", out _, out _));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }
}
