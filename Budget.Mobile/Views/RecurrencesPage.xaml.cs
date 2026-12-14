using Budget.Mobile.ViewModels;

namespace Budget.Mobile.Views;

public partial class RecurrencesPage : ContentPage
{
    private readonly RecurrencesViewModel _viewModel;

    public RecurrencesPage(RecurrencesViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.ChargerDonneesCommand.ExecuteAsync(null);
    }
}
