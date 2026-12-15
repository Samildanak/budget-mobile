using Budget.Mobile.ViewModels.Import;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Budget.Mobile.ViewModels;

public partial class SplitPartRow : ObservableObject
{
    private readonly Action _onChanged;

    public IReadOnlyList<CategoryOption> CategoriesOptions { get; }

    [ObservableProperty] private CategoryOption? _selectedCategoryOption;
    [ObservableProperty] private string _montantTexte = string.Empty;
    [ObservableProperty] private string _description = string.Empty;

    public SplitPartRow(
        IReadOnlyList<CategoryOption> categoriesOptions,
        Action onChanged,
        CategoryOption? initialCategory = null,
        string initialMontant = "",
        string initialDescription = "")
    {
        CategoriesOptions = categoriesOptions;
        _onChanged = onChanged;
        _selectedCategoryOption = initialCategory ?? categoriesOptions.FirstOrDefault();
        _montantTexte = initialMontant;
        _description = initialDescription;
    }

    partial void OnMontantTexteChanged(string value) => _onChanged();
    partial void OnSelectedCategoryOptionChanged(CategoryOption? value) => _onChanged();
}
