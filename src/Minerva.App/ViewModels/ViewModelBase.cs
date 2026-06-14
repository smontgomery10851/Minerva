using CommunityToolkit.Mvvm.ComponentModel;

namespace Minerva.App.ViewModels;

public abstract class ViewModelBase : ObservableObject
{
    public virtual Task OnNavigatedToAsync() => Task.CompletedTask;
    public virtual Task OnNavigatedFromAsync() => Task.CompletedTask;
}
