using Budget.Mobile.Models;
using System.Net.Http.Json;

namespace Budget.Mobile.Services
{
    public class DepenseService
    {
        private readonly HttpClient _httpClient;

        public string? LastError { get; private set; }

        public DepenseService()
        {
            _httpClient = new HttpClient
            {
                BaseAddress = new Uri("https://budget-api-1072325117496.northamerica-northeast1.run.app/"),
                Timeout = TimeSpan.FromSeconds(30)
            };
        }

        public async Task<List<Depense>> GetDepensesAsync()
        {
            LastError = null;
            try
            {
                var depenses = await _httpClient.GetFromJsonAsync<List<Depense>>("api/depenses");
                return depenses ?? new List<Depense>();
            }
            catch (Exception ex)
            {
                LastError = "Impossible de joindre le serveur. Vérifiez votre connexion.";
                System.Diagnostics.Debug.WriteLine($"ERREUR API GetDepensesAsync : {ex.Message}");
                return new List<Depense>();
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
    }
}
