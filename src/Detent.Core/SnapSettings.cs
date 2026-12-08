using System;
using System.Collections.Generic;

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
    /// The snapping profile. One profile is shared by Grasshopper 1 and Grasshopper 2 and stored as JSON by
    /// <see cref="SettingsStore"/>. Distances in pixels are screen pixels; everything else is in canvas units.
    /// </summary>
    public sealed class SnapSettings
    {
        public const int CurrentVersion = 1;

        public int Version { get; set; } = CurrentVersion;

        /// <summary>Master switch for snapping.</summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// Move objects by whole canvas units only, so positions stay whole and objects that move together keep
        /// their exact spacing. Applies even when <see cref="Enabled"/> is off. Grasshopper 1 only.
        /// </summary>
        public bool WholeUnits { get; set; } = true;

        /// <summary>Move vertically so wires to objects that stay put become horizontal.</summary>
        public bool Wires { get; set; } = true;

        /// <summary>Align left/right edges with objects above or below, and top/bottom edges with objects beside.</summary>
        public bool Edges { get; set; } = true;

        /// <summary>Align horizontal centres with objects above or below. Off by default, as in Grasshopper 2.</summary>
        public bool Centres { get; set; }

        /// <summary>Keep a fixed gap to the object directly above, below, left or right.</summary>
        public bool Gaps { get; set; } = true;

        /// <summary>Snap the selection's top-left corner to a grid when nothing else is in range. Grasshopper 1 only.</summary>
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

        /// <summary>Only objects within this distance of the dragged objects, in canvas units, are used for alignment.</summary>
        public int NeighbourRange { get; set; } = 300;

        /// <summary>Draw guide lines while dragging.</summary>
        public bool ShowGuides { get; set; } = true;

        public SuspendKey SuspendKey { get; set; } = SuspendKey.Ctrl;

        /// <summary>Push this profile into Grasshopper 2's own snapping settings.</summary>
        public bool SyncGrasshopper2 { get; set; } = true;

        /// <summary>Report what Detent does on the Rhino command line. Not in the menu; set it in the settings file.</summary>
        public bool Diagnostics { get; set; }

        public SnapSettings Clone() => (SnapSettings)MemberwiseClone();

        /// <summary>Clamps every number to a usable range, so a hand-edited file cannot break dragging.</summary>
        public SnapSettings Normalise()
        {
            Version = CurrentVersion;
            GridSize = Clamp(GridSize, 1, 500);
            VerticalGap = Clamp(VerticalGap, 0, 500);
            HorizontalGap = Clamp(HorizontalGap, 0, 500);
            RadiusPixels = Clamp(RadiusPixels, 1, 64);
            WireRadiusPixels = Clamp(WireRadiusPixels, 1, 64);
            NeighbourRange = Clamp(NeighbourRange, 0, 5000);
            if (!Enum.IsDefined(typeof(SuspendKey), SuspendKey))
                SuspendKey = SuspendKey.Ctrl;
            return this;
        }

        private static int Clamp(int value, int min, int max) => Math.Min(max, Math.Max(min, value));

        /// <summary>
        /// The names of the Grasshopper 2 <c>SnappingRule</c> flags this profile turns on. Names rather than values,
        /// so the Grasshopper 2 adapter maps them by name and survives renumbering.
        /// </summary>
        public IReadOnlyList<string> Grasshopper2Rules()
        {
            var rules = new List<string>();
            if (!Enabled)
                return rules;
            if (Edges)
                rules.AddRange(new[] { "AlignLeftEdges", "AlignRightEdges", "AlignTopEdges", "AlignBottomEdges" });
            if (Centres)
                rules.Add("AlignMiddles");
            if (Gaps)
                rules.AddRange(new[] { "SpaceVerticalGaps", "SpaceHorizontalGaps" });
            if (Wires)
                rules.Add("AlignWires");
            return rules;
        }
    }
}
