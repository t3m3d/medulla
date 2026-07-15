using System.Diagnostics;
using Medulla.Core.Abstractions;
using Medulla.Core.Models;
using Medulla.Core.Services;
using Medulla.Services;

namespace Medulla.Tests;

internal static class Program
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Contains("--single-instance-probe", StringComparer.Ordinal))
        {
            using var probe = new SingleInstanceCoordinator(static () => { });
            return probe.IsPrimary ? 1 : 0;
        }

        var tests = new (string Name, Func<Task> Run)[]
        {
            ("window filtering", WindowFilteringAsync),
            ("window grouping", WindowGroupingAsync),
            ("pinned application persistence", PinnedPersistenceAsync),
            ("appearance persistence", AppearancePersistenceAsync),
            ("launcher indexing and search", LauncherIndexingAsync),
            ("Cortex command construction", CortexCommandsAsync),
            ("single-instance signaling", SingleInstanceAsync)
        };
        var failures = 0;
        foreach (var test in tests)
        {
            try
            {
                await test.Run().ConfigureAwait(false);
                Console.WriteLine($"PASS {test.Name}");
            }
            catch (Exception exception)
            {
                failures++;
                Console.Error.WriteLine($"FAIL {test.Name}: {exception.Message}");
            }
        }

        Console.WriteLine($"{tests.Length - failures}/{tests.Length} tests passed");
        return failures == 0 ? 0 : 1;
    }

    private static Task WindowFilteringAsync()
    {
        var filter = new WindowEligibility(99);
        Check(filter.IsEligible(Window(1)), "Normal window rejected.");
        Check(!filter.IsEligible(Window(99)), "Own window accepted.");
        Check(!filter.IsEligible(Window(1) with { IsToolWindow = true }), "Tool window accepted.");
        Check(!filter.IsEligible(Window(1) with { IsCloaked = true }), "Cloaked window accepted.");
        Check(!filter.IsEligible(Window(1) with { OwnerHandle = 44 }), "Owned window accepted.");
        Check(filter.IsEligible(Window(1) with { OwnerHandle = 44, IsAppWindow = true }), "App window rejected.");
        Check(!filter.IsEligible(Window(1) with { ClassName = "Shell_TrayWnd" }), "Shell taskbar accepted.");
        return Task.CompletedTask;
    }

    private static Task WindowGroupingAsync()
    {
        var groups = new WindowGroupingService().Group(
        [
            Window(1) with { ExecutablePath = @"C:\Apps\Editor.exe", Handle = 1 },
            Window(2) with { ExecutablePath = @"c:\apps\EDITOR.EXE", Handle = 2, IsForeground = true },
            Window(3) with { ExecutablePath = @"C:\Apps\Browser.exe", Handle = 3 }
        ]);
        Equal(2, groups.Count, "Path grouping failed.");
        Equal(2L, groups.Single(group => group.Windows.Count == 2).PrimaryWindow.Handle, "Primary selection failed.");
        return Task.CompletedTask;
    }

    private static async Task PinnedPersistenceAsync()
    {
        var root = TemporaryDirectory();
        try
        {
            var path = Path.Combine(root, "settings.json");
            var first = new PinnedApplicationService(new AtomicJsonSettingsStore(path));
            await first.InitializeAsync().ConfigureAwait(false);
            await first.PinAsync(new PinnedApplication(string.Empty, "Editor", @"C:\Apps\Editor.exe")).ConfigureAwait(false);
            var second = new PinnedApplicationService(new AtomicJsonSettingsStore(path));
            await second.InitializeAsync().ConfigureAwait(false);
            Equal(1, second.Applications.Count, "Pin not persisted.");
            Check(second.IsPinned(@"c:\apps\EDITOR.EXE"), "Pin identity is case-sensitive.");
            await second.UnpinAsync(@"C:\Apps\Editor.exe").ConfigureAwait(false);
            var third = new PinnedApplicationService(new AtomicJsonSettingsStore(path));
            await third.InitializeAsync().ConfigureAwait(false);
            Equal(0, third.Applications.Count, "Unpin not persisted.");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task AppearancePersistenceAsync()
    {
        var root = TemporaryDirectory();
        try
        {
            var path = Path.Combine(root, "settings.json");
            var first = new PinnedApplicationService(new AtomicJsonSettingsStore(path));
            await first.InitializeAsync().ConfigureAwait(false);
            await first.PinAsync(new PinnedApplication(string.Empty, "Editor", @"C:\Apps\Editor.exe")).ConfigureAwait(false);
            await first.UpdateAppearanceAsync(new DockAppearanceSettings
            {
                Theme = "Krypton",
                TransparencyEnabled = true,
                Opacity = 0.62,
                Scale = 0.9,
                Alignment = "Left",
                AccentColor = "#39FF88"
            }).ConfigureAwait(false);

            var second = new PinnedApplicationService(new AtomicJsonSettingsStore(path));
            await second.InitializeAsync().ConfigureAwait(false);
            Equal(1, second.Applications.Count, "Appearance update discarded pins.");
            Equal("Krypton", second.Appearance.Theme, "Theme was not persisted.");
            Equal(0.62, second.Appearance.Opacity, "Opacity was not persisted.");
            Equal("Left", second.Appearance.Alignment, "Alignment was not persisted.");
            Equal("#39FF88", second.Appearance.AccentColor, "Accent was not persisted.");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task LauncherIndexingAsync()
    {
        var root = TemporaryDirectory();
        try
        {
            var nested = Directory.CreateDirectory(Path.Combine(root, "Tools")).FullName;
            await File.WriteAllTextAsync(Path.Combine(root, "Alpha Editor.lnk"), string.Empty).ConfigureAwait(false);
            await File.WriteAllTextAsync(Path.Combine(nested, "Beta Browser.lnk"), string.Empty).ConfigureAwait(false);
            var index = new LauncherIndexService([root], new FakeResolver());
            var entries = await index.BuildAsync().ConfigureAwait(false);
            Equal(2, entries.Count, "Nested shortcuts were missed.");
            var result = LauncherIndexService.Search(entries, "browser").Single();
            Equal("Beta Browser", result.DisplayName, "Search failed.");
            Equal(@"C:\Resolved\Beta Browser.exe", result.TargetPath, "Target resolution failed.");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static Task CortexCommandsAsync()
    {
        const string path = @"C:\A folder\document.txt";
        Sequence(["--open", path], CortexCommandBuilder.Open(path).Arguments, "Open command changed.");
        Sequence(["--reveal", path], CortexCommandBuilder.Reveal(path).Arguments, "Reveal command changed.");
        Sequence(["--pin", path], CortexCommandBuilder.Pin(path).Arguments, "Pin command changed.");
        Sequence(["--pane", "right", "--open", path], CortexCommandBuilder.OpenInPane("RIGHT", path).Arguments, "Pane command changed.");
        try
        {
            _ = CortexCommandBuilder.OpenInPane("center", path);
            throw new InvalidOperationException("Invalid pane accepted.");
        }
        catch (ArgumentOutOfRangeException)
        {
        }

        return Task.CompletedTask;
    }

    private static async Task SingleInstanceAsync()
    {
        using var activated = new ManualResetEventSlim();
        using var first = new SingleInstanceCoordinator(activated.Set);
        Check(first.IsPrimary, "First instance rejected.");
        var executable = Environment.ProcessPath ?? throw new InvalidOperationException("Test executable unavailable.");
        using var child = Process.Start(new ProcessStartInfo(executable, "--single-instance-probe")
        {
            UseShellExecute = false
        }) ?? throw new InvalidOperationException("Probe did not start.");
        await child.WaitForExitAsync().ConfigureAwait(false);
        Equal(0, child.ExitCode, "Second process was accepted.");
        Check(activated.Wait(TimeSpan.FromSeconds(2)), "Activation signal not received.");
    }

    private static WindowSnapshot Window(uint processId) => new(
        10, processId, @"C:\Apps\Test.exe", "Test", "TestWindow", 0, true, false, false,
        false, false, false, false, 100, false, false, DateTimeOffset.UtcNow);

    private static string TemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "Medulla.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void Equal<T>(T expected, T actual, string message) =>
        Check(EqualityComparer<T>.Default.Equals(expected, actual), $"{message} Expected {expected}; got {actual}.");

    private static void Sequence<T>(IEnumerable<T> expected, IEnumerable<T> actual, string message) =>
        Check(expected.SequenceEqual(actual), message);

    private sealed class FakeResolver : IShortcutResolver
    {
        public ValueTask<ShortcutTarget?> ResolveAsync(string shortcutPath, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = Path.GetFileNameWithoutExtension(shortcutPath);
            return ValueTask.FromResult<ShortcutTarget?>(new ShortcutTarget($@"C:\Resolved\{name}.exe", null, null));
        }
    }
}
