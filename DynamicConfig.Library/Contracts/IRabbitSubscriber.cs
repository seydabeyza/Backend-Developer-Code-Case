
using DynamicConfig.Library.Models;

namespace DynamicConfig.Library.Contracts;

public interface IRabbitSubscriber : IDisposable
{
    event Func<ConfigUpdateMessage, Task>? OnConfigUpdatedAsync;
}
