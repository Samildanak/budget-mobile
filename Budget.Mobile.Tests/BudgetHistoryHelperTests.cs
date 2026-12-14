using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using Xunit;

namespace Budget.Mobile.Tests;

public sealed class BudgetHistoryHelperTests
{
    private static List<ObjectifHistorique> CreateSampleHistory() =>
    [
        new() { Categorie = TypeCategorie.Voiture, DateEffet = new DateTime(2000, 1, 1), MontantMax = 350m },
        new() { Categorie = TypeCategorie.Voiture, DateEffet = new DateTime(2027, 1, 1), MontantMax = 0m },
        new() { Categorie = TypeCategorie.Loyer, DateEffet = new DateTime(2000, 1, 1), MontantMax = 1200m },
        new() { Categorie = TypeCategorie.Loyer, DateEffet = new DateTime(2026, 7, 1), MontantMax = 1300m },
    ];

    [Fact]
    public void VoitureStoppedIn2027_Keeps2026CapAndBecomesZeroIn2027()
    {
        var hist = CreateSampleHistory();

        Assert.Equal(350m, BudgetHistoryHelper.GetBudgetPourMois(hist, TypeCategorie.Voiture, 2026, 12));
        Assert.Equal(0m, BudgetHistoryHelper.GetBudgetPourMois(hist, TypeCategorie.Voiture, 2027, 1));
        Assert.Equal(4200m, BudgetHistoryHelper.GetBudgetCumuleJusquaMois(hist, TypeCategorie.Voiture, 2026, 12));
        Assert.Equal(0m, BudgetHistoryHelper.GetBudgetCumuleJusquaMois(hist, TypeCategorie.Voiture, 2027, 1));
    }

    [Fact]
    public void LoyerIncreasesInJuly_PreviousMonthsUnchangedAndCumulativeMatchesSymmetricRollover()
    {
        var hist = CreateSampleHistory();

        Assert.Equal(1200m, BudgetHistoryHelper.GetBudgetPourMois(hist, TypeCategorie.Loyer, 2026, 6));
        Assert.Equal(1300m, BudgetHistoryHelper.GetBudgetPourMois(hist, TypeCategorie.Loyer, 2026, 7));
        Assert.Equal(8500m, BudgetHistoryHelper.GetBudgetCumuleJusquaMois(hist, TypeCategorie.Loyer, 2026, 7));   // 6*1200 + 1300
        Assert.Equal(15000m, BudgetHistoryHelper.GetBudgetCumuleJusquaMois(hist, TypeCategorie.Loyer, 2026, 12)); // 6*1200 + 6*1300
    }

    [Fact]
    public void GlobalMonthlyBudgetArray_ReflectsStepChangesAcrossMonthsAndYears()
    {
        var hist = CreateSampleHistory();

        var glob2026 = BudgetHistoryHelper.GetBudgetGlobalAnneeParMois(hist, 2026);
        var glob2027 = BudgetHistoryHelper.GetBudgetGlobalAnneeParMois(hist, 2027);

        Assert.Equal(12, glob2026.Length);
        Assert.Equal(1550m, glob2026[5]); // Juin 2026 : 350 + 1200
        Assert.Equal(1650m, glob2026[6]); // Juil 2026 : 350 + 1300
        Assert.Equal(1300m, glob2027[0]); // Jan 2027 : 0 + 1300
    }

    [Fact]
    public void EmptyHistory_ReturnsZeroForAllMonths()
    {
        var empty = Array.Empty<ObjectifHistorique>();

        Assert.Equal(0m, BudgetHistoryHelper.GetBudgetPourMois(empty, TypeCategorie.Alimentation, 2026, 5));
        Assert.Equal(0m, BudgetHistoryHelper.GetBudgetCumuleJusquaMois(empty, TypeCategorie.Alimentation, 2026, 12));
        Assert.All(BudgetHistoryHelper.GetBudgetGlobalAnneeParMois(empty, 2026), v => Assert.Equal(0m, v));
    }
}
