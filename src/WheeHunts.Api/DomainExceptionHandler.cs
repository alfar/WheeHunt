using System.Globalization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using WheeHunts.Api.Localization;
using WheeHunts.Domain;

namespace WheeHunts.Api;

/// <summary>
/// Turns a violated domain rule into a 400 problem response. The stable rule code (and its parameters) are
/// exposed as the "code" and "parameters" extensions so a client with its own strings can localise the
/// message itself; "detail" is already localised for the request language (Danish by default).
/// </summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problemDetails, IMessageCatalogue messages) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DomainException domainException)
        {
            return false;
        }

        var culture = CultureInfo.CurrentUICulture;
        httpContext.Response.StatusCode = StatusCodes.Status400BadRequest;

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status400BadRequest,
            Title = messages.Find("error.domain.title", culture) ?? "A domain rule was violated.",
            // A code without a translation still gets the English developer message rather than nothing.
            Detail = messages.Find(domainException.Code, culture, domainException.Parameters) ?? domainException.Message,
            Extensions = { ["code"] = domainException.Code },
        };

        if (domainException.Parameters.Count > 0)
        {
            problem.Extensions["parameters"] = domainException.Parameters;
        }

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problem,
        });
    }
}
