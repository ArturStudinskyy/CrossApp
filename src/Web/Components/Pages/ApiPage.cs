using Microsoft.AspNetCore.Components;
using System.Net;

namespace Web.Components.Pages;

public abstract class ApiPage : ComponentBase, IDisposable
{
    private CancellationTokenSource? pending;
    protected string? Error;
    protected bool Busy;

    protected async Task RunAsync(Func<CancellationToken, Task> action)
    {
        pending?.Cancel();
        using var source = new CancellationTokenSource();
        pending = source;
        Busy = true;
        Error = null;
        try { await action(source.Token); }
        catch (OperationCanceledException) when (source.IsCancellationRequested) { }
        catch (OperationCanceledException) { Error = "Час очікування API вичерпано."; }
        catch (HttpRequestException ex)
        {
            Error = ex.StatusCode switch
            {
                HttpStatusCode.NotFound => "404 · Товар не знайдено. Можливо, його видалили.",
                HttpStatusCode.Conflict => "409 · Конфлікт даних. Перевірте унікальність артикула.",
                null => "API недоступний. Перевірте, чи запущено src/Api.",
                _ => $"Помилка API ({(int)ex.StatusCode})."
            };
        }
        catch (System.Text.Json.JsonException) { Error = "Не вдалося прочитати відповідь API."; }
        finally
        {
            if (pending == source)
            {
                pending = null;
                Busy = false;
            }
        }
    }

    public void Dispose() => pending?.Cancel();
}
