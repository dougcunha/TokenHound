using System;
using System.Windows;
using System.Windows.Media;

namespace TokenHound.App.UI.Controls;

/// <summary>Marks the elapsed share of a quota window over its usage bar.</summary>
public sealed class QuotaPaceMarker : FrameworkElement
{

    /// <summary>Identifies the elapsed fraction dependency property.</summary>
    public static readonly DependencyProperty FractionProperty = DependencyProperty.Register(
        nameof(Fraction),
        typeof(double?),
        typeof(QuotaPaceMarker),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender)
    );

    /// <summary>Gets or sets the elapsed share, or null to hide the marker.</summary>
    public double? Fraction
    {
        get => (double?)GetValue(FractionProperty);
        set => SetValue(FractionProperty, value);
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {

        if (Fraction is not { } fraction || ActualWidth < 2)
            return;

        var left = Math.Clamp(Math.Round(fraction * ActualWidth) - 1, 0, ActualWidth - 2);
        var bounds = new Rect(new Point(left, 0), new Size(2, ActualHeight));
        drawingContext.DrawRectangle(Brushes.White, null, bounds);
    }
}
