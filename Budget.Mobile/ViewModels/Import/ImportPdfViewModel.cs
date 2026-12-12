using System.Collections.ObjectModel;
using System.ComponentModel;
using Budget.Mobile.Models;
using Budget.Mobile.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.Graphics;

namespace Budget.Mobile.ViewModels.Import;

public enum ImportFilterMode
{
    Toutes,
    SansCategorie,
    Doublons
}

public partial class ImportPdfViewModel : ObservableObject, IQueryAttributable
{
    private readonly DepenseService _depenseService;
    private readonly DesjardinsPdfParserService _pdfParser;
    private readonly CategoryInferenceService _categoryInference;

    public IReadOnlyList<CategoryOption> AvailableCategories { get; }
    public ObservableCollection<ImportExpenseItem> Items { get; } = new();
    public ObservableCollection<ImportExpenseItem> DisplayedItems { get; } = new();

    [ObservableProperty] private string _fileName = string.Empty;
    [ObservableProperty] private string _formatDetecte = string.Empty;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _isImporting;
    [ObservableProperty] private string _statusMessage = string.Empty;
    [ObservableProperty] private string _validationMessage = string.Empty;

    [ObservableProperty] private int _totalCount;
    [ObservableProperty] private int _selectedCount;
    [ObservableProperty] private int _missingCategoryCount;
    [ObservableProperty] private int _duplicateCount;
    [ObservableProperty] private decimal _totalEntrees;
    [ObservableProperty] private decimal _totalSorties;

    // --- Filtres rapides & recherche ---
    [ObservableProperty] private ImportFilterMode _activeFilter = ImportFilterMode.Toutes;
    [ObservableProperty] private string _searchText = string.Empty;

    public Color FilterAllBg => ActiveFilter == ImportFilterMode.Toutes ? Color.FromArgb("#1E293B") : Color.FromArgb("#F1F5F9");
    public Color FilterAllFg => ActiveFilter == ImportFilterMode.Toutes ? Colors.White : Color.FromArgb("#475569");
    public Color FilterMissingBg => ActiveFilter == ImportFilterMode.SansCategorie ? Color.FromArgb("#D97706") : Color.FromArgb("#F1F5F9");
    public Color FilterMissingFg => ActiveFilter == ImportFilterMode.SansCategorie ? Colors.White : Color.FromArgb("#475569");
    public Color FilterDupBg => ActiveFilter == ImportFilterMode.Doublons ? Color.FromArgb("#B45309") : Color.FromArgb("#F1F5F9");
    public Color FilterDupFg => ActiveFilter == ImportFilterMode.Doublons ? Colors.White : Color.FromArgb("#475569");

    public string FilterAllLabel => $"Toutes ({TotalCount})";
    public string FilterMissingLabel => $"Sans catégorie ({MissingCategoryCount})";
    public string FilterDupLabel => $"Doublons ({DuplicateCount})";

    // --- Propagation intelligente par commerçant ---
    [ObservableProperty] private string _propagationBannerText = string.Empty;
    private string _propagationMerchantKey = string.Empty;
    private CategoryOption? _propagationCategory;
    private bool _isPropagating;

    public bool HasPropagationSuggestion => !string.IsNullOrWhiteSpace(PropagationBannerText);

    public bool HasValidationMessage => !string.IsNullOrWhiteSpace(ValidationMessage);
    public bool HasItems => TotalCount > 0;
    public bool HasDuplicates => DuplicateCount > 0;
    public bool ShowEmptyState => !IsBusy && TotalCount == 0;
    public string ImportButtonText => SelectedCount > 0 ? $"Importer ({SelectedCount})" : "Importer";
    public bool CanImport => !IsBusy && !IsImporting && SelectedCount > 0;

    private string? _loadedFilePath;

    public ImportPdfViewModel(
        DepenseService depenseService,
        DesjardinsPdfParserService pdfParser,
        CategoryInferenceService categoryInference)
    {
        _depenseService = depenseService;
        _pdfParser = pdfParser;
        _categoryInference = categoryInference;

        AvailableCategories = Enum.GetValues(typeof(TypeCategorie))
            .Cast<TypeCategorie>()
            .Select(c => new CategoryOption(c))
            .OrderBy(o => o.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    partial void OnValidationMessageChanged(string value) => OnPropertyChanged(nameof(HasValidationMessage));
    partial void OnPropagationBannerTextChanged(string value) => OnPropertyChanged(nameof(HasPropagationSuggestion));

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(CanImport));
    }

    partial void OnIsImportingChanged(bool value) => OnPropertyChanged(nameof(CanImport));

    partial void OnTotalCountChanged(int value)
    {
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(FilterAllLabel));
    }

    partial void OnMissingCategoryCountChanged(int value) => OnPropertyChanged(nameof(FilterMissingLabel));

    partial void OnSelectedCountChanged(int value)
    {
        OnPropertyChanged(nameof(ImportButtonText));
        OnPropertyChanged(nameof(CanImport));
    }

    partial void OnDuplicateCountChanged(int value)
    {
        OnPropertyChanged(nameof(HasDuplicates));
        OnPropertyChanged(nameof(FilterDupLabel));
    }

    partial void OnActiveFilterChanged(ImportFilterMode value)
    {
        OnPropertyChanged(nameof(FilterAllBg));
        OnPropertyChanged(nameof(FilterAllFg));
        OnPropertyChanged(nameof(FilterMissingBg));
        OnPropertyChanged(nameof(FilterMissingFg));
        OnPropertyChanged(nameof(FilterDupBg));
        OnPropertyChanged(nameof(FilterDupFg));
        AppliquerFiltreAffichage();
    }

    partial void OnSearchTextChanged(string value) => AppliquerFiltreAffichage();

    [RelayCommand] private void FilterAll() => ActiveFilter = ImportFilterMode.Toutes;
    [RelayCommand] private void FilterMissing() => ActiveFilter = ImportFilterMode.SansCategorie;
    [RelayCommand] private void FilterDuplicates() => ActiveFilter = ImportFilterMode.Doublons;

    [RelayCommand]
    private void AppliquerPropagation()
    {
        if (_propagationCategory == null || string.IsNullOrWhiteSpace(_propagationMerchantKey))
            return;

        _isPropagating = true;
        try
        {
            foreach (var item in Items)
            {
                if (item.SelectedCategoryOption == null &&
                    GetMerchantKey(item) == _propagationMerchantKey)
                {
                    item.SelectedCategoryOption = _propagationCategory;
                }
            }
        }
        finally
        {
            _isPropagating = false;
        }

        IgnorerPropagation();
        RecalculerResume();
        AppliquerFiltreAffichage();
    }

    [RelayCommand]
    private void IgnorerPropagation()
    {
        PropagationBannerText = string.Empty;
        _propagationMerchantKey = string.Empty;
        _propagationCategory = null;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("FilePath", out var pathObj) && pathObj is string filePath && !string.IsNullOrWhiteSpace(filePath))
        {
            if (_loadedFilePath == filePath) return;
            _loadedFilePath = filePath;

            FileName = query.TryGetValue("FileName", out var nameObj) && nameObj is string fileName && !string.IsNullOrWhiteSpace(fileName)
                ? fileName
                : Path.GetFileName(filePath);

            _ = ChargerPdfAsync(filePath);
        }
    }

    public async Task ChargerPdfAsync(string filePath)
    {
        if (IsBusy) return;

        IsBusy = true;
        ValidationMessage = string.Empty;
        IgnorerPropagation();
        StatusMessage = "Lecture du relevé PDF et analyse de l'historique...";

        try
        {
            var parseTask = Task.Run(() => _pdfParser.ParseFile(filePath));
            var historyTask = _depenseService.GetDepensesAsync();

            await Task.WhenAll(parseTask, historyTask);

            var parseResult = parseTask.Result;
            var history = historyTask.Result;

            FormatDetecte = parseResult.DateReleve.HasValue
                ? $"{parseResult.FormatDetecte} — Relevé du {parseResult.DateReleve.Value:dd/MM/yyyy}"
                : parseResult.FormatDetecte;

            var inferences = _categoryInference.InferAll(parseResult.Transactions, history);

            foreach (var old in Items)
                old.PropertyChanged -= OnItemPropertyChanged;

            Items.Clear();

            for (int i = 0; i < parseResult.Transactions.Count; i++)
            {
                var tx = parseResult.Transactions[i];
                var inf = inferences[i];

                CategoryOption? matchedOption = inf.Categorie.HasValue
                    ? AvailableCategories.FirstOrDefault(c => c.Value == inf.Categorie.Value)
                    : null;

                var item = new ImportExpenseItem
                {
                    Date = tx.Date,
                    OriginalDescription = tx.OriginalDescription,
                    AdjustedDescription = tx.Description,
                    Montant = tx.Montant,
                    EstRevenu = tx.EstRevenu,
                    SelectedCategoryOption = matchedOption,
                    IsSelected = true,
                    IsDuplicate = inf.IsDuplicate,
                    DuplicateWarning = inf.DuplicateWarning,
                    AvailableCategories = AvailableCategories
                };

                item.PropertyChanged += OnItemPropertyChanged;
                Items.Add(item);
            }

            if (parseResult.Avertissements.Count > 0)
            {
                ValidationMessage = string.Join(" ", parseResult.Avertissements);
            }

            RecalculerResume();
            AppliquerFiltreAffichage();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Erreur ChargerPdfAsync : {ex}");
            ValidationMessage = $"Impossible de lire le fichier PDF : {ex.Message}";
        }
        finally
        {
            StatusMessage = string.Empty;
            IsBusy = false;
        }
    }

    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ImportExpenseItem.SelectedCategoryOption) &&
            !_isPropagating &&
            sender is ImportExpenseItem changedItem &&
            changedItem.SelectedCategoryOption != null)
        {
            VerifierPropagationCommercant(changedItem);
        }

        if (e.PropertyName is nameof(ImportExpenseItem.IsSelected)
            or nameof(ImportExpenseItem.SelectedCategoryOption)
            or nameof(ImportExpenseItem.EstRevenu)
            or nameof(ImportExpenseItem.EstFantome)
            or nameof(ImportExpenseItem.AdjustedDescription))
        {
            RecalculerResume();
            if (ActiveFilter == ImportFilterMode.SansCategorie && e.PropertyName == nameof(ImportExpenseItem.SelectedCategoryOption))
            {
                AppliquerFiltreAffichage();
            }
        }
    }

    private void VerifierPropagationCommercant(ImportExpenseItem source)
    {
        string key = GetMerchantKey(source);
        if (string.IsNullOrWhiteSpace(key) || key.Length < 3) return;

        int autresSansCategorie = Items.Count(i =>
            !ReferenceEquals(i, source) &&
            i.SelectedCategoryOption == null &&
            GetMerchantKey(i) == key);

        if (autresSansCategorie > 0)
        {
            _propagationMerchantKey = key;
            _propagationCategory = source.SelectedCategoryOption;
            string pluriel = autresSansCategorie > 1 ? $"{autresSansCategorie} autres lignes" : "1 autre ligne";
            PropagationBannerText = $"💡 Appliquer « {source.SelectedCategoryOption!.DisplayName} » à {pluriel} similaire(s) (« {source.AdjustedDescription} ») ?";
        }
        else if (_propagationMerchantKey == key)
        {
            IgnorerPropagation();
        }
    }

    private static string GetMerchantKey(ImportExpenseItem item)
    {
        string raw = !string.IsNullOrWhiteSpace(item.AdjustedDescription)
            ? item.AdjustedDescription
            : item.OriginalDescription;
        return CategoryInferenceService.NormalizeForMatching(raw);
    }

    private void AppliquerFiltreAffichage()
    {
        IEnumerable<ImportExpenseItem> query = Items;

        query = ActiveFilter switch
        {
            ImportFilterMode.SansCategorie => query.Where(i => i.SelectedCategoryOption == null),
            ImportFilterMode.Doublons => query.Where(i => i.IsDuplicate),
            _ => query
        };

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            string normSearch = DesjardinsPdfParserService.NormalizeAscii(SearchText.Trim());
            query = query.Where(i =>
                DesjardinsPdfParserService.NormalizeAscii(i.AdjustedDescription ?? string.Empty).Contains(normSearch) ||
                DesjardinsPdfParserService.NormalizeAscii(i.OriginalDescription ?? string.Empty).Contains(normSearch));
        }

        DisplayedItems.Clear();
        foreach (var item in query)
            DisplayedItems.Add(item);
    }

    private void RecalculerResume()
    {
        TotalCount = Items.Count;
        var selected = Items.Where(i => i.IsSelected).ToList();
        SelectedCount = selected.Count;
        MissingCategoryCount = selected.Count(i => i.SelectedCategoryOption == null);
        DuplicateCount = Items.Count(i => i.IsDuplicate);
        TotalEntrees = selected.Where(i => i.EstRevenu && !i.EstFantome).Sum(i => i.Montant);
        TotalSorties = selected.Where(i => !i.EstRevenu && !i.EstFantome).Sum(i => i.Montant);

        if (MissingCategoryCount == 0 && !string.IsNullOrWhiteSpace(ValidationMessage) && Items.All(i => !i.HasValidationError))
        {
            ValidationMessage = string.Empty;
        }
    }

    [RelayCommand]
    private void SelectAll()
    {
        foreach (var item in DisplayedItems)
            item.IsSelected = true;
        RecalculerResume();
    }

    [RelayCommand]
    private void DeselectAll()
    {
        foreach (var item in DisplayedItems)
            item.IsSelected = false;
        RecalculerResume();
    }

    [RelayCommand]
    private void DeselectDuplicates()
    {
        foreach (var item in Items.Where(i => i.IsDuplicate))
            item.IsSelected = false;
        RecalculerResume();
    }

    [RelayCommand]
    private async Task Annuler()
    {
        await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private async Task Importer()
    {
        if (IsBusy || IsImporting) return;

        var aImporter = Items.Where(i => i.IsSelected).ToList();
        if (aImporter.Count == 0)
        {
            ValidationMessage = "Sélectionnez au moins une transaction à importer.";
            return;
        }

        int nbSansCategorie = 0;
        int nbSansDescription = 0;

        foreach (var item in Items)
        {
            if (!item.IsSelected)
            {
                item.HasValidationError = false;
                continue;
            }

            bool missingCat = item.SelectedCategoryOption == null;
            bool missingDesc = string.IsNullOrWhiteSpace(item.AdjustedDescription);

            item.HasValidationError = missingCat || missingDesc;
            if (missingCat) nbSansCategorie++;
            if (missingDesc) nbSansDescription++;
        }

        if (nbSansCategorie > 0 || nbSansDescription > 0)
        {
            var erreurs = new List<string>();
            if (nbSansCategorie > 0)
                erreurs.Add($"{nbSansCategorie} transaction(s) cochée(s) sans catégorie");
            if (nbSansDescription > 0)
                erreurs.Add($"{nbSansDescription} transaction(s) cochée(s) sans description");

            ValidationMessage = $"Import bloqué : {string.Join(" et ", erreurs)}. Choisissez une catégorie ou décochez ces lignes.";

            if (nbSansCategorie > 0)
                ActiveFilter = ImportFilterMode.SansCategorie;

            if (Shell.Current != null)
            {
                await Shell.Current.DisplayAlert("Catégorie manquante", ValidationMessage, "OK");
            }
            return;
        }

        ValidationMessage = string.Empty;

        if (Shell.Current != null)
        {
            bool confirmer = await Shell.Current.DisplayAlert(
                "Confirmer l'importation",
                $"Voulez-vous importer {aImporter.Count} transaction(s) dans votre budget ?",
                "Importer",
                "Annuler");

            if (!confirmer) return;
        }

        IsImporting = true;
        int succes = 0;
        var echecs = new List<ImportExpenseItem>();

        try
        {
            for (int i = 0; i < aImporter.Count; i++)
            {
                var item = aImporter[i];
                StatusMessage = $"Importation {i + 1} / {aImporter.Count}...";

                var depense = new Depense
                {
                    Date_Depense = item.Date,
                    Description = item.AdjustedDescription.Trim(),
                    Montant = item.Montant,
                    Categorie = item.SelectedCategoryOption!.Value,
                    Est_Revenu = item.EstRevenu,
                    Est_Fantome = item.EstFantome
                };

                bool ok = await _depenseService.AddDepenseAsync(depense);
                if (ok)
                {
                    succes++;
                    item.PropertyChanged -= OnItemPropertyChanged;
                    Items.Remove(item);
                    DisplayedItems.Remove(item);
                }
                else
                {
                    echecs.Add(item);
                }
            }

            RecalculerResume();

            if (echecs.Count == 0)
            {
                if (Shell.Current != null)
                {
                    await Shell.Current.DisplayAlert(
                        "Importation terminée",
                        $"{succes} transaction(s) importée(s) avec succès !",
                        "OK");
                    await Shell.Current.GoToAsync("..");
                }
            }
            else
            {
                ValidationMessage = $"{succes} importée(s), {echecs.Count} en échec. Les lignes en échec restent cochées pour réessayer.";
                if (Shell.Current != null)
                {
                    await Shell.Current.DisplayAlert("Importation partielle", ValidationMessage, "OK");
                }
            }
        }
        finally
        {
            StatusMessage = string.Empty;
            IsImporting = false;
        }
    }
}
