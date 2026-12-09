using TokenHound.App.UI.Graphics;

namespace TokenHound.App.Linux.UI.Graphics;

/// <summary>
/// Renders a provider's vector glyph (or fallback badge text) inside a compact <see cref="Gtk.DrawingArea"/>.
/// </summary>
internal sealed class ProviderGlyphWidget
{
    private readonly SvgPathGeometry? _geometry;
    private readonly string _fallbackBadge;
    private readonly double _glyphSize;

    public ProviderGlyphWidget(
        string? glyphKey,
        double glyphScale,
        string fallbackBadge,
        double size = 18.0)
    {

        _geometry = ProviderGlyphCatalog.TryGetGlyph(glyphKey);
        _fallbackBadge = fallbackBadge;
        _glyphSize = size * (glyphScale > 0.0 ? glyphScale : 1.0);

        var pixelSize = Math.Max(16, (int)Math.Ceiling(size + 4));
        Area = Gtk.DrawingArea.New();
        Area.SetSizeRequest(pixelSize, pixelSize);
        Area.SetValign(Gtk.Align.Center);
        Area.SetDrawFunc(Draw);
    }

    public Gtk.DrawingArea Area { get; }

    private void Draw(
        Gtk.DrawingArea area,
        Cairo.Context context,
        int width,
        int height)
    {

        var cx = width * 0.5;
        var cy = height * 0.5;

        if (_geometry is not null)
        {

            CairoGlyphRenderer.Draw(
                context,
                _geometry,
                cx,
                cy,
                _glyphSize,
                0.957,
                0.957,
                0.961,
                1.0
            );

            return;
        }

        context.Save();
        context.SetSourceRgb(0.957, 0.957, 0.961);
        context.SelectFontFace(
            "Sans",
            Cairo.FontSlant.Normal,
            Cairo.FontWeight.Bold
        );
        context.SetFontSize(11.0);
        context.TextExtents(_fallbackBadge, out var extents);

        var x = cx - (extents.Width * 0.5) - extents.XBearing;
        var y = cy - (extents.Height * 0.5) - extents.YBearing;
        context.MoveTo(x, y);
        context.ShowText(_fallbackBadge);
        context.Restore();
    }
}
