using Medulla.Core.Models;

namespace Medulla.Core.Abstractions;

public interface ISettingsStore
{
    Task<MedullaSettings> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(MedullaSettings settings, CancellationToken cancellationToken = default);
}
