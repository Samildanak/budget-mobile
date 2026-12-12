using Microsoft.Maui.Graphics;

namespace Budget.Mobile.Models
{
    public class ResumeMois
    {
        public int NumeroMois { get; set; } // 1 à 12
        public string NomMois { get; set; } = string.Empty;
        public decimal TotalRevenus { get; set; }
        public decimal TotalDepenses { get; set; }
        public bool EstMoisCourant { get; set; }

        public decimal Solde => TotalRevenus - TotalDepenses;
        public bool EstVide => TotalRevenus == 0m && TotalDepenses == 0m;
        public double Opacite => EstVide ? 0.52 : 1.0;

        public Color SoldeCouleur => EstVide
            ? Color.FromArgb("#94A3B8")
            : (Solde >= 0m ? Color.FromArgb("#059669") : Color.FromArgb("#DC2626"));

        public Color BordureCarte => EstMoisCourant
            ? Color.FromArgb("#1E293B")
            : Color.FromArgb("#E2E8F0");
    }
}
