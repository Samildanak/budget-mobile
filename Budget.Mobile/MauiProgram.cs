using Budget.Mobile.Services;
using Budget.Mobile.ViewModels;
using Budget.Mobile.ViewModels.Import;
using Budget.Mobile.Views;
using Microcharts.Maui;
using Microsoft.Extensions.Logging;

namespace Budget.Mobile
{
    public static class MauiProgram
    {
        public static MauiApp CreateMauiApp()
        {
            var builder = MauiApp.CreateBuilder();
            builder
                .UseMauiApp<App>()
                .UseMicrocharts()
                .ConfigureFonts(fonts =>
                {
                    fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                    fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
                });

#if DEBUG
    		builder.Logging.AddDebug();
#endif

            builder.Services.AddSingleton<ApiKeyStorageService>();
            builder.Services.AddSingleton<Budget.Mobile.Services.DepenseService>();
            builder.Services.AddSingleton<UpdateCheckService>();
            builder.Services.AddSingleton<DesjardinsPdfParserService>();
            builder.Services.AddSingleton<CategoryInferenceService>();

            // 0. Configuration Clé API
            builder.Services.AddTransient<ApiKeyViewModel>();
            builder.Services.AddTransient<ApiKeyPage>();

            // 1. Dashboard (Accueil)
            builder.Services.AddTransient<DashboardPage>();
            builder.Services.AddTransient<DashboardViewModel>();

            // 2. Transactions (Historique)
            builder.Services.AddTransient<TransactionsPage>();
            builder.Services.AddTransient<TransactionsViewModel>();

            // 3. Budgets
            builder.Services.AddTransient<BudgetPage>();
            builder.Services.AddTransient<BudgetViewModel>();

            // 3b. Charges fixes & récurrences
            builder.Services.AddTransient<RecurrencesPage>();
            builder.Services.AddTransient<RecurrencesViewModel>();

            builder.Services.AddTransient<EditBudgetPage>();
            builder.Services.AddTransient<EditBudgetViewModel>();

            // 4. Calendrier
            builder.Services.AddTransient<CalendarPage>();
            builder.Services.AddTransient<CalendarViewModel>();

            // 4b. Statistiques (Histogrammes par catégorie)
            builder.Services.AddTransient<CategoryStatsPage>();
            builder.Services.AddTransient<CategoryStatsViewModel>();

            builder.Services.AddTransient<AddTransactionPage>();
            builder.Services.AddTransient<AddTransactionViewModel>();

            // Import PDF
            builder.Services.AddTransient<ImportPdfViewModel>();
            builder.Services.AddTransient<ImportPdfPage>();

            // 5. Projets
            builder.Services.AddTransient<ProjetsViewModel>();
            builder.Services.AddTransient<ProjetsPage>();

            // 6. Créer un projet
            builder.Services.AddTransient<CreateProjetViewModel>();
            builder.Services.AddTransient<CreateProjetPage>();

            // 7. Détails d'un projet
            builder.Services.AddTransient<ProjetDetailViewModel>();
            builder.Services.AddTransient<ProjetDetailPage>();

            // 8. Catégories dynamiques
            builder.Services.AddTransient<CategoriesViewModel>();
            builder.Services.AddTransient<CategoriesPage>();

            return builder.Build();
        }
    }
}
