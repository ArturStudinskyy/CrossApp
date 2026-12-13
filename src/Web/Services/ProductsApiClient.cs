using Api.Contracts;
using System.Net;

namespace Web.Services;

public record ApiResult(string? Title, Dictionary<string, string[]>? Errors = null);

public sealed class ProductsApiClient(HttpClient http)
{
    private const string Path = "api/products";

    public Task<ProductPage?> ListAsync(string search, string sort, int page, CancellationToken ct) =>
        http.GetFromJsonAsync<ProductPage>(
            $"{Path}?search={Uri.EscapeDataString(search)}&sort={Uri.EscapeDataString(sort)}&page={page}&pageSize=10", ct);

    public Task<ProductDto?> FindAsync(string id, CancellationToken ct) =>
        http.GetFromJsonAsync<ProductDto>($"{Path}/{Uri.EscapeDataString(id)}", ct);

    public async Task DeleteAsync(string id, CancellationToken ct)
    {
        using var response = await http.DeleteAsync($"{Path}/{Uri.EscapeDataString(id)}", ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task<ApiResult?> SaveAsync(string? id, SaveProductRequest data, CancellationToken ct)
    {
        using var response = id is null
            ? await http.PostAsJsonAsync(Path, data, ct)
            : await http.PutAsJsonAsync($"{Path}/{Uri.EscapeDataString(id)}", data, ct);
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return await response.Content.ReadFromJsonAsync<ApiResult>(ct)
                ?? new ApiResult("Некоректні дані.");
        response.EnsureSuccessStatusCode();
        return null;
    }
}
