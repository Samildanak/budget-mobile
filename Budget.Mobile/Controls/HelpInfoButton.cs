namespace Budget.Mobile.Controls;

/// <summary>
/// Bouton pastille "?" réutilisable :
/// - Sur Windows : affiche une infobulle native au survol (ToolTipProperties) ET ouvre une pop-up détaillée au clic.
/// - Sur Android : ouvre la pop-up d'aide détaillée au toucher.
/// </summary>
public sealed class HelpInfoButton : Button
{
    public static readonly BindableProperty HelpTitleProperty = BindableProperty.Create(
        nameof(HelpTitle),
        typeof(string),
        typeof(HelpInfoButton),
        "Aide");

    public static readonly BindableProperty HelpTextProperty = BindableProperty.Create(
        nameof(HelpText),
        typeof(string),
        typeof(HelpInfoButton),
        string.Empty,
        propertyChanged: OnHelpTextChanged);

    public static readonly BindableProperty OnDarkBackgroundProperty = BindableProperty.Create(
        nameof(OnDarkBackground),
        typeof(bool),
        typeof(HelpInfoButton),
        false,
        propertyChanged: OnStyleVariantChanged);

    public string HelpTitle
    {
        get => (string)GetValue(HelpTitleProperty);
        set => SetValue(HelpTitleProperty, value);
    }

    public string HelpText
    {
        get => (string)GetValue(HelpTextProperty);
        set => SetValue(HelpTextProperty, value);
    }

    public bool OnDarkBackground
    {
        get => (bool)GetValue(OnDarkBackgroundProperty);
        set => SetValue(OnDarkBackgroundProperty, value);
    }

    public HelpInfoButton()
    {
        Text = "?";
        FontSize = 12;
        FontAttributes = FontAttributes.Bold;
        WidthRequest = 24;
        HeightRequest = 24;
        MinimumWidthRequest = 24;
        MinimumHeightRequest = 24;
        CornerRadius = 12;
        Padding = new Thickness(0);
        BorderWidth = 1;
        VerticalOptions = LayoutOptions.Center;
        HorizontalOptions = LayoutOptions.Center;

        ApplyVariantColors();
        Clicked += OnHelpClicked;
    }

    private static void OnHelpTextChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is HelpInfoButton btn && newValue is string text)
        {
            ToolTipProperties.SetText(btn, text);
        }
    }

    private static void OnStyleVariantChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is HelpInfoButton btn)
        {
            btn.ApplyVariantColors();
        }
    }

    private void ApplyVariantColors()
    {
        if (OnDarkBackground)
        {
            BackgroundColor = Color.FromArgb("#334155");
            BorderColor = Color.FromArgb("#64748B");
            TextColor = Colors.White;
        }
        else
        {
            BackgroundColor = Color.FromArgb("#EFF6FF");
            BorderColor = Color.FromArgb("#93C5FD");
            TextColor = Color.FromArgb("#1D4ED8");
        }
    }

    private async void OnHelpClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(HelpText))
            return;

        try
        {
            var title = string.IsNullOrWhiteSpace(HelpTitle) ? "Aide" : HelpTitle;
            if (Shell.Current != null)
            {
                await Shell.Current.DisplayAlert(title, HelpText, "Compris");
            }
            else if (Application.Current?.Windows.FirstOrDefault()?.Page is Page page)
            {
                await page.DisplayAlert(title, HelpText, "Compris");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Erreur affichage aide : {ex.Message}");
        }
    }
}
