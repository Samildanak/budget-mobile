using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows.Input;
using Budget.Mobile.Models;
using Budget.Mobile.Services;

namespace Budget.Mobile.ViewModels;

public class ProjetsViewModel : BindableObject
{
    private readonly DepenseService _depenseService;
    private bool _isBusy;

    public ObservableCollection<ProjetItem> Items { get; } = new();

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            _isBusy = value;
            OnPropertyChanged();
        }
    }

    public ICommand ChargerProjetsCommand { get; }
    public ICommand ItemCliqueCommand { get; }

    public ProjetsViewModel(DepenseService depenseService)
    {
        _depenseService = depenseService;

        ChargerProjetsCommand = new Command(async () => await ChargerProjetsAsync());
        ItemCliqueCommand = new Command<ProjetItem>(async (item) => await GererClicAsync(item));
    }

    public async Task ChargerProjetsAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;

            var projetsTask = _depenseService.GetProjetsAsync();
            var depensesTask = _depenseService.GetDepensesAsync();
            await Task.WhenAll(projetsTask, depensesTask);

            var liste = projetsTask.Result;
            var depenses = depensesTask.Result;

            // Agrégation rapide par catégorie (les transactions fantômes restent incluses dans les Projets)
            var totauxParCategorie = depenses
                .GroupBy(d => (int)d.Categorie)
                .ToDictionary(g => g.Key, g => g.Sum(d => d.Montant));

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                Items.Clear();
                foreach (var p in liste)
                {
                    decimal entrees = (p.Categories_Entrees ?? Array.Empty<int>())
                        .Sum(catId => totauxParCategorie.TryGetValue(catId, out decimal val) ? val : 0m);

                    decimal sorties = (p.Categories_Sorties ?? Array.Empty<int>())
                        .Sum(catId => totauxParCategorie.TryGetValue(catId, out decimal val) ? val : 0m);

                    Items.Add(ProjetItem.DepuisProjet(p, entrees, sorties));
                }
                Items.Add(ProjetItem.CreerBoutonAjout());
            });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Erreur lors du rafraîchissement des projets : {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task GererClicAsync(ProjetItem? item)
    {
        if (item == null) return;

        if (item.EstBoutonAjout)
        {
            await Shell.Current.GoToAsync("CreateProjetPage");
        }
        else
        {
            await Shell.Current.GoToAsync($"ProjetDetailPage?id={item.Id}");
        }
    }
}
