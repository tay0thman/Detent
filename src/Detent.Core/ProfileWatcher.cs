using System;
using System.IO;
using System.Threading;

namespace Detent.Core
{
    /// <summary>
    /// Calls back when the profile file changes on disk, so an edit made in Grasshopper 1, Grasshopper 2 or a text
    /// editor reaches every running copy. The callback runs on a worker thread; marshal to the UI thread yourself.
    /// </summary>
    public sealed class ProfileWatcher : IDisposable
    {
        private readonly FileSystemWatcher _watcher;
        private readonly Timer _debounce;
        private readonly int _delay;

        public ProfileWatcher(string path, Action changed, int debounceMilliseconds = 200)
        {
            if (changed == null)
                throw new ArgumentNullException(nameof(changed));
            var folder = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
            Directory.CreateDirectory(folder);
            _delay = Math.Max(0, debounceMilliseconds);
            _debounce = new Timer(_ => changed(), null, Timeout.Infinite, Timeout.Infinite);
            _watcher = new FileSystemWatcher(folder, Path.GetFileName(path))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime,
            };
            _watcher.Changed += Poke;
            _watcher.Created += Poke;
            _watcher.Deleted += Poke;
            _watcher.Renamed += Poke;
            _watcher.EnableRaisingEvents = true;
        }

        private void Poke(object sender, FileSystemEventArgs e) => _debounce.Change(_delay, Timeout.Infinite);

        public void Dispose()
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Dispose();
            _debounce.Dispose();
        }
    }
}
