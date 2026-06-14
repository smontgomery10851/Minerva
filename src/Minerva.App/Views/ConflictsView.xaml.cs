using System.Windows.Controls;
using Minerva.App.ViewModels;

namespace Minerva.App.Views;

public partial class ConflictsView : UserControl
{
    public ConflictsView() => InitializeComponent();

    private void OnFileListSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (e.AddedItems.Count > 0
            && e.AddedItems[0] is ConflictFileViewModel file
            && DataContext is ConflictsViewModel vm)
        {
            vm.SelectFileCommand.Execute(file);
        }
    }
}
