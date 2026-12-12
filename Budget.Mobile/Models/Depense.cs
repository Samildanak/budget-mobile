using System;
using System.Collections.Generic;
using System.Text;

namespace Budget.Mobile.Models
{
    public class Depense
    {
        public int Id { get; set; }
        public DateTime Date_Depense { get; set; }
        public TypeCategorie Categorie { get; set; }
        public string Description { get; set; }
        public decimal Montant { get; set; }
        public bool Est_Revenu { get; set; }
        public bool Est_Fantome { get; set; }

        public Color CouleurAffichage => Est_Revenu ? Colors.Green : Colors.Red;
        public string MontantFormate => Est_Revenu ? $"+ {Montant:C}" : $"- {Montant:C}";
        public double OpaciteAffichage => Est_Fantome ? 0.62 : 1.0;
        public Color CouleurFondCarte => Est_Fantome ? Color.FromArgb("#F4F6F9") : Colors.White;
        public string BoutonFantomeTexte => Est_Fantome ? "👻 Exclue" : "👻";
        public Color BoutonFantomeFond => Est_Fantome ? Color.FromArgb("#E8DAEF") : Color.FromArgb("#F2F4F7");
        public Color BoutonFantomeTexteCouleur => Est_Fantome ? Color.FromArgb("#6C3483") : Color.FromArgb("#7F8C8D");
    }
}
