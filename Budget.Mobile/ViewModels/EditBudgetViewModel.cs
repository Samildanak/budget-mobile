using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using Budget.Mobile.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Budget.Mobile.ViewModels
{
    public partial class EditBudgetViewModel : ObservableObject
    {
        private readonly DepenseService _service;
        private List<ObjectifHistorique> _historiqueObjectifs = new();
        private Dictionary<TypeCategorie, decimal> _moyennesParCategorie = new();
        private Dictionary<TypeCategorie, decimal> _plafondsInitiauxMois = new();
        private decimal _revenuInitialMois;

        public ObservableCollection<LigneBudget> LignesEdition { get; } = new();

        [ObservableProperty] private DateTime _dateEffetSelectionnee;
        [ObservableProperty] private decimal _totalBudgetConfigure;
        [ObservableProperty] private decimal _revenuEstime;
        [ObservableProperty] private bool _budgetEstDeficitaire;
        [ObservableProperty] private bool _afficherMoyennes;
        [ObservableProperty] private Color _couleurTotalBudget = Colors.Green;
        [ObservableProperty] private bool _isBusy;

        public bool IsNotBusy => !IsBusy;

        public string DateEffetAffichage
        {
            get
            {
                string texte = DateEffetSelectionnee.ToString("MMMM yyyy", CultureInfo.CurrentCulture);
                return texte.Length > 0 ? char.ToUpper(texte[0]) + texte.Substring(1) : texte;
            }
        }

        public EditBudgetViewModel(DepenseService service)
        {
            _service = service;
            var now = DateTime.Now;
            _dateEffetSelectionnee = new DateTime(now.Year, now.Month, 1);
        }

        partial void OnIsBusyChanged(bool value)
        {
            OnPropertyChanged(nameof(IsNotBusy));
        }

        partial void OnDateEffetSelectionneeChanged(DateTime value)
        {
            OnPropertyChanged(nameof(DateEffetAffichage));
            ConstruireLignesPourMoisEffet();
        }

        [RelayCommand]
        private void ChangerMoisEffet(int deltaMois)
        {
            DateEffetSelectionnee = DateEffetSelectionnee.AddMonths(deltaMois);
        }

        [RelayCommand]
        public async Task ChargerDonnees()
        {
            if (IsBusy) return;
            IsBusy = true;

            try
            {
                var catTask = _service.GetCategoriesAsync();
                var histTask = _service.GetBudgetHistoriqueAsync();
                var defTask = _service.GetBudgetDefinitionAsync(DateEffetSelectionnee.Year, DateEffetSelectionnee.Month);
                await Task.WhenAll(catTask, histTask, defTask);

                _historiqueObjectifs = histTask.Result;
                _moyennesParCategorie = defTask.Result
                    .GroupBy(b => b.Categorie)
                    .ToDictionary(g => g.Key, g => g.First().MoyenneDepenseReelle);

                ConstruireLignesPourMoisEffet();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur EditBudgetViewModel.ChargerDonnees : {ex.Message}");
            }
            finally
            {
                IsBusy = false;
            }
        }

        private void ConstruireLignesPourMoisEffet()
        {
            LignesEdition.Clear();
            _plafondsInitiauxMois.Clear();

            int annee = DateEffetSelectionnee.Year;
            int mois = DateEffetSelectionnee.Month;

            var categoriesSet = CategoryHelper.GetActiveCategories()
                .Where(c => c != TypeCategorie.Salaire)
                .ToHashSet();

            // Inclure aussi toute catégorie archivée qui aurait encore un plafond actif ce mois-là
            foreach (var h in _historiqueObjectifs.Select(x => x.Categorie).Distinct())
            {
                if (h != TypeCategorie.Salaire &&
                    BudgetHistoryHelper.GetBudgetPourMois(_historiqueObjectifs, h, annee, mois) > 0m)
                {
                    categoriesSet.Add(h);
                }
            }

            var toutesLesCategories = categoriesSet
                .OrderBy(c => CategoryHelper.GetNomAffichage(c), StringComparer.CurrentCultureIgnoreCase);

            foreach (var cat in toutesLesCategories)
            {
                decimal plafondActif = BudgetHistoryHelper.GetBudgetPourMois(_historiqueObjectifs, cat, annee, mois);
                decimal moyenne = _moyennesParCategorie.TryGetValue(cat, out decimal moy) ? moy : 0m;

                _plafondsInitiauxMois[cat] = plafondActif;

                LignesEdition.Add(new LigneBudget
                {
                    Categorie = cat,
                    NomCategorie = CategoryHelper.GetNomAffichage(cat),
                    PlafondDefini = plafondActif,
                    MoyenneDepenseReelle = moyenne,
                    DateEffet = DateEffetSelectionnee
                });
            }

            RevenuEstime = BudgetHistoryHelper.GetBudgetPourMois(_historiqueObjectifs, TypeCategorie.Salaire, annee, mois);
            _revenuInitialMois = RevenuEstime;

            RecalculerTotaux();
        }

        partial void OnRevenuEstimeChanged(decimal value)
        {
            RecalculerTotaux();
        }

        public void RecalculerTotaux()
        {
            TotalBudgetConfigure = LignesEdition.Sum(l => l.PlafondDefini);
            BudgetEstDeficitaire = TotalBudgetConfigure > RevenuEstime;
            CouleurTotalBudget = BudgetEstDeficitaire ? Colors.Red : Colors.Green;
        }

        [RelayCommand]
        public async Task SauvegarderTout()
        {
            if (IsBusy) return;
            IsBusy = true;

            try
            {
                var dateEffet = new DateTime(DateEffetSelectionnee.Year, DateEffetSelectionnee.Month, 1);
                var lignesASauvegarder = new List<LigneBudget>();

                // Enregistrer toute catégorie modifiée par rapport à sa valeur en vigueur ce mois-là
                // (y compris passage d'un budget > 0 vers 0, ex. vente de voiture à partir de janvier)
                foreach (var ligne in LignesEdition)
                {
                    decimal ancien = _plafondsInitiauxMois.TryGetValue(ligne.Categorie, out decimal val) ? val : 0m;
                    if (ligne.PlafondDefini != ancien)
                    {
                        lignesASauvegarder.Add(new LigneBudget
                        {
                            Categorie = ligne.Categorie,
                            NomCategorie = ligne.NomCategorie,
                            PlafondDefini = Math.Max(0m, ligne.PlafondDefini),
                            DateEffet = dateEffet
                        });
                    }
                }

                if (RevenuEstime != _revenuInitialMois)
                {
                    lignesASauvegarder.Add(new LigneBudget
                    {
                        Categorie = TypeCategorie.Salaire,
                        NomCategorie = CategoryHelper.GetNomAffichage(TypeCategorie.Salaire),
                        PlafondDefini = Math.Max(0m, RevenuEstime),
                        DateEffet = dateEffet
                    });
                }

                if (lignesASauvegarder.Count == 0)
                {
                    await Shell.Current.GoToAsync("..");
                    return;
                }

                int echecs = 0;
                foreach (var ligne in lignesASauvegarder)
                {
                    bool ok = await _service.SaveObjectifAsync(ligne);
                    if (!ok) echecs++;
                }

                if (echecs > 0)
                {
                    await Shell.Current.DisplayAlert(
                        "Erreur de sauvegarde",
                        $"{echecs} objectif(s) n'ont pas pu être enregistrés. Réessayez.",
                        "OK");
                    return;
                }

                await Shell.Current.DisplayAlert(
                    "Budget mis à jour",
                    $"{lignesASauvegarder.Count} catégorie(s) mise(s) à jour à compter de {DateEffetAffichage}.",
                    "OK");

                await Shell.Current.GoToAsync("..");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur SauvegarderTout : {ex.Message}");
                await Shell.Current.DisplayAlert("Erreur", "Impossible d'enregistrer le budget.", "OK");
            }
            finally
            {
                IsBusy = false;
            }
        }

        [RelayCommand]
        public void MettreAJourTotaux()
        {
            RecalculerTotaux();
        }
    }
}
