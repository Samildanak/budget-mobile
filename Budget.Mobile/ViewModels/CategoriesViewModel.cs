using Budget.Mobile.Models;
using Budget.Mobile.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;

namespace Budget.Mobile.ViewModels;

public enum CategoriesFilterMode
{
    Actives,
    Archivees,
    Toutes
}

public sealed class CategorieRow
{
    public required CategorieItem Source { get; init; }
    public int Id => Source.Id;
    public string Nom => Source.Nom;
    public bool EstArchivee => Source.EstArchivee;
    public double Opacite => EstArchivee ? 0.65 : 1.0;
    public string BoutonArchiveTexte => EstArchivee ? "♻️ Restaurer" : "📦 Archiver";
    public Color BoutonArchiveBg => EstArchivee ? Color.FromArgb("#ECFDF5") : Color.FromArgb("#F1F5F9");
    public Color BoutonArchiveFg => EstArchivee ? Color.FromArgb("#059669") : Color.FromArgb("#475569");
}

public partial class CategoriesViewModel : ObservableObject
{
    private readonly DepenseService _depenseService;
    private List<CategorieItem> _toutes = new();

    public ObservableCollection<CategorieRow> CategoriesAffichees { get; } = new();

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _nouveauNom = string.Empty;
    [ObservableProperty] private string _texteRecherche = string.Empty;
    [ObservableProperty] private CategoriesFilterMode _filtreActif = CategoriesFilterMode.Actives;
    [ObservableProperty] private int _nombreActives;
    [ObservableProperty] private int _nombreArchivees;
    [ObservableProperty] private string _messageErreur = string.Empty;

    public bool HasErreur => !string.IsNullOrWhiteSpace(MessageErreur);
    public bool HasCategories => CategoriesAffichees.Count > 0;
    public bool ShowEmptyState => !IsBusy && !HasCategories;

    public string FiltreActivesLabel => $"Actives ({NombreActives})";
    public string FiltreArchiveesLabel => $"Archivées ({NombreArchivees})";
    public string FiltreToutesLabel => $"Toutes ({NombreActives + NombreArchivees})";

    public Color FiltreActivesBg => FiltreActif == CategoriesFilterMode.Actives ? Color.FromArgb("#1E293B") : Color.FromArgb("#F1F5F9");
    public Color FiltreActivesFg => FiltreActif == CategoriesFilterMode.Actives ? Colors.White : Color.FromArgb("#475569");
    public Color FiltreArchiveesBg => FiltreActif == CategoriesFilterMode.Archivees ? Color.FromArgb("#64748B") : Color.FromArgb("#F1F5F9");
    public Color FiltreArchiveesFg => FiltreActif == CategoriesFilterMode.Archivees ? Colors.White : Color.FromArgb("#475569");
    public Color FiltreToutesBg => FiltreActif == CategoriesFilterMode.Toutes ? Color.FromArgb("#2563EB") : Color.FromArgb("#F1F5F9");
    public Color FiltreToutesFg => FiltreActif == CategoriesFilterMode.Toutes ? Colors.White : Color.FromArgb("#475569");

    public CategoriesViewModel(DepenseService depenseService)
    {
        _depenseService = depenseService;
    }

    partial void OnMessageErreurChanged(string value) => OnPropertyChanged(nameof(HasErreur));
    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(ShowEmptyState));
    partial void OnTexteRechercheChanged(string value) => AppliquerFiltre();

    partial void OnNombreActivesChanged(int value)
    {
        OnPropertyChanged(nameof(FiltreActivesLabel));
        OnPropertyChanged(nameof(FiltreToutesLabel));
    }

    partial void OnNombreArchiveesChanged(int value)
    {
        OnPropertyChanged(nameof(FiltreArchiveesLabel));
        OnPropertyChanged(nameof(FiltreToutesLabel));
    }

    partial void OnFiltreActifChanged(CategoriesFilterMode value)
    {
        OnPropertyChanged(nameof(FiltreActivesBg));
        OnPropertyChanged(nameof(FiltreActivesFg));
        OnPropertyChanged(nameof(FiltreArchiveesBg));
        OnPropertyChanged(nameof(FiltreArchiveesFg));
        OnPropertyChanged(nameof(FiltreToutesBg));
        OnPropertyChanged(nameof(FiltreToutesFg));
        AppliquerFiltre();
    }

    [RelayCommand] private void FiltrerActives() => FiltreActif = CategoriesFilterMode.Actives;
    [RelayCommand] private void FiltrerArchivees() => FiltreActif = CategoriesFilterMode.Archivees;
    [RelayCommand] private void FiltrerToutes() => FiltreActif = CategoriesFilterMode.Toutes;

    [RelayCommand]
    public async Task ChargerDonneesAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        MessageErreur = string.Empty;

        try
        {
            _toutes = await _depenseService.GetCategoriesAsync();
            NombreActives = _toutes.Count(c => !c.EstArchivee);
            NombreArchivees = _toutes.Count(c => c.EstArchivee);
            AppliquerFiltre();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Erreur CategoriesViewModel : {ex.Message}");
            MessageErreur = "Impossible de charger les catégories.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void AppliquerFiltre()
    {
        IEnumerable<CategorieItem> query = _toutes;
        query = FiltreActif switch
        {
            CategoriesFilterMode.Actives => query.Where(c => !c.EstArchivee),
            CategoriesFilterMode.Archivees => query.Where(c => c.EstArchivee),
            _ => query
        };

        if (!string.IsNullOrWhiteSpace(TexteRecherche))
        {
            string term = TexteRecherche.Trim();
            query = query.Where(c => c.Nom.Contains(term, StringComparison.CurrentCultureIgnoreCase));
        }

        CategoriesAffichees.Clear();
        foreach (var item in query.OrderBy(c => c.EstArchivee).ThenBy(c => c.Nom, StringComparer.CurrentCultureIgnoreCase))
        {
            CategoriesAffichees.Add(new CategorieRow { Source = item });
        }

        OnPropertyChanged(nameof(HasCategories));
        OnPropertyChanged(nameof(ShowEmptyState));
    }

    [RelayCommand]
    private async Task AjouterCategorieAsync()
    {
        if (IsBusy) return;
        MessageErreur = string.Empty;

        string nom = (NouveauNom ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(nom))
        {
            MessageErreur = "Saisissez un nom de catégorie.";
            return;
        }

        IsBusy = true;
        try
        {
            var (ok, error) = await _depenseService.CreateCategorieAsync(nom);
            if (!ok)
            {
                MessageErreur = error ?? "Impossible de créer la catégorie.";
                return;
            }

            NouveauNom = string.Empty;
            IsBusy = false;
            await ChargerDonneesAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RenommerCategorieAsync(CategorieRow? row)
    {
        if (row == null || IsBusy) return;

        string? nouveau = await Shell.Current.DisplayPromptAsync(
            "Renommer la catégorie",
            $"Nouveau nom pour « {row.Nom} » :",
            accept: "Enregistrer",
            cancel: "Annuler",
            initialValue: row.Nom,
            maxLength: 60);

        if (string.IsNullOrWhiteSpace(nouveau) || nouveau.Trim() == row.Nom)
            return;

        MessageErreur = string.Empty;
        IsBusy = true;
        try
        {
            var (ok, error) = await _depenseService.RenameCategorieAsync(row.Id, nouveau.Trim());
            if (!ok)
            {
                MessageErreur = error ?? "Impossible de renommer la catégorie.";
                return;
            }

            IsBusy = false;
            await ChargerDonneesAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task BasculerArchiveAsync(CategorieRow? row)
    {
        if (row == null || IsBusy) return;

        bool cible = !row.EstArchivee;
        if (cible)
        {
            bool confirm = await Shell.Current.DisplayAlert(
                "Archiver la catégorie",
                $"Archiver « {row.Nom} » ? Elle disparaîtra des listes de saisie mais restera visible dans votre historique, vos stats et vos projets.",
                "Archiver",
                "Annuler");
            if (!confirm) return;
        }

        IsBusy = true;
        try
        {
            bool ok = await _depenseService.SetCategorieArchivedAsync(row.Id, cible);
            if (!ok)
            {
                MessageErreur = "Impossible de modifier l'état de cette catégorie.";
                return;
            }

            IsBusy = false;
            await ChargerDonneesAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }
}
