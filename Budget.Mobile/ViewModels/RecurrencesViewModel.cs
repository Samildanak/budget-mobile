using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using Budget.Mobile.Services;
using Budget.Mobile.ViewModels.Import;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Budget.Mobile.ViewModels;

public enum RecurrenceFilterMode
{
    Toutes,
    Charges,
    Revenus,
    EnPause
}

public sealed record FrequenceOption(FrequenceRecurrence Value, string DisplayName)
{
    public override string ToString() => DisplayName;
}

public sealed record MoisOption(int Numero, string DisplayName)
{
    public override string ToString() => DisplayName;
}

public sealed class OccurrenceRow
{
    public required OccurrenceRecurrente Source { get; init; }
    public string Description => Source.Modele.Description;
    public string CategorieNom => CategoryHelper.GetNomAffichage(Source.Modele.Categorie);
    public string DateTexte => Source.DateEcheance.ToString("dd MMM yyyy", new CultureInfo("fr-CA"));
    public bool EstDejaEnregistree => Source.EstDejaEnregistree;
    public bool EstEnAttente => !Source.EstDejaEnregistree;
    public double Opacite => EstDejaEnregistree ? 0.58 : 1.0;

    public string MontantFormate => Source.Modele.Est_Revenu
        ? $"+ {Source.Modele.Montant:C}"
        : $"- {Source.Modele.Montant:C}";

    public Color MontantCouleur => Source.Modele.Est_Revenu
        ? Color.FromArgb("#059669")
        : Color.FromArgb("#DC2626");

    public string StatutBadgeTexte => EstDejaEnregistree ? "✅ Enregistrée" : "⏳ À valider";
    public Color StatutBadgeBg => EstDejaEnregistree ? Color.FromArgb("#ECFDF5") : Color.FromArgb("#FEF3C7");
    public Color StatutBadgeFg => EstDejaEnregistree ? Color.FromArgb("#059669") : Color.FromArgb("#B45309");
}

public sealed class RecurrenceTemplateRow
{
    public required TransactionRecurrente Source { get; init; }
    public string Description => Source.Description;
    public string CategorieNom => CategoryHelper.GetNomAffichage(Source.Categorie);
    public string FrequenceTexte => RecurrenceHelper.FormatFrequence(Source);
    public bool EstActive => Source.EstActive;
    public bool EstEnPause => !Source.EstActive;
    public bool EstFantome => Source.Est_Fantome;
    public double Opacite => Source.EstActive ? 1.0 : 0.6;

    public string MontantFormate => Source.Est_Revenu
        ? $"+ {Source.Montant:C}"
        : $"- {Source.Montant:C}";

    public Color MontantCouleur => Source.Est_Revenu
        ? Color.FromArgb("#059669")
        : Color.FromArgb("#DC2626");

    public string EquivalentMensuelTexte => Source.Frequence == FrequenceRecurrence.Mensuelle
        ? string.Empty
        : $"≈ {RecurrenceHelper.GetEquivalentMensuel(Source):C0} / mois";

    public bool HasEquivalentMensuel => !string.IsNullOrEmpty(EquivalentMensuelTexte);

    public string BoutonPauseTexte => Source.EstActive ? "⏸️" : "▶️";
}

public partial class RecurrencesViewModel : ObservableObject
{
    private readonly DepenseService _depenseService;
    private static readonly CultureInfo CultureCa = new("fr-CA");

    private List<TransactionRecurrente> _tousModeles = new();
    private List<Depense> _toutesDepenses = new();

    public ObservableCollection<OccurrenceRow> EcheancesMois { get; } = new();
    public ObservableCollection<RecurrenceTemplateRow> ModelesAffiches { get; } = new();

    public ObservableCollection<CategoryOption> CategoriesOptions { get; } = new();
    public IReadOnlyList<FrequenceOption> FrequencesOptions { get; }
    public IReadOnlyList<MoisOption> MoisOptions { get; }

    [ObservableProperty] private DateTime _moisSelectionne;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _messageErreur = string.Empty;

    [ObservableProperty] private decimal _totalRevenusFixesMois;
    [ObservableProperty] private decimal _totalChargesFixesMois;
    [ObservableProperty] private decimal _totalChargesLissees;
    [ObservableProperty] private decimal _resteAVivreFixe;
    [ObservableProperty] private int _nombreEcheancesEnAttente;

    [ObservableProperty] private RecurrenceFilterMode _filtreActif = RecurrenceFilterMode.Toutes;

    // --- Modale création / édition ---
    [ObservableProperty] private bool _isModalOpen;
    [ObservableProperty] private int _editingId;
    [ObservableProperty] private bool _editEstRevenu;
    [ObservableProperty] private string _editDescription = string.Empty;
    [ObservableProperty] private string _editMontantTexte = string.Empty;
    [ObservableProperty] private CategoryOption? _editCategorieOption;
    [ObservableProperty] private FrequenceOption? _editFrequenceOption;
    [ObservableProperty] private string _editJourDuMoisTexte = "1";
    [ObservableProperty] private MoisOption? _editMoisAnnuelOption;
    [ObservableProperty] private DateTime _editDateDebut = DateTime.Today;
    [ObservableProperty] private bool _editHasDateFin;
    [ObservableProperty] private DateTime _editDateFin = DateTime.Today.AddYears(1);
    [ObservableProperty] private bool _editEstFantome;
    [ObservableProperty] private string _modalErreur = string.Empty;

    public bool HasErreur => !string.IsNullOrWhiteSpace(MessageErreur);
    public bool HasEcheances => EcheancesMois.Count > 0;
    public bool HasEcheancesEnAttente => NombreEcheancesEnAttente > 0;
    public bool HasModeles => ModelesAffiches.Count > 0;
    public bool ShowEmptyModeles => !IsBusy && !HasModeles;
    public bool HasModalErreur => !string.IsNullOrWhiteSpace(ModalErreur);
    public bool IsEditAnnuelle => EditFrequenceOption?.Value == FrequenceRecurrence.Annuelle;
    public string TitreModal => EditingId == 0 ? "Nouvelle opération récurrente" : "Modifier l'opération récurrente";
    public string BoutonToutValiderTexte => $"✓ Tout valider ({NombreEcheancesEnAttente})";

    public Color ResteAVivreCouleur => ResteAVivreFixe >= 0m ? Color.FromArgb("#34D399") : Color.FromArgb("#F87171");

    public string TitreMoisSelectionne
    {
        get
        {
            var mois = MoisSelectionne.ToString("MMMM yyyy", CultureCa);
            return mois.Length > 0 ? char.ToUpper(mois[0]) + mois.Substring(1) : mois;
        }
    }

    public Color FiltreToutesBg => FiltreActif == RecurrenceFilterMode.Toutes ? Color.FromArgb("#1E293B") : Color.FromArgb("#F1F5F9");
    public Color FiltreToutesFg => FiltreActif == RecurrenceFilterMode.Toutes ? Colors.White : Color.FromArgb("#475569");
    public Color FiltreChargesBg => FiltreActif == RecurrenceFilterMode.Charges ? Color.FromArgb("#DC2626") : Color.FromArgb("#F1F5F9");
    public Color FiltreChargesFg => FiltreActif == RecurrenceFilterMode.Charges ? Colors.White : Color.FromArgb("#475569");
    public Color FiltreRevenusBg => FiltreActif == RecurrenceFilterMode.Revenus ? Color.FromArgb("#059669") : Color.FromArgb("#F1F5F9");
    public Color FiltreRevenusFg => FiltreActif == RecurrenceFilterMode.Revenus ? Colors.White : Color.FromArgb("#475569");
    public Color FiltrePauseBg => FiltreActif == RecurrenceFilterMode.EnPause ? Color.FromArgb("#64748B") : Color.FromArgb("#F1F5F9");
    public Color FiltrePauseFg => FiltreActif == RecurrenceFilterMode.EnPause ? Colors.White : Color.FromArgb("#475569");

    public Color EditDepenseBg => !EditEstRevenu ? Color.FromArgb("#DC2626") : Color.FromArgb("#F1F5F9");
    public Color EditDepenseFg => !EditEstRevenu ? Colors.White : Color.FromArgb("#475569");
    public Color EditRevenuBg => EditEstRevenu ? Color.FromArgb("#059669") : Color.FromArgb("#F1F5F9");
    public Color EditRevenuFg => EditEstRevenu ? Colors.White : Color.FromArgb("#475569");

    public RecurrencesViewModel(DepenseService depenseService)
    {
        _depenseService = depenseService;
        var now = DateTime.Today;
        _moisSelectionne = new DateTime(now.Year, now.Month, 1);

        RafraichirCategoriesOptions();

        FrequencesOptions =
        [
            new FrequenceOption(FrequenceRecurrence.Mensuelle, "Mensuelle"),
            new FrequenceOption(FrequenceRecurrence.AuxDeuxSemaines, "Aux 2 semaines"),
            new FrequenceOption(FrequenceRecurrence.Annuelle, "Annuelle")
        ];

        MoisOptions = Enumerable.Range(1, 12)
            .Select(m =>
            {
                var nom = CultureCa.DateTimeFormat.GetMonthName(m);
                nom = char.ToUpper(nom[0]) + nom.Substring(1);
                return new MoisOption(m, nom);
            })
            .ToList();

        _editCategorieOption = CategoriesOptions.FirstOrDefault();
        _editFrequenceOption = FrequencesOptions[0];
        _editMoisAnnuelOption = MoisOptions[now.Month - 1];
    }

    private void RafraichirCategoriesOptions()
    {
        var previous = EditCategorieOption?.Value;
        CategoriesOptions.Clear();
        foreach (var cat in CategoryHelper.GetActiveCategories())
        {
            CategoriesOptions.Add(new CategoryOption(cat));
        }

        EditCategorieOption = CategoriesOptions.FirstOrDefault(c => previous.HasValue && c.Value == previous.Value)
                              ?? CategoriesOptions.FirstOrDefault();
    }

    partial void OnMessageErreurChanged(string value) => OnPropertyChanged(nameof(HasErreur));
    partial void OnModalErreurChanged(string value) => OnPropertyChanged(nameof(HasModalErreur));
    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(ShowEmptyModeles));
    partial void OnEditingIdChanged(int value) => OnPropertyChanged(nameof(TitreModal));
    partial void OnResteAVivreFixeChanged(decimal value) => OnPropertyChanged(nameof(ResteAVivreCouleur));

    partial void OnNombreEcheancesEnAttenteChanged(int value)
    {
        OnPropertyChanged(nameof(HasEcheancesEnAttente));
        OnPropertyChanged(nameof(BoutonToutValiderTexte));
    }

    partial void OnEditFrequenceOptionChanged(FrequenceOption? value)
        => OnPropertyChanged(nameof(IsEditAnnuelle));

    partial void OnEditEstRevenuChanged(bool value)
    {
        OnPropertyChanged(nameof(EditDepenseBg));
        OnPropertyChanged(nameof(EditDepenseFg));
        OnPropertyChanged(nameof(EditRevenuBg));
        OnPropertyChanged(nameof(EditRevenuFg));
    }

    partial void OnFiltreActifChanged(RecurrenceFilterMode value)
    {
        OnPropertyChanged(nameof(FiltreToutesBg));
        OnPropertyChanged(nameof(FiltreToutesFg));
        OnPropertyChanged(nameof(FiltreChargesBg));
        OnPropertyChanged(nameof(FiltreChargesFg));
        OnPropertyChanged(nameof(FiltreRevenusBg));
        OnPropertyChanged(nameof(FiltreRevenusFg));
        OnPropertyChanged(nameof(FiltrePauseBg));
        OnPropertyChanged(nameof(FiltrePauseFg));
        AppliquerFiltreModeles();
    }

    partial void OnMoisSelectionneChanged(DateTime value)
    {
        OnPropertyChanged(nameof(TitreMoisSelectionne));
        RecalculerMois();
    }

    [RelayCommand] private void ChangerMois(int delta) => MoisSelectionne = MoisSelectionne.AddMonths(delta);
    [RelayCommand] private void FiltrerToutes() => FiltreActif = RecurrenceFilterMode.Toutes;
    [RelayCommand] private void FiltrerCharges() => FiltreActif = RecurrenceFilterMode.Charges;
    [RelayCommand] private void FiltrerRevenus() => FiltreActif = RecurrenceFilterMode.Revenus;
    [RelayCommand] private void FiltrerPause() => FiltreActif = RecurrenceFilterMode.EnPause;
    [RelayCommand] private void SetEditDepense() => EditEstRevenu = false;
    [RelayCommand] private void SetEditRevenu() => EditEstRevenu = true;

    [RelayCommand]
    public async Task ChargerDonneesAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        MessageErreur = string.Empty;

        try
        {
            var catTask = _depenseService.GetCategoriesAsync();
            var recurrencesTask = _depenseService.GetRecurrencesAsync();
            var depensesTask = _depenseService.GetDepensesAsync();
            await Task.WhenAll(catTask, recurrencesTask, depensesTask);

            RafraichirCategoriesOptions();
            _tousModeles = recurrencesTask.Result;
            _toutesDepenses = depensesTask.Result;

            if (!string.IsNullOrWhiteSpace(_depenseService.LastError))
                MessageErreur = _depenseService.LastError;

            RecalculerMois();
            AppliquerFiltreModeles();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Erreur RecurrencesViewModel.ChargerDonneesAsync : {ex.Message}");
            MessageErreur = "Impossible de charger vos opérations récurrentes.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void RecalculerMois()
    {
        var occurrences = RecurrenceHelper.BuildOccurrencesForMonth(
            _tousModeles,
            _toutesDepenses,
            MoisSelectionne.Year,
            MoisSelectionne.Month);

        EcheancesMois.Clear();
        foreach (var occ in occurrences)
            EcheancesMois.Add(new OccurrenceRow { Source = occ });

        var summary = RecurrenceHelper.ComputeMonthlySummary(
            _tousModeles,
            occurrences,
            MoisSelectionne.Year,
            MoisSelectionne.Month);

        TotalRevenusFixesMois = summary.TotalRevenusFixesMois;
        TotalChargesFixesMois = summary.TotalChargesFixesMois;
        TotalChargesLissees = summary.TotalChargesLisseesMensuelles;
        ResteAVivreFixe = summary.ResteAVivreFixeMois;
        NombreEcheancesEnAttente = summary.NombreEcheancesEnAttente;

        OnPropertyChanged(nameof(HasEcheances));
    }

    private void AppliquerFiltreModeles()
    {
        IEnumerable<TransactionRecurrente> query = _tousModeles;
        query = FiltreActif switch
        {
            RecurrenceFilterMode.Charges => query.Where(t => t.EstActive && !t.Est_Revenu),
            RecurrenceFilterMode.Revenus => query.Where(t => t.EstActive && t.Est_Revenu),
            RecurrenceFilterMode.EnPause => query.Where(t => !t.EstActive),
            _ => query
        };

        ModelesAffiches.Clear();
        foreach (var item in query)
            ModelesAffiches.Add(new RecurrenceTemplateRow { Source = item });

        OnPropertyChanged(nameof(HasModeles));
        OnPropertyChanged(nameof(ShowEmptyModeles));
    }

    [RelayCommand]
    private async Task ValiderOccurrenceAsync(OccurrenceRow? row)
    {
        if (row == null || row.EstDejaEnregistree || IsBusy) return;

        IsBusy = true;
        try
        {
            var depense = row.Source.ToDepense();
            bool ok = await _depenseService.AddDepenseAsync(depense);
            if (!ok)
            {
                await Shell.Current.DisplayAlert("Erreur", "Impossible d'enregistrer cette échéance.", "OK");
                return;
            }

            _toutesDepenses.Add(depense);
            RecalculerMois();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ToutValiderAsync()
    {
        if (IsBusy) return;
        var enAttente = EcheancesMois.Where(e => e.EstEnAttente).ToList();
        if (enAttente.Count == 0) return;

        bool confirm = await Shell.Current.DisplayAlert(
            "Valider les échéances",
            $"Enregistrer {enAttente.Count} opération(s) récurrente(s) pour {TitreMoisSelectionne} ?",
            "Tout enregistrer",
            "Annuler");

        if (!confirm) return;

        IsBusy = true;
        int succes = 0;
        try
        {
            foreach (var row in enAttente)
            {
                var depense = row.Source.ToDepense();
                if (await _depenseService.AddDepenseAsync(depense))
                {
                    _toutesDepenses.Add(depense);
                    succes++;
                }
            }

            RecalculerMois();
            if (succes < enAttente.Count)
            {
                await Shell.Current.DisplayAlert(
                    "Validation partielle",
                    $"{succes} sur {enAttente.Count} échéances enregistrées.",
                    "OK");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void OuvrirCreation()
    {
        EditingId = 0;
        EditEstRevenu = false;
        EditDescription = string.Empty;
        EditMontantTexte = string.Empty;
        EditCategorieOption = CategoriesOptions.FirstOrDefault(c => c.Value == TypeCategorie.Loyer) ?? CategoriesOptions.FirstOrDefault();
        EditFrequenceOption = FrequencesOptions[0];
        EditJourDuMoisTexte = "1";
        EditMoisAnnuelOption = MoisOptions[MoisSelectionne.Month - 1];
        EditDateDebut = new DateTime(MoisSelectionne.Year, MoisSelectionne.Month, 1);
        EditHasDateFin = false;
        EditDateFin = EditDateDebut.AddYears(1);
        EditEstFantome = false;
        ModalErreur = string.Empty;
        IsModalOpen = true;
    }

    [RelayCommand]
    private void OuvrirEdition(RecurrenceTemplateRow? row)
    {
        if (row == null) return;
        var t = row.Source;

        EditingId = t.Id;
        EditEstRevenu = t.Est_Revenu;
        EditDescription = t.Description;
        EditMontantTexte = t.Montant.ToString("0.##", CultureInfo.CurrentCulture);
        EditCategorieOption = CategoriesOptions.FirstOrDefault(c => c.Value == t.Categorie) ?? CategoriesOptions.FirstOrDefault();
        EditFrequenceOption = FrequencesOptions.FirstOrDefault(f => f.Value == t.Frequence) ?? FrequencesOptions[0];
        EditJourDuMoisTexte = t.JourDuMois.ToString(CultureInfo.InvariantCulture);
        EditMoisAnnuelOption = MoisOptions[Math.Clamp((t.MoisAnnuel ?? t.DateDebut.Month) - 1, 0, 11)];
        EditDateDebut = t.DateDebut;
        EditHasDateFin = t.DateFin.HasValue;
        EditDateFin = t.DateFin ?? t.DateDebut.AddYears(1);
        EditEstFantome = t.Est_Fantome;
        ModalErreur = string.Empty;
        IsModalOpen = true;
    }

    [RelayCommand]
    private void FermerModal()
    {
        IsModalOpen = false;
        ModalErreur = string.Empty;
    }

    [RelayCommand]
    private async Task SauvegarderModalAsync()
    {
        if (IsBusy) return;
        ModalErreur = string.Empty;

        string montantNorm = (EditMontantTexte ?? string.Empty).Trim().Replace(" ", "").Replace(",", ".");
        if (string.IsNullOrWhiteSpace(EditDescription))
        {
            ModalErreur = "La description est obligatoire.";
            return;
        }

        if (!decimal.TryParse(montantNorm, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal montant) || montant <= 0)
        {
            ModalErreur = "Saisissez un montant valide supérieur à 0.";
            return;
        }

        if (EditCategorieOption == null || EditFrequenceOption == null)
        {
            ModalErreur = "Choisissez une catégorie et une fréquence.";
            return;
        }

        if (!int.TryParse((EditJourDuMoisTexte ?? string.Empty).Trim(), out int jour) || jour < 1 || jour > 31)
        {
            ModalErreur = "Le jour du mois doit être compris entre 1 et 31.";
            return;
        }

        if (EditHasDateFin && EditDateFin.Date < EditDateDebut.Date)
        {
            ModalErreur = "La date de fin doit être postérieure à la date de début.";
            return;
        }

        var item = new TransactionRecurrente
        {
            Id = EditingId,
            Description = EditDescription.Trim(),
            Montant = montant,
            Categorie = EditCategorieOption.Value,
            Est_Revenu = EditEstRevenu,
            Est_Fantome = EditEstFantome,
            Frequence = EditFrequenceOption.Value,
            JourDuMois = jour,
            MoisAnnuel = EditFrequenceOption.Value == FrequenceRecurrence.Annuelle
                ? (EditMoisAnnuelOption?.Numero ?? EditDateDebut.Month)
                : null,
            DateDebut = EditDateDebut.Date,
            DateFin = EditHasDateFin ? EditDateFin.Date : null,
            EstActive = EditingId == 0 || (_tousModeles.FirstOrDefault(x => x.Id == EditingId)?.EstActive ?? true)
        };

        IsBusy = true;
        try
        {
            bool ok;
            if (EditingId == 0)
            {
                var createdId = await _depenseService.AddRecurrenceAsync(item);
                ok = createdId.HasValue;
            }
            else
            {
                ok = await _depenseService.UpdateRecurrenceAsync(item);
            }

            if (!ok)
            {
                ModalErreur = "Erreur serveur lors de l'enregistrement.";
                return;
            }

            IsModalOpen = false;
            IsBusy = false;
            await ChargerDonneesAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task BasculerActifAsync(RecurrenceTemplateRow? row)
    {
        if (row == null || IsBusy) return;
        bool nouvelEtat = !row.Source.EstActive;

        bool ok = await _depenseService.SetRecurrenceActiveAsync(row.Source.Id, nouvelEtat);
        if (!ok)
        {
            await Shell.Current.DisplayAlert("Erreur", "Impossible de modifier l'état de cette récurrence.", "OK");
            return;
        }

        row.Source.EstActive = nouvelEtat;
        RecalculerMois();
        AppliquerFiltreModeles();
    }

    [RelayCommand]
    private async Task SupprimerRecurrenceAsync(RecurrenceTemplateRow? row)
    {
        if (row == null || IsBusy) return;

        bool confirm = await Shell.Current.DisplayAlert(
            "Supprimer la récurrence",
            $"Supprimer « {row.Description} » ? Les transactions déjà enregistrées dans votre historique seront conservées.",
            "Supprimer",
            "Annuler");

        if (!confirm) return;

        bool ok = await _depenseService.DeleteRecurrenceAsync(row.Source.Id);
        if (!ok)
        {
            await Shell.Current.DisplayAlert("Erreur", "Impossible de supprimer cette récurrence.", "OK");
            return;
        }

        _tousModeles.RemoveAll(t => t.Id == row.Source.Id);
        RecalculerMois();
        AppliquerFiltreModeles();
    }
}
