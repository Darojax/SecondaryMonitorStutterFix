namespace SecondaryMonitorStutterFix;

internal static class AppLog
{
    private const long MaximumLogBytes = 1024 * 1024;
    private static readonly object SyncRoot = new();
    internal static string FilePath => Path.Combine(SettingsStore.DirectoryPath, "activity.log");

    internal static void Write(string message, Exception? exception = null)
    {
        try
        {
            lock (SyncRoot)
            {
                Directory.CreateDirectory(SettingsStore.DirectoryPath);
                if (File.Exists(FilePath) && new FileInfo(FilePath).Length > MaximumLogBytes)
                {
                    File.Move(FilePath, FilePath + ".old", overwrite: true);
                }

                var detail = exception is null ? string.Empty : $"{Environment.NewLine}{exception}";
                File.AppendAllText(
                    FilePath,
                    $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz} {message}{detail}{Environment.NewLine}");
            }
        }
        catch
        {
            // Logging must never interfere with the workaround.
        }
    }
}
