using System.Globalization;
using System.Text;
using Budget.Mobile.Models;

namespace Budget.Mobile.Helpers;

public static class CsvExportHelper
{
    private static readonly CultureInfo DefaultCulture = new("fr-CA");

    /// <summary>
    /// Génère un fichier CSV compatible Excel français (UTF-8 avec BOM, séparateur ';', montants signés).
    /// </summary>
    public static string BuildTransactionsCsv(IEnumerable<Depense> transactions, CultureInfo? culture = null)
    {
        var fmt = culture ?? DefaultCulture;
        var sb = new StringBuilder();

        // BOM UTF-8 pour garantir l'affichage correct des accents à l'ouverture directe dans Excel
        sb.Append('\uFEFF');
        sb.AppendLine("Date;Description;Catégorie;Type;Fantôme;Montant");

        foreach (var tx in transactions)
        {
            string date = tx.Date_Depense.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string desc = EscapeCsvField(SanitizeForSpreadsheet(tx.Description ?? string.Empty));
            string cat = EscapeCsvField(SanitizeForSpreadsheet(CategoryHelper.GetNomAffichage(tx.Categorie)));
            string type = tx.Est_Revenu ? "Revenu" : "Dépense";
            string fantome = tx.Est_Fantome ? "Oui" : "Non";

            decimal signedAmount = tx.Est_Revenu ? tx.Montant : -tx.Montant;
            string montant = signedAmount.ToString("0.00", fmt);

            sb.Append(date).Append(';')
              .Append(desc).Append(';')
              .Append(cat).Append(';')
              .Append(type).Append(';')
              .Append(fantome).Append(';')
              .AppendLine(montant);
        }

        return sb.ToString();
    }

    public static string BuildSuggestedFileName(string prefix, DateTime localDate, string extension)
    {
        string cleanExt = extension.TrimStart('.');
        return $"{prefix}-{localDate:yyyy-MM-dd_HHmm}.{cleanExt}";
    }

    private static string SanitizeForSpreadsheet(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        // Neutralise l'injection de formules CSV/Excel (=, +, @, tabulation)
        char first = value[0];
        if (first is '=' or '+' or '@' or '\t' or '\r')
            return "'" + value;

        return value;
    }

    private static string EscapeCsvField(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        bool mustQuote = value.IndexOfAny([';', '"', '\r', '\n']) >= 0;
        if (!mustQuote)
            return value;

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
