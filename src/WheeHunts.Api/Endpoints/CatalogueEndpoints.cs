using System.Globalization;
using WheeHunts.Api.Contracts;
using WheeHunts.Domain.Catalogue;

namespace WheeHunts.Api.Endpoints;

/// <summary>
/// The material and tool catalogue (design document, section 7.1). Read-only; it ships with the application. Recipes are not
/// here: they are public blueprints (<see cref="BlueprintEndpoints"/>).
/// </summary>
public static class CatalogueEndpoints
{
    public static string RequestLanguage() => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    public static IEndpointRouteBuilder MapCatalogueEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/catalogue").RequireAuthorization();

        group.MapGet("/materials", (MaterialCatalogue catalogue) =>
            Results.Ok(catalogue.Materials.Select(m => MaterialDto.From(m, RequestLanguage())).ToList()));

        return app;
    }
}
