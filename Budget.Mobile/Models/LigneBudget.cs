using System;

namespace Budget.Mobile.Models
{
    public class LigneBudget
    {
        public TypeCategorie Categorie { get; set; }
        public string NomCategorie { get; set; } = string.Empty;

        public decimal PlafondDefini { get; set; }
        public decimal MoyenneDepenseReelle { get; set; }
        public DateTime? DateEffet { get; set; }

        public decimal TotalDepenseAnnee { get; set; }
    }

    public class ObjectifHistorique
    {
        public TypeCategorie Categorie { get; set; }
        public DateTime DateEffet { get; set; }
        public decimal MontantMax { get; set; }
    }
}
