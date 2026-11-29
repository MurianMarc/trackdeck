using System.Windows;
using System.Windows.Media.Animation;

namespace TrackDeck;

internal static class Motion
{
    public static readonly DependencyProperty HighlightProperty = DependencyProperty.RegisterAttached(
        "Highlight", typeof(bool), typeof(Motion), new PropertyMetadata(false, UpdateHighlight));

    public static bool GetHighlight(DependencyObject target) => (bool)target.GetValue(HighlightProperty);
    public static void SetHighlight(DependencyObject target, bool value) => target.SetValue(HighlightProperty, value);

    private static void UpdateHighlight(DependencyObject target, DependencyPropertyChangedEventArgs change)
    {
        if (target is not UIElement element) return;
        double from = element.Opacity;
        double to = (bool)change.NewValue ? 1 : 0;
        element.BeginAnimation(UIElement.OpacityProperty, null);
        element.SetCurrentValue(UIElement.OpacityProperty, to);
        if (element is FrameworkElement { IsLoaded: true } && SystemParameters.ClientAreaAnimation)
            element.BeginAnimation(UIElement.OpacityProperty, Ease(from, to, 125));
    }

    internal static DoubleAnimation Ease(double from, double to, int milliseconds) =>
        new(from, to, TimeSpan.FromMilliseconds(milliseconds))
        {
            FillBehavior = FillBehavior.Stop,
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
}
