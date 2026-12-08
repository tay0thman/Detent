using System;

namespace Detent.Core
{
    /// <summary>An axis-aligned rectangle in canvas units. Y grows downwards, as on the Grasshopper canvas.</summary>
    public readonly struct Box : IEquatable<Box>
    {
        public Box(float left, float top, float width, float height)
        {
            Left = left;
            Top = top;
            Width = width;
            Height = height;
        }

        public float Left { get; }
        public float Top { get; }
        public float Width { get; }
        public float Height { get; }

        public float Right => Left + Width;
        public float Bottom => Top + Height;
        public float CentreX => Left + Width / 2f;
        public float CentreY => Top + Height / 2f;

        public Box Offset(float dx, float dy) => new Box(Left + dx, Top + dy, Width, Height);

        public static Box FromEdges(float left, float top, float right, float bottom) =>
            new Box(left, top, right - left, bottom - top);

        public static Box Union(Box a, Box b) =>
            FromEdges(Math.Min(a.Left, b.Left), Math.Min(a.Top, b.Top), Math.Max(a.Right, b.Right), Math.Max(a.Bottom, b.Bottom));

        /// <summary>Horizontal distance between the two boxes; 0 when their x-ranges overlap.</summary>
        public float GapX(Box other) => Math.Max(0f, Math.Max(other.Left - Right, Left - other.Right));

        /// <summary>Vertical distance between the two boxes; 0 when their y-ranges overlap.</summary>
        public float GapY(Box other) => Math.Max(0f, Math.Max(other.Top - Bottom, Top - other.Bottom));

        /// <summary>True when the x-ranges overlap, so the boxes sit one above the other.</summary>
        public bool OverlapsX(Box other) => Left < other.Right && other.Left < Right;

        /// <summary>True when the y-ranges overlap, so the boxes sit side by side.</summary>
        public bool OverlapsY(Box other) => Top < other.Bottom && other.Top < Bottom;

        public bool Equals(Box other) =>
            Left.Equals(other.Left) && Top.Equals(other.Top) && Width.Equals(other.Width) && Height.Equals(other.Height);

        public override bool Equals(object? obj) => obj is Box other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Left, Top, Width, Height);

        public override string ToString() => $"[{Left}, {Top}, {Width} x {Height}]";
    }

    /// <summary>
    /// One wire between a moving object and an object that stays put, as the two grip points at the moment
    /// the drag started. Straightening the wire means moving by <c>FixedY - MovingY</c> vertically.
    /// </summary>
    public readonly struct WireEnd
    {
        public WireEnd(float movingX, float movingY, float fixedX, float fixedY)
        {
            MovingX = movingX;
            MovingY = movingY;
            FixedX = fixedX;
            FixedY = fixedY;
        }

        public float MovingX { get; }
        public float MovingY { get; }
        public float FixedX { get; }
        public float FixedY { get; }
    }

    /// <summary>Whole-unit rounding that treats every position the same way.</summary>
    public static class Whole
    {
        /// <summary>
        /// Rounds half up (2.5 → 3, -2.5 → -2). Unlike <see cref="Math.Round(double)"/>, which rounds halves to the
        /// nearest even number, this shifts every value with the same fraction by the same amount, so objects that
        /// move together keep their spacing.
        /// </summary>
        public static float Round(float value) => (float)Math.Floor(value + 0.5f);

        /// <summary>
        /// The mouse coordinate to hand Grasshopper 1 so that it moves every dragged object by exactly
        /// <paramref name="move"/> whole units.
        ///
        /// Grasshopper works in 32-bit floats: it takes <c>offset = mouse - mouseDown</c>, sets each object to
        /// <c>start + offset</c>, and its layout then rounds each position <b>down</b> (<c>Math.Floor</c>). The
        /// obvious <c>mouseDown + move</c> can lose its last bit, leaving <c>offset</c> a hair below
        /// <paramref name="move"/>; objects whose positions can hold that hair then round down one unit short while
        /// others do not, and the group drifts. This returns a coordinate whose float distance from
        /// <paramref name="mouseDown"/> is at least <paramref name="move"/> and less than half a unit more, so
        /// <c>start + offset</c> can never round below <c>start + move</c> and every object lands on it exactly.
        /// </summary>
        public static float MouseFor(float mouseDown, float move)
        {
            var target = mouseDown + move;
            for (var i = 0; i < 8 && Distance(target, mouseDown) < move; i++)
                target = MathF.BitIncrement(target);
            for (var i = 0; i < 8 && Distance(target, mouseDown) >= move + 0.5f; i++)
                target = MathF.BitDecrement(target);
            return target;
        }

        // Kept out of line so the subtraction is done in 32-bit floats, exactly as Grasshopper does it.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static float Distance(float to, float from) => to - from;
    }
}
