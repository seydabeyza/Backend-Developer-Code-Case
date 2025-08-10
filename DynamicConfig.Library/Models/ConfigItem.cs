
namespace DynamicConfig.Library.Models;

public class ConfigItem
{
    public string Id { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string Type { get; set; } = default!; // "String", "Int", "Long", "Bool", "Double"
    public string Value { get; set; } = default!;
    public bool IsActive { get; set; }
    public string ApplicationName { get; set; } = default!;
}

public class ConfigUpdateMessage
{
    public string ApplicationName { get; set; } = default!;
    public string ChangedKey { get; set; } = default!;
}
