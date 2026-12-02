using System.Globalization;
using Access.Domain;
using Media.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using WheeHunts.Api.Localization;
using WheeHunts.Domain;
using WheeHunts.Domain.Rules;

namespace WheeHunts.Api;

/// <summary>
/// Turns a violated rule, from any bounded context mounted in this host, into a problem response (400, 404 or
/// 409 depending on the kind of rule). The stable rule code and its parameters are exposed as the "code" and
/// "parameters" extensions so a client with its own strings can localise the message itself; "detail" is
/// already localised for the request language (Danish by default).
/// Invalid rule and content documents (RuleParseException) are answered with the path of the offending
/// element, so an editor can point at it.
/// </summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problemDetails, IMessageCatalogue messages) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var rule = exception switch
        {
            DomainException e => new Rule(e.Code, e.Message, e.Parameters, e.Kind switch
            {
                DomainErrorKind.Conflict => StatusCodes.Status409Conflict,
                DomainErrorKind.NotFound => StatusCodes.Status404NotFound,
                _ => StatusCodes.Status400BadRequest,
            }),
            AccessException e => new Rule(
                e.Code, e.Message, e.Parameters,
                e.Kind == AccessErrorKind.Conflict ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest),
            MediaException e => new Rule(e.Code, e.Message, e.Parameters, e.Kind switch
            {
                MediaErrorKind.TooLarge => StatusCodes.Status413PayloadTooLarge,
                MediaErrorKind.Forbidden => StatusCodes.Status403Forbidden,
                MediaErrorKind.NotFound => StatusCodes.Status404NotFound,
                MediaErrorKind.Conflict => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest,
            }),
            RuleParseException e => new Rule(
                e.Code, e.Message, new Dictionary<string, object?> { ["path"] = e.Path }, StatusCodes.Status400BadRequest),

            // A body that is not valid JSON (or does not fit the endpoint). Without this the framework's own
            // exception would surface as a 500. The framework's wording stays out of the response.
            BadHttpRequestException e => new Rule(
                "request.invalid", "The request could not be read.", new Dictionary<string, object?>(), e.StatusCode),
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

        // The English technical message (with the path) is for tools and developers, not for display.
        if (exception is RuleParseException)
        {
            problem.Extensions["message"] = rule.Message;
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
