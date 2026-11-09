using Microsoft.AspNetCore.Diagnostics;
using PaymentService.Application.Common.Exceptions;
using PaymentService.Domain;

namespace PaymentService.ExceptionHandling;

public sealed class PaymentExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var status = exception switch
        {
            LedgerValidationException or LedgerAccountNotFoundException => StatusCodes.Status400BadRequest,
            PaymentConflictException => StatusCodes.Status409Conflict,
            _ => 0
        };
        if (status == 0) return false;

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new { success = false, error = exception.Message }, cancellationToken);
        return true;
    }
}
