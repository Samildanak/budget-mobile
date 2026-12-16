using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using Budget.Mobile.Services;
using Budget.Mobile.ViewModels.Import;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.Graphics;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Budget.Mobile.ViewModels
{
    public enum PeriodeFiltre
    {
        CeMois,
        TroisMois,
        CetteAnnee,
        Tout
    }

    public partial class TransactionsViewModel : ObservableObject, IQueryAttributable
    {
        private readonly DepenseService _service;
        private static readonly CultureInfo CultureCa = new("fr-CA");
        private List<Depense> _listeComplete = new();
        private bool _isResetting;
        private Depense? _depenseEnEdition;
        private Depense? _depenseASplit;

        public ObservableCollection<Depense> TransactionsAffichees { get; } = new();
        public ObservableCollection<CategoryOption> CategoriesOptions { get; } = new();
        public ObservableCollection<SplitPartRow> SplitParts { get; } = new();

        // --- MODALE FRACTIONNEMENT (SPLIT) ---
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

        // --- FILTRES ---
        [ObservableProperty] private string _texteRecherche = string.Empty;
        [ObservableProperty] private CategoryOption? _categorieFiltreOption;
        [ObservableProperty] private PeriodeFiltre _periodeSelectionnee = PeriodeFiltre.CetteAnnee;
        [ObservableProperty] private int? _filtreAnneeSpecifique;
        [ObservableProperty] private int? _filtreMoisSpecifique;
        [ObservableProperty] private bool _afficherRevenus = true;
        [ObservableProperty] private bool _afficherDepenses = true;
        [ObservableProperty] private bool _afficherFantomes = true;
        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private string _messageErreur = string.Empty;
        [ObservableProperty] private bool _isOfflineCache;
        [ObservableProperty] private string _offlineNoticeText = string.Empty;

        // --- TOTAUX FILTRÉS ---
        [ObservableProperty] private int _nombreFiltre;
        [ObservableProperty] private decimal _totalEntreesFiltre;
        [ObservableProperty] private decimal _totalSortiesFiltre;
        [ObservableProperty] private decimal _soldeFiltre;

        public Color SoldeFiltreCouleur => SoldeFiltre >= 0m ? Color.FromArgb("#059669") : Color.FromArgb("#DC2626");
        public string ResumeNombreTexte => NombreFiltre == 1 ? "1 transaction" : $"{NombreFiltre} transactions";

        // --- ÉTATS VISUELS DES BOUTONS DE PÉRIODE ---
        public Color CeMoisBg => PeriodeSelectionnee == PeriodeFiltre.CeMois ? Color.FromArgb("#1E293B") : Color.FromArgb("#F1F5F9");
        public Color CeMoisFg => PeriodeSelectionnee == PeriodeFiltre.CeMois ? Colors.White : Color.FromArgb("#475569");
        public Color TroisMoisBg => PeriodeSelectionnee == PeriodeFiltre.TroisMois ? Color.FromArgb("#1E293B") : Color.FromArgb("#F1F5F9");
        public Color TroisMoisFg => PeriodeSelectionnee == PeriodeFiltre.TroisMois ? Colors.White : Color.FromArgb("#475569");
        public Color CetteAnneeBg => PeriodeSelectionnee == PeriodeFiltre.CetteAnnee ? Color.FromArgb("#1E293B") : Color.FromArgb("#F1F5F9");
        public Color CetteAnneeFg => PeriodeSelectionnee == PeriodeFiltre.CetteAnnee ? Colors.White : Color.FromArgb("#475569");
        public Color ToutBg => PeriodeSelectionnee == PeriodeFiltre.Tout ? Color.FromArgb("#1E293B") : Color.FromArgb("#F1F5F9");
        public Color ToutFg => PeriodeSelectionnee == PeriodeFiltre.Tout ? Colors.White : Color.FromArgb("#475569");

        // --- PANNEAU D'ÉDITION INLINE ---
        [ObservableProperty] private bool _isEditing;
        [ObservableProperty] private string _editDescription = string.Empty;
        [ObservableProperty] private string _editMontantTexte = string.Empty;
        [ObservableProperty] private DateTime _editDate = DateTime.Now;
        [ObservableProperty] private CategoryOption? _editCategorieOption;
        [ObservableProperty] private bool _editEstRevenu;
        [ObservableProperty] private bool _editEstFantome;
        [ObservableProperty] private string _editErreur = string.Empty;

        public bool HasEditErreur => !string.IsNullOrWhiteSpace(EditErreur);
        public Color EditDepenseBg => !EditEstRevenu ? Color.FromArgb("#EF4444") : Color.FromArgb("#F1F5F9");
        public Color EditDepenseFg => !EditEstRevenu ? Colors.White : Color.FromArgb("#475569");
        public Color EditRevenuBg => EditEstRevenu ? Color.FromArgb("#10B981") : Color.FromArgb("#F1F5F9");
        public Color EditRevenuFg => EditEstRevenu ? Colors.White : Color.FromArgb("#475569");

        public bool HasFiltreMoisSpecifique => FiltreAnneeSpecifique.HasValue && FiltreMoisSpecifique.HasValue;
        public string FiltreMoisSpecifiqueLabel
        {
            get
            {
                if (!HasFiltreMoisSpecifique) return string.Empty;
                var d = new DateTime(FiltreAnneeSpecifique!.Value, FiltreMoisSpecifique!.Value, 1);
                var label = d.ToString("MMMM yyyy", CultureCa);
                return label.Length > 0 ? $"📅 Filtre actif : {char.ToUpper(label[0]) + label.Substring(1)}" : string.Empty;
            }
        }

        public bool HasErreur => !string.IsNullOrWhiteSpace(MessageErreur);
        public bool ShowEmptyState => !IsBusy && !HasErreur && TransactionsAffichees.Count == 0;
        public bool IsCategorieFiltreVide => CategorieFiltreOption == null;

        public TransactionsViewModel(DepenseService service)
        {
            _service = service;
            RafraichirCategoriesOptions();
        }

        private void RafraichirCategoriesOptions()
        {
            var prevFiltre = CategorieFiltreOption?.Value;
            CategoriesOptions.Clear();
            foreach (var cat in CategoryHelper.GetAllCategories())
                CategoriesOptions.Add(new CategoryOption(cat));

            if (prevFiltre.HasValue)
                CategorieFiltreOption = CategoriesOptions.FirstOrDefault(c => c.Value == prevFiltre.Value);
        }

        partial void OnSplitResteARepartirChanged(decimal value)
        {
            OnPropertyChanged(nameof(SplitResteTexte));
            OnPropertyChanged(nameof(SplitResteCouleur));
        }

        partial void OnSplitErreurChanged(string value) => OnPropertyChanged(nameof(HasSplitErreur));

        partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(ShowEmptyState));
        partial void OnSoldeFiltreChanged(decimal value) => OnPropertyChanged(nameof(SoldeFiltreCouleur));
        partial void OnNombreFiltreChanged(int value) => OnPropertyChanged(nameof(ResumeNombreTexte));
        partial void OnEditErreurChanged(string value) => OnPropertyChanged(nameof(HasEditErreur));

        partial void OnEditEstRevenuChanged(bool value)
        {
            OnPropertyChanged(nameof(EditDepenseBg));
            OnPropertyChanged(nameof(EditDepenseFg));
            OnPropertyChanged(nameof(EditRevenuBg));
            OnPropertyChanged(nameof(EditRevenuFg));
        }

        partial void OnMessageErreurChanged(string value)
        {
            OnPropertyChanged(nameof(HasErreur));
            OnPropertyChanged(nameof(ShowEmptyState));
        }

        partial void OnTexteRechercheChanged(string value)
        {
            if (!_isResetting) Filtrer();
        }

        partial void OnCategorieFiltreOptionChanged(CategoryOption? value)
        {
            OnPropertyChanged(nameof(IsCategorieFiltreVide));
            if (!_isResetting) Filtrer();
        }

        partial void OnPeriodeSelectionneeChanged(PeriodeFiltre value)
        {
            OnPropertyChanged(nameof(CeMoisBg));
            OnPropertyChanged(nameof(CeMoisFg));
            OnPropertyChanged(nameof(TroisMoisBg));
            OnPropertyChanged(nameof(TroisMoisFg));
            OnPropertyChanged(nameof(CetteAnneeBg));
            OnPropertyChanged(nameof(CetteAnneeFg));
            OnPropertyChanged(nameof(ToutBg));
            OnPropertyChanged(nameof(ToutFg));
            if (!_isResetting) Filtrer();
        }

        partial void OnAfficherRevenusChanged(bool value)
        {
            if (!_isResetting) Filtrer();
        }

        partial void OnAfficherDepensesChanged(bool value)
        {
            if (!_isResetting) Filtrer();
        }

        partial void OnAfficherFantomesChanged(bool value)
        {
            if (!_isResetting) Filtrer();
        }

        partial void OnFiltreAnneeSpecifiqueChanged(int? value)
        {
            OnPropertyChanged(nameof(HasFiltreMoisSpecifique));
            OnPropertyChanged(nameof(FiltreMoisSpecifiqueLabel));
        }

        partial void OnFiltreMoisSpecifiqueChanged(int? value)
        {
            OnPropertyChanged(nameof(HasFiltreMoisSpecifique));
            OnPropertyChanged(nameof(FiltreMoisSpecifiqueLabel));
        }

        public void ApplyQueryAttributes(IDictionary<string, object> query)
        {
            if (query.TryGetValue("annee", out var aObj) &&
                query.TryGetValue("mois", out var mObj) &&
                int.TryParse(aObj?.ToString(), out int annee) &&
                int.TryParse(mObj?.ToString(), out int mois) &&
                mois is >= 1 and <= 12)
            {
                FiltreAnneeSpecifique = annee;
                FiltreMoisSpecifique = mois;
                Filtrer();
            }
        }

        [RelayCommand]
        private void EffacerFiltreMoisSpecifique()
        {
            FiltreAnneeSpecifique = null;
            FiltreMoisSpecifique = null;
            Filtrer();
        }

        [RelayCommand] private void ChoisirPeriodeCeMois() { FiltreAnneeSpecifique = null; FiltreMoisSpecifique = null; PeriodeSelectionnee = PeriodeFiltre.CeMois; }
        [RelayCommand] private void ChoisirPeriodeTroisMois() { FiltreAnneeSpecifique = null; FiltreMoisSpecifique = null; PeriodeSelectionnee = PeriodeFiltre.TroisMois; }
        [RelayCommand] private void ChoisirPeriodeCetteAnnee() { FiltreAnneeSpecifique = null; FiltreMoisSpecifique = null; PeriodeSelectionnee = PeriodeFiltre.CetteAnnee; }
        [RelayCommand] private void ChoisirPeriodeTout() { FiltreAnneeSpecifique = null; FiltreMoisSpecifique = null; PeriodeSelectionnee = PeriodeFiltre.Tout; }

        [RelayCommand] private void SetEditDepense() => EditEstRevenu = false;
        [RelayCommand] private void SetEditRevenu() => EditEstRevenu = true;

        [RelayCommand]
        public async Task ChargerDonnees()
        {
            if (IsBusy) return;
            IsBusy = true;
            MessageErreur = string.Empty;

            try
            {
                var catTask = _service.GetCategoriesAsync();
                var dataTask = _service.GetDepensesAsync();
                await Task.WhenAll(catTask, dataTask);

                RafraichirCategoriesOptions();
                var data = dataTask.Result;
                if (!string.IsNullOrWhiteSpace(_service.LastError))
                {
                    MessageErreur = _service.LastError;
                }
                IsOfflineCache = _service.IsUsingOfflineCache;
                OfflineNoticeText = _service.OfflineBannerMessage;
                _listeComplete = data.OrderByDescending(d => d.Date_Depense).ThenByDescending(d => d.Id).ToList();
                Filtrer();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur TransactionsViewModel.ChargerDonnees : {ex.Message}");
                MessageErreur = "Impossible de charger l'historique.";
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task ExporterCsv()
        {
            if (TransactionsAffichees.Count == 0)
            {
                if (Shell.Current != null)
                    await Shell.Current.DisplayAlert("Export CSV", "Aucune transaction à exporter avec les filtres actuels.", "OK");
                return;
            }

            string csv = CsvExportHelper.BuildTransactionsCsv(TransactionsAffichees);
            string fileName = CsvExportHelper.BuildSuggestedFileName("budget-transactions", DateTime.Now, "csv");

            var (success, path, error) = await FileExportHelper.SaveAndShareTextFileAsync(
                fileName,
                csv,
                "Exporter les transactions (CSV)");

            if (Shell.Current == null) return;

            if (success)
            {
                await Shell.Current.DisplayAlert(
                    "Export CSV réussi",
                    $"{TransactionsAffichees.Count} transaction(s) exportée(s) (format Excel français UTF-8).\n\nFichier : {path}",
                    "OK");
            }
            else
            {
                await Shell.Current.DisplayAlert("Erreur d'export", error ?? "Impossible d'exporter le fichier CSV.", "OK");
            }
        }

        [RelayCommand]
        public void Filtrer()
        {
            var result = _listeComplete.AsEnumerable();
            var now = DateTime.Now;

            // Filtre période (ou mois précis transmis depuis le Calendrier)
            if (HasFiltreMoisSpecifique)
            {
                result = result.Where(d =>
                    d.Date_Depense.Year == FiltreAnneeSpecifique!.Value &&
                    d.Date_Depense.Month == FiltreMoisSpecifique!.Value);
            }
            else
            {
                result = PeriodeSelectionnee switch
                {
                    PeriodeFiltre.CeMois => result.Where(d => d.Date_Depense.Year == now.Year && d.Date_Depense.Month == now.Month),
                    PeriodeFiltre.TroisMois => result.Where(d => d.Date_Depense.Date >= now.Date.AddMonths(-3)),
                    PeriodeFiltre.CetteAnnee => result.Where(d => d.Date_Depense.Year == now.Year),
                    _ => result
                };
            }

            // Filtre catégorie
            if (CategorieFiltreOption != null)
                result = result.Where(d => d.Categorie == CategorieFiltreOption.Value);

            // Filtres type / fantôme
            if (!AfficherRevenus) result = result.Where(d => !d.Est_Revenu);
            if (!AfficherDepenses) result = result.Where(d => d.Est_Revenu);
            if (!AfficherFantomes) result = result.Where(d => !d.Est_Fantome);

            // Filtre texte recherche (description ou nom affiché de catégorie)
            if (!string.IsNullOrWhiteSpace(TexteRecherche))
            {
                string query = DesjardinsPdfParserService.NormalizeAscii(TexteRecherche.Trim());
                result = result.Where(d =>
                    DesjardinsPdfParserService.NormalizeAscii(d.Description ?? string.Empty).Contains(query) ||
                    DesjardinsPdfParserService.NormalizeAscii(CategoryHelper.GetNomAffichage(d.Categorie)).Contains(query));
            }

            var liste = result.ToList();

            TransactionsAffichees.Clear();
            foreach (var item in liste)
                TransactionsAffichees.Add(item);

            // Calcul des totaux filtrés (hors fantômes)
            NombreFiltre = liste.Count;
            var nonFantomes = liste.Where(d => !d.Est_Fantome).ToList();
            TotalEntreesFiltre = nonFantomes.Where(d => d.Est_Revenu).Sum(d => d.Montant);
            TotalSortiesFiltre = nonFantomes.Where(d => !d.Est_Revenu).Sum(d => d.Montant);
            SoldeFiltre = TotalEntreesFiltre - TotalSortiesFiltre;

            OnPropertyChanged(nameof(ShowEmptyState));
        }

        [RelayCommand]
        public void ResetFiltres()
        {
            _isResetting = true;
            try
            {
                TexteRecherche = string.Empty;
                CategorieFiltreOption = null;
                FiltreAnneeSpecifique = null;
                FiltreMoisSpecifique = null;
                PeriodeSelectionnee = PeriodeFiltre.CetteAnnee;
                AfficherRevenus = true;
                AfficherDepenses = true;
                AfficherFantomes = true;
            }
            finally
            {
                _isResetting = false;
            }

            Filtrer();
        }

        [RelayCommand]
        private void OuvrirEdition(Depense depense)
        {
            if (depense == null) return;

            _depenseEnEdition = depense;
            EditDescription = depense.Description ?? string.Empty;
            EditMontantTexte = depense.Montant.ToString("0.##", CultureCa);
            EditDate = depense.Date_Depense;
            EditCategorieOption = CategoriesOptions.FirstOrDefault(c => c.Value == depense.Categorie);
            EditEstRevenu = depense.Est_Revenu;
            EditEstFantome = depense.Est_Fantome;
            EditErreur = string.Empty;
            IsEditing = true;
        }

        [RelayCommand]
        private void FermerEdition()
        {
            IsEditing = false;
            _depenseEnEdition = null;
            EditErreur = string.Empty;
        }

        [RelayCommand]
        private async Task SauvegarderEdition()
        {
            if (_depenseEnEdition == null) return;

            if (string.IsNullOrWhiteSpace(EditDescription))
            {
                EditErreur = "La description est obligatoire.";
                return;
            }

            string montantNormalise = (EditMontantTexte ?? string.Empty).Trim().Replace(" ", "").Replace(",", ".");
            if (!decimal.TryParse(montantNormalise, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal montant) || montant <= 0)
            {
                EditErreur = "Entrez un montant valide supérieur à 0.";
                return;
            }

            if (EditCategorieOption == null)
            {
                EditErreur = "Choisissez une catégorie.";
                return;
            }

            EditErreur = string.Empty;

            var modifiee = new Depense
            {
                Id = _depenseEnEdition.Id,
                Description = EditDescription.Trim(),
                Montant = montant,
                Date_Depense = EditDate,
                Categorie = EditCategorieOption.Value,
                Est_Revenu = EditEstRevenu,
                Est_Fantome = EditEstFantome
            };

            bool ok = await _service.UpdateDepenseAsync(modifiee);
            if (!ok)
            {
                EditErreur = "Impossible d'enregistrer les modifications sur le serveur.";
                return;
            }

            _depenseEnEdition.Description = modifiee.Description;
            _depenseEnEdition.Montant = modifiee.Montant;
            _depenseEnEdition.Date_Depense = modifiee.Date_Depense;
            _depenseEnEdition.Categorie = modifiee.Categorie;
            _depenseEnEdition.Est_Revenu = modifiee.Est_Revenu;
            _depenseEnEdition.Est_Fantome = modifiee.Est_Fantome;

            _listeComplete = _listeComplete.OrderByDescending(d => d.Date_Depense).ThenByDescending(d => d.Id).ToList();
            IsEditing = false;
            _depenseEnEdition = null;
            Filtrer();
        }

        // --- FRACTIONNEMENT (SPLIT) ---

        [RelayCommand]
        private void OuvrirSplit(Depense? depense)
        {
            if (depense == null) return;
            _depenseASplit = depense;
            SplitMontantTotal = depense.Montant;
            SplitSourceTitre = $"{depense.Description} • {depense.Montant:C}";
            SplitErreur = string.Empty;

            var activeOptions = CategoryHelper.GetActiveCategories()
                .Select(c => new CategoryOption(c))
                .ToList();
            if (!activeOptions.Any(o => o.Value == depense.Categorie))
                activeOptions.Insert(0, new CategoryOption(depense.Categorie));

            decimal moitie1 = Math.Round(depense.Montant / 2m, 2);
            decimal moitie2 = Math.Round(depense.Montant - moitie1, 2);

            SplitParts.Clear();
            SplitParts.Add(new SplitPartRow(
                activeOptions,
                RecalculerSplit,
                activeOptions.FirstOrDefault(o => o.Value == depense.Categorie),
                moitie1.ToString("0.00", CultureInfo.CurrentCulture),
                depense.Description));
            SplitParts.Add(new SplitPartRow(
                activeOptions,
                RecalculerSplit,
                activeOptions.FirstOrDefault(o => o.Value != depense.Categorie) ?? activeOptions.FirstOrDefault(),
                moitie2.ToString("0.00", CultureInfo.CurrentCulture),
                depense.Description));

            RecalculerSplit();
            IsSplitting = true;
        }

        [RelayCommand]
        private void AjouterPartSplit()
        {
            if (_depenseASplit == null) return;
            var activeOptions = CategoryHelper.GetActiveCategories()
                .Select(c => new CategoryOption(c))
                .ToList();

            string montantInitial = SplitResteARepartir > 0m
                ? SplitResteARepartir.ToString("0.00", CultureInfo.CurrentCulture)
                : string.Empty;

            SplitParts.Add(new SplitPartRow(
                activeOptions,
                RecalculerSplit,
                activeOptions.FirstOrDefault(),
                montantInitial,
                _depenseASplit.Description));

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
            _depenseASplit = null;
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
        private async Task ConfirmerSplitAsync()
        {
            if (_depenseASplit == null || IsBusy) return;

            var inputs = BuildSplitInputs();
            var validation = SplitHelper.ValidateSplit(SplitMontantTotal, inputs);
            if (!validation.IsValid)
            {
                SplitErreur = validation.ErrorMessage ?? "Répartition invalide.";
                return;
            }

            SplitErreur = string.Empty;
            IsBusy = true;
            try
            {
                bool ok = await _service.SplitDepenseAsync(_depenseASplit.Id, SplitHelper.ToApiParts(inputs));
                if (!ok)
                {
                    SplitErreur = "Erreur serveur lors du fractionnement.";
                    return;
                }

                IsSplitting = false;
                _depenseASplit = null;
                SplitParts.Clear();
                IsBusy = false;
                await ChargerDonnees();
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        private async Task BasculerFantome(Depense depense)
        {
            if (depense == null) return;

            bool nouvelEtat = !depense.Est_Fantome;
            bool success = await _service.SetEstFantomeAsync(depense.Id, nouvelEtat);

            if (success)
            {
                depense.Est_Fantome = nouvelEtat;
                Filtrer();
            }
            else
            {
                await Shell.Current.DisplayAlert(
                    "Erreur",
                    "Impossible de modifier le statut fantôme (vérifiez que budget-api est déployée).",
                    "OK");
            }
        }

        [RelayCommand]
        private async Task Supprimer(Depense depenseASupprimer)
        {
            if (depenseASupprimer == null) return;

            bool confirm = await Shell.Current.DisplayAlert("Confirmation",
                $"Veux-tu vraiment supprimer : {depenseASupprimer.Description} ({depenseASupprimer.Montant:C}) ?",
                "Supprimer", "Annuler");

            if (confirm)
            {
                bool success = await _service.DeleteDepenseAsync(depenseASupprimer.Id);

                if (success)
                {
                    _listeComplete.Remove(depenseASupprimer);
                    Filtrer();
                }
                else
                {
                    await Shell.Current.DisplayAlert("Oups", "Erreur lors de la suppression", "OK");
                }
            }
        }
    }
}
