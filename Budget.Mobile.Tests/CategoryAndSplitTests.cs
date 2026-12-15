using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using Xunit;

namespace Budget.Mobile.Tests;

public sealed class CategoryAndSplitTests
{
    [Fact]
    public void CategoryHelper_UpdateFromServer_SupportsCustomCategoriesRenamingAndArchiving()
    {
        try
        {
            CategoryHelper.ResetToDefaults();
            Assert.Equal("Loyer & Charges", CategoryHelper.GetNomAffichage(TypeCategorie.Loyer));

            CategoryHelper.UpdateFromServer(
            [
                new CategorieItem { Id = 12, Nom = "Logement & Loyer", EstArchivee = false },
                new CategorieItem { Id = 15, Nom = "Voiture", EstArchivee = true },
                new CategorieItem { Id = 32, Nom = "Voyage Japon 2027", EstArchivee = false }
            ]);

            Assert.Equal("Logement & Loyer", CategoryHelper.GetNomAffichage(TypeCategorie.Loyer));
            Assert.Equal("Voyage Japon 2027", CategoryHelper.GetNomAffichage((TypeCategorie)32));
            Assert.True(CategoryHelper.IsArchived(TypeCategorie.Voiture));

            // Voiture archivée est masquée des actives, mais reste lisible dans All et GetNomAffichage
            Assert.DoesNotContain(TypeCategorie.Voiture, CategoryHelper.GetActiveCategories());
            Assert.Contains((TypeCategorie)32, CategoryHelper.GetActiveCategories());
            Assert.Contains(TypeCategorie.Voiture, CategoryHelper.GetAllCategories());
            Assert.Equal("Voiture", CategoryHelper.GetNomAffichage(TypeCategorie.Voiture));
        }
        finally
        {
            CategoryHelper.ResetToDefaults();
        }
    }

    [Fact]
    public void SplitHelper_ValidateSplit_ChecksBalanceAndPartsCount()
    {
        var valid = SplitHelper.ValidateSplit(200m,
        [
            new SplitPartInput(TypeCategorie.Alimentation, 120m),
            new SplitPartInput(TypeCategorie.Chats, 50m),
            new SplitPartInput(TypeCategorie.Maison, 30m)
        ]);
        Assert.True(valid.IsValid);
        Assert.Equal(0m, valid.ResteARepartir);

        var remaining = SplitHelper.ValidateSplit(200m,
        [
            new SplitPartInput(TypeCategorie.Alimentation, 120m),
            new SplitPartInput(TypeCategorie.Chats, 50m)
        ]);
        Assert.False(remaining.IsValid);
        Assert.Equal(30m, remaining.ResteARepartir);

        var overshoot = SplitHelper.ValidateSplit(200m,
        [
            new SplitPartInput(TypeCategorie.Alimentation, 150m),
            new SplitPartInput(TypeCategorie.Chats, 80m)
        ]);
        Assert.False(overshoot.IsValid);
        Assert.Equal(-30m, overshoot.ResteARepartir);

        var singlePart = SplitHelper.ValidateSplit(200m,
        [
            new SplitPartInput(TypeCategorie.Alimentation, 200m)
        ]);
        Assert.False(singlePart.IsValid);
    }

    [Fact]
    public void SplitHelper_BuildSplitDepenses_PreservesMetadataAndDefaultsBlankDescription()
    {
        var original = new Depense
        {
            Description = "Costco",
            Montant = 200m,
            Date_Depense = new DateTime(2026, 4, 10),
            Est_Revenu = false,
            Est_Fantome = true
        };

        var split = SplitHelper.BuildSplitDepenses(original,
        [
            new SplitPartInput(TypeCategorie.Alimentation, 120m, "Costco Epicerie"),
            new SplitPartInput(TypeCategorie.Chats, 80m, "   ")
        ]);

        Assert.Equal(2, split.Count);
        Assert.Equal("Costco Epicerie", split[0].Description);
        Assert.Equal("Costco", split[1].Description);
        Assert.All(split, d =>
        {
            Assert.Equal(original.Date_Depense, d.Date_Depense);
            Assert.Equal(original.Est_Revenu, d.Est_Revenu);
            Assert.Equal(original.Est_Fantome, d.Est_Fantome);
        });
    }

    [Theory]
    [InlineData("120,50", true, 120.50)]
    [InlineData("1 234.56", true, 1234.56)]
    [InlineData("", false, 0)]
    [InlineData("abc", false, 0)]
    public void SplitHelper_TryParseMontant_ParsesFrenchAndEnglishFormats(string input, bool expectedOk, double expectedVal)
    {
        bool ok = SplitHelper.TryParseMontant(input, out decimal val);
        Assert.Equal(expectedOk, ok);
        if (expectedOk)
            Assert.Equal((decimal)expectedVal, val);
    }
}
