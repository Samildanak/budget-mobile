using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.Graphics;

namespace Budget.Mobile.ViewModels.Import;

public sealed class CategoryOption
{
    public TypeCategorie Value { get; }
    public string DisplayName { get; }

    public CategoryOption(TypeCategorie value)
    {
        Value = value;
        DisplayName = CategoryHelper.GetNomAffichage(value);
    }

    public override string ToString() => DisplayName;

    public override bool Equals(object? obj) =>
        obj is CategoryOption other && Value == other.Value;

    public override int GetHashCode() => Value.GetHashCode();
}

public partial class ImportExpenseItem : ObservableObject
{
    public DateTime Date { get; set; }
    public string OriginalDescription { get; set; } = string.Empty;
    public decimal Montant { get; set; }
    public IReadOnlyList<CategoryOption> AvailableCategories { get; init; } = Array.Empty<CategoryOption>();

    [ObservableProperty]
    private string _adjustedDescription = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedCategory))]
    [NotifyPropertyChangedFor(nameof(IsCategoryMissing))]
    [NotifyPropertyChangedFor(nameof(CategoryBorderColor))]
    private CategoryOption? _selectedCategoryOption;

    public TypeCategorie? SelectedCategory => SelectedCategoryOption?.Value;
    public bool IsCategoryMissing => SelectedCategoryOption == null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TypeLabel))]
    [NotifyPropertyChangedFor(nameof(TypeBackgroundColor))]
    [NotifyPropertyChangedFor(nameof(TypeTextColor))]
    [NotifyPropertyChangedFor(nameof(MontantFormate))]
    [NotifyPropertyChangedFor(nameof(MontantColor))]
    private bool _estRevenu;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FantomeBackgroundColor))]
    [NotifyPropertyChangedFor(nameof(FantomeTextColor))]
    [NotifyPropertyChangedFor(nameof(FantomeLabel))]
    private bool _estFantome;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RowOpacity))]
    [NotifyPropertyChangedFor(nameof(CategoryBorderColor))]
    private bool _isSelected = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RowBackgroundColor))]
    [NotifyPropertyChangedFor(nameof(RowBorderColor))]
    [NotifyPropertyChangedFor(nameof(RowBorderThickness))]
    private bool _isDuplicate;

    [ObservableProperty]
    private string? _duplicateWarning;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RowBackgroundColor))]
    [NotifyPropertyChangedFor(nameof(RowBorderColor))]
    [NotifyPropertyChangedFor(nameof(RowBorderThickness))]
    [NotifyPropertyChangedFor(nameof(AutoExcludedBadgeText))]
    private bool _isAutoExcluded;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AutoExcludedBadgeText))]
    private string? _autoExcludedRuleName;

    public string AutoExcludedBadgeText => string.IsNullOrWhiteSpace(AutoExcludedRuleName)
        ? "🚫 Auto-exclu par règle"
        : $"🚫 Auto-exclu (« {AutoExcludedRuleName} »)";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RowBackgroundColor))]
    [NotifyPropertyChangedFor(nameof(RowBorderColor))]
    [NotifyPropertyChangedFor(nameof(RowBorderThickness))]
    [NotifyPropertyChangedFor(nameof(CategoryBorderColor))]
    private bool _hasValidationError;

    public string TypeLabel => EstRevenu ? "Revenu" : "Dépense";

    public string FantomeLabel => EstFantome ? "👻 Oui" : "👻";

    public Color FantomeBackgroundColor => EstFantome
        ? Color.FromArgb("#E8DAEF")
        : Color.FromArgb("#F2F4F7");

    public Color FantomeTextColor => EstFantome
        ? Color.FromArgb("#6C3483")
        : Color.FromArgb("#7F8C8D");

    public Color TypeBackgroundColor => EstRevenu
        ? Color.FromArgb("#E8F8F5")
        : Color.FromArgb("#FDEDEC");

    public Color TypeTextColor => EstRevenu
        ? Color.FromArgb("#1E8449")
        : Color.FromArgb("#C0392B");

    public Color MontantColor => EstRevenu
        ? Color.FromArgb("#27AE60")
        : Color.FromArgb("#E74C3C");

    public string MontantFormate => EstRevenu ? $"+ {Montant:C2}" : $"- {Montant:C2}";

    public double RowOpacity => IsSelected ? 1.0 : 0.5;

    public Color RowBackgroundColor => HasValidationError
        ? Color.FromArgb("#FDEDEC")
        : IsDuplicate
            ? Color.FromArgb("#FFF8DB")
            : IsAutoExcluded
                ? Color.FromArgb("#F1F5F9")
                : Colors.White;

    public Color RowBorderColor => HasValidationError
        ? Color.FromArgb("#E74C3C")
        : IsDuplicate
            ? Color.FromArgb("#F39C12")
            : IsAutoExcluded
                ? Color.FromArgb("#94A3B8")
                : Color.FromArgb("#E2E8F0");

    public double RowBorderThickness => (HasValidationError || IsDuplicate) ? 1.8 : 1.0;

    public Color CategoryBorderColor => (HasValidationError && IsSelected && SelectedCategoryOption == null)
        ? Color.FromArgb("#E74C3C")
        : Color.FromArgb("#CBD5E1");

    partial void OnSelectedCategoryOptionChanged(CategoryOption? value)
    {
        if (value != null && HasValidationError && !string.IsNullOrWhiteSpace(AdjustedDescription))
        {
            HasValidationError = false;
        }
    }

    partial void OnAdjustedDescriptionChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value) && HasValidationError && SelectedCategoryOption != null)
        {
            HasValidationError = false;
        }
    }

    partial void OnIsSelectedChanged(bool value)
    {
        if (!value)
        {
            HasValidationError = false;
        }
    }

    [RelayCommand]
    private void ToggleType()
    {
        EstRevenu = !EstRevenu;
    }

    [RelayCommand]
    private void ToggleFantome()
    {
        EstFantome = !EstFantome;
    }
}
