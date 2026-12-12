using ShowUp.Core.Catalog;
using ShowUp.Core.ViewModels;
using ShowUp.Views;

namespace ShowUp.Services.Dialogs;

public sealed class FinishedProgramDialogService(
    IDialogCoordinator dialogCoordinator,
    IXamlRootProvider xamlRootProvider,
    ICatalogService catalog,
    IStringLocalizer localizer,
    TimeProvider time) : IFinishedProgramDialog
{
    public async Task<FinishedProgramEntry?> ShowAsync()
    {
        var today = DateOnly.FromDateTime(time.GetLocalNow().DateTime);
        FinishedProgramDialogViewModel viewModel = new((await catalog.GetCatalogAsync()).Programs, track => catalog.GetTrackDays(track).Count, today, localizer);
        FinishedProgramDialog dialog = new(viewModel) { XamlRoot = xamlRootProvider.XamlRoot };

        var result = await dialogCoordinator.ShowAsync(dialog);
        return result == ContentDialogResult.Primary && viewModel.CanSave ? viewModel.ToEntry() : null;
    }
}
