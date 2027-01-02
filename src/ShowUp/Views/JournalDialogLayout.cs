namespace ShowUp.Views;

/// <summary>Sizes the notes and results dialogs: a full-height sheet below 640 px, a ~480 px dialog above.</summary>
internal static class JournalDialogLayout
{
    private const double WideWidth = 640;

    // A 480 px dialog less the dialog's own 24 px padding each side.
    private const double ContentWidth = 432;

    // Loading, not Loaded: once the dialog was laid out, going full size leaves its buttons where they were.
    public static void Apply(ContentDialog dialog, StackPanel content) => dialog.Loading += (_, _) => Update(dialog, content);

    private static void Update(ContentDialog dialog, StackPanel content)
    {
        var narrow = (dialog.XamlRoot?.Size.Width ?? WideWidth) < WideWidth;
        dialog.FullSizeDesired = narrow;
        content.Width = narrow ? double.NaN : ContentWidth + content.Padding.Right;
    }
}
