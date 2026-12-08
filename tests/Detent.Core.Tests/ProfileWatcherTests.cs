using Detent.Core;

namespace Detent.Core.Tests;

public class ProfileWatcherTests
{
    [Fact]
    public void Save_FromAnotherCopy_IsNoticed()
    {
        var folder = Path.Combine(Path.GetTempPath(), "detent-watch-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(folder, "settings.json");
        try
        {
            using var changed = new ManualResetEventSlim();
            using var watcher = new ProfileWatcher(path, changed.Set, debounceMilliseconds: 50);

            // Save writes a temporary file and renames it over the profile; the watcher must still see it.
            SettingsStore.Save(new SnapSettings { Grid = true }, path);

            Assert.True(changed.Wait(TimeSpan.FromSeconds(5)), "no change notification within 5 s");
            Assert.True(SettingsStore.Load(path).Grid);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        }
    }
}
