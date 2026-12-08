using Core;
using Core.Abstractions;
using Core.Domain;
using Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure;

public sealed class EfCatalogStore(AppDbContext db) : ICatalogStore, IAsyncCatalogStore
{
    public IReadOnlyList<Product> List() =>
        db.Products.AsNoTracking().OrderBy(row => row.Sku).AsEnumerable().Select(ToDomain).ToArray();

    public Product? GetById(string id) =>
        db.Products.AsNoTracking().SingleOrDefault(row => row.Id == id) is { } row ? ToDomain(row) : null;

    public void Add(Product item)
    {
        var row = ToRow(item);
        db.Products.Add(row);
        SaveChanges(row);
    }

    public void Update(Product item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var row = db.Products.SingleOrDefault(row => row.Id == item.Id);
        if (row is null)
        {
            Add(item);
            return;
        }

        ReplaceValues(row, item);
        SaveChanges(row);
    }

    public bool Remove(string id)
    {
        var row = db.Products.SingleOrDefault(row => row.Id == id);
        if (row is null)
            return false;

        db.Products.Remove(row);
        return SaveChanges(row);
    }

    public async ValueTask<IReadOnlyList<Product>> ListAsync(CancellationToken cancellationToken)
    {
        var rows = await db.Products.AsNoTracking().OrderBy(row => row.Sku).ToListAsync(cancellationToken);
        return rows.Select(ToDomain).ToArray();
    }

    public async ValueTask<Product?> GetByIdAsync(string id, CancellationToken cancellationToken)
    {
        var row = await db.Products.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        return row is null ? null : ToDomain(row);
    }

    public async ValueTask AddAsync(Product item, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var row = ToRow(item);
        db.Products.Add(row);
        await SaveChangesAsync(row, cancellationToken);
    }

    public async ValueTask<bool> TryUpdateAsync(Product item, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);
        var row = await db.Products.SingleOrDefaultAsync(row => row.Id == item.Id, cancellationToken);
        if (row is null)
            return false;

        ReplaceValues(row, item);
        return await SaveChangesAsync(row, cancellationToken);
    }

    public async ValueTask<bool> RemoveAsync(string id, CancellationToken cancellationToken)
    {
        var row = await db.Products.SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (row is null)
            return false;

        db.Products.Remove(row);
        return await SaveChangesAsync(row, cancellationToken);
    }

    private bool SaveChanges(ProductRow row)
    {
        try
        {
            db.SaveChanges();
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        catch (DbUpdateException exception) when (IsDuplicateKey(exception))
        {
            throw new DomainException("Товар з таким ідентифікатором або артикулом уже існує.", exception);
        }
        finally
        {
            db.Entry(row).State = EntityState.Detached;
        }
    }

    private async Task<bool> SaveChangesAsync(ProductRow row, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        catch (DbUpdateException exception) when (IsDuplicateKey(exception))
        {
            throw new DomainException("Товар з таким ідентифікатором або артикулом уже існує.", exception);
        }
        finally
        {
            db.Entry(row).State = EntityState.Detached;
        }
    }

    private static bool IsDuplicateKey(DbUpdateException exception) =>
        exception.InnerException is SqliteException { SqliteExtendedErrorCode: 1555 or 2067 };

    private static Product ToDomain(ProductRow row) =>
        Product.Create(row.Id, row.Sku, row.Name, row.Unit, row.Quantity, row.Note);

    private void ReplaceValues(ProductRow row, Product product)
    {
        var entry = db.Entry(row);
        entry.CurrentValues.SetValues(ToRow(product, row.Id));
        entry.State = EntityState.Modified;
    }

    private static ProductRow ToRow(Product product, string? existingId = null)
    {
        ArgumentNullException.ThrowIfNull(product);
        return new ProductRow
        {
            Id = existingId ?? product.Id,
            Sku = product.Sku,
            Name = product.Name,
            Unit = product.Unit,
            Quantity = product.Quantity,
            Note = product.Note
        };
    }
}
