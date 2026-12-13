using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Api.Contracts;
using Core;
using Core.Abstractions;
using Core.Domain;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Api.Tests;

public sealed class ProductApiTests : IDisposable
{
    private const string Products = "/api/products";
    private static readonly SaveProductRequest Cement = new("A-100", "Цемент М400", "мішок", 40);
    private readonly DirectoryInfo _testDirectory = Directory.CreateTempSubdirectory("crossapp-api-");

    private string DatabasePath => Path.Combine(_testDirectory.FullName, "app.db");

    [Fact]
    public async Task Search_sorts_before_paging()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        await client.PostAsJsonAsync(Products, Cement);
        await client.PostAsJsonAsync(Products, Cement with { Sku = "A-200", Quantity = 2 });
        await client.PostAsJsonAsync(Products, Cement with { Sku = "B-300", Quantity = 1 });
        var page = await client.GetFromJsonAsync<ProductPage>(
            $"{Products}?search=a-&sort=quantity&pageSize=1");
        Assert.Equal(2, page!.Total);
        Assert.Equal("A-200", Assert.Single(page.Items).Sku);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"{Products}?sort=bad")).StatusCode);
    }

    [Fact]
    public async Task Product_can_be_created_read_updated_and_deleted()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var post = await client.PostAsJsonAsync(Products, Cement);
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        var created = await post.Content.ReadFromJsonAsync<ProductDto>();
        Assert.NotNull(created);
        Assert.NotNull(post.Headers.Location);
        Assert.EndsWith($"/api/products/{created.Id}", post.Headers.Location.ToString());

        using var read = await client.GetAsync(post.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(created, await read.Content.ReadFromJsonAsync<ProductDto>());

        var changed = Cement with { Name = "Цемент М500", Quantity = 0 };
        using var put = await client.PutAsJsonAsync($"{Products}/{created.Id.ToUpperInvariant()}", changed);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var expected = created with { Name = "Цемент М500", Quantity = 0 };
        Assert.Equal(expected, await put.Content.ReadFromJsonAsync<ProductDto>());
        Assert.Equal(expected, await client.GetFromJsonAsync<ProductDto>(post.Headers.Location));

        using var invalidPut = await client.PutAsJsonAsync(post.Headers.Location, changed with { Name = "" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidPut.StatusCode);
        using var problem = await invalidPut.Content.ReadFromJsonAsync<JsonDocument>();
        Assert.True(problem!.RootElement.GetProperty("errors").TryGetProperty("Name", out _));
        Assert.Equal(expected, await client.GetFromJsonAsync<ProductDto>(post.Headers.Location));

        using var delete = await client.DeleteAsync(post.Headers.Location);
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        using var missing = await client.GetAsync(post.Headers.Location);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        using var missingPut = await client.PutAsJsonAsync(post.Headers.Location, changed);
        Assert.Equal(HttpStatusCode.NotFound, missingPut.StatusCode);
        using var missingDelete = await client.DeleteAsync(post.Headers.Location);
        Assert.Equal(HttpStatusCode.NotFound, missingDelete.StatusCode);
    }

    [Fact]
    public async Task Products_survive_restart_and_duplicate_skus_return_conflict()
    {
        ProductDto saved;
        using (var factory = CreateFactory())
        using (var client = factory.CreateClient())
        using (var post = await client.PostAsJsonAsync(Products, Cement))
        {
            Assert.Equal(HttpStatusCode.Created, post.StatusCode);
            saved = (await post.Content.ReadFromJsonAsync<ProductDto>())!;
        }

        using var restartedFactory = CreateFactory();
        using var restarted = restartedFactory.CreateClient();
        var catalog = await restarted.GetFromJsonAsync<ProductDto[]>(Products);
        Assert.Equal(saved, Assert.Single(catalog!));

        using var duplicate = await restarted.PostAsJsonAsync(Products, Cement with { Sku = " a-100 " });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal("application/problem+json", duplicate.Content.Headers.ContentType?.MediaType);

        using var secondPost = await restarted.PostAsJsonAsync(Products, Cement with { Sku = new string('B', 50) });
        Assert.Equal(HttpStatusCode.Created, secondPost.StatusCode);
        using var conflictingPut = await restarted.PutAsJsonAsync(secondPost.Headers.Location, Cement);
        Assert.Equal(HttpStatusCode.Conflict, conflictingPut.StatusCode);
        var unchanged = await restarted.GetFromJsonAsync<ProductDto>(secondPost.Headers.Location);
        Assert.Equal(new string('B', 50), unchanged!.Sku);
    }

    [Fact]
    public async Task Deleting_a_product_also_deletes_its_batches()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        using var post = await client.PostAsJsonAsync(Products, Cement);
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);
        var saved = (await post.Content.ReadFromJsonAsync<ProductDto>())!;

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Batches.Add(new BatchRow { ProductId = saved.Id, Amount = 40, ReceivedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }

        using var deletion = await client.DeleteAsync(post.Headers.Location);
        Assert.Equal(HttpStatusCode.NoContent, deletion.StatusCode);

        await using var verification = factory.Services.CreateAsyncScope();
        var updatedDb = verification.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await updatedDb.Batches.AnyAsync());
    }

    [Fact]
    public async Task Invalid_fields_are_reported_as_validation_problems()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        using var post = await client.PostAsJsonAsync(Products,
            new SaveProductRequest(" ", new string('x', 201), new string('x', 21), -1));

        Assert.Equal(HttpStatusCode.BadRequest, post.StatusCode);
        Assert.Equal("application/problem+json", post.Content.Headers.ContentType?.MediaType);
        using var problem = await post.Content.ReadFromJsonAsync<JsonDocument>();
        var errors = problem!.RootElement.GetProperty("errors");
        Assert.Equal(new[] { "Name", "Quantity", "Sku", "Unit" },
            errors.EnumerateObject().Select(error => error.Name).Order().ToArray());
        Assert.Empty((await client.GetFromJsonAsync<ProductDto[]>(Products))!);
    }

    [Theory]
    [InlineData("", "application/json", HttpStatusCode.BadRequest)]
    [InlineData("null", "application/json", HttpStatusCode.BadRequest)]
    [InlineData("{", "application/json", HttpStatusCode.BadRequest)]
    [InlineData("{\"sku\":\"X\",\"name\":\"X\",\"unit\":\"шт\",\"quantity\":\"abc\"}", "application/json", HttpStatusCode.BadRequest)]
    [InlineData("{}", "text/plain", HttpStatusCode.UnsupportedMediaType)]
    public async Task Unreadable_request_bodies_return_client_errors(
        string body, string contentType, HttpStatusCode expectedStatus)
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        using var requestBody = new StringContent(body, Encoding.UTF8, contentType);
        using var post = await client.PostAsync(Products, requestBody);

        Assert.Equal(expectedStatus, post.StatusCode);
        Assert.Equal("application/problem+json", post.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Products_can_be_searched_paged_and_filtered_by_stock()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<ICatalogStore>();
            store.Add(Product.Create("1", "A-1", "Цемент", "мішок", 1));
            store.Add(Product.Create("2", "A-2", "Цегла", "шт", 5));
            store.Add(Product.Create("3", "B-3", "Цемент білий", "мішок", 4));
        }

        var all = await client.GetFromJsonAsync<ProductDto[]>(Products);
        Assert.Equal(3, all!.Length);
        var page = await client.GetFromJsonAsync<ProductPage>($"{Products}?page=2&pageSize=1&search=ЦЕМЕНТ");
        Assert.Equal(2, page!.Total);
        Assert.Equal("3", Assert.Single(page.Items).Id);

        var last = await client.GetFromJsonAsync<ProductPage>($"{Products}?page={int.MaxValue}&pageSize=100");
        Assert.Empty(last!.Items);
        Assert.Equal(3, last.Total);

        var lowStock = await client.GetFromJsonAsync<ProductDto[]>($"{Products}/low-stock?threshold=5");
        Assert.Equal(new[] { "1", "3" }, lowStock!.Select(product => product.Id).ToArray());

        using var invalidPage = await client.GetAsync($"{Products}?page=0&pageSize=101");
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);
        using var invalidThreshold = await client.GetAsync($"{Products}/low-stock?threshold=-1");
        Assert.Equal(HttpStatusCode.BadRequest, invalidThreshold.StatusCode);
    }

    [Theory]
    [InlineData(true, HttpStatusCode.Conflict)]
    [InlineData(false, HttpStatusCode.InternalServerError)]
    public async Task Storage_errors_return_problem_details_without_internal_messages(bool domain, HttpStatusCode status)
    {
        const string internalMessage = "Internal exception text at C:/private/catalog.json";
        Exception failure = domain ? new DomainException(internalMessage) : new InvalidOperationException(internalMessage);
        using var factory = CreateFactory(store: new FailingCatalogStore(failure));
        using var client = factory.CreateClient();
        using var post = await client.PostAsJsonAsync(Products, Cement);

        Assert.Equal(status, post.StatusCode);
        Assert.Equal("application/problem+json", post.Content.Headers.ContentType?.MediaType);
        var body = await post.Content.ReadAsStringAsync();
        Assert.DoesNotContain(internalMessage, body);
        Assert.DoesNotContain("C:/private", body);
        Assert.DoesNotContain("stackTrace", body);
        using var problem = JsonDocument.Parse(body);
        Assert.Equal((int)status, problem.RootElement.GetProperty("status").GetInt32());
    }

    [Fact]
    public async Task Development_exposes_the_openapi_contract_and_scalar()
    {
        using var factory = CreateFactory();
        using var client = factory.CreateClient();

        using var document = await client.GetFromJsonAsync<JsonDocument>("/openapi/v1.json");
        var paths = document!.RootElement.GetProperty("paths");
        var collection = paths.GetProperty(Products);
        var schema = collection.GetProperty("get").GetProperty("responses").GetProperty("200")
            .GetProperty("content").GetProperty("application/json").GetProperty("schema");
        Assert.Equal(2, schema.GetProperty("oneOf").GetArrayLength());
        Assert.True(collection.TryGetProperty("post", out _));

        var item = paths.GetProperty($"{Products}/{{id}}");
        Assert.True(item.TryGetProperty("get", out _));
        Assert.True(item.TryGetProperty("put", out _));
        Assert.True(item.TryGetProperty("delete", out _));
        Assert.True(paths.GetProperty($"{Products}/low-stock").TryGetProperty("get", out _));

        using var scalar = await client.GetAsync("/scalar/v1");
        Assert.Equal(HttpStatusCode.OK, scalar.StatusCode);
        Assert.Equal("text/html", scalar.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Production_keeps_documentation_endpoints_disabled()
    {
        using var factory = CreateFactory("Production");
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        }

        using var client = factory.CreateClient();
        using var openApi = await client.GetAsync("/openapi/v1.json");
        using var scalar = await client.GetAsync("/scalar/v1");
        using var products = await client.GetAsync(Products);

        Assert.Equal(HttpStatusCode.NotFound, openApi.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, scalar.StatusCode);
        Assert.Equal(HttpStatusCode.OK, products.StatusCode);
    }

    private CatalogApiFactory CreateFactory(string environment = "Development", IAsyncCatalogStore? store = null) =>
        new(DatabasePath, environment, store);

    public void Dispose()
    {
        File.Delete(DatabasePath);
        File.Delete(DatabasePath + "-shm");
        File.Delete(DatabasePath + "-wal");
        _testDirectory.Delete();
    }

    private sealed class CatalogApiFactory(string databasePath, string environment, IAsyncCatalogStore? store)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(environment);
            var sqlite = new SqliteConnectionStringBuilder { DataSource = databasePath, Pooling = false };
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["ConnectionStrings:AppDb"] = sqlite.ConnectionString }));

            if (store is not null)
            {
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<IAsyncCatalogStore>();
                    services.AddSingleton(store);
                });
            }
        }
    }

    private sealed class FailingCatalogStore(Exception failure) : IAsyncCatalogStore
    {
        public ValueTask AddAsync(Product item, CancellationToken cancellationToken) => ValueTask.FromException(failure);

        public ValueTask<IReadOnlyList<Product>> ListAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<Product?> GetByIdAsync(string id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<bool> TryUpdateAsync(Product item, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public ValueTask<bool> RemoveAsync(string id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
