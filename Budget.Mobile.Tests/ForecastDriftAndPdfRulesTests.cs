using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using Xunit;

namespace Budget.Mobile.Tests;

public sealed class ForecastDriftAndPdfRulesTests
{
    [Fact]
    public void ComputeMonthlyForecast_SeparatesFixedAndVariable_WithoutDay1RentExplosion()
    {
        var historique = new List<ObjectifHistorique>
        {
            new() { Categorie = TypeCategorie.Loyer, DateEffet = new DateTime(2026, 1, 1), MontantMax = 1500m },
            new() { Categorie = TypeCategorie.Assurance, DateEffet = new DateTime(2026, 1, 1), MontantMax = 100m },
            new() { Categorie = TypeCategorie.Alimentation, DateEffet = new DateTime(2026, 1, 1), MontantMax = 600m }
        };

        var recurrences = new List<TransactionRecurrente>
        {
            new()
            {
                Id = 1, Description = "Loyer", Montant = 1500m, Categorie = TypeCategorie.Loyer,
                Frequence = FrequenceRecurrence.Mensuelle, JourDuMois = 1,
                DateDebut = new DateTime(2026, 1, 1), EstActive = true
            },
            new()
            {
                Id = 2, Description = "Assurance", Montant = 100m, Categorie = TypeCategorie.Assurance,
                Frequence = FrequenceRecurrence.Mensuelle, JourDuMois = 20,
                DateDebut = new DateTime(2026, 1, 1), EstActive = true
            }
        };

        // Au 15 avril (15/30 jours) : loyer déjà payé (1500), 300 $ d'épicerie variable, + 500 $ fantôme (ignoré)
        var depenses = new List<Depense>
        {
            new() { Id = 1, Date_Depense = new DateTime(2026, 4, 1), Categorie = TypeCategorie.Loyer, Description = "Loyer", Montant = 1500m },
            new() { Id = 2, Date_Depense = new DateTime(2026, 4, 10), Categorie = TypeCategorie.Alimentation, Description = "Maxi", Montant = 300m },
            new() { Id = 3, Date_Depense = new DateTime(2026, 4, 12), Categorie = TypeCategorie.Autres, Description = "Vente", Montant = 500m, Est_Fantome = true }
        };

        var result = ForecastAndAlertHelper.ComputeMonthlyForecast(
            depenses, historique, recurrences, 2026, 4, new DateTime(2026, 4, 15));

        Assert.True(result.EstMoisCourant);
        Assert.Equal(1800m, result.DepensesActuelles); // Fantôme exclu
        Assert.Equal(1500m, result.DepensesFixesDejaEnregistrees);
        Assert.Equal(100m, result.ChargesFixesRestantes);
        Assert.Equal(600m, result.DepensesVariablesProjetees); // 300 / 15 * 30 = 600
        Assert.Equal(2200m, result.ProjectionFinDeMois);       // 1500 + 100 + 600 = 2200
        Assert.Equal(2200m, result.BudgetGlobalMois);
        Assert.Equal(0m, result.EcartProjectionVsBudget);
    }

    [Fact]
    public void ComputeMonthlyForecast_PastMonth_UsesActualsWithoutExtrapolation()
    {
        var historique = new List<ObjectifHistorique>
        {
            new() { Categorie = TypeCategorie.Alimentation, DateEffet = new DateTime(2026, 1, 1), MontantMax = 500m }
        };
        var depenses = new List<Depense>
        {
            new() { Id = 1, Date_Depense = new DateTime(2026, 2, 10), Categorie = TypeCategorie.Alimentation, Description = "Maxi", Montant = 420m }
        };

        var result = ForecastAndAlertHelper.ComputeMonthlyForecast(
            depenses, historique, Array.Empty<TransactionRecurrente>(), 2026, 2, new DateTime(2026, 5, 10));

        Assert.True(result.EstMoisPasse);
        Assert.Equal(420m, result.ProjectionFinDeMois);
        Assert.Equal(80m, result.EcartProjectionVsBudget);
        Assert.Equal(NiveauAlerteBudget.Normal, result.NiveauAlerte);
    }

    [Fact]
    public void ComputeCategoryBudgetAlerts_Detects80PercentWarningAnd100PercentCritical_WithRollover()
    {
        var historique = new List<ObjectifHistorique>
        {
            new() { Categorie = TypeCategorie.Restaurant, DateEffet = new DateTime(2026, 1, 1), MontantMax = 200m },
            new() { Categorie = TypeCategorie.Alimentation, DateEffet = new DateTime(2026, 1, 1), MontantMax = 500m },
            new() { Categorie = TypeCategorie.Loisirs, DateEffet = new DateTime(2026, 1, 1), MontantMax = 100m }
        };

        // Mois 1 (Janvier) : Resto 200 (0 report), Alimentation 400 (+100 report -> 600 disp en Fév), Loisirs 100
        // Mois 2 (Février) : Resto 240 (Critique: -40), Alimentation 510 (85% de 600 -> Attention), Loisirs 50 (50% -> pas d'alerte)
        var depenses = new List<Depense>
        {
            new() { Date_Depense = new DateTime(2026, 1, 15), Categorie = TypeCategorie.Restaurant, Description = "R1", Montant = 200m },
            new() { Date_Depense = new DateTime(2026, 1, 15), Categorie = TypeCategorie.Alimentation, Description = "A1", Montant = 400m },
            new() { Date_Depense = new DateTime(2026, 1, 15), Categorie = TypeCategorie.Loisirs, Description = "L1", Montant = 100m },

            new() { Date_Depense = new DateTime(2026, 2, 10), Categorie = TypeCategorie.Restaurant, Description = "R2", Montant = 240m },
            new() { Date_Depense = new DateTime(2026, 2, 10), Categorie = TypeCategorie.Alimentation, Description = "A2", Montant = 510m },
            new() { Date_Depense = new DateTime(2026, 2, 10), Categorie = TypeCategorie.Loisirs, Description = "L2", Montant = 50m }
        };

        var alerts = ForecastAndAlertHelper.ComputeCategoryBudgetAlerts(depenses, historique, 2026, 2);

        Assert.Equal(2, alerts.Count);
        Assert.Equal(TypeCategorie.Restaurant, alerts[0].Categorie);
        Assert.Equal(NiveauAlerteBudget.Critique, alerts[0].Niveau);
        Assert.Equal(-40m, alerts[0].Reste);

        Assert.Equal(TypeCategorie.Alimentation, alerts[1].Categorie);
        Assert.Equal(NiveauAlerteBudget.Attention, alerts[1].Niveau);
        Assert.Equal(600m, alerts[1].DisponibleAvecReport);
        Assert.Equal(90m, alerts[1].Reste);
    }

    [Fact]
    public void ComputeCategoryDrifts_FlagsStrongIncreaseAndConsecutiveOverBudgetStreak()
    {
        var historique = new List<ObjectifHistorique>
        {
            new() { Categorie = TypeCategorie.Restaurant, DateEffet = new DateTime(2026, 1, 1), MontantMax = 200m },
            new() { Categorie = TypeCategorie.Shopping, DateEffet = new DateTime(2026, 1, 1), MontantMax = 150m }
        };

        var depenses = new List<Depense>
        {
            // Janvier..Mars : Restaurant dépasse le budget chaque mois (220, 230, 250) -> 3 mois consécutifs > 200
            new() { Date_Depense = new DateTime(2026, 1, 10), Categorie = TypeCategorie.Restaurant, Description = "R", Montant = 220m },
            new() { Date_Depense = new DateTime(2026, 2, 10), Categorie = TypeCategorie.Restaurant, Description = "R", Montant = 230m },
            new() { Date_Depense = new DateTime(2026, 3, 10), Categorie = TypeCategorie.Restaurant, Description = "R", Montant = 250m },

            // Shopping : 100 en Jan, 100 en Fév -> tombe à 40 en Mars (Baisse)
            new() { Date_Depense = new DateTime(2026, 1, 12), Categorie = TypeCategorie.Shopping, Description = "S", Montant = 100m },
            new() { Date_Depense = new DateTime(2026, 2, 12), Categorie = TypeCategorie.Shopping, Description = "S", Montant = 100m },
            new() { Date_Depense = new DateTime(2026, 3, 12), Categorie = TypeCategorie.Shopping, Description = "S", Montant = 40m }
        };

        var drifts = ForecastAndAlertHelper.ComputeCategoryDrifts(depenses, historique, 2026, 3);

        var resto = drifts.Single(d => d.Categorie == TypeCategorie.Restaurant);
        Assert.Equal(3, resto.MoisConsecutifsAuDessusBudget);
        Assert.Equal(TendanceCategorie.ForteHausse, resto.Tendance);
        Assert.Equal(225m, resto.MoyenneReference); // (220 + 230) / 2 mois actifs
        Assert.Equal(2, resto.NombreMoisReference);

        var shopping = drifts.Single(d => d.Categorie == TypeCategorie.Shopping);
        Assert.Equal(0, shopping.MoisConsecutifsAuDessusBudget);
        Assert.Equal(TendanceCategorie.Baisse, shopping.Tendance);
        Assert.Equal(-60m, shopping.DeltaVsMoyenne);
    }

    [Fact]
    public void PdfExclusionHelper_MatchesCaseAndAccentInsensitive_AndIgnoresInactiveRules()
    {
        var rules = new List<RegleExclusionPdf>
        {
            new() { Id = 1, Motif = "PAIEMENT CAISSE", EstActive = true },
            new() { Id = 2, Motif = "virement émilie", EstActive = true },
            new() { Id = 3, Motif = "MAXI", EstActive = false }
        };

        var m1 = PdfExclusionHelper.FindMatchingRule("PAIEMENT CAISSE - MERCI", "Paiement caisse", rules);
        Assert.NotNull(m1);
        Assert.Equal(1, m1!.Id);

        var m2 = PdfExclusionHelper.FindMatchingRule("VIREMENT EMILIE INTERAC", "Virement", rules);
        Assert.NotNull(m2);
        Assert.Equal(2, m2!.Id);

        // Règle inactive -> ignorée
        var m3 = PdfExclusionHelper.FindMatchingRule("MAXI MONTREAL JEAN-TAL", "Maxi", rules);
        Assert.Null(m3);

        Assert.Equal("PAIEMENT CAISSE", PdfExclusionHelper.SuggestKeywordFromDescription("PAIEMENT CAISSE - MERCI"));
    }
}
