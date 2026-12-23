using System;
using System.Collections.Generic;

namespace Detent.Core
{
    /// <summary>What caused a snap along one axis.</summary>
    public enum SnapKind
    {
        None,
        Wire,
        Edge,
        Centre,
        Gap,
        Grid,
    }

    /// <summary>Which way a drag may move.</summary>
    public enum DragAxes
    {
        Both,

        /// <summary>Sideways only: the vertical move is held at zero and nothing snaps up or down.</summary>
        HorizontalOnly,

        /// <summary>Up and down only: the horizontal move is held at zero and nothing snaps sideways.</summary>
        VerticalOnly,
    }

    /// <summary>A guide line to draw while dragging, in canvas units.</summary>
    public readonly struct Guide
    {
        public Guide(SnapKind kind, float x1, float y1, float x2, float y2, string? label = null)
        {
            Kind = kind;
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
            Label = label;
        }

        public SnapKind Kind { get; }
        public float X1 { get; }
        public float Y1 { get; }
        public float X2 { get; }
        public float Y2 { get; }

        /// <summary>Text to show next to the guide, such as a gap size. Null for none.</summary>
        public string? Label { get; }

        public bool IsVertical => X1 == X2;
    }

    /// <summary>
    /// Everything the engine needs to know about a drag, captured once when the drag starts: the union of the
    /// dragged objects, the objects that stay put, and the wires between the two groups.
    /// </summary>
    public sealed class SnapScene
    {
        public SnapScene(Box moving, IReadOnlyList<Box> others, IReadOnlyList<WireEnd> wires)
        {
            Moving = moving;
            Others = others ?? Array.Empty<Box>();
            Wires = wires ?? Array.Empty<WireEnd>();
        }

        /// <summary>Union of the dragged objects where they were when the drag started.</summary>
        public Box Moving { get; }

        /// <summary>Objects that stay put and can be snapped to.</summary>
        public IReadOnlyList<Box> Others { get; }

        /// <summary>Wires between a dragged object and an object that stays put.</summary>
        public IReadOnlyList<WireEnd> Wires { get; }
    }

    /// <summary>The snapped move for one mouse position.</summary>
    public sealed class SnapResult
    {
        internal SnapResult(float dx, float dy, SnapKind kindX, SnapKind kindY, Box moved, IReadOnlyList<Guide> guides, int wires)
        {
            Dx = dx;
            Dy = dy;
            KindX = kindX;
            KindY = kindY;
            Moved = moved;
            Guides = guides;
            WiresStraightened = wires;
        }

        /// <summary>Move to apply to every dragged object, measured from where the drag started.</summary>
        public float Dx { get; }

        public float Dy { get; }
        public SnapKind KindX { get; }
        public SnapKind KindY { get; }

        /// <summary>Union of the dragged objects after the move.</summary>
        public Box Moved { get; }

        public IReadOnlyList<Guide> Guides { get; }

        /// <summary>How many wires are horizontal after the move.</summary>
        public int WiresStraightened { get; }
    }

    /// <summary>
    /// Works out where dragged objects should land. Every dragged object gets the same move, so their layout
    /// relative to each other never changes; with <see cref="SnapSettings.WholeUnits"/> the move is a whole number
    /// of canvas units as well, so positions stay whole and nothing drifts over repeated moves.
    /// </summary>
    public static class SnapEngine
    {
        /// <summary>Tolerance for "already lined up", in canvas units.</summary>
        public const float Tolerance = 0.5f;

        /// <summary>
        /// Objects up to this far away, in canvas units, all count the same. Beyond it an object counts for less the
        /// further away it is, so with a long reach the objects close by still win.
        /// </summary>
        private const float NearRange = 300f;

        private const float GuideOverhang = 6f;
        private const int MaxGuides = 32;

        private enum Feature
        {
            Left,
            Right,
            CentreX,
            Top,
            Bottom,
            GapX,
            GapY,
            Wire,
        }

        private readonly struct Candidate
        {
            public Candidate(SnapKind kind, float correction, int count = 1, float farness = 1f)
            {
                Kind = kind;
                Correction = correction;
                Count = count;
                Farness = farness;
            }

            public SnapKind Kind { get; }
            public float Correction { get; }
            public int Count { get; }

            /// <summary>1 for objects close by, more for objects further away. Multiplies the score, so lower wins.</summary>
            public float Farness { get; }
        }

        /// <param name="scene">The drag, captured when it started.</param>
        /// <param name="rawDx">Mouse travel since the drag started, in canvas units.</param>
        /// <param name="rawDy">Mouse travel since the drag started, in canvas units.</param>
        /// <param name="zoom">Canvas zoom factor; snap radii are in screen pixels and shrink in canvas units as you zoom in.</param>
        /// <param name="settings">The snapping profile.</param>
        /// <param name="suspended">True while the suspend key is held: no snapping, but whole-unit moves still apply.</param>
        /// <param name="axes">Which way the drag may move; the other axis stays at zero and does not snap.</param>
        public static SnapResult Solve(SnapScene scene, float rawDx, float rawDy, float zoom, SnapSettings settings, bool suspended = false,
            DragAxes axes = DragAxes.Both)
        {
            if (scene == null)
                throw new ArgumentNullException(nameof(scene));
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            var snapX = axes != DragAxes.VerticalOnly;
            var snapY = axes != DragAxes.HorizontalOnly;
            if (!snapX)
                rawDx = 0f;
            if (!snapY)
                rawDy = 0f;

            if (!settings.Enabled || suspended)
            {
                var plainX = settings.WholeUnits ? Whole.Round(rawDx) : rawDx;
                var plainY = settings.WholeUnits ? Whole.Round(rawDy) : rawDy;
                return new SnapResult(plainX, plainY, SnapKind.None, SnapKind.None, scene.Moving.Offset(plainX, plainY), Array.Empty<Guide>(), 0);
            }

            var scale = zoom > 0.001f && !float.IsNaN(zoom) && !float.IsInfinity(zoom) ? zoom : 1f;
            var radius = settings.RadiusPixels / scale;
            var wireRadius = settings.WireRadiusPixels / scale;
            var moved = scene.Moving.Offset(rawDx, rawDy);

            var xs = new List<Candidate>();
            var ys = new List<Candidate>();
            foreach (var other in scene.Others)
                CollectBoxCandidates(moved, other, settings, xs, ys);
            if (settings.Wires)
                CollectWireCandidates(scene.Wires, rawDy, ys);

            var bestX = snapX ? Pick(xs, radius, wireRadius) : null;
            var bestY = snapY ? Pick(ys, radius, wireRadius) : null;

            var cx = bestX?.Correction ?? 0f;
            var cy = bestY?.Correction ?? 0f;
            var kindX = bestX?.Kind ?? SnapKind.None;
            var kindY = bestY?.Kind ?? SnapKind.None;

            if (settings.Grid)
            {
                if (snapX && bestX == null)
                {
                    cx = GridCorrection(moved.Left, settings.GridSize);
                    kindX = SnapKind.Grid;
                }
                if (snapY && bestY == null)
                {
                    cy = GridCorrection(moved.Top, settings.GridSize);
                    kindY = SnapKind.Grid;
                }
            }

            var dx = rawDx + cx;
            var dy = rawDy + cy;
            if (settings.WholeUnits)
            {
                dx = Whole.Round(dx);
                dy = Whole.Round(dy);
            }

            var final = scene.Moving.Offset(dx, dy);
            var guides = settings.ShowGuides ? BuildGuides(scene, final, dx, dy, settings) : new List<Guide>();
            var straight = CountStraightWires(scene.Wires, dy);
            return new SnapResult(dx, dy, kindX, kindY, final, guides, straight);
        }

        /// <summary>
        /// The axis Grasshopper 1 keeps when you drag with Shift held: the larger move, sideways on a tie. It zeroes
        /// the other move after Detent has snapped, so Detent locks the same axis first and snaps only along it.
        /// </summary>
        public static DragAxes ShiftLockedAxes(float rawDx, float rawDy) =>
            Math.Abs(rawDx) >= Math.Abs(rawDy) ? DragAxes.HorizontalOnly : DragAxes.VerticalOnly;

        private static void CollectBoxCandidates(Box moved, Box other, SnapSettings s, List<Candidate> xs, List<Candidate> ys)
        {
            // Left/right/centre alignment matters for objects above or below; top/bottom for objects beside.
            var gapX = moved.GapX(other);
            var gapY = moved.GapY(other);
            var column = gapY <= s.NeighbourRange;
            var row = gapX <= s.NeighbourRange;

            if (s.Edges)
            {
                if (column)
                {
                    xs.Add(new Candidate(SnapKind.Edge, other.Left - moved.Left, farness: Farness(gapY)));
                    xs.Add(new Candidate(SnapKind.Edge, other.Right - moved.Right, farness: Farness(gapY)));
                }
                if (row)
                {
                    ys.Add(new Candidate(SnapKind.Edge, other.Top - moved.Top, farness: Farness(gapX)));
                    ys.Add(new Candidate(SnapKind.Edge, other.Bottom - moved.Bottom, farness: Farness(gapX)));
                }
            }

            if (s.Centres && column)
                xs.Add(new Candidate(SnapKind.Centre, other.CentreX - moved.CentreX, farness: Farness(gapY)));

            if (s.Gaps)
            {
                if (moved.OverlapsY(other))
                {
                    var c = other.CentreX <= moved.CentreX
                        ? other.Right + s.HorizontalGap - moved.Left
                        : other.Left - s.HorizontalGap - moved.Right;
                    xs.Add(new Candidate(SnapKind.Gap, c));
                }
                if (moved.OverlapsX(other))
                {
                    var c = other.CentreY <= moved.CentreY
                        ? other.Bottom + s.VerticalGap - moved.Top
                        : other.Top - s.VerticalGap - moved.Bottom;
                    ys.Add(new Candidate(SnapKind.Gap, c));
                }
            }
        }

        /// <summary>
        /// One candidate per distinct correction, counting how many wires it straightens, so a position that
        /// straightens two wires can beat a slightly nearer one that straightens only one.
        /// </summary>
        private static void CollectWireCandidates(IReadOnlyList<WireEnd> wires, float rawDy, List<Candidate> ys)
        {
            if (wires.Count == 0)
                return;
            var buckets = new Dictionary<float, (float Correction, int Count)>();
            foreach (var wire in wires)
            {
                var c = wire.FixedY - (wire.MovingY + rawDy);
                var key = Whole.Round(c);
                buckets[key] = buckets.TryGetValue(key, out var b) ? (b.Correction, b.Count + 1) : (c, 1);
            }
            foreach (var bucket in buckets.Values)
                ys.Add(new Candidate(SnapKind.Wire, bucket.Correction, bucket.Count));
        }

        private static Candidate? Pick(List<Candidate> candidates, float radius, float wireRadius)
        {
            Candidate? best = null;
            var bestScore = float.MaxValue;
            foreach (var c in candidates)
            {
                var distance = Math.Abs(c.Correction);
                if (distance > (c.Kind == SnapKind.Wire ? wireRadius : radius))
                    continue;
                var score = distance * c.Farness / Weight(c);
                if (score < bestScore || (score == bestScore && best != null && c.Kind < best.Value.Kind))
                {
                    best = c;
                    bestScore = score;
                }
            }
            return best;
        }

        /// <summary>Wires pull twice as hard as edges, and harder still when one move straightens several.</summary>
        private static float Weight(Candidate c) => c.Kind == SnapKind.Wire ? 2f * c.Count : 1f;

        private static float Farness(float gap) => Math.Max(1f, gap / NearRange);

        private static float GridCorrection(float value, int size) =>
            size <= 0 ? 0f : (float)Math.Floor(value / size + 0.5f) * size - value;

        private static int CountStraightWires(IReadOnlyList<WireEnd> wires, float dy)
        {
            var count = 0;
            foreach (var wire in wires)
                if (Math.Abs(wire.FixedY - (wire.MovingY + dy)) < Tolerance)
                    count++;
            return count;
        }

        /// <summary>
        /// Guides for every alignment that is true after the move, not only the one that caused the snap, so you
        /// can see everything the dragged objects now line up with.
        /// </summary>
        private static List<Guide> BuildGuides(SnapScene scene, Box final, float dx, float dy, SnapSettings s)
        {
            var guides = new List<Guide>();
            foreach (var other in scene.Others)
            {
                var column = final.GapY(other) <= s.NeighbourRange;
                var row = final.GapX(other) <= s.NeighbourRange;

                if (s.Edges && column)
                {
                    if (Near(final.Left, other.Left))
                        guides.Add(Vertical(SnapKind.Edge, other.Left, final, other));
                    if (Near(final.Right, other.Right))
                        guides.Add(Vertical(SnapKind.Edge, other.Right, final, other));
                }
                if (s.Edges && row)
                {
                    if (Near(final.Top, other.Top))
                        guides.Add(Horizontal(SnapKind.Edge, other.Top, final, other));
                    if (Near(final.Bottom, other.Bottom))
                        guides.Add(Horizontal(SnapKind.Edge, other.Bottom, final, other));
                }
                if (s.Centres && column && Near(final.CentreX, other.CentreX))
                    guides.Add(Vertical(SnapKind.Centre, other.CentreX, final, other));

                if (s.Gaps && final.OverlapsY(other))
                {
                    var y = (Math.Max(final.Top, other.Top) + Math.Min(final.Bottom, other.Bottom)) / 2f;
                    if (Near(final.Left, other.Right + s.HorizontalGap))
                        guides.Add(new Guide(SnapKind.Gap, other.Right, y, final.Left, y, s.HorizontalGap.ToString()));
                    else if (Near(final.Right, other.Left - s.HorizontalGap))
                        guides.Add(new Guide(SnapKind.Gap, final.Right, y, other.Left, y, s.HorizontalGap.ToString()));
                }
                if (s.Gaps && final.OverlapsX(other))
                {
                    var x = (Math.Max(final.Left, other.Left) + Math.Min(final.Right, other.Right)) / 2f;
                    if (Near(final.Top, other.Bottom + s.VerticalGap))
                        guides.Add(new Guide(SnapKind.Gap, x, other.Bottom, x, final.Top, s.VerticalGap.ToString()));
                    else if (Near(final.Bottom, other.Top - s.VerticalGap))
                        guides.Add(new Guide(SnapKind.Gap, x, final.Bottom, x, other.Top, s.VerticalGap.ToString()));
                }
            }

            if (s.Wires)
            {
                foreach (var wire in scene.Wires)
                {
                    var y = wire.MovingY + dy;
                    if (Math.Abs(wire.FixedY - y) < Tolerance)
                        guides.Add(new Guide(SnapKind.Wire, wire.FixedX, wire.FixedY, wire.MovingX + dx, wire.FixedY));
                }
            }

            var merged = Merge(guides);
            if (merged.Count > MaxGuides)
                merged.RemoveRange(MaxGuides, merged.Count - MaxGuides);
            return merged;
        }

        private static bool Near(float a, float b) => Math.Abs(a - b) < Tolerance;

        private static Guide Vertical(SnapKind kind, float x, Box a, Box b) =>
            new Guide(kind, x, Math.Min(a.Top, b.Top) - GuideOverhang, x, Math.Max(a.Bottom, b.Bottom) + GuideOverhang);

        private static Guide Horizontal(SnapKind kind, float y, Box a, Box b) =>
            new Guide(kind, Math.Min(a.Left, b.Left) - GuideOverhang, y, Math.Max(a.Right, b.Right) + GuideOverhang, y);

        /// <summary>Joins edge and centre guides on the same line into one long guide.</summary>
        private static List<Guide> Merge(List<Guide> guides)
        {
            var result = new List<Guide>();
            foreach (var g in guides)
            {
                if (g.Kind != SnapKind.Edge && g.Kind != SnapKind.Centre)
                {
                    result.Add(g);
                    continue;
                }
                var index = result.FindIndex(r => r.Kind == g.Kind && r.IsVertical == g.IsVertical &&
                    (g.IsVertical ? Near(r.X1, g.X1) : Near(r.Y1, g.Y1)));
                if (index < 0)
                {
                    result.Add(g);
                    continue;
                }
                var r0 = result[index];
                result[index] = g.IsVertical
                    ? new Guide(g.Kind, r0.X1, Math.Min(r0.Y1, g.Y1), r0.X2, Math.Max(r0.Y2, g.Y2))
                    : new Guide(g.Kind, Math.Min(r0.X1, g.X1), r0.Y1, Math.Max(r0.X2, g.X2), r0.Y2);
            }
            return result;
        }
    }
}
