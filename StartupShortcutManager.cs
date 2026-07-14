using System.Runtime.InteropServices;

namespace SecondaryMonitorStutterFix;

internal static class StartupShortcutManager
{
    private const string ShortcutFileName = "Secondary Monitor Stutter Fix.lnk";

    internal static string ShortcutPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Startup),
        ShortcutFileName);

    internal static bool IsEnabled() => File.Exists(ShortcutPath);

    internal static (bool Success, string Error) SetEnabled(bool enabled)
    {
        try
        {
            if (!enabled)
            {
                if (File.Exists(ShortcutPath))
                {
                    File.Delete(ShortcutPath);
                }
                return (true, string.Empty);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(ShortcutPath)!);
            var shellType = Type.GetTypeFromProgID("WScript.Shell")
                            ?? throw new InvalidOperationException("Windows Script Host is unavailable.");
            object? shell = null;
            object? shortcut = null;
            try
            {
                shell = Activator.CreateInstance(shellType)
                        ?? throw new InvalidOperationException("Windows Script Host could not be started.");
                shortcut = shellType.InvokeMember(
                    "CreateShortcut",
                    System.Reflection.BindingFlags.InvokeMethod,
                    binder: null,
                    target: shell,
                    args: [ShortcutPath]);
                if (shortcut is null)
                {
                    throw new InvalidOperationException("The Startup shortcut could not be created.");
                }

                var shortcutType = shortcut.GetType();
                shortcutType.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, shortcut, [Application.ExecutablePath]);
                shortcutType.InvokeMember("Arguments", System.Reflection.BindingFlags.SetProperty, null, shortcut, ["--background"]);
                shortcutType.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, shortcut, [AppContext.BaseDirectory]);
                shortcutType.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, shortcut, ["Secondary Monitor Stutter Fix"]);
                shortcutType.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, shortcut, [$"{Application.ExecutablePath},0"]);
                shortcutType.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, shortcut, null);
            }
            finally
            {
                if (shortcut is not null && Marshal.IsComObject(shortcut))
                {
                    Marshal.FinalReleaseComObject(shortcut);
                }
                if (shell is not null && Marshal.IsComObject(shell))
                {
                    Marshal.FinalReleaseComObject(shell);
                }
            }

            return File.Exists(ShortcutPath)
                ? (true, string.Empty)
                : (false, "Windows did not create the Startup shortcut.");
        }
        catch (Exception exception)
        {
            return (false, exception.Message);
        }
    }
}
