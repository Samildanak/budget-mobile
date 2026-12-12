using Microsoft.Maui.Graphics;

namespace Budget.Mobile.Models;

public class ProjetItem
{
    public int Id { get; set; }
    public string Nom { get; set; } = string.Empty;
    public bool EstBoutonAjout { get; set; }
    public decimal TotalEntrees { get; set; }
    public decimal TotalSorties { get; set; }
    public int NombreCategories { get; set; }

    public decimal Solde => TotalEntrees - TotalSorties;
    public bool EstProjetNormal => !EstBoutonAjout;

    public string SoldeFormate => Solde >= 0m ? $"+{Solde:C0}" : $"{Solde:C0}";
    public string ResumeFlux => $"+{TotalEntrees:C0}  •  -{TotalSorties:C0}";
    public string CategoriesInfo => NombreCategories == 1 ? "1 catégorie" : $"{NombreCategories} catégories";

    public Color SoldeCouleur => Solde >= 0m
        ? Color.FromArgb("#059669")
        : Color.FromArgb("#DC2626");

    public Color SoldeBadgeBg => Solde >= 0m
        ? Color.FromArgb("#ECFDF5")
        : Color.FromArgb("#FEF2F2");

    public static ProjetItem CreerBoutonAjout() => new() { EstBoutonAjout = true };

    public static ProjetItem DepuisProjet(Projet p, decimal entrees, decimal sorties)
    {
        int nbCats = (p.Categories_Entrees?.Length ?? 0) + (p.Categories_Sorties?.Length ?? 0);
        return new ProjetItem
        {
            Id = p.Id,
            Nom = p.Nom,
            EstBoutonAjout = false,
            TotalEntrees = entrees,
            TotalSorties = sorties,
            NombreCategories = nbCats
        };
    }
}
