using System;

namespace Detent.Core
{
    /// <summary>The key that turns snapping off for as long as it is held during a drag.</summary>
    public enum SuspendKey
    {
        None,
        Ctrl,
        Shift,
    }

    /// <summary>
    /// The snapping profile, stored as JSON by <see cref="SettingsStore"/>. Distances in pixels are screen pixels;
    /// everything else is in canvas units.
    /// </summary>
    public sealed class SnapSettings
    {
        /// <summary>
        /// 2 (Detent 1.0.2): <see cref="NeighbourRange"/> reaches everything in view by default instead of 300 units.
        /// </summary>
        public const int CurrentVersion = 2;

        /// <summary>
        /// A <see cref="NeighbourRange"/> wider than any canvas view, so only the view limits what is used. Kept a plain
        /// distance rather than a special value because Rhino 8 and 9 share the settings file: Detent 1.0.1 and older
        /// read it as their own maximum.
        /// </summary>
        public const int EverythingInView = 100000;

        private const int OldDefaultRange = 300;

        public int Version { get; set; } = CurrentVersion;

        /// <summary>Master switch for snapping.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// Move objects by whole canvas units only, so positions stay whole and objects that move together keep
        /// their exact spacing. Applies even when <see cref="Enabled"/> is off.
        /// </summary>
        public bool WholeUnits { get; set; } = true;

        /// <summary>Move vertically so wires to objects that stay put become horizontal.</summary>
        public bool Wires { get; set; } = true;

        /// <summary>Align left/right edges with objects above or below, and top/bottom edges with objects beside.</summary>
        public bool Edges { get; set; } = true;

        /// <summary>
        /// Align horizontal centres with objects above or below. Off by default, as in Grasshopper 2's built-in
        /// snapping, so both Grasshoppers feel alike.
        /// </summary>
        public bool Centres { get; set; }

        /// <summary>Keep a fixed gap to the object directly above, below, left or right.</summary>
        public bool Gaps { get; set; } = true;

        /// <summary>Snap the selection's top-left corner to a grid when nothing else is in range.</summary>
        public bool Grid { get; set; }

        public int GridSize { get; set; } = 10;

        /// <summary>Gap kept between objects stacked one above the other, in canvas units.</summary>
        public int VerticalGap { get; set; } = 10;

        /// <summary>Gap kept between objects side by side, in canvas units.</summary>
        public int HorizontalGap { get; set; } = 40;

        /// <summary>How close, in screen pixels, an edge or gap must be before it snaps.</summary>
        public int RadiusPixels { get; set; } = 8;

        /// <summary>How close, in screen pixels, a wire must be to straight before it snaps.</summary>
        public int WireRadiusPixels { get; set; } = 12;

        /// <summary>
        /// Only objects within this distance of the dragged objects, in canvas units, are used for alignment. Nearer
        /// objects are preferred. This is how far away the other object may be; how close to lining up the dragged
        /// objects must be is <see cref="RadiusPixels"/>.
        /// </summary>
        public int NeighbourRange { get; set; } = EverythingInView;

        /// <summary>Draw guide lines while dragging.</summary>
        public bool ShowGuides { get; set; } = true;

        public SuspendKey SuspendKey { get; set; } = SuspendKey.Ctrl;

        /// <summary>Report what Detent does on the Rhino command line. Not in the menu; set it in the settings file.</summary>
        public bool Diagnostics { get; set; }

        public SnapSettings Clone() => (SnapSettings)MemberwiseClone();

        /// <summary>
        /// Brings a profile from an older version up to date, and clamps every number to a usable range, so a
        /// hand-edited file cannot break dragging.
        /// </summary>
        public SnapSettings Normalise()
        {
            // Every saved profile holds every value, and version 1 had no menu for the range, so 300 there is the old
            // default rather than a choice.
            if (Version < 2 && NeighbourRange == OldDefaultRange)
                NeighbourRange = EverythingInView;
            Version = CurrentVersion;
            GridSize = Clamp(GridSize, 1, 500);
            VerticalGap = Clamp(VerticalGap, 0, 500);
            HorizontalGap = Clamp(HorizontalGap, 0, 500);
            RadiusPixels = Clamp(RadiusPixels, 1, 64);
            WireRadiusPixels = Clamp(WireRadiusPixels, 1, 64);
            NeighbourRange = Clamp(NeighbourRange, 0, EverythingInView);
            if (!Enum.IsDefined(typeof(SuspendKey), SuspendKey))
                SuspendKey = SuspendKey.Ctrl;
            return this;
        }

        private static int Clamp(int value, int min, int max) => Math.Min(max, Math.Max(min, value));
    }
}
