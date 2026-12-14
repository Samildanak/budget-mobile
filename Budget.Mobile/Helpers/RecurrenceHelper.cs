using Budget.Mobile.Models;
using System.Globalization;
using System.Text;

namespace Budget.Mobile.Helpers;

public sealed class OccurrenceRecurrente
{
    public required TransactionRecurrente Modele { get; init; }
    public DateTime DateEcheance { get; init; }
    public bool EstDejaEnregistree { get; init; }

    public Depense ToDepense() => new()
    {
        Description = Modele.Description,
        Montant = Modele.Montant,
        Categorie = Modele.Categorie,
        Date_Depense = DateEcheance,
        Est_Revenu = Modele.Est_Revenu,
        Est_Fantome = Modele.Est_Fantome
    };
}

public sealed record SyntheseChargesFixes(
    decimal TotalRevenusFixesMois,
    decimal TotalChargesFixesMois,
    decimal TotalChargesLisseesMensuelles,
    decimal ResteAVivreFixeMois,
    int NombreEcheancesTotal,
    int NombreEcheancesEnAttente);

public static class RecurrenceHelper
{
    /// <summary>
    /// Calcule toutes les dates d'échéance d'un modèle récurrent pour un mois donné (année/mois).
    /// </summary>
    public static IReadOnlyList<DateTime> GetOccurrenceDatesForMonth(TransactionRecurrente template, int annee, int mois)
    {
        if (!template.EstActive || mois < 1 || mois > 12)
            return Array.Empty<DateTime>();

        var debutMois = new DateTime(annee, mois, 1);
        var finMois = new DateTime(annee, mois, DateTime.DaysInMonth(annee, mois));
        var dateDebut = template.DateDebut.Date;
        var dateFin = template.DateFin?.Date;

        if (dateDebut > finMois)
            return Array.Empty<DateTime>();

        if (dateFin.HasValue && dateFin.Value < debutMois)
            return Array.Empty<DateTime>();

        var dates = new List<DateTime>();

        switch (template.Frequence)
        {
            case FrequenceRecurrence.Mensuelle:
            {
                int jour = Math.Clamp(template.JourDuMois, 1, DateTime.DaysInMonth(annee, mois));
                var date = new DateTime(annee, mois, jour);
                if (IsWithinRange(date, dateDebut, dateFin))
                    dates.Add(date);
                break;
            }

            case FrequenceRecurrence.Annuelle:
            {
                int moisCible = Math.Clamp(template.MoisAnnuel ?? dateDebut.Month, 1, 12);
                if (mois == moisCible)
                {
                    int jour = Math.Clamp(template.JourDuMois, 1, DateTime.DaysInMonth(annee, mois));
                    var date = new DateTime(annee, mois, jour);
                    if (IsWithinRange(date, dateDebut, dateFin))
                        dates.Add(date);
                }
                break;
            }

            case FrequenceRecurrence.AuxDeuxSemaines:
            {
                DateTime cursor = dateDebut;
                if (cursor < debutMois)
                {
                    int daysDiff = (debutMois - cursor).Days;
                    int steps = daysDiff / 14;
                    cursor = cursor.AddDays(steps * 14);
                    if (cursor < debutMois)
                        cursor = cursor.AddDays(14);
                }

                while (cursor <= finMois)
                {
                    if (IsWithinRange(cursor, dateDebut, dateFin))
                        dates.Add(cursor);
                    cursor = cursor.AddDays(14);
                }
                break;
            }
        }

        return dates;
    }

    /// <summary>
    /// Construit la liste des échéances du mois avec détection anti-doublon par rapport aux transactions existantes
    /// (saisies manuellement ou importées via relevé PDF).
    /// </summary>
    public static List<OccurrenceRecurrente> BuildOccurrencesForMonth(
        IEnumerable<TransactionRecurrente> templates,
        IEnumerable<Depense> existingDepenses,
        int annee,
        int mois)
    {
        var existingList = existingDepenses.ToList();
        var usedExistingIndices = new HashSet<int>();
        var result = new List<OccurrenceRecurrente>();

        foreach (var template in templates.Where(t => t.EstActive))
        {
            var dates = GetOccurrenceDatesForMonth(template, annee, mois);
            int maxDayDelta = template.Frequence == FrequenceRecurrence.AuxDeuxSemaines ? 3 : 4;

            foreach (var dueDate in dates)
            {
                int matchIndex = FindMatchingDepenseIndex(existingList, usedExistingIndices, template, dueDate, maxDayDelta);
                bool alreadyRecorded = matchIndex >= 0;
                if (alreadyRecorded)
                    usedExistingIndices.Add(matchIndex);

                result.Add(new OccurrenceRecurrente
                {
                    Modele = template,
                    DateEcheance = dueDate,
                    EstDejaEnregistree = alreadyRecorded
                });
            }
        }

        return result
            .OrderBy(o => o.EstDejaEnregistree)
            .ThenBy(o => o.DateEcheance)
            .ThenBy(o => o.Modele.Description, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Calcule la synthèse financière des charges fixes et revenus fixes pour le mois demandé
    /// (hors transactions fantômes).
    /// </summary>
    public static SyntheseChargesFixes ComputeMonthlySummary(
        IEnumerable<TransactionRecurrente> templates,
        IReadOnlyList<OccurrenceRecurrente> occurrencesMois,
        int annee,
        int mois)
    {
        var debutMois = new DateTime(annee, mois, 1);
        var finMois = new DateTime(annee, mois, DateTime.DaysInMonth(annee, mois));

        decimal revenusMois = occurrencesMois
            .Where(o => o.Modele.Est_Revenu && !o.Modele.Est_Fantome)
            .Sum(o => o.Modele.Montant);

        decimal chargesMois = occurrencesMois
            .Where(o => !o.Modele.Est_Revenu && !o.Modele.Est_Fantome)
            .Sum(o => o.Modele.Montant);

        decimal chargesLissees = 0m;
        foreach (var t in templates.Where(t => t.EstActive && !t.Est_Revenu && !t.Est_Fantome))
        {
            if (t.DateDebut.Date > finMois) continue;
            if (t.DateFin.HasValue && t.DateFin.Value.Date < debutMois) continue;

            chargesLissees += GetEquivalentMensuel(t);
        }

        int enAttente = occurrencesMois.Count(o => !o.EstDejaEnregistree);

        return new SyntheseChargesFixes(
            TotalRevenusFixesMois: Math.Round(revenusMois, 2),
            TotalChargesFixesMois: Math.Round(chargesMois, 2),
            TotalChargesLisseesMensuelles: Math.Round(chargesLissees, 2),
            ResteAVivreFixeMois: Math.Round(revenusMois - chargesMois, 2),
            NombreEcheancesTotal: occurrencesMois.Count,
            NombreEcheancesEnAttente: enAttente);
    }

    public static decimal GetEquivalentMensuel(TransactionRecurrente template) => template.Frequence switch
    {
        FrequenceRecurrence.Mensuelle => template.Montant,
        FrequenceRecurrence.AuxDeuxSemaines => Math.Round(template.Montant * 26m / 12m, 2),
        FrequenceRecurrence.Annuelle => Math.Round(template.Montant / 12m, 2),
        _ => template.Montant
    };

    public static string FormatFrequence(TransactionRecurrente template)
    {
        var culture = new CultureInfo("fr-CA");
        return template.Frequence switch
        {
            FrequenceRecurrence.Mensuelle => $"Mensuelle • le {template.JourDuMois}",
            FrequenceRecurrence.AuxDeuxSemaines => "Aux 2 semaines",
            FrequenceRecurrence.Annuelle =>
                $"Annuelle • {template.JourDuMois} {culture.DateTimeFormat.GetAbbreviatedMonthName(Math.Clamp(template.MoisAnnuel ?? template.DateDebut.Month, 1, 12))}",
            _ => "Récurrente"
        };
    }

    private static bool IsWithinRange(DateTime date, DateTime debut, DateTime? fin)
        => date >= debut && (!fin.HasValue || date <= fin.Value);

    private static int FindMatchingDepenseIndex(
        List<Depense> existing,
        HashSet<int> usedIndices,
        TransactionRecurrente template,
        DateTime dueDate,
        int maxDayDelta)
    {
        string normalizedTemplateDesc = Normalize(template.Description);

        for (int i = 0; i < existing.Count; i++)
        {
            if (usedIndices.Contains(i)) continue;
            var d = existing[i];

            if (d.Est_Revenu != template.Est_Revenu) continue;
            if (Math.Abs(d.Montant - template.Montant) > 0.05m) continue;
            if (Math.Abs((d.Date_Depense.Date - dueDate.Date).TotalDays) > maxDayDelta) continue;

            if (d.Categorie == template.Categorie)
                return i;

            string normalizedExistingDesc = Normalize(d.Description);
            if (!string.IsNullOrEmpty(normalizedTemplateDesc) &&
                !string.IsNullOrEmpty(normalizedExistingDesc) &&
                (normalizedExistingDesc.Contains(normalizedTemplateDesc, StringComparison.Ordinal) ||
                 normalizedTemplateDesc.Contains(normalizedExistingDesc, StringComparison.Ordinal)))
            {
                return i;
            }
        }

        return -1;
    }

    private static string Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var decomposed = input.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark &&
                (char.IsLetterOrDigit(ch) || char.IsWhiteSpace(ch)))
            {
                sb.Append(ch);
            }
        }
        return sb.ToString().Trim();
    }
}
