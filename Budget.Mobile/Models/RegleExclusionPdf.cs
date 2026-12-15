using System.Text.Json.Serialization;

namespace Budget.Mobile.Models;

public class RegleExclusionPdf
{
    public int Id { get; set; }
    public string Motif { get; set; } = string.Empty;
    public bool EstActive { get; set; } = true;
    public DateTime DateCreation { get; set; }

    [JsonIgnore]
    public string StatutTexte => EstActive ? "✅ Active" : "⏸️ En pause";

    [JsonIgnore]
    public string BoutonToggleTexte => EstActive ? "Pause" : "Activer";
}

public class SaveRegleExclusionPdfDto
{
    public string Motif { get; set; } = string.Empty;
}
