using System;
using System.Runtime.InteropServices;
using Grasshopper2.Framework;

// Grasshopper 2 (and Rhino) identify the plugin by this id. Never change it.
[assembly: Guid("630f885a-ca85-4d7e-a75d-b3a19b25da0a")]

namespace Detent.GH2
{
    /// <summary>
    /// The Grasshopper 2 plugin. Grasshopper 2 already snaps objects while dragging, so this plugin does not
    /// replace the drag: it sets Grasshopper 2's own snapping rules, gaps and radii from the shared Detent profile,
    /// and keeps them in step when the profile changes.
    /// </summary>
    public sealed class DetentPlugin : Plugin
    {
        public DetentPlugin()
        {
        }

        public override string Author => "BA";

        public override void OnLoaded()
        {
            base.OnLoaded();
            try
            {
                NativeSnapping.Start();
            }
            catch (Exception ex)
            {
                // Never stop Grasshopper 2 from loading over a settings problem.
                Rhino.RhinoApp.WriteLine($"Detent: could not apply snapping settings to Grasshopper 2: {ex.Message}");
            }
        }
    }
}
