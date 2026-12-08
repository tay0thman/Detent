using System;
using System.Collections.Generic;
using Rhino;

namespace Detent.GH1.UI
{
    /// <summary>Reports problems on the Rhino command line, once per kind, so a fault never floods it.</summary>
    internal static class Log
    {
        private static readonly HashSet<string> Seen = new HashSet<string>();

        public static void Once(string what, Exception ex)
        {
            if (Seen.Add(what))
                RhinoApp.WriteLine($"Detent: could not {what}: {ex.GetType().Name}: {ex.Message}");
        }

        public static void Info(string message) => RhinoApp.WriteLine("Detent: " + message);
    }
}
