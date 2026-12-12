using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using Budget.Mobile.Services;
using Budget.Mobile.ViewModels.Import;
using Budget.Mobile.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.Graphics;
using System.Collections.ObjectModel;
using System.Globalization;

namespace Budget.Mobile.ViewModels
{
    public partial class AddTransactionViewModel : ObservableObject
    {
        private readonly DepenseService _service;
        private List<Depense> _historiqueDepenses = new();
        private bool _isApplyingSuggestion;

        private string _description = string.Empty;
        public string Description
        {
            get => _description;
            set
            {
                if (SetProperty(ref _description, value) && !_isApplyingSuggestion)
                {
                    MettreAJourSuggestions(value);
                }
            }
        }

        [ObservableProperty] private string _montantTexte = string.Empty;
        [ObservableProperty] private DateTime _dateTransaction = DateTime.Now;
        [ObservableProperty] private CategoryOption? _categorieSelectionneeOption;
        [ObservableProperty] private bool _estRevenu;
        [ObservableProperty] private bool _estFantome;

        public IReadOnlyList<CategoryOption> CategoriesOptions { get; }
        public ObservableCollection<Depense> DepensesEnAttente { get; } = new();
        public ObservableCollection<Depense> Suggestions { get; } = new();

        [ObservableProperty] private bool _aDesSuggestions;
        [ObservableProperty] private int _nombreEnAttente;
        [ObservableProperty] private decimal _totalEntreesLot;
        [ObservableProperty] private decimal _totalSortiesLot;

        public bool IsDesktop => DeviceInfo.Idiom == DeviceIdiom.Desktop;
        public bool IsMobile => !IsDesktop;

        public bool HasEnAttente => NombreEnAttente > 0;
        public string ResumeLotTexte => NombreEnAttente == 0
            ? "Aucune ligne en attente"
            : (NombreEnAttente == 1 ? "1 transaction en attente" : $"{NombreEnAttente} transactions en attente");

        public Color DepenseTabBg => !EstRevenu ? Color.FromArgb("#EF4444") : Color.FromArgb("#F1F5F9");
        public Color DepenseTabFg => !EstRevenu ? Colors.White : Color.FromArgb("#475569");
        public Color RevenuTabBg => EstRevenu ? Color.FromArgb("#10B981") : Color.FromArgb("#F1F5F9");
        public Color RevenuTabFg => EstRevenu ? Colors.White : Color.FromArgb("#475569");

        public AddTransactionViewModel(DepenseService service)
        {
            _service = service;

            CategoriesOptions = Enum.GetValues(typeof(TypeCategorie))
                .Cast<TypeCategorie>()
                .Select(c => new CategoryOption(c))
                .OrderBy(o => o.DisplayName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            _categorieSelectionneeOption = CategoriesOptions.FirstOrDefault(c => c.Value == TypeCategorie.Alimentation)
                                           ?? CategoriesOptions.FirstOrDefault();

            _ = InitialiserHistoriqueAsync();
        }

        partial void OnEstRevenuChanged(bool value)
        {
            OnPropertyChanged(nameof(DepenseTabBg));
            OnPropertyChanged(nameof(DepenseTabFg));
            OnPropertyChanged(nameof(RevenuTabBg));
            OnPropertyChanged(nameof(RevenuTabFg));
        }

        partial void OnNombreEnAttenteChanged(int value)
        {
            OnPropertyChanged(nameof(HasEnAttente));
            OnPropertyChanged(nameof(ResumeLotTexte));
        }

        [RelayCommand] private void SetDepense() => EstRevenu = false;
        [RelayCommand] private void SetRevenu() => EstRevenu = true;

        private async Task InitialiserHistoriqueAsync()
        {
            _historiqueDepenses = await _service.GetDepensesAsync();
        }

        private void MettreAJourSuggestions(string texte)
        {
            if (string.IsNullOrWhiteSpace(texte) || texte.Length < 2)
            {
                Suggestions.Clear();
                ADesSuggestions = false;
                return;
            }

            var resultats = _historiqueDepenses
                .Where(d => !string.IsNullOrWhiteSpace(d.Description) &&
                            d.Description.StartsWith(texte, StringComparison.OrdinalIgnoreCase))
                .GroupBy(d => d.Description.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .Take(5)
                .ToList();

            Suggestions.Clear();
            foreach (var dep in resultats)
            {
                Suggestions.Add(dep);
            }

            ADesSuggestions = Suggestions.Count > 0;
        }

        [RelayCommand]
        private void SelectionnerSuggestion(Depense suggestion)
        {
            if (suggestion == null) return;

            _isApplyingSuggestion = true;
            try
            {
                Description = suggestion.Description;
                CategorieSelectionneeOption = CategoriesOptions.FirstOrDefault(c => c.Value == suggestion.Categorie);
                EstRevenu = suggestion.Est_Revenu;
            }
            finally
            {
                _isApplyingSuggestion = false;
            }

            Suggestions.Clear();
            ADesSuggestions = false;
        }

        [RelayCommand]
        public async Task ImporterPdf()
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
                System.Diagnostics.Debug.WriteLine($"Erreur sélection PDF : {ex.Message}");
                await Shell.Current.DisplayAlert("Erreur", $"Impossible d'ouvrir le fichier PDF : {ex.Message}", "OK");
            }
        }

        [RelayCommand]
        public async Task Sauvegarder()
        {
            string montantNormalise = (MontantTexte ?? string.Empty).Trim().Replace(" ", "").Replace(",", ".");
            if (string.IsNullOrWhiteSpace(Description) ||
                !decimal.TryParse(montantNormalise, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal montant) ||
                montant <= 0 ||
                CategorieSelectionneeOption == null)
            {
                await Shell.Current.DisplayAlert("Champ invalide", "Veuillez saisir une description, un montant supérieur à 0 et une catégorie.", "OK");
                return;
            }

            var nouvelleDepense = new Depense
            {
                Description = Description.Trim(),
                Montant = montant,
                Date_Depense = DateTransaction,
                Categorie = CategorieSelectionneeOption.Value,
                Est_Revenu = EstRevenu,
                Est_Fantome = EstFantome
            };

            if (IsDesktop)
            {
                DepensesEnAttente.Add(nouvelleDepense);
                MettreAJourResumeLot();

                Description = string.Empty;
                MontantTexte = string.Empty;
                EstFantome = false;
            }
            else
            {
                bool ok = await _service.AddDepenseAsync(nouvelleDepense);
                if (!ok)
                {
                    await Shell.Current.DisplayAlert("Erreur", "Impossible d'enregistrer la transaction sur le serveur.", "OK");
                    return;
                }

                _historiqueDepenses.Insert(0, nouvelleDepense);
                Description = string.Empty;
                MontantTexte = string.Empty;
                EstFantome = false;

                await Shell.Current.GoToAsync("//DashboardPage");
            }
        }

        [RelayCommand]
        public async Task ValiderLeLot()
        {
            if (DepensesEnAttente.Count == 0) return;

            bool confirm = await Shell.Current.DisplayAlert("Validation",
                $"Voulez-vous envoyer ces {DepensesEnAttente.Count} transaction(s) ?", "Oui", "Non");

            if (!confirm) return;

            var lot = DepensesEnAttente.ToList();
            int succes = 0;
            int echecs = 0;

            foreach (var dep in lot)
            {
                bool ok = await _service.AddDepenseAsync(dep);
                if (ok)
                {
                    succes++;
                    DepensesEnAttente.Remove(dep);
                    _historiqueDepenses.Insert(0, dep);
                }
                else
                {
                    echecs++;
                }
            }

            MettreAJourResumeLot();

            if (echecs == 0)
            {
                await Shell.Current.DisplayAlert("Succès", $"{succes} transaction(s) envoyée(s) avec succès !", "OK");
            }
            else
            {
                await Shell.Current.DisplayAlert(
                    "Envoi partiel",
                    $"{succes} envoyée(s), {echecs} en échec. Les lignes en échec ont été conservées dans la liste pour réessayer.",
                    "OK");
            }
        }

        [RelayCommand]
        private void SupprimerLigne(Depense depense)
        {
            if (DepensesEnAttente.Contains(depense))
            {
                DepensesEnAttente.Remove(depense);
                MettreAJourResumeLot();
            }
        }

        private void MettreAJourResumeLot()
        {
            NombreEnAttente = DepensesEnAttente.Count;
            TotalEntreesLot = DepensesEnAttente.Where(d => d.Est_Revenu && !d.Est_Fantome).Sum(d => d.Montant);
            TotalSortiesLot = DepensesEnAttente.Where(d => !d.Est_Revenu && !d.Est_Fantome).Sum(d => d.Montant);
        }

        partial void OnCategorieSelectionneeOptionChanged(CategoryOption? value)
        {
            if (_isApplyingSuggestion || value == null) return;

            EstRevenu = value.Value is TypeCategorie.Salaire
                or TypeCategorie.Remboursement
                or TypeCategorie.RemboursementChalet
                or TypeCategorie.RemboursementPrinceEdouard2026;
        }
    }
}
