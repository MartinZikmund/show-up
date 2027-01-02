using AwesomeAssertions;
using ShowUp.Core.Services;
using ShowUp.Core.Tracking;
using ShowUp.Core.ViewModels;

namespace ShowUp.Core.Tests.ViewModels;

[TestClass]
public sealed class BreakDialogViewModelTests
{
    private static readonly DateOnly _today = new(2026, 11, 21);

    private static BreakDialogViewModel Create(int earliest = -7, int[]? missed = null, int earlier = 0, int earlierDays = 0, bool lenient = false) =>
        new(new BreakOffer(_today, _today.AddDays(earliest), earliest > 0 ? _today.AddDays(earliest) : _today, [.. (missed ?? []).Select(_today.AddDays)], earlier, earlierDays, lenient), new PassThroughLocalizer());

    [TestMethod]
    public void New_NothingPicked_CantStart()
    {
        var viewModel = Create();

        viewModel.CanConfirm.Should().BeFalse();
        viewModel.ShowsPlan.Should().BeFalse();
        viewModel.From.Should().Be(_today);
    }

    [TestMethod]
    [DataRow(BreakReason.Sick)]
    [DataRow(BreakReason.Away)]
    public void RealReason_FromToday_CanStartOpenEnded(BreakReason reason)
    {
        var viewModel = Create();

        viewModel.Reason = reason;

        viewModel.CanConfirm.Should().BeTrue();
        viewModel.NeedsWord.Should().BeFalse();
        viewModel.Answer.Should().Be(new BreakAnswer(_today, null));
    }

    private static BreakDialogViewModel CreateStruckOut(Func<DateOnly, DateOnly?, int> strikesLeft) =>
        new(new BreakOffer(_today, _today.AddDays(-4), _today, [_today.AddDays(-3), _today.AddDays(-2), _today.AddDays(-1)], 0, 0, true, strikesLeft), new PassThroughLocalizer());

    [TestMethod]
    public void StruckOut_StartsWithTheMissedDaysAndStillWantsTheUsersWord()
    {
        var viewModel = CreateStruckOut((_, _) => 0);
        viewModel.Reason = BreakReason.Sick;

        viewModel.From.Should().Be(_today.AddDays(-3));
        viewModel.KnowsReturn.Should().BeTrue();
        viewModel.FirstDayBack.Should().Be(_today);
        viewModel.CanConfirm.Should().BeFalse();

        viewModel.GivesWord = true;

        viewModel.Answer.Should().Be(new BreakAnswer(_today.AddDays(-3), _today.AddDays(-1)));
        viewModel.ForgivesOneAWeek.Should().BeFalse("the program has ended, a grace day doesn't help any more");
    }

    [TestMethod]
    public void StruckOut_BreakLeavesThreeStrikes_CantKeepTheProgram()
    {
        var viewModel = CreateStruckOut((from, until) => from == _today.AddDays(-3) && until is null ? 2 : 3);
        viewModel.Reason = BreakReason.Sick;
        viewModel.GivesWord = true;

        viewModel.StaysStruckOut.Should().BeTrue();
        viewModel.CanConfirm.Should().BeFalse();

        viewModel.KnowsReturn = false;
        viewModel.GivesWord = true;

        viewModel.StaysStruckOut.Should().BeFalse();
        viewModel.CanConfirm.Should().BeTrue();
    }

    [TestMethod]
    public void NotFeelingLikeIt_GetsNoBreak()
    {
        var viewModel = Create();

        viewModel.Reason = BreakReason.NotFeelingLikeIt;

        viewModel.CanConfirm.Should().BeFalse();
        viewModel.ShowsPlan.Should().BeFalse();
        viewModel.ShowsPepTalk.Should().BeTrue();
        viewModel.Answer.Should().BeNull();
    }

    [TestMethod]
    public void BackdatedOverMissedWorkouts_NeedsTheUsersWord()
    {
        var viewModel = Create(missed: [-3, -2, -1]);
        viewModel.Reason = BreakReason.Sick;

        viewModel.From = _today.AddDays(-2);

        viewModel.MissedText.Should().StartWith("BreakMissed_");
        viewModel.WordText.Should().Be("BreakWordSick");
        viewModel.CanConfirm.Should().BeFalse();
        viewModel.GivesWord = true;
        viewModel.CanConfirm.Should().BeTrue();
    }

    [TestMethod]
    public void GivenWord_DaysOrReasonChange_IsAskedAgain()
    {
        var viewModel = Create(missed: [-3, -2, -1]);
        viewModel.Reason = BreakReason.Sick;
        viewModel.From = _today.AddDays(-2);
        viewModel.GivesWord = true;

        viewModel.From = _today.AddDays(-3);
        viewModel.GivesWord.Should().BeFalse();

        viewModel.GivesWord = true;
        viewModel.Reason = BreakReason.Away;
        viewModel.GivesWord.Should().BeFalse();
        viewModel.WordText.Should().Be("BreakWordAway");
    }

    [TestMethod]
    public void BackToday_EndsTheBreakYesterday()
    {
        var viewModel = Create(missed: [-2, -1]);
        viewModel.Reason = BreakReason.Sick;
        viewModel.From = _today.AddDays(-2);

        viewModel.KnowsReturn = true;

        viewModel.FirstDayBack.Should().Be(_today);
        viewModel.GivesWord = true;
        viewModel.Answer.Should().Be(new BreakAnswer(_today.AddDays(-2), _today.AddDays(-1)));
    }

    [TestMethod]
    public void FirstDayBack_StaysBehindTheStart()
    {
        var viewModel = Create();
        viewModel.Reason = BreakReason.Away;
        viewModel.KnowsReturn = true;

        viewModel.FirstDayBack.Should().Be(_today.AddDays(1));
        viewModel.FirstDayBack = _today.AddDays(-4);
        viewModel.FirstDayBack.Should().Be(_today.AddDays(1));
    }

    [TestMethod]
    public void EarlierBreaks_AreMentioned()
    {
        Create().EarlierText.Should().BeEmpty();
        Create(earlier: 2, earlierDays: 9).EarlierText.Should().Be("BreakEarlier_Other(2,9)");
    }

    [TestMethod]
    public void FromDays_NewestFirst_PickTheStart()
    {
        var viewModel = Create(earliest: -2);
        viewModel.FromDays.Should().HaveCount(3).And.StartWith(["BreakToday", "BreakYesterday"]);

        viewModel.FromIndex = 2;
        viewModel.From.Should().Be(_today.AddDays(-2));

        viewModel.FromIndex = -1;
        viewModel.From.Should().Be(_today.AddDays(-2), "a list without a selection picks nothing");
    }

    [TestMethod]
    public void TodayAlreadyCrossed_StartsTomorrow() => Create(earliest: 1).From.Should().Be(_today.AddDays(1));
}
