using Budget.Mobile.Services;
using System.Globalization;

namespace Budget.Mobile
{
    public partial class App : Application
    {
        private readonly ApiKeyStorageService _apiKeyStorage;
        private readonly DepenseService _depenseService;
        private readonly UpdateCheckService _updateCheckService;

        public App(
            ApiKeyStorageService apiKeyStorage,
            DepenseService depenseService,
            UpdateCheckService updateCheckService)
        {
            InitializeComponent();
            _apiKeyStorage = apiKeyStorage;
            _depenseService = depenseService;
            _updateCheckService = updateCheckService;

            var cultureQuebec = new CultureInfo("fr-CA");
            CultureInfo.DefaultThreadCurrentCulture = cultureQuebec;
            CultureInfo.DefaultThreadCurrentUICulture = cultureQuebec;
            if (Application.Current != null)
            {
                Application.Current.UserAppTheme = AppTheme.Light;
            }
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(new AppShell(_apiKeyStorage, _depenseService, _updateCheckService));
        }
    }
}
