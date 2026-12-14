using Budget.Mobile.Services;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Writer;
using Xunit;

namespace Budget.Mobile.Tests;

public sealed class DesjardinsPdfParserTests
{
    private readonly DesjardinsPdfParserService _parser = new();

    private static byte[] LoadTestFont()
    {
        var fontPath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "OpenSans-Regular.ttf");
        return File.ReadAllBytes(fontPath);
    }

    internal static byte[] BuildDesjardinsClassicCardPdf()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddTrueTypeFont(LoadTestFont());
        var page = builder.AddPage(PageSize.Letter);

        void Row(double y, params (double x, string text)[] cells)
        {
            foreach (var (x, text) in cells)
                page.AddText(text, 8.5, new PdfPoint(x, y), font);
        }

        Row(750, (30, "DATE DU RELEVÉ"), (130, "Jour 01 Mois 10 Année 2026"), (320, "DESJARDINS ODYSSEE WORLDELITE MASTERCARD"));
        Row(738, (500, "Page : 2 de 5"));
        Row(715, (30, "Transactions effectuées avec la carte de : TEST USER"), (430, "Carte : 5598 28** **** 3020"));
        Row(695, (30, "Date de transaction"), (125, "Date d'inscription"), (260, "Description"), (435, "BONIDOLLARS"), (515, "Montant"));
        Row(685, (42, "J"), (68, "M"), (135, "J"), (160, "M"));

        var rows = new (string d1, string m1, string d2, string m2, string merchant, string city, string prov, string boni, string amount, string? subline)[]
        {
            ("05", "09", "08", "09", "Twitch Interactive, In", "San FranciscoCA", "", "1,00 %", "9,19", null),
            ("08", "09", "08", "09", "MAXI MONTREAL JEAN-TAL", "MONTREAL", "QC", "3,00 %", "28,29", null),
            ("09", "09", "09", "09", "ARENANET", "4252472500", "WA", "1,00 %", "28,34", "20,00 DOLLAR AMERICAIN TX: 1.417000"),
            ("12", "09", "14", "09", "FROMAGERIE HAMEL", "MONTREAL", "QC", "3,00 %", "78,34", null),
            ("12", "09", "14", "09", "MICROSOFT*XBOX", "MISSISSAUGA", "ON", "1,00 %", "36,78", null),
            ("18", "09", "18", "09", "SAQ23055 MARCHE JEAN-T", "MONTREAL", "QC", "1,00 %", "77,55", null),
            ("18", "09", "18", "09", "MONDOU - JEAN-TALON", "MONTREAL", "QC", "1,00 %", "51,72", null),
            ("20", "09", "21", "09", "FIZZ (TX. INCL.)", "MONTREAL", "QC", "1,00 %", "40,88", null),
            ("22", "09", "22", "09", "NETFLIX.COM", "PARIS", "FR", "1,00 %", "13,19", "7,99 EURO TX: 1.650813"),
            ("24", "09", "24", "09", "KRYDRUFI", "HONG KONG", "HK", "", "83,17CR", "58,95 DOLLAR AMERICAIN TX: 1.410856"),
            ("26", "09", "28", "09", "WL *STEAM PURCHASE", "BELLEVUE", "WA", "1,00 %", "1 234,56", null),
            ("29", "09", "29", "09", "FONDATION INCONNUE", "MONTREAL", "QC", "1,00 %", "15,00", null),
        };

        double y = 665;
        foreach (var r in rows)
        {
            var cells = new List<(double, string)>
            {
                (40, r.d1), (66, r.m1), (133, r.d2), (158, r.m2),
                (205, r.merchant),
                (345, r.city),
                (515, r.amount)
            };
            if (!string.IsNullOrEmpty(r.prov)) cells.Add((415, r.prov));
            if (!string.IsNullOrEmpty(r.boni)) cells.Add((445, r.boni));

            Row(y, cells.ToArray());
            y -= 12;

            if (r.subline != null)
            {
                Row(y, (260, r.subline));
                y -= 12;
            }
        }

        return builder.Build();
    }

    [Fact]
    public void ParseStream_ClassicDesjardinsMastercard_ExtractsAll12TransactionsCorrectly()
    {
        using var stream = new MemoryStream(BuildDesjardinsClassicCardPdf());
        var result = _parser.ParseStream(stream);

        Assert.Contains("Mastercard", result.FormatDetecte);
        Assert.Equal(new DateTime(2026, 10, 1), result.DateReleve);
        Assert.Equal(12, result.Transactions.Count);

        Assert.Equal("Twitch Interactive, In", result.Transactions[0].Description);
        Assert.Equal(9.19m, result.Transactions[0].Montant);
        Assert.False(result.Transactions[0].EstRevenu);

        Assert.Equal("MAXI MONTREAL JEAN-TAL", result.Transactions[1].Description);
        Assert.Equal(new DateTime(2026, 9, 8), result.Transactions[1].Date);
        Assert.Equal(28.29m, result.Transactions[1].Montant);

        Assert.Equal("ARENANET", result.Transactions[2].Description);
        Assert.Equal(28.34m, result.Transactions[2].Montant);

        // Crédit (CR) détecté comme Revenu
        Assert.Equal("KRYDRUFI", result.Transactions[9].Description);
        Assert.Equal(83.17m, result.Transactions[9].Montant);
        Assert.True(result.Transactions[9].EstRevenu);

        // Espace séparateur de milliers
        Assert.Equal(1234.56m, result.Transactions[10].Montant);
    }

    [Fact]
    public void ParseStream_JanuaryStatementWithDecemberTransactions_HandlesYearRollover()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddTrueTypeFont(LoadTestFont());
        var page = builder.AddPage(PageSize.Letter);

        page.AddText("DATE DU RELEVÉ  Jour 05 Mois 01 Année 2026", 8.5, new PdfPoint(30, 750), font);
        page.AddText("DESJARDINS VISA", 8.5, new PdfPoint(350, 750), font);
        page.AddText("Date de transaction", 8.5, new PdfPoint(30, 700), font);
        page.AddText("Date d'inscription", 8.5, new PdfPoint(125, 700), font);
        page.AddText("Description", 8.5, new PdfPoint(260, 700), font);
        page.AddText("Montant", 8.5, new PdfPoint(500, 700), font);

        page.AddText("28", 8.5, new PdfPoint(40, 675), font);
        page.AddText("12", 8.5, new PdfPoint(65, 675), font);
        page.AddText("30", 8.5, new PdfPoint(133, 675), font);
        page.AddText("12", 8.5, new PdfPoint(158, 675), font);
        page.AddText("MAXI", 8.5, new PdfPoint(205, 675), font);
        page.AddText("50,00", 8.5, new PdfPoint(500, 675), font);

        page.AddText("02", 8.5, new PdfPoint(40, 660), font);
        page.AddText("01", 8.5, new PdfPoint(65, 660), font);
        page.AddText("03", 8.5, new PdfPoint(133, 660), font);
        page.AddText("01", 8.5, new PdfPoint(158, 660), font);
        page.AddText("FIZZ", 8.5, new PdfPoint(205, 660), font);
        page.AddText("40,00", 8.5, new PdfPoint(500, 660), font);

        using var stream = new MemoryStream(builder.Build());
        var result = _parser.ParseStream(stream);

        Assert.Equal(2, result.Transactions.Count);
        Assert.Equal(new DateTime(2025, 12, 28), result.Transactions[0].Date);
        Assert.Equal(new DateTime(2026, 1, 2), result.Transactions[1].Date);
    }

    [Fact]
    public void ParseStream_DesjardinsBankAccount_DistinguishesWithdrawalsAndDeposits()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddTrueTypeFont(LoadTestFont());
        var page = builder.AddPage(PageSize.Letter);

        page.AddText("Du 1er septembre 2026 au 30 septembre 2026", 8.5, new PdfPoint(30, 750), font);
        page.AddText("Date", 8.5, new PdfPoint(30, 700), font);
        page.AddText("Description", 8.5, new PdfPoint(100, 700), font);
        page.AddText("Retrait", 8.5, new PdfPoint(340, 700), font);
        page.AddText("Dépôt", 8.5, new PdfPoint(420, 700), font);
        page.AddText("Solde", 8.5, new PdfPoint(500, 700), font);

        page.AddText("Solde reporté", 8.5, new PdfPoint(100, 680), font);
        page.AddText("1 000,00", 8.5, new PdfPoint(495, 680), font);

        page.AddText("05 SEP", 8.5, new PdfPoint(30, 665), font);
        page.AddText("PA", 8.5, new PdfPoint(80, 665), font);
        page.AddText("Paiement de facture HYDRO-QUEBEC", 8.5, new PdfPoint(100, 665), font);
        page.AddText("125,50", 8.5, new PdfPoint(340, 665), font);
        page.AddText("874,50", 8.5, new PdfPoint(495, 665), font);

        page.AddText("15 SEP", 8.5, new PdfPoint(30, 650), font);
        page.AddText("DI", 8.5, new PdfPoint(80, 650), font);
        page.AddText("Dépôt direct PAIE EMPLOYEUR", 8.5, new PdfPoint(100, 650), font);
        page.AddText("2 500,00", 8.5, new PdfPoint(415, 650), font);
        page.AddText("3 374,50", 8.5, new PdfPoint(495, 650), font);

        using var stream = new MemoryStream(builder.Build());
        var result = _parser.ParseStream(stream);

        Assert.Equal(2, result.Transactions.Count);
        Assert.False(result.Transactions[0].EstRevenu);
        Assert.Equal(125.50m, result.Transactions[0].Montant);
        Assert.True(result.Transactions[1].EstRevenu);
        Assert.Equal(2500.00m, result.Transactions[1].Montant);
    }

    [Fact]
    public void ParseStream_ModernizedDesjardinsMultiTablePage_IgnoresBonidollarsSummaryAndExtractsBothTables()
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddTrueTypeFont(LoadTestFont());
        var page = builder.AddPage(PageSize.Letter);

        void Row(double y, params (double x, string text)[] cells)
        {
            foreach (var (x, text) in cells)
                page.AddText(text, 8.5, new PdfPoint(x, y), font);
        }

        Row(760, (30, "Date du relevé"), (120, "Jour 02 Mois 11 Année 2026"), (420, "Odyssée World Elite Mastercard"));
        Row(740, (30, "DESCRIPTION DES TRANSACTIONS COURANTES (Suite)"));
        Row(720, (30, "Transactions effectuées avec la carte de : TEST"), (470, "XXXX XXXX XXXX 3020"));
        Row(702, (30, "Date de transaction"), (115, "Date d'inscription"), (300, "Description"), (510, "Montant"));

        Row(685, (42, "2026/10/24"), (125, "2026/10/25"), (180, "BOULANGERIE JARRY MONTREAL QC"), (535, "6,35"));
        Row(672, (42, "2026/10/26"), (125, "2026/10/27"), (180, "MAXI MONTREAL JEAN-TAL MONTREAL QC"), (530, "57,83"));
        Row(659, (42, "2026/10/30"), (125, "2026/11/01"), (180, "CLINIQUE VETERINAIRE C MONTREAL QC"), (525, "416,21"));
        Row(646, (42, "2026/11/01"), (125, "2026/11/02"), (180, "GOOGLE*CLOUD FKGDX5 CC GOOGLE.COM NS"), (535, "0,04"));
        Row(630, (430, "Total :"), (520, "5 158,03"));

        Row(590, (30, "DESCRIPTION DES OPÉRATIONS AU COMPTE"));
        Row(572, (30, "Date de transaction"), (115, "Date d'inscription"), (300, "Description"), (510, "Montant"));
        Row(555, (42, "2026/10/15"), (125, "2026/10/15"), (180, "PAIEMENT CAISSE - MERCI"), (515, "5 000,00CR"));

        // Bloc BONIDOLLARS ACCUMULÉS en bas de page avec %
        Row(510, (30, "BONIDOLLARS ACCUMULÉS DEPUIS LE DERNIER RELEVÉ"));
        Row(470, (35, "Épicerie"), (200, "3 %"));
        Row(458, (35, "Restaurant"), (200, "3 %"));
        Row(446, (35, "Divertissement"), (200, "2 %"));
        Row(434, (35, "Autre achat"), (200, "1 %"));

        using var stream = new MemoryStream(builder.Build());
        var result = _parser.ParseStream(stream);

        Assert.Equal(5, result.Transactions.Count);
        Assert.Equal(new DateTime(2026, 10, 24), result.Transactions[0].Date);
        Assert.Equal(6.35m, result.Transactions[0].Montant);
        Assert.Equal(new DateTime(2026, 11, 1), result.Transactions[3].Date);
        Assert.Equal(0.04m, result.Transactions[3].Montant);
        Assert.Equal("PAIEMENT CAISSE - MERCI", result.Transactions[4].Description);
        Assert.Equal(5000.00m, result.Transactions[4].Montant);
        Assert.True(result.Transactions[4].EstRevenu);
    }

    [Fact]
    public void ParseStream_EmptyPdf_ReturnsZeroTransactionsWithoutThrowing()
    {
        var builder = new PdfDocumentBuilder();
        builder.AddPage(PageSize.Letter);

        using var stream = new MemoryStream(builder.Build());
        var result = _parser.ParseStream(stream);

        Assert.Empty(result.Transactions);
    }
}
