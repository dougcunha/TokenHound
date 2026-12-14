using AwesomeAssertions;
using TokenHound.App.UI.Placement;
using TokenHound.Infrastructure.Configuration;

namespace TokenHound.Infrastructure.Tests.Placement;

/// <summary>Checks that rounding noise from a scaled host does not reject the arranged contour.</summary>
public sealed class HudContourLayoutRoundingTests
{

    /// <summary>A host that is one unit in the last place short, as WPF produces under a scale transform, keeps the body.</summary>
    [Theory]
    [InlineData(HudDockMode.TopLeft)]
    [InlineData(HudDockMode.TopCenter)]
    [InlineData(HudDockMode.TopRight)]
    [InlineData(HudDockMode.LeftEdge)]
    [InlineData(HudDockMode.RightEdge)]
    [InlineData(HudDockMode.Free)]
    public void Create_AcceptsHostShortByRoundingNoise(HudDockMode mode)
    {

        var request = new HudContourLayout.Request { Mode = mode, BodyWidth = 216, BodyHeight = 54, Width = 0, Height = 0 };
        var size = HudContourLayout.Measure(request);

        var frame = HudContourLayout.Create(request with { Width = Math.BitDecrement(size.X), Height = Math.BitDecrement(size.Y) });

        var actual = Assert.IsType<HudContourFrame>(frame);
        actual.BodyWidth.Should().BeApproximately(216, 1e-8);
        actual.BodyHeight.Should().BeApproximately(54, 1e-8);
    }
}
