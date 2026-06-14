using System.Windows;
using System.Windows.Controls;
using Minerva.App.ViewModels;

namespace Minerva.App.Views;

public partial class GitButlerView : UserControl
{
    public GitButlerView() => InitializeComponent();

    private void OnBranchFilterAll(object sender, RoutedEventArgs e)
    {
        if (DataContext is GitButlerViewModel vm) vm.SelectedBranchFilter = 0;
    }

    private void OnBranchFilterStale(object sender, RoutedEventArgs e)
    {
        if (DataContext is GitButlerViewModel vm) vm.SelectedBranchFilter = 1;
    }

    private void OnBranchFilterMerged(object sender, RoutedEventArgs e)
    {
        if (DataContext is GitButlerViewModel vm) vm.SelectedBranchFilter = 2;
    }
}
