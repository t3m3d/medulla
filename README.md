# Medulla

Medulla is a standalone Windows x64 dock and taskbar application for the Cerebrum desktop environment. It uses a macOS-inspired, centered icon dock and Spotlight-like launcher while preserving Windows window-management behavior and safety conventions.

This release is designed to run **alongside Explorer**. It does not replace, stop, hide, or restart the Windows taskbar.

## Cerebrum component map

Cerebrum is the complete desktop environment. Its major components remain independent applications so each one can be built, tested, updated, or recovered without taking down the others.

| Component | Role | Responsibility |
| --- | --- | --- |
| **Cerebrum** | Desktop environment | The overall product, shared visual language, integration contracts, and future optional shell experience. |
| **Medulla** | Taskbar and dock | Running applications, pinned apps, launcher search, clock, calendar, AppBar work-area reservation, and taskbar personalization. |
| **Cortex** | File manager | File browsing and file operations, exposed to the other components only through its command-line interface. |
| **Thalamus** | Window and workspace manager | Window overview, workspaces, tiling, snap layouts, placement, and Mission Control-style navigation. |

```text
Cerebrum desktop environment
├── Medulla   taskbar, dock, launcher, and status surfaces
├── Cortex    file manager
└── Thalamus  window management, workspaces, and overview
```

Medulla, Cortex, and Thalamus do not reference one another's assemblies. Cross-component actions use documented command-line and process boundaries, allowing every component to remain independently runnable.

## Safety guarantees

- The executable is `Medulla.exe`; the project never creates or impersonates `explorer.exe`.
- Explorer is never killed, restarted, hidden, or replaced.
- Winlogon and Windows shell registry settings are never modified.
- Medulla registers ordinary bottom-edge Windows AppBars and removes those reservations when its windows close.
- Cortex remains a separate process with no project or assembly reference.
- A second Medulla process signals the existing instance and exits.
- Settings are written through a same-volume temporary file and atomically replaced, with the previous file retained as a backup.
- Window, icon, process, shortcut, and filesystem work runs away from the WPF dispatcher and uses bounded native calls where Windows applications may hang.

## First-release features

- One DPI-aware AppBar dock per monitor, with bottom work-area reservation.
- Win32 top-level window enumeration plus out-of-process WinEvent hooks.
- A 12-second low-frequency reconciliation pass for events Windows may drop.
- Real application icons and window titles.
- Activate, restore, minimize, and asynchronous close controls.
- Executable-path grouping with a per-window chooser for grouped applications.
- Persistent pinned applications and running-state merging.
- Recursive user and machine Start Menu shortcut indexing.
- A memory-only, Spotlight-style launcher search.
- Clock and calendar flyout.
- Explicit overflow surface for crowded docks.
- Live, persistent personalization with Cerebrum, Krypton Glass, Graphite, and Frost presets.
- Adjustable transparency, scale, corner radius, alignment, and custom accent color.
- Dark Cerebrum styling with hover magnification, running/active dots, minimized opacity, grouped-window badges, and attention accents.
- Privacy-preserving local diagnostic event codes.

## Architecture

`Medulla.Core` contains platform-neutral models and testable policy:

- `Models`: windows, groups, pins, launcher entries, settings, and process commands.
- `Abstractions`: settings and shortcut-resolution boundaries.
- `Services`: filtering, grouping, atomic JSON, pin management, launcher indexing/search, and Cortex command construction.

`Medulla` contains the Windows application:

- `Native`: P/Invoke declarations, event hooks, monitor discovery, icons, window control, and AppBar lifetime.
- `Services`: tracking orchestration, live appearance resources, process launch deadlines, shortcut COM integration, single-instance signaling, and diagnostics.
- `ViewModels`: dock, application, window, and launcher behavior.
- `Views`: the WPF dock and flyouts.

Win32 operations sit behind `IWindowNativeApi`. The core filtering and grouping code has no WPF or native dependency.

## Requirements

- Windows 10 or Windows 11, x64.
- .NET 8 SDK for building.
- .NET 8 Windows Desktop Runtime for framework-dependent execution.

No third-party NuGet packages are required. `global.json` selects the .NET 8 SDK, and the repository-local `NuGet.Config` keeps the restore deterministic and offline-friendly.

## Build

From the repository root:

```powershell
dotnet restore Medulla.sln --configfile NuGet.Config -p:Platform=x64
dotnet build Medulla.sln -c Debug -p:Platform=x64 --no-restore
dotnet build Medulla.sln -c Release -p:Platform=x64 --no-restore
```

Outputs:

- Debug: `src\Medulla\bin\x64\Debug\net8.0-windows\win-x64\Medulla.exe`
- Release: `src\Medulla\bin\x64\Release\net8.0-windows\win-x64\Medulla.exe`

## Automated tests

The test runner deliberately uses no third-party test framework, so a clean machine can run it without downloading packages:

```powershell
dotnet run --project tests\Medulla.Tests\Medulla.Tests.csproj -c Debug --no-build
```

It covers window filtering, application grouping, atomic pin and appearance persistence, recursive launcher indexing/search, exact Cortex argument construction, and cross-process single-instance signaling.

## Safe launch and testing

1. Leave Explorer and the normal Windows taskbar running.
2. Build Debug first.
3. Launch only the generated `Medulla.exe` shown above. Do not rename it.
4. Confirm the centered Medulla dock appears above the Windows taskbar on each monitor and maximized applications stop above both bars.
5. Open and close a few ordinary applications. Confirm their icons appear/disappear and grouped windows open the chooser.
6. Right-click a running application and choose **Pin to Dock**, or use the `+` control beside a launcher result.
7. Click the Medulla logo, search for a Start Menu application, and launch it.
8. Right-click the Medulla logo, choose **Customize Dock…**, select **Krypton Glass**, and adjust transparency or scale. Confirm changes apply immediately.
9. Click the clock to verify the calendar.
10. Start `Medulla.exe` a second time. It should exit immediately and bring attention to the existing dock.
11. Right-click the Medulla logo and choose **Quit Medulla**. Confirm maximized windows regain the reserved work area.

If Medulla becomes unusable during development, end **Medulla.exe only** in Task Manager. Do not end Explorer. Windows removes an AppBar reservation when its owning window is destroyed; launch Medulla again after correcting the issue.

## Appearance customization

Right-click the Medulla logo and choose **Customize Dock…**. The panel is live: every change updates all monitor docks immediately, then persists after a short debounce.

Built-in presets:

- **Cerebrum**: the default violet-on-ink visual language.
- **Krypton Glass**: a deep-space teal glass surface with crystalline bright-teal accents.
- **Graphite**: restrained neutral black and silver.
- **Frost**: a light translucent surface with dark text.

Available controls include translucent glass on/off, 45–100% surface opacity, 0.82–1.15 dock scale, 6–32 px corner radius, left/center/right alignment, and a custom WPF color or hex accent. Scale changes also update the AppBar reservation so maximized windows never overlap the dock. A one-click reset restores accessible defaults.

Appearance is stored in the same atomic `settings.json` document as pins. Invalid themes, colors, alignments, and out-of-range numeric values are sanitized before use.

## Settings and diagnostics

Local files live under:

```text
%LOCALAPPDATA%\Cerebrum\Medulla\
  settings.json
  settings.json.bak
  logs\medulla-diagnostic.log
```

Diagnostics contain timestamps, stable event codes, and exception type names only. They do not record window titles, filenames, shortcut targets, command arguments, or personal content. The current log rolls at approximately 2 MB.

If settings are damaged, Medulla attempts the backup and otherwise starts with safe defaults. To reset pins, quit Medulla and move `settings.json` and `settings.json.bak` out of this directory.

## Cortex boundary

Medulla never references Cortex assemblies. `CortexClient` creates a separate `cortex.exe` process using an argument list, with only these supported forms:

```text
cortex.exe --open PATH
cortex.exe --reveal PATH
cortex.exe --pin PATH
cortex.exe --pane left|right --open PATH
```

Paths are passed as individual process arguments rather than interpolated command-line text.

## Current limitations

- The dock is bottom-edge only; its work-area reservation scales with the selected 0.82–1.15 dock size.
- The first release intentionally leaves Explorer running, so the Windows taskbar remains visible beneath Medulla.
- Attention state depends on accessibility alert events and is best effort; not every application emits them.
- Windows can deny executable-path or icon access for elevated/protected processes; Medulla falls back to title/glyph presentation.
- Start Menu refresh occurs at startup. Live shortcut-directory watching is planned.
- Pinned shortcuts whose target cannot be resolved launch correctly but may not merge with the running executable group.
- The calendar is intentionally read-only.
- Appearance and pinned applications are global across monitors; per-monitor profiles and alternate screen edges are not yet available.

## Roadmap: optional Cerebrum shell mode

Shell mode is not part of this release. A future implementation must remain a separate, explicit opt-in deployment layer and include:

1. A signed, versioned shell host distinct from `Medulla.exe`.
2. Preflight checks for Cortex, Medulla, display recovery, and a known-good Explorer path.
3. A timed rollback and a documented keyboard recovery route.
4. Per-user enable/disable tooling that never silently edits Winlogon.
5. Crash-loop detection that restores Explorer automatically only after the user has opted into shell mode.
6. Compatibility work for notification area, system dialogs, virtual desktops, accessibility, and secure desktop transitions.

Until that work is independently reviewed and tested, Medulla remains a safe companion AppBar running beside Explorer.
