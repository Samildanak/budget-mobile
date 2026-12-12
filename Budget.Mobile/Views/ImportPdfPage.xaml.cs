using Budget.Mobile.ViewModels.Import;

namespace Budget.Mobile.Views;

public partial class ImportPdfPage : ContentPage
{
    public ImportPdfPage(ImportPdfViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
