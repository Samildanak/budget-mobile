namespace Budget.Mobile.Models;

public enum FrequenceRecurrence
{
    Mensuelle = 0,
    AuxDeuxSemaines = 1,
    Annuelle = 2
}

public class TransactionRecurrente
{
    public int Id { get; set; }
    public string Description { get; set; } = string.Empty;
    public decimal Montant { get; set; }
    public TypeCategorie Categorie { get; set; }
    public bool Est_Revenu { get; set; }
    public bool Est_Fantome { get; set; }
    public FrequenceRecurrence Frequence { get; set; } = FrequenceRecurrence.Mensuelle;
    public int JourDuMois { get; set; } = 1;
    public int? MoisAnnuel { get; set; }
    public DateTime DateDebut { get; set; } = DateTime.Today;
    public DateTime? DateFin { get; set; }
    public bool EstActive { get; set; } = true;
    public DateTime DateCreation { get; set; }
}
