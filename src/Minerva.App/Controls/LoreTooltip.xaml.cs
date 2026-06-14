using System.Windows;
using System.Windows.Controls;

namespace Minerva.App.Controls;

public partial class LoreTooltip : UserControl
{
    public static readonly DependencyProperty LoreNameProperty =
        DependencyProperty.Register(nameof(LoreName), typeof(string), typeof(LoreTooltip),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty MythProperty =
        DependencyProperty.Register(nameof(Myth), typeof(string), typeof(LoreTooltip),
            new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty FeatureProperty =
        DependencyProperty.Register(nameof(Feature), typeof(string), typeof(LoreTooltip),
            new PropertyMetadata(string.Empty));

    public string LoreName
    {
        get => (string)GetValue(LoreNameProperty);
        set => SetValue(LoreNameProperty, value);
    }

    public string Myth
    {
        get => (string)GetValue(MythProperty);
        set => SetValue(MythProperty, value);
    }

    public string Feature
    {
        get => (string)GetValue(FeatureProperty);
        set => SetValue(FeatureProperty, value);
    }

    public LoreTooltip() => InitializeComponent();
}
