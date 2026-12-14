using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using Xunit;

namespace Budget.Mobile.Tests;

public sealed class RecurrenceHelperTests
{
    [Fact]
    public void MonthlyOnDay31_ClampsToLastDayOfShortMonthsAndLeapFebruary()
    {
        var template = new TransactionRecurrente
        {
            Description = "Abonnement",
            Montant = 25m,
            Categorie = TypeCategorie.AbonnementTV,
            Frequence = FrequenceRecurrence.Mensuelle,
            JourDuMois = 31,
            DateDebut = new DateTime(2026, 1, 1),
            EstActive = true
        };

        var feb2026 = RecurrenceHelper.GetOccurrenceDatesForMonth(template, 2026, 2);
        var feb2028 = RecurrenceHelper.GetOccurrenceDatesForMonth(template, 2028, 2);
        var apr2026 = RecurrenceHelper.GetOccurrenceDatesForMonth(template, 2026, 4);

        Assert.Equal([new DateTime(2026, 2, 28)], feb2026);
        Assert.Equal([new DateTime(2028, 2, 29)], feb2028);
        Assert.Equal([new DateTime(2026, 4, 30)], apr2026);
    }

    [Fact]
    public void BiweeklyPaycheck_GeneratesThreeOccurrencesInThreePaycheckMonthAndTwoInRegularMonth()
    {
        var paie = new TransactionRecurrente
        {
            Description = "Paie",
            Montant = 2200m,
            Categorie = TypeCategorie.Salaire,
            Est_Revenu = true,
            Frequence = FrequenceRecurrence.AuxDeuxSemaines,
            DateDebut = new DateTime(2026, 1, 2),
            EstActive = true
        };

        var jan = RecurrenceHelper.GetOccurrenceDatesForMonth(paie, 2026, 1);
        var feb = RecurrenceHelper.GetOccurrenceDatesForMonth(paie, 2026, 2);

        Assert.Equal([new DateTime(2026, 1, 2), new DateTime(2026, 1, 16), new DateTime(2026, 1, 30)], jan);
        Assert.Equal([new DateTime(2026, 2, 13), new DateTime(2026, 2, 27)], feb);
    }

    [Fact]
    public void AnnualTemplate_OnlyFiresInConfiguredMonthAndRespectsEndDate()
    {
        var assurance = new TransactionRecurrente
        {
            Description = "Assurance habitation",
            Montant = 600m,
            Categorie = TypeCategorie.Assurance,
            Frequence = FrequenceRecurrence.Annuelle,
            JourDuMois = 15,
            MoisAnnuel = 7,
            DateDebut = new DateTime(2026, 1, 1),
            DateFin = new DateTime(2026, 12, 31),
            EstActive = true
        };

        Assert.Empty(RecurrenceHelper.GetOccurrenceDatesForMonth(assurance, 2026, 6));
        Assert.Equal([new DateTime(2026, 7, 15)], RecurrenceHelper.GetOccurrenceDatesForMonth(assurance, 2026, 7));
        Assert.Empty(RecurrenceHelper.GetOccurrenceDatesForMonth(assurance, 2027, 7));
    }

    [Fact]
    public void BuildOccurrencesForMonth_DetectsAlreadyRecordedOrImportedTransactions()
    {
        var templates = new List<TransactionRecurrente>
        {
            new()
            {
                Id = 1, Description = "Loyer", Montant = 1300m, Categorie = TypeCategorie.Loyer,
                Frequence = FrequenceRecurrence.Mensuelle, JourDuMois = 1, DateDebut = new DateTime(2026, 1, 1), EstActive = true
            },
            new()
            {
                Id = 2, Description = "Fizz", Montant = 40.88m, Categorie = TypeCategorie.TelephoneInternet,
                Frequence = FrequenceRecurrence.Mensuelle, JourDuMois = 20, DateDebut = new DateTime(2026, 1, 1), EstActive = true
            },
            new()
            {
                Id = 3, Description = "Netflix", Montant = 13.19m, Categorie = TypeCategorie.AbonnementTV,
                Frequence = FrequenceRecurrence.Mensuelle, JourDuMois = 22, DateDebut = new DateTime(2026, 1, 1), EstActive = false // En pause
            }
        };

        // Fizz a déjà été importé via PDF Desjardins le 21/09 (écart 1 jour)
        var existing = new List<Depense>
        {
            new()
            {
                Description = "FIZZ (TX. INCL.)",
                Montant = 40.88m,
                Categorie = TypeCategorie.TelephoneInternet,
                Date_Depense = new DateTime(2026, 9, 21),
                Est_Revenu = false
            }
        };

        var occurrences = RecurrenceHelper.BuildOccurrencesForMonth(templates, existing, 2026, 9);

        Assert.Equal(2, occurrences.Count); // Netflix en pause exclu
        var loyer = occurrences.Single(o => o.Modele.Description == "Loyer");
        var fizz = occurrences.Single(o => o.Modele.Description == "Fizz");

        Assert.False(loyer.EstDejaEnregistree);
        Assert.True(fizz.EstDejaEnregistree);
    }

    [Fact]
    public void ComputeMonthlySummary_IncludesAnnualAmortizationAndExcludesGhosts()
    {
        var templates = new List<TransactionRecurrente>
        {
            new()
            {
                Description = "Salaire", Montant = 4000m, Categorie = TypeCategorie.Salaire,
                Est_Revenu = true, Frequence = FrequenceRecurrence.Mensuelle, JourDuMois = 1,
                DateDebut = new DateTime(2026, 1, 1), EstActive = true
            },
            new()
            {
                Description = "Loyer", Montant = 1200m, Categorie = TypeCategorie.Loyer,
                Est_Revenu = false, Frequence = FrequenceRecurrence.Mensuelle, JourDuMois = 1,
                DateDebut = new DateTime(2026, 1, 1), EstActive = true
            },
            new()
            {
                Description = "Assurance annuelle", Montant = 1200m, Categorie = TypeCategorie.Assurance,
                Est_Revenu = false, Frequence = FrequenceRecurrence.Annuelle, JourDuMois = 15, MoisAnnuel = 7,
                DateDebut = new DateTime(2026, 1, 1), EstActive = true
            },
            new()
            {
                Description = "Transfert fantôme", Montant = 500m, Categorie = TypeCategorie.Loisirs,
                Est_Revenu = false, Est_Fantome = true, Frequence = FrequenceRecurrence.Mensuelle, JourDuMois = 10,
                DateDebut = new DateTime(2026, 1, 1), EstActive = true
            }
        };

        // En mars : l'assurance annuelle ne tombe pas ce mois-ci, mais elle pèse 100$/mois dans les charges lissées
        var occMars = RecurrenceHelper.BuildOccurrencesForMonth(templates, Array.Empty<Depense>(), 2026, 3);
        var summaryMars = RecurrenceHelper.ComputeMonthlySummary(templates, occMars, 2026, 3);

        Assert.Equal(4000m, summaryMars.TotalRevenusFixesMois);
        Assert.Equal(1200m, summaryMars.TotalChargesFixesMois);
        Assert.Equal(1300m, summaryMars.TotalChargesLisseesMensuelles); // 1200 Loyer + 1200/12 Assurance
        Assert.Equal(2800m, summaryMars.ResteAVivreFixeMois);
        Assert.Equal(3, summaryMars.NombreEcheancesEnAttente);
    }
}
