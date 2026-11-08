using Core.Domain;
using Core.Events;
using Core.Services;
using Core.Storage;

namespace Core.Tests;

public sealed class CatalogServiceTests
{
    [Fact]
    public void Receive_WithNegativeQuantity_ThrowsAndKeepsState()
    {
        var store = new InMemoryCatalogStore();
        var service = new CatalogService(store);
        var product = service.Add("SKU-1", "Кабель", "м", 10);

        Assert.Throws<ArgumentOutOfRangeException>(() => service.Receive(product.Id, -5));
        Assert.Equal(10, store.GetById(product.Id)!.Quantity);
    }

    [Fact]
    public void Issue_WithInsufficientStock_ThrowsDomainExceptionAndKeepsState()
    {
        var product = Product.Create("P-1", "SKU-1", "Кабель", "м", 10);
        var service = new CatalogService(new InMemoryCatalogStore([product]));
        var events = new List<CatalogChangedEventArgs>();
        service.Changed += (_, e) => events.Add(e);

        Assert.Throws<DomainException>(() => service.Issue(product.Id, 11));
        Assert.Equal(10, product.Quantity);
        Assert.Empty(events);
    }

    [Fact]
    public void Add_RaisesChangedExactlyOnce()
    {
        var service = new CatalogService(new InMemoryCatalogStore());
        var events = new List<CatalogChangedEventArgs>();
        service.Changed += (_, e) => events.Add(e);

        var product = service.Add("SKU-2", "Гвинт", "шт", 7);

        var change = Assert.Single(events);
        Assert.Equal(CatalogChangeKind.Added, change.Kind);
        Assert.Equal(product.Id, change.Id);
    }
}
