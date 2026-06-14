using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Minerva.App.Controls;

public partial class PulsingDot : UserControl
{
    public static readonly DependencyProperty DotColorProperty =
        DependencyProperty.Register(nameof(DotColor), typeof(Brush), typeof(PulsingDot),
            new PropertyMetadata(Brushes.LimeGreen));

    public static readonly DependencyProperty SizeProperty =
        DependencyProperty.Register(nameof(Size), typeof(double), typeof(PulsingDot),
            new PropertyMetadata(10.0));

    public static readonly DependencyProperty IsPulsingProperty =
        DependencyProperty.Register(nameof(IsPulsing), typeof(bool), typeof(PulsingDot),
            new PropertyMetadata(true, OnIsPulsingChanged));

    public Brush DotColor
    {
        get => (Brush)GetValue(DotColorProperty);
        set => SetValue(DotColorProperty, value);
    }

    public double Size
    {
        get => (double)GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    public bool IsPulsing
    {
        get => (bool)GetValue(IsPulsingProperty);
        set => SetValue(IsPulsingProperty, value);
    }

    private Storyboard? _storyboard;

    public PulsingDot()
    {
        InitializeComponent();
        Loaded += (_, _) => { if (IsPulsing) StartPulse(); };
    }

    private void StartPulse()
    {
        _storyboard?.Stop(this);
        _storyboard = new Storyboard { RepeatBehavior = RepeatBehavior.Forever };

        var anim = new DoubleAnimation(1.0, 0.25, new Duration(TimeSpan.FromSeconds(1.1)))
        {
            AutoReverse = true,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };

        Storyboard.SetTargetName(anim, "Dot");
        Storyboard.SetTargetProperty(anim, new PropertyPath(OpacityProperty));
        _storyboard.Children.Add(anim);
        _storyboard.Begin(this, true);
    }

    private void StopPulse()
    {
        _storyboard?.Stop(this);
        Dot.Opacity = 1.0;
    }

    private static void OnIsPulsingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var ctrl = (PulsingDot)d;
        if (!ctrl.IsLoaded) return;
        if ((bool)e.NewValue) ctrl.StartPulse();
        else ctrl.StopPulse();
    }
}
