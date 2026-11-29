using Core.Abstractions;
using Core.Domain;

namespace Core.Storage;

public sealed class InMemoryCatalogStore(IEnumerable<Product>? seed = null)
    : ICatalogStore, IAsyncCatalogStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Product> _items =
        (seed ?? []).ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<Product> List()
    {
        lock (_gate)
            return _items.Values.ToList();
    }

    public Product? GetById(string id)
    {
        lock (_gate)
            return _items.GetValueOrDefault(id);
    }

    public void Add(Product item)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (_gate)
        {
            if (!_items.TryAdd(item.Id, item))
                throw new DomainException($"Запис з id={item.Id} уже існує.");
        }
    }

    public void Update(Product item)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (_gate)
            _items[item.Id] = item;
    }

    public bool Remove(string id)
    {
        lock (_gate)
            return _items.Remove(id);
    }

    public ValueTask<IReadOnlyList<Product>> ListAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(List());
    }

    public ValueTask<Product?> GetByIdAsync(string id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(GetById(id));
    }

    public ValueTask AddAsync(Product item, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Add(item);
        return ValueTask.CompletedTask;
    }

    public ValueTask<bool> TryUpdateAsync(Product item, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (_gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!_items.ContainsKey(item.Id))
                return ValueTask.FromResult(false);

            _items[item.Id] = item;
            return ValueTask.FromResult(true);
        }
    }

    public ValueTask<bool> RemoveAsync(string id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(Remove(id));
    }
}
