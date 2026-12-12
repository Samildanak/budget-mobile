using Budget.Mobile.Models;
using Budget.Mobile.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Budget.Mobile.ViewModels
{
    public partial class CalendarViewModel : ObservableObject
    {
        private readonly DepenseService _service;

        public ObservableCollection<ResumeMois> MoisDeLAnnee { get; } = new();

        [ObservableProperty] private int _anneeSelectionnee;
        [ObservableProperty] private decimal _totalRevenusAnnee;
        [ObservableProperty] private decimal _totalDepensesAnnee;
        [ObservableProperty] private decimal _soldeAnnee;
        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private string _messageErreur = string.Empty;

        public bool HasErreur => !string.IsNullOrWhiteSpace(MessageErreur);
        public bool ShowEmptyState => false; // Les 12 mois sont toujours affichés

        public CalendarViewModel(DepenseService service)
        {
            _service = service;
            AnneeSelectionnee = DateTime.Now.Year;
        }

        partial void OnMessageErreurChanged(string value) => OnPropertyChanged(nameof(HasErreur));

        [RelayCommand]
        public async Task ChargerDonnees()
        {
            if (IsBusy) return;
            IsBusy = true;
            MessageErreur = string.Empty;

            try
            {
                var dataBrute = (await _service.GetResumeAnnuelAsync(AnneeSelectionnee)).ToList();
                if (!string.IsNullOrWhiteSpace(_service.LastError))
                {
                    MessageErreur = _service.LastError;
                }

                var parMois = dataBrute
                    .Where(m => m.NumeroMois is >= 1 and <= 12)
                    .GroupBy(m => m.NumeroMois)
                    .ToDictionary(g => g.Key, g => g.First());

                var now = DateTime.Now;
                MoisDeLAnnee.Clear();
                decimal totalRev = 0;
                decimal totalDep = 0;

                // Afficher les 12 mois de l'année (Janvier → Décembre)
                for (int numMois = 1; numMois <= 12; numMois++)
                {
                    string nom = CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(numMois);
                    string nomPropre = !string.IsNullOrEmpty(nom)
                        ? char.ToUpper(nom[0]) + nom.Substring(1)
                        : $"Mois {numMois}";

                    parMois.TryGetValue(numMois, out var trouve);

                    var item = new ResumeMois
                    {
                        NumeroMois = numMois,
                        NomMois = nomPropre,
                        TotalRevenus = trouve?.TotalRevenus ?? 0m,
                        TotalDepenses = trouve?.TotalDepenses ?? 0m,
                        EstMoisCourant = (AnneeSelectionnee == now.Year && numMois == now.Month)
                    };

                    totalRev += item.TotalRevenus;
                    totalDep += item.TotalDepenses;

                    MoisDeLAnnee.Add(item);
                }

                TotalRevenusAnnee = totalRev;
                TotalDepensesAnnee = totalDep;
                SoldeAnnee = totalRev - totalDep;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur CalendarViewModel.ChargerDonnees : {ex.Message}");
                MessageErreur = "Impossible de charger le bilan annuel.";
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        public async Task ChangerAnnee(int increment)
        {
            AnneeSelectionnee += increment;
            await ChargerDonnees();
        }

        [RelayCommand]
        public async Task OuvrirMoisDansHistorique(ResumeMois? mois)
        {
            if (mois == null) return;
            await Shell.Current.GoToAsync($"//TransactionsPage?annee={AnneeSelectionnee}&mois={mois.NumeroMois}");
        }
    }
}
