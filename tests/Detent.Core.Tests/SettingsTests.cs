using Detent.Core;

namespace Detent.Core.Tests;

public class SettingsTests
{
    [Fact]
    public void RoundTrip_KeepsEveryValue()
    {
        var s = new SnapSettings
        {
            Enabled = false,
            WholeUnits = false,
            Wires = false,
            Edges = false,
            Centres = true,
            Gaps = false,
            Grid = true,
            GridSize = 25,
            VerticalGap = 6,
            HorizontalGap = 60,
            RadiusPixels = 12,
            WireRadiusPixels = 16,
            NeighbourRange = 500,
            ShowGuides = false,
            SuspendKey = SuspendKey.Shift,
            Diagnostics = true,
        };
        var back = SettingsStore.Parse(SettingsStore.Serialise(s));
        Assert.Equal(SettingsStore.Serialise(s), SettingsStore.Serialise(back));
    }

    [Fact]
    public void Serialise_UsesReadableNames()
    {
        var json = SettingsStore.Serialise(new SnapSettings());
        Assert.Contains("\"suspendKey\": \"Ctrl\"", json);
        Assert.Contains("\"wireRadiusPixels\": 12", json);
    }

    [Fact]
    public void Parse_BadJson_GivesDefaults()
    {
        var s = SettingsStore.Parse("{ this is not json");
        Assert.True(s.Enabled);
        Assert.Equal(8, s.RadiusPixels);
    }

    [Fact]
    public void Parse_MissingFields_KeepDefaults()
    {
        var s = SettingsStore.Parse("{ \"grid\": true }");
        Assert.True(s.Grid);
        Assert.True(s.Wires);
        Assert.Equal(10, s.VerticalGap);
    }

    [Fact]
    public void Parse_ClampsOutOfRangeValues()
    {
        var s = SettingsStore.Parse("{ \"radiusPixels\": 0, \"gridSize\": -5, \"neighbourRange\": 999999, // comment\n }");
        Assert.Equal(1, s.RadiusPixels);
        Assert.Equal(1, s.GridSize);
        Assert.Equal(SnapSettings.EverythingInView, s.NeighbourRange);
    }

    [Fact]
    public void Parse_Version1File_SwapsTheOldDefaultRangeForEverythingInView()
    {
        // 1.0.1 and older saved every value, so most files hold the old default of 300 without anyone choosing it.
        var s = SettingsStore.Parse("{ \"version\": 1, \"neighbourRange\": 300, \"radiusPixels\": 24 }");
        Assert.Equal(SnapSettings.EverythingInView, s.NeighbourRange);
        Assert.Equal(24, s.RadiusPixels);
        Assert.Equal(SnapSettings.CurrentVersion, s.Version);
    }

    [Theory]
    [InlineData("{ \"version\": 1, \"neighbourRange\": 800 }", 800)] // edited by hand
    [InlineData("{ \"version\": 2, \"neighbourRange\": 300 }", 300)] // picked in the menu
    public void Parse_KeepsARangeSomeoneChose(string json, int expected)
    {
        var s = SettingsStore.Parse(json);
        Assert.Equal(expected, s.NeighbourRange);
        Assert.Equal(expected, SettingsStore.Parse(SettingsStore.Serialise(s)).NeighbourRange);
    }

    [Fact]
    public void SaveAndLoad_UseTheGivenFile()
    {
        var folder = Path.Combine(Path.GetTempPath(), "detent-tests-" + Guid.NewGuid().ToString("N"));
        var path = Path.Combine(folder, "settings.json");
        try
        {
            Assert.True(SettingsStore.Load(path).Enabled); // missing file: defaults
            SettingsStore.Save(new SnapSettings { Enabled = false, GridSize = 20 }, path);
            var loaded = SettingsStore.Load(path);
            Assert.False(loaded.Enabled);
            Assert.Equal(20, loaded.GridSize);
            Assert.False(File.Exists(path + ".tmp"));
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void Parse_OldFileWithRemovedKey_StillLoads()
    {
        // 0.1.0 wrote syncGrasshopper2; it was removed when Detent became Grasshopper 1 only.
        var s = SettingsStore.Parse("{ \"syncGrasshopper2\": true, \"centres\": true, \"horizontalGap\": 50 }");
        Assert.True(s.Centres);
        Assert.Equal(50, s.HorizontalGap);
        Assert.DoesNotContain("syncGrasshopper2", SettingsStore.Serialise(s));
    }
}
