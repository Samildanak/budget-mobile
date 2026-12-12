using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using Budget.Mobile.Services;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace Budget.Mobile.ViewModels;

[QueryProperty(nameof(ProjetId), "id")]
public class ProjetDetailViewModel : BindableObject
{
    private readonly DepenseService _depenseService;
    private int _projetId;
    private string _nomProjet = string.Empty;
    private decimal _totalEntrees;
    private decimal _totalSorties;
    private decimal _solde;
    private bool _isBusy;

    public int ProjetId
    {
        get => _projetId;
        set
        {
            if (_projetId != value)
            {
                _projetId = value;
                OnPropertyChanged();
                if (_projetId > 0)
                {
                    _ = ChargerDetailsAsync();
                }
            }
        }
    }

    public string NomProjet
    {
        get => _nomProjet;
        set
        {
            _nomProjet = value;
            OnPropertyChanged();
        }
    }

    public decimal TotalEntrees
    {
        get => _totalEntrees;
        set
        {
            _totalEntrees = value;
            OnPropertyChanged();
        }
    }

    public decimal TotalSorties
    {
        get => _totalSorties;
        set
        {
            _totalSorties = value;
            OnPropertyChanged();
        }
    }

    public decimal Solde
    {
        get => _solde;
        set
        {
            _solde = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SoldeCouleur));
        }
    }

    public Color SoldeCouleur => Solde >= 0m ? Color.FromArgb("#10B981") : Color.FromArgb("#FCA5A5");

    public string NombreTransactionsTexte => Transactions.Count == 1
        ? "1 transaction associée"
        : $"{Transactions.Count} transactions associées";

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            _isBusy = value;
            OnPropertyChanged();
        }
    }

    public ObservableCollection<TransactionProjetItem> Transactions { get; } = new();

    public Command ChargerDetailsCommand { get; }
    public ICommand ModifierProjetCommand { get; }
    public ICommand SupprimerProjetCommand { get; }

    public ProjetDetailViewModel(DepenseService depenseService)
    {
        _depenseService = depenseService;
        ChargerDetailsCommand = new Command(async () => await ChargerDetailsAsync());
        ModifierProjetCommand = new Command(async () => await ModifierProjetAsync());
        SupprimerProjetCommand = new Command(async () => await SupprimerProjetAsync());
    }

    public async Task ChargerDetailsAsync()
    {
        if (ProjetId <= 0 || IsBusy) return;

        try
        {
            IsBusy = true;
            var details = await _depenseService.GetProjetDetailsAsync(ProjetId);

            if (details != null)
            {
                NomProjet = details.Nom;
                TotalEntrees = details.TotalEntrees;
                TotalSorties = details.TotalSorties;
                Solde = details.TotalEntrees - details.TotalSorties;

                bool hasRoleInfo = (details.CategoriesEntrees?.Length ?? 0) > 0 ||
                                   (details.CategoriesSorties?.Length ?? 0) > 0;

                Transactions.Clear();
                foreach (var t in details.Transactions)
                {
                    string nomCategorie = Enum.IsDefined(typeof(TypeCategorie), t.Categorie)
                        ? CategoryHelper.GetNomAffichage((TypeCategorie)t.Categorie)
                        : "Autre";

                    bool estEntreeProjet = hasRoleInfo
                        ? (details.CategoriesEntrees?.Contains(t.Categorie) ?? false)
                        : t.Est_Revenu;

                    Transactions.Add(new TransactionProjetItem
                    {
                        Id = t.Id,
                        Date = t.Date_Depense,
                        Description = string.IsNullOrWhiteSpace(t.Description) ? nomCategorie : t.Description,
                        CategorieNom = nomCategorie,
                        Montant = t.Montant,
                        EstRevenu = estEntreeProjet
                    });
                }

                OnPropertyChanged(nameof(NombreTransactionsTexte));
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Erreur ChargerDetails : {ex.Message}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ModifierProjetAsync()
    {
        if (ProjetId <= 0) return;
        await Shell.Current.GoToAsync($"CreateProjetPage?id={ProjetId}");
    }

    private async Task SupprimerProjetAsync()
    {
        if (ProjetId <= 0 || IsBusy) return;

        bool confirm = await Shell.Current.DisplayAlert(
            "Supprimer le projet",
            $"Voulez-vous vraiment supprimer le projet « {NomProjet} » ? Vos transactions existantes ne seront pas supprimées.",
            "Supprimer",
            "Annuler");

        if (!confirm) return;

        IsBusy = true;
        try
        {
            bool ok = await _depenseService.DeleteProjetAsync(ProjetId);
            if (ok)
            {
                await Shell.Current.GoToAsync("..");
            }
            else
            {
                await Shell.Current.DisplayAlert(
                    "Erreur",
                    "Impossible de supprimer le projet (vérifiez que budget-api est déployée).",
                    "OK");
            }
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public class TransactionProjetItem
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public string Description { get; set; } = string.Empty;
    public string CategorieNom { get; set; } = string.Empty;
    public decimal Montant { get; set; }
    public bool EstRevenu { get; set; }
    public string MontantSigne => EstRevenu ? $"+{Montant:C2}" : $"-{Montant:C2}";
}
