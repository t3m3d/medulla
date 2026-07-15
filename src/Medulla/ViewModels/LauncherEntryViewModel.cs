using System.Windows.Input;
using Medulla.Core.Models;
using Medulla.Core.Services;
using Medulla.Services;

namespace Medulla.ViewModels;

public sealed class LauncherEntryViewModel
{
    public LauncherEntryViewModel(
        LauncherEntry entry,
        ProcessLauncher launcher,
        PinnedApplicationService pins,
        DiagnosticLog log,
        Action dismiss)
    {
        DisplayName = entry.DisplayName;
        Glyph = DisplayName.Length > 0 ? DisplayName[..1].ToUpperInvariant() : "•";
        LaunchCommand = new AsyncRelayCommand(async () =>
        {
            dismiss();
            await launcher.LaunchAsync(entry).ConfigureAwait(true);
        }, onException: exception => log.Write("launcher.command.failed", exception));
        PinCommand = new AsyncRelayCommand(async () =>
        {
            var path = entry.LaunchPath;
            await pins.PinAsync(new PinnedApplication(
                PinnedApplicationService.CreateId(path),
                entry.DisplayName,
                path,
                entry.Arguments,
                entry.WorkingDirectory)).ConfigureAwait(true);
        }, () => !pins.IsPinned(entry.LaunchPath), exception => log.Write("launcher.pin.failed", exception));
    }

    public string DisplayName { get; }

    public string Glyph { get; }

    public ICommand LaunchCommand { get; }

    public ICommand PinCommand { get; }
}
