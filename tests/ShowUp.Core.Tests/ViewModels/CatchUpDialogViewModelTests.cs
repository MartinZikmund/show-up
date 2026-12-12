using AwesomeAssertions;
using ShowUp.Core.ViewModels;

namespace ShowUp.Core.Tests.ViewModels;

[TestClass]
public sealed class CatchUpDialogViewModelTests
{
    [TestMethod]
    public void Defaults_MarkEveryDayBeforeToday()
    {
        CatchUpDialogViewModel viewModel = new(14);

        viewModel.Choice.Should().Be(CatchUpChoice.All);
        viewModel.UpToDay.Should().Be(14, "yesterday is day 14");
        viewModel.CanConfirm.Should().BeTrue();
        viewModel.DaysToMark.Should().Be(14);
        viewModel.TodayDayNumber.Should().Be(15);
    }

    [TestMethod]
    [DataRow(CatchUpChoice.All, 10)]
    [DataRow(CatchUpChoice.UpTo, 4)]
    [DataRow(CatchUpChoice.None, 0)]
    public void DaysToMark_FollowsTheChoice(CatchUpChoice choice, int expected)
    {
        CatchUpDialogViewModel viewModel = new(10) { UpToDay = 4 };

        viewModel.Choice = choice;

        viewModel.DaysToMark.Should().Be(expected);
    }

    [TestMethod]
    public void UpTo_Cleared_CannotConfirm()
    {
        CatchUpDialogViewModel viewModel = new(10) { Choice = CatchUpChoice.UpTo };

        viewModel.UpToDay = double.NaN;

        viewModel.CanConfirm.Should().BeFalse();
    }

    [TestMethod]
    [DataRow(2.5, 3)]
    [DataRow(2.4, 2)]
    [DataRow(0.0, 1)]
    [DataRow(-3.0, 1)]
    [DataRow(11.0, 10)]
    [DataRow(9.5, 10)]
    public void UpToDay_Typed_IsTheWholeDayTheBoxShows(double typed, int expected)
    {
        CatchUpDialogViewModel viewModel = new(10);

        viewModel.UpToDay = typed;

        viewModel.UpToDay.Should().Be(expected);
        viewModel.Choice.Should().Be(CatchUpChoice.UpTo);
        viewModel.CanConfirm.Should().BeTrue();
        viewModel.DaysToMark.Should().Be(expected);
    }

    [TestMethod]
    public void UpToDay_Edited_PicksUpTo()
    {
        CatchUpDialogViewModel viewModel = new(10);

        viewModel.UpToDay = 3;

        viewModel.Choice.Should().Be(CatchUpChoice.UpTo);
        viewModel.DaysToMark.Should().Be(3);
    }
}
