using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Core.Abstractions;
using Core.Domain;
using Core.Dto;

namespace Core.Storage;

public sealed class FileCatalogStore(string path) : ICatalogStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly string _path = Path.GetFullPath(path);
    private readonly object _gate = new();
    private Dictionary<string, Product>? _cache;

    private Dictionary<string, Product> EnsureLoaded()
    {
        if (_cache is not null)
            return _cache;

        try
        {
            return _cache = ReadCollection(_path);
        }
        catch (IOException ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return _cache = new(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static Dictionary<string, Product> ReadCollection(string path, string? defaultUnit = null)
    {
        using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        var dtos = JsonSerializer.Deserialize<List<ProductDto?>>(file, Options)
            ?? throw new DomainException("JSON має містити масив товарів.");
        var products = new Dictionary<string, Product>(dtos.Count, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < dtos.Count; i++)
        {
            var dto = dtos[i] ?? throw new DomainException($"Запис {i + 1}: очікується товар.");
            if (dto.Unit is null && defaultUnit is not null)
                dto = dto with { Unit = defaultUnit };

            Product product;
            try
            {
                product = Product.FromDto(dto);
            }
            catch (ArgumentException ex)
            {
                throw new DomainException($"Запис {i + 1}: {ex.Message}", ex);
            }

            if (!products.TryAdd(product.Id, product))
                throw new DomainException($"Запис {i + 1}: id={product.Id} уже є в масиві.");
        }
        return products;
    }

    private static void WriteCollection(string path, IEnumerable<Product> products)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        var file = File.Open(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (file)
                JsonSerializer.Serialize(file, products.Select(product => product.ToDto()), Options);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private void Save(Dictionary<string, Product> products)
    {
        WriteCollection(_path, products.Values);
        _cache = products;
    }

    public int ImportFrom(string path, string defaultUnit)
    {
        lock (_gate)
        {
            var products = ReadCollection(path, defaultUnit);
            Save(products);
            return products.Count;
        }
    }

    public int ExportTo(string? path = null)
    {
        lock (_gate)
        {
            var products = EnsureLoaded();
            WriteCollection(path is null ? _path : Path.GetFullPath(path), products.Values);
            return products.Count;
        }
    }

    public IReadOnlyList<Product> List()
    {
        lock (_gate)
            return EnsureLoaded().Values.Select(Copy).ToList();
    }

    public Product? GetById(string id)
    {
        lock (_gate)
        {
            var product = EnsureLoaded().GetValueOrDefault(id);
            return product is null ? null : Copy(product);
        }
    }

    public void Add(Product item)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (_gate)
        {
            var products = new Dictionary<string, Product>(EnsureLoaded(), StringComparer.OrdinalIgnoreCase);
            if (!products.TryAdd(item.Id, Copy(item)))
                throw new DomainException($"Запис з id={item.Id} уже існує.");
            Save(products);
        }
    }

    public void Update(Product item)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (_gate)
        {
            var products = new Dictionary<string, Product>(EnsureLoaded(), StringComparer.OrdinalIgnoreCase)
            {
                [item.Id] = Copy(item)
            };
            Save(products);
        }
    }

    public bool Remove(string id)
    {
        lock (_gate)
        {
            var products = new Dictionary<string, Product>(EnsureLoaded(), StringComparer.OrdinalIgnoreCase);
            if (!products.Remove(id))
                return false;
            Save(products);
            return true;
        }
    }

    private static Product Copy(Product product) => Product.FromDto(product.ToDto());
}
