using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Grasshopper.GUI.Canvas.Interaction;
using Grasshopper.Kernel;

namespace Detent.GH1.Snapping
{
    /// <summary>
    /// Reads three private fields of Grasshopper's <see cref="GH_DragInteraction"/>. Every read is optional: if a
    /// future Grasshopper renames a field, Detent falls back to the selection, assumes drag mode, or leaves
    /// Grasshopper's own wire snap in place. Nothing breaks.
    /// </summary>
    internal static class DragAccess
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        private static readonly FieldInfo? AttributesField = typeof(GH_DragInteraction).GetField("m_att", Private);
        private static readonly FieldInfo? ModeField = typeof(GH_DragInteraction).GetField("m_mode", Private);
        private static readonly FieldInfo? GuidesField = typeof(GH_DragInteraction).GetField("_guides", Private);

        /// <summary>The attributes Grasshopper is dragging, or null if they cannot be read.</summary>
        public static IReadOnlyList<IGH_Attributes>? Attributes(GH_DragInteraction drag)
        {
            try
            {
                return AttributesField?.GetValue(drag) as List<IGH_Attributes>;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>True while Alt-drag is making copies (the originals stay put).</summary>
        public static bool IsCopyMode(GH_DragInteraction drag)
        {
            try
            {
                var mode = ModeField?.GetValue(drag);
                return mode != null && Convert.ToInt32(mode) == 1;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>Turns off Grasshopper's built-in horizontal wire snap, which Detent replaces.</summary>
        public static void ClearBuiltInGuides(GH_DragInteraction drag)
        {
            try
            {
                (GuidesField?.GetValue(drag) as IList)?.Clear();
            }
            catch (Exception)
            {
                // Grasshopper's own snap stays on; Detent still applies on top.
            }
        }
    }
}
