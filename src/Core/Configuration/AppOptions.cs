namespace Core.Configuration;

public sealed class AppOptions
{
    public string EnvironmentName { get; init; } = "Production";
    public StorageOptions Storage { get; init; } = new();
    public LoggingOptions Logging { get; init; } = new();
    public WarehouseOptions Warehouse { get; init; } = new();
}

public sealed class StorageOptions
{
    public string DataPath { get; init; } = "data";
    public string FileName { get; init; } = "items.json";

    public string ResolveFullPath(string baseDirectory)
    {
        if (string.IsNullOrWhiteSpace(DataPath))
            throw new ArgumentException("Storage:DataPath не може бути порожнім.");
        if (string.IsNullOrWhiteSpace(FileName) || FileName is "." or ".." ||
            !string.Equals(Path.GetFileName(FileName), FileName, StringComparison.Ordinal))
        {
            throw new ArgumentException("Storage:FileName має містити лише назву файла.");
        }

        return Path.GetFullPath(Path.Combine(DataPath, FileName), baseDirectory);
    }
}

public sealed class LoggingOptions
{
    public string MinimumLevel { get; init; } = "Information";
}

public sealed class WarehouseOptions
{
    public string DefaultUnit { get; init; } = "шт";
}
