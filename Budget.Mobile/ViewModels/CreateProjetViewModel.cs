using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using Budget.Mobile.Services;
using Microsoft.Maui.Controls;

namespace Budget.Mobile.ViewModels;

public class CreateProjetViewModel : BindableObject, IQueryAttributable
{
    private readonly DepenseService _depenseService;
    private int? _projetIdEdition;
    private string _nom = string.Empty;
    private string _filtreCategorie = string.Empty;
    private bool _isBusy;
    private string _messageErreur = string.Empty;

    public string TitrePage => _projetIdEdition.HasValue ? "Modifier le Projet" : "Nouveau Projet";
    public string TexteBouton => _projetIdEdition.HasValue ? "Enregistrer les modifications" : "Créer le projet";

    public string Nom
    {
        get => _nom;
        set
        {
            _nom = value;
            OnPropertyChanged();
        }
    }

    public string FiltreCategorie
    {
        get => _filtreCategorie;
        set
        {
            if (_filtreCategorie != value)
            {
                _filtreCategorie = value;
                OnPropertyChanged();
                AppliquerFiltreCategories();
            }
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            _isBusy = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsNotBusy));
        }
    }

    public bool IsNotBusy => !IsBusy;

    public string MessageErreur
    {
        get => _messageErreur;
        set
        {
            _messageErreur = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasMessageErreur));
        }
    }

    public bool HasMessageErreur => !string.IsNullOrWhiteSpace(MessageErreur);

    public string EntreesHeaderTexte
    {
        get
        {
            int count = CategoriesEntrees.Count(c => c.IsSelected);
            return count > 0 ? $"CATÉGORIES D'ENTRÉES ({count} sélectionnée(s))" : "CATÉGORIES D'ENTRÉES";
        }
    }

    public string SortiesHeaderTexte
    {
        get
        {
            int count = CategoriesSorties.Count(c => c.IsSelected);
            return count > 0 ? $"CATÉGORIES DE SORTIES ({count} sélectionnée(s))" : "CATÉGORIES DE SORTIES";
        }
    }

    public ObservableCollection<SelectableCategory> CategoriesEntrees { get; } = new();
    public ObservableCollection<SelectableCategory> CategoriesSorties { get; } = new();
    public ObservableCollection<SelectableCategory> CategoriesEntreesFiltrees { get; } = new();
    public ObservableCollection<SelectableCategory> CategoriesSortiesFiltrees { get; } = new();

    public ICommand SauvegarderCommand { get; }
    public ICommand ToggleCategoryCommand { get; }

    public CreateProjetViewModel(DepenseService depenseService)
    {
        _depenseService = depenseService;

        SauvegarderCommand = new Command(async () => await SauvegarderAsync());
        ToggleCategoryCommand = new Command<SelectableCategory>(cat =>
        {
            if (cat != null) cat.IsSelected = !cat.IsSelected;
        });

        InitialiserCategories();
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var idObj) && int.TryParse(idObj?.ToString(), out int id) && id > 0)
        {
            if (_projetIdEdition == id) return;
            _projetIdEdition = id;
            OnPropertyChanged(nameof(TitrePage));
            OnPropertyChanged(nameof(TexteBouton));
            _ = ChargerProjetExistantAsync(id);
        }
    }

    private async Task ChargerProjetExistantAsync(int id)
    {
        IsBusy = true;
        MessageErreur = string.Empty;

        try
        {
            var projet = await _depenseService.GetProjetByIdAsync(id);
            if (projet == null)
            {
                MessageErreur = "Impossible de charger le projet à modifier.";
                return;
            }

            Nom = projet.Nom;
            var setEntrees = new HashSet<int>(projet.Categories_Entrees ?? Array.Empty<int>());
            var setSorties = new HashSet<int>(projet.Categories_Sorties ?? Array.Empty<int>());

            foreach (var c in CategoriesEntrees)
                c.IsSelected = setEntrees.Contains(c.Id);

            foreach (var c in CategoriesSorties)
                c.IsSelected = setSorties.Contains(c.Id);

            OnPropertyChanged(nameof(EntreesHeaderTexte));
            OnPropertyChanged(nameof(SortiesHeaderTexte));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Erreur ChargerProjetExistantAsync : {ex.Message}");
            MessageErreur = "Impossible de contacter l'API.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void InitialiserCategories(IEnumerable<int>? forceIncludeIds = null)
    {
        CategoriesEntrees.Clear();
        CategoriesSorties.Clear();

        var ids = CategoryHelper.GetActiveCategories().Select(c => (int)c).ToHashSet();
        if (forceIncludeIds != null)
        {
            foreach (int id in forceIncludeIds)
                ids.Add(id);
        }

        var trie = ids
            .Select(id => (TypeCategorie)id)
            .OrderBy(c => CategoryHelper.GetNomAffichage(c), StringComparer.CurrentCultureIgnoreCase);

        foreach (TypeCategorie cat in trie)
        {
            int id = (int)cat;
            string nomAffiche = CategoryHelper.GetNomAffichage(cat);

            var entree = new SelectableCategory
            {
                Id = id,
                Nom = nomAffiche,
                EstEntree = true
            };

            var sortie = new SelectableCategory
            {
                Id = id,
                Nom = nomAffiche,
                EstEntree = false
            };

            entree.SelectionChanged += (_, _) =>
            {
                if (entree.IsSelected && sortie.IsSelected)
                    sortie.IsSelected = false;
                OnPropertyChanged(nameof(EntreesHeaderTexte));
                OnPropertyChanged(nameof(SortiesHeaderTexte));
            };

            sortie.SelectionChanged += (_, _) =>
            {
                if (sortie.IsSelected && entree.IsSelected)
                    entree.IsSelected = false;
                OnPropertyChanged(nameof(EntreesHeaderTexte));
                OnPropertyChanged(nameof(SortiesHeaderTexte));
            };

            CategoriesEntrees.Add(entree);
            CategoriesSorties.Add(sortie);
        }

        AppliquerFiltreCategories();
    }

    private void AppliquerFiltreCategories()
    {
        string query = DesjardinsPdfParserService.NormalizeAscii(FiltreCategorie.Trim());

        CategoriesEntreesFiltrees.Clear();
        foreach (var c in CategoriesEntrees)
        {
            if (string.IsNullOrEmpty(query) ||
                c.IsSelected ||
                DesjardinsPdfParserService.NormalizeAscii(c.Nom).Contains(query))
            {
                CategoriesEntreesFiltrees.Add(c);
            }
        }

        CategoriesSortiesFiltrees.Clear();
        foreach (var c in CategoriesSorties)
        {
            if (string.IsNullOrEmpty(query) ||
                c.IsSelected ||
                DesjardinsPdfParserService.NormalizeAscii(c.Nom).Contains(query))
            {
                CategoriesSortiesFiltrees.Add(c);
            }
        }
    }

    private async Task SauvegarderAsync()
    {
        if (string.IsNullOrWhiteSpace(Nom))
        {
            MessageErreur = "Veuillez entrer un nom pour le projet.";
            return;
        }

        var entrees = CategoriesEntrees.Where(c => c.IsSelected).Select(c => c.Id).ToList();
        var sorties = CategoriesSorties.Where(c => c.IsSelected).Select(c => c.Id).ToList();

        if (entrees.Count == 0 && sorties.Count == 0)
        {
            MessageErreur = "Sélectionnez au moins une catégorie (entrée ou sortie).";
            return;
        }

        if (entrees.Intersect(sorties).Any())
        {
            MessageErreur = "Une catégorie ne peut pas être à la fois en entrée et en sortie.";
            return;
        }

        MessageErreur = string.Empty;
        IsBusy = true;

        try
        {
            var dto = new CreateProjetDto
            {
                Nom = Nom.Trim(),
                CategoriesEntrees = entrees,
                CategoriesSorties = sorties
            };

            if (_projetIdEdition.HasValue)
            {
                bool ok = await _depenseService.UpdateProjetAsync(_projetIdEdition.Value, dto);
                if (ok)
                {
                    await Shell.Current.GoToAsync("..");
                }
                else
                {
                    MessageErreur = "Erreur lors de la mise à jour sur le serveur (vérifiez que budget-api est déployée).";
                }
            }
            else
            {
                var idCree = await _depenseService.CreateProjetAsync(dto);
                if (idCree.HasValue)
                {
                    await Shell.Current.GoToAsync("..");
                }
                else
                {
                    MessageErreur = "Erreur lors de la création sur le serveur.";
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Erreur Create/Update Projet : {ex.Message}");
            MessageErreur = "Impossible de contacter l'API.";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
