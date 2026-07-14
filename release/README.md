# Secondary Monitor Stutter Fix 1.0.3

This Windows tray application works around a Desktop Window Manager issue that can make motion on a secondary monitor look uneven even when the media player is presenting frames correctly.

It keeps a tiny, nearly transparent animated composition surface on each selected monitor. The core technique was discovered through the MIT-licensed [Arccalc/Dwmfix](https://github.com/Arccalc/Dwmfix) project, which already supports multiple monitors. It was independently reimplemented here in C#/.NET with persistent hardware-based monitor identities, reconnection handling, automatic recovery, saved settings, and tray operation.

## Installation

1. Exit any older Secondary Monitor Stutter Fix instance from its tray menu.
2. Run `SecondaryMonitorStutterFix-Setup-1.0.3.exe`.
3. Select every monitor that should receive the workaround.
4. Keep the default **Standard**, **120 Hz**, and synchronization-off settings initially.
5. Optionally enable **Start automatically when I sign in**.

The installer is self-contained for 64-bit Windows, requires no separate .NET installation, and needs no administrator privileges. Automatic startup uses the current user's ordinary Startup folder. Uninstall through Windows **Installed Apps**.

Closing the settings window leaves the fix running in the notification area. Choose **Exit** from the tray menu to stop it completely.

Launching the application again while it is already running reopens the existing settings window.

The application does not change HAGS, refresh rates, drivers, display topology, power settings, or the registry, and it does not access the network.

Full technical documentation and the upstream MIT notice are included in the source workspace and installed application directory.

Installer SHA-256: `A9AFE3774FB84205292AEE2EFB484401441EE249E67510B7814DA7754B49933E`
