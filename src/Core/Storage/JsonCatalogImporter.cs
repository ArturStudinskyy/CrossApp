using System.Runtime.CompilerServices;
using System.Text.Json;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;

namespace Core.Storage;

public sealed class JsonCatalogImporter : ICatalogImporter
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<IReadOnlyList<Product>> LoadAsync(string path, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        await using var stream = Open(path);
        var dtos = await ReadDtosAsync(stream, path, ct);

        var products = new List<Product>(dtos.Count);
        for (int i = 0; i < dtos.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            products.Add(Convert(dtos[i], i + 1));
        }

        return products;
    }

    public async IAsyncEnumerable<Product> StreamAsync(string path,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        await using var stream = Open(path);
        int number = 0;
        await foreach (var dto in JsonSerializer.DeserializeAsyncEnumerable<ProductDto>(
            stream, Options, ct))
        {
            ct.ThrowIfCancellationRequested();
            yield return Convert(dto, ++number);
        }

        // Десеріалізатор потоку повертає порожню послідовність і для [] , і для null.
        if (number == 0)
        {
            ct.ThrowIfCancellationRequested();
            stream.Position = 0;
            await ReadDtosAsync(stream, path, ct);
        }
    }

    private static FileStream Open(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);

    private static async Task<List<ProductDto?>> ReadDtosAsync(Stream stream, string path,
        CancellationToken ct) =>
        await JsonSerializer.DeserializeAsync<List<ProductDto?>>(stream, Options, ct)
        ?? throw new DomainException($"Файл {Path.GetFileName(path)} не містить списку.");

    private static Product Convert(ProductDto? dto, int number)
    {
        if (dto is null)
            throw new DomainException($"Запис {number}: очікується товар.");
        if (dto.Quantity == 0)
            throw new DomainException($"Запис {number}: кількість постачання не може бути 0.");

        try
        {
            return Product.FromDto(dto);
        }
        catch (ArgumentException ex)
        {
            throw new DomainException($"Запис {number}: {ex.Message}", ex);
        }
    }
}
