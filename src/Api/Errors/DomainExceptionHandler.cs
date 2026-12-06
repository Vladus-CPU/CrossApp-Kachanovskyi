using Core;
using Microsoft.AspNetCore.Diagnostics;

namespace Api.Errors;

public sealed class DomainExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DomainException)
            return false;

        await TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "Конфлікт", detail: exception.Message).ExecuteAsync(httpContext);

        return true;
    }
}
