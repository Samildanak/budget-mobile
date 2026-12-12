using Budget.Mobile.ViewModels;

namespace Budget.Mobile.Views;

public partial class CategoryStatsPage : ContentPage
{
    private readonly CategoryStatsViewModel _viewModel;

    public CategoryStatsPage(CategoryStatsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.ChartDataUpdated += OnChartDataUpdated;
        await _viewModel.ChargerDonneesCommand.ExecuteAsync(null);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.ChartDataUpdated -= OnChartDataUpdated;
    }

    private void OnChartContainerSizeChanged(object? sender, EventArgs e)
    {
        if (GlobalChartScroll.Width > 0)
        {
            double targetWidth = Math.Max(GlobalChartScroll.Width, 740);
            if (Math.Abs(GlobalHistogramView.WidthRequest - targetWidth) > 1)
            {
                GlobalHistogramView.WidthRequest = targetWidth;
                GlobalHistogramView.Invalidate();
            }
        }

        if (CategoryChartScroll.Width > 0)
        {
            double targetWidth = Math.Max(CategoryChartScroll.Width, 640);
            if (Math.Abs(HistogramView.WidthRequest - targetWidth) > 1)
            {
                HistogramView.WidthRequest = targetWidth;
                HistogramView.Invalidate();
            }
        }
    }

    private void OnChartDataUpdated(object? sender, EventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            GlobalHistogramView.Invalidate();
            HistogramView.Invalidate();
        });
    }
}
