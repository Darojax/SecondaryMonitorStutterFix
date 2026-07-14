using System.Text.Json;
using System.Text.Json.Serialization;

namespace SecondaryMonitorStutterFix;

internal sealed class AppSettings
{
    public int SchemaVersion { get; set; } = 1;
    public bool FixEnabled { get; set; } = true;
    public List<string> EnabledMonitorIds { get; set; } = [];
    public Dictionary<string, string> MonitorNames { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public SurfaceMode SurfaceMode { get; set; } = SurfaceMode.Standard;
    public int CadenceHz { get; set; } = 120;
    public bool SynchronizedScheduling { get; set; }
}

internal static class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    internal static string DirectoryPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SecondaryMonitorStutterFix");

    internal static string FilePath { get; } = Path.Combine(DirectoryPath, "settings.json");

    internal static AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                return new AppSettings();
            }

            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), JsonOptions)
                           ?? new AppSettings();
            settings.EnabledMonitorIds = settings.EnabledMonitorIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            settings.MonitorNames = new Dictionary<string, string>(
                settings.MonitorNames ?? new Dictionary<string, string>(),
                StringComparer.OrdinalIgnoreCase);
            settings.CadenceHz = settings.CadenceHz is 60 or 120 or 240 ? settings.CadenceHz : 120;
            settings.SurfaceMode = Enum.IsDefined(settings.SurfaceMode)
                ? settings.SurfaceMode
                : SurfaceMode.Standard;
            return settings;
        }
        catch (Exception exception)
        {
            AppLog.Write("Could not load settings; defaults will be used.", exception);
            return new AppSettings();
        }
    }

    internal static void Save(AppSettings settings)
    {
        Directory.CreateDirectory(DirectoryPath);
        var temporaryPath = FilePath + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(temporaryPath, FilePath, overwrite: true);
    }
}
