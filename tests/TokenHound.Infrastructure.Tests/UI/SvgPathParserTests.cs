using AwesomeAssertions;
using TokenHound.App.UI.Graphics;
using Xunit;

namespace TokenHound.Infrastructure.Tests.UI;

/// <summary>
/// Verifies vector path parsing and bounding-box calculation across all provider glyphs.
/// </summary>
public sealed class SvgPathParserTests
{
    /// <summary>
    /// Verifies every registered provider glyph parses cleanly with finite non-zero dimensions.
    /// </summary>
    [Fact]
    public void ProviderGlyphCatalog_AllKeys_ParseWithValidBounds()
    {

        ProviderGlyphCatalog.AllKeys.Should().HaveCount(10);

        foreach (var key in ProviderGlyphCatalog.AllKeys)
        {

            var geometry = ProviderGlyphCatalog.TryGetGlyph(key);

            geometry.Should().NotBeNull();
            geometry!.Commands.Count.Should().BeGreaterThan(0);
            double.IsFinite(geometry.Width).Should().BeTrue();
            double.IsFinite(geometry.Height).Should().BeTrue();
            geometry.Width.Should().BeGreaterThan(0);
            geometry.Height.Should().BeGreaterThan(0);
        }
    }

    /// <summary>
    /// Verifies <c>F0</c> and <c>F1</c> prefixes map to EvenOdd and NonZero fill rules respectively.
    /// </summary>
    [Fact]
    public void TryGetGlyph_PreservesVendorFillRules()
    {

        ProviderGlyphCatalog.TryGetGlyph("Glyph.Claude")!.FillRule.Should().Be(SvgFillRule.EvenOdd);
        ProviderGlyphCatalog.TryGetGlyph("Glyph.Codex")!.FillRule.Should().Be(SvgFillRule.EvenOdd);
        ProviderGlyphCatalog.TryGetGlyph("Glyph.Opencode")!.FillRule.Should().Be(SvgFillRule.EvenOdd);

        ProviderGlyphCatalog.TryGetGlyph("Glyph.Copilot")!.FillRule.Should().Be(SvgFillRule.NonZero);
        ProviderGlyphCatalog.TryGetGlyph("Glyph.Grok")!.FillRule.Should().Be(SvgFillRule.NonZero);
        ProviderGlyphCatalog.TryGetGlyph("Glyph.Cline")!.FillRule.Should().Be(SvgFillRule.NonZero);
    }

    /// <summary>
    /// Verifies compact SVG arc flags without spaces (e.g. <c>00-1.829</c>) and relative curves parse cleanly.
    /// </summary>
    [Fact]
    public void Parse_CompactArcFlagsAndRelativeCommands_ProducesCubicCurves()
    {

        var geometry = SvgPathParser.Parse("F1M10 10a7.808 7.808 0 00-1.829-1l2.5 3.5z");

        geometry.FillRule.Should().Be(SvgFillRule.NonZero);
        geometry.Commands.Should().Contain(c => c.Kind == SvgCommandKind.CubicTo);
        geometry.Commands.Should().Contain(c => c.Kind == SvgCommandKind.LineTo);
        geometry.Commands.Should().Contain(c => c.Kind == SvgCommandKind.Close);
    }
}
