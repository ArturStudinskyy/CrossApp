using System.Runtime.CompilerServices;
using Core.Abstractions;
using Core.Domain;
using Core.Events;
using Core.Services;
using Core.Storage;

namespace Core.Tests;

public sealed class ImportTests
{
    [Fact]
    public async Task ImportAsync_WhenAlreadyCancelled_ThrowsBeforeOpeningFile()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var service = new CatalogService(new InMemoryCatalogStore());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.ImportAsync(new JsonCatalogImporter(), "unused.json", source.Token));
    }

    [Fact]
    public async Task ImportAsync_WhenTimeoutExpires_CancelsWithoutUserSignal()
    {
        using var user = new CancellationTokenSource();
        using var timeout = new CancellationTokenSource();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(user.Token, timeout.Token);
        var service = new CatalogService(new InMemoryCatalogStore());
        Task<int> importing = service.ImportAsync(new WaitingImporter(), "unused.json", linked.Token);
        timeout.CancelAfter(TimeSpan.FromMilliseconds(30));

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            importing.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(linked.Token, error.CancellationToken);
        Assert.True(timeout.IsCancellationRequested);
        Assert.False(user.IsCancellationRequested);
    }

    [Fact]
    public async Task ImportAsync_WithInvalidSecondRecord_RejectsBeforeAdding()
    {
        string path = Path.Combine(Path.GetTempPath(), $"crossapp-{Guid.NewGuid():N}.json");
        var service = new CatalogService(new InMemoryCatalogStore());
        try
        {
            await File.WriteAllTextAsync(path, """
                [
                  {"id":"P-1","sku":"SKU-1","name":"Кабель","unit":"м","quantity":5},
                  {"id":"P-2","sku":"SKU-2","name":"Гвинт","unit":"шт","quantity":0}
                ]
                """);

            var error = await Assert.ThrowsAsync<DomainException>(() =>
                service.ImportAsync(new JsonCatalogImporter(), path));
            Assert.Contains("Запис 2", error.Message);
            Assert.Empty(service.All());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ImportAsync_SkipsDuplicateIdsAndOnlyRaisesEventsForAddedItems()
    {
        var existing = Item("P-1", 10);
        var service = new CatalogService(new InMemoryCatalogStore([existing]));
        var events = new List<CatalogChangedEventArgs>();
        service.Changed += (_, e) => events.Add(e);
        var importer = new FixedImporter([Item("p-1", 90), Item("P-2", 5), Item("P-2", 1)]);

        Assert.Equal(1, await service.ImportAsync(importer, "unused.json"));
        Assert.Equal(0, await service.ImportAsync(importer, "unused.json"));
        Assert.Equal(10, service.Find("P-1")!.Quantity);
        Assert.Equal(5, service.Find("P-2")!.Quantity);
        var change = Assert.Single(events);
        Assert.Equal("P-2", change.Id);
        Assert.Equal(CatalogChangeKind.Added, change.Kind);
    }

    [Fact]
    public async Task ImportAsync_ReportsPercentOfProcessedRecordsIncludingDuplicates()
    {
        var service = new CatalogService(new InMemoryCatalogStore([Item("P-1", 10)]));
        var importer = new FixedImporter([Item("P-1", 8), Item("P-2", 4), Item("P-3", 2)]);
        var values = new List<int>();

        await service.ImportAsync(importer, "unused.json", progress: new InlineProgress(values.Add));

        Assert.Equal(new[] { 0, 33, 66, 100 }, values);
    }

    [Fact]
    public async Task ImportStreamingAsync_WhenCancelled_CanResumeWithoutRepeatingEvents()
    {
        using var source = new CancellationTokenSource();
        var service = new CatalogService(new InMemoryCatalogStore());
        var events = new List<CatalogChangedEventArgs>();
        service.Changed += (_, e) => events.Add(e);
        var items = new[] { Item("P-1", 5), Item("P-2", 7) };
        var progress = new InlineProgress(_ => source.Cancel());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            service.ImportStreamingAsync(Stream(items), source.Token, progress));
        Assert.Equal("P-1", Assert.Single(service.All()).Id);

        Assert.Equal(1, await service.ImportStreamingAsync(Stream(items)));
        Assert.Equal(new[] { "P-1", "P-2" }, events.Select(e => e.Id));
    }

    private static Product Item(string id, int quantity) =>
        Product.Create(id, $"SKU-{id}", "Кабель", "м", quantity);

    private static async IAsyncEnumerable<Product> Stream(IEnumerable<Product> items,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        foreach (var item in items)
        {
            await Task.Yield();
            ct.ThrowIfCancellationRequested();
            yield return item;
        }
    }

    private sealed class FixedImporter(IReadOnlyList<Product> items) : ICatalogImporter
    {
        public Task<IReadOnlyList<Product>> LoadAsync(string path, CancellationToken ct) =>
            Task.FromResult(items);
    }

    private sealed class WaitingImporter : ICatalogImporter
    {
        public async Task<IReadOnlyList<Product>> LoadAsync(string path, CancellationToken ct)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return [];
        }
    }

    private sealed class InlineProgress(Action<int> report) : IProgress<int>
    {
        public void Report(int value) => report(value);
    }
}
