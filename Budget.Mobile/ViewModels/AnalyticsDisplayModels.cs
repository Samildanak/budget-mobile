using System.Globalization;
using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using Microsoft.Maui.Graphics;

namespace Budget.Mobile.ViewModels;

public sealed class CategoryAlertDisplayRow
{
    private static readonly CultureInfo CultureCa = new("fr-CA");

    public TypeCategorie Categorie { get; }
    public string NomCategorie { get; }
    public string BadgePourcentage { get; }
    public string DetailMontants { get; }
    public string ResteTexte { get; }
    public double ProgressionBarre { get; }
    public Color AccentColor { get; }
    public Color BadgeBackground { get; }
    public Color BadgeTextColor { get; }
    public Color CardBackground { get; }
    public Color CardBorder { get; }

    public CategoryAlertDisplayRow(CategoryBudgetAlert alert)
    {
        Categorie = alert.Categorie;
        NomCategorie = alert.NomCategorie;

        bool isCritique = alert.Niveau == NiveauAlerteBudget.Critique;
        int pctInt = (int)Math.Round(Math.Max(0.0, alert.RatioConsomme) * 100.0);
        BadgePourcentage = isCritique
            ? (alert.DisponibleAvecReport <= 0m ? "Dépassé" : $"{pctInt} %")
            : $"{pctInt} %";

        DetailMontants = $"{alert.DepensesMois.ToString("C0", CultureCa)} / {alert.DisponibleAvecReport.ToString("C0", CultureCa)} disp.";
        ResteTexte = alert.Reste < 0m
            ? $"Dépassement {Math.Abs(alert.Reste).ToString("C0", CultureCa)}"
            : $"Reste {alert.Reste.ToString("C0", CultureCa)}";

        ProgressionBarre = Math.Clamp(alert.RatioConsomme, 0.0, 1.0);

        AccentColor = isCritique ? Color.FromArgb("#DC2626") : Color.FromArgb("#D97706");
        BadgeBackground = isCritique ? Color.FromArgb("#FEE2E2") : Color.FromArgb("#FEF3C7");
        BadgeTextColor = isCritique ? Color.FromArgb("#991B1B") : Color.FromArgb("#92400E");
        CardBackground = isCritique ? Color.FromArgb("#FEF2F2") : Color.FromArgb("#FFFBEB");
        CardBorder = isCritique ? Color.FromArgb("#FECACA") : Color.FromArgb("#FDE68A");
    }
}

public sealed class CategoryDriftDisplayRow
{
    private static readonly CultureInfo CultureCa = new("fr-CA");

    public TypeCategorie Categorie { get; }
    public string NomCategorie { get; }
    public TendanceCategorie Tendance { get; }
    public int MoisConsecutifsAuDessusBudget { get; }
    public decimal DeltaVsMoyenne { get; }

    public string MontantActuelTexte { get; }
    public string MoisPrecedentTexte { get; }
    public string MoyenneReferenceTexte { get; }
    public string BudgetTexte { get; }
    public string ResumeCourt { get; }

    public string BadgeTendanceTexte { get; }
    public Color BadgeTendanceBg { get; }
    public Color BadgeTendanceFg { get; }

    public bool HasStreak => MoisConsecutifsAuDessusBudget >= 2;
    public string StreakTexte => $"🔥 {MoisConsecutifsAuDessusBudget} mois > budget";

    public Color DeltaMoyenneCouleur { get; }
    public string DeltaMoyenneTexte { get; }
    public string DeltaPrecedentTexte { get; }

    public CategoryDriftDisplayRow(CategoryDriftItem item)
    {
        Categorie = item.Categorie;
        NomCategorie = item.NomCategorie;
        Tendance = item.Tendance;
        MoisConsecutifsAuDessusBudget = item.MoisConsecutifsAuDessusBudget;
        DeltaVsMoyenne = item.DeltaVsMoyenne;

        MontantActuelTexte = item.MontantMoisActuel.ToString("C0", CultureCa);
        MoisPrecedentTexte = item.MontantMoisPrecedent.ToString("C0", CultureCa);
        MoyenneReferenceTexte = item.NombreMoisReference > 0
            ? $"{item.MoyenneReference.ToString("C0", CultureCa)} ({item.NombreMoisReference}m)"
            : "—";
        BudgetTexte = item.BudgetMoisActuel > 0m
            ? item.BudgetMoisActuel.ToString("C0", CultureCa)
            : "Non défini";

        DeltaMoyenneTexte = FormatDelta(item.DeltaVsMoyenne, item.PourcentageVsMoyenne, "vs moy.");
        DeltaPrecedentTexte = FormatDelta(item.DeltaVsMoisPrecedent, item.PourcentageVsMoisPrecedent, "vs M-1");

        DeltaMoyenneCouleur = item.DeltaVsMoyenne > 0m
            ? Color.FromArgb("#DC2626")
            : (item.DeltaVsMoyenne < 0m ? Color.FromArgb("#059669") : Color.FromArgb("#64748B"));

        ResumeCourt = item.NombreMoisReference > 0
            ? $"{MontantActuelTexte} ce mois • moy. {item.MoyenneReference.ToString("C0", CultureCa)} ({DeltaMoyenneTexte})"
            : $"{MontantActuelTexte} ce mois";

        (BadgeTendanceTexte, BadgeTendanceBg, BadgeTendanceFg) = item.Tendance switch
        {
            TendanceCategorie.ForteHausse => ("🔺 Forte hausse", Color.FromArgb("#FEE2E2"), Color.FromArgb("#991B1B")),
            TendanceCategorie.Hausse => ("↗ En hausse", Color.FromArgb("#FEF3C7"), Color.FromArgb("#92400E")),
            TendanceCategorie.Baisse => ("↘ En baisse", Color.FromArgb("#DCFCE7"), Color.FromArgb("#166534")),
            _ => ("➖ Stable", Color.FromArgb("#F1F5F9"), Color.FromArgb("#475569"))
        };
    }

    private static string FormatDelta(decimal delta, double? pct, string suffix)
    {
        string sign = delta > 0m ? "+" : (delta < 0m ? "-" : "");
        string amountStr = $"{sign}{Math.Abs(delta).ToString("C0", CultureCa)}";
        if (pct.HasValue)
        {
            string pctSign = pct.Value > 0 ? "+" : "";
            return $"{pctSign}{pct.Value:F0} % ({amountStr})";
        }
        return $"{amountStr} {suffix}";
    }
}
