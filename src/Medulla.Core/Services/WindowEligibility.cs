using Medulla.Core.Models;

namespace Medulla.Core.Services;

public sealed class WindowEligibility
{
    private static readonly HashSet<string> ShellWindowClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "Progman",
        "WorkerW",
        "DV2ControlHost"
    };

    private readonly uint _medullaProcessId;

    public WindowEligibility(uint medullaProcessId)
    {
        _medullaProcessId = medullaProcessId;
    }

    public bool IsEligible(WindowSnapshot window)
    {
        if (window.Handle == 0 || window.ProcessId == 0 || window.ProcessId == _medullaProcessId)
        {
            return false;
        }

        if (!window.IsVisible || window.IsCloaked || window.IsChild || window.IsNoActivate)
        {
            return false;
        }

        if (window.IsToolWindow && !window.IsAppWindow)
        {
            return false;
        }

        if (window.OwnerHandle != 0 && !window.IsAppWindow)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(window.Title) || ShellWindowClasses.Contains(window.ClassName))
        {
            return false;
        }

        return true;
    }
}
