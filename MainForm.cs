using System.Diagnostics;
using Microsoft.Win32;

namespace SecondaryMonitorStutterFix;

internal sealed class MainForm : Form
{
    private static readonly int[] CadenceValues = [60, 120, 240];
    private static readonly int[] CadenceIntervalsMs = [16, 8, 4];

    private readonly AppSettings _settings;
    private readonly bool _startHidden;
    private readonly Icon? _applicationIcon;
    private readonly CheckedListBox _monitorList = new();
    private readonly ComboBox _modePicker = new();
    private readonly ComboBox _cadencePicker = new();
    private readonly Button _refreshButton = new();
    private readonly Button _restartButton = new();
    private readonly CheckBox _fixEnabled = new();
    private readonly CheckBox _showProbe = new();
    private readonly CheckBox _synchronizedScheduling = new();
    private readonly CheckBox _startWithWindows = new();
    private readonly Label _statusLabel = new();
    private readonly Label _frameLabel = new();
    private readonly Label _monitorHelpLabel = new();
    private readonly NotifyIcon _trayIcon = new();
    private readonly ToolStripMenuItem _trayEnableItem = new("Fix enabled");
    private readonly System.Windows.Forms.Timer _renderTimer = new();
    private readonly System.Windows.Forms.Timer _statusTimer = new() { Interval = 1000 };
    private readonly System.Windows.Forms.Timer _recoveryTimer = new() { Interval = 5000 };
    private readonly Dictionary<string, List<AnimatedSurfaceForm>> _surfaceGroups = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<MonitorInfo> _connectedMonitors = [];
    private IDisposable? _schedulingScope;
    private bool _updatingInterface;
    private bool _exitRequested;
    private bool _shownOnce;
    private volatile bool _externalActivationRequested;
    private long _lastRenderTimestamp;
    private long _lastHealthFrameCount = -1;
    private double _intervalTotalMs;
    private double _intervalMaximumMs;
    private int _intervalSamples;
    private double _flushTotalMs;
    private int _flushSamples;
    private string? _lastRuntimeError;

    internal MainForm(bool startHidden)
    {
        _settings = SettingsStore.Load();
        _startHidden = startHidden && _settings.EnabledMonitorIds.Count > 0;
        _applicationIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

        Text = "Secondary Monitor Stutter Fix";
        Icon = _applicationIcon;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(680, 610);
        ClientSize = new Size(760, 660);
        AutoScaleMode = AutoScaleMode.Dpi;

        BuildInterface();
        BuildTrayIcon();
        ApplySettingsToInterface();

        _renderTimer.Tick += (_, _) => RenderCycle();
        _statusTimer.Tick += (_, _) => UpdateStatus();
        _recoveryTimer.Tick += (_, _) => RunRecoveryCheck();
        _statusTimer.Start();
        _recoveryTimer.Start();

        SystemEvents.DisplaySettingsChanged += SystemEventsOnDisplaySettingsChanged;
        SystemEvents.PowerModeChanged += SystemEventsOnPowerModeChanged;
        SystemEvents.SessionSwitch += SystemEventsOnSessionSwitch;

        RefreshMonitorList(restartSurfaces: false);
        AppLog.Write("Application started.");
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (_shownOnce)
        {
            return;
        }

        _shownOnce = true;
        if (_startHidden)
        {
            BeginInvoke(() =>
            {
                if (!_externalActivationRequested)
                {
                    HideSettingsWindow();
                }
            });
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_exitRequested && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            HideSettingsWindow();
            return;
        }

        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        SystemEvents.DisplaySettingsChanged -= SystemEventsOnDisplaySettingsChanged;
        SystemEvents.PowerModeChanged -= SystemEventsOnPowerModeChanged;
        SystemEvents.SessionSwitch -= SystemEventsOnSessionSwitch;
        StopAllSurfaces();
        _renderTimer.Dispose();
        _statusTimer.Dispose();
        _recoveryTimer.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _applicationIcon?.Dispose();
        AppLog.Write("Application stopped.");
        base.OnFormClosed(e);
    }

    private void BuildInterface()
    {
        var page = new TableLayoutPanel
        {
            ColumnCount = 1,
            Dock = DockStyle.Fill,
            Padding = new Padding(22),
            RowCount = 12
        };
        for (var row = 0; row < page.RowCount; row++)
        {
            page.RowStyles.Add(new RowStyle(row == 9 ? SizeType.Percent : SizeType.AutoSize, row == 9 ? 100 : 0));
        }

        var title = new Label
        {
            AutoSize = true,
            Font = new Font(Font.FontFamily, 16, FontStyle.Bold),
            Text = "Secondary Monitor Stutter Fix"
        };

        var explanation = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Fill,
            MaximumSize = new Size(660, 0),
            Padding = new Padding(0, 8, 0, 10),
            Text = "Select every monitor that should receive a small animated DWM keep-alive surface. " +
                   "The application can remain hidden in the notification area."
        };

        _fixEnabled.AutoSize = true;
        _fixEnabled.Font = new Font(Font, FontStyle.Bold);
        _fixEnabled.Text = "Enable the fix on selected monitors";
        _fixEnabled.CheckedChanged += (_, _) =>
        {
            if (_updatingInterface)
            {
                return;
            }

            _settings.FixEnabled = _fixEnabled.Checked;
            _trayEnableItem.Checked = _settings.FixEnabled;
            SaveSettings();
            ReconcileSurfaces();
        };

        var monitorHeader = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0)
        };
        monitorHeader.Controls.Add(new Label
        {
            AutoSize = true,
            Font = new Font(Font, FontStyle.Bold),
            Margin = new Padding(0, 7, 12, 0),
            Text = "Target monitors"
        });
        _refreshButton.AutoSize = true;
        _refreshButton.Text = "Refresh displays";
        _refreshButton.Click += (_, _) => RefreshMonitorList(restartSurfaces: true);
        monitorHeader.Controls.Add(_refreshButton);

        _monitorList.CheckOnClick = true;
        _monitorList.Dock = DockStyle.Top;
        _monitorList.Height = 130;
        _monitorList.IntegralHeight = false;
        _monitorList.ItemCheck += MonitorListOnItemCheck;

        _monitorHelpLabel.AutoSize = true;
        _monitorHelpLabel.ForeColor = SystemColors.GrayText;
        _monitorHelpLabel.Padding = new Padding(0, 4, 0, 4);

        var optionsRow = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = true,
            Padding = new Padding(0, 6, 0, 0)
        };
        optionsRow.Controls.Add(new Label { AutoSize = true, Margin = new Padding(0, 7, 8, 0), Text = "Surface:" });
        _modePicker.DropDownStyle = ComboBoxStyle.DropDownList;
        _modePicker.Items.AddRange(["Standard — 200×10", "Boost — 400×400", "Distributed — four 200×10"]);
        _modePicker.SelectedIndexChanged += (_, _) => ApplyRuntimeOptions();
        optionsRow.Controls.Add(_modePicker);
        optionsRow.Controls.Add(new Label { AutoSize = true, Margin = new Padding(18, 7, 8, 0), Text = "Cadence:" });
        _cadencePicker.DropDownStyle = ComboBoxStyle.DropDownList;
        _cadencePicker.Items.AddRange(["60 Hz", "120 Hz", "240 Hz"]);
        _cadencePicker.SelectedIndexChanged += (_, _) => ApplyRuntimeOptions();
        optionsRow.Controls.Add(_cadencePicker);

        _synchronizedScheduling.AutoSize = true;
        _synchronizedScheduling.Padding = new Padding(0, 8, 0, 0);
        _synchronizedScheduling.Text = "Synchronized scheduling (MMCSS + DwmFlush)";
        _synchronizedScheduling.CheckedChanged += (_, _) => ApplyRuntimeOptions();

        _showProbe.AutoSize = true;
        _showProbe.Padding = new Padding(0, 6, 0, 0);
        _showProbe.Text = "Show animated surfaces clearly (location check only)";
        _showProbe.CheckedChanged += (_, _) =>
        {
            foreach (var surface in AllSurfaces())
            {
                surface.SetProbeVisible(_showProbe.Checked);
            }
        };

        _startWithWindows.AutoSize = true;
        _startWithWindows.Padding = new Padding(0, 6, 0, 0);
        _startWithWindows.Text = "Start automatically when I sign in";
        _startWithWindows.CheckedChanged += StartWithWindowsOnCheckedChanged;

        _restartButton.AutoSize = true;
        _restartButton.Anchor = AnchorStyles.Left;
        _restartButton.Font = new Font(Font, FontStyle.Bold);
        _restartButton.Margin = new Padding(0, 12, 0, 8);
        _restartButton.Padding = new Padding(14, 6, 14, 6);
        _restartButton.Text = "RESTART SURFACES";
        _restartButton.Click += (_, _) => RestartAllSurfaces();

        _statusLabel.AutoSize = true;
        _statusLabel.Font = new Font(Font, FontStyle.Bold);

        _frameLabel.AutoSize = true;
        _frameLabel.ForeColor = SystemColors.GrayText;
        _frameLabel.MaximumSize = new Size(680, 0);
        _frameLabel.Padding = new Padding(0, 4, 0, 0);

        var caution = new Label
        {
            AutoSize = true,
            Dock = DockStyle.Bottom,
            ForeColor = SystemColors.GrayText,
            MaximumSize = new Size(680, 0),
            Text = "Closing this window hides it in the notification area. Use Exit from the tray menu to stop the fix completely."
        };

        page.Controls.Add(title, 0, 0);
        page.Controls.Add(explanation, 0, 1);
        page.Controls.Add(_fixEnabled, 0, 2);
        page.Controls.Add(monitorHeader, 0, 3);
        page.Controls.Add(_monitorList, 0, 4);
        page.Controls.Add(_monitorHelpLabel, 0, 5);
        page.Controls.Add(optionsRow, 0, 6);
        page.Controls.Add(_synchronizedScheduling, 0, 7);
        page.Controls.Add(_showProbe, 0, 8);
        page.Controls.Add(_startWithWindows, 0, 9);
        page.Controls.Add(_restartButton, 0, 10);

        var statusPanel = new FlowLayoutPanel
        {
            AutoSize = true,
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false
        };
        statusPanel.Controls.Add(_statusLabel);
        statusPanel.Controls.Add(_frameLabel);
        statusPanel.Controls.Add(caution);
        page.Controls.Add(statusPanel, 0, 11);
        Controls.Add(page);
    }

    private void BuildTrayIcon()
    {
        _trayEnableItem.CheckOnClick = true;
        _trayEnableItem.CheckedChanged += (_, _) =>
        {
            if (_updatingInterface)
            {
                return;
            }

            _settings.FixEnabled = _trayEnableItem.Checked;
            SetInterfaceChecked(_fixEnabled, _settings.FixEnabled);
            SaveSettings();
            ReconcileSurfaces();
        };

        var openItem = new ToolStripMenuItem("Open settings", null, (_, _) => ShowSettingsWindow());
        var restartItem = new ToolStripMenuItem("Restart surfaces", null, (_, _) => RestartAllSurfaces());
        var dataItem = new ToolStripMenuItem("Open data folder", null, (_, _) => OpenDataFolder());
        var exitItem = new ToolStripMenuItem("Exit", null, (_, _) => ExitApplication());
        var menu = new ContextMenuStrip();
        menu.Items.AddRange([_trayEnableItem, openItem, restartItem, dataItem, new ToolStripSeparator(), exitItem]);

        _trayIcon.Icon = _applicationIcon ?? SystemIcons.Application;
        _trayIcon.Text = "Secondary Monitor Stutter Fix";
        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.Visible = true;
        _trayIcon.DoubleClick += (_, _) => ShowSettingsWindow();
    }

    private void ApplySettingsToInterface()
    {
        _updatingInterface = true;
        try
        {
            _fixEnabled.Checked = _settings.FixEnabled;
            _trayEnableItem.Checked = _settings.FixEnabled;
            _modePicker.SelectedIndex = _settings.SurfaceMode switch
            {
                SurfaceMode.Boost => 1,
                SurfaceMode.Distributed => 2,
                _ => 0
            };
            _cadencePicker.SelectedIndex = Array.IndexOf(CadenceValues, _settings.CadenceHz) switch
            {
                < 0 => 1,
                var index => index
            };
            _synchronizedScheduling.Checked = _settings.SynchronizedScheduling;
            _startWithWindows.Checked = StartupShortcutManager.IsEnabled();
        }
        finally
        {
            _updatingInterface = false;
        }
    }

    private void RefreshMonitorList(bool restartSurfaces)
    {
        try
        {
            var discovered = MonitorInfo.Discover();
            var topologyChanged = TopologySignature(_connectedMonitors) != TopologySignature(discovered);
            _connectedMonitors = discovered;

            _updatingInterface = true;
            _monitorList.BeginUpdate();
            try
            {
                _monitorList.Items.Clear();
                foreach (var monitor in _connectedMonitors)
                {
                    var index = _monitorList.Items.Add(monitor);
                    _monitorList.SetItemChecked(index, ContainsMonitorId(monitor.PersistentId));
                }
            }
            finally
            {
                _monitorList.EndUpdate();
                _updatingInterface = false;
            }

            if (restartSurfaces || topologyChanged)
            {
                RestartAllSurfaces();
            }
            else
            {
                ReconcileSurfaces();
            }

            UpdateStatus();
        }
        catch (Exception exception)
        {
            RecordRuntimeError("Could not refresh the monitor list.", exception);
        }
    }

    private void MonitorListOnItemCheck(object? sender, ItemCheckEventArgs e)
    {
        if (_updatingInterface || _monitorList.Items[e.Index] is not MonitorInfo monitor)
        {
            return;
        }

        var enable = e.NewValue == CheckState.Checked;
        BeginInvoke(() =>
        {
            if (enable)
            {
                if (!ContainsMonitorId(monitor.PersistentId))
                {
                    _settings.EnabledMonitorIds.Add(monitor.PersistentId);
                }
                _settings.MonitorNames[monitor.PersistentId] = monitor.FriendlyName;
            }
            else
            {
                _settings.EnabledMonitorIds.RemoveAll(id =>
                    string.Equals(id, monitor.PersistentId, StringComparison.OrdinalIgnoreCase));
                _settings.MonitorNames.Remove(monitor.PersistentId);
            }

            SaveSettings();
            ReconcileSurfaces();
            UpdateStatus();
        });
    }

    private void ApplyRuntimeOptions()
    {
        if (_updatingInterface || _modePicker.SelectedIndex < 0 || _cadencePicker.SelectedIndex < 0)
        {
            return;
        }

        _settings.SurfaceMode = _modePicker.SelectedIndex switch
        {
            1 => SurfaceMode.Boost,
            2 => SurfaceMode.Distributed,
            _ => SurfaceMode.Standard
        };
        _settings.CadenceHz = CadenceValues[_cadencePicker.SelectedIndex];
        _settings.SynchronizedScheduling = _synchronizedScheduling.Checked;
        SaveSettings();
        RestartAllSurfaces();
    }

    private void StartWithWindowsOnCheckedChanged(object? sender, EventArgs e)
    {
        if (_updatingInterface)
        {
            return;
        }

        var desired = _startWithWindows.Checked;
        var result = StartupShortcutManager.SetEnabled(desired);
        if (result.Success)
        {
            AppLog.Write(desired ? "Launch-at-login shortcut enabled." : "Launch-at-login shortcut disabled.");
            return;
        }

        _updatingInterface = true;
        _startWithWindows.Checked = !desired;
        _updatingInterface = false;
        MessageBox.Show(
            this,
            $"Windows could not update the Startup shortcut.{Environment.NewLine}{Environment.NewLine}{result.Error}",
            "Startup setting failed",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
    }

    private void ReconcileSurfaces()
    {
        if (!_settings.FixEnabled)
        {
            StopAllSurfaces();
            UpdateStatus();
            return;
        }

        var desired = _connectedMonitors
            .Where(monitor => ContainsMonitorId(monitor.PersistentId))
            .ToDictionary(monitor => monitor.PersistentId, StringComparer.OrdinalIgnoreCase);

        foreach (var staleId in _surfaceGroups.Keys.Where(id => !desired.ContainsKey(id)).ToArray())
        {
            CloseSurfaceGroup(staleId);
        }

        foreach (var monitor in desired.Values)
        {
            if (_surfaceGroups.ContainsKey(monitor.PersistentId))
            {
                continue;
            }

            var surfaces = new List<AnimatedSurfaceForm>();
            try
            {
                foreach (var spec in _settings.SurfaceMode.GetSurfaceSpecs())
                {
                    var surface = new AnimatedSurfaceForm(monitor.Screen, spec);
                    surface.SetProbeVisible(_showProbe.Checked);
                    surface.ShowSurface();
                    surfaces.Add(surface);
                }
                _surfaceGroups.Add(monitor.PersistentId, surfaces);
                AppLog.Write($"Surface started on {monitor.FriendlyName} ({monitor.PersistentId}).");
            }
            catch (Exception exception)
            {
                foreach (var surface in surfaces)
                {
                    surface.Close();
                    surface.Dispose();
                }
                RecordRuntimeError($"Could not create a surface on {monitor.FriendlyName}.", exception);
            }
        }

        UpdateRenderInfrastructure();
        UpdateStatus();
    }

    private void UpdateRenderInfrastructure()
    {
        if (_surfaceGroups.Count == 0)
        {
            _renderTimer.Stop();
            _schedulingScope?.Dispose();
            _schedulingScope = null;
            ResetMetrics();
            return;
        }

        var cadenceIndex = Array.IndexOf(CadenceValues, _settings.CadenceHz);
        _renderTimer.Interval = CadenceIntervalsMs[cadenceIndex < 0 ? 1 : cadenceIndex];

        if (_settings.SynchronizedScheduling && _schedulingScope is null)
        {
            _schedulingScope = NativeMethods.EnterSynchronizedScheduling();
        }
        else if (!_settings.SynchronizedScheduling && _schedulingScope is not null)
        {
            _schedulingScope.Dispose();
            _schedulingScope = null;
        }

        if (!_renderTimer.Enabled)
        {
            ResetMetrics();
            _renderTimer.Start();
        }
    }

    private void RestartAllSurfaces()
    {
        StopAllSurfaces();
        ReconcileSurfaces();
    }

    private void StopAllSurfaces()
    {
        _renderTimer.Stop();
        _schedulingScope?.Dispose();
        _schedulingScope = null;
        foreach (var id in _surfaceGroups.Keys.ToArray())
        {
            CloseSurfaceGroup(id);
        }
        _lastHealthFrameCount = -1;
        ResetMetrics();
    }

    private void CloseSurfaceGroup(string id)
    {
        if (!_surfaceGroups.Remove(id, out var surfaces))
        {
            return;
        }

        foreach (var surface in surfaces)
        {
            surface.Close();
            surface.Dispose();
        }
        AppLog.Write($"Surface stopped on {id}.");
    }

    private void RenderCycle()
    {
        var cycleStart = Stopwatch.GetTimestamp();
        if (_lastRenderTimestamp != 0)
        {
            var interval = Stopwatch.GetElapsedTime(_lastRenderTimestamp, cycleStart).TotalMilliseconds;
            _intervalTotalMs += interval;
            _intervalMaximumMs = Math.Max(_intervalMaximumMs, interval);
            _intervalSamples++;
        }
        _lastRenderTimestamp = cycleStart;

        try
        {
            foreach (var surface in AllSurfaces())
            {
                surface.RenderNextFrame(synchronous: _settings.SynchronizedScheduling);
            }

            if (_settings.SynchronizedScheduling)
            {
                var flushStart = Stopwatch.GetTimestamp();
                NativeMethods.FlushComposition();
                _flushTotalMs += Stopwatch.GetElapsedTime(flushStart).TotalMilliseconds;
                _flushSamples++;
            }
        }
        catch (Exception exception)
        {
            RecordRuntimeError("A render cycle failed; surfaces will be recovered.", exception);
        }
    }

    private void RunRecoveryCheck()
    {
        try
        {
            var discovered = MonitorInfo.Discover();
            if (TopologySignature(_connectedMonitors) != TopologySignature(discovered))
            {
                RefreshMonitorList(restartSurfaces: true);
                return;
            }

            var surfaces = AllSurfaces().ToArray();
            var currentFrameCount = surfaces.Sum(surface => surface.FrameCount);
            var unhealthy = surfaces.Any(surface => surface.IsDisposed || !surface.IsHandleCreated) ||
                            (surfaces.Length > 0 && _lastHealthFrameCount == currentFrameCount);
            _lastHealthFrameCount = currentFrameCount;
            if (unhealthy)
            {
                AppLog.Write("Surface health check failed; recreating all surfaces.");
                RestartAllSurfaces();
            }
            else
            {
                ReconcileSurfaces();
            }
        }
        catch (Exception exception)
        {
            RecordRuntimeError("Recovery check failed.", exception);
        }
    }

    private void UpdateStatus()
    {
        var configured = _settings.EnabledMonitorIds.Count;
        var active = _surfaceGroups.Count;
        var connectedTargets = _connectedMonitors.Count(monitor => ContainsMonitorId(monitor.PersistentId));
        var unavailable = Math.Max(0, configured - connectedTargets);
        _monitorHelpLabel.Text = configured == 0
            ? "No target selected. Check one or more connected monitors above."
            : unavailable > 0
                ? $"{configured} configured target(s); {unavailable} currently unavailable."
                : $"{configured} monitor(s) selected. Multiple targets run concurrently.";

        if (!_settings.FixEnabled)
        {
            _statusLabel.ForeColor = SystemColors.GrayText;
            _statusLabel.Text = "Fix disabled";
        }
        else if (active > 0)
        {
            _statusLabel.ForeColor = Color.DarkGreen;
            _statusLabel.Text = $"Fix active on {active} monitor(s)";
        }
        else
        {
            _statusLabel.ForeColor = Color.DarkGoldenrod;
            _statusLabel.Text = configured > 0 ? "Waiting for a configured monitor" : "Waiting for monitor selection";
        }

        var averageInterval = _intervalSamples > 0 ? _intervalTotalMs / _intervalSamples : 0;
        var averageFlush = _flushSamples > 0 ? _flushTotalMs / _flushSamples : 0;
        var surfaceCount = AllSurfaces().Count();
        var synchronization = _settings.SynchronizedScheduling
            ? $" DwmFlush average: {averageFlush:F2} ms."
            : string.Empty;
        var error = _lastRuntimeError is null ? string.Empty : $" Last error: {_lastRuntimeError}";
        _frameLabel.Text = active > 0
            ? $"{surfaceCount} surface(s); average interval {averageInterval:F2} ms; worst {_intervalMaximumMs:F2} ms.{synchronization}{error}"
            : $"No composition surface is currently running.{error}";

        _trayIcon.Text = active > 0
            ? $"Stutter Fix — active on {active} monitor(s)"
            : _settings.FixEnabled ? "Stutter Fix — waiting" : "Stutter Fix — disabled";

        _intervalTotalMs = 0;
        _intervalMaximumMs = 0;
        _intervalSamples = 0;
        _flushTotalMs = 0;
        _flushSamples = 0;
    }

    private void SystemEventsOnDisplaySettingsChanged(object? sender, EventArgs e) => QueueDisplayRecovery();

    private void SystemEventsOnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            QueueDisplayRecovery();
        }
    }

    private void SystemEventsOnSessionSwitch(object sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionUnlock or SessionSwitchReason.SessionLogon or SessionSwitchReason.ConsoleConnect)
        {
            QueueDisplayRecovery();
        }
    }

    private void QueueDisplayRecovery()
    {
        if (IsDisposed || !IsHandleCreated)
        {
            return;
        }

        BeginInvoke(() => RefreshMonitorList(restartSurfaces: true));
    }

    private void ShowSettingsWindow()
    {
        ShowInTaskbar = true;
        Show();
        WindowState = FormWindowState.Normal;
        BringToFront();
        Activate();
    }

    internal void RequestShowSettings()
    {
        _externalActivationRequested = true;

        if (IsDisposed || Disposing || !IsHandleCreated)
        {
            return;
        }

        try
        {
            BeginInvoke(() =>
            {
                if (!IsDisposed && !Disposing)
                {
                    AppLog.Write("Existing instance activated by a second launch.");
                    ShowSettingsWindow();
                }
            });
        }
        catch (InvalidOperationException)
        {
            // The form is shutting down and can no longer accept marshalled calls.
        }
    }

    private void HideSettingsWindow()
    {
        Hide();
        ShowInTaskbar = false;
    }

    private void ExitApplication()
    {
        _exitRequested = true;
        Close();
    }

    private static void OpenDataFolder()
    {
        Directory.CreateDirectory(SettingsStore.DirectoryPath);
        Process.Start(new ProcessStartInfo("explorer.exe", SettingsStore.DirectoryPath) { UseShellExecute = true });
    }

    private void SaveSettings()
    {
        try
        {
            SettingsStore.Save(_settings);
        }
        catch (Exception exception)
        {
            RecordRuntimeError("Settings could not be saved.", exception);
        }
    }

    private void RecordRuntimeError(string message, Exception exception)
    {
        _lastRuntimeError = message;
        AppLog.Write(message, exception);
        UpdateStatus();
    }

    private void SetInterfaceChecked(CheckBox checkBox, bool value)
    {
        _updatingInterface = true;
        checkBox.Checked = value;
        _updatingInterface = false;
    }

    private bool ContainsMonitorId(string id) => _settings.EnabledMonitorIds.Contains(id, StringComparer.OrdinalIgnoreCase);

    private IEnumerable<AnimatedSurfaceForm> AllSurfaces() => _surfaceGroups.Values.SelectMany(surfaces => surfaces);

    private static string TopologySignature(IEnumerable<MonitorInfo> monitors) => string.Join(
        "|",
        monitors.OrderBy(monitor => monitor.PersistentId, StringComparer.OrdinalIgnoreCase).Select(monitor =>
            $"{monitor.PersistentId}:{monitor.Screen.Bounds}:{monitor.Screen.WorkingArea}:{monitor.Screen.Primary}"));

    private void ResetMetrics()
    {
        _lastRenderTimestamp = 0;
        _intervalTotalMs = 0;
        _intervalMaximumMs = 0;
        _intervalSamples = 0;
        _flushTotalMs = 0;
        _flushSamples = 0;
    }
}
