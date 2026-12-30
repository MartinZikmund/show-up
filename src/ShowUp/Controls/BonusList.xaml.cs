using ShowUp.Core.Storage;
using ShowUp.Core.ViewModels;

namespace ShowUp.Controls;

/// <summary>The last week's bonus workouts, with a way to remove one.</summary>
public sealed partial class BonusList : UserControl
{
    public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
        nameof(ViewModel), typeof(TodayViewModel), typeof(BonusList),
        new PropertyMetadata(null, (d, _) => ((BonusList)d).Bindings.Update()));

    public BonusList() => InitializeComponent();

    public TodayViewModel? ViewModel
    {
        get => (TodayViewModel?)GetValue(ViewModelProperty);
        set => SetValue(ViewModelProperty, value);
    }

    public Visibility NoBonuses(bool hasBonuses) => hasBonuses ? Visibility.Collapsed : Visibility.Visible;

    private void RemoveBonus_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is { } viewModel && ((FrameworkElement)sender).Tag is BonusWorkoutEntity bonus)
        {
            viewModel.RemoveBonusCommand.Execute(bonus);
        }
    }
}
