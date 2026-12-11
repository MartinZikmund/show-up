using ShowUp.Core.ViewModels;
using ShowUp.Views;

namespace ShowUp.Services.Dialogs;

public sealed class CatchUpPrompt(IDialogCoordinator dialogCoordinator, IXamlRootProvider xamlRootProvider, IStringLocalizer localizer) : ICatchUpPrompt
{
    public async Task<int?> AskAsync(string programName, int pastDays)
    {
        CatchUpDialogViewModel viewModel = new(pastDays);
        CatchUpDialog dialog = new(viewModel, localizer["CatchUpMessageFormat", viewModel.TodayDayNumber, programName])
        {
            XamlRoot = xamlRootProvider.XamlRoot,
        };

        var result = await dialogCoordinator.ShowAsync(dialog);
        return result == ContentDialogResult.Primary && viewModel.CanConfirm ? viewModel.DaysToMark : null;
    }
}
