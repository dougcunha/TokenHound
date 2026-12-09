using System.ComponentModel;
using TokenHound.App.Linux.UI.Graphics;
using TokenHound.App.Presentation;
using TokenHound.App.UI.Graphics;
using TokenHound.App.ViewModels;
using TokenHound.Core.Models;

namespace TokenHound.App.Linux.UI;

/// <summary>
/// Renders a live <see cref="ProviderRingViewModel"/> using Cairo inside a scaled <see cref="Gtk.DrawingArea"/>.
/// </summary>
internal sealed class ProviderRingWidget : IDisposable
{
    public const double BASE_SIZE = 44.0;

    private const double BASE_RADIUS = 18.0;
    private const double BASE_STROKE = 3.0;
    private const double BASE_GLYPH_SIZE = 18.0;

    private readonly ProviderRingViewModel _viewModel;
    private double _pulseOpacity = 1.0;
    private bool _disposed;

    public ProviderRingWidget(ProviderRingViewModel viewModel)
    {

        ArgumentNullException.ThrowIfNull(viewModel);

        _viewModel = viewModel;
        Area = Gtk.DrawingArea.New();
        Area.HasTooltip = true;
        Area.OnQueryTooltip += OnQueryTooltip;
        Area.SetDrawFunc(Draw);

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        RefreshScale();
    }

    public Gtk.DrawingArea Area { get; }

    public string ProviderId
        => _viewModel.ProviderId;

    public bool IsBusy
        => _viewModel.IsBusy;

    public void RefreshScale()
    {

        if (_disposed)
            return;

        var pixelSize = Math.Max(28, (int)Math.Round(BASE_SIZE * HudScale.Current.Factor));
        Area.SetSizeRequest(pixelSize, pixelSize);
        Area.QueueDraw();
    }

    public void SetPulseOpacity(double opacity)
    {

        if (_disposed || !_viewModel.IsBusy)
            return;

        _pulseOpacity = Math.Clamp(opacity, 0.25, 1.0);
        Area.QueueDraw();
    }

    /// <inheritdoc />
    public void Dispose()
    {

        if (_disposed)
            return;

        _disposed = true;
        Area.OnQueryTooltip -= OnQueryTooltip;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
    }

    private bool OnQueryTooltip(Gtk.Widget sender, Gtk.Widget.QueryTooltipSignalArgs args)
    {

        if (_disposed)
            return false;

        args.Tooltip.SetCustom(TooltipCardWidget.Build(_viewModel));

        return true;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {

        if (!_disposed)
            Area.QueueDraw();
    }

    private void Draw(
        Gtk.DrawingArea area,
        Cairo.Context context,
        int width,
        int height)
    {

        var scale = HudScale.Current.Factor;
        var centerX = width * 0.5;
        var centerY = height * 0.5;
        var overallAlpha = _viewModel.Status is ProviderStatus.Stale or ProviderStatus.NotRunning ? 0.5 : 1.0;
        var accent = ResolveStatusColor(_viewModel.Status, _viewModel.UsedFraction);

        DrawTrackAndArc(
            context,
            centerX,
            centerY,
            scale,
            accent,
            overallAlpha
        );
        DrawCenterMark(context, centerX, centerY, scale, overallAlpha);
        DrawCornerAndBusyDots(
            context,
            centerX,
            width,
            height,
            scale,
            accent,
            overallAlpha
        );
    }

    private void DrawTrackAndArc(
        Cairo.Context context,
        double centerX,
        double centerY,
        double scale,
        (double R, double G, double B) accent,
        double overallAlpha)
    {

        var radius = BASE_RADIUS * scale;
        var stroke = BASE_STROKE * scale;
        var fraction = _viewModel.UsedFraction;

        if (fraction is > 0.0)
        {

            context.Save();
            context.SetSourceRgba(0.153, 0.153, 0.165, overallAlpha);
            context.LineWidth = stroke;
            context.Arc(centerX, centerY, radius, 0.0, Math.PI * 2.0);
            context.Stroke();
            context.Restore();

            var clamped = Math.Clamp(fraction.Value, 0.0, 1.0);
            var startAngle = -Math.PI * 0.5;
            var endAngle = startAngle + (Math.PI * 2.0 * clamped);

            context.Save();
            context.SetSourceRgba(accent.R, accent.G, accent.B, overallAlpha);
            context.LineWidth = stroke;
            context.LineCap = Cairo.LineCap.Round;
            context.Arc(
                centerX,
                centerY,
                radius,
                startAngle,
                endAngle
            );
            context.Stroke();
            context.Restore();

            return;
        }

        context.Save();
        context.SetSourceRgba(accent.R, accent.G, accent.B, overallAlpha);
        context.LineWidth = stroke;
        context.SetDash([9.0 * scale, 6.0 * scale], 0.0);
        context.Arc(
            centerX,
            centerY,
            radius,
            0.0,
            Math.PI * 2.0
        );
        context.Stroke();
        context.Restore();
    }

    private void DrawCenterMark(
        Cairo.Context context,
        double centerX,
        double centerY,
        double scale,
        double overallAlpha)
    {

        var geometry = ProviderGlyphCatalog.TryGetGlyph(_viewModel.GlyphKey);

        if (geometry is not null)
        {

            var glyphScale = _viewModel.GlyphScale > 0.0 ? _viewModel.GlyphScale : 1.0;
            var targetSize = BASE_GLYPH_SIZE * glyphScale * scale;

            CairoGlyphRenderer.Draw(
                context,
                geometry,
                centerX,
                centerY,
                targetSize,
                0.957,
                0.957,
                0.961,
                overallAlpha
            );

            return;
        }

        var badge = _viewModel.ProviderBadge;

        if (string.IsNullOrWhiteSpace(badge))
            return;

        context.Save();
        context.SetSourceRgba(0.957, 0.957, 0.961, overallAlpha);
        context.SelectFontFace("Sans", Cairo.FontSlant.Normal, Cairo.FontWeight.Bold);
        context.SetFontSize(13.0 * scale);
        context.TextExtents(badge, out var extents);

        var textX = centerX - (extents.Width * 0.5) - extents.XBearing;
        var textY = centerY - (extents.Height * 0.5) - extents.YBearing;

        context.MoveTo(textX, textY);
        context.ShowText(badge);
        context.Restore();
    }

    private void DrawCornerAndBusyDots(
        Cairo.Context context,
        double centerX,
        int width,
        int height,
        double scale,
        (double R, double G, double B) accent,
        double overallAlpha)
    {

        if (!(_viewModel.UsedFraction is > 0.0))
        {

            context.Save();
            context.SetSourceRgba(accent.R, accent.G, accent.B, overallAlpha);
            context.Arc(
                width - (8.0 * scale),
                height - (8.0 * scale),
                3.0 * scale,
                0.0,
                Math.PI * 2.0
            );
            context.Fill();
            context.Restore();
        }

        if (!_viewModel.IsBusy)
            return;

        context.Save();
        context.SetSourceRgba(accent.R, accent.G, accent.B, _pulseOpacity * overallAlpha);
        context.Arc(
            centerX,
            height - (7.0 * scale),
            3.0 * scale,
            0.0,
            Math.PI * 2.0
        );
        context.Fill();
        context.Restore();
    }

    private static (double R, double G, double B) ResolveStatusColor(
        ProviderStatus status,
        double? fraction)
        => status switch
        {
            ProviderStatus.NeedsAuth => (0.545, 0.361, 0.965),
            ProviderStatus.Stale or ProviderStatus.NotRunning => (0.420, 0.447, 0.502),
            ProviderStatus.RateLimited or ProviderStatus.AccessDenied => (0.937, 0.267, 0.267),
            _ when fraction >= 0.90 => (0.937, 0.267, 0.267),
            _ when fraction >= 0.70 => (0.961, 0.620, 0.043),
            _ => (0.063, 0.725, 0.506)
        };
}
