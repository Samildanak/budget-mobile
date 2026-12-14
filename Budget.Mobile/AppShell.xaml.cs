using Budget.Mobile.Services;
using Budget.Mobile.Views;

namespace Budget.Mobile
{
    public partial class AppShell : Shell
    {
        private readonly ApiKeyStorageService _apiKeyStorage;
        private readonly DepenseService _depenseService;
        private int _redirectingToAuth;

        public AppShell(ApiKeyStorageService apiKeyStorage, DepenseService depenseService)
        {
            InitializeComponent();

            _apiKeyStorage = apiKeyStorage;
            _depenseService = depenseService;

            Routing.RegisterRoute(nameof(EditBudgetPage), typeof(EditBudgetPage));
            Routing.RegisterRoute(nameof(CreateProjetPage), typeof(CreateProjetPage));
            Routing.RegisterRoute(nameof(ProjetDetailPage), typeof(ProjetDetailPage));
            Routing.RegisterRoute(nameof(ImportPdfPage), typeof(ImportPdfPage));

            _depenseService.UnauthorizedDetected += OnUnauthorizedDetected;
            Loaded += OnShellLoaded;
        }

        private async void OnShellLoaded(object? sender, EventArgs e)
        {
            Loaded -= OnShellLoaded;
            try
            {
                if (!await _apiKeyStorage.HasApiKeyAsync())
                {
                    await Dispatcher.DispatchAsync(NavigateToApiKeyPageAsync);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur vérification clé API au démarrage : {ex.Message}");
            }
        }

        private void OnUnauthorizedDetected(object? sender, EventArgs e)
        {
            MainThread.BeginInvokeOnMainThread(async () => await NavigateToApiKeyPageAsync());
        }

        private async Task NavigateToApiKeyPageAsync()
        {
            if (Interlocked.Exchange(ref _redirectingToAuth, 1) == 1)
                return;

            try
            {
                var currentLocation = CurrentState?.Location?.OriginalString ?? string.Empty;
                if (currentLocation.Contains(nameof(ApiKeyPage), StringComparison.OrdinalIgnoreCase))
                    return;

                await GoToAsync("//ApiKeyPage");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur redirection ApiKeyPage : {ex.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref _redirectingToAuth, 0);
            }
        }
    }
}
