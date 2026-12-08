using System;
using System.Drawing;
using Grasshopper.Kernel;

namespace Detent.GH1
{
    public class DetentInfo : GH_AssemblyInfo
    {
        public override string Name => "Detent";

        public override Bitmap? Icon => null;

        public override string Description =>
            "Canvas snapping for Grasshopper: straight wires, aligned edges, even gaps and an optional grid, " +
            "with whole-unit moves that never drift. Settings are in the Detent menu.";

        // Never change this ID: Grasshopper uses it to identify the plugin.
        public override Guid Id => new Guid("b015588b-21f3-4235-bc97-e581dea42b50");

        public override string AuthorName => "BA";

        public override string AuthorContact => "";

        // Three parts, to match the Yak package version (1.0.0, not 1.0.0.0).
        public override string AssemblyVersion => GetType().Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
    }
}
