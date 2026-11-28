using System.Globalization;
using Access.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using WheeHunts.Api.Localization;
using WheeHunts.Domain;

namespace WheeHunts.Api;

/// <summary>
/// Turns a violated domain rule, from any bounded context mounted in this host, into a problem response
/// (400, or 409 for a conflict). The stable rule code and its parameters are exposed as the "code" and
/// "parameters" extensions so a client with its own strings can localise the message itself; "detail" is
/// already localised for the request language (Danish by default).
/// </summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problemDetails, IMessageCatalogue messages) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var rule = exception switch
        {
            DomainException e => new Rule(e.Code, e.Message, e.Parameters, StatusCodes.Status400BadRequest),
            AccessException e => new Rule(
                e.Code, e.Message, e.Parameters,
                e.Kind == AccessErrorKind.Conflict ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest),
            _ => null,
        };

        if (rule is null)
        {
            return false;
        }

        var culture = CultureInfo.CurrentUICulture;
        httpContext.Response.StatusCode = rule.Status;

        var problem = new ProblemDetails
        {
            Status = rule.Status,
            Title = messages.Find("error.domain.title", culture) ?? "A domain rule was violated.",
            // A code without a translation still gets the English developer message rather than nothing.
            Detail = messages.Find(rule.Code, culture, rule.Parameters) ?? rule.Message,
            Extensions = { ["code"] = rule.Code },
        };

        if (rule.Parameters.Count > 0)
        {
            problem.Extensions["parameters"] = rule.Parameters;
        }

        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = problem,
        });
    }

    private sealed record Rule(string Code, string Message, IReadOnlyDictionary<string, object?> Parameters, int Status);
}
