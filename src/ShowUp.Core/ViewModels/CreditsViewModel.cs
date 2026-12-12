using ShowUp.Core.Playful;
using ShowUp.Services;

namespace ShowUp.Core.ViewModels;

/// <summary>Settings → About → Credits: the openly licensed works the app bundles.</summary>
public sealed class CreditsViewModel(IStringLocalizer localizer, ILauncherService launcher)
{
    public IReadOnlyList<CreditItemViewModel> Items { get; } =
        (CreditItemViewModel[])[.. Credits.All.Select(c => new CreditItemViewModel(c, localizer, launcher))];
}

public sealed partial class CreditItemViewModel(Credit credit, IStringLocalizer localizer, ILauncherService launcher)
{
    public string Name => credit.Name;

    public string Usage { get; } = localizer[credit.UsageKey].Value;

    /// <summary>"Google · CC BY 4.0".</summary>
    public string Attribution => $"{credit.Author} · {credit.LicenseName}";

    public string SourceLinkName { get; } = localizer["CreditSourceLinkName", credit.Name].Value;

    public string LicenseLinkName { get; } = localizer["CreditLicenseLinkName", credit.Name].Value;

    [RelayCommand]
    private Task OpenSourceAsync() => launcher.LaunchUriAsync(credit.Source);

    [RelayCommand]
    private Task OpenLicenseAsync() => launcher.LaunchUriAsync(credit.License);
}
