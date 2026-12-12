using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace Budget.Mobile.Services;

public class ParsedBankTransaction
{
    public DateTime Date { get; set; }
    public string Description { get; set; } = string.Empty;
    public string OriginalDescription { get; set; } = string.Empty;
    public decimal Montant { get; set; }
    public bool EstRevenu { get; set; }
}

public class PdfParseResult
{
    public string FormatDetecte { get; set; } = "Inconnu";
    public DateTime? DateReleve { get; set; }
    public List<ParsedBankTransaction> Transactions { get; set; } = new();
    public List<string> Avertissements { get; set; } = new();
}

public class DesjardinsPdfParserService
{
    private const double LineYTolerance = 3.0;

    private static readonly Dictionary<string, int> FrenchMonths = new(StringComparer.OrdinalIgnoreCase)
    {
        ["jan"] = 1, ["janv"] = 1, ["janvier"] = 1, ["january"] = 1,
        ["fev"] = 2, ["fevr"] = 2, ["fevrier"] = 2, ["feb"] = 2, ["february"] = 2,
        ["mar"] = 3, ["mars"] = 3, ["march"] = 3,
        ["avr"] = 4, ["avril"] = 4, ["apr"] = 4, ["april"] = 4,
        ["mai"] = 5, ["may"] = 5,
        ["jun"] = 6, ["juin"] = 6, ["june"] = 6,
        ["jul"] = 7, ["juil"] = 7, ["juillet"] = 7, ["july"] = 7,
        ["aou"] = 8, ["aout"] = 8, ["aug"] = 8, ["august"] = 8,
        ["sep"] = 9, ["sept"] = 9, ["septembre"] = 9, ["september"] = 9,
        ["oct"] = 10, ["octobre"] = 10, ["october"] = 10,
        ["nov"] = 11, ["novembre"] = 11, ["november"] = 11,
        ["dec"] = 12, ["decembre"] = 12, ["december"] = 12,
    };

    // Ex: "DATE DU RELEVÉ  Jour 01 Mois 10 Année 2026"
    private static readonly Regex StatementDateJourMoisAnneeRegex = new(
        @"Jour\s+(?<day>\d{1,2})\s+Mois\s+(?<month>\d{1,2})\s+Ann[eé]e\s+(?<year>\d{4})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Ex: "Du 1er janvier 2026 au 31 janvier 2026" ou "Du 15 décembre 2025 au 14 janvier 2026"
    private static readonly Regex PeriodFrenchRegex = new(
        @"du\s+(?<d1>\d{1,2})(?:er)?\s+(?<m1>[a-zA-Zéèêëàâîïôöùûç\.]+)\s+(?<y1>\d{4})\s+au\s+(?<d2>\d{1,2})(?:er)?\s+(?<m2>[a-zA-Zéèêëàâîïôöùûç\.]+)\s+(?<y2>\d{4})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Ex: "2026-10-01" ou "01/10/2026"
    private static readonly Regex IsoDateRegex = new(
        @"\b(?<year>20\d{2})[-/](?<month>\d{1,2})[-/](?<day>\d{1,2})\b",
        RegexOptions.Compiled);

    // Ex: "octobre 2026"
    private static readonly Regex MonthYearRegex = new(
        @"\b(?<month>janvier|f[eé]vrier|mars|avril|mai|juin|juillet|ao[uû]t|septembre|octobre|novembre|d[eé]cembre)\s+(?<year>20\d{2})\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Montant canadien : "9,19", "1 234,56", "83,17CR", "83,17 CR", "-45,20", "45,20-", "45.20 $"
    private static readonly Regex AmountRegex = new(
        @"^(?<leadSign>-)?\s*\$?\s*(?<num>\d{1,3}(?:[\s\u00A0]\d{3})*[.,]\d{2}|\d+[.,]\d{2})\s*\$?\s*(?<trail>CR|-)?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Lignes à ignorer dans les tableaux
    private static readonly string[] IgnoredLinePrefixes =
    {
        "solde reporte", "solde precedent", "solde anterieur", "solde final", "nouveau solde",
        "total des achats", "total des retraits", "total des depots", "total des transactions",
        "paiement minimum", "limite de credit", "credit disponible", "taux d'interet",
        "frais d'interet", "bonidollars", "page :", "page ", "date du releve",
        "transactions effectuees", "date de transaction", "date d'inscription",
        "sous-total", "sommaire du compte"
    };

    private sealed class VisualLine
    {
        public double Y { get; init; }
        public List<Word> Words { get; init; } = new();
        public string Text => string.Join(" ", Words.Select(w => w.Text));
    }

    private sealed class CardTableColumns
    {
        public double DateEndX { get; set; }
        public double DescriptionStartX { get; set; }
        public double? BonidollarsStartX { get; set; }
        public double? BonidollarsEndX { get; set; }
        public double MontantHeaderLeftX { get; set; }
        public double MontantStartX { get; set; }
        public double? CityColumnX { get; set; }
    }

    private sealed class AccountTableColumns
    {
        public double DescriptionStartX { get; set; }
        public double DescriptionEndX { get; set; }
        public double? FraisCenterX { get; set; }
        public double RetraitCenterX { get; set; }
        public double DepotCenterX { get; set; }
        public double? SoldeCenterX { get; set; }
    }

    public PdfParseResult ParseFile(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        return ParseStream(stream);
    }

    public PdfParseResult ParseStream(Stream pdfStream)
    {
        var result = new PdfParseResult();

        using var document = PdfDocument.Open(pdfStream);
        var allPagesLines = new List<List<VisualLine>>();

        foreach (var page in document.GetPages())
        {
            var words = page.GetWords().ToList();
            allPagesLines.Add(GroupIntoVisualLines(words));
        }

        // 1. Détection de la date du relevé (pour résoudre l'année des transactions J M)
        var statementDate = ExtractStatementDate(allPagesLines);
        result.DateReleve = statementDate;
        int referenceYear = statementDate?.Year ?? DateTime.Now.Year;
        int referenceMonth = statementDate?.Month ?? DateTime.Now.Month;

        // 2. Déterminer le type de relevé (Carte Desjardins vs Compte bancaire Desjardins)
        bool hasCardHeaders = allPagesLines.Any(lines => FindCardHeader(lines) != null);
        bool hasAccountHeaders = allPagesLines.Any(lines => FindAccountHeader(lines) != null);

        if (hasCardHeaders)
        {
            result.FormatDetecte = DetectCardBrand(allPagesLines);
            foreach (var pageLines in allPagesLines)
            {
                var parsed = ParseCardPage(pageLines, referenceYear, referenceMonth);
                result.Transactions.AddRange(parsed);
            }
        }
        else if (hasAccountHeaders)
        {
            result.FormatDetecte = "Relevé de compte Desjardins";
            decimal? previousBalance = null;
            foreach (var pageLines in allPagesLines)
            {
                var parsed = ParseAccountPage(pageLines, referenceYear, referenceMonth, ref previousBalance);
                result.Transactions.AddRange(parsed);
            }
        }
        else
        {
            // 3. Fallback générique ligne par ligne si les en-têtes standards n'ont pas été reconnus
            result.FormatDetecte = "Relevé PDF (détection générique)";
            foreach (var pageLines in allPagesLines)
            {
                var parsed = ParseGenericFallbackPage(pageLines, referenceYear, referenceMonth);
                result.Transactions.AddRange(parsed);
            }
        }

        if (result.Transactions.Count == 0)
        {
            result.Avertissements.Add("Aucune transaction n'a pu être extraite de ce PDF. Vérifiez qu'il s'agit bien d'un relevé texte (et non d'un scan image).");
        }

        return result;
    }

    private static string DetectCardBrand(List<List<VisualLine>> allPagesLines)
    {
        foreach (var line in allPagesLines.SelectMany(p => p).Take(40))
        {
            var norm = NormalizeAscii(line.Text);
            if (norm.Contains("mastercard")) return "Relevé Mastercard Desjardins";
            if (norm.Contains("visa")) return "Relevé Visa Desjardins";
        }
        return "Relevé Carte Desjardins";
    }

    private static List<VisualLine> GroupIntoVisualLines(List<Word> words)
    {
        var lines = new List<VisualLine>();
        if (words.Count == 0) return lines;

        // Dans PdfPig, Y=0 est en bas de page : on trie du haut vers le bas
        var sorted = words
            .OrderByDescending(w => w.BoundingBox.Bottom)
            .ThenBy(w => w.BoundingBox.Left)
            .ToList();

        foreach (var word in sorted)
        {
            var targetLine = lines.FirstOrDefault(l => Math.Abs(l.Y - word.BoundingBox.Bottom) <= LineYTolerance);
            if (targetLine == null)
            {
                targetLine = new VisualLine { Y = word.BoundingBox.Bottom };
                lines.Add(targetLine);
            }
            targetLine.Words.Add(word);
        }

        foreach (var line in lines)
        {
            line.Words.Sort((a, b) => a.BoundingBox.Left.CompareTo(b.BoundingBox.Left));
        }

        return lines.OrderByDescending(l => l.Y).ToList();
    }

    private static DateTime? ExtractStatementDate(List<List<VisualLine>> allPagesLines)
    {
        foreach (var line in allPagesLines.SelectMany(p => p))
        {
            var text = line.Text;

            // Format carte Desjardins : "DATE DU RELEVÉ  Jour 01 Mois 10 Année 2026"
            var mCard = StatementDateJourMoisAnneeRegex.Match(text);
            if (mCard.Success &&
                int.TryParse(mCard.Groups["day"].Value, out int d) &&
                int.TryParse(mCard.Groups["month"].Value, out int m) &&
                int.TryParse(mCard.Groups["year"].Value, out int y))
            {
                return SafeCreateDate(y, m, d);
            }

            // Format période compte : "Du 15 décembre 2025 au 14 janvier 2026"
            var mPeriod = PeriodFrenchRegex.Match(text);
            if (mPeriod.Success &&
                int.TryParse(mPeriod.Groups["d2"].Value, out int d2) &&
                TryParseMonthWord(mPeriod.Groups["m2"].Value, out int m2) &&
                int.TryParse(mPeriod.Groups["y2"].Value, out int y2))
            {
                return SafeCreateDate(y2, m2, d2);
            }
        }

        // Recherche secondaire : date ISO ou "mois année"
        foreach (var line in allPagesLines.SelectMany(p => p).Take(80))
        {
            var mIso = IsoDateRegex.Match(line.Text);
            if (mIso.Success &&
                int.TryParse(mIso.Groups["year"].Value, out int y) &&
                int.TryParse(mIso.Groups["month"].Value, out int m) &&
                int.TryParse(mIso.Groups["day"].Value, out int d) &&
                m is >= 1 and <= 12 && d is >= 1 and <= 31)
            {
                return SafeCreateDate(y, m, d);
            }

            var mMonthYear = MonthYearRegex.Match(line.Text);
            if (mMonthYear.Success &&
                TryParseMonthWord(mMonthYear.Groups["month"].Value, out int mMy) &&
                int.TryParse(mMonthYear.Groups["year"].Value, out int yMy))
            {
                return SafeCreateDate(yMy, mMy, DateTime.DaysInMonth(yMy, mMy));
            }
        }

        return null;
    }

    // =========================================================================
    // 1. PARSEUR CARTE DE CRÉDIT DESJARDINS (Mastercard / Visa)
    // =========================================================================

    private static (int HeaderIndex, CardTableColumns Columns)? FindCardHeader(List<VisualLine> lines, int startIndex = 0)
    {
        for (int i = startIndex; i < lines.Count; i++)
        {
            var cols = TryParseCardHeaderLine(lines[i]);
            if (cols != null)
                return (i, cols);
        }

        return null;
    }

    private static CardTableColumns? TryParseCardHeaderLine(VisualLine line)
    {
        var norm = NormalizeAscii(line.Text);
        bool hasDesc = norm.Contains("description");
        bool hasMontant = norm.Contains("montant") || norm.Contains("amount");
        bool hasCardCue = norm.Contains("transaction") || norm.Contains("inscription") ||
                          norm.Contains("bonidollars") || norm.Contains("remise") || norm.Contains("bonus");

        if (!(hasDesc && hasMontant && hasCardCue))
            return null;

        var descWord = line.Words.FirstOrDefault(w => NormalizeAscii(w.Text).Contains("description"));
        var montantWord = line.Words.LastOrDefault(w =>
        {
            var nw = NormalizeAscii(w.Text);
            return nw.Contains("montant") || nw.Contains("amount");
        });
        var boniWord = line.Words.FirstOrDefault(w =>
        {
            var nw = NormalizeAscii(w.Text);
            return nw.Contains("bonidollars") || nw.Contains("remise") || nw.Contains("bonus");
        });
        var inscriptionWord = line.Words.FirstOrDefault(w => NormalizeAscii(w.Text).Contains("inscription"));

        if (descWord == null || montantWord == null) return null;

        double dateEndX = inscriptionWord != null
            ? inscriptionWord.BoundingBox.Right + 4.0
            : descWord.BoundingBox.Left - 10.0;

        double descStartX = dateEndX;

        // La colonne Montant est alignée à droite sous "Montant" :
        // s'il y a une colonne BONIDOLLARS, Montant commence strictement après elle ;
        // sinon (nouveau format Desjardins modernisé), on laisse une marge à gauche du titre "Montant".
        double montantStartX = boniWord != null
            ? boniWord.BoundingBox.Right + 2.0
            : montantWord.BoundingBox.Left - 35.0;

        return new CardTableColumns
        {
            DateEndX = dateEndX,
            DescriptionStartX = descStartX,
            BonidollarsStartX = boniWord?.BoundingBox.Left - 4.0,
            BonidollarsEndX = boniWord?.BoundingBox.Right + 2.0,
            MontantHeaderLeftX = montantWord.BoundingBox.Left,
            MontantStartX = montantStartX
        };
    }

    private static List<ParsedBankTransaction> ParseCardPage(List<VisualLine> lines, int refYear, int refMonth)
    {
        var results = new List<ParsedBankTransaction>();
        var headerInfo = FindCardHeader(lines);
        if (headerInfo == null) return results;

        int headerIdx = headerInfo.Value.HeaderIndex;
        var cols = headerInfo.Value.Columns;

        // Déterminer la fin de la zone de transactions (avant les blocs récapitulatifs de récompenses en bas de page)
        int endIdx = lines.Count;
        for (int i = headerIdx + 1; i < lines.Count; i++)
        {
            var norm = NormalizeAscii(lines[i].Text);
            if (norm.Contains("bonidollars accumules") || norm.Contains("message important"))
            {
                endIdx = i;
                break;
            }
        }

        // Affiner la frontière gauche de la colonne Montant UNIQUEMENT si le tableau possède une colonne BONIDOLLARS
        // (évite de confondre les "%" du tableau de récompenses en bas de page avec une colonne BONIDOLLARS).
        if (cols.BonidollarsStartX.HasValue)
        {
            double? maxPercentRight = null;
            for (int i = headerIdx + 1; i < endIdx; i++)
            {
                foreach (var w in lines[i].Words)
                {
                    if ((w.Text == "%" || w.Text.EndsWith("%")) &&
                        w.BoundingBox.Left >= cols.BonidollarsStartX.Value - 15.0 &&
                        w.BoundingBox.Right < cols.MontantHeaderLeftX)
                    {
                        if (maxPercentRight == null || w.BoundingBox.Right > maxPercentRight.Value)
                            maxPercentRight = w.BoundingBox.Right;
                    }
                }
            }

            if (maxPercentRight.HasValue)
            {
                cols.BonidollarsEndX = Math.Max(cols.BonidollarsEndX ?? 0, maxPercentRight.Value + 2.0);
                cols.MontantStartX = Math.Max(cols.MontantStartX, cols.BonidollarsEndX.Value);
            }
        }

        // Détecter la position X de la sous-colonne Ville/Province dans Description
        // (sur l'ancien format Desjardins, toutes les villes "MONTREAL", "PARIS", etc. sont alignées sur la même colonne X)
        cols.CityColumnX = DetectCardCityColumnX(lines, headerIdx + 1, endIdx, cols);

        for (int i = headerIdx + 1; i < endIdx; i++)
        {
            var line = lines[i];
            if (line.Words.Count < 3) continue;

            // Si un second tableau de transactions apparaît sur la même page (ex: "OPÉRATIONS AU COMPTE"),
            // on met à jour les colonnes et on continue.
            var newHeaderCols = TryParseCardHeaderLine(line);
            if (newHeaderCols != null)
            {
                cols = newHeaderCols;
                cols.CityColumnX = DetectCardCityColumnX(lines, i + 1, endIdx, cols);
                continue;
            }

            var normLine = NormalizeAscii(line.Text);
            if (IsIgnoredLine(normLine)) continue;

            // Tenter d'extraire la date de transaction en début de ligne
            if (!TryExtractCardDates(line.Words, cols, refYear, refMonth, out var txDate, out int descFirstWordIdx))
                continue;

            // Extraire les mots de la colonne Montant (strictement à droite de BONIDOLLARS)
            var montantWords = line.Words
                .Skip(descFirstWordIdx)
                .Where(w => w.BoundingBox.Left >= cols.MontantStartX)
                .ToList();

            if (montantWords.Count == 0) continue;

            string montantRaw = string.Join(" ", montantWords.Select(w => w.Text)).Trim();
            if (!TryParseAmount(montantRaw, out decimal montant, out bool isCredit))
                continue;

            // Extraire les mots de la colonne Description (entre les dates et BONIDOLLARS/Montant)
            double descRightLimit = cols.BonidollarsStartX ?? cols.MontantStartX;
            var descWords = line.Words
                .Skip(descFirstWordIdx)
                .Where(w => w.BoundingBox.Right <= descRightLimit + 2.0)
                .Where(w => w.Text != "%" && !w.Text.EndsWith("%"))
                .ToList();

            // Retirer un éventuel pourcentage BONIDOLLARS qui aurait débordé légèrement à gauche de BonidollarsStartX
            RemoveTrailingPercentageToken(descWords);

            if (descWords.Count == 0) continue;

            string originalDesc = string.Join(" ", descWords.Select(w => w.Text)).Trim();
            string cleanDesc = ExtractCleanCardMerchantName(descWords, cols.CityColumnX);

            if (string.IsNullOrWhiteSpace(cleanDesc))
                cleanDesc = originalDesc;

            results.Add(new ParsedBankTransaction
            {
                Date = txDate,
                Description = cleanDesc,
                OriginalDescription = originalDesc,
                Montant = Math.Abs(montant),
                EstRevenu = isCredit
            });
        }

        return results;
    }

    private static double? DetectCardCityColumnX(List<VisualLine> lines, int startIndex, int endIndex, CardTableColumns cols)
    {
        double descRightLimit = cols.BonidollarsStartX ?? cols.MontantStartX;
        var candidateCityStarts = new List<double>();

        for (int i = startIndex; i < endIndex; i++)
        {
            var words = lines[i].Words;
            if (words.Count < 5) continue;

            // Vérifier rapidement que la ligne commence par des dates (4 petits nombres J M J M ou date)
            if (!LooksLikeCardDateStart(words)) continue;

            var descWords = words
                .Where(w => w.BoundingBox.Left >= cols.DateEndX - 5.0 && w.BoundingBox.Right <= descRightLimit + 2.0)
                .Where(w => w.Text != "%" && !w.Text.EndsWith("%"))
                .ToList();

            RemoveTrailingPercentageToken(descWords);
            if (descWords.Count < 2) continue;

            // Trouver le plus grand écart horizontal entre 2 mots consécutifs dans la zone Description
            double maxGap = 0;
            double gapRightWordLeft = 0;
            for (int j = 0; j < descWords.Count - 1; j++)
            {
                double gap = descWords[j + 1].BoundingBox.Left - descWords[j].BoundingBox.Right;
                // Ignorer l'écart juste avant le code province/pays final de 2 lettres
                bool nextIsLastTwoLetterCode = (j + 1 == descWords.Count - 1) &&
                                               descWords[j + 1].Text.Length == 2 &&
                                               descWords[j + 1].Text.All(char.IsLetter);
                if (nextIsLastTwoLetterCode) continue;

                if (gap > maxGap)
                {
                    maxGap = gap;
                    gapRightWordLeft = descWords[j + 1].BoundingBox.Left;
                }
            }

            // Un écart d'au moins 12pt dans la colonne Description indique généralement le début de la sous-colonne Ville
            if (maxGap >= 12.0)
            {
                candidateCityStarts.Add(gapRightWordLeft);
            }
        }

        if (candidateCityStarts.Count < 3) return null;

        // Trouver la position X modale (regroupée par tranches de 4pt)
        var bestBucket = candidateCityStarts
            .GroupBy(x => Math.Round(x / 4.0) * 4.0)
            .OrderByDescending(g => g.Count())
            .First();

        // Exiger un consensus raisonnable (au moins 3 lignes alignées à cette coordonnée X)
        if (bestBucket.Count() < 3) return null;

        return bestBucket.Average();
    }

    private static string ExtractCleanCardMerchantName(List<Word> descWords, double? cityColumnX)
    {
        if (cityColumnX.HasValue)
        {
            var merchantWords = descWords
                .Where(w => w.BoundingBox.Left < cityColumnX.Value - 3.0)
                .ToList();

            if (merchantWords.Count > 0)
            {
                return string.Join(" ", merchantWords.Select(w => w.Text)).Trim();
            }
        }

        // Repli si pas de cityColumnX détecté : retirer le code province/pays de 2 lettres en fin de ligne
        var fallback = descWords.Select(w => w.Text).ToList();
        if (fallback.Count >= 3 && fallback[^1].Length == 2 && fallback[^1].All(char.IsUpper))
        {
            fallback.RemoveAt(fallback.Count - 1);
        }

        return string.Join(" ", fallback).Trim();
    }

    private static bool LooksLikeCardDateStart(List<Word> words)
    {
        if (words.Count >= 4 &&
            IsDayToken(words[0].Text) && IsMonthNumberToken(words[1].Text) &&
            IsDayToken(words[2].Text) && IsMonthNumberToken(words[3].Text))
        {
            return true;
        }
        return false;
    }

    private static bool TryExtractCardDates(
        List<Word> words,
        CardTableColumns cols,
        int refYear,
        int refMonth,
        out DateTime txDate,
        out int firstDescriptionWordIndex)
    {
        txDate = default;
        firstDescriptionWordIndex = 0;

        // Format exact Desjardins : "05 09  08 09  DESCRIPTION..." (4 tokens numériques : J M J M)
        if (words.Count >= 4 &&
            int.TryParse(words[0].Text, out int d1) && d1 is >= 1 and <= 31 &&
            int.TryParse(words[1].Text, out int m1) && m1 is >= 1 and <= 12 &&
            int.TryParse(words[2].Text, out int d2) && d2 is >= 1 and <= 31 &&
            int.TryParse(words[3].Text, out int m2) && m2 is >= 1 and <= 12)
        {
            txDate = ResolveDateWithYearRollover(d1, m1, refYear, refMonth);
            firstDescriptionWordIndex = 4;
            return true;
        }

        // Format "05 SEP  08 SEP  DESCRIPTION..."
        if (words.Count >= 4 &&
            int.TryParse(words[0].Text, out int dm1) && dm1 is >= 1 and <= 31 &&
            TryParseMonthWord(words[1].Text, out int mm1) &&
            int.TryParse(words[2].Text, out int dm2) && dm2 is >= 1 and <= 31 &&
            TryParseMonthWord(words[3].Text, out _))
        {
            txDate = ResolveDateWithYearRollover(dm1, mm1, refYear, refMonth);
            firstDescriptionWordIndex = 4;
            return true;
        }

        // Format "05/09  08/09" ou "2026-09-05"
        if (words.Count >= 2 && TryParseSingleDateToken(words[0].Text, refYear, refMonth, out var parsedFirst))
        {
            txDate = parsedFirst;
            firstDescriptionWordIndex = TryParseSingleDateToken(words[1].Text, refYear, refMonth, out _) ? 2 : 1;
            return true;
        }

        return false;
    }

    private static void RemoveTrailingPercentageToken(List<Word> descWords)
    {
        // Si les 2 derniers tokens ressemblent à "1,00" et "%" ou un token "1,00%"
        if (descWords.Count >= 1 && descWords[^1].Text.EndsWith("%"))
        {
            if (descWords[^1].Text == "%" && descWords.Count >= 2 && Regex.IsMatch(descWords[^2].Text, @"^\d+[.,]\d+$"))
            {
                descWords.RemoveAt(descWords.Count - 1);
                descWords.RemoveAt(descWords.Count - 1);
            }
            else if (Regex.IsMatch(descWords[^1].Text, @"^\d+[.,]\d+%$"))
            {
                descWords.RemoveAt(descWords.Count - 1);
            }
        }
    }

    // =========================================================================
    // 2. PARSEUR COMPTE BANCAIRE DESJARDINS (EOP / Épargne)
    // =========================================================================

    private static (int HeaderIndex, AccountTableColumns Columns)? FindAccountHeader(List<VisualLine> lines)
    {
        for (int i = 0; i < lines.Count; i++)
        {
            var norm = NormalizeAscii(lines[i].Text);
            bool hasRetrait = norm.Contains("retrait");
            bool hasDepot = norm.Contains("depot");

            if (hasRetrait && hasDepot)
            {
                var descWord = lines[i].Words.FirstOrDefault(w => NormalizeAscii(w.Text).Contains("description"));
                var fraisWord = lines[i].Words.FirstOrDefault(w => NormalizeAscii(w.Text).Contains("frais"));
                var retraitWord = lines[i].Words.FirstOrDefault(w => NormalizeAscii(w.Text).Contains("retrait"));
                var depotWord = lines[i].Words.FirstOrDefault(w => NormalizeAscii(w.Text).Contains("depot"));
                var soldeWord = lines[i].Words.LastOrDefault(w => NormalizeAscii(w.Text).Contains("solde"));

                if (retraitWord == null || depotWord == null) continue;

                double firstAmountColLeft = Math.Min(
                    fraisWord?.BoundingBox.Left ?? double.MaxValue,
                    retraitWord.BoundingBox.Left) - 20.0;

                return (i, new AccountTableColumns
                {
                    DescriptionStartX = descWord?.BoundingBox.Left - 5.0 ?? 60.0,
                    DescriptionEndX = firstAmountColLeft,
                    FraisCenterX = fraisWord != null ? (fraisWord.BoundingBox.Left + fraisWord.BoundingBox.Right) / 2.0 : null,
                    RetraitCenterX = (retraitWord.BoundingBox.Left + retraitWord.BoundingBox.Right) / 2.0,
                    DepotCenterX = (depotWord.BoundingBox.Left + depotWord.BoundingBox.Right) / 2.0,
                    SoldeCenterX = soldeWord != null ? (soldeWord.BoundingBox.Left + soldeWord.BoundingBox.Right) / 2.0 : null
                });
            }
        }

        return null;
    }

    private static List<ParsedBankTransaction> ParseAccountPage(
        List<VisualLine> lines,
        int refYear,
        int refMonth,
        ref decimal? previousBalance)
    {
        var results = new List<ParsedBankTransaction>();
        var headerInfo = FindAccountHeader(lines);
        if (headerInfo == null) return results;

        int headerIdx = headerInfo.Value.HeaderIndex;
        var cols = headerInfo.Value.Columns;

        for (int i = headerIdx + 1; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.Words.Count == 0) continue;

            var normLine = NormalizeAscii(line.Text);

            // Capturer le solde initial ("Solde reporté") pour la vérification par delta de solde
            if (normLine.Contains("solde reporte") || normLine.Contains("solde precedent"))
            {
                var soldeTokens = GroupAmountChunks(line.Words.Where(w => w.BoundingBox.Left >= cols.DescriptionEndX).ToList());
                if (soldeTokens.Count > 0 && TryParseAmount(soldeTokens[^1].Text, out decimal initBal, out _))
                {
                    previousBalance = initBal;
                }
                continue;
            }

            if (IsIgnoredLine(normLine)) continue;

            // Extraire la date en début de ligne (ex: "12 JAN", "12 01", "12/01", "2026-01-12")
            bool hasDate = TryExtractAccountDate(line.Words, refYear, refMonth, out var txDate, out int afterDateIdx);

            var amountWords = line.Words.Where(w => w.BoundingBox.Left >= cols.DescriptionEndX).ToList();
            var amountChunks = GroupAmountChunks(amountWords);

            if (!hasDate)
            {
                // Ligne de continuation de description (ex: nom du commerçant sur la 2e ligne)
                if (amountChunks.Count == 0 && results.Count > 0)
                {
                    var contWords = line.Words
                        .Where(w => w.BoundingBox.Left >= cols.DescriptionStartX - 10.0 && w.BoundingBox.Right <= cols.DescriptionEndX + 10.0)
                        .ToList();

                    if (contWords.Count > 0)
                    {
                        var extra = string.Join(" ", contWords.Select(w => w.Text)).Trim();
                        if (!string.IsNullOrWhiteSpace(extra) && !normLine.StartsWith("page "))
                        {
                            results[^1].Description = $"{results[^1].Description} - {extra}";
                            results[^1].OriginalDescription = $"{results[^1].OriginalDescription} {extra}";
                        }
                    }
                }
                continue;
            }

            if (amountChunks.Count == 0) continue;

            // Classifier chaque montant dans Frais / Retrait / Dépôt / Solde selon sa coordonnée X
            decimal? fraisAmount = null;
            decimal? retraitAmount = null;
            decimal? depotAmount = null;
            decimal? soldeAmount = null;

            foreach (var chunk in amountChunks)
            {
                if (!TryParseAmount(chunk.Text, out decimal val, out _)) continue;

                string targetCol = FindClosestAccountColumn(chunk.CenterX, cols);
                switch (targetCol)
                {
                    case "Frais": fraisAmount = Math.Abs(val); break;
                    case "Retrait": retraitAmount = Math.Abs(val); break;
                    case "Depot": depotAmount = Math.Abs(val); break;
                    case "Solde": soldeAmount = val; break;
                }
            }

            decimal? txAmount = null;
            bool estRevenu = false;

            if (depotAmount.HasValue && !retraitAmount.HasValue)
            {
                txAmount = depotAmount.Value;
                estRevenu = true;
            }
            else if (retraitAmount.HasValue)
            {
                txAmount = retraitAmount.Value;
                estRevenu = false;
            }
            else if (fraisAmount.HasValue)
            {
                txAmount = fraisAmount.Value;
                estRevenu = false;
            }

            // Vérification croisée avec la variation du solde si disponible
            if (txAmount.HasValue && soldeAmount.HasValue && previousBalance.HasValue)
            {
                decimal delta = soldeAmount.Value - previousBalance.Value;
                if (Math.Abs(Math.Abs(delta) - txAmount.Value) <= 0.02m)
                {
                    estRevenu = delta > 0;
                }
            }

            if (soldeAmount.HasValue)
            {
                previousBalance = soldeAmount.Value;
            }

            if (!txAmount.HasValue || txAmount.Value == 0) continue;

            var descWords = line.Words
                .Skip(afterDateIdx)
                .Where(w => w.BoundingBox.Right <= cols.DescriptionEndX + 5.0)
                .ToList();

            // Retirer un éventuel code d'opération court (ex: "DI", "PA", "VI", "VMD", "CHQ") au tout début
            if (descWords.Count >= 2 && descWords[0].Text.Length <= 3 && descWords[0].Text.All(char.IsUpper))
            {
                descWords.RemoveAt(0);
            }

            string desc = string.Join(" ", descWords.Select(w => w.Text)).Trim();
            if (string.IsNullOrWhiteSpace(desc)) continue;

            results.Add(new ParsedBankTransaction
            {
                Date = txDate,
                Description = desc,
                OriginalDescription = desc,
                Montant = txAmount.Value,
                EstRevenu = estRevenu
            });
        }

        return results;
    }

    private static string FindClosestAccountColumn(double x, AccountTableColumns cols)
    {
        var candidates = new List<(string Name, double Dist)>
        {
            ("Retrait", Math.Abs(x - cols.RetraitCenterX)),
            ("Depot", Math.Abs(x - cols.DepotCenterX))
        };

        if (cols.FraisCenterX.HasValue)
            candidates.Add(("Frais", Math.Abs(x - cols.FraisCenterX.Value)));
        if (cols.SoldeCenterX.HasValue)
            candidates.Add(("Solde", Math.Abs(x - cols.SoldeCenterX.Value)));

        return candidates.OrderBy(c => c.Dist).First().Name;
    }

    private sealed class AmountChunk
    {
        public string Text { get; init; } = string.Empty;
        public double CenterX { get; init; }
    }

    private static List<AmountChunk> GroupAmountChunks(List<Word> words)
    {
        var chunks = new List<AmountChunk>();
        if (words.Count == 0) return chunks;

        var current = new List<Word> { words[0] };
        for (int i = 1; i < words.Count; i++)
        {
            double gap = words[i].BoundingBox.Left - words[i - 1].BoundingBox.Right;
            // Un espace séparateur de milliers ("1 234,56") ou "CR" a un petit écart (< 8pt)
            if (gap < 8.0)
            {
                current.Add(words[i]);
            }
            else
            {
                chunks.Add(BuildChunk(current));
                current = new List<Word> { words[i] };
            }
        }
        chunks.Add(BuildChunk(current));
        return chunks;
    }

    private static AmountChunk BuildChunk(List<Word> words)
    {
        double left = words.Min(w => w.BoundingBox.Left);
        double right = words.Max(w => w.BoundingBox.Right);
        return new AmountChunk
        {
            Text = string.Join(" ", words.Select(w => w.Text)).Trim(),
            CenterX = (left + right) / 2.0
        };
    }

    private static bool TryExtractAccountDate(
        List<Word> words,
        int refYear,
        int refMonth,
        out DateTime txDate,
        out int afterDateIdx)
    {
        txDate = default;
        afterDateIdx = 0;

        if (words.Count >= 2 &&
            int.TryParse(words[0].Text, out int day) && day is >= 1 and <= 31 &&
            TryParseMonthWord(words[1].Text, out int month))
        {
            txDate = ResolveDateWithYearRollover(day, month, refYear, refMonth);
            afterDateIdx = 2;
            return true;
        }

        if (words.Count >= 2 &&
            int.TryParse(words[0].Text, out int dNum) && dNum is >= 1 and <= 31 &&
            int.TryParse(words[1].Text, out int mNum) && mNum is >= 1 and <= 12)
        {
            txDate = ResolveDateWithYearRollover(dNum, mNum, refYear, refMonth);
            afterDateIdx = 2;
            return true;
        }

        if (words.Count >= 1 && TryParseSingleDateToken(words[0].Text, refYear, refMonth, out var single))
        {
            txDate = single;
            afterDateIdx = 1;
            return true;
        }

        return false;
    }

    // =========================================================================
    // 3. FALLBACK GÉNÉRIQUE
    // =========================================================================

    private static List<ParsedBankTransaction> ParseGenericFallbackPage(List<VisualLine> lines, int refYear, int refMonth)
    {
        var results = new List<ParsedBankTransaction>();

        foreach (var line in lines)
        {
            if (line.Words.Count < 3) continue;
            var normLine = NormalizeAscii(line.Text);
            if (IsIgnoredLine(normLine)) continue;

            if (!TryExtractAccountDate(line.Words, refYear, refMonth, out var txDate, out int afterDateIdx))
                continue;

            var lastWord = line.Words[^1].Text;
            if (!TryParseAmount(lastWord, out decimal montant, out bool isCredit))
                continue;

            var descWords = line.Words.Skip(afterDateIdx).Take(line.Words.Count - afterDateIdx - 1).ToList();
            string desc = string.Join(" ", descWords.Select(w => w.Text)).Trim();
            if (string.IsNullOrWhiteSpace(desc)) continue;

            results.Add(new ParsedBankTransaction
            {
                Date = txDate,
                Description = desc,
                OriginalDescription = desc,
                Montant = Math.Abs(montant),
                EstRevenu = isCredit
            });
        }

        return results;
    }

    // =========================================================================
    // HELPERS (Dates, montants, normalisation)
    // =========================================================================

    private static bool TryParseAmount(string raw, out decimal amount, out bool isCredit)
    {
        amount = 0;
        isCredit = false;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        var m = AmountRegex.Match(raw.Trim());
        if (!m.Success) return false;

        string numPart = m.Groups["num"].Value
            .Replace("\u00A0", "")
            .Replace(" ", "")
            .Replace(",", ".");

        if (!decimal.TryParse(numPart, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amount))
            return false;

        bool hasLeadMinus = m.Groups["leadSign"].Value == "-";
        string trail = m.Groups["trail"].Value;
        bool hasTrailCredit = trail.Equals("CR", StringComparison.OrdinalIgnoreCase) || trail == "-";

        isCredit = hasLeadMinus || hasTrailCredit;
        return amount > 0;
    }

    private static bool TryParseSingleDateToken(string token, int refYear, int refMonth, out DateTime date)
    {
        date = default;

        // YYYY-MM-DD ou YYYY/MM/DD
        var mIso = Regex.Match(token, @"^(?<y>20\d{2})[-/](?<m>\d{1,2})[-/](?<d>\d{1,2})$");
        if (mIso.Success &&
            int.TryParse(mIso.Groups["y"].Value, out int y) &&
            int.TryParse(mIso.Groups["m"].Value, out int m) &&
            int.TryParse(mIso.Groups["d"].Value, out int d) &&
            m is >= 1 and <= 12 && d is >= 1 and <= 31)
        {
            date = SafeCreateDate(y, m, d);
            return true;
        }

        // DD/MM ou DD-MM
        var mDm = Regex.Match(token, @"^(?<d>\d{1,2})[-/](?<m>\d{1,2})$");
        if (mDm.Success &&
            int.TryParse(mDm.Groups["d"].Value, out int d2) && d2 is >= 1 and <= 31 &&
            int.TryParse(mDm.Groups["m"].Value, out int m2) && m2 is >= 1 and <= 12)
        {
            date = ResolveDateWithYearRollover(d2, m2, refYear, refMonth);
            return true;
        }

        return false;
    }

    private static DateTime ResolveDateWithYearRollover(int day, int month, int refYear, int refMonth)
    {
        // Ex : Relevé de janvier 2026 contenant des transactions de décembre → année 2025
        int year = month > refMonth ? refYear - 1 : refYear;
        return SafeCreateDate(year, month, day);
    }

    private static DateTime SafeCreateDate(int year, int month, int day)
    {
        int clampedMonth = Math.Clamp(month, 1, 12);
        int clampedDay = Math.Clamp(day, 1, DateTime.DaysInMonth(year, clampedMonth));
        return new DateTime(year, clampedMonth, clampedDay);
    }

    private static bool IsDayToken(string text) =>
        text.Length is 1 or 2 && int.TryParse(text, out int d) && d is >= 1 and <= 31;

    private static bool IsMonthNumberToken(string text) =>
        text.Length is 1 or 2 && int.TryParse(text, out int m) && m is >= 1 and <= 12;

    private static bool TryParseMonthWord(string raw, out int month)
    {
        var cleaned = NormalizeAscii(raw).TrimEnd('.');
        return FrenchMonths.TryGetValue(cleaned, out month);
    }

    private static bool IsIgnoredLine(string normalizedAsciiLine)
    {
        foreach (var prefix in IgnoredLinePrefixes)
        {
            if (normalizedAsciiLine.Contains(prefix))
                return true;
        }
        return false;
    }

    internal static string NormalizeAscii(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var formD = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(formD.Length);
        foreach (var c in formD)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
