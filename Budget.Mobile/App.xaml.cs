using System.Globalization;

namespace Budget.Mobile
{
    public partial class App : Application
    {
        private readonly AppShell _appShell;

        public App(AppShell appShell)
        {
            InitializeComponent();
            _appShell = appShell;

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
            return new Window(_appShell);
        }
    }
}
