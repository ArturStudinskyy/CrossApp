using System.Reflection;
using System.Text.Json;
using Core;
using Core.Configuration;
using Core.Storage;
using Microsoft.Extensions.Configuration;

internal static class Lab09Demo
{
    public static int Run(string[] args)
    {
        if (args.FirstOrDefault()?.Equals("--lab09", StringComparison.OrdinalIgnoreCase) == true)
            args = args[1..];

        string command = args.FirstOrDefault()?.ToLowerInvariant() ?? "status";
        if (args.FirstOrDefault()?.StartsWith("--", StringComparison.Ordinal) == true)
            command = "status";
        else if (args.Length > 0)
            args = args[1..];

        string? transferPath = null;
        var overrides = new List<string>();
        foreach (string arg in args)
        {
            if (arg.StartsWith("--", StringComparison.Ordinal) && arg.IndexOf('=') > 2)
                overrides.Add(arg);
            else if (!arg.StartsWith("--", StringComparison.Ordinal) && transferPath is null)
                transferPath = arg;
            else
                return PrintUsage();
        }

        if (command is not ("status" or "import" or "export") ||
            (command == "status" && transferPath is not null) ||
            (command == "import" && string.IsNullOrWhiteSpace(transferPath)))
            return PrintUsage();

        try
        {
            string profile = Environment.GetEnvironmentVariable("CROSSAPP_ENVIRONMENT") ?? "Development";
            if (string.IsNullOrWhiteSpace(profile) || profile is "." or ".." ||
                Path.GetFileName(profile) != profile)
                throw new ArgumentException("CROSSAPP_ENVIRONMENT має містити назву профілю.");

            string baseDirectory = AppContext.BaseDirectory;
            var config = new ConfigurationBuilder()
                .SetBasePath(baseDirectory)
                .AddJsonFile("appsettings.json", optional: false)
                .AddJsonFile($"appsettings.{profile}.json", optional: true)
                .AddUserSecrets(Assembly.GetExecutingAssembly(), optional: true)
                .AddEnvironmentVariables(prefix: "CROSSAPP_")
                .AddCommandLine(overrides.ToArray())
                .Build();
            var options = config.Get<AppOptions>() ?? new AppOptions();
            var legacyPath = Environment.GetEnvironmentVariable("CROSSAPP_DATA_PATH");
            var storage = string.IsNullOrWhiteSpace(legacyPath) ? options.Storage : new StorageOptions
            {
                DataPath = legacyPath,
                FileName = options.Storage.FileName
            };
            string catalogPath = storage.ResolveFullPath(baseDirectory);
            if (!Enum.TryParse(options.Logging.MinimumLevel, ignoreCase: true, out LogLevel minimum) ||
                !Enum.IsDefined(minimum))
                throw new ArgumentException("Logging:MinimumLevel має бути Trace, Debug, Information, Warning, Error, Critical або None.");

            Console.WriteLine($"Профіль: {options.EnvironmentName} | Рівень журналу: {minimum}");
            Console.WriteLine($"Файл даних: {catalogPath}");
            bool secretPresent = !string.IsNullOrWhiteSpace(config["Integration:ApiKey"]);
            Console.WriteLine(secretPresent ? "ApiKey: присутній" : "ApiKey: не заданий");

            if (command == "status")
                return 0;

            string? fullTransferPath = transferPath is null ? null : Path.GetFullPath(transferPath);
            if (minimum <= LogLevel.Debug)
                Console.WriteLine($"Debug: {command} | {fullTransferPath ?? catalogPath}");

            var store = new FileCatalogStore(catalogPath);
            if (command == "import")
            {
                int count = store.ImportFrom(fullTransferPath!, options.Warehouse.DefaultUnit);
                Console.WriteLine($"Імпортовано {count} записів.");
            }
            else
            {
                int count = store.ExportTo(fullTransferPath);
                Console.WriteLine($"Експортовано {count} записів.");
            }
            return 0;
        }
        catch (JsonException ex)
        {
            Console.Error.WriteLine($"Помилка формату JSON (рядок {ex.LineNumber + 1}, шлях {ex.Path ?? "$"}).");
        }
        catch (DomainException ex)
        {
            Console.Error.WriteLine($"Дані відхилено: {ex.Message}");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or
            ArgumentException or FormatException)
        {
            Console.Error.WriteLine($"Не вдалося виконати команду: {ex.Message}");
        }
        return 1;
    }

    private static int PrintUsage()
    {
        Console.Error.WriteLine("Використання: --lab09 [status | import файл.json | export [файл.json]] [--Ключ=значення]");
        return 2;
    }

    private enum LogLevel
    {
        Trace, Debug, Information, Warning, Error, Critical, None
    }
}
