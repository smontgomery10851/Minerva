using Minerva.App.ViewModels;

namespace Minerva.App.Services;

public class NavigationService : INavigationService
{
    private readonly IServiceProvider _services;
    private ViewModelBase? _currentViewModel;

    public ViewModelBase? CurrentViewModel => _currentViewModel;
    public event EventHandler<ViewModelBase>? Navigated;

    public NavigationService(IServiceProvider services) => _services = services;

    public void NavigateTo<TViewModel>() where TViewModel : ViewModelBase =>
        NavigateTo(typeof(TViewModel));

    public void NavigateTo(Type viewModelType)
    {
        var vm = (ViewModelBase)_services.GetService(viewModelType)!;
        _currentViewModel?.OnNavigatedFromAsync();
        _currentViewModel = vm;
        vm.OnNavigatedToAsync();
        Navigated?.Invoke(this, vm);
    }
}
