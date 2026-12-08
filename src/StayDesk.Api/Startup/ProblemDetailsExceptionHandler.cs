using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StayDesk.Domain.Common;

namespace StayDesk.Api.Startup;

/// <summary>
/// Turns application exceptions into RFC 9457 problem responses (the @ControllerAdvice of ASP.NET Core).
/// Anything not handled here falls through to the default handler and becomes a 500.
/// </summary>
public sealed class ProblemDetailsExceptionHandler(
    IProblemDetailsService problemDetails,
    ILogger<ProblemDetailsExceptionHandler> logger) : IExceptionHandler
{
    // Bad input that passed model validation but broke a domain rule.
    private static readonly HashSet<string> UnprocessableCodes =
    [
        ErrorCodes.InvalidDates,
        ErrorCodes.ArrivalInPast,
        ErrorCodes.CapacityExceeded,
        ErrorCodes.InvalidGuest,
        ErrorCodes.WrongRoomType,
    ];

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, code, title) = exception switch
        {
            NotFoundException => (StatusCodes.Status404NotFound, "not_found", "Not found"),
            DomainException d when UnprocessableCodes.Contains(d.Code) => (StatusCodes.Status422UnprocessableEntity, d.Code, "Request breaks a hotel rule"),
            DomainException d => (StatusCodes.Status409Conflict, d.Code, "Request conflicts with the hotel's current state"),
            DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, "inventory_conflict", "Inventory changed while booking; please retry"),
            _ => (0, string.Empty, string.Empty),
        };

        if (status == 0)
        {
            return false;
        }

        logger.LogInformation("Request rejected with {Status} {Code}: {Message}", status, code, exception.Message);
        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = exception.Message,
                Extensions = { ["code"] = code },
            },
        });
    }
}
