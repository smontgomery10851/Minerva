using System.ComponentModel;
using System.Windows;
using System.Windows.Media.Animation;
using MahApps.Metro.Controls;
using Minerva.App.ViewModels;
using Minerva.Core.DTOs;

namespace Minerva.App;

public partial class MainWindow : MetroWindow
{
    private readonly AppSettings _settings;
    private MainViewModel? _vm;

    public MainWindow(AppSettings settings)
    {
        _settings = settings;
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_vm is not null)
            _vm.PropertyChanged -= OnVmPropertyChanged;

        _vm = e.NewValue as MainViewModel;

        if (_vm is not null)
            _vm.PropertyChanged += OnVmPropertyChanged;
    }

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.AegisIsOpen)) return;
        if (_vm?.AegisIsOpen == true)
            PlayAegisOpenAnimation();
    }

    private void PlayAegisOpenAnimation()
    {
        var sb = new Storyboard();

        var fadeIn = new DoubleAnimation(0, 1, new Duration(TimeSpan.FromSeconds(0.18)));
        Storyboard.SetTarget(fadeIn, AegisBackdrop);
        Storyboard.SetTargetProperty(fadeIn, new PropertyPath(OpacityProperty));
        sb.Children.Add(fadeIn);

        if (AegisPanel.RenderTransform is System.Windows.Media.TranslateTransform tt)
        {
            tt.Y = 320;
            var slideUp = new DoubleAnimation(320, 0, new Duration(TimeSpan.FromSeconds(0.25)))
            {
                EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }
            };
            Storyboard.SetTarget(slideUp, tt);
            Storyboard.SetTargetProperty(slideUp, new PropertyPath(System.Windows.Media.TranslateTransform.YProperty));
            sb.Children.Add(slideUp);
        }

        sb.Begin();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_settings.Ui.MinimizeToTray)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        Application.Current.Shutdown();
    }
}
