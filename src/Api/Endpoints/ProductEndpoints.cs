using Api.Contracts;
using Api.Validation;
using Core.Abstractions;
using Core.Domain;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Api.Endpoints;

internal static class ProductEndpoints
{
    private const string GetProductRoute = "GetProduct";

    public static void MapProducts(this WebApplication app)
    {
        var products = app.MapGroup("/api/products").WithTags("Products");

        products.MapGet("", ListProducts)
            .WithSummary("Список товарів")
            .WithDescription("Параметри page, pageSize або search вмикають пагінацію. Пошук перевіряє артикул і назву.")
            .AddOpenApiOperationTransformer(DescribeListResponse)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        products.MapGet("/{id}", GetProduct)
            .WithName(GetProductRoute)
            .WithSummary("Товар за ідентифікатором")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        products.MapPost("", CreateProduct)
            .WithSummary("Створити товар")
            .AddEndpointFilter<SaveProductValidationFilter>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        products.MapPut("/{id}", UpdateProduct)
            .WithSummary("Замінити дані товару")
            .AddEndpointFilter<SaveProductValidationFilter>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status415UnsupportedMediaType)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        products.MapDelete("/{id}", DeleteProduct)
            .WithSummary("Видалити товар")
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        products.MapGet("/low-stock", GetLowStock)
            .WithSummary("Товари із залишком нижче порога")
            .ProducesProblem(StatusCodes.Status500InternalServerError);
    }

    private static async Task<Results<Ok<ProductDto[]>, Ok<ProductPage>, ValidationProblem>> ListProducts(
        int? page, int? pageSize, string? search, string? sort, IAsyncCatalogStore store, CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>();
        if (page is < 1)
            errors["page"] = ["Номер сторінки має бути не меншим за 1."];
        if (pageSize is < 1 or > 100)
            errors["pageSize"] = ["Розмір сторінки має бути від 1 до 100."];
        if (sort is not (null or "name" or "sku" or "quantity" or "-quantity"))
            errors["sort"] = ["Допустимі значення: name, sku, quantity, -quantity."];
        if (errors.Count != 0)
            return TypedResults.ValidationProblem(errors);

        var source = await store.ListAsync(cancellationToken);
        var products = (sort switch
        {
            "name" => source.OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase),
            "sku" => source.OrderBy(p => p.Sku, StringComparer.OrdinalIgnoreCase),
            "quantity" => source.OrderBy(p => p.Quantity),
            "-quantity" => source.OrderByDescending(p => p.Quantity),
            _ => source.OrderBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
        }).ThenBy(p => p.Id, StringComparer.OrdinalIgnoreCase);

        if (page is null && pageSize is null && search is null)
            return TypedResults.Ok(products.Select(ToDto).ToArray());

        var term = search?.Trim() ?? "";
        var matches = products
            .Where(product => product.Sku.Contains(term, StringComparison.OrdinalIgnoreCase)
                || product.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
            .ToArray();

        var size = pageSize ?? 20;
        var offset = ((long)(page ?? 1) - 1) * size;
        var start = (int)Math.Min(offset, matches.Length);
        return TypedResults.Ok(new ProductPage(matches.Skip(start).Take(size).Select(ToDto).ToArray(), matches.Length));
    }

    private static async Task<Results<Ok<ProductDto>, NotFound>> GetProduct(
        string id, IAsyncCatalogStore store, CancellationToken cancellationToken)
    {
        var product = await store.GetByIdAsync(id, cancellationToken);
        return product is null ? TypedResults.NotFound() : TypedResults.Ok(ToDto(product));
    }

    private static async Task<CreatedAtRoute<ProductDto>> CreateProduct(
        SaveProductRequest request, IAsyncCatalogStore store, CancellationToken cancellationToken)
    {
        var product = Product.Create(Guid.NewGuid().ToString("N"), request.Sku, request.Name,
            request.Unit, request.Quantity!.Value);
        await store.AddAsync(product, cancellationToken);
        return TypedResults.CreatedAtRoute(ToDto(product), GetProductRoute, new { id = product.Id });
    }

    private static async Task<Results<Ok<ProductDto>, NotFound>> UpdateProduct(
        string id, SaveProductRequest request, IAsyncCatalogStore store, CancellationToken cancellationToken)
    {
        var existing = await store.GetByIdAsync(id, cancellationToken);
        if (existing is null)
            return TypedResults.NotFound();

        var replacement = Product.Create(existing.Id, request.Sku, request.Name, request.Unit,
            request.Quantity!.Value, existing.Note);
        return await store.TryUpdateAsync(replacement, cancellationToken)
            ? TypedResults.Ok(ToDto(replacement))
            : TypedResults.NotFound();
    }

    private static async Task<Results<NoContent, NotFound>> DeleteProduct(
        string id, IAsyncCatalogStore store, CancellationToken cancellationToken)
    {
        return await store.RemoveAsync(id, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
    }

    private static async Task<Results<Ok<ProductDto[]>, ValidationProblem>> GetLowStock(
        int? threshold, IAsyncCatalogStore store, CancellationToken cancellationToken)
    {
        if (threshold is < 0)
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["threshold"] = ["Поріг не може бути від'ємним."]
            });

        var limit = threshold ?? 5;
        var products = (await store.ListAsync(cancellationToken))
            .Where(product => product.Quantity < limit)
            .OrderBy(product => product.Quantity)
            .ThenBy(product => product.Id, StringComparer.OrdinalIgnoreCase)
            .Select(ToDto)
            .ToArray();
        return TypedResults.Ok(products);
    }

    private static async Task DescribeListResponse(
        OpenApiOperation operation, OpenApiOperationTransformerContext context, CancellationToken cancellationToken)
    {
        operation.Responses!["200"].Content!["application/json"].Schema = new OpenApiSchema
        {
            OneOf =
            [
                await context.GetOrCreateSchemaAsync(typeof(ProductDto[]), cancellationToken: cancellationToken),
                await context.GetOrCreateSchemaAsync(typeof(ProductPage), cancellationToken: cancellationToken)
            ]
        };
    }

    private static ProductDto ToDto(Product product) =>
        new(product.Id, product.Sku, product.Name, product.Unit, product.Quantity);
}
