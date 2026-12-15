using Budget.Mobile.Services;
using Budget.Mobile.Views;
using System.Diagnostics;

namespace Budget.Mobile
{
    public partial class AppShell : Shell
    {
        private readonly ApiKeyStorageService _apiKeyStorage;
        private readonly DepenseService _depenseService;
        private readonly UpdateCheckService _updateCheckService;
        private int _redirectingToAuth;
        private int _checkingUpdate;

        public AppShell(
            ApiKeyStorageService apiKeyStorage,
            DepenseService depenseService,
            UpdateCheckService updateCheckService)
        {
            InitializeComponent();

            _apiKeyStorage = apiKeyStorage;
            _depenseService = depenseService;
            _updateCheckService = updateCheckService;

            var (localDisplay, _) = _updateCheckService.GetLocalVersionInfo();
            VersionLabel.Text = $"Version {localDisplay}";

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
                else
                {
                    // Synchronise les catégories dynamiques dès le démarrage en arrière-plan
                    _ = _depenseService.GetCategoriesAsync();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Erreur vérification clé API au démarrage : {ex.Message}");
            }

            // Vérification silencieuse de mise à jour en arrière-plan (ignorée pendant le debug Visual Studio)
            if (!Debugger.IsAttached)
            {
                _ = CheckForUpdateAsync(userInitiated: false);
            }
        }

        private async void OnCheckUpdateClicked(object? sender, EventArgs e)
        {
            FlyoutIsPresented = false;
            await CheckForUpdateAsync(userInitiated: true);
        }

        private async Task CheckForUpdateAsync(bool userInitiated)
        {
            if (Interlocked.Exchange(ref _checkingUpdate, 1) == 1)
                return;

            try
            {
                if (!userInitiated)
                {
                    // Laisse l'écran initial se stabiliser avant d'afficher une éventuelle pop-up
                    await Task.Delay(1200);
                }

                var result = await _updateCheckService.CheckForUpdateAsync();

                if (result.Status == UpdateCheckStatus.UpdateAvailable)
                {
                    await MainThread.InvokeOnMainThreadAsync(async () =>
                    {
                        bool accepter = await DisplayAlert(
                            "Nouvelle version disponible",
                            $"La version {result.RemoteVersion} est disponible (installée : {result.LocalVersionDisplay}).\n\nVoulez-vous la mettre à jour maintenant ?",
                            "Mettre à jour",
                            "Plus tard");

                        if (accepter)
                        {
                            bool opened = await _updateCheckService.LaunchUpdateAsync(result);
                            if (!opened)
                            {
                                await DisplayAlert(
                                    "Mise à jour",
                                    $"Impossible d'ouvrir le lien automatiquement. Ouvrez cette adresse dans votre navigateur :\n{result.DownloadUrl}",
                                    "OK");
                            }
                        }
                    });
                }
                else if (userInitiated)
                {
                    await MainThread.InvokeOnMainThreadAsync(async () =>
                    {
                        if (result.Status == UpdateCheckStatus.UpToDate)
                        {
                            await DisplayAlert(
                                "Application à jour",
                                $"Vous utilisez déjà la dernière version disponible ({result.LocalVersionDisplay}).",
                                "OK");
                        }
                        else
                        {
                            await DisplayAlert(
                                "Serveur injoignable",
                                "Impossible de contacter le serveur de mise à jour (192.168.2.63:8080). Vérifiez que vous êtes connecté au Wi-Fi local.",
                                "OK");
                        }
                    });
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Erreur CheckForUpdateAsync : {ex.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref _checkingUpdate, 0);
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
                Debug.WriteLine($"Erreur redirection ApiKeyPage : {ex.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref _redirectingToAuth, 0);
            }
        }
    }
}
