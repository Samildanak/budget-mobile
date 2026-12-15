using System.Collections.ObjectModel;
using System.Globalization;
using Budget.Mobile.Controls;
using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using Budget.Mobile.Services;
using Budget.Mobile.ViewModels.Import;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.Graphics;

namespace Budget.Mobile.ViewModels;

public enum StatsSubViewMode
{
    Global,
    Category,
    Drifts
}

public enum DriftFilterMode
{
    EnHausse,
    Toutes,
    EnBaisse
}

public partial class CategoryStatsViewModel : ObservableObject, IQueryAttributable
{
    private readonly DepenseService _service;
    private static readonly CultureInfo CultureCa = new("fr-CA");

    private List<Depense> _toutesDepenses = new();
    private List<ObjectifHistorique> _historiqueObjectifs = new();

    public GlobalIncomeExpenseHistogramDrawable GlobalHistogramDrawable { get; } = new();
    public MonthlyCategoryHistogramDrawable HistogramDrawable { get; } = new();
    public ObservableCollection<CategoryOption> CategoriesDisponibles { get; } = new();
    public ObservableCollection<Depense> TransactionsFantomesAnnee { get; } = new();
    public ObservableCollection<MonthStatRow> DetailsMensuelsCategorie { get; } = new();
    public ObservableCollection<CategoryDriftDisplayRow> DerivesAffichees { get; } = new();
    private List<CategoryDriftDisplayRow> _toutesDerivesMois = new();

    [ObservableProperty] private bool _afficherDetailMensuel;

    public string BoutonDetailMensuelTexte => AfficherDetailMensuel
        ? "▲ Masquer le détail mensuel chiffré"
        : "📋 Afficher le détail mensuel chiffré";

    partial void OnAfficherDetailMensuelChanged(bool value) => OnPropertyChanged(nameof(BoutonDetailMensuelTexte));

    [RelayCommand]
    private void ToggleDetailMensuel() => AfficherDetailMensuel = !AfficherDetailMensuel;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("mode", out var modeObj) &&
            string.Equals(modeObj?.ToString(), "derives", StringComparison.OrdinalIgnoreCase))
        {
            ActiveMode = StatsSubViewMode.Drifts;
            return;
        }

        if (query.TryGetValue("categorie", out var catObj) &&
            int.TryParse(catObj?.ToString(), out int catId) &&
            catId >= 0)
        {
            var catEnum = (TypeCategorie)catId;
            var match = CategoriesDisponibles.FirstOrDefault(c => c.Value == catEnum);
            if (match == null)
            {
                RafraichirCategoriesDisponibles();
                match = CategoriesDisponibles.FirstOrDefault(c => c.Value == catEnum);
            }

            if (match != null)
            {
                ActiveMode = StatsSubViewMode.Category;
                SelectedCategory = match;
            }
        }
    }

    public event EventHandler? ChartDataUpdated;

    // --- Navigation entre sous-vues : Global vs Par Catégorie vs Dérives ---
    [ObservableProperty] private StatsSubViewMode _activeMode = StatsSubViewMode.Global;

    public bool IsGlobalMode => ActiveMode == StatsSubViewMode.Global;
    public bool IsCategoryMode => ActiveMode == StatsSubViewMode.Category;
    public bool IsDriftsMode => ActiveMode == StatsSubViewMode.Drifts;
    public bool ShowYearSelector => ActiveMode != StatsSubViewMode.Drifts;

    public Color GlobalTabBackground => IsGlobalMode ? Colors.White : Color.FromArgb("#34495E");
    public Color GlobalTabTextColor => IsGlobalMode ? Color.FromArgb("#2C3E50") : Color.FromArgb("#D5DBDB");
    public Color CategoryTabBackground => IsCategoryMode ? Colors.White : Color.FromArgb("#34495E");
    public Color CategoryTabTextColor => IsCategoryMode ? Color.FromArgb("#2C3E50") : Color.FromArgb("#D5DBDB");
    public Color DriftsTabBackground => IsDriftsMode ? Colors.White : Color.FromArgb("#34495E");
    public Color DriftsTabTextColor => IsDriftsMode ? Color.FromArgb("#2C3E50") : Color.FromArgb("#D5DBDB");

    // --- Sous-vue Dérives (Lot F4) ---
    [ObservableProperty] private DateTime _moisDerives = new(DateTime.Now.Year, DateTime.Now.Month, 1);
    [ObservableProperty] private DriftFilterMode _driftFilter = DriftFilterMode.EnHausse;
    [ObservableProperty] private int _nombreDerivesHausse;
    [ObservableProperty] private int _nombreDerivesToutes;
    [ObservableProperty] private int _nombreDerivesBaisse;
    [ObservableProperty] private int _nombreStreaksBudget;
    [ObservableProperty] private string _surcoutDerivesAffichage = "0 $";

    public string TitreMoisDerives
    {
        get
        {
            string m = MoisDerives.ToString("MMMM yyyy", CultureCa);
            return m.Length > 0 ? char.ToUpper(m[0]) + m[1..] : m;
        }
    }

    public bool HasDerivesAffichees => DerivesAffichees.Count > 0;
    public bool ShowEmptyDerives => !IsBusy && !HasErreur && DerivesAffichees.Count == 0;

    public string FilterHausseLabel => $"En hausse ({NombreDerivesHausse})";
    public string FilterToutesLabel => $"Toutes ({NombreDerivesToutes})";
    public string FilterBaisseLabel => $"En baisse ({NombreDerivesBaisse})";

    public Color FilterHausseBg => DriftFilter == DriftFilterMode.EnHausse ? Color.FromArgb("#DC2626") : Color.FromArgb("#F1F5F9");
    public Color FilterHausseFg => DriftFilter == DriftFilterMode.EnHausse ? Colors.White : Color.FromArgb("#475569");
    public Color FilterToutesBg => DriftFilter == DriftFilterMode.Toutes ? Color.FromArgb("#1E293B") : Color.FromArgb("#F1F5F9");
    public Color FilterToutesFg => DriftFilter == DriftFilterMode.Toutes ? Colors.White : Color.FromArgb("#475569");
    public Color FilterBaisseBg => DriftFilter == DriftFilterMode.EnBaisse ? Color.FromArgb("#059669") : Color.FromArgb("#F1F5F9");
    public Color FilterBaisseFg => DriftFilter == DriftFilterMode.EnBaisse ? Colors.White : Color.FromArgb("#475569");

    // --- Filtres partagés ---
    [ObservableProperty] private int _anneeSelectionnee;
    [ObservableProperty] private CategoryOption? _selectedCategory;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _messageErreur = string.Empty;

    // --- KPIs Vue Globale (Dépenses & Revenus) ---
    [ObservableProperty] private string _titreGraphiqueGlobal = string.Empty;
    [ObservableProperty] private decimal _globalBudgetMensuel;
    [ObservableProperty] private decimal _globalMoyenneDepenses;
    [ObservableProperty] private decimal _globalMoyenneRevenus;
    [ObservableProperty] private string _globalMoyenneRevenusAffichage = "0,00 $";
    [ObservableProperty] private string _globalTotalRevenusSousTitre = "Total : 0,00 $";
    [ObservableProperty] private string _globalMoyenneDepensesAffichage = "0,00 $";
    [ObservableProperty] private string _globalTotalDepensesSousTitre = "Total : 0,00 $";
    [ObservableProperty] private string _globalBudgetAffichage = "Non défini";
    [ObservableProperty] private string _globalBudgetEcartSousTitre = "Aucun plafond configuré";
    [ObservableProperty] private Color _globalBudgetEcartCouleur = Color.FromArgb("#7F8C8D");
    [ObservableProperty] private string _globalEpargneMoyenneAffichage = "0,00 $";
    [ObservableProperty] private string _globalTauxEpargneSousTitre = "Revenus − Dépenses";
    [ObservableProperty] private Color _globalEpargneCouleur = Color.FromArgb("#27AE60");

    public bool HasGlobalBudget => GlobalBudgetMensuel > 0m;

    // --- Transactions fantômes de l'année ---
    [ObservableProperty] private int _nombreFantomesAnnee;
    [ObservableProperty] private string _fantomesResumeTexte = string.Empty;

    public bool HasFantomesAnnee => NombreFantomesAnnee > 0;
    public bool HasNoFantomesAnnee => NombreFantomesAnnee == 0;

    // --- KPIs Vue Par Catégorie ---
    [ObservableProperty] private decimal _budgetMensuel;
    [ObservableProperty] private decimal _moyenneMensuelle;
    [ObservableProperty] private decimal _totalAnnuel;
    [ObservableProperty] private int _moisEcoules;
    [ObservableProperty] private int _nombreMoisDepasses;

    [ObservableProperty] private string _titreGraphique = string.Empty;
    [ObservableProperty] private string _budgetAffichage = "Non défini";
    [ObservableProperty] private string _moyenneAffichage = "0,00 $";
    [ObservableProperty] private string _moyenneSousTitre = "Moyenne mensuelle";
    [ObservableProperty] private string _totalAnnuelAffichage = "0,00 $";
    [ObservableProperty] private string _ecartAffichage = "—";
    [ObservableProperty] private Color _ecartCouleur = Color.FromArgb("#7F8C8D");
    [ObservableProperty] private string _depassementBadgeTexte = string.Empty;

    public bool HasBudget => BudgetMensuel > 0m;
    public bool HasNoBudget => !HasBudget;
    public bool HasErreur => !string.IsNullOrWhiteSpace(MessageErreur);
    public bool HasDepassementBadge => HasBudget && !string.IsNullOrWhiteSpace(DepassementBadgeTexte);

    public CategoryStatsViewModel(DepenseService service)
    {
        _service = service;
        _anneeSelectionnee = DateTime.Now.Year;

        RafraichirCategoriesDisponibles();
    }

    private void RafraichirCategoriesDisponibles()
    {
        var previousValue = SelectedCategory?.Value;
        CategoriesDisponibles.Clear();
        foreach (var cat in CategoryHelper.GetAllCategories().Where(c => c != TypeCategorie.Salaire))
        {
            CategoriesDisponibles.Add(new CategoryOption(cat));
        }

        SelectedCategory = CategoriesDisponibles.FirstOrDefault(c => previousValue.HasValue && c.Value == previousValue.Value)
                           ?? CategoriesDisponibles.FirstOrDefault(c => c.Value == TypeCategorie.Alimentation)
                           ?? CategoriesDisponibles.FirstOrDefault();
    }

    partial void OnActiveModeChanged(StatsSubViewMode value)
    {
        OnPropertyChanged(nameof(IsGlobalMode));
        OnPropertyChanged(nameof(IsCategoryMode));
        OnPropertyChanged(nameof(IsDriftsMode));
        OnPropertyChanged(nameof(ShowYearSelector));
        OnPropertyChanged(nameof(GlobalTabBackground));
        OnPropertyChanged(nameof(GlobalTabTextColor));
        OnPropertyChanged(nameof(CategoryTabBackground));
        OnPropertyChanged(nameof(CategoryTabTextColor));
        OnPropertyChanged(nameof(DriftsTabBackground));
        OnPropertyChanged(nameof(DriftsTabTextColor));
        ChartDataUpdated?.Invoke(this, EventArgs.Empty);
    }

    partial void OnMoisDerivesChanged(DateTime value)
    {
        OnPropertyChanged(nameof(TitreMoisDerives));
        RecalculerDerives();
    }

    partial void OnDriftFilterChanged(DriftFilterMode value)
    {
        OnPropertyChanged(nameof(FilterHausseBg));
        OnPropertyChanged(nameof(FilterHausseFg));
        OnPropertyChanged(nameof(FilterToutesBg));
        OnPropertyChanged(nameof(FilterToutesFg));
        OnPropertyChanged(nameof(FilterBaisseBg));
        OnPropertyChanged(nameof(FilterBaisseFg));
        AppliquerFiltreDerives();
    }

    partial void OnNombreDerivesHausseChanged(int value) => OnPropertyChanged(nameof(FilterHausseLabel));
    partial void OnNombreDerivesToutesChanged(int value) => OnPropertyChanged(nameof(FilterToutesLabel));
    partial void OnNombreDerivesBaisseChanged(int value) => OnPropertyChanged(nameof(FilterBaisseLabel));
    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(ShowEmptyDerives));

    partial void OnGlobalBudgetMensuelChanged(decimal value)
    {
        OnPropertyChanged(nameof(HasGlobalBudget));
    }

    partial void OnNombreFantomesAnneeChanged(int value)
    {
        OnPropertyChanged(nameof(HasFantomesAnnee));
        OnPropertyChanged(nameof(HasNoFantomesAnnee));
    }

    partial void OnBudgetMensuelChanged(decimal value)
    {
        OnPropertyChanged(nameof(HasBudget));
        OnPropertyChanged(nameof(HasNoBudget));
        OnPropertyChanged(nameof(HasDepassementBadge));
    }

    partial void OnMessageErreurChanged(string value)
    {
        OnPropertyChanged(nameof(HasErreur));
        OnPropertyChanged(nameof(ShowEmptyDerives));
    }

    partial void OnDepassementBadgeTexteChanged(string value)
    {
        OnPropertyChanged(nameof(HasDepassementBadge));
    }

    partial void OnSelectedCategoryChanged(CategoryOption? value)
    {
        RecalculerParCategorie();
    }

    partial void OnAnneeSelectionneeChanged(int value)
    {
        RecalculerTout();
    }

    [RelayCommand]
    private void SelectGlobalMode() => ActiveMode = StatsSubViewMode.Global;

    [RelayCommand]
    private void SelectCategoryMode() => ActiveMode = StatsSubViewMode.Category;

    [RelayCommand]
    private void SelectDriftsMode() => ActiveMode = StatsSubViewMode.Drifts;

    [RelayCommand]
    private void ChangerMoisDerives(int delta) => MoisDerives = MoisDerives.AddMonths(delta);

    [RelayCommand]
    private void FilterDerivesHausse() => DriftFilter = DriftFilterMode.EnHausse;

    [RelayCommand]
    private void FilterDerivesToutes() => DriftFilter = DriftFilterMode.Toutes;

    [RelayCommand]
    private void FilterDerivesBaisse() => DriftFilter = DriftFilterMode.EnBaisse;

    [RelayCommand]
    private void InspecterCategorieDerive(CategoryDriftDisplayRow? row)
    {
        if (row == null) return;
        var match = CategoriesDisponibles.FirstOrDefault(c => c.Value == row.Categorie);
        if (match != null)
        {
            AnneeSelectionnee = MoisDerives.Year;
            SelectedCategory = match;
            ActiveMode = StatsSubViewMode.Category;
        }
    }

    [RelayCommand]
    public async Task ChargerDonnees()
    {
        if (IsBusy) return;
        IsBusy = true;
        MessageErreur = string.Empty;

        try
        {
            var catTask = _service.GetCategoriesAsync();
            var depensesTask = _service.GetDepensesAsync();
            var histTask = _service.GetBudgetHistoriqueAsync();

            await Task.WhenAll(catTask, depensesTask, histTask);

            RafraichirCategoriesDisponibles();
            _toutesDepenses = depensesTask.Result ?? new List<Depense>();
            _historiqueObjectifs = histTask.Result ?? new List<ObjectifHistorique>();

            RecalculerTout();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Erreur CategoryStatsViewModel.ChargerDonnees : {ex.Message}");
            MessageErreur = "Impossible de charger les données depuis le serveur.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void ChangerAnnee(int increment)
    {
        AnneeSelectionnee += increment;
    }

    [RelayCommand]
    private async Task ReintegrerTransaction(Depense depense)
    {
        if (depense == null) return;

        bool ok = await _service.SetEstFantomeAsync(depense.Id, false);
        if (ok)
        {
            depense.Est_Fantome = false;
            RecalculerTout();
        }
        else if (Shell.Current != null)
        {
            await Shell.Current.DisplayAlert(
                "Erreur",
                "Impossible de réintégrer cette transaction (vérifiez que budget-api est bien déployée).",
                "OK");
        }
    }

    private int GetMoisPourMoyenne()
    {
        var now = DateTime.Now;
        return AnneeSelectionnee == now.Year
            ? Math.Clamp(now.Month, 1, 12)
            : 12;
    }

    public void RecalculerTout()
    {
        RecalculerFantomesAnnee();
        RecalculerGlobal();
        RecalculerParCategorie();
        RecalculerDerives();
    }

    private void RecalculerDerives()
    {
        var items = ForecastAndAlertHelper.ComputeCategoryDrifts(
            _toutesDepenses,
            _historiqueObjectifs,
            MoisDerives.Year,
            MoisDerives.Month);

        _toutesDerivesMois = items.Select(i => new CategoryDriftDisplayRow(i)).ToList();

        var enHausse = _toutesDerivesMois
            .Where(d => d.Tendance is TendanceCategorie.ForteHausse or TendanceCategorie.Hausse)
            .ToList();

        NombreDerivesToutes = _toutesDerivesMois.Count;
        NombreDerivesHausse = enHausse.Count;
        NombreDerivesBaisse = _toutesDerivesMois.Count(d => d.Tendance == TendanceCategorie.Baisse);
        NombreStreaksBudget = _toutesDerivesMois.Count(d => d.MoisConsecutifsAuDessusBudget >= 2);

        decimal surcout = enHausse.Where(d => d.DeltaVsMoyenne > 0m).Sum(d => d.DeltaVsMoyenne);
        SurcoutDerivesAffichage = surcout > 0m
            ? $"+{surcout.ToString("C0", CultureCa)}"
            : "0 $";

        AppliquerFiltreDerives();
    }

    private void AppliquerFiltreDerives()
    {
        IEnumerable<CategoryDriftDisplayRow> filtered = DriftFilter switch
        {
            DriftFilterMode.EnHausse => _toutesDerivesMois.Where(d => d.Tendance is TendanceCategorie.ForteHausse or TendanceCategorie.Hausse),
            DriftFilterMode.EnBaisse => _toutesDerivesMois.Where(d => d.Tendance == TendanceCategorie.Baisse),
            _ => _toutesDerivesMois
        };

        DerivesAffichees.Clear();
        foreach (var row in filtered)
            DerivesAffichees.Add(row);

        OnPropertyChanged(nameof(HasDerivesAffichees));
        OnPropertyChanged(nameof(ShowEmptyDerives));
    }

    private void RecalculerFantomesAnnee()
    {
        var fantomes = _toutesDepenses
            .Where(d => d.Est_Fantome && d.Date_Depense.Year == AnneeSelectionnee)
            .OrderByDescending(d => d.Date_Depense)
            .ToList();

        TransactionsFantomesAnnee.Clear();
        foreach (var f in fantomes)
            TransactionsFantomesAnnee.Add(f);

        NombreFantomesAnnee = fantomes.Count;
        FantomesResumeTexte = fantomes.Count == 0
            ? $"Aucune transaction fantôme en {AnneeSelectionnee}"
            : $"{fantomes.Count} transaction(s) fantôme(s) exclue(s) en {AnneeSelectionnee}";
    }

    private void RecalculerGlobal()
    {
        var now = DateTime.Now;
        int moisPourMoyenne = GetMoisPourMoyenne();
        int moisEcoulesVisuel = AnneeSelectionnee > now.Year ? 0 : moisPourMoyenne;

        var revenusMensuels = new decimal[12];
        var depensesMensuelles = new decimal[12];

        var txAnnee = _toutesDepenses
            .Where(d => !d.Est_Fantome && d.Date_Depense.Year == AnneeSelectionnee)
            .ToList();

        for (int mois = 1; mois <= 12; mois++)
        {
            var txMois = txAnnee.Where(d => d.Date_Depense.Month == mois);
            revenusMensuels[mois - 1] = txMois.Where(d => d.Est_Revenu).Sum(d => d.Montant);
            depensesMensuelles[mois - 1] = txMois.Where(d => !d.Est_Revenu).Sum(d => d.Montant);
        }

        // Budget global exact pour chacun des 12 mois (tient compte des changements en cours d'année)
        var budgetsGlobauxMensuels = BudgetHistoryHelper.GetBudgetGlobalAnneeParMois(_historiqueObjectifs, AnneeSelectionnee);

        decimal totalRevenus = revenusMensuels.Sum();
        decimal totalDepenses = depensesMensuelles.Sum();

        decimal sumRevEcoules = 0m;
        decimal sumDepEcoules = 0m;
        decimal sumBudgEcoules = 0m;
        for (int i = 0; i < moisPourMoyenne; i++)
        {
            sumRevEcoules += revenusMensuels[i];
            sumDepEcoules += depensesMensuelles[i];
            sumBudgEcoules += budgetsGlobauxMensuels[i];
        }

        decimal moyRev = moisPourMoyenne > 0 ? sumRevEcoules / moisPourMoyenne : 0m;
        decimal moyDep = moisPourMoyenne > 0 ? sumDepEcoules / moisPourMoyenne : 0m;
        decimal moyBudgetGlobal = moisPourMoyenne > 0 ? sumBudgEcoules / moisPourMoyenne : 0m;
        decimal maxBudgetGlobal = budgetsGlobauxMensuels.Max();

        decimal epargneMoyenne = moyRev - moyDep;

        GlobalBudgetMensuel = maxBudgetGlobal;
        GlobalMoyenneRevenus = moyRev;
        GlobalMoyenneDepenses = moyDep;

        string periodeLibelle = moisPourMoyenne == 12
            ? "12 mois"
            : $"{moisPourMoyenne} mois écoulés";

        TitreGraphiqueGlobal = $"Revenus vs Dépenses — {AnneeSelectionnee} ({periodeLibelle})";
        GlobalMoyenneRevenusAffichage = $"{moyRev.ToString("C2", CultureCa)} / mois";
        GlobalTotalRevenusSousTitre = $"Total annuel : {totalRevenus.ToString("C2", CultureCa)}";

        GlobalMoyenneDepensesAffichage = $"{moyDep.ToString("C2", CultureCa)} / mois";
        GlobalTotalDepensesSousTitre = $"Total annuel : {totalDepenses.ToString("C2", CultureCa)}";

        if (moyBudgetGlobal > 0m)
        {
            GlobalBudgetAffichage = $"{moyBudgetGlobal.ToString("C2", CultureCa)} / mois";
            decimal ecart = moyDep - moyBudgetGlobal;
            GlobalBudgetEcartSousTitre = ecart <= 0m
                ? $"-{Math.Abs(ecart).ToString("C2", CultureCa)} sous le budget"
                : $"+{ecart.ToString("C2", CultureCa)} au-dessus du budget";
            GlobalBudgetEcartCouleur = ecart <= 0m
                ? Color.FromArgb("#27AE60")
                : Color.FromArgb("#E74C3C");
        }
        else
        {
            GlobalBudgetAffichage = "Non défini";
            GlobalBudgetEcartSousTitre = "Définissez vos plafonds dans Budgets";
            GlobalBudgetEcartCouleur = Color.FromArgb("#7F8C8D");
        }

        GlobalEpargneMoyenneAffichage = epargneMoyenne >= 0m
            ? $"+{epargneMoyenne.ToString("C2", CultureCa)} / mois"
            : $"-{Math.Abs(epargneMoyenne).ToString("C2", CultureCa)} / mois";
        GlobalEpargneCouleur = epargneMoyenne >= 0m
            ? Color.FromArgb("#27AE60")
            : Color.FromArgb("#E74C3C");

        if (moyRev > 0m)
        {
            decimal taux = (epargneMoyenne / moyRev) * 100m;
            GlobalTauxEpargneSousTitre = $"Taux d'épargne : {taux:F1} %";
        }
        else
        {
            GlobalTauxEpargneSousTitre = "Revenus − Dépenses";
        }

        GlobalHistogramDrawable.RevenusMensuels = revenusMensuels;
        GlobalHistogramDrawable.DepensesMensuelles = depensesMensuelles;
        GlobalHistogramDrawable.BudgetsGlobauxMensuels = budgetsGlobauxMensuels;
        GlobalHistogramDrawable.MoyenneDepensesMensuelle = moyDep;
        GlobalHistogramDrawable.MoyenneRevenusMensuelle = moyRev;
        GlobalHistogramDrawable.MoisEcoules = moisEcoulesVisuel;

        ChartDataUpdated?.Invoke(this, EventArgs.Empty);
    }

    public void RecalculerParCategorie()
    {
        if (SelectedCategory == null) return;

        var categorie = SelectedCategory.Value;
        var now = DateTime.Now;
        int moisPourMoyenne = GetMoisPourMoyenne();
        MoisEcoules = AnneeSelectionnee > now.Year ? 0 : moisPourMoyenne;

        var montants = new decimal[12];
        var depensesAnnee = _toutesDepenses
            .Where(d => !d.Est_Fantome && d.Categorie == categorie && d.Date_Depense.Year == AnneeSelectionnee)
            .ToList();

        for (int mois = 1; mois <= 12; mois++)
        {
            decimal net = depensesAnnee
                .Where(d => d.Date_Depense.Month == mois)
                .Sum(d => d.Est_Revenu ? -d.Montant : d.Montant);

            montants[mois - 1] = Math.Max(0m, net);
        }

        // Tableau des 12 budgets mensuels exacts de la catégorie sur cette année
        var budgetsMensuels = BudgetHistoryHelper.GetBudgetsAnneeParMois(_historiqueObjectifs, categorie, AnneeSelectionnee);

        decimal totalAnnee = montants.Sum();
        decimal sommeMoisEcoules = 0m;
        decimal sommeBudgetEcoules = 0m;
        int nbDepasses = 0;

        for (int i = 0; i < moisPourMoyenne; i++)
        {
            sommeMoisEcoules += montants[i];
            sommeBudgetEcoules += budgetsMensuels[i];
            if (budgetsMensuels[i] > 0m && montants[i] > budgetsMensuels[i])
                nbDepasses++;
        }

        decimal moyenne = moisPourMoyenne > 0 ? sommeMoisEcoules / moisPourMoyenne : 0m;
        decimal budgetMoyenEcoule = moisPourMoyenne > 0 ? sommeBudgetEcoules / moisPourMoyenne : 0m;
        decimal maxBudgetAnnee = budgetsMensuels.Max();

        BudgetMensuel = maxBudgetAnnee;
        MoyenneMensuelle = moyenne;
        TotalAnnuel = totalAnnee;
        NombreMoisDepasses = nbDepasses;

        TitreGraphique = $"{SelectedCategory.DisplayName} — {AnneeSelectionnee}";

        if (maxBudgetAnnee > 0m)
        {
            decimal minBudgetEcoule = budgetsMensuels.Take(moisPourMoyenne).Min();
            decimal maxBudgetEcoule = budgetsMensuels.Take(moisPourMoyenne).Max();

            // Si le budget a évolué en cours d'année, montrer la fourchette ou la moyenne
            BudgetAffichage = minBudgetEcoule != maxBudgetEcoule
                ? $"{minBudgetEcoule.ToString("C0", CultureCa)} → {maxBudgetEcoule.ToString("C0", CultureCa)}"
                : budgetMoyenEcoule.ToString("C2", CultureCa);
        }
        else
        {
            BudgetAffichage = "Non défini";
        }

        MoyenneAffichage = moyenne.ToString("C2", CultureCa);
        MoyenneSousTitre = moisPourMoyenne == 12
            ? "Moyenne / mois (12 mois)"
            : $"Moyenne / mois ({moisPourMoyenne} mois écoulés)";
        TotalAnnuelAffichage = totalAnnee.ToString("C2", CultureCa);

        if (budgetMoyenEcoule > 0m)
        {
            decimal ecart = moyenne - budgetMoyenEcoule;
            EcartAffichage = ecart <= 0m
                ? $"-{Math.Abs(ecart).ToString("C2", CultureCa)} / mois"
                : $"+{ecart.ToString("C2", CultureCa)} / mois";
            EcartCouleur = ecart <= 0m
                ? Color.FromArgb("#27AE60")
                : Color.FromArgb("#E74C3C");
            DepassementBadgeTexte = nbDepasses == 0
                ? "Aucun dépassement cette année"
                : $"{nbDepasses} mois au-dessus du budget";
        }
        else
        {
            EcartAffichage = "—";
            EcartCouleur = Color.FromArgb("#7F8C8D");
            DepassementBadgeTexte = string.Empty;
        }

        HistogramDrawable.MontantsMensuels = montants;
        HistogramDrawable.BudgetsMensuels = budgetsMensuels;
        HistogramDrawable.MoyenneMensuelle = moyenne;
        HistogramDrawable.MoisEcoules = MoisEcoules;

        // Remplir le tableau détaillé des 12 mois
        DetailsMensuelsCategorie.Clear();
        for (int m = 1; m <= 12; m++)
        {
            string nomMois = CultureCa.DateTimeFormat.GetMonthName(m);
            nomMois = nomMois.Length > 0 ? char.ToUpper(nomMois[0]) + nomMois.Substring(1) : $"Mois {m}";

            decimal dep = montants[m - 1];
            decimal budg = budgetsMensuels[m - 1];
            decimal ecartMois = budg > 0m ? (budg - dep) : 0m;

            DetailsMensuelsCategorie.Add(new MonthStatRow
            {
                NomMois = nomMois,
                BudgetTexte = budg > 0m ? budg.ToString("C2", CultureCa) : "—",
                DepenseTexte = dep.ToString("C2", CultureCa),
                EcartTexte = budg > 0m
                    ? (ecartMois >= 0m ? $"+{ecartMois.ToString("C2", CultureCa)}" : ecartMois.ToString("C2", CultureCa))
                    : "—",
                EcartCouleur = budg <= 0m
                    ? Color.FromArgb("#94A3B8")
                    : (ecartMois >= 0m ? Color.FromArgb("#059669") : Color.FromArgb("#DC2626")),
                EstFutur = m > MoisEcoules
            });
        }

        ChartDataUpdated?.Invoke(this, EventArgs.Empty);
    }
}

public class MonthStatRow
{
    public string NomMois { get; set; } = string.Empty;
    public string BudgetTexte { get; set; } = string.Empty;
    public string DepenseTexte { get; set; } = string.Empty;
    public string EcartTexte { get; set; } = string.Empty;
    public Color EcartCouleur { get; set; } = Color.FromArgb("#475569");
    public bool EstFutur { get; set; }
    public double Opacite => EstFutur ? 0.48 : 1.0;
}
