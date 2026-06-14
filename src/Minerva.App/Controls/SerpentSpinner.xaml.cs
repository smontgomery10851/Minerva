using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Minerva.App.Controls;

public partial class SerpentSpinner : UserControl
{
    public static readonly DependencyProperty ArcColorProperty =
        DependencyProperty.Register(nameof(ArcColor), typeof(Brush), typeof(SerpentSpinner),
            new PropertyMetadata(new SolidColorBrush(Color.FromRgb(0xF5, 0x9E, 0x0B))));

    public static readonly DependencyProperty SpinSizeProperty =
        DependencyProperty.Register(nameof(SpinSize), typeof(double), typeof(SerpentSpinner),
            new PropertyMetadata(22.0));

    public static readonly DependencyProperty IsSpinningProperty =
        DependencyProperty.Register(nameof(IsSpinning), typeof(bool), typeof(SerpentSpinner),
            new PropertyMetadata(true, OnIsSpinningChanged));

    public Brush ArcColor
    {
        get => (Brush)GetValue(ArcColorProperty);
        set => SetValue(ArcColorProperty, value);
    }

    public double SpinSize
    {
        get => (double)GetValue(SpinSizeProperty);
        set => SetValue(SpinSizeProperty, value);
    }

    public bool IsSpinning
    {
        get => (bool)GetValue(IsSpinningProperty);
        set => SetValue(IsSpinningProperty, value);
    }

    private RotateTransform? _spinTransform;
    private Storyboard? _storyboard;

    public SerpentSpinner()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        var size = SpinSize;
        SpinCanvas.Width = size;
        SpinCanvas.Height = size;

        var stroke = size > 20 ? 2.5 : 2.0;
        var r = size / 2 - stroke;
        var cx = size / 2;
        var cy = size / 2;

        // Dim track — full circle
        var track = new Ellipse
        {
            Width = r * 2,
            Height = r * 2,
            Stroke = ArcColor,
            StrokeThickness = stroke,
            Opacity = 0.12
        };
        Canvas.SetLeft(track, cx - r);
        Canvas.SetTop(track, cy - r);
        SpinCanvas.Children.Add(track);

        // 270° arc: top → left, clockwise
        var start = new Point(cx, cy - r);
        var end = new Point(cx - r, cy);

        var figure = new PathFigure { StartPoint = start, IsClosed = false };
        figure.Segments.Add(new ArcSegment(
            end, new Size(r, r), 0, true, SweepDirection.Clockwise, true));

        var geo = new PathGeometry();
        geo.Figures.Add(figure);

        _spinTransform = new RotateTransform(0, cx, cy);
        var arc = new Path
        {
            Stroke = ArcColor,
            StrokeThickness = stroke,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Data = geo,
            RenderTransform = _spinTransform
        };
        SpinCanvas.Children.Add(arc);

        if (IsSpinning) StartSpin();
    }

    private void StartSpin()
    {
        if (_spinTransform == null) return;
        _storyboard?.Stop();
        _storyboard = new Storyboard { RepeatBehavior = RepeatBehavior.Forever };

        var anim = new DoubleAnimation(0, 360, new Duration(TimeSpan.FromSeconds(1.1)));
        Storyboard.SetTarget(anim, _spinTransform);
        Storyboard.SetTargetProperty(anim, new PropertyPath(RotateTransform.AngleProperty));
        _storyboard.Children.Add(anim);
        _storyboard.Begin();
    }

    private void StopSpin()
    {
        _storyboard?.Stop();
        if (_spinTransform != null) _spinTransform.Angle = 0;
    }

    private static void OnIsSpinningChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var ctrl = (SerpentSpinner)d;
        if (!ctrl.IsLoaded) return;
        if ((bool)e.NewValue) ctrl.StartSpin();
        else ctrl.StopSpin();
    }
}
