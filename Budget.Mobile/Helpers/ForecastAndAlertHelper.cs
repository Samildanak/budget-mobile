using Budget.Mobile.Models;

namespace Budget.Mobile.Helpers;

public enum NiveauAlerteBudget
{
    Normal,
    Attention,
    Critique
}

public enum TendanceCategorie
{
    ForteHausse,
    Hausse,
    Stable,
    Baisse
}

public sealed record MonthlyForecastResult(
    int Year,
    int Month,
    bool EstMoisCourant,
    bool EstMoisPasse,
    bool EstMoisFutur,
    int JourActuel,
    int JoursDansMois,
    double PourcentageTempsEcoule,
    decimal DepensesActuelles,
    decimal DepensesFixesDejaEnregistrees,
    decimal ChargesFixesRestantes,
    decimal DepensesVariablesProjetees,
    decimal ProjectionFinDeMois,
    decimal BudgetGlobalMois,
    double PourcentageBudgetConsomme,
    double PourcentageProjectionVsBudget,
    decimal EcartProjectionVsBudget,
    NiveauAlerteBudget NiveauAlerte);

public sealed record CategoryBudgetAlert(
    TypeCategorie Categorie,
    string NomCategorie,
    decimal PlafondMensuel,
    decimal DepensesMois,
    decimal DisponibleAvecReport,
    decimal Reste,
    double RatioConsomme,
    NiveauAlerteBudget Niveau);

public sealed record CategoryDriftItem(
    TypeCategorie Categorie,
    string NomCategorie,
    decimal MontantMoisActuel,
    decimal MontantMoisPrecedent,
    decimal MoyenneReference,
    int NombreMoisReference,
    decimal BudgetMoisActuel,
    decimal DeltaVsMoisPrecedent,
    double? PourcentageVsMoisPrecedent,
    decimal DeltaVsMoyenne,
    double? PourcentageVsMoyenne,
    int MoisConsecutifsAuDessusBudget,
    TendanceCategorie Tendance);

public static class ForecastAndAlertHelper
{
    /// <summary>
    /// Calcule le prévisionnel de fin de mois en distinguant les charges fixes (déjà passées et à venir)
    /// des dépenses variables (extrapolées au prorata des jours écoulés).
    /// Les transactions fantômes sont toujours exclues.
    /// </summary>
    public static MonthlyForecastResult ComputeMonthlyForecast(
        IReadOnlyList<Depense> allDepenses,
        IReadOnlyList<ObjectifHistorique> historique,
        IReadOnlyList<TransactionRecurrente> recurrences,
        int year,
        int month,
        DateTime referenceDate)
    {
        int clampedMonth = Math.Clamp(month, 1, 12);
        int joursDansMois = DateTime.DaysInMonth(year, clampedMonth);

        var targetStart = new DateTime(year, clampedMonth, 1);
        var currentStart = new DateTime(referenceDate.Year, referenceDate.Month, 1);

        bool estMoisCourant = targetStart == currentStart;
        bool estMoisPasse = targetStart < currentStart;
        bool estMoisFutur = targetStart > currentStart;

        int jourActuel = estMoisCourant
            ? Math.Clamp(referenceDate.Day, 1, joursDansMois)
            : (estMoisPasse ? joursDansMois : 0);

        double pctTemps = joursDansMois > 0 ? (double)jourActuel / joursDansMois : 0.0;

        decimal depensesActuelles = allDepenses
            .Where(d => !d.Est_Fantome && !d.Est_Revenu &&
                        d.Date_Depense.Year == year && d.Date_Depense.Month == clampedMonth)
            .Sum(d => d.Montant);

        var budgetsAnnee = BudgetHistoryHelper.GetBudgetGlobalAnneeParMois(historique, year);
        decimal budgetGlobalMois = budgetsAnnee[clampedMonth - 1];

        var occurrences = RecurrenceHelper.BuildOccurrencesForMonth(recurrences, allDepenses, year, clampedMonth);

        decimal chargesFixesDejaEnregistrees = occurrences
            .Where(o => o.EstDejaEnregistree && !o.Modele.Est_Revenu && !o.Modele.Est_Fantome)
            .Sum(o => o.Modele.Montant);
        chargesFixesDejaEnregistrees = Math.Min(chargesFixesDejaEnregistrees, depensesActuelles);

        decimal chargesFixesRestantes = occurrences
            .Where(o => !o.EstDejaEnregistree && !o.Modele.Est_Revenu && !o.Modele.Est_Fantome)
            .Sum(o => o.Modele.Montant);

        decimal depensesVariablesActuelles = Math.Max(0m, depensesActuelles - chargesFixesDejaEnregistrees);
        decimal depensesVariablesProjetees;
        decimal projectionFinDeMois;

        if (estMoisPasse)
        {
            depensesVariablesProjetees = depensesVariablesActuelles;
            projectionFinDeMois = depensesActuelles;
        }
        else if (estMoisFutur)
        {
            depensesVariablesProjetees = depensesVariablesActuelles;
            projectionFinDeMois = depensesActuelles + chargesFixesRestantes;
        }
        else
        {
            if (jourActuel >= joursDansMois || depensesVariablesActuelles <= 0m)
            {
                depensesVariablesProjetees = depensesVariablesActuelles;
            }
            else
            {
                // Plancher de 3 jours pour éviter une extrapolation aberrante les 1er et 2 du mois
                int joursBase = Math.Max(jourActuel, 3);
                decimal extrapole = Math.Round(depensesVariablesActuelles / joursBase * joursDansMois, 2);
                depensesVariablesProjetees = Math.Max(depensesVariablesActuelles, extrapole);
            }

            projectionFinDeMois = Math.Round(
                chargesFixesDejaEnregistrees + chargesFixesRestantes + depensesVariablesProjetees, 2);
        }

        double pctConsomme = budgetGlobalMois > 0m
            ? (double)(depensesActuelles / budgetGlobalMois)
            : 0.0;

        double pctProjection = budgetGlobalMois > 0m
            ? (double)(projectionFinDeMois / budgetGlobalMois)
            : 0.0;

        decimal ecartVsBudget = Math.Round(budgetGlobalMois - projectionFinDeMois, 2);

        NiveauAlerteBudget niveau = NiveauAlerteBudget.Normal;
        if (budgetGlobalMois > 0m)
        {
            if (projectionFinDeMois > budgetGlobalMois || depensesActuelles > budgetGlobalMois)
            {
                niveau = NiveauAlerteBudget.Critique;
            }
            else if (pctProjection >= 0.90 || (estMoisCourant && pctConsomme > pctTemps + 0.12))
            {
                niveau = NiveauAlerteBudget.Attention;
            }
        }

        return new MonthlyForecastResult(
            Year: year,
            Month: clampedMonth,
            EstMoisCourant: estMoisCourant,
            EstMoisPasse: estMoisPasse,
            EstMoisFutur: estMoisFutur,
            JourActuel: jourActuel,
            JoursDansMois: joursDansMois,
            PourcentageTempsEcoule: pctTemps,
            DepensesActuelles: Math.Round(depensesActuelles, 2),
            DepensesFixesDejaEnregistrees: Math.Round(chargesFixesDejaEnregistrees, 2),
            ChargesFixesRestantes: Math.Round(chargesFixesRestantes, 2),
            DepensesVariablesProjetees: Math.Round(depensesVariablesProjetees, 2),
            ProjectionFinDeMois: projectionFinDeMois,
            BudgetGlobalMois: Math.Round(budgetGlobalMois, 2),
            PourcentageBudgetConsomme: pctConsomme,
            PourcentageProjectionVsBudget: pctProjection,
            EcartProjectionVsBudget: ecartVsBudget,
            NiveauAlerte: niveau);
    }

    /// <summary>
    /// Identifie toutes les catégories budgétées ayant atteint au moins 80 % (Attention)
    /// ou dépassé 100 % (Critique) de leur budget effectif (avec report symétrique Jan -> mois).
    /// </summary>
    public static List<CategoryBudgetAlert> ComputeCategoryBudgetAlerts(
        IReadOnlyList<Depense> allDepenses,
        IReadOnlyList<ObjectifHistorique> historique,
        int year,
        int month,
        double warningThreshold = 0.80)
    {
        int clampedMonth = Math.Clamp(month, 1, 12);
        var categories = historique
            .Select(h => h.Categorie)
            .Where(c => c != TypeCategorie.Salaire)
            .Distinct()
            .ToList();

        var alerts = new List<CategoryBudgetAlert>();

        foreach (var cat in categories)
        {
            decimal budgetCumuleTheorique = BudgetHistoryHelper.GetBudgetCumuleJusquaMois(
                historique, cat, year, clampedMonth);

            if (budgetCumuleTheorique <= 0m)
                continue;

            decimal plafondMois = BudgetHistoryHelper.GetBudgetPourMois(historique, cat, year, clampedMonth);

            var depensesCat = allDepenses
                .Where(d => !d.Est_Fantome && d.Categorie == cat && d.Date_Depense.Year == year)
                .ToList();

            decimal depensesMois = depensesCat
                .Where(d => d.Date_Depense.Month == clampedMonth)
                .Sum(d => d.Est_Revenu ? -d.Montant : d.Montant);

            decimal depensesPrecedentes = depensesCat
                .Where(d => d.Date_Depense.Month < clampedMonth)
                .Sum(d => d.Est_Revenu ? -d.Montant : d.Montant);

            decimal disponibleAvecReport = budgetCumuleTheorique - depensesPrecedentes;
            decimal reste = budgetCumuleTheorique - (depensesPrecedentes + depensesMois);

            double ratio;
            if (disponibleAvecReport <= 0m)
            {
                ratio = (reste < 0m || depensesMois > 0m) ? 1.5 : 0.0;
            }
            else
            {
                ratio = (double)(depensesMois / disponibleAvecReport);
            }

            if (reste < 0m)
            {
                alerts.Add(new CategoryBudgetAlert(
                    Categorie: cat,
                    NomCategorie: CategoryHelper.GetNomAffichage(cat),
                    PlafondMensuel: plafondMois,
                    DepensesMois: Math.Round(depensesMois, 2),
                    DisponibleAvecReport: Math.Round(disponibleAvecReport, 2),
                    Reste: Math.Round(reste, 2),
                    RatioConsomme: ratio,
                    Niveau: NiveauAlerteBudget.Critique));
            }
            else if (ratio >= warningThreshold)
            {
                alerts.Add(new CategoryBudgetAlert(
                    Categorie: cat,
                    NomCategorie: CategoryHelper.GetNomAffichage(cat),
                    PlafondMensuel: plafondMois,
                    DepensesMois: Math.Round(depensesMois, 2),
                    DisponibleAvecReport: Math.Round(disponibleAvecReport, 2),
                    Reste: Math.Round(reste, 2),
                    RatioConsomme: ratio,
                    Niveau: NiveauAlerteBudget.Attention));
            }
        }

        return alerts
            .OrderByDescending(a => a.Niveau == NiveauAlerteBudget.Critique)
            .ThenBy(a => a.Reste)
            .ThenByDescending(a => a.RatioConsomme)
            .ToList();
    }

    /// <summary>
    /// Analyse l'évolution de chaque catégorie de dépenses pour repérer les postes qui augmentent
    /// (mois cible vs mois précédent, vs moyenne des N mois précédents, et nombre de mois consécutifs > budget).
    /// </summary>
    public static List<CategoryDriftItem> ComputeCategoryDrifts(
        IReadOnlyList<Depense> allDepenses,
        IReadOnlyList<ObjectifHistorique> historique,
        int targetYear,
        int targetMonth,
        int baselineMonths = 6)
    {
        int clampedMonth = Math.Clamp(targetMonth, 1, 12);
        int windowSize = Math.Clamp(baselineMonths, 1, 12);
        var targetDate = new DateTime(targetYear, clampedMonth, 1);
        var prevDate = targetDate.AddMonths(-1);

        var nonGhost = allDepenses
            .Where(d => !d.Est_Fantome && d.Categorie != TypeCategorie.Salaire)
            .ToList();

        // Construire la fenêtre des N mois précédents (M-1 .. M-N)
        var baselineMonthSlots = new List<(int Year, int Month)>(windowSize);
        for (int i = 1; i <= windowSize; i++)
        {
            var d = targetDate.AddMonths(-i);
            baselineMonthSlots.Add((d.Year, d.Month));
        }

        // Déterminer combien de mois de la fenêtre contiennent réellement de l'activité globale
        // (évite de diluer la moyenne d'un utilisateur récent sur 6 mois vides)
        var activeGlobalMonths = new HashSet<(int Year, int Month)>(
            nonGhost.Select(d => (d.Date_Depense.Year, d.Date_Depense.Month)));

        int effectiveBaselineMonths = 0;
        for (int i = windowSize; i >= 1; i--)
        {
            var slot = baselineMonthSlots[i - 1];
            if (activeGlobalMonths.Contains(slot))
            {
                effectiveBaselineMonths = i;
                break;
            }
        }

        // Dictionnaire (Categorie, Year, Month) -> Dépense nette (>= 0)
        var monthlyTotals = nonGhost
            .GroupBy(d => (d.Categorie, d.Date_Depense.Year, d.Date_Depense.Month))
            .ToDictionary(
                g => g.Key,
                g => Math.Max(0m, g.Sum(x => x.Est_Revenu ? -x.Montant : x.Montant)));

        // Catégories candidates : celles qui ont des dépenses sur le mois cible ou la fenêtre de référence
        var candidateCategories = new HashSet<TypeCategorie>();
        foreach (var key in monthlyTotals.Keys)
        {
            if ((key.Year == targetYear && key.Month == clampedMonth) ||
                baselineMonthSlots.Contains((key.Year, key.Month)))
            {
                candidateCategories.Add(key.Categorie);
            }
        }

        var results = new List<CategoryDriftItem>();

        foreach (var cat in candidateCategories)
        {
            monthlyTotals.TryGetValue((cat, targetYear, clampedMonth), out decimal currentAmount);
            monthlyTotals.TryGetValue((cat, prevDate.Year, prevDate.Month), out decimal prevAmount);

            decimal sumBaseline = 0m;
            for (int i = 0; i < effectiveBaselineMonths; i++)
            {
                var slot = baselineMonthSlots[i];
                if (monthlyTotals.TryGetValue((cat, slot.Year, slot.Month), out decimal val))
                    sumBaseline += val;
            }

            decimal avgBaseline = effectiveBaselineMonths > 0
                ? Math.Round(sumBaseline / effectiveBaselineMonths, 2)
                : 0m;

            if (currentAmount <= 0m && avgBaseline <= 0m && prevAmount <= 0m)
                continue;

            decimal deltaPrev = Math.Round(currentAmount - prevAmount, 2);
            double? pctPrev = prevAmount > 0m
                ? Math.Round((double)(deltaPrev / prevAmount) * 100.0, 1)
                : (currentAmount > 0m ? 100.0 : null);

            decimal deltaAvg = Math.Round(currentAmount - avgBaseline, 2);
            double? pctAvg = avgBaseline > 0m
                ? Math.Round((double)(deltaAvg / avgBaseline) * 100.0, 1)
                : (currentAmount > 0m && effectiveBaselineMonths > 0 ? 100.0 : null);

            decimal budgetMois = BudgetHistoryHelper.GetBudgetPourMois(historique, cat, targetYear, clampedMonth);

            // Compter les mois consécutifs au-dessus du budget mensuel (en remontant depuis le mois cible)
            int consecutiveOverBudget = 0;
            for (int offset = 0; offset < 12; offset++)
            {
                var d = targetDate.AddMonths(-offset);
                decimal b = BudgetHistoryHelper.GetBudgetPourMois(historique, cat, d.Year, d.Month);
                if (b <= 0m) break;

                monthlyTotals.TryGetValue((cat, d.Year, d.Month), out decimal spent);
                if (spent > b)
                    consecutiveOverBudget++;
                else
                    break;
            }

            TendanceCategorie tendance = ClassifierTendance(
                deltaAvg,
                pctAvg,
                consecutiveOverBudget,
                effectiveBaselineMonths);

            results.Add(new CategoryDriftItem(
                Categorie: cat,
                NomCategorie: CategoryHelper.GetNomAffichage(cat),
                MontantMoisActuel: Math.Round(currentAmount, 2),
                MontantMoisPrecedent: Math.Round(prevAmount, 2),
                MoyenneReference: avgBaseline,
                NombreMoisReference: effectiveBaselineMonths,
                BudgetMoisActuel: Math.Round(budgetMois, 2),
                DeltaVsMoisPrecedent: deltaPrev,
                PourcentageVsMoisPrecedent: pctPrev,
                DeltaVsMoyenne: deltaAvg,
                PourcentageVsMoyenne: pctAvg,
                MoisConsecutifsAuDessusBudget: consecutiveOverBudget,
                Tendance: tendance));
        }

        return results
            .OrderBy(r => r.Tendance)
            .ThenByDescending(r => r.MoisConsecutifsAuDessusBudget)
            .ThenByDescending(r => r.DeltaVsMoyenne)
            .ToList();
    }

    private static TendanceCategorie ClassifierTendance(
        decimal deltaVsMoyenne,
        double? pctVsMoyenne,
        int consecutiveOverBudget,
        int effectiveBaselineMonths)
    {
        if (consecutiveOverBudget >= 2)
            return TendanceCategorie.ForteHausse;

        if (effectiveBaselineMonths == 0 || !pctVsMoyenne.HasValue)
            return TendanceCategorie.Stable;

        if (deltaVsMoyenne >= 25m && pctVsMoyenne.Value >= 20.0)
            return TendanceCategorie.ForteHausse;

        if (deltaVsMoyenne >= 15m && pctVsMoyenne.Value >= 10.0)
            return TendanceCategorie.Hausse;

        if (deltaVsMoyenne <= -15m && pctVsMoyenne.Value <= -10.0)
            return TendanceCategorie.Baisse;

        return TendanceCategorie.Stable;
    }
}
