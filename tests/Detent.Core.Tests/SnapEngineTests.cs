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
        var settings = OnlyEdges();
        settings.NeighbourRange = 300;
        var r = SnapEngine.Solve(scene, 0f, 0f, 1f, settings);
        Assert.Equal(SnapKind.None, r.KindX);
        Assert.Equal(0f, r.Dx);
    }

    [Fact]
    public void BothAxes_SnapToObjectsFarAcrossTheCanvas()
    {
        // A user's layout: a corner component, one far to its right and one far below, in different groups.
        // Up to 1.0.1 anything more than 300 units away was ignored, so neither axis snapped.
        var right = new Box(1500, 0, 50, 24);
        var below = new Box(0, 900, 50, 24);
        var scene = Scene(new Box(3, -2, 50, 24), right, below);

        var r = SnapEngine.Solve(scene, 0f, 0f, 1f, new SnapSettings());
        Assert.Equal((-3f, 2f), (r.Dx, r.Dy));
        Assert.Equal((SnapKind.Edge, SnapKind.Edge), (r.KindX, r.KindY));
        Assert.Contains(r.Guides, g => g.IsVertical && g.Y2 >= 924f);
        Assert.Contains(r.Guides, g => !g.IsVertical && g.X2 >= 1550f);

        var old = SnapEngine.Solve(scene, 0f, 0f, 1f, new SnapSettings { NeighbourRange = 300 });
        Assert.Equal((SnapKind.None, SnapKind.None), (old.KindX, old.KindY));
    }

    [Fact]
    public void NearObject_BeatsAFarOneThatIsSlightlyCloserToLiningUp()
    {
        var moving = new Box(0, 100, 50, 20);
        var near = new Box(4, 0, 60, 30);
        var far = new Box(-3, -1500, 60, 30);

        Assert.Equal(4f, SnapEngine.Solve(Scene(moving, near, far), 0f, 0f, 1f, OnlyEdges()).Dx);
        // On its own the far one still snaps.
        Assert.Equal(-3f, SnapEngine.Solve(Scene(moving, far), 0f, 0f, 1f, OnlyEdges()).Dx);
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

    // Both axes in one drag. Each axis picks its own snap, so a sideways snap never blocks an up-down one.

    [Fact]
    public void BothAxes_EdgeOfObjectAbove_AndStraightWire()
    {
        // Left edge 3 right of the object above's; input wire 5 above straight.
        var wires = new[] { new WireEnd(movingX: 3, movingY: 110, fixedX: -100, fixedY: 115) };
        var scene = new SnapScene(new Box(3, 100, 50, 20), new[] { new Box(0, 0, 60, 30) }, wires);
        var r = SnapEngine.Solve(scene, 0f, 0f, 1f, new SnapSettings());
        Assert.Equal((-3f, 5f), (r.Dx, r.Dy));
        Assert.Equal((SnapKind.Edge, SnapKind.Wire), (r.KindX, r.KindY));
    }

    [Fact]
    public void BothAxes_GapAndTopEdge_OfTheSameObjectBeside()
    {
        // 43 to the right of the other (gap 40) and 2 lower than its top.
        var scene = Scene(new Box(103, 52, 50, 20), new Box(0, 50, 60, 30));
        var r = SnapEngine.Solve(scene, 0f, 0f, 1f, new SnapSettings());
        Assert.Equal((-3f, -2f), (r.Dx, r.Dy));
        Assert.Equal((SnapKind.Gap, SnapKind.Edge), (r.KindX, r.KindY));
    }

    [Fact]
    public void BothAxes_EdgeAndGap_OfTheSameObjectAbove()
    {
        // Left edge 5 short of the object above's, and 13 below it (gap 10).
        var scene = Scene(new Box(0, 43, 50, 20), new Box(5, 0, 60, 30));
        var r = SnapEngine.Solve(scene, 0f, 0f, 1f, new SnapSettings());
        Assert.Equal((5f, -3f), (r.Dx, r.Dy));
        Assert.Equal((SnapKind.Edge, SnapKind.Gap), (r.KindX, r.KindY));
    }

    [Fact]
    public void BothAxes_EdgeOfObjectAbove_AndTopOfObjectBeside()
    {
        var above = new Box(200, 0, 60, 30);
        var beside = new Box(0, 100, 60, 30);
        var scene = Scene(new Box(203, 102, 50, 20), above, beside);
        var r = SnapEngine.Solve(scene, 0f, 0f, 1f, new SnapSettings());
        Assert.Equal((-3f, -2f), (r.Dx, r.Dy));
        Assert.Equal((SnapKind.Edge, SnapKind.Edge), (r.KindX, r.KindY));
        Assert.Contains(r.Guides, g => g.IsVertical && g.X1 == 200f);
        Assert.Contains(r.Guides, g => !g.IsVertical && g.Y1 == 100f);
    }

    // Shift-drags. Grasshopper keeps the larger move and zeroes the other after Detent has snapped, so Detent locks
    // the same axis first: it snaps only along that axis and draws no guide for a snap Grasshopper would drop.

    private static SnapScene Diagonal() =>
        Scene(new Box(203, 102, 50, 20), new Box(200, 0, 60, 30), new Box(0, 100, 60, 30));

    [Theory]
    [InlineData(5f, 3f, DragAxes.HorizontalOnly)]
    [InlineData(-5f, 3f, DragAxes.HorizontalOnly)]
    [InlineData(3f, -5f, DragAxes.VerticalOnly)]
    [InlineData(4f, -4f, DragAxes.HorizontalOnly)]
    [InlineData(0f, 0f, DragAxes.HorizontalOnly)]
    public void ShiftLock_KeepsTheLargerMove_SidewaysOnATie(float dx, float dy, DragAxes expected)
    {
        Assert.Equal(expected, SnapEngine.ShiftLockedAxes(dx, dy));
    }

    [Fact]
    public void HorizontalOnly_SnapsSideways_AndHoldsTheVerticalMoveAtZero()
    {
        // Unlocked, this drag snaps 3 left and 2 up (see BothAxes_EdgeOfObjectAbove_AndTopOfObjectBeside).
        var r = SnapEngine.Solve(Diagonal(), 1f, 1f, 1f, new SnapSettings(), axes: DragAxes.HorizontalOnly);
        Assert.Equal((-3f, 0f), (r.Dx, r.Dy));
        Assert.Equal((SnapKind.Edge, SnapKind.None), (r.KindX, r.KindY));
        Assert.Contains(r.Guides, g => g.IsVertical && g.X1 == 200f);
        Assert.DoesNotContain(r.Guides, g => !g.IsVertical);
    }

    [Fact]
    public void VerticalOnly_SnapsUpOrDown_AndHoldsTheSidewaysMoveAtZero()
    {
        var r = SnapEngine.Solve(Diagonal(), 1f, 1f, 1f, new SnapSettings(), axes: DragAxes.VerticalOnly);
        Assert.Equal((0f, -2f), (r.Dx, r.Dy));
        Assert.Equal((SnapKind.None, SnapKind.Edge), (r.KindX, r.KindY));
        Assert.Contains(r.Guides, g => !g.IsVertical && g.Y1 == 100f);
        Assert.DoesNotContain(r.Guides, g => g.IsVertical);
    }

    [Fact]
    public void AxisLock_KeepsTheGridOffTheLockedAxis()
    {
        var lonely = Scene(new Box(13, 27, 50, 20));
        var r = SnapEngine.Solve(lonely, 0f, 0f, 1f, new SnapSettings { Grid = true, GridSize = 10 }, axes: DragAxes.HorizontalOnly);
        Assert.Equal((-3f, 0f), (r.Dx, r.Dy));
        Assert.Equal((SnapKind.Grid, SnapKind.None), (r.KindX, r.KindY));
    }

    [Fact]
    public void AxisLock_AppliesWhileSuspended()
    {
        // With Shift as the suspend key, a Shift-drag snaps nothing but is still Grasshopper's one-axis drag.
        var r = SnapEngine.Solve(Diagonal(), 3.4f, 2.6f, 1f, new SnapSettings(), suspended: true, axes: DragAxes.HorizontalOnly);
        Assert.Equal((3f, 0f), (r.Dx, r.Dy));
        Assert.Empty(r.Guides);
    }

    [Fact]
    public void ShiftDrag_GrasshoppersOwnLockLeavesDetentsMoveAsItIs()
    {
        for (var dx = -20; dx <= 20; dx++)
        {
            for (var dy = -20; dy <= 20; dy++)
            {
                var r = SnapEngine.Solve(Diagonal(), dx, dy, 1f, new SnapSettings(), axes: SnapEngine.ShiftLockedAxes(dx, dy));
                // Grasshopper's rule, applied to what Detent hands it.
                var kept = Math.Abs(r.Dx) >= Math.Abs(r.Dy) ? (r.Dx, 0f) : (0f, r.Dy);
                Assert.Equal((r.Dx, r.Dy), kept);
            }
        }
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
