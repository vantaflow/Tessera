using System.Text.Json.Nodes;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Kalyxo.Tessera.Web;

/// <summary>
/// Documentation d'une route : seule source du document OpenAPI et de la page /docs. Un test rejoue chaque exemple et
/// compare la réponse : un exemple faux ne peut pas être publié.
/// </summary>
/// <param name="Title">Ce que fait la route, en quelques mots.</param>
/// <param name="Description">Ce qu'il faut savoir pour s'en servir.</param>
/// <param name="TitleFr">Même titre, en français.</param>
/// <param name="DescriptionFr">Même texte, en français.</param>
/// <param name="Path">Adresse d'exemple.</param>
/// <param name="Request">Corps d'exemple, ou null pour une lecture.</param>
/// <param name="Response">Réponse exacte à cet exemple.</param>
public sealed record RouteDoc(string Title, string Description, string TitleFr, string DescriptionFr, string Path, string? Request, string Response);

public static class RouteDocs
{
    private const string Json = "application/json";

    /// <summary>Documente une route. T est le type de la réponse.</summary>
    public static RouteHandlerBuilder Documented<T>(this RouteHandlerBuilder route, RouteDoc doc)
    {
        route.WithSummary(doc.Title).WithDescription(doc.Description).Produces<T>()
            .ProducesError(StatusCodes.Status400BadRequest)
            .ProducesError(StatusCodes.Status401Unauthorized)
            .ProducesError(StatusCodes.Status429TooManyRequests);
        if (doc.Request != null)
            route.ProducesError(StatusCodes.Status413PayloadTooLarge).ProducesError(StatusCodes.Status415UnsupportedMediaType);

        return route.WithMetadata(doc);
    }

    public static RouteHandlerBuilder ProducesError(this RouteHandlerBuilder route, int status)
    {
        return route.Produces<ErrorResponse>(status, "application/problem+json");
    }

    public static void AddRouteDocs(this IServiceCollection services)
    {
        services.AddOpenApi("v1", options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "Tessera API";
                document.Info.Version = TesseraApp.Version.Split('+')[0];
                document.Info.Description = "Validation, reference data, payment QR codes, amounts and dates. Amounts are strings.";
                document.Servers = [new OpenApiServer { Url = "https://api.kalyxo.cc" }];
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
                {
                    ["key"] = new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer", Description = "Access key, starting with tsk_." }
                };
                document.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("key", document)] = [] }];
                return Task.CompletedTask;
            });
            options.AddOperationTransformer((operation, context, _) =>
            {
                var doc = context.Description.ActionDescriptor.EndpointMetadata.OfType<RouteDoc>().FirstOrDefault();
                if (doc == null)
                    return Task.CompletedTask;

                if (doc.Request != null && operation.RequestBody?.Content?.TryGetValue(Json, out var body) == true)
                    body.Example = JsonNode.Parse(doc.Request);

                if (operation.Responses?.TryGetValue("200", out var success) == true && success.Content?.TryGetValue(Json, out var content) == true)
                    content.Example = JsonNode.Parse(doc.Response);

                return Task.CompletedTask;
            });
        });
    }

    /// <summary>
    /// Sert le document OpenAPI, écrit une seule fois : MapOpenApi le referait à chaque appel, sur une adresse ouverte à tous.
    /// </summary>
    public static void MapOpenApiDocument(this WebApplication app)
    {
        var document = new Lazy<Task<string>>(async () =>
        {
            var provider = app.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>("v1");
            return await (await provider.GetOpenApiDocumentAsync()).SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_1);
        });
        app.MapGet("/openapi/v1.json", async () => Results.Content(await document.Value, "application/json; charset=utf-8")).ExcludeFromDescription();
    }

    /// <summary>Routes documentées, dans l'ordre où elles sont déclarées.</summary>
    public static IReadOnlyList<(string Method, string Pattern, RouteDoc Doc)> DocumentedRoutes(this EndpointDataSource source)
    {
        return source.Endpoints.OfType<RouteEndpoint>()
            .Select(endpoint => (
                Method: endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods[0],
                Pattern: endpoint.RoutePattern.RawText!,
                Doc: endpoint.Metadata.GetMetadata<RouteDoc>()))
            .Where(route => route.Doc != null)
            .Select(route => (route.Method, route.Pattern, route.Doc!))
            .ToList();
    }
}
