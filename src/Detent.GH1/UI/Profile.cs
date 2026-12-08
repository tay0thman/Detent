using System;
using System.IO;
using Detent.Core;
using Rhino;

namespace Detent.GH1.UI
{
    /// <summary>The live snapping profile for Grasshopper 1, kept in step with the shared settings file.</summary>
    internal static class Profile
    {
        private static SnapSettings _current = new SnapSettings();
        private static ProfileWatcher? _watcher;

        public static SnapSettings Current => _current;

        public static event Action? Changed;

        /// <summary>True when Detent has anything to do during a drag.</summary>
        public static bool Active => _current.Enabled || _current.WholeUnits;

        public static void Load()
        {
            _current = SettingsStore.Load();
            try
            {
                _watcher ??= new ProfileWatcher(SettingsStore.DefaultPath,
                    () => RhinoApp.InvokeOnUiThread(new Action(Reload)));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                Log.Once("watch the settings file", ex);
            }
        }

        /// <summary>Changes the profile, saves it, and tells the canvas and Grasshopper 2.</summary>
        public static void Update(Action<SnapSettings> change)
        {
            var next = _current.Clone();
            change(next);
            Replace(next.Normalise(), save: true);
        }

        public static void Reset() => Replace(new SnapSettings(), save: true);

        private static void Reload() => Replace(SettingsStore.Load(), save: false);

        private static void Replace(SnapSettings next, bool save)
        {
            var same = SettingsStore.Serialise(next) == SettingsStore.Serialise(_current);
            _current = next;
            if (save)
            {
                try
                {
                    SettingsStore.Save(next);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    Log.Once("save settings", ex);
                }
            }
            if (!same)
                Changed?.Invoke();
        }
    }
}
