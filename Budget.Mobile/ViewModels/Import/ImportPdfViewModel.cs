using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Budget.Mobile.Helpers;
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
    Doublons,
    AutoExclues
}

public partial class ImportPdfViewModel : ObservableObject, IQueryAttributable
{
    private readonly DepenseService _depenseService;
    private readonly DesjardinsPdfParserService _pdfParser;
    private readonly CategoryInferenceService _categoryInference;

    public IReadOnlyList<CategoryOption> AvailableCategories { get; private set; }
    public ObservableCollection<ImportExpenseItem> Items { get; } = new();
    public ObservableCollection<ImportExpenseItem> DisplayedItems { get; } = new();
    public ObservableCollection<SplitPartRow> SplitParts { get; } = new();
    public ObservableCollection<RegleExclusionPdf> ReglesExclusion { get; } = new();

    // --- Modale Règles d'exclusion PDF (Lot F4) ---
    [ObservableProperty] private bool _isManagingRules;
    [ObservableProperty] private string _nouveauMotifRegle = string.Empty;
    [ObservableProperty] private string _rulesErrorMessage = string.Empty;
    [ObservableProperty] private int _autoExcludedCount;
    [ObservableProperty] private int _activeRulesCount;

    public bool HasRulesError => !string.IsNullOrWhiteSpace(RulesErrorMessage);
    public bool HasAutoExcluded => AutoExcludedCount > 0;
    public bool HasReglesExclusion => ReglesExclusion.Count > 0;
    public bool ShowEmptyRegles => ReglesExclusion.Count == 0;
    public string RulesButtonLabel => ActiveRulesCount > 0 ? $"🚫 Règles ({ActiveRulesCount})" : "🚫 Règles";

    // --- Modale Fractionnement d'une ligne PDF ---
    private ImportExpenseItem? _itemASplit;
    [ObservableProperty] private bool _isSplitting;
    [ObservableProperty] private string _splitSourceTitre = string.Empty;
    [ObservableProperty] private decimal _splitMontantTotal;
    [ObservableProperty] private decimal _splitResteARepartir;
    [ObservableProperty] private bool _canConfirmSplit;
    [ObservableProperty] private string _splitErreur = string.Empty;

    public bool HasSplitErreur => !string.IsNullOrWhiteSpace(SplitErreur);
    public string SplitResteTexte => Math.Abs(SplitResteARepartir) <= 0.01m
        ? "✅ Répartition équilibrée (0,00 $ restant)"
        : (SplitResteARepartir > 0m
            ? $"⏳ Reste à répartir : {SplitResteARepartir:C}"
            : $"⚠️ Dépassement : {Math.Abs(SplitResteARepartir):C}");
    public Color SplitResteCouleur => Math.Abs(SplitResteARepartir) <= 0.01m
        ? Color.FromArgb("#059669")
        : (SplitResteARepartir > 0m ? Color.FromArgb("#D97706") : Color.FromArgb("#DC2626"));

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
    public Color FilterExcludedBg => ActiveFilter == ImportFilterMode.AutoExclues ? Color.FromArgb("#475569") : Color.FromArgb("#F1F5F9");
    public Color FilterExcludedFg => ActiveFilter == ImportFilterMode.AutoExclues ? Colors.White : Color.FromArgb("#475569");

    public string FilterAllLabel => $"Toutes ({TotalCount})";
    public string FilterMissingLabel => $"Sans catégorie ({MissingCategoryCount})";
    public string FilterDupLabel => $"Doublons ({DuplicateCount})";
    public string FilterExcludedLabel => $"Auto-exclues ({AutoExcludedCount})";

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

        AvailableCategories = CategoryHelper.GetActiveCategories()
            .Select(c => new CategoryOption(c))
            .ToList();
    }

    partial void OnSplitResteARepartirChanged(decimal value)
    {
        OnPropertyChanged(nameof(SplitResteTexte));
        OnPropertyChanged(nameof(SplitResteCouleur));
    }

    partial void OnSplitErreurChanged(string value) => OnPropertyChanged(nameof(HasSplitErreur));
    partial void OnRulesErrorMessageChanged(string value) => OnPropertyChanged(nameof(HasRulesError));
    partial void OnActiveRulesCountChanged(int value) => OnPropertyChanged(nameof(RulesButtonLabel));

    partial void OnAutoExcludedCountChanged(int value)
    {
        OnPropertyChanged(nameof(HasAutoExcluded));
        OnPropertyChanged(nameof(FilterExcludedLabel));
    }

    [RelayCommand]
    private void OuvrirSplitLigne(ImportExpenseItem? item)
    {
        if (item == null) return;
        _itemASplit = item;
        SplitMontantTotal = item.Montant;
        SplitSourceTitre = $"{item.AdjustedDescription} • {item.Montant:C}";
        SplitErreur = string.Empty;

        decimal m1 = Math.Round(item.Montant / 2m, 2);
        decimal m2 = Math.Round(item.Montant - m1, 2);

        SplitParts.Clear();
        SplitParts.Add(new SplitPartRow(
            AvailableCategories,
            RecalculerSplit,
            item.SelectedCategoryOption ?? AvailableCategories.FirstOrDefault(),
            m1.ToString("0.00", CultureInfo.CurrentCulture),
            item.AdjustedDescription));
        SplitParts.Add(new SplitPartRow(
            AvailableCategories,
            RecalculerSplit,
            AvailableCategories.FirstOrDefault(o => o.Value != item.SelectedCategoryOption?.Value) ?? AvailableCategories.FirstOrDefault(),
            m2.ToString("0.00", CultureInfo.CurrentCulture),
            item.AdjustedDescription));

        RecalculerSplit();
        IsSplitting = true;
    }

    [RelayCommand]
    private void AjouterPartSplit()
    {
        if (_itemASplit == null) return;
        string montantInit = SplitResteARepartir > 0m
            ? SplitResteARepartir.ToString("0.00", CultureInfo.CurrentCulture)
            : string.Empty;

        SplitParts.Add(new SplitPartRow(
            AvailableCategories,
            RecalculerSplit,
            AvailableCategories.FirstOrDefault(),
            montantInit,
            _itemASplit.AdjustedDescription));
        RecalculerSplit();
    }

    [RelayCommand]
    private void SupprimerPartSplit(SplitPartRow? row)
    {
        if (row == null || SplitParts.Count <= 2) return;
        SplitParts.Remove(row);
        RecalculerSplit();
    }

    [RelayCommand]
    private void FermerSplit()
    {
        IsSplitting = false;
        _itemASplit = null;
        SplitParts.Clear();
        SplitErreur = string.Empty;
    }

    private void RecalculerSplit()
    {
        var inputs = BuildSplitInputs();
        var validation = SplitHelper.ValidateSplit(SplitMontantTotal, inputs);
        SplitResteARepartir = validation.ResteARepartir;
        CanConfirmSplit = validation.IsValid;
    }

    private List<SplitPartInput> BuildSplitInputs()
    {
        var list = new List<SplitPartInput>();
        foreach (var row in SplitParts)
        {
            SplitHelper.TryParseMontant(row.MontantTexte, out decimal m);
            list.Add(new SplitPartInput(
                row.SelectedCategoryOption?.Value ?? TypeCategorie.Autres,
                m,
                row.Description));
        }
        return list;
    }

    [RelayCommand]
    private void ConfirmerSplitLigne()
    {
        if (_itemASplit == null) return;
        var inputs = BuildSplitInputs();
        var validation = SplitHelper.ValidateSplit(SplitMontantTotal, inputs);
        if (!validation.IsValid)
        {
            SplitErreur = validation.ErrorMessage ?? "Répartition invalide.";
            return;
        }

        int index = Items.IndexOf(_itemASplit);
        if (index < 0)
        {
            FermerSplit();
            return;
        }

        var original = _itemASplit;
        original.PropertyChanged -= OnItemPropertyChanged;
        Items.RemoveAt(index);

        for (int i = 0; i < inputs.Count; i++)
        {
            var part = inputs[i];
            string desc = string.IsNullOrWhiteSpace(part.Description)
                ? original.AdjustedDescription
                : part.Description.Trim();

            var subItem = new ImportExpenseItem
            {
                Date = original.Date,
                OriginalDescription = original.OriginalDescription,
                AdjustedDescription = desc,
                Montant = Math.Round(part.Montant, 2),
                EstRevenu = original.EstRevenu,
                EstFantome = original.EstFantome,
                SelectedCategoryOption = AvailableCategories.FirstOrDefault(c => c.Value == part.Categorie),
                IsSelected = original.IsSelected,
                IsDuplicate = original.IsDuplicate,
                DuplicateWarning = original.DuplicateWarning,
                AvailableCategories = AvailableCategories
            };
            subItem.PropertyChanged += OnItemPropertyChanged;
            Items.Insert(index + i, subItem);
        }

        FermerSplit();
        RecalculerResume();
        AppliquerFiltreAffichage();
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
        OnPropertyChanged(nameof(FilterExcludedBg));
        OnPropertyChanged(nameof(FilterExcludedFg));
        AppliquerFiltreAffichage();
    }

    partial void OnSearchTextChanged(string value) => AppliquerFiltreAffichage();

    [RelayCommand] private void FilterAll() => ActiveFilter = ImportFilterMode.Toutes;
    [RelayCommand] private void FilterMissing() => ActiveFilter = ImportFilterMode.SansCategorie;
    [RelayCommand] private void FilterDuplicates() => ActiveFilter = ImportFilterMode.Doublons;
    [RelayCommand] private void FilterExcluded() => ActiveFilter = ImportFilterMode.AutoExclues;

    // --- Gestion des règles d'exclusion PDF ---

    [RelayCommand]
    private void OuvrirGestionRegles()
    {
        RulesErrorMessage = string.Empty;
        NouveauMotifRegle = string.Empty;
        IsManagingRules = true;
    }

    [RelayCommand]
    private void FermerGestionRegles()
    {
        IsManagingRules = false;
        RulesErrorMessage = string.Empty;
    }

    [RelayCommand]
    private async Task AjouterRegleExclusion()
    {
        await CreerRegleInternalAsync(NouveauMotifRegle);
    }

    [RelayCommand]
    private async Task AjouterSuggestionRegle(string? motif)
    {
        if (string.IsNullOrWhiteSpace(motif)) return;
        await CreerRegleInternalAsync(motif);
    }

    [RelayCommand]
    private async Task CreerRegleDepuisLigne(ImportExpenseItem? item)
    {
        if (item == null || Shell.Current == null) return;

        string suggestion = PdfExclusionHelper.SuggestKeywordFromDescription(
            !string.IsNullOrWhiteSpace(item.OriginalDescription) ? item.OriginalDescription : item.AdjustedDescription);

        string? motif = await Shell.Current.DisplayPromptAsync(
            "Ignorer automatiquement à l'avenir",
            "Saisissez le mot-clé à exclure automatiquement lors de vos prochains imports PDF (insensible à la casse/accents) :",
            accept: "Créer la règle",
            cancel: "Annuler",
            initialValue: suggestion,
            maxLength: 100);

        if (string.IsNullOrWhiteSpace(motif)) return;

        var (ok, err) = await CreerRegleInternalAsync(motif);
        if (!ok && !string.IsNullOrWhiteSpace(err))
        {
            await Shell.Current.DisplayAlert("Règle d'exclusion", err, "OK");
        }
    }

    private async Task<(bool Ok, string? Error)> CreerRegleInternalAsync(string? motif)
    {
        RulesErrorMessage = string.Empty;
        string trimmed = (motif ?? string.Empty).Trim();
        if (trimmed.Length < 2)
        {
            RulesErrorMessage = "Saisissez un mot-clé d'au moins 2 caractères.";
            return (false, RulesErrorMessage);
        }

        var (created, error) = await _depenseService.CreateRegleExclusionPdfAsync(trimmed);
        if (created == null)
        {
            RulesErrorMessage = error ?? "Impossible d'enregistrer cette règle.";
            return (false, RulesErrorMessage);
        }

        NouveauMotifRegle = string.Empty;
        await RechargerReglesEtReevaluerAsync();
        return (true, null);
    }

    [RelayCommand]
    private async Task ToggleRegleActive(RegleExclusionPdf? rule)
    {
        if (rule == null) return;
        RulesErrorMessage = string.Empty;
        bool ok = await _depenseService.SetRegleExclusionPdfActiveAsync(rule.Id, !rule.EstActive);
        if (!ok)
        {
            RulesErrorMessage = "Impossible de modifier l'état de cette règle.";
            return;
        }
        await RechargerReglesEtReevaluerAsync();
    }

    [RelayCommand]
    private async Task SupprimerRegleExclusion(RegleExclusionPdf? rule)
    {
        if (rule == null) return;
        RulesErrorMessage = string.Empty;
        bool ok = await _depenseService.DeleteRegleExclusionPdfAsync(rule.Id);
        if (!ok)
        {
            RulesErrorMessage = "Impossible de supprimer cette règle.";
            return;
        }
        await RechargerReglesEtReevaluerAsync();
    }

    private async Task RechargerReglesEtReevaluerAsync()
    {
        var list = await _depenseService.GetReglesExclusionPdfAsync();
        MettreAJourCollectionRegles(list);
        ReevaluerExclusionsSurItems();
    }

    private void MettreAJourCollectionRegles(List<RegleExclusionPdf> list)
    {
        ReglesExclusion.Clear();
        foreach (var r in list)
            ReglesExclusion.Add(r);

        ActiveRulesCount = ReglesExclusion.Count(r => r.EstActive);
        OnPropertyChanged(nameof(HasReglesExclusion));
        OnPropertyChanged(nameof(ShowEmptyRegles));
    }

    private void ReevaluerExclusionsSurItems()
    {
        var rulesSnapshot = ReglesExclusion.ToList();
        foreach (var item in Items)
        {
            bool wasExcluded = item.IsAutoExcluded;
            var matched = PdfExclusionHelper.FindMatchingRule(
                item.OriginalDescription,
                item.AdjustedDescription,
                rulesSnapshot);

            if (matched != null)
            {
                item.IsAutoExcluded = true;
                item.AutoExcludedRuleName = matched.Motif;
                if (!wasExcluded)
                    item.IsSelected = false;
            }
            else if (wasExcluded)
            {
                item.IsAutoExcluded = false;
                item.AutoExcludedRuleName = null;
                item.IsSelected = true;
            }
        }

        RecalculerResume();
        AppliquerFiltreAffichage();
    }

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
            var catTask = _depenseService.GetCategoriesAsync();
            var parseTask = Task.Run(() => _pdfParser.ParseFile(filePath));
            var historyTask = _depenseService.GetDepensesAsync();
            var rulesTask = _depenseService.GetReglesExclusionPdfAsync();

            await Task.WhenAll(catTask, parseTask, historyTask, rulesTask);

            AvailableCategories = CategoryHelper.GetActiveCategories()
                .Select(c => new CategoryOption(c))
                .ToList();

            MettreAJourCollectionRegles(rulesTask.Result);
            var rulesSnapshot = ReglesExclusion.ToList();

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

                var matchedRule = PdfExclusionHelper.FindMatchingRule(
                    tx.OriginalDescription,
                    tx.Description,
                    rulesSnapshot);

                var item = new ImportExpenseItem
                {
                    Date = tx.Date,
                    OriginalDescription = tx.OriginalDescription,
                    AdjustedDescription = tx.Description,
                    Montant = tx.Montant,
                    EstRevenu = tx.EstRevenu,
                    SelectedCategoryOption = matchedOption,
                    IsSelected = matchedRule == null,
                    IsAutoExcluded = matchedRule != null,
                    AutoExcludedRuleName = matchedRule?.Motif,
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
            ImportFilterMode.AutoExclues => query.Where(i => i.IsAutoExcluded),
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
        AutoExcludedCount = Items.Count(i => i.IsAutoExcluded);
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
