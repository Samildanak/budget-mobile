using Budget.Mobile.Models;
using Budget.Mobile.Services;
using Xunit;

namespace Budget.Mobile.Tests;

public sealed class CategoryInferenceTests
{
    private readonly DesjardinsPdfParserService _parser = new();
    private readonly CategoryInferenceService _inference = new();

    private static List<Depense> CreateSampleHistory() =>
    [
        new() { Description = "Twitch", Categorie = TypeCategorie.Loisirs, Montant = 9.19m, Date_Depense = new DateTime(2026, 9, 8), Est_Revenu = false },
        new() { Description = "Maxi", Categorie = TypeCategorie.Alimentation, Montant = 28.29m, Date_Depense = new DateTime(2026, 9, 8), Est_Revenu = false },
        new() { Description = "Fromagerie Hamel", Categorie = TypeCategorie.Alimentation, Montant = 40m, Date_Depense = new DateTime(2026, 8, 10), Est_Revenu = false },
        new() { Description = "Xbox", Categorie = TypeCategorie.AbonnementJeux, Montant = 20m, Date_Depense = new DateTime(2026, 8, 12), Est_Revenu = false },
        new() { Description = "SAQ", Categorie = TypeCategorie.Loisirs, Montant = 35m, Date_Depense = new DateTime(2026, 8, 18), Est_Revenu = false },
        new() { Description = "Mondou", Categorie = TypeCategorie.Chats, Montant = 45m, Date_Depense = new DateTime(2026, 8, 20), Est_Revenu = false },
        new() { Description = "Fizz", Categorie = TypeCategorie.TelephoneInternet, Montant = 40.88m, Date_Depense = new DateTime(2026, 8, 20), Est_Revenu = false },
        new() { Description = "Netflix", Categorie = TypeCategorie.AbonnementTV, Montant = 13.19m, Date_Depense = new DateTime(2026, 8, 22), Est_Revenu = false },
        new() { Description = "Steam", Categorie = TypeCategorie.JeuxVideo, Montant = 30m, Date_Depense = new DateTime(2026, 8, 26), Est_Revenu = false },
    ];

    [Fact]
    public void InferAll_DeducesKnownMerchantsLeavesUnknownEmptyAndFlagsDuplicates()
    {
        using var stream = new MemoryStream(DesjardinsPdfParserTests.BuildDesjardinsClassicCardPdf());
        var parsed = _parser.ParseStream(stream);

        var inferred = _inference.InferAll(parsed.Transactions, CreateSampleHistory());

        // Doublons potentiels (écart <= 3 jours, même montant et même sens)
        Assert.True(inferred[0].IsDuplicate); // Twitch 9,19 le 05/09 vs 08/09
        Assert.True(inferred[1].IsDuplicate); // Maxi 28,29 le 08/09 vs 08/09

        // Déduction des catégories
        Assert.Equal(TypeCategorie.Alimentation, inferred[1].Categorie);
        Assert.Equal(TypeCategorie.Alimentation, inferred[3].Categorie);
        Assert.Equal(TypeCategorie.AbonnementJeux, inferred[4].Categorie);
        Assert.Equal(TypeCategorie.Loisirs, inferred[5].Categorie);
        Assert.Equal(TypeCategorie.Chats, inferred[6].Categorie);
        Assert.Equal(TypeCategorie.TelephoneInternet, inferred[7].Categorie);
        Assert.Equal(TypeCategorie.AbonnementTV, inferred[8].Categorie);
        Assert.Equal(TypeCategorie.JeuxVideo, inferred[10].Categorie);

        // Commerçant inconnu -> vide (null)
        Assert.Null(inferred[11].Categorie);
    }

    [Fact]
    public void InferAll_DoesNotFlagDuplicateBeyondThreeDaysOrDifferentDirection()
    {
        var history = new List<Depense>
        {
            new() { Description = "Maxi", Categorie = TypeCategorie.Alimentation, Montant = 50.00m, Date_Depense = new DateTime(2026, 9, 10), Est_Revenu = false }
        };

        var parsed = new List<ParsedBankTransaction>
        {
            new() { Description = "MAXI", Date = new DateTime(2026, 9, 14), Montant = 50.00m, EstRevenu = false }, // 4 jours -> pas doublon
            new() { Description = "MAXI", Date = new DateTime(2026, 9, 10), Montant = 50.00m, EstRevenu = true },  // sens inverse -> pas doublon
            new() { Description = "MAXI", Date = new DateTime(2026, 9, 13), Montant = 50.00m, EstRevenu = false }  // 3 jours exact -> doublon
        };

        var results = _inference.InferAll(parsed, history);

        Assert.False(results[0].IsDuplicate);
        Assert.False(results[1].IsDuplicate);
        Assert.True(results[2].IsDuplicate);
    }
}
