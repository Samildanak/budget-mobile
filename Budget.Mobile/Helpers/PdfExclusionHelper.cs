using Budget.Mobile.Models;
using Budget.Mobile.Services;

namespace Budget.Mobile.Helpers;

public static class PdfExclusionHelper
{
    /// <summary>
    /// Retourne la première règle active dont le motif (insensible à la casse et aux accents)
    /// est contenu dans la description d'origine ou ajustée d'une ligne de relevé PDF.
    /// </summary>
    public static RegleExclusionPdf? FindMatchingRule(
        string? originalDescription,
        string? adjustedDescription,
        IReadOnlyList<RegleExclusionPdf> rules)
    {
        if (rules == null || rules.Count == 0)
            return null;

        string normOriginal = DesjardinsPdfParserService.NormalizeAscii(originalDescription ?? string.Empty);
        string normAdjusted = DesjardinsPdfParserService.NormalizeAscii(adjustedDescription ?? string.Empty);

        if (string.IsNullOrEmpty(normOriginal) && string.IsNullOrEmpty(normAdjusted))
            return null;

        foreach (var rule in rules)
        {
            if (!rule.EstActive || string.IsNullOrWhiteSpace(rule.Motif))
                continue;

            string normMotif = DesjardinsPdfParserService.NormalizeAscii(rule.Motif);
            if (string.IsNullOrEmpty(normMotif))
                continue;

            if ((!string.IsNullOrEmpty(normOriginal) && normOriginal.Contains(normMotif, StringComparison.Ordinal)) ||
                (!string.IsNullOrEmpty(normAdjusted) && normAdjusted.Contains(normMotif, StringComparison.Ordinal)))
            {
                return rule;
            }
        }

        return null;
    }

    /// <summary>
    /// Propose un mot-clé propre à partir d'une description de relevé bancaire
    /// (ex. "PAIEMENT CAISSE - MERCI" -> "PAIEMENT CAISSE").
    /// </summary>
    public static string SuggestKeywordFromDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
            return string.Empty;

        string cleaned = description.Trim();
        int sepIdx = cleaned.IndexOf(" - ", StringComparison.Ordinal);
        if (sepIdx >= 3)
            cleaned = cleaned[..sepIdx].Trim();

        if (cleaned.Length > 40)
            cleaned = cleaned[..40].Trim();

        return cleaned;
    }
}
