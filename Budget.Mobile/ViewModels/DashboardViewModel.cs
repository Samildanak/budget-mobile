using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using Budget.Mobile.Services;
using Budget.Mobile.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microcharts;
using SkiaSharp;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Budget.Mobile.ViewModels
{
    public partial class DashboardViewModel : ObservableObject
    {
        private readonly DepenseService _depenseService;
        private static readonly CultureInfo CultureCa = new("fr-CA");
        private List<Depense> _listeComplete = new();
        private List<TransactionRecurrente> _recurrences = new();
        private List<ObjectifHistorique> _historiqueObjectifs = new();

        [ObservableProperty] private DateTime _moisSelectionne;
        [ObservableProperty] private decimal _solde;
        [ObservableProperty] private decimal _totalRevenus;
        [ObservableProperty] private decimal _totalDepenses;
        [ObservableProperty] private Chart? _graphiqueDepenses;
        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private string _messageErreur = string.Empty;
        [ObservableProperty] private bool _isOfflineCache;
        [ObservableProperty] private string _offlineNoticeText = string.Empty;
        [ObservableProperty] private int _nombreEcheancesEnAttente;
        [ObservableProperty] private string _echeancesBandeauTexte = string.Empty;

        // --- Prévisionnel de fin de mois (Lot F4) ---
        [ObservableProperty] private bool _hasForecastBudget;
        [ObservableProperty] private string _forecastTitre = "Prévisionnel de fin de mois";
        [ObservableProperty] private string _forecastRythmeTexte = string.Empty;
        [ObservableProperty] private string _forecastProjectionTexte = "0 $";
        [ObservableProperty] private string _forecastBudgetTexte = "0 $";
        [ObservableProperty] private string _forecastChargesFixesTexte = string.Empty;
        [ObservableProperty] private string _forecastEcartTexte = string.Empty;
        [ObservableProperty] private Color _forecastEcartCouleur = Color.FromArgb("#059669");
        [ObservableProperty] private Color _forecastBadgeBg = Color.FromArgb("#DCFCE7");
        [ObservableProperty] private double _forecastProgressConsomme;
        [ObservableProperty] private double _forecastProgressTemps;
        [ObservableProperty] private Color _forecastProgressColor = Color.FromArgb("#10B981");
        [ObservableProperty] private string _alertesResumeTexte = string.Empty;

        public ObservableCollection<ItemLegende> MaLegende { get; } = new();
        public ObservableCollection<Depense> DernieresTransactions { get; } = new();
        public ObservableCollection<CategoryAlertDisplayRow> AlertesCategories { get; } = new();
        public ObservableCollection<CategoryDriftDisplayRow> TopDerives { get; } = new();

        public bool HasErreur => !string.IsNullOrWhiteSpace(MessageErreur);
        public bool HasEcheancesEnAttente => NombreEcheancesEnAttente > 0;
        public bool HasDepensesMois => MaLegende.Count > 0;
        public bool ShowEmptyChart => !IsBusy && !HasErreur && !HasDepensesMois;
        public bool HasDernieresTransactions => DernieresTransactions.Count > 0;
        public bool ShowEmptyTransactions => !IsBusy && !HasErreur && !HasDernieresTransactions;
        public bool HasAlertesCategories => AlertesCategories.Count > 0;
        public bool ShowNoAlertesCategories => !IsBusy && !HasErreur && HasForecastBudget && AlertesCategories.Count == 0;
        public bool HasTopDerives => TopDerives.Count > 0;
        public bool ShowNoDerives => !IsBusy && !HasErreur && TopDerives.Count == 0;

        public bool EstPasMoisCourant
        {
            get
            {
                var now = DateTime.Now;
                return MoisSelectionne.Year != now.Year || MoisSelectionne.Month != now.Month;
            }
        }

        public string TitreMoisSelectionne
        {
            get
            {
                var mois = MoisSelectionne.ToString("MMMM yyyy", CultureCa);
                return mois.Length > 0 ? char.ToUpper(mois[0]) + mois.Substring(1) : mois;
            }
        }

        public Color SoldeCouleur => Solde >= 0m ? Colors.White : Color.FromArgb("#FCA5A5");

        public DashboardViewModel(DepenseService depenseService)
        {
            _depenseService = depenseService;
            var now = DateTime.Now;
            _moisSelectionne = new DateTime(now.Year, now.Month, 1);
        }

        partial void OnSoldeChanged(decimal value) => OnPropertyChanged(nameof(SoldeCouleur));
        partial void OnNombreEcheancesEnAttenteChanged(int value) => OnPropertyChanged(nameof(HasEcheancesEnAttente));

        partial void OnMoisSelectionneChanged(DateTime value)
        {
            OnPropertyChanged(nameof(TitreMoisSelectionne));
            OnPropertyChanged(nameof(EstPasMoisCourant));
            MettreAJourAffichageMois();
        }

        partial void OnMessageErreurChanged(string value)
        {
            OnPropertyChanged(nameof(HasErreur));
            OnPropertyChanged(nameof(ShowEmptyChart));
            OnPropertyChanged(nameof(ShowEmptyTransactions));
            OnPropertyChanged(nameof(ShowNoAlertesCategories));
            OnPropertyChanged(nameof(ShowNoDerives));
        }

        partial void OnIsBusyChanged(bool value)
        {
            OnPropertyChanged(nameof(ShowEmptyChart));
            OnPropertyChanged(nameof(ShowEmptyTransactions));
            OnPropertyChanged(nameof(ShowNoAlertesCategories));
            OnPropertyChanged(nameof(ShowNoDerives));
        }

        partial void OnHasForecastBudgetChanged(bool value) => OnPropertyChanged(nameof(ShowNoAlertesCategories));

        [RelayCommand]
        private void ChangerMois(int deltaMois)
        {
            MoisSelectionne = MoisSelectionne.AddMonths(deltaMois);
        }

        [RelayCommand]
        private void RevenirMoisCourant()
        {
            var now = DateTime.Now;
            MoisSelectionne = new DateTime(now.Year, now.Month, 1);
        }

        [RelayCommand]
        private async Task AllerVersAjouter()
        {
            await Shell.Current.GoToAsync("//AddTransactionPage");
        }

        [RelayCommand]
        private async Task AllerVersHistorique()
        {
            await Shell.Current.GoToAsync("//TransactionsPage");
        }

        [RelayCommand]
        private async Task AllerVersRecurrences()
        {
            await Shell.Current.GoToAsync("//RecurrencesPage");
        }

        [RelayCommand]
        private async Task AllerVersDerives()
        {
            await Shell.Current.GoToAsync("//CategoryStatsPage?mode=derives");
        }

        [RelayCommand]
        private async Task OuvrirStatsCategorie(TypeCategorie categorie)
        {
            await Shell.Current.GoToAsync($"//CategoryStatsPage?categorie={(int)categorie}");
        }

        [RelayCommand]
        private async Task ImporterPdfRapide()
        {
            try
            {
                var picked = await Budget.Mobile.Helpers.PdfPickerHelper.PickPdfAsync();
                if (picked == null) return;

                var navParams = new Dictionary<string, object>
                {
                    ["FilePath"] = picked.Value.LocalPath,
                    ["FileName"] = picked.Value.DisplayFileName
                };

                await Shell.Current.GoToAsync(nameof(ImportPdfPage), navParams);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur ImporterPdfRapide : {ex.Message}");
                await Shell.Current.DisplayAlert("Erreur", $"Impossible d'ouvrir le fichier PDF : {ex.Message}", "OK");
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
                var depensesTask = _depenseService.GetDepensesAsync();
                var recurrencesTask = _depenseService.GetRecurrencesAsync();
                var historiqueTask = _depenseService.GetBudgetHistoriqueAsync();
                await Task.WhenAll(depensesTask, recurrencesTask, historiqueTask);

                _listeComplete = depensesTask.Result;
                _recurrences = recurrencesTask.Result;
                _historiqueObjectifs = historiqueTask.Result;
                if (!string.IsNullOrWhiteSpace(_depenseService.LastError))
                {
                    MessageErreur = _depenseService.LastError;
                }
                IsOfflineCache = _depenseService.IsUsingOfflineCache;
                OfflineNoticeText = _depenseService.OfflineBannerMessage;

                MettreAJourAffichageMois();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur DashboardViewModel.ChargerDonnees : {ex.Message}");
                MessageErreur = "Impossible de charger le tableau de bord.";
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void MettreAJourAffichageMois()
        {
            var listeMois = _listeComplete
                .Where(d => !d.Est_Fantome &&
                            d.Date_Depense.Month == MoisSelectionne.Month &&
                            d.Date_Depense.Year == MoisSelectionne.Year)
                .OrderByDescending(d => d.Date_Depense)
                .ThenByDescending(d => d.Id)
                .ToList();

            decimal revenus = listeMois.Where(d => d.Est_Revenu).Sum(d => d.Montant);
            decimal depenses = listeMois.Where(d => !d.Est_Revenu).Sum(d => d.Montant);

            TotalRevenus = revenus;
            TotalDepenses = depenses;
            Solde = revenus - depenses;

            // Vérification des échéances fixes en attente pour ce mois
            var occurrences = RecurrenceHelper.BuildOccurrencesForMonth(
                _recurrences,
                _listeComplete,
                MoisSelectionne.Year,
                MoisSelectionne.Month);
            var enAttente = occurrences.Where(o => !o.EstDejaEnregistree).ToList();
            NombreEcheancesEnAttente = enAttente.Count;
            if (enAttente.Count > 0)
            {
                string exemples = string.Join(", ", enAttente.Take(3).Select(o => o.Modele.Description));
                if (enAttente.Count > 3) exemples += "…";
                EcheancesBandeauTexte = $"⏰ {enAttente.Count} échéance(s) fixe(s) à valider ce mois-ci ({exemples})";
            }
            else
            {
                EcheancesBandeauTexte = string.Empty;
            }

            // Top 6 dernières transactions du mois sélectionné
            DernieresTransactions.Clear();
            foreach (var tx in listeMois.Take(6))
            {
                DernieresTransactions.Add(tx);
            }

            // Répartition par catégorie (Top 6 + regroupement "Autres catégories" si > 7)
            var dataTriee = listeMois
                .Where(d => !d.Est_Revenu)
                .GroupBy(d => d.Categorie)
                .Select(g => new { Nom = CategoryHelper.GetNomAffichage(g.Key), Total = g.Sum(d => d.Montant) })
                .OrderByDescending(x => x.Total)
                .ToList();

            var segments = new List<(string Nom, decimal Total)>();
            if (dataTriee.Count > 7)
            {
                foreach (var item in dataTriee.Take(6))
                    segments.Add((item.Nom, item.Total));

                decimal resteAutres = dataTriee.Skip(6).Sum(x => x.Total);
                segments.Add(("Autres catégories", resteAutres));
            }
            else
            {
                foreach (var item in dataTriee)
                    segments.Add((item.Nom, item.Total));
            }

            var entries = new List<ChartEntry>();
            MaLegende.Clear();

            var couleurs = new[]
            {
                SKColor.Parse("#3B82F6"), // Bleu
                SKColor.Parse("#10B981"), // Émeraude
                SKColor.Parse("#F59E0B"), // Ambre
                SKColor.Parse("#EF4444"), // Corail
                SKColor.Parse("#8B5CF6"), // Violet
                SKColor.Parse("#14B8A6"), // Sarcelle
                SKColor.Parse("#64748B")  // Gris ardoise
            };

            double totalDepensesDouble = (double)depenses;
            for (int i = 0; i < segments.Count; i++)
            {
                var (nom, total) = segments[i];
                var color = couleurs[i % couleurs.Length];
                double pct = totalDepensesDouble > 0 ? ((double)total / totalDepensesDouble) * 100.0 : 0.0;

                entries.Add(new ChartEntry((float)total)
                {
                    Label = "",
                    ValueLabel = pct >= 6.0 ? $"{pct:F0} %" : "",
                    Color = color,
                    ValueLabelColor = color
                });

                MaLegende.Add(new ItemLegende
                {
                    Nom = $"{nom} — {total.ToString("C0", CultureCa)} ({pct:F0} %)",
                    Couleur = Color.FromRgb(color.Red, color.Green, color.Blue)
                });
            }

            GraphiqueDepenses = new DonutChart
            {
                Entries = entries,
                LabelTextSize = 26,
                BackgroundColor = SKColors.Transparent,
                HoleRadius = 0.55f,
                LabelMode = LabelMode.None,
                GraphPosition = GraphPosition.Center
            };

            // Prévisionnel de fin de mois, alertes >= 80% et dérives en hausse (Lot F4)
            MettreAJourPilotageMois();

            OnPropertyChanged(nameof(HasDepensesMois));
            OnPropertyChanged(nameof(ShowEmptyChart));
            OnPropertyChanged(nameof(HasDernieresTransactions));
            OnPropertyChanged(nameof(ShowEmptyTransactions));
        }

        private void MettreAJourPilotageMois()
        {
            var forecast = ForecastAndAlertHelper.ComputeMonthlyForecast(
                _listeComplete,
                _historiqueObjectifs,
                _recurrences,
                MoisSelectionne.Year,
                MoisSelectionne.Month,
                DateTime.Now);

            HasForecastBudget = forecast.BudgetGlobalMois > 0m;
            ForecastTitre = forecast.EstMoisCourant
                ? "Prévisionnel de fin de mois"
                : (forecast.EstMoisPasse ? "Bilan dépenses vs budget" : "Budget & charges fixes prévues");

            ForecastProjectionTexte = forecast.ProjectionFinDeMois.ToString("C0", CultureCa);
            ForecastBudgetTexte = forecast.BudgetGlobalMois.ToString("C0", CultureCa);
            ForecastProgressConsomme = Math.Clamp(forecast.PourcentageBudgetConsomme, 0.0, 1.0);
            ForecastProgressTemps = Math.Clamp(forecast.PourcentageTempsEcoule, 0.0, 1.0);

            int pctTemps = (int)Math.Round(forecast.PourcentageTempsEcoule * 100.0);
            int pctBudget = (int)Math.Round(forecast.PourcentageBudgetConsomme * 100.0);

            if (forecast.EstMoisCourant)
            {
                ForecastRythmeTexte = $"Jour {forecast.JourActuel}/{forecast.JoursDansMois} ({pctTemps} % du mois) • {pctBudget} % du budget consommé";
            }
            else if (forecast.EstMoisPasse)
            {
                ForecastRythmeTexte = $"Mois clôturé • {pctBudget} % du budget consommé";
            }
            else
            {
                ForecastRythmeTexte = $"Mois à venir • {forecast.ChargesFixesRestantes.ToString("C0", CultureCa)} de charges fixes planifiées";
            }

            ForecastChargesFixesTexte = forecast.ChargesFixesRestantes > 0m
                ? $"dont {forecast.ChargesFixesRestantes.ToString("C0", CultureCa)} de charges fixes à venir"
                : (forecast.DepensesFixesDejaEnregistrees > 0m
                    ? "Toutes les charges fixes du mois sont enregistrées"
                    : "Basé sur votre rythme de dépenses");

            if (forecast.EcartProjectionVsBudget >= 0m)
            {
                ForecastEcartTexte = forecast.EstMoisPasse
                    ? $"✅ {forecast.EcartProjectionVsBudget.ToString("C0", CultureCa)} sous le budget"
                    : $"✅ +{forecast.EcartProjectionVsBudget.ToString("C0", CultureCa)} de marge prévue";
            }
            else
            {
                ForecastEcartTexte = forecast.EstMoisPasse
                    ? $"🚨 {Math.Abs(forecast.EcartProjectionVsBudget).ToString("C0", CultureCa)} de dépassement"
                    : $"🚨 {Math.Abs(forecast.EcartProjectionVsBudget).ToString("C0", CultureCa)} de dépassement prévu";
            }

            (ForecastEcartCouleur, ForecastBadgeBg, ForecastProgressColor) = forecast.NiveauAlerte switch
            {
                NiveauAlerteBudget.Critique => (Color.FromArgb("#991B1B"), Color.FromArgb("#FEE2E2"), Color.FromArgb("#EF4444")),
                NiveauAlerteBudget.Attention => (Color.FromArgb("#92400E"), Color.FromArgb("#FEF3C7"), Color.FromArgb("#F59E0B")),
                _ => (Color.FromArgb("#166534"), Color.FromArgb("#DCFCE7"), Color.FromArgb("#10B981"))
            };

            // Alertes catégories >= 80% / > 100%
            var alerts = ForecastAndAlertHelper.ComputeCategoryBudgetAlerts(
                _listeComplete,
                _historiqueObjectifs,
                MoisSelectionne.Year,
                MoisSelectionne.Month);

            AlertesCategories.Clear();
            foreach (var alert in alerts.Take(6))
            {
                AlertesCategories.Add(new CategoryAlertDisplayRow(alert));
            }

            int nbCritiques = alerts.Count(a => a.Niveau == NiveauAlerteBudget.Critique);
            int nbAttention = alerts.Count(a => a.Niveau == NiveauAlerteBudget.Attention);
            AlertesResumeTexte = alerts.Count == 0
                ? "Sous contrôle"
                : (nbCritiques > 0 && nbAttention > 0
                    ? $"{nbCritiques} dépassée(s) • {nbAttention} ≥ 80 %"
                    : (nbCritiques > 0 ? $"{nbCritiques} dépassée(s)" : $"{nbAttention} ≥ 80 %"));

            // Top dérives en hausse sur ce mois
            var drifts = ForecastAndAlertHelper.ComputeCategoryDrifts(
                _listeComplete,
                _historiqueObjectifs,
                MoisSelectionne.Year,
                MoisSelectionne.Month);

            TopDerives.Clear();
            foreach (var d in drifts.Where(x => x.Tendance is TendanceCategorie.ForteHausse or TendanceCategorie.Hausse).Take(5))
            {
                TopDerives.Add(new CategoryDriftDisplayRow(d));
            }

            OnPropertyChanged(nameof(HasAlertesCategories));
            OnPropertyChanged(nameof(ShowNoAlertesCategories));
            OnPropertyChanged(nameof(HasTopDerives));
            OnPropertyChanged(nameof(ShowNoDerives));
        }
    }
}
