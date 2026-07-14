namespace SecondaryMonitorStutterFix;

internal sealed record MonitorInfo(
    Screen Screen,
    string FriendlyName,
    string PersistentId,
    int RefreshRate)
{
    public string DeviceName => Screen.DeviceName;

    public override string ToString()
    {
        var bounds = Screen.Bounds;
        var refresh = RefreshRate > 0 ? $" @ {RefreshRate} Hz" : string.Empty;
        var primary = Screen.Primary ? " — primary" : string.Empty;
        return $"{FriendlyName} ({bounds.Width}×{bounds.Height}{refresh}){primary}";
    }

    public static IReadOnlyList<MonitorInfo> Discover() =>
        Screen.AllScreens
            .Select(screen =>
            {
                var description = NativeMethods.DescribeDisplay(screen.DeviceName);
                return new MonitorInfo(screen, description.FriendlyName, description.PersistentId, description.RefreshRate);
            })
            .OrderBy(monitor => monitor.Screen.Primary ? 0 : 1)
            .ThenBy(monitor => monitor.Screen.Bounds.X)
            .ThenBy(monitor => monitor.Screen.Bounds.Y)
            .ToArray();
}
