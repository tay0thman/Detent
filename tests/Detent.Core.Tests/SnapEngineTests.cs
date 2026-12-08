using Detent.Core;

namespace Detent.Core.Tests;

public class SnapEngineTests
{
    private static readonly WireEnd[] NoWires = Array.Empty<WireEnd>();

    private static SnapSettings OnlyEdges() => new SnapSettings { Wires = false, Gaps = false, Centres = false, Grid = false };

    private static SnapScene Scene(Box moving, params Box[] others) => new SnapScene(moving, others, NoWires);

    [Fact]
    public void Disabled_OnlyRoundsToWholeUnits()
    {
        var scene = Scene(new Box(0, 0, 50, 20), new Box(3, 100, 50, 20));
        var r = SnapEngine.Solve(scene, 3.4f, -2.6f, 1f, new SnapSettings { Enabled = false });
        Assert.Equal(3f, r.Dx);
        Assert.Equal(-3f, r.Dy);
        Assert.Equal(SnapKind.None, r.KindX);
        Assert.Empty(r.Guides);
    }

    [Fact]
    public void Disabled_WithoutWholeUnits_PassesTheMouseThrough()
    {
        var scene = Scene(new Box(0, 0, 50, 20));
        var r = SnapEngine.Solve(scene, 3.4f, -2.6f, 1f, new SnapSettings { Enabled = false, WholeUnits = false });
        Assert.Equal(3.4f, r.Dx);
        Assert.Equal(-2.6f, r.Dy);
    }

    [Fact]
    public void Suspended_IgnoresSnapsButKeepsWholeUnits()
    {
        var scene = Scene(new Box(0, 100, 50, 20), new Box(5, 0, 60, 30));
        var r = SnapEngine.Solve(scene, 2.2f, 0f, 1f, OnlyEdges(), suspended: true);
        Assert.Equal(2f, r.Dx);
        Assert.Equal(SnapKind.None, r.KindX);
    }

    [Fact]
    public void LeftEdge_SnapsWithinRadius()
    {
        // Moving box sits 70 units below the other; dragged 2 right its left edge is 3 short of the other's.
        var scene = Scene(new Box(0, 100, 50, 20), new Box(5, 0, 60, 30));
        var r = SnapEngine.Solve(scene, 2f, 0f, 1f, OnlyEdges());
        Assert.Equal(5f, r.Dx);
        Assert.Equal(SnapKind.Edge, r.KindX);
        Assert.Contains(r.Guides, g => g.IsVertical && g.X1 == 5f && g.Kind == SnapKind.Edge);
    }

    [Fact]
    public void RightEdge_Snaps()
    {
        // Left edges are 9 apart (out of reach), right edges 3 apart.
        var scene = Scene(new Box(0, 100, 50, 20), new Box(10, 0, 44, 30));
        var r = SnapEngine.Solve(scene, 1f, 0f, 1f, OnlyEdges());
        Assert.Equal(4f, r.Dx);
        Assert.Equal(54f, r.Moved.Right);
    }

    [Fact]
    public void Radius_IsInScreenPixels()
    {
        var scene = Scene(new Box(0, 100, 50, 20), new Box(20, 0, 60, 30));
        var settings = OnlyEdges();

        // 20 canvas units away: too far at 100 % (radius 8)...
        Assert.Equal(SnapKind.None, SnapEngine.Solve(scene, 0f, 0f, 1f, settings).KindX);
        // ...but within reach zoomed out to 25 %, where 8 screen pixels cover 32 canvas units.
        var zoomedOut = SnapEngine.Solve(scene, 0f, 0f, 0.25f, settings);
        Assert.Equal(SnapKind.Edge, zoomedOut.KindX);
        Assert.Equal(20f, zoomedOut.Dx);
    }

    [Fact]
    public void NeighboursBeyondRange_AreIgnored()
    {
        var scene = Scene(new Box(0, 1000, 50, 20), new Box(3, 0, 60, 30));
        var r = SnapEngine.Solve(scene, 0f, 0f, 1f, OnlyEdges());
        Assert.Equal(SnapKind.None, r.KindX);
        Assert.Equal(0f, r.Dx);
    }

    [Fact]
    public void TopEdge_SnapsForObjectsSideBySide()
    {
        var scene = Scene(new Box(200, 52, 50, 20), new Box(0, 50, 60, 30));
        var r = SnapEngine.Solve(scene, 0f, 0f, 1f, OnlyEdges());
        Assert.Equal(-2f, r.Dy);
        Assert.Equal(SnapKind.Edge, r.KindY);
    }

    [Fact]
    public void VerticalGap_SnapsBelowAnObject()
    {
        // Other ends at y=30; with a 10 gap the moving box's top belongs at 40. It starts at 43.
        var settings = new SnapSettings { Edges = false, Wires = false, Gaps = true, VerticalGap = 10 };
        var scene = Scene(new Box(0, 43, 50, 20), new Box(5, 0, 60, 30));
        var r = SnapEngine.Solve(scene, 0f, 0f, 1f, settings);
        Assert.Equal(-3f, r.Dy);
        Assert.Equal(SnapKind.Gap, r.KindY);
        Assert.Contains(r.Guides, g => g.Kind == SnapKind.Gap && g.Label == "10");
    }

    [Fact]
    public void HorizontalGap_SnapsBesideAnObject()
    {
        var settings = new SnapSettings { Edges = false, Wires = false, Gaps = true, HorizontalGap = 40 };
        var scene = Scene(new Box(103, 0, 50, 20), new Box(0, 0, 60, 30));
        var r = SnapEngine.Solve(scene, 0f, 0f, 1f, settings);
        Assert.Equal(-3f, r.Dx);
        Assert.Equal(100f, r.Moved.Left);
    }

    [Fact]
    public void Wire_StraightensWithinWireRadius()
    {
        var wires = new[] { new WireEnd(movingX: 300, movingY: 50, fixedX: 200, fixedY: 57) };
        var scene = new SnapScene(new Box(300, 40, 60, 40), Array.Empty<Box>(), wires);
        var r = SnapEngine.Solve(scene, 0f, 0f, 1f, new SnapSettings());
        Assert.Equal(7f, r.Dy);
        Assert.Equal(SnapKind.Wire, r.KindY);
        Assert.Equal(1, r.WiresStraightened);
        Assert.Contains(r.Guides, g => g.Kind == SnapKind.Wire && g.Y1 == 57f && !g.IsVertical);
    }

    [Fact]
    public void Wire_PrefersAMoveThatStraightensMoreWires()
    {
        // Two wires want +3, one wire wants -2. Straightening two at once wins.
        var wires = new[]
        {
            new WireEnd(300, 50, 200, 53),
            new WireEnd(300, 70, 200, 73),
            new WireEnd(300, 90, 200, 88),
        };
        var scene = new SnapScene(new Box(300, 40, 60, 60), Array.Empty<Box>(), wires);
        var r = SnapEngine.Solve(scene, 0f, 0f, 1f, new SnapSettings());
        Assert.Equal(3f, r.Dy);
        Assert.Equal(2, r.WiresStraightened);
    }

    [Fact]
    public void Wire_NearerSingleWireBeatsAFarPair()
    {
        var wires = new[]
        {
            new WireEnd(300, 50, 200, 56),
            new WireEnd(300, 70, 200, 76),
            new WireEnd(300, 90, 200, 88),
        };
        var scene = new SnapScene(new Box(300, 40, 60, 60), Array.Empty<Box>(), wires);
        var r = SnapEngine.Solve(scene, 0f, 0f, 1f, new SnapSettings());
        Assert.Equal(-2f, r.Dy);
    }

    [Fact]
    public void Wire_BeatsANearbyEdgeOfSimilarDistance()
    {
        // Edge wants +5, wire wants +7: wires pull twice as hard, so the wire wins.
        var wires = new[] { new WireEnd(300, 50, 200, 57) };
        var scene = new SnapScene(new Box(300, 40, 60, 40), new[] { new Box(100, 45, 60, 40) }, wires);
        var r = SnapEngine.Solve(scene, 0f, 0f, 1f, new SnapSettings { Gaps = false });
        Assert.Equal(7f, r.Dy);
        Assert.Equal(SnapKind.Wire, r.KindY);
    }

    [Fact]
    public void Grid_AppliesOnlyWhenNothingElseIsInRange()
    {
        var settings = new SnapSettings { Grid = true, GridSize = 10 };
        var lonely = Scene(new Box(13, 27, 50, 20));
        var r = SnapEngine.Solve(lonely, 0f, 0f, 1f, settings);
        Assert.Equal(-3f, r.Dx);
        Assert.Equal(3f, r.Dy);
        Assert.Equal(SnapKind.Grid, r.KindX);

        // A left edge 2 units away beats the grid on x.
        var withNeighbour = Scene(new Box(13, 127, 50, 20), new Box(15, 0, 60, 30));
        var r2 = SnapEngine.Solve(withNeighbour, 0f, 0f, 1f, settings);
        Assert.Equal(2f, r2.Dx);
        Assert.Equal(SnapKind.Edge, r2.KindX);
    }

    [Fact]
    public void Guides_ShowEveryEdgeTheMoveLinesUpWith()
    {
        var scene = Scene(new Box(0, 100, 50, 20), new Box(5, 0, 60, 30), new Box(5, 200, 80, 30));
        var r = SnapEngine.Solve(scene, 2f, 0f, 1f, OnlyEdges());
        var guide = Assert.Single(r.Guides, g => g.IsVertical && g.X1 == 5f);
        // One merged guide spans both neighbours.
        Assert.True(guide.Y1 <= 0f && guide.Y2 >= 230f);
    }

    [Fact]
    public void ShowGuidesOff_ReturnsNoGuides()
    {
        var scene = Scene(new Box(0, 100, 50, 20), new Box(5, 0, 60, 30));
        var settings = OnlyEdges();
        settings.ShowGuides = false;
        var r = SnapEngine.Solve(scene, 2f, 0f, 1f, settings);
        Assert.Equal(5f, r.Dx);
        Assert.Empty(r.Guides);
    }

    [Fact]
    public void WholeUnits_RoundsAFractionalSnapTarget()
    {
        var scene = Scene(new Box(0, 100, 50, 20), new Box(5.5f, 0, 60, 30));
        var r = SnapEngine.Solve(scene, 4f, 0f, 1f, OnlyEdges());
        Assert.Equal(6f, r.Dx);
    }

    [Fact]
    public void WholeUnits_KeepSpacingWhereBankersRoundingDrifts()
    {
        // Two objects one unit apart, moved by half a unit at 200 % zoom.
        float a = 10f, b = 11f, move = 0.5f;

        // Rounding each position on its own, the .NET default way (halves to even), changes the spacing.
        var bankersA = (float)Math.Round(a + move);
        var bankersB = (float)Math.Round(b + move);
        Assert.Equal(2f, bankersB - bankersA);

        // Detent rounds the move once and applies it to both: spacing stays at 1.
        var whole = Whole.Round(move);
        Assert.Equal(1f, (b + whole) - (a + whole));
    }

    [Theory]
    [InlineData(2.5f, 3f)]
    [InlineData(-2.5f, -2f)]
    [InlineData(-2.6f, -3f)]
    [InlineData(0.49f, 0f)]
    public void Whole_RoundsHalfUp(float value, float expected)
    {
        Assert.Equal(expected, Whole.Round(value));
    }

    [Fact]
    public void ZeroOrInvalidZoom_FallsBackTo100Percent()
    {
        var scene = Scene(new Box(0, 100, 50, 20), new Box(5, 0, 60, 30));
        Assert.Equal(5f, SnapEngine.Solve(scene, 2f, 0f, 0f, OnlyEdges()).Dx);
        Assert.Equal(5f, SnapEngine.Solve(scene, 2f, 0f, float.NaN, OnlyEdges()).Dx);
    }
}
