using System.Windows;
using System.Windows.Controls;
using Minerva.App.Models;

namespace Minerva.App.Controls;

public partial class LoreIcon : UserControl
{
    public static readonly DependencyProperty LoreTypeProperty =
        DependencyProperty.Register(nameof(LoreType), typeof(LoreType), typeof(LoreIcon),
            new PropertyMetadata(LoreType.Mens, OnLoreTypeChanged));

    public LoreType LoreType
    {
        get => (LoreType)GetValue(LoreTypeProperty);
        set => SetValue(LoreTypeProperty, value);
    }

    public LoreIcon()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplyTooltip();
    }

    private static void OnLoreTypeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var ctrl = (LoreIcon)d;
        if (ctrl.IsLoaded) ctrl.ApplyTooltip();
    }

    private void ApplyTooltip()
    {
        var entry = LoreContent.Get(LoreType);
        var content = new LoreTooltip
        {
            LoreName = entry.Name,
            Myth = entry.Myth,
            Feature = entry.Feature
        };

        var tooltip = new ToolTip
        {
            Background = System.Windows.Media.Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            HasDropShadow = true,
            Content = content
        };

        ToolTip = tooltip;
    }
}
