using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using Medulla.Services;
using Medulla.ViewModels;

namespace Medulla.Views;

internal static class DockContextMenuBehavior
{
    private static PersonalizationWindow? _personalizationWindow;

    [ModuleInitializer]
    internal static void Initialize()
    {
        EventManager.RegisterClassHandler(
            typeof(Button),
            ContextMenuService.ContextMenuOpeningEvent,
            new ContextMenuEventHandler(OnContextMenuOpening),
            handledEventsToo: true);
    }

    private static void OnContextMenuOpening(object sender, ContextMenuEventArgs args)
    {
        _ = args;
        if (sender is not Button button || button.ContextMenu is not { } menu)
        {
            return;
        }

        if (button.DataContext is TaskbarItemViewModel item && !item.IsPinned)
        {
            var existing = FindTaggedItem(menu, "runtime-pin");
            if (existing is null)
            {
                menu.Items.Insert(0, new MenuItem
                {
                    Header = "Pin to Dock",
                    Tag = "runtime-pin",
                    Command = item.PinCommand
                });
            }
            else
            {
                existing.Command = item.PinCommand;
            }
        }

        if (button.DataContext is TaskbarViewModel taskbar)
        {
            var customize = FindTaggedItem(menu, "runtime-customize");
            if (customize is null)
            {
                customize = new MenuItem
                {
                    Header = "Customize Dock…",
                    Tag = "runtime-customize",
                    Command = new RelayCommand(OpenPersonalization)
                };
                menu.Items.Insert(0, customize);
                menu.Items.Insert(1, new Separator());
            }

            foreach (var quitItem in menu.Items
                         .OfType<MenuItem>()
                         .Where(candidate => string.Equals(candidate.Header as string, "Quit Medulla", StringComparison.Ordinal)))
            {
                quitItem.Command = taskbar.ExitCommand;
            }
        }
    }

    private static MenuItem? FindTaggedItem(ContextMenu menu, string tag) => menu.Items
        .OfType<MenuItem>()
        .FirstOrDefault(candidate => string.Equals(candidate.Tag as string, tag, StringComparison.Ordinal));

    private static void OpenPersonalization()
    {
        if (_personalizationWindow is not null)
        {
            _personalizationWindow.Activate();
            return;
        }

        var appearance = AppearanceManager.Current;
        if (appearance is null)
        {
            return;
        }

        _personalizationWindow = new PersonalizationWindow(appearance);
        _personalizationWindow.Closed += (_, _) => _personalizationWindow = null;
        _personalizationWindow.Show();
        _personalizationWindow.Activate();
    }
}
