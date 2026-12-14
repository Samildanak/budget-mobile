using Budget.Mobile.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Budget.Mobile.ViewModels;

public partial class ApiKeyViewModel : ObservableObject
{
    private readonly ApiKeyStorageService _apiKeyStorage;
    private readonly DepenseService _depenseService;

    [ObservableProperty] private string _apiKeyInput = string.Empty;
    [ObservableProperty] private bool _isPasswordMasked = true;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _hasSavedKey;
    [ObservableProperty] private string _messageErreur = string.Empty;
    [ObservableProperty] private string _messageSucces = string.Empty;

    public bool IsNotBusy => !IsBusy;
    public bool HasErreur => !string.IsNullOrWhiteSpace(MessageErreur);
    public bool HasSucces => !string.IsNullOrWhiteSpace(MessageSucces);
    public string ToggleMaskText => IsPasswordMasked ? "👁️" : "🙈";
    public string BoutonValiderTexte => HasSavedKey ? "Mettre à jour la clé API" : "Vérifier et enregistrer";

    public ApiKeyViewModel(ApiKeyStorageService apiKeyStorage, DepenseService depenseService)
    {
        _apiKeyStorage = apiKeyStorage;
        _depenseService = depenseService;
    }

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(IsNotBusy));
    partial void OnMessageErreurChanged(string value) => OnPropertyChanged(nameof(HasErreur));
    partial void OnMessageSuccesChanged(string value) => OnPropertyChanged(nameof(HasSucces));
    partial void OnIsPasswordMaskedChanged(bool value) => OnPropertyChanged(nameof(ToggleMaskText));
    partial void OnHasSavedKeyChanged(bool value) => OnPropertyChanged(nameof(BoutonValiderTexte));

    [RelayCommand]
    public async Task ChargerEtatAsync()
    {
        HasSavedKey = await _apiKeyStorage.HasApiKeyAsync();
    }

    [RelayCommand]
    private void ToggleMask()
    {
        IsPasswordMasked = !IsPasswordMasked;
    }

    [RelayCommand]
    private async Task VerifierEtEnregistrerAsync()
    {
        if (IsBusy) return;

        MessageErreur = string.Empty;
        MessageSucces = string.Empty;

        var candidate = (ApiKeyInput ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(candidate))
        {
            MessageErreur = "Veuillez saisir votre clé API.";
            return;
        }

        IsBusy = true;
        try
        {
            var (status, message) = await _depenseService.VerifyApiKeyAsync(candidate);

            if (status != ApiKeyVerificationStatus.Valid)
            {
                MessageErreur = message;
                return;
            }

            await _apiKeyStorage.SetApiKeyAsync(candidate);
            HasSavedKey = true;
            ApiKeyInput = string.Empty;
            MessageSucces = "Clé API vérifiée et enregistrée de manière chiffrée.";

            await Task.Delay(350);
            await Shell.Current.GoToAsync("//DashboardPage");
        }
        catch (Exception ex)
        {
            MessageErreur = $"Impossible d'enregistrer la clé : {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task EffacerCleAsync()
    {
        if (IsBusy || !HasSavedKey) return;

        bool confirmer = await Shell.Current.DisplayAlert(
            "Effacer la clé API",
            "Voulez-vous supprimer la clé API enregistrée sur cet appareil ? Vous devrez la saisir de nouveau pour accéder à vos données.",
            "Effacer",
            "Annuler");

        if (!confirmer) return;

        await _apiKeyStorage.ClearApiKeyAsync();
        HasSavedKey = false;
        ApiKeyInput = string.Empty;
        MessageErreur = string.Empty;
        MessageSucces = "Clé API effacée de cet appareil.";
    }
}
