using System.Runtime.CompilerServices;
using Detent.Core;

namespace Detent.Core.Tests;

/// <summary>
/// Replays Grasshopper 1's own drag arithmetic, read from the installed Grasshopper.dll:
///   offset = mouse.X - mouseDown.X       (GH_DragInteraction.DragObjects, 32-bit float)
///   pivot  = start.X + offset            (32-bit float; the Alt-copy path does the same)
///   pivot  = Math.Floor(pivot)           (GH_ComponentAttributes.Layout via GH_Convert.ToPoint)
///   mouse  = (pixel - panX) * (1 / zoom) (GH_Viewport.UnprojectX, panX a whole pixel)
/// A drag drifts when the objects in it end up moving by different amounts.
/// </summary>
public class GrasshopperDragTests
{
    private static readonly float[] PowersOfTwo = { 256f, 512f, 1024f, 2048f, 4096f, 8192f, 16384f };

    [Fact]
    public void MouseDownPlusMove_CanDrift()
    {
        // Why MouseFor exists: the obvious mouse position splits a group near powers of two.
        var drifted = 0;
        foreach (var (down, move, starts) in EdgeDrags())
        {
            if (Drifts(starts, down, Add(down, move), move))
                drifted++;
        }
        Assert.True(drifted > 0);
    }

    [Fact]
    public void MouseFor_MovesEveryObjectByExactlyTheMove_NearPowersOfTwo()
    {
        foreach (var (down, move, starts) in EdgeDrags())
            Assert.False(Drifts(starts, down, Whole.MouseFor(down, move), move), $"mouse down {down:R}, move {move}");
    }

    [Fact]
    public void MouseFor_MovesEveryObjectByExactlyTheMove_AnyViewport()
    {
        var rng = new Random(20261208);
        var starts = new float[12];
        for (var drag = 0; drag < 200_000; drag++)
        {
            var zoom = drag % 4 == 0 ? 0.75f : (float)(0.1 + rng.NextDouble() * 4.9);
            float panX = rng.Next(-20_000, 20_000);
            var down = Mul(Sub(rng.Next(-3000, 3000), panX), Div(1f, zoom));
            for (var i = 0; i < starts.Length; i++)
                starts[i] = (float)Math.Floor(down + rng.Next(-3000, 3000));
            float move = rng.Next(-500, 500);
            Assert.False(Drifts(starts, down, Whole.MouseFor(down, move), move), $"mouse down {down:R}, move {move}");
        }
    }

    [Theory]
    [InlineData(123.456f)]
    [InlineData(-0.001f)]
    [InlineData(0f)]
    public void MouseFor_NoMove_LeavesTheMouseWhereItWas(float down) =>
        Assert.Equal(0f, Sub(Whole.MouseFor(down, 0f), down));

    /// <summary>Mouse-down points a few steps below powers of two, where adding a move loses the last bit.</summary>
    private static IEnumerable<(float Down, float Move, float[] Starts)> EdgeDrags()
    {
        foreach (var power in PowersOfTwo)
        {
            foreach (var sign in new[] { 1f, -1f })
            {
                var down = sign * power;
                for (var step = 1; step <= 300; step++)
                {
                    down = sign > 0 ? MathF.BitDecrement(down) : MathF.BitIncrement(down);
                    var first = (float)Math.Floor(down) - 220;
                    var starts = Enumerable.Range(0, 12).Select(i => first + i * 37).ToArray();
                    for (var move = -20; move <= 20; move++)
                        yield return (down, move, starts);
                }
            }
        }
    }

    private static bool Drifts(float[] starts, float mouseDown, float mouse, float move)
    {
        var offset = Sub(mouse, mouseDown);
        foreach (var start in starts)
        {
            var landed = Math.Floor((double)Add(start, offset));
            if (landed != start + move)
                return true;
        }
        return false;
    }

    // Out of line so every step stays a 32-bit float operation, as in Grasshopper.
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Add(float a, float b) => a + b;
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Sub(float a, float b) => a - b;
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Mul(float a, float b) => a * b;
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Div(float a, float b) => a / b;
}
