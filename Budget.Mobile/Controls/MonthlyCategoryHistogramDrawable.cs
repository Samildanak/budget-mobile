using Microsoft.Maui.Graphics;
using System.Globalization;

namespace Budget.Mobile.Controls;

public sealed class MonthlyCategoryHistogramDrawable : IDrawable
{
    private static readonly string[] MoisAbreges =
    {
        "Jan", "Fév", "Mar", "Avr", "Mai", "Juin",
        "Juil", "Août", "Sep", "Oct", "Nov", "Déc"
    };

    private static readonly CultureInfo CultureCa = new("fr-CA");

    public decimal[] MontantsMensuels { get; set; } = new decimal[12];
    public decimal[] BudgetsMensuels { get; set; } = new decimal[12];
    public decimal MoyenneMensuelle { get; set; }
    public int MoisEcoules { get; set; } = 12;

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (dirtyRect.Width < 100 || dirtyRect.Height < 100)
            return;

        canvas.SaveState();

        const float leftMargin = 68f;
        const float rightMargin = 24f;
        const float topMargin = 34f;
        const float bottomMargin = 38f;

        float chartLeft = dirtyRect.Left + leftMargin;
        float chartRight = dirtyRect.Right - rightMargin;
        float chartTop = dirtyRect.Top + topMargin;
        float chartBottom = dirtyRect.Bottom - bottomMargin;
        float chartWidth = Math.Max(1f, chartRight - chartLeft);
        float chartHeight = Math.Max(1f, chartBottom - chartTop);

        // 1. Échelle verticale maximale
        decimal maxBar = MontantsMensuels.Length > 0 ? MontantsMensuels.Max() : 0m;
        decimal maxBudget = BudgetsMensuels.Length > 0 ? BudgetsMensuels.Max() : 0m;
        decimal maxRaw = Math.Max(maxBar, Math.Max(maxBudget, MoyenneMensuelle));
        decimal yMax = ComputeNiceCeiling(maxRaw <= 0m ? 100m : maxRaw * 1.18m);

        float ValueToY(decimal value)
        {
            double ratio = yMax > 0m ? Math.Clamp((double)(value / yMax), 0.0, 1.0) : 0.0;
            return chartBottom - (float)(ratio * chartHeight);
        }

        // 2. Grille horizontale + graduations axe Y
        const int gridLines = 5;
        canvas.StrokeSize = 1f;
        canvas.FontColor = Color.FromArgb("#7F8C8D");
        canvas.FontSize = 11f;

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

        // 3. Barres mensuelles (Jan -> Déc) colorées par rapport au budget en vigueur CE mois-là
        float slotWidth = chartWidth / 12f;
        float barWidth = Math.Clamp(slotWidth * 0.56f, 14f, 46f);

        for (int m = 0; m < 12; m++)
        {
            decimal val = m < MontantsMensuels.Length ? Math.Max(0m, MontantsMensuels[m]) : 0m;
            decimal budgetDuMois = m < BudgetsMensuels.Length ? Math.Max(0m, BudgetsMensuels[m]) : 0m;
            bool hasBudgetCeMois = budgetDuMois > 0m;

            float slotCenterX = chartLeft + slotWidth * (m + 0.5f);
            float barLeft = slotCenterX - barWidth / 2f;
            float barTop = ValueToY(val);
            float barHeight = Math.Max(0f, chartBottom - barTop);

            bool isFutureMonth = (m + 1) > MoisEcoules;

            Color barColor;
            if (hasBudgetCeMois)
            {
                barColor = val > budgetDuMois
                    ? Color.FromArgb("#E74C3C")
                    : Color.FromArgb("#27AE60");
            }
            else
            {
                barColor = Color.FromArgb("#2E86C1");
            }

            if (barHeight > 0.5f)
            {
                canvas.FillColor = barColor;
                float radius = Math.Min(6f, barHeight / 2f);
                canvas.FillRoundedRectangle(barLeft, barTop, barWidth, barHeight, radius);
            }

            if (val > 0m || !isFutureMonth)
            {
                string valLabel = FormatCurrencyCompact(val);
                canvas.FontSize = slotWidth < 55f ? 9.5f : 11f;
                canvas.FontColor = val > 0m
                    ? (hasBudgetCeMois && val > budgetDuMois ? Color.FromArgb("#C0392B") : Color.FromArgb("#2C3E50"))
                    : Color.FromArgb("#AEB6BF");

                float labelY = Math.Max(dirtyRect.Top + 2f, barTop - 18f);
                canvas.DrawString(
                    valLabel,
                    slotCenterX - slotWidth / 2f,
                    labelY,
                    slotWidth,
                    16f,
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

        // 4. Ligne en escalier du Budget fixé (évolue mois par mois si un changement a eu lieu en cours d'année)
        var budgetColor = Color.FromArgb("#D35400");
        bool anyBudget = maxBudget > 0m;
        float? avgY = MoyenneMensuelle > 0m ? ValueToY(MoyenneMensuelle) : null;
        var drawnBudgetBadges = new List<RectF>();

        if (anyBudget)
        {
            // Regrouper en paliers contigus (ex: Jan-Juin = 1200 $, Juil-Déc = 1300 $)
            var plateaus = BuildBudgetPlateaus(BudgetsMensuels);

            canvas.StrokeColor = budgetColor;
            canvas.StrokeSize = 2.3f;
            canvas.StrokeDashPattern = new[] { 8f, 5f };

            float? prevY = null;
            for (int p = 0; p < plateaus.Count; p++)
            {
                var (startMonth, endMonth, amount) = plateaus[p];
                float x1 = chartLeft + startMonth * slotWidth;
                float x2 = chartLeft + (endMonth + 1) * slotWidth;
                float y = ValueToY(amount);

                if (prevY.HasValue && Math.Abs(prevY.Value - y) > 0.5f)
                {
                    canvas.DrawLine(x1, prevY.Value, x1, y);
                }

                if (amount > 0m || prevY.HasValue)
                {
                    canvas.DrawLine(x1, y, x2, y);
                }
                prevY = y;
            }
            canvas.StrokeDashPattern = null;

            // Badges chiffrés sur chaque palier > 0
            bool singlePlateau = plateaus.Count == 1;
            foreach (var (startMonth, endMonth, amount) in plateaus)
            {
                if (amount <= 0m) continue;

                float x1 = chartLeft + startMonth * slotWidth;
                float x2 = chartLeft + (endMonth + 1) * slotWidth;
                float y = ValueToY(amount);

                string badgeText = singlePlateau
                    ? $"Budget : {FormatCurrencyCompact(amount)}"
                    : $"Budg. : {FormatCurrencyCompact(amount)}";
                float badgeW = singlePlateau ? 118f : Math.Min(108f, Math.Max(78f, x2 - x1 - 4f));
                float badgeX = singlePlateau
                    ? chartRight - badgeW - 2f
                    : Math.Clamp((x1 + x2 - badgeW) / 2f, chartLeft + 2f, chartRight - badgeW - 2f);

                bool closeToAvg = avgY.HasValue && Math.Abs(y - avgY.Value) < 24f;
                float badgeY = closeToAvg && y <= avgY!.Value
                    ? y - 23f
                    : (closeToAvg ? y + 4f : y - 22f);
                badgeY = Math.Clamp(badgeY, dirtyRect.Top + 2f, chartBottom - 22f);

                DrawLineBadge(canvas, badgeText, badgeX, badgeY, badgeW, budgetColor);
                drawnBudgetBadges.Add(new RectF(badgeX, badgeY, badgeW, 20f));
            }
        }

        // 5. Ligne de Moyenne mensuelle (violet pointillés)
        if (avgY.HasValue)
        {
            var avgColor = Color.FromArgb("#7D3C98");
            canvas.StrokeColor = avgColor;
            canvas.StrokeSize = 2.2f;
            canvas.StrokeDashPattern = new[] { 4f, 4f };
            canvas.DrawLine(chartLeft, avgY.Value, chartRight, avgY.Value);
            canvas.StrokeDashPattern = null;

            const float avgW = 116f;
            float avgYPos = Math.Clamp(avgY.Value - 22f, dirtyRect.Top + 2f, chartBottom - 22f);

            // Essayer à droite ; si chevauchement avec un badge Budget, placer à gauche
            float rightX = chartRight - avgW - 2f;
            var rightRect = new RectF(rightX, avgYPos, avgW, 20f);
            bool collidesRight = drawnBudgetBadges.Any(b => b.IntersectsWith(rightRect));

            float badgeX = collidesRight ? chartLeft + 6f : rightX;
            if (collidesRight)
            {
                var leftRect = new RectF(badgeX, avgYPos, avgW, 20f);
                if (drawnBudgetBadges.Any(b => b.IntersectsWith(leftRect)))
                {
                    avgYPos = Math.Clamp(avgY.Value + 4f, dirtyRect.Top + 2f, chartBottom - 22f);
                }
            }

            DrawLineBadge(canvas, $"Moy. : {FormatCurrencyCompact(MoyenneMensuelle)}", badgeX, avgYPos, avgW, avgColor);
        }

        canvas.RestoreState();
    }

    internal static List<(int StartMonth, int EndMonth, decimal Amount)> BuildBudgetPlateaus(decimal[] budgets)
    {
        var plateaus = new List<(int StartMonth, int EndMonth, decimal Amount)>();
        if (budgets == null || budgets.Length == 0) return plateaus;

        int start = 0;
        decimal current = Math.Max(0m, budgets[0]);

        for (int m = 1; m < Math.Min(12, budgets.Length); m++)
        {
            decimal val = Math.Max(0m, budgets[m]);
            if (val != current)
            {
                plateaus.Add((start, m - 1, current));
                start = m;
                current = val;
            }
        }
        plateaus.Add((start, Math.Min(11, budgets.Length - 1), current));
        return plateaus;
    }

    private static void DrawLineBadge(ICanvas canvas, string text, float x, float y, float width, Color bgColor)
    {
        const float height = 20f;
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
        if (value <= 0m) return 100m;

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
        if (amount < 100m && amount % 1m != 0m)
            return amount.ToString("C2", CultureCa);
        return amount.ToString("C0", CultureCa);
    }
}
