using Detent.GH1.Snapping;
using Detent.GH1.UI;
using Grasshopper.Kernel;

namespace Detent.GH1
{
    /// <summary>Runs once when Grasshopper loads the plugin: loads the profile and hooks the canvas and menu.</summary>
    public class DetentPriority : GH_AssemblyPriority
    {
        public override GH_LoadingInstruction PriorityLoad()
        {
            Profile.Load();
            CanvasHook.Start();
            DetentMenu.Start();
            return GH_LoadingInstruction.Proceed;
        }
    }
}
