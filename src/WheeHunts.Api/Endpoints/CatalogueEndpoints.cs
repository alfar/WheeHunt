using System.Globalization;
using WheeHunts.Api.Contracts;
using WheeHunts.Domain;
using WheeHunts.Domain.Catalogue;

namespace WheeHunts.Api.Endpoints;

/// <summary>The material and recipe catalogue (design document, section 7). Read-only; it ships with the application.</summary>
public static class CatalogueEndpoints
{
    public static string RequestLanguage() => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

    public static IEndpointRouteBuilder MapCatalogueEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/catalogue").RequireAuthorization();

        group.MapGet("/materials", (MaterialCatalogue catalogue) =>
            Results.Ok(catalogue.Materials.Select(m => MaterialDto.From(m, RequestLanguage())).ToList()));

        group.MapGet("/recipes", (MaterialCatalogue catalogue) =>
            Results.Ok(catalogue.Recipes.Select(r => RecipeDto.From(r, catalogue, RequestLanguage())).ToList()));

        group.MapGet("/recipes/{id}", (string id, MaterialCatalogue catalogue) =>
            catalogue.FindRecipe(id) is { } recipe
                ? Results.Ok(RecipeDetailDto.From(recipe, catalogue, RequestLanguage()))
                : throw RecipeNotFound(id));

        return app;
    }

    public static DomainException RecipeNotFound(string id) =>
        new("catalogue.recipe.not-found", $"There is no recipe '{id}'.", kind: DomainErrorKind.NotFound);
}
