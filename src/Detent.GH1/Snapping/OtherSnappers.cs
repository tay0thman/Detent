using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Detent.GH1.UI;

namespace Detent.GH1.Snapping
{
    /// <summary>
    /// Detects Snapping Gecko. It wraps Grasshopper's drag the same way Detent does, so with both on they either
    /// fight over every drag or one silently does nothing. While Snapping Gecko is switched on, Detent stands
    /// aside and says so; switch Gecko off in its own menu and Detent takes over at once, without a restart.
    /// </summary>
    internal static class OtherSnappers
    {
        private const string GeckoAssemblyName = "SnappingGecko";
        private const string GeckoSettingsType = "weArk.Rhino.SnappingGecko.Settings.SnapSettings";

        private static bool _searched;
        private static Assembly? _gecko;
        private static PropertyInfo? _instance;
        private static PropertyInfo? _toggle;
        private static bool _warned;

        /// <summary>True when Snapping Gecko is loaded.</summary>
        public static bool GeckoLoaded
        {
            get
            {
                Find();
                return _gecko != null;
            }
        }

        /// <summary>
        /// True when Snapping Gecko is loaded and switched on. If its switch cannot be read, it counts as on, so
        /// the two never snap the same drag.
        /// </summary>
        public static bool GeckoActive
        {
            get
            {
                Find();
                if (_gecko == null)
                    return false;
                try
                {
                    var settings = _instance?.GetValue(null);
                    if (settings != null && _toggle?.GetValue(settings) is bool on)
                        return on;
                }
                catch (Exception)
                {
                    // Fall through: assume on.
                }
                return true;
            }
        }

        /// <summary>Where Snapping Gecko was loaded from, for the warning.</summary>
        public static string GeckoFolder
        {
            get
            {
                Find();
                try
                {
                    return Path.GetDirectoryName(_gecko?.Location) ?? "";
                }
                catch (Exception)
                {
                    return "";
                }
            }
        }

        /// <summary>Explains, once per Rhino session, why Detent is not snapping.</summary>
        public static void WarnGeckoOnce()
        {
            if (_warned)
                return;
            _warned = true;
            ExplainGecko();
        }

        public static void ExplainGecko()
        {
            var folder = GeckoFolder;
            Log.Info("Snapping Gecko is switched on, so Detent is standing aside: two snappers on one drag fight each other. " +
                "Switch Snapping Gecko off in its menu and Detent takes over straight away" +
                (folder.Length > 0 ? $", or uninstall it by removing {folder}." : "."));
        }

        private static void Find()
        {
            if (_searched)
                return;
            _searched = true;
            try
            {
                _gecko = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => string.Equals(a.GetName().Name, GeckoAssemblyName, StringComparison.OrdinalIgnoreCase));
                var type = _gecko?.GetType(GeckoSettingsType, throwOnError: false);
                _instance = type?.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static);
                _toggle = type?.GetProperty("GlobalToggle", BindingFlags.Public | BindingFlags.Instance);
            }
            catch (Exception ex)
            {
                Log.Once("check for Snapping Gecko", ex);
            }
        }
    }
}
