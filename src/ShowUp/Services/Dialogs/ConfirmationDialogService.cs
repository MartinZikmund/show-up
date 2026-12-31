using ShowUp.Services.Localization;
using ShowUp.Services.Navigation;

namespace ShowUp.Services.Dialogs;

public sealed class ConfirmationDialogService : IConfirmationDialogService
{
    private readonly IDialogCoordinator _dialogCoordinator;
    private readonly IXamlRootProvider _xamlRootProvider;

    public ConfirmationDialogService(IDialogCoordinator dialogCoordinator, IXamlRootProvider xamlRootProvider)
    {
        _dialogCoordinator = dialogCoordinator ?? throw new ArgumentNullException(nameof(dialogCoordinator));
        _xamlRootProvider = xamlRootProvider ?? throw new ArgumentNullException(nameof(xamlRootProvider));
    }

    public async Task<ConfirmationResult> ShowAsync(string title, string text)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = text,
            PrimaryButtonText = Localizer.Instance.GetString("Yes"),
            SecondaryButtonText = Localizer.Instance.GetString("No"),
            DefaultButton = ContentDialogButton.Secondary,
            Resources = QuietDefaultButton(),
            XamlRoot = _xamlRootProvider.XamlRoot,
        };

        var result = await _dialogCoordinator.ShowAsync(dialog);
        return result == ContentDialogResult.Primary ? ConfirmationResult.Confirmed : ConfirmationResult.Denied;
    }

    public async Task<ConfirmationResult> ConfirmDestructiveAsync(string title, string text, string confirm, string? cancel = null)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = text,
            PrimaryButtonText = confirm,
            PrimaryButtonStyle = (Style)Application.Current.Resources["DestructiveButtonStyle"],
            CloseButtonText = cancel ?? Localizer.Instance.GetString("Cancel"),
            DefaultButton = ContentDialogButton.Close,
            Resources = QuietDefaultButton(),
            XamlRoot = _xamlRootProvider.XamlRoot,
        };

        var result = await _dialogCoordinator.ShowAsync(dialog);
        return result == ContentDialogResult.Primary ? ConfirmationResult.Confirmed : ConfirmationResult.Denied;
    }

    public async Task<DialogChoice> ChooseAsync(string title, string text, string primary, string secondary)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = text,
            PrimaryButtonText = primary,
            SecondaryButtonText = secondary,
            CloseButtonText = Localizer.Instance.GetString("Cancel"),
            DefaultButton = ContentDialogButton.Close,
            Resources = QuietDefaultButton(),
            XamlRoot = _xamlRootProvider.XamlRoot,
        };

        return await _dialogCoordinator.ShowAsync(dialog) switch
        {
            ContentDialogResult.Primary => DialogChoice.Primary,
            ContentDialogResult.Secondary => DialogChoice.Secondary,
            _ => DialogChoice.Cancel,
        };
    }

    // As the default, the safe button gets the focus and Enter; the quiet resources take the red accent off it.
    // Focusing it from Opened instead is a race: WinUI sets its own focus when the dialog loads, sometimes later.
    private static ResourceDictionary QuietDefaultButton() => new() { Source = new Uri("ms-appx:///Resources/QuietDefaultButton.xaml") };
}
