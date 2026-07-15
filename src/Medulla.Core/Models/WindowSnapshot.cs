namespace Medulla.Core.Models;

public sealed record WindowSnapshot(
    long Handle,
    uint ProcessId,
    string? ExecutablePath,
    string Title,
    string ClassName,
    long OwnerHandle,
    bool IsVisible,
    bool IsCloaked,
    bool IsToolWindow,
    bool IsAppWindow,
    bool IsChild,
    bool IsNoActivate,
    bool IsMinimized,
    long MonitorHandle,
    bool IsForeground,
    bool RequestsAttention,
    DateTimeOffset ObservedAt);
