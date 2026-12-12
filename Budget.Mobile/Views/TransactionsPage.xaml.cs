using Budget.Mobile.ViewModels;

namespace Budget.Mobile.Views;

public partial class TransactionsPage : ContentPage
{
    public TransactionsPage(TransactionsViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (BindingContext is TransactionsViewModel vm)
        {
            await vm.ChargerDonneesCommand.ExecuteAsync(null);
        }
    }
}
