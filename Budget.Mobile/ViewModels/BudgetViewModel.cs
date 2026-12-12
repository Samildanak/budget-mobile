using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using Budget.Mobile.Services;
using Budget.Mobile.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.Graphics;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Budget.Mobile.ViewModels
{
    public partial class BudgetViewModel : ObservableObject
    {
        private readonly DepenseService _service;

        public ObservableCollection<BudgetRow> LignesBudget { get; } = new();

        public string TitreSanteBudgetaire
        {
            get
            {
                string mois = DateTime.Now.ToString("MMMM yyyy", CultureInfo.CurrentCulture);
                string moisMajuscule = mois.Length > 0
                    ? char.ToUpper(mois[0]) + mois.Substring(1)
                    : mois;
                return $"État de santé budgétaire — {moisMajuscule}";
            }
        }

        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private string _messageErreur = string.Empty;

        // Synthèse globale du mois
        [ObservableProperty] private decimal _totalDepenseMois;
        [ObservableProperty] private decimal _totalDisponibleMois;
        [ObservableProperty] private decimal _totalResteGlobal;
        [ObservableProperty] private int _nombreDepassements;

        public bool HasErreur => !string.IsNullOrWhiteSpace(MessageErreur);
        public bool ShowEmptyState => !IsBusy && !HasErreur && LignesBudget.Count == 0;
        public bool HasLignes => LignesBudget.Count > 0;
        public Color TotalResteCouleur => TotalResteGlobal >= 0m ? Color.FromArgb("#10B981") : Color.FromArgb("#F87171");
        public string DepassementsResume => NombreDepassements == 0
            ? "Tous les budgets respectés"
            : (NombreDepassements == 1 ? "1 catégorie en dépassement" : $"{NombreDepassements} catégories en dépassement");

        public BudgetViewModel(DepenseService service)
        {
            _service = service;
        }

        partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(ShowEmptyState));
        partial void OnTotalResteGlobalChanged(decimal value) => OnPropertyChanged(nameof(TotalResteCouleur));
        partial void OnNombreDepassementsChanged(int value) => OnPropertyChanged(nameof(DepassementsResume));

        partial void OnMessageErreurChanged(string value)
        {
            OnPropertyChanged(nameof(HasErreur));
            OnPropertyChanged(nameof(ShowEmptyState));
        }

        [RelayCommand]
        public async Task ChargerBudget()
        {
            if (IsBusy) return;
            IsBusy = true;
            MessageErreur = string.Empty;

            try
            {
                var now = DateTime.Now;
                int moisEnCours = now.Month;
                int anneeEnCours = now.Year;

                var histTask = _service.GetBudgetHistoriqueAsync();
                var depensesTask = _service.GetDepensesAsync();
                await Task.WhenAll(histTask, depensesTask);

                if (!string.IsNullOrWhiteSpace(_service.LastError))
                {
                    MessageErreur = _service.LastError;
                }

                var historique = histTask.Result;
                var toutesDepenses = depensesTask.Result;

                var categoriesAvecHistorique = historique
                    .Select(h => h.Categorie)
                    .Where(c => c != TypeCategorie.Salaire)
                    .Distinct()
                    .ToList();

                var listeTemporaire = new List<BudgetRow>();
                decimal sumDepenseMois = 0m;
                decimal sumDisponibleMois = 0m;
                decimal sumReste = 0m;
                int nbDepassements = 0;

                foreach (var categorie in categoriesAvecHistorique)
                {
                    decimal budgetCumuleTheorique = BudgetHistoryHelper.GetBudgetCumuleJusquaMois(
                        historique, categorie, anneeEnCours, moisEnCours);

                    if (budgetCumuleTheorique <= 0)
                        continue;

                    decimal plafondMoisActuel = BudgetHistoryHelper.GetBudgetPourMois(
                        historique, categorie, anneeEnCours, moisEnCours);

                    var depensesCategorie = toutesDepenses
                        .Where(d => !d.Est_Fantome && d.Categorie == categorie)
                        .ToList();

                    decimal depensesMois = depensesCategorie
                        .Where(d => d.Date_Depense.Year == anneeEnCours && d.Date_Depense.Month == moisEnCours)
                        .Sum(d => d.Est_Revenu ? -d.Montant : d.Montant);

                    decimal depensesPrecedente = depensesCategorie
                        .Where(d => d.Date_Depense.Year == anneeEnCours && d.Date_Depense.Month < moisEnCours)
                        .Sum(d => d.Est_Revenu ? -d.Montant : d.Montant);

                    decimal totalCumule = depensesPrecedente + depensesMois;
                    decimal reste = budgetCumuleTheorique - totalCumule;
                    decimal budgetRestant = budgetCumuleTheorique - depensesPrecedente;

                    sumDepenseMois += depensesMois;
                    sumDisponibleMois += budgetRestant;
                    sumReste += reste;
                    if (reste < 0) nbDepassements++;

                    double progress;
                    if (budgetRestant <= 0)
                    {
                        progress = (reste < 0 || depensesMois > 0) ? 1.5 : 1.0;
                    }
                    else
                    {
                        progress = (double)(depensesMois / budgetRestant);
                    }

                    double progressionBarre = Math.Clamp(progress, 0.0, 1.0);

                    var row = new BudgetRow
                    {
                        Categorie = categorie,
                        Nom = CategoryHelper.GetNomAffichage(categorie),
                        PlafondMensuelTexte = $"Plafond : {plafondMoisActuel:C0}/mois",
                        DetailsCompteur = $"Dépensé ce mois : {depensesMois:C0}  •  Disponible (avec report) : {budgetRestant:C0}",
                        DetailsReste = reste >= 0 ? $"Reste : +{reste:C}" : $"Dépassement : {reste:C}",
                        Progression = progress,
                        EstEnDepassement = reste < 0,
                        CouleurBarre = reste < 0 ? Color.FromArgb("#EF4444") : Color.FromArgb("#10B981"),
                        ProgressionBarre = progressionBarre
                    };

                    listeTemporaire.Add(row);
                }

                var listeTriee = listeTemporaire
                    .OrderByDescending(r => r.EstEnDepassement)
                    .ThenByDescending(r => r.Progression)
                    .ToList();

                LignesBudget.Clear();
                foreach (var row in listeTriee)
                {
                    LignesBudget.Add(row);
                }

                TotalDepenseMois = sumDepenseMois;
                TotalDisponibleMois = sumDisponibleMois;
                TotalResteGlobal = sumReste;
                NombreDepassements = nbDepassements;

                OnPropertyChanged(nameof(HasLignes));
                OnPropertyChanged(nameof(ShowEmptyState));
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur ChargerBudget : {ex.Message}");
                MessageErreur = "Impossible de charger le suivi budgétaire.";
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        public async Task AllerVersEdition()
        {
            await Shell.Current.GoToAsync(nameof(EditBudgetPage));
        }

        [RelayCommand]
        public async Task OuvrirStatsCategorie(BudgetRow? row)
        {
            if (row == null) return;
            await Shell.Current.GoToAsync($"//CategoryStatsPage?categorie={(int)row.Categorie}");
        }
    }

    public class BudgetRow
    {
        public TypeCategorie Categorie { get; set; }
        public string Nom { get; set; } = string.Empty;
        public string PlafondMensuelTexte { get; set; } = string.Empty;
        public string DetailsCompteur { get; set; } = string.Empty;
        public string DetailsReste { get; set; } = string.Empty;
        public double Progression { get; set; }
        public double ProgressionBarre { get; set; }
        public bool EstEnDepassement { get; set; }
        public Color CouleurBarre { get; set; } = Color.FromArgb("#10B981");
    }
}
