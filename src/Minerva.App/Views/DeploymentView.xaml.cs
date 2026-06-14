using System.Windows;
using System.Windows.Controls;

namespace Minerva.App.Views;

public partial class DeploymentView : UserControl
{
    public DeploymentView() => InitializeComponent();

    private void OnFilterAll(object sender, RoutedEventArgs e)    => SetFilter(0);
    private void OnFilterFailed(object sender, RoutedEventArgs e)  => SetFilter(1);
    private void OnFilterRunning(object sender, RoutedEventArgs e) => SetFilter(2);

    private void SetFilter(int value)
    {
        if (DataContext is ViewModels.DeploymentViewModel vm)
            vm.SelectedFilter = value;
    }
}
