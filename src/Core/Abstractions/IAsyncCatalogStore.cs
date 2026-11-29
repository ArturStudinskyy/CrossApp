using Core.Domain;

namespace Core.Abstractions;

public interface IAsyncCatalogStore
{
    ValueTask<IReadOnlyList<Product>> ListAsync(CancellationToken cancellationToken);
    ValueTask<Product?> GetByIdAsync(string id, CancellationToken cancellationToken);
    ValueTask AddAsync(Product item, CancellationToken cancellationToken);
    ValueTask<bool> TryUpdateAsync(Product item, CancellationToken cancellationToken);
    ValueTask<bool> RemoveAsync(string id, CancellationToken cancellationToken);
}
