using Budget.Mobile.Helpers;
using Budget.Mobile.Models;
using System.Net;
using System.Net.Http.Json;

namespace Budget.Mobile.Services
{
    public enum ApiKeyVerificationStatus
    {
        Valid,
        InvalidKey,
        ServerMisconfigured,
        NetworkError
    }

    public class DepenseService
    {
        public const string ApiKeyHeaderName = "X-Api-Key";
        private static readonly HttpRequestOptionsKey<bool> SkipUnauthorizedRedirectKey = new("SkipUnauthorizedRedirect");

        private readonly HttpClient _httpClient;
        private readonly ApiKeyStorageService _apiKeyStorage;

        public string? LastError { get; private set; }
        public event EventHandler? UnauthorizedDetected;

        public DepenseService(ApiKeyStorageService apiKeyStorage)
        {
            _apiKeyStorage = apiKeyStorage;

            var authHandler = new ApiKeyDelegatingHandler(
                _apiKeyStorage,
                () => UnauthorizedDetected?.Invoke(this, EventArgs.Empty))
            {
                InnerHandler = new HttpClientHandler()
            };

            _httpClient = new HttpClient(authHandler)
            {
                BaseAddress = new Uri("https://budget-api-1072325117496.northamerica-northeast1.run.app/"),
                Timeout = TimeSpan.FromSeconds(30)
            };
        }

        public async Task<(ApiKeyVerificationStatus Status, string Message)> VerifyApiKeyAsync(string candidateKey)
        {
            var trimmed = (candidateKey ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
                return (ApiKeyVerificationStatus.InvalidKey, "Veuillez saisir votre clé API.");

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, "api/auth/verify");
                request.Headers.TryAddWithoutValidation(ApiKeyHeaderName, trimmed);
                request.Options.Set(SkipUnauthorizedRedirectKey, true);

                using var response = await _httpClient.SendAsync(request);

                if (response.IsSuccessStatusCode)
                    return (ApiKeyVerificationStatus.Valid, "Connexion vérifiée avec succès.");

                if (response.StatusCode == HttpStatusCode.Unauthorized)
                    return (ApiKeyVerificationStatus.InvalidKey, "Clé API refusée par le serveur. Vérifiez votre saisie.");

                if (response.StatusCode == HttpStatusCode.ServiceUnavailable)
                    return (ApiKeyVerificationStatus.ServerMisconfigured, "Le secret API_KEY n'est pas encore configuré sur Cloud Run.");

                return (ApiKeyVerificationStatus.NetworkError, $"Réponse inattendue du serveur ({(int)response.StatusCode}).");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ERREUR API VerifyApiKeyAsync : {ex.Message}");
                return (ApiKeyVerificationStatus.NetworkError, "Impossible de joindre le serveur. Vérifiez votre connexion Internet.");
            }
        }

        public async Task<List<Depense>> GetDepensesAsync()
        {
            LastError = null;
            try
            {
                var depenses = await _httpClient.GetFromJsonAsync<List<Depense>>("api/depenses");
                return depenses ?? new List<Depense>();
            }
            catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.Unauthorized)
            {
                LastError = "Clé API manquante ou invalide. Ouvrez « Clé API » dans le menu.";
                System.Diagnostics.Debug.WriteLine($"ERREUR 401 GetDepensesAsync : {ex.Message}");
                return new List<Depense>();
            }
            catch (Exception ex)
            {
                LastError = "Impossible de joindre le serveur. Vérifiez votre connexion.";
                System.Diagnostics.Debug.WriteLine($"ERREUR API GetDepensesAsync : {ex.Message}");
                return new List<Depense>();
            }
        }

        private sealed class ApiKeyDelegatingHandler : DelegatingHandler
        {
            private readonly ApiKeyStorageService _storage;
            private readonly Action _onUnauthorized;

            public ApiKeyDelegatingHandler(ApiKeyStorageService storage, Action onUnauthorized)
            {
                _storage = storage;
                _onUnauthorized = onUnauthorized;
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                if (!request.Headers.Contains(ApiKeyHeaderName))
                {
                    var key = await _storage.GetApiKeyAsync();
                    if (!string.IsNullOrWhiteSpace(key))
                    {
                        request.Headers.TryAddWithoutValidation(ApiKeyHeaderName, key);
                    }
                }

                var response = await base.SendAsync(request, cancellationToken);

                bool skipRedirect = request.Options.TryGetValue(SkipUnauthorizedRedirectKey, out var skip) && skip;
                if (response.StatusCode == HttpStatusCode.Unauthorized && !skipRedirect)
                {
                    _onUnauthorized();
                }

                return response;
            }
        }

        public async Task<bool> AddDepenseAsync(Depense depense)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync("api/depenses", depense);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ERREUR API AddDepenseAsync : {ex.Message}");
                return false;
            }
        }

        public async Task<bool> DeleteDepenseAsync(int id)
        {
            try
            {
                var response = await _httpClient.DeleteAsync($"api/depenses/{id}");
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ERREUR API DeleteDepenseAsync : {ex.Message}");
                return false;
            }
        }

        public async Task<bool> UpdateDepenseAsync(Depense depense)
        {
            try
            {
                var response = await _httpClient.PutAsJsonAsync($"api/depenses/{depense.Id}", depense);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ERREUR API UpdateDepenseAsync : {ex.Message}");
                return false;
            }
        }

        public async Task<bool> SetEstFantomeAsync(int id, bool estFantome)
        {
            try
            {
                var response = await _httpClient.PatchAsJsonAsync($"api/depenses/{id}/fantome", estFantome);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ERREUR API SetEstFantomeAsync : {ex.Message}");
                return false;
            }
        }

        public async Task<IEnumerable<LigneBudget>> GetBudgetSuiviAsync(int annee)
        {
            try
            {
                var result = await _httpClient.GetFromJsonAsync<List<LigneBudget>>($"api/depenses/budget/suivi/{annee}");
                return result ?? new List<LigneBudget>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ERREUR API GetBudgetSuiviAsync : {ex.Message}");
                return new List<LigneBudget>();
            }
        }

        public async Task<IEnumerable<LigneBudget>> GetBudgetDefinitionAsync(int? annee = null, int? mois = null)
        {
            try
            {
                string url = (annee.HasValue && mois.HasValue)
                    ? $"api/depenses/budget/definition?annee={annee.Value}&mois={mois.Value}"
                    : "api/depenses/budget/definition";

                var result = await _httpClient.GetFromJsonAsync<List<LigneBudget>>(url);
                return result ?? new List<LigneBudget>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ERREUR API GetBudgetDefinitionAsync : {ex.Message}");
                return new List<LigneBudget>();
            }
        }

        public async Task<List<ObjectifHistorique>> GetBudgetHistoriqueAsync()
        {
            try
            {
                var result = await _httpClient.GetFromJsonAsync<List<ObjectifHistorique>>("api/depenses/budget/historique");
                if (result != null && result.Count > 0)
                    return result;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Fallback GetBudgetHistoriqueAsync (API non encore redéployée ?) : {ex.Message}");
            }

            // Repli rétrocompatible vers GetBudgetDefinitionAsync si l'endpoint historique n'est pas encore déployé
            var def = await GetBudgetDefinitionAsync();
            return def
                .Select(l => new ObjectifHistorique
                {
                    Categorie = l.Categorie,
                    DateEffet = new DateTime(2000, 1, 1),
                    MontantMax = l.PlafondDefini
                })
                .ToList();
        }

        public async Task<bool> SaveObjectifAsync(LigneBudget ligne)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync("api/depenses/budget/update", ligne);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"ERREUR API SaveObjectifAsync : {ex.Message}");
                return false;
            }
        }

        public async Task<IEnumerable<ResumeMois>> GetResumeAnnuelAsync(int annee)
        {
            LastError = null;
            try
            {
                var result = await _httpClient.GetFromJsonAsync<List<ResumeMois>>($"api/depenses/calendrier/{annee}");
                return result ?? new List<ResumeMois>();
            }
            catch (Exception ex)
            {
                LastError = "Impossible de charger le bilan annuel depuis le serveur.";
                System.Diagnostics.Debug.WriteLine($"ERREUR API GetResumeAnnuelAsync : {ex.Message}");
                return new List<ResumeMois>();
            }
        }

        public async Task<List<Projet>> GetProjetsAsync()
        {
            try
            {
                var response = await _httpClient.GetFromJsonAsync<List<Projet>>("api/projets");
                return response ?? new List<Projet>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur GetProjetsAsync : {ex.Message}");
                return new List<Projet>();
            }
        }

        public async Task<Projet?> GetProjetByIdAsync(int id)
        {
            try
            {
                return await _httpClient.GetFromJsonAsync<Projet>($"api/projets/{id}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur GetProjetByIdAsync : {ex.Message}");
                return null;
            }
        }

        public async Task<ProjetDetailsDto?> GetProjetDetailsAsync(int id)
        {
            try
            {
                return await _httpClient.GetFromJsonAsync<ProjetDetailsDto>($"api/projets/{id}/details");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur GetProjetDetailsAsync : {ex.Message}");
                return null;
            }
        }

        public async Task<int?> CreateProjetAsync(CreateProjetDto dto)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync("api/projets", dto);
                if (response.IsSuccessStatusCode)
                {
                    return await response.Content.ReadFromJsonAsync<int>();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur CreateProjetAsync : {ex.Message}");
            }
            return null;
        }

        public async Task<bool> UpdateProjetAsync(int id, CreateProjetDto dto)
        {
            try
            {
                var response = await _httpClient.PutAsJsonAsync($"api/projets/{id}", dto);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur UpdateProjetAsync : {ex.Message}");
                return false;
            }
        }

        public async Task<bool> DeleteProjetAsync(int id)
        {
            try
            {
                var response = await _httpClient.DeleteAsync($"api/projets/{id}");
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur DeleteProjetAsync : {ex.Message}");
                return false;
            }
        }

        // --- RÉCURRENCES / CHARGES FIXES ---

        public async Task<List<TransactionRecurrente>> GetRecurrencesAsync()
        {
            try
            {
                var list = await _httpClient.GetFromJsonAsync<List<TransactionRecurrente>>("api/recurrences");
                return list ?? new List<TransactionRecurrente>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur GetRecurrencesAsync : {ex.Message}");
                return new List<TransactionRecurrente>();
            }
        }

        public async Task<int?> AddRecurrenceAsync(TransactionRecurrente item)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync("api/recurrences", item);
                if (response.IsSuccessStatusCode)
                    return await response.Content.ReadFromJsonAsync<int>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur AddRecurrenceAsync : {ex.Message}");
            }
            return null;
        }

        public async Task<bool> UpdateRecurrenceAsync(TransactionRecurrente item)
        {
            try
            {
                var response = await _httpClient.PutAsJsonAsync($"api/recurrences/{item.Id}", item);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur UpdateRecurrenceAsync : {ex.Message}");
                return false;
            }
        }

        public async Task<bool> SetRecurrenceActiveAsync(int id, bool estActive)
        {
            try
            {
                var response = await _httpClient.PatchAsJsonAsync($"api/recurrences/{id}/active", estActive);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur SetRecurrenceActiveAsync : {ex.Message}");
                return false;
            }
        }

        public async Task<bool> DeleteRecurrenceAsync(int id)
        {
            try
            {
                var response = await _httpClient.DeleteAsync($"api/recurrences/{id}");
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur DeleteRecurrenceAsync : {ex.Message}");
                return false;
            }
        }

        // --- CATÉGORIES DYNAMIQUES & FRACTIONNEMENT (SPLIT) ---

        public async Task<List<CategorieItem>> GetCategoriesAsync()
        {
            try
            {
                var list = await _httpClient.GetFromJsonAsync<List<CategorieItem>>("api/categories");
                if (list != null && list.Count > 0)
                {
                    CategoryHelper.UpdateFromServer(list);
                    return list;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur GetCategoriesAsync : {ex.Message}");
            }

            return CategoryHelper.GetAllItems(includeArchived: true).ToList();
        }

        public async Task<(bool Success, string? ErrorMessage)> CreateCategorieAsync(string nom)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync("api/categories", new SaveCategorieDto { Nom = nom.Trim() });
                if (response.IsSuccessStatusCode)
                {
                    await GetCategoriesAsync();
                    return (true, null);
                }

                string msg = response.StatusCode == HttpStatusCode.Conflict
                    ? "Une catégorie portant ce nom existe déjà."
                    : "Impossible de créer cette catégorie.";
                return (false, msg);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur CreateCategorieAsync : {ex.Message}");
                return (false, "Impossible de joindre le serveur.");
            }
        }

        public async Task<(bool Success, string? ErrorMessage)> RenameCategorieAsync(int id, string nom)
        {
            try
            {
                var response = await _httpClient.PutAsJsonAsync($"api/categories/{id}", new SaveCategorieDto { Nom = nom.Trim() });
                if (response.IsSuccessStatusCode)
                {
                    await GetCategoriesAsync();
                    return (true, null);
                }

                string msg = response.StatusCode == HttpStatusCode.Conflict
                    ? "Une autre catégorie porte déjà ce nom."
                    : "Impossible de renommer cette catégorie.";
                return (false, msg);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur RenameCategorieAsync : {ex.Message}");
                return (false, "Impossible de joindre le serveur.");
            }
        }

        public async Task<bool> SetCategorieArchivedAsync(int id, bool estArchivee)
        {
            try
            {
                var response = await _httpClient.PatchAsJsonAsync($"api/categories/{id}/archive", estArchivee);
                if (response.IsSuccessStatusCode)
                {
                    await GetCategoriesAsync();
                    return true;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur SetCategorieArchivedAsync : {ex.Message}");
            }
            return false;
        }

        public async Task<bool> SplitDepenseAsync(int depenseId, IReadOnlyList<SplitDepensePartDto> parts)
        {
            try
            {
                var payload = new SplitDepenseRequestDto { Parts = parts.ToList() };
                var response = await _httpClient.PostAsJsonAsync($"api/depenses/{depenseId}/split", payload);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur SplitDepenseAsync : {ex.Message}");
                return false;
            }
        }

        // --- RÈGLES D'EXCLUSION AUTOMATIQUE À L'IMPORT PDF ---

        public async Task<List<RegleExclusionPdf>> GetReglesExclusionPdfAsync()
        {
            try
            {
                var list = await _httpClient.GetFromJsonAsync<List<RegleExclusionPdf>>("api/regles-exclusion-pdf");
                return list ?? new List<RegleExclusionPdf>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur GetReglesExclusionPdfAsync : {ex.Message}");
                return new List<RegleExclusionPdf>();
            }
        }

        public async Task<(RegleExclusionPdf? Created, string? ErrorMessage)> CreateRegleExclusionPdfAsync(string motif)
        {
            try
            {
                var response = await _httpClient.PostAsJsonAsync(
                    "api/regles-exclusion-pdf",
                    new SaveRegleExclusionPdfDto { Motif = motif.Trim() });

                if (response.IsSuccessStatusCode)
                {
                    var created = await response.Content.ReadFromJsonAsync<RegleExclusionPdf>();
                    return (created, null);
                }

                string msg = response.StatusCode == HttpStatusCode.Conflict
                    ? "Cette règle d'exclusion existe déjà."
                    : "Impossible d'enregistrer cette règle d'exclusion.";
                return (null, msg);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur CreateRegleExclusionPdfAsync : {ex.Message}");
                return (null, "Impossible de joindre le serveur.");
            }
        }

        public async Task<bool> SetRegleExclusionPdfActiveAsync(int id, bool estActive)
        {
            try
            {
                var response = await _httpClient.PatchAsJsonAsync($"api/regles-exclusion-pdf/{id}/active", estActive);
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur SetRegleExclusionPdfActiveAsync : {ex.Message}");
                return false;
            }
        }

        public async Task<bool> DeleteRegleExclusionPdfAsync(int id)
        {
            try
            {
                var response = await _httpClient.DeleteAsync($"api/regles-exclusion-pdf/{id}");
                return response.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Erreur DeleteRegleExclusionPdfAsync : {ex.Message}");
                return false;
            }
        }
    }
}
