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
    [DataRow(0)]
    [DataRow(11)]
    [DataRow(double.NaN)]
    [DataRow(2.5)]
    public void UpTo_OutOfRangeOrNotWhole_CannotConfirm(double day)
    {
        CatchUpDialogViewModel viewModel = new(10) { Choice = CatchUpChoice.UpTo };

        viewModel.UpToDay = day;

        viewModel.CanConfirm.Should().BeFalse();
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
