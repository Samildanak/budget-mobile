using Budget.Mobile.Models;

namespace Budget.Mobile.Helpers;

public static class BudgetHistoryHelper
{
    /// <summary>
    /// Retourne le budget mensuel en vigueur pour une catégorie à un mois donné (annee, mois) :
    /// dernière valeur enregistrée avec DateEffet <= (annee, mois, 1), ou 0 si aucune.
    /// </summary>
    public static decimal GetBudgetPourMois(
        IReadOnlyList<ObjectifHistorique> historique,
        TypeCategorie categorie,
        int annee,
        int mois)
    {
        var debutMois = new DateTime(annee, Math.Clamp(mois, 1, 12), 1);

        ObjectifHistorique? actif = null;
        foreach (var entry in historique)
        {
            if (entry.Categorie != categorie) continue;
            var entryStart = new DateTime(entry.DateEffet.Year, entry.DateEffet.Month, 1);
            if (entryStart <= debutMois && (actif == null || entryStart >= new DateTime(actif.DateEffet.Year, actif.DateEffet.Month, 1)))
            {
                actif = entry;
            }
        }

        return actif != null ? Math.Max(0m, actif.MontantMax) : 0m;
    }

    /// <summary>
    /// Retourne un tableau de 12 budgets mensuels (Janvier -> Décembre) pour une catégorie et une année.
    /// </summary>
    public static decimal[] GetBudgetsAnneeParMois(
        IReadOnlyList<ObjectifHistorique> historique,
        TypeCategorie categorie,
        int annee)
    {
        var result = new decimal[12];
        for (int m = 1; m <= 12; m++)
        {
            result[m - 1] = GetBudgetPourMois(historique, categorie, annee, m);
        }
        return result;
    }

    /// <summary>
    /// Retourne la somme mensuelle des budgets de toutes les catégories de dépenses (hors Salaire) pour chaque mois de l'année.
    /// </summary>
    public static decimal[] GetBudgetGlobalAnneeParMois(
        IReadOnlyList<ObjectifHistorique> historique,
        int annee)
    {
        var categories = historique
            .Select(h => h.Categorie)
            .Where(c => c != TypeCategorie.Salaire)
            .Distinct()
            .ToList();

        var result = new decimal[12];
        for (int m = 1; m <= 12; m++)
        {
            decimal totalMois = 0m;
            foreach (var cat in categories)
            {
                totalMois += GetBudgetPourMois(historique, cat, annee, m);
            }
            result[m - 1] = totalMois;
        }
        return result;
    }

    /// <summary>
    /// Calcule le budget cumulé théorique du 1er janvier jusqu'au mois inclus (somme des plafonds réellement en vigueur chaque mois).
    /// Ex : Loyer à 1200 $ de Jan à Juin puis 1300 $ en Juillet => cumul en Juillet = 6*1200 + 1300 = 8500 $.
    /// </summary>
    public static decimal GetBudgetCumuleJusquaMois(
        IReadOnlyList<ObjectifHistorique> historique,
        TypeCategorie categorie,
        int annee,
        int moisInclus)
    {
        int maxMois = Math.Clamp(moisInclus, 1, 12);
        decimal cumul = 0m;
        for (int m = 1; m <= maxMois; m++)
        {
            cumul += GetBudgetPourMois(historique, categorie, annee, m);
        }
        return cumul;
    }
}
