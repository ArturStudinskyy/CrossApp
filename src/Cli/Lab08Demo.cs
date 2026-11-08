using System.Globalization;
using System.Text.Json;
using Core;
using Core.Services;
using Core.Storage;

internal static class Lab08Demo
{
    public static async Task<int> RunAsync(string[] args)
    {
        string? path = null;
        bool streaming = false;
        bool showProgress = false;
        int? timeoutMs = null;

        foreach (string arg in args)
        {
            switch (arg.ToLowerInvariant())
            {
                case "--lab08":
                case "--file":
                    continue;
                case "--stream":
                    streaming = true;
                    continue;
                case "--progress":
                    showProgress = true;
                    continue;
            }

            const string timeoutOption = "--timeout-ms=";
            if (arg.StartsWith(timeoutOption, StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(arg.AsSpan(timeoutOption.Length), NumberStyles.None,
                    CultureInfo.InvariantCulture, out int milliseconds))
            {
                timeoutMs = milliseconds;
            }
            else if (!arg.StartsWith("--", StringComparison.Ordinal) && path is null)
            {
                path = arg;
            }
            else
            {
                Console.Error.WriteLine("Використання: --lab08 [файл.json] " +
                    "[--stream] [--progress] [--timeout-ms=N]");
                return 2;
            }
        }

        path ??= Path.Combine(AppContext.BaseDirectory, "data", "sample.json");
        using var userSource = new CancellationTokenSource();
        using var timeoutSource = new CancellationTokenSource();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            userSource.Token, timeoutSource.Token);

        ConsoleCancelEventHandler cancel = (_, e) =>
        {
            e.Cancel = true;
            userSource.Cancel();
        };
        Console.CancelKeyPress += cancel;
        try
        {
            if (timeoutMs == 0)
                timeoutSource.Cancel();
            else if (timeoutMs is int delay)
                timeoutSource.CancelAfter(delay);

            var importer = new JsonCatalogImporter();
            var service = new CatalogService(new InMemoryCatalogStore());
            IProgress<int>? progress = showProgress ? new ConsoleImportProgress(streaming) : null;
            int added = streaming
                ? await service.ImportStreamingAsync(importer.StreamAsync(path), linked.Token, progress)
                : await service.ImportAsync(importer, path, linked.Token, progress);
            Console.WriteLine($"Імпортовано записів: {added}");
            return 0;
        }
        catch (OperationCanceledException) when (linked.IsCancellationRequested)
        {
            Console.WriteLine("Імпорт скасовано.");
            if (timeoutSource.IsCancellationRequested && !userSource.IsCancellationRequested)
                Console.WriteLine("Причина: вичерпано час очікування.");
            return 130;
        }
        catch (DomainException ex)
        {
            Console.Error.WriteLine($"Дані відхилено: {ex.Message}");
        }
        catch (FileNotFoundException)
        {
            Console.Error.WriteLine($"Файл не знайдено: {path}");
        }
        catch (DirectoryNotFoundException)
        {
            Console.Error.WriteLine($"Файл не знайдено: {path}");
        }
        catch (JsonException ex)
        {
            Console.Error.WriteLine($"Помилка формату JSON: {ex.Message}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Console.Error.WriteLine($"Не вдалося прочитати файл: {ex.Message}");
        }
        finally
        {
            Console.CancelKeyPress -= cancel;
        }

        return 1;
    }

    private sealed class ConsoleImportProgress(bool streaming) : IProgress<int>
    {
        public void Report(int value) =>
            Console.WriteLine(streaming ? $"Опрацьовано записів: {value}" : $"Прогрес: {value}%");
    }
}
