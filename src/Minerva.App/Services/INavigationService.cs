using Minerva.App.ViewModels;

namespace Minerva.App.Services;

public interface INavigationService
{
    void NavigateTo<TViewModel>() where TViewModel : ViewModelBase;
    void NavigateTo(Type viewModelType);
    ViewModelBase? CurrentViewModel { get; }
    event EventHandler<ViewModelBase>? Navigated;
}
