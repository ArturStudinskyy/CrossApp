using Core;
using Microsoft.AspNetCore.Diagnostics;

namespace Api.Errors;

internal sealed class DomainExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DomainException)
            return false;

        await TypedResults.Problem(
            statusCode: StatusCodes.Status409Conflict,
            title: "Конфлікт стану каталогу.").ExecuteAsync(httpContext);
        return true;
    }
}
