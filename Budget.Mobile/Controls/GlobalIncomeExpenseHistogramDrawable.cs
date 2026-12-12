using Microsoft.Maui.Graphics;
using System.Globalization;

namespace Budget.Mobile.Controls;

public sealed class GlobalIncomeExpenseHistogramDrawable : IDrawable
{
    private static readonly string[] MoisAbreges =
    {
        "Jan", "Fév", "Mar", "Avr", "Mai", "Juin",
        "Juil", "Août", "Sep", "Oct", "Nov", "Déc"
    };

    private static readonly CultureInfo CultureCa = new("fr-CA");

    public decimal[] RevenusMensuels { get; set; } = new decimal[12];
    public decimal[] DepensesMensuelles { get; set; } = new decimal[12];
    public decimal[] BudgetsGlobauxMensuels { get; set; } = new decimal[12];
    public decimal MoyenneDepensesMensuelle { get; set; }
    public decimal MoyenneRevenusMensuelle { get; set; }
    public int MoisEcoules { get; set; } = 12;

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (dirtyRect.Width < 120 || dirtyRect.Height < 120)
            return;

        canvas.SaveState();

        const float leftMargin = 72f;
        const float rightMargin = 20f;
        const float topMargin = 38f;
        const float bottomMargin = 38f;

        float chartLeft = dirtyRect.Left + leftMargin;
        float chartRight = dirtyRect.Right - rightMargin;
        float chartTop = dirtyRect.Top + topMargin;
        float chartBottom = dirtyRect.Bottom - bottomMargin;
        float chartWidth = Math.Max(1f, chartRight - chartLeft);
        float chartHeight = Math.Max(1f, chartBottom - chartTop);

        // 1. Échelle Y maximale
        decimal maxRev = RevenusMensuels.Length > 0 ? RevenusMensuels.Max() : 0m;
        decimal maxDep = DepensesMensuelles.Length > 0 ? DepensesMensuelles.Max() : 0m;
        decimal maxBudget = BudgetsGlobauxMensuels.Length > 0 ? BudgetsGlobauxMensuels.Max() : 0m;
        decimal maxLines = Math.Max(maxBudget, Math.Max(MoyenneDepensesMensuelle, MoyenneRevenusMensuelle));
        decimal maxRaw = Math.Max(Math.Max(maxRev, maxDep), maxLines);
        decimal yMax = ComputeNiceCeiling(maxRaw <= 0m ? 1000m : maxRaw * 1.18m);

        float ValueToY(decimal value)
        {
            double ratio = yMax > 0m ? Math.Clamp((double)(value / yMax), 0.0, 1.0) : 0.0;
            return chartBottom - (float)(ratio * chartHeight);
        }

        // 2. Grille horizontale + graduations axe Y
        const int gridLines = 5;
        canvas.StrokeSize = 1f;
        canvas.FontSize = 11f;
        canvas.FontColor = Color.FromArgb("#7F8C8D");

        for (int i = 0; i <= gridLines; i++)
        {
            decimal tickValue = yMax * i / gridLines;
            float y = ValueToY(tickValue);

            canvas.StrokeColor = i == 0 ? Color.FromArgb("#CBD5E1") : Color.FromArgb("#EDF2F7");
            canvas.StrokeDashPattern = null;
            canvas.DrawLine(chartLeft, y, chartRight, y);

            canvas.DrawString(
                FormatCurrencyCompact(tickValue),
                dirtyRect.Left + 4f,
                y - 10f,
                leftMargin - 12f,
                20f,
                HorizontalAlignment.Right,
                VerticalAlignment.Center);
        }

        // 3. Paires de barres par mois : Revenus (vert) + Dépenses (rouge)
        float slotWidth = chartWidth / 12f;
        float gapBetweenBars = 3f;
        float barWidth = Math.Clamp((slotWidth * 0.72f - gapBetweenBars) / 2f, 8f, 24f);
        float pairWidth = barWidth * 2f + gapBetweenBars;

        var revColor = Color.FromArgb("#27AE60");
        var depColor = Color.FromArgb("#E74C3C");

        for (int m = 0; m < 12; m++)
        {
            decimal rev = m < RevenusMensuels.Length ? Math.Max(0m, RevenusMensuels[m]) : 0m;
            decimal dep = m < DepensesMensuelles.Length ? Math.Max(0m, DepensesMensuelles[m]) : 0m;
            bool isFutureMonth = (m + 1) > MoisEcoules;

            float slotCenterX = chartLeft + slotWidth * (m + 0.5f);
            float revLeft = slotCenterX - pairWidth / 2f;
            float depLeft = revLeft + barWidth + gapBetweenBars;

            float revTop = ValueToY(rev);
            float depTop = ValueToY(dep);
            float revHeight = Math.Max(0f, chartBottom - revTop);
            float depHeight = Math.Max(0f, chartBottom - depTop);

            if (revHeight > 0.5f)
            {
                canvas.FillColor = revColor;
                canvas.FillRoundedRectangle(revLeft, revTop, barWidth, revHeight, Math.Min(4f, revHeight / 2f));
            }

            if (depHeight > 0.5f)
            {
                canvas.FillColor = depColor;
                canvas.FillRoundedRectangle(depLeft, depTop, barWidth, depHeight, Math.Min(4f, depHeight / 2f));
            }

            bool labelsWouldOverlap = rev > 0m && dep > 0m && Math.Abs(revTop - depTop) < 15f;
            canvas.FontSize = slotWidth < 72f ? 8.5f : 9.5f;

            if (rev > 0m)
            {
                float revLabelY = labelsWouldOverlap && revTop <= depTop
                    ? Math.Max(dirtyRect.Top + 1f, revTop - 28f)
                    : Math.Max(dirtyRect.Top + 1f, revTop - 16f);

                canvas.FontColor = Color.FromArgb("#1E8449");
                canvas.DrawString(
                    FormatNumberNoSymbol(rev),
                    revLeft - 10f,
                    revLabelY,
                    barWidth + 20f,
                    14f,
                    HorizontalAlignment.Center,
                    VerticalAlignment.Bottom);
            }

            if (dep > 0m)
            {
                float depLabelY = labelsWouldOverlap && depTop < revTop
                    ? Math.Max(dirtyRect.Top + 1f, depTop - 28f)
                    : Math.Max(dirtyRect.Top + 1f, depTop - 16f);

                canvas.FontColor = Color.FromArgb("#C0392B");
                canvas.DrawString(
                    FormatNumberNoSymbol(dep),
                    depLeft - 10f,
                    depLabelY,
                    barWidth + 20f,
                    14f,
                    HorizontalAlignment.Center,
                    VerticalAlignment.Bottom);
            }

            canvas.FontSize = 11.5f;
            canvas.FontColor = isFutureMonth ? Color.FromArgb("#BDC3C7") : Color.FromArgb("#2C3E50");
            canvas.DrawString(
                MoisAbreges[m],
                slotCenterX - slotWidth / 2f,
                chartBottom + 8f,
                slotWidth,
                22f,
                HorizontalAlignment.Center,
                VerticalAlignment.Top);
        }

        // 4. Ligne en escalier du Budget global fixé
        var placedBadges = new List<RectF>();
        const float badgeHeight = 20f;

        if (maxBudget > 0m)
        {
            var budgetColor = Color.FromArgb("#D35400");
            var plateaus = MonthlyCategoryHistogramDrawable.BuildBudgetPlateaus(BudgetsGlobauxMensuels);

            canvas.StrokeColor = budgetColor;
            canvas.StrokeSize = 2.3f;
            canvas.StrokeDashPattern = new[] { 8f, 5f };

            float? prevY = null;
            foreach (var (startMonth, endMonth, amount) in plateaus)
            {
                float x1 = chartLeft + startMonth * slotWidth;
                float x2 = chartLeft + (endMonth + 1) * slotWidth;
                float y = ValueToY(amount);

                if (prevY.HasValue && Math.Abs(prevY.Value - y) > 0.5f)
                    canvas.DrawLine(x1, prevY.Value, x1, y);

                if (amount > 0m || prevY.HasValue)
                    canvas.DrawLine(x1, y, x2, y);

                prevY = y;
            }
            canvas.StrokeDashPattern = null;

            bool singlePlateau = plateaus.Count == 1;
            foreach (var (startMonth, endMonth, amount) in plateaus)
            {
                if (amount <= 0m) continue;

                float x1 = chartLeft + startMonth * slotWidth;
                float x2 = chartLeft + (endMonth + 1) * slotWidth;
                float y = ValueToY(amount);

                string text = singlePlateau
                    ? $"Budget : {FormatCurrencyCompact(amount)}"
                    : $"Budg. : {FormatCurrencyCompact(amount)}";
                float w = singlePlateau ? 136f : Math.Min(116f, Math.Max(80f, x2 - x1 - 4f));
                float x = singlePlateau
                    ? chartRight - w - 2f
                    : Math.Clamp((x1 + x2 - w) / 2f, chartLeft + 2f, chartRight - w - 2f);
                float badgeY = Math.Clamp(y - badgeHeight - 2f, dirtyRect.Top + 2f, chartBottom - badgeHeight - 2f);

                DrawLineBadge(canvas, text, x, badgeY, w, badgeHeight, budgetColor);
                placedBadges.Add(new RectF(x, badgeY, w, badgeHeight));
            }
        }

        // 5. Lignes horizontales de Moyenne Revenus et Moyenne Dépenses
        var avgLines = new List<(string Label, float Y, Color Color)>();

        if (MoyenneRevenusMensuelle > 0m)
        {
            avgLines.Add((
                $"Moy. rev. : {FormatCurrencyCompact(MoyenneRevenusMensuelle)}",
                ValueToY(MoyenneRevenusMensuelle),
                Color.FromArgb("#1E8449")));
        }

        if (MoyenneDepensesMensuelle > 0m)
        {
            avgLines.Add((
                $"Moy. dép. : {FormatCurrencyCompact(MoyenneDepensesMensuelle)}",
                ValueToY(MoyenneDepensesMensuelle),
                Color.FromArgb("#7D3C98")));
        }

        foreach (var line in avgLines)
        {
            canvas.StrokeColor = line.Color;
            canvas.StrokeSize = 2.2f;
            canvas.StrokeDashPattern = new[] { 4f, 4f };
            canvas.DrawLine(chartLeft, line.Y, chartRight, line.Y);
        }
        canvas.StrokeDashPattern = null;

        const float avgBadgeWidth = 136f;
        foreach (var line in avgLines.OrderBy(l => l.Y))
        {
            float preferredY = Math.Clamp(line.Y - badgeHeight - 2f, dirtyRect.Top + 2f, chartBottom - badgeHeight - 2f);
            float rightX = chartRight - avgBadgeWidth - 2f;
            var rightRect = new RectF(rightX, preferredY, avgBadgeWidth, badgeHeight);

            float finalX = rightX;
            float finalY = preferredY;

            if (placedBadges.Any(b => b.IntersectsWith(rightRect)))
            {
                float leftX = chartLeft + 6f;
                var leftRect = new RectF(leftX, preferredY, avgBadgeWidth, badgeHeight);
                if (!placedBadges.Any(b => b.IntersectsWith(leftRect)))
                {
                    finalX = leftX;
                }
                else
                {
                    finalX = leftX;
                    finalY = Math.Clamp(line.Y + 4f, dirtyRect.Top + 2f, chartBottom - badgeHeight - 2f);
                }
            }

            DrawLineBadge(canvas, line.Label, finalX, finalY, avgBadgeWidth, badgeHeight, line.Color);
            placedBadges.Add(new RectF(finalX, finalY, avgBadgeWidth, badgeHeight));
        }

        canvas.RestoreState();
    }

    private static void DrawLineBadge(ICanvas canvas, string text, float x, float y, float width, float height, Color bgColor)
    {
        canvas.FillColor = bgColor;
        canvas.FillRoundedRectangle(x, y, width, height, 6f);

        canvas.FontColor = Colors.White;
        canvas.FontSize = 10.5f;
        canvas.DrawString(
            text,
            x + 4f,
            y,
            width - 8f,
            height,
            HorizontalAlignment.Center,
            VerticalAlignment.Center);
    }

    private static decimal ComputeNiceCeiling(decimal value)
    {
        if (value <= 0m) return 1000m;

        double raw = (double)value;
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double normalized = raw / magnitude;

        double niceStep;
        if (normalized <= 1.2) niceStep = 1.2;
        else if (normalized <= 1.5) niceStep = 1.5;
        else if (normalized <= 2.0) niceStep = 2.0;
        else if (normalized <= 2.5) niceStep = 2.5;
        else if (normalized <= 3.0) niceStep = 3.0;
        else if (normalized <= 4.0) niceStep = 4.0;
        else if (normalized <= 5.0) niceStep = 5.0;
        else if (normalized <= 6.0) niceStep = 6.0;
        else if (normalized <= 8.0) niceStep = 8.0;
        else niceStep = 10.0;

        return (decimal)(niceStep * magnitude);
    }

    private static string FormatCurrencyCompact(decimal amount)
    {
        if (amount == 0m) return "0 $";
        return amount.ToString("C0", CultureCa);
    }

    private static string FormatNumberNoSymbol(decimal amount)
    {
        return amount.ToString("N0", CultureCa) + " $";
    }
}
