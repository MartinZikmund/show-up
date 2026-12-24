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
            XamlRoot = _xamlRootProvider.XamlRoot,
        };

        var result = await _dialogCoordinator.ShowAsync(dialog);
        return result == ContentDialogResult.Primary ? ConfirmationResult.Confirmed : ConfirmationResult.Denied;
    }

    public async Task<ConfirmationResult> ConfirmDestructiveAsync(string title, string text, string confirm)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = text,
            PrimaryButtonText = confirm,
            PrimaryButtonStyle = (Style)Application.Current.Resources["DestructiveButtonStyle"],
            CloseButtonText = Localizer.Instance.GetString("Cancel"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = _xamlRootProvider.XamlRoot,
        };
        KeepCancelNeutral(dialog);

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
            XamlRoot = _xamlRootProvider.XamlRoot,
        };

        KeepCancelNeutral(dialog);

        return await _dialogCoordinator.ShowAsync(dialog) switch
        {
            ContentDialogResult.Primary => DialogChoice.Primary,
            ContentDialogResult.Secondary => DialogChoice.Secondary,
            _ => DialogChoice.Cancel,
        };
    }

    // A default button gets the accent style (red in this app), and the safe button shouldn't be the loud one.
    // So no default button: the Cancel button takes focus instead, which keeps Enter and Space on it.
    private static void KeepCancelNeutral(ContentDialog dialog)
    {
        dialog.DefaultButton = ContentDialogButton.None;
        dialog.Opened += (_, _) => FindCloseButton(dialog)?.Focus(FocusState.Programmatic);
    }

    private static Button? FindCloseButton(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Button { Name: "CloseButton" } button)
            {
                return button;
            }

            if (FindCloseButton(child) is { } found)
            {
                return found;
            }
        }

        return null;
    }
}
