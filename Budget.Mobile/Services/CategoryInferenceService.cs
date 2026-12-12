using System.Text.RegularExpressions;
using Budget.Mobile.Models;

namespace Budget.Mobile.Services;

public class CategoryInferenceResult
{
    public TypeCategorie? Categorie { get; set; }
    public string? SuggestedDescription { get; set; }
    public bool IsDuplicate { get; set; }
    public string? DuplicateWarning { get; set; }
}

public class CategoryInferenceService
{
    // Mots trop génériques qui ne doivent jamais déclencher une correspondance seuls
    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "de", "du", "la", "le", "les", "des", "au", "aux", "et", "en", "sur", "pour", "par",
        "chez", "inc", "ltd", "ltee", "cie", "co", "com", "ca", "qc", "on", "can", "canada",
        "montreal", "quebec", "laval", "longueuil", "achat", "carte", "debit", "credit",
        "paiement", "facture", "virement", "interac", "depot", "retrait", "guichet",
        "direct", "preautorise", "desjardins", "caisse", "merci", "purchase", "payment",
        "tx", "incl", "ob", "wl", "sq", "rue", "st", "ste", "saint", "sainte", "jean", "talon"
    };

    private static readonly string[] BankPrefixesToStrip =
    {
        "achat par carte de debit",
        "achat par carte",
        "paiement de facture",
        "paiement preautorise",
        "virement interac",
        "depot direct",
        "retrait au guichet",
        "frais de service"
    };

    private sealed class HistoricalSignature
    {
        public string RawDescription { get; init; } = string.Empty;
        public string Normalized { get; init; } = string.Empty;
        public string[] Tokens { get; init; } = Array.Empty<string>();
        public TypeCategorie Categorie { get; init; }
        public DateTime MostRecentDate { get; init; }
        public int Count { get; init; }
    }

    public List<CategoryInferenceResult> InferAll(
        IReadOnlyList<ParsedBankTransaction> parsedTransactions,
        IReadOnlyList<Depense> existingHistory)
    {
        var signatures = BuildSignatures(existingHistory);
        var results = new List<CategoryInferenceResult>(parsedTransactions.Count);

        foreach (var tx in parsedTransactions)
        {
            var match = InferCategory(tx.Description, signatures);
            var duplicate = FindPotentialDuplicate(tx, existingHistory);

            results.Add(new CategoryInferenceResult
            {
                Categorie = match?.Categorie,
                SuggestedDescription = match?.RawDescription,
                IsDuplicate = duplicate != null,
                DuplicateWarning = duplicate != null
                    ? $"⚠ Doublon potentiel : « {duplicate.Description} » le {duplicate.Date_Depense:dd/MM/yyyy} ({duplicate.Montant:C2})"
                    : null
            });
        }

        return results;
    }

    private static List<HistoricalSignature> BuildSignatures(IReadOnlyList<Depense> history)
    {
        var list = new List<HistoricalSignature>();

        var grouped = history
            .Where(d => !string.IsNullOrWhiteSpace(d.Description))
            .Select(d => new { Depense = d, Norm = NormalizeForMatching(d.Description) })
            .Where(x => !string.IsNullOrWhiteSpace(x.Norm))
            .GroupBy(x => x.Norm);

        foreach (var group in grouped)
        {
            // Catégorie majoritaire pour cette description normalisée (en cas d'égalité, la plus récente gagne)
            var bestCatGroup = group
                .GroupBy(x => x.Depense.Categorie)
                .OrderByDescending(cg => cg.Count())
                .ThenByDescending(cg => cg.Max(x => x.Depense.Date_Depense))
                .First();

            var latest = bestCatGroup
                .OrderByDescending(x => x.Depense.Date_Depense)
                .First().Depense;

            list.Add(new HistoricalSignature
            {
                RawDescription = latest.Description,
                Normalized = group.Key,
                Tokens = ExtractSignificantTokens(group.Key),
                Categorie = bestCatGroup.Key,
                MostRecentDate = latest.Date_Depense,
                Count = bestCatGroup.Count()
            });
        }

        return list;
    }

    private static HistoricalSignature? InferCategory(string description, List<HistoricalSignature> signatures)
    {
        if (string.IsNullOrWhiteSpace(description) || signatures.Count == 0)
            return null;

        string normTx = NormalizeForMatching(description);
        if (string.IsNullOrWhiteSpace(normTx))
            return null;

        string[] txTokens = ExtractSignificantTokens(normTx);

        // Niveau 1 : Correspondance exacte normalisée (ex: "FROMAGERIE HAMEL" == "Fromagerie Hamel")
        var exact = signatures.FirstOrDefault(s => s.Normalized == normTx);
        if (exact != null)
            return exact;

        // Niveau 2 : La description connue en BD est contenue en mots entiers dans le libellé bancaire
        // Ex : BD = "Maxi" → PDF = "MAXI MONTREAL JEAN-TAL"
        // Ex : BD = "Netflix" → PDF = "NETFLIX.COM"
        // Ex : BD = "SAQ" → PDF = "SAQ23055 MARCHE JEAN-T" (après séparation lettres/chiffres : "saq 23055 ...")
        HistoricalSignature? bestContains = null;
        int bestContainsScore = 0;

        foreach (var sig in signatures)
        {
            if (sig.Normalized.Length < 3) continue;
            if (sig.Tokens.Length == 0) continue;

            // Vérifier si tous les tokens significatifs de la signature BD apparaissent dans la transaction
            bool allSigTokensMatch = sig.Tokens.All(st =>
                txTokens.Any(tt => tt == st || (st.Length >= 5 && tt.StartsWith(st, StringComparison.Ordinal))));

            if (!allSigTokensMatch) continue;

            // Score privilégiant les correspondances les plus spécifiques (plus de tokens / plus longues)
            int score = sig.Tokens.Sum(t => t.Length) * 10 + Math.Min(sig.Count, 20);
            if (score > bestContainsScore ||
                (score == bestContainsScore && bestContains != null && sig.MostRecentDate > bestContains.MostRecentDate))
            {
                bestContainsScore = score;
                bestContains = sig;
            }
        }

        if (bestContains != null)
            return bestContains;

        // Niveau 3 : Le libellé bancaire (souvent tronqué à 22 caractères sur Desjardins) est un préfixe
        // d'une description plus longue en BD (ex: PDF = "LE ECOLE DE MUSIQUE D", BD = "L'école de musique ...")
        if (txTokens.Length >= 2)
        {
            HistoricalSignature? bestOverlap = null;
            double bestRatio = 0;

            foreach (var sig in signatures)
            {
                if (sig.Tokens.Length < 2) continue;

                int matched = txTokens.Count(tt =>
                    sig.Tokens.Any(st => st == tt || (tt.Length >= 5 && st.StartsWith(tt, StringComparison.Ordinal))));

                double ratio = (double)matched / Math.Max(txTokens.Length, sig.Tokens.Length);
                if (matched >= 2 && ratio >= 0.6)
                {
                    if (ratio > bestRatio ||
                        (Math.Abs(ratio - bestRatio) < 0.001 && bestOverlap != null && sig.Count > bestOverlap.Count))
                    {
                        bestRatio = ratio;
                        bestOverlap = sig;
                    }
                }
            }

            if (bestOverlap != null)
                return bestOverlap;
        }

        // Aucun match fiable → vide (l'utilisateur choisira la catégorie)
        return null;
    }

    private static Depense? FindPotentialDuplicate(ParsedBankTransaction tx, IReadOnlyList<Depense> existingHistory)
    {
        return existingHistory
            .Where(d =>
                Math.Abs(d.Montant - tx.Montant) < 0.01m &&
                d.Est_Revenu == tx.EstRevenu &&
                Math.Abs((d.Date_Depense.Date - tx.Date.Date).TotalDays) <= 3)
            .OrderBy(d => Math.Abs((d.Date_Depense.Date - tx.Date.Date).TotalDays))
            .FirstOrDefault();
    }

    internal static string NormalizeForMatching(string input)
    {
        string ascii = DesjardinsPdfParserService.NormalizeAscii(input);

        // Séparer les frontières lettres/chiffres (ex: "SAQ23055" → "saq 23055")
        ascii = Regex.Replace(ascii, @"([a-z])(\d)", "$1 $2");
        ascii = Regex.Replace(ascii, @"(\d)([a-z])", "$1 $2");

        // Remplacer la ponctuation (* . - / ' ( ) #) par des espaces
        ascii = Regex.Replace(ascii, @"[^a-z0-9]+", " ").Trim();

        foreach (var prefix in BankPrefixesToStrip)
        {
            if (ascii.StartsWith(prefix + " ", StringComparison.Ordinal))
            {
                ascii = ascii[(prefix.Length + 1)..].Trim();
                break;
            }
        }

        return ascii;
    }

    private static string[] ExtractSignificantTokens(string normalized)
    {
        return normalized
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length >= 3 && !t.All(char.IsDigit) && !StopWords.Contains(t))
            .Distinct()
            .ToArray();
    }
}
