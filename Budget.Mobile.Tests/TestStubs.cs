namespace Budget.Mobile.Models;

/// <summary>
/// Version légère sans dépendance Microsoft.Maui.Graphics pour exécuter les tests unitaires en net9.0 pur.
/// </summary>
public class Depense
{
    public int Id { get; set; }
    public DateTime Date_Depense { get; set; }
    public TypeCategorie Categorie { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Montant { get; set; }
    public bool Est_Revenu { get; set; }
    public bool Est_Fantome { get; set; }
}
