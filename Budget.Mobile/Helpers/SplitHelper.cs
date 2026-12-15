using Budget.Mobile.Models;
using System.Globalization;

namespace Budget.Mobile.Helpers;

public sealed record SplitPartInput(TypeCategorie Categorie, decimal Montant, string? Description = null);

public sealed record SplitValidationResult(
    bool IsValid,
    decimal TotalParts,
    decimal ResteARepartir,
    string? ErrorMessage);

public static class SplitHelper
{
    public static bool TryParseMontant(string? texte, out decimal montant)
    {
        montant = 0m;
        if (string.IsNullOrWhiteSpace(texte))
            return false;

        string normalized = texte.Trim().Replace(" ", "").Replace("\u00A0", "").Replace(",", ".");
        return decimal.TryParse(normalized, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out montant);
    }

    public static SplitValidationResult ValidateSplit(decimal totalAttendu, IReadOnlyList<SplitPartInput> parts)
    {
        decimal totalParts = Math.Round(parts.Sum(p => p.Montant), 2);
        decimal reste = Math.Round(totalAttendu - totalParts, 2);

        if (totalAttendu <= 0m)
            return new SplitValidationResult(false, totalParts, reste, "Le montant total doit être supérieur à 0.");

        if (parts.Count < 2)
            return new SplitValidationResult(false, totalParts, reste, "Ajoutez au moins 2 parts pour fractionner.");

        if (parts.Any(p => p.Montant <= 0m))
            return new SplitValidationResult(false, totalParts, reste, "Chaque part doit avoir un montant supérieur à 0.");

        if (Math.Abs(reste) > 0.01m)
        {
            string msg = reste > 0
                ? $"Il reste {reste:C} à répartir."
                : $"Le total des parts dépasse le montant initial de {Math.Abs(reste):C}.";
            return new SplitValidationResult(false, totalParts, reste, msg);
        }

        return new SplitValidationResult(true, totalParts, 0m, null);
    }

    public static List<Depense> BuildSplitDepenses(Depense original, IReadOnlyList<SplitPartInput> parts)
    {
        var result = new List<Depense>(parts.Count);
        foreach (var part in parts)
        {
            string desc = string.IsNullOrWhiteSpace(part.Description)
                ? original.Description
                : part.Description.Trim();

            result.Add(new Depense
            {
                Description = desc,
                Montant = Math.Round(part.Montant, 2),
                Categorie = part.Categorie,
                Date_Depense = original.Date_Depense,
                Est_Revenu = original.Est_Revenu,
                Est_Fantome = original.Est_Fantome
            });
        }
        return result;
    }

    public static List<SplitDepensePartDto> ToApiParts(IReadOnlyList<SplitPartInput> parts) =>
        parts.Select(p => new SplitDepensePartDto
        {
            Categorie = p.Categorie,
            Montant = Math.Round(p.Montant, 2),
            Description = string.IsNullOrWhiteSpace(p.Description) ? null : p.Description.Trim()
        }).ToList();
}
