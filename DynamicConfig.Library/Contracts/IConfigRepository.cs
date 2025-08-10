
using DynamicConfig.Library.Models;

namespace DynamicConfig.Library.Contracts;

public interface IConfigRepository
{
    Task<IEnumerable<ConfigItem>> GetActiveConfigsAsync(string applicationName, CancellationToken ct);
    Task InsertAsync(ConfigItem item, CancellationToken ct);
    Task UpdateAsync(ConfigItem item, CancellationToken ct);
}
