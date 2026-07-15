namespace Medulla.Core.Models;

public sealed record PinnedApplication(
    string Id,
    string DisplayName,
    string ExecutablePath,
    string? Arguments = null,
    string? WorkingDirectory = null);
