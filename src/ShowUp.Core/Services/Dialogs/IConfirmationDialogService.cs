namespace ShowUp.Services.Dialogs;

public enum DialogChoice
{
    Primary,
    Secondary,
    Cancel,
}

public interface IConfirmationDialogService
{
    /// <summary>A choice that destroys nothing. Name both answers, not Yes and No; <paramref name="decline"/> is the default button.</summary>
    Task<ConfirmationResult> ShowAsync(string title, string text, string confirm, string decline);

    /// <summary>Two actions and Cancel (the default button).</summary>
    Task<DialogChoice> ChooseAsync(string title, string text, string primary, string secondary);

    /// <summary>An irreversible action named by <paramref name="confirm"/>, and <paramref name="cancel"/> or else Cancel (the default button).</summary>
    Task<ConfirmationResult> ConfirmDestructiveAsync(string title, string text, string confirm, string? cancel = null);
}
