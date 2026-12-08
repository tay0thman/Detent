using System;
using Detent.Core;
using Grasshopper2.UI.Canvas;
using Rhino;

namespace Detent.GH2
{
    /// <summary>
    /// Maps the Detent profile onto Grasshopper 2's <see cref="SnappingSettings"/>.
    ///
    /// Detent setting          Grasshopper 2
    /// Snapping off         -> no rules
    /// Align edges          -> AlignLeftEdges, AlignRightEdges, AlignTopEdges, AlignBottomEdges
    /// Align centres        -> AlignMiddles
    /// Keep gaps            -> SpaceVerticalGaps, SpaceHorizontalGaps, with the same gap sizes
    /// Straighten wires     -> AlignWires
    /// Snap distance        -> EdgeRadius
    /// Wire snap distance   -> WireRadius
    /// Show guides          -> Feedback
    ///
    /// Whole-unit moves, the grid and the suspend key have no Grasshopper 2 equivalent yet. The feedback colour
    /// is left as Grasshopper 2 has it.
    /// </summary>
    internal static class NativeSnapping
    {
        private static ProfileWatcher? _watcher;

        public static void Start()
        {
            Apply(SettingsStore.Load());
            _watcher ??= new ProfileWatcher(SettingsStore.DefaultPath,
                () => RhinoApp.InvokeOnUiThread(new Action(() => Apply(SettingsStore.Load()))));
        }

        public static void Apply(SnapSettings profile)
        {
            if (!profile.SyncGrasshopper2)
                return;

            var rules = SnappingRule.None;
            foreach (var name in profile.Grasshopper2Rules())
            {
                if (Enum.TryParse(name, out SnappingRule rule))
                    rules |= rule;
            }

            var current = SnappingSettings.Current ?? SnappingSettings.Default;
            SnappingSettings.Current = new SnappingSettings(
                rules,
                profile.VerticalGap,
                profile.HorizontalGap,
                profile.RadiusPixels,
                profile.WireRadiusPixels,
                profile.ShowGuides,
                current.Colour);

            if (profile.Diagnostics)
                RhinoApp.WriteLine($"Detent: Grasshopper 2 snapping set to {rules}, gaps {profile.VerticalGap}/{profile.HorizontalGap}, " +
                    $"radii {profile.RadiusPixels}/{profile.WireRadiusPixels}, guides {profile.ShowGuides}");
        }
    }
}
