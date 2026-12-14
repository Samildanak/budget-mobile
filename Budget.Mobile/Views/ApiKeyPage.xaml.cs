using Budget.Mobile.ViewModels;

namespace Budget.Mobile.Views;

public partial class ApiKeyPage : ContentPage
{
    private readonly ApiKeyViewModel _viewModel;

    public ApiKeyPage(ApiKeyViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.ChargerEtatCommand.ExecuteAsync(null);
    }
}
