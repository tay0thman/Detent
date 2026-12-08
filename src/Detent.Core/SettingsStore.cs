using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Detent.Core
{
    /// <summary>
    /// Reads and writes the snapping profile as JSON. Unknown keys are ignored, so files written by older versions
    /// (for example with the removed <c>syncGrasshopper2</c>) still load.
    /// </summary>
    public static class SettingsStore
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            Converters = { new JsonStringEnumConverter() },
        };

        /// <summary>
        /// %APPDATA%\Detent\settings.json on Windows, ~/.config/Detent/settings.json on Mac. Every Rhino session
        /// on the machine reads this file.
        /// </summary>
        public static string DefaultPath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Detent", "settings.json");

        /// <summary>Loads the profile. Returns defaults when the file is missing or cannot be read.</summary>
        public static SnapSettings Load(string? path = null)
        {
            path ??= DefaultPath;
            try
            {
                if (!File.Exists(path))
                    return new SnapSettings();
                return Parse(File.ReadAllText(path));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return new SnapSettings();
            }
        }

        /// <summary>Parses a profile. Returns defaults for anything that is not valid JSON.</summary>
        public static SnapSettings Parse(string json)
        {
            try
            {
                var settings = JsonSerializer.Deserialize<SnapSettings>(json, Options);
                return (settings ?? new SnapSettings()).Normalise();
            }
            catch (JsonException)
            {
                return new SnapSettings();
            }
        }

        public static string Serialise(SnapSettings settings) => JsonSerializer.Serialize(settings, Options);

        /// <summary>Writes the profile through a temporary file, so a reader never sees half a file.</summary>
        public static void Save(SnapSettings settings, string? path = null)
        {
            path ??= DefaultPath;
            var folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);
            var temp = path + ".tmp";
            File.WriteAllText(temp, Serialise(settings));
            File.Move(temp, path, overwrite: true);
        }
    }
}
