namespace Budget.Mobile.Models;

public class CategorieItem
{
    public int Id { get; set; }
    public string Nom { get; set; } = string.Empty;
    public bool EstArchivee { get; set; }
    public int Ordre { get; set; }
}

public class SaveCategorieDto
{
    public string Nom { get; set; } = string.Empty;
}

public class SplitDepensePartDto
{
    public TypeCategorie Categorie { get; set; }
    public decimal Montant { get; set; }
    public string? Description { get; set; }
}

public class SplitDepenseRequestDto
{
    public List<SplitDepensePartDto> Parts { get; set; } = new();
}
