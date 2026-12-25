using Microsoft.AspNetCore.Diagnostics;

namespace Kalyxo.Tessera.Web;

/// <summary>Forme publiée des réponses d'erreur (RFC 9457).</summary>
/// <param name="Type">Adresse qui décrit le code HTTP.</param>
/// <param name="Title">Explication en anglais ; peut changer.</param>
/// <param name="Status">Code HTTP.</param>
/// <param name="Code">Code stable, à utiliser dans un programme.</param>
/// <param name="Errors">Messages par champ ; seulement pour une valeur refusée.</param>
/// <param name="TraceId">Numéro de l'appel.</param>
public sealed record ErrorResponse(string Type, string Title, int Status, string Code, IReadOnlyDictionary<string, string[]>? Errors = null, string? TraceId = null);

/// <summary>
/// Réponses d'erreur, toutes au format application/problem+json avec un code stable.
/// </summary>
public static partial class Problems
{
    public static IResult Create(int status, string code, string title, IDictionary<string, string[]>? errors = null)
    {
        var extensions = new Dictionary<string, object?> { ["code"] = code };
        if (errors != null)
            extensions["errors"] = errors;

        return Results.Problem(statusCode: status, title: title, extensions: extensions);
    }

    /// <summary>Demande mal formée : un message par champ.</summary>
    public static IResult Invalid(string field, string message)
    {
        return Create(StatusCodes.Status400BadRequest, "invalid_request", "The request is invalid.",
            new Dictionary<string, string[]> { [field] = [message] });
    }

    public static IResult FromStatus(int status)
    {
        return status switch
        {
            StatusCodes.Status400BadRequest => Create(status, "invalid_request", "The request is not valid JSON, or has a missing, unknown or repeated property."),
            StatusCodes.Status401Unauthorized => Create(status, "invalid_key", "The API key is missing, unknown or revoked."),
            StatusCodes.Status404NotFound => Create(status, "not_found", "Not found."),
            StatusCodes.Status405MethodNotAllowed => Create(status, "method_not_allowed", "This method is not allowed on this route."),
            StatusCodes.Status413PayloadTooLarge => Create(status, "too_large", "The request body is too large."),
            StatusCodes.Status415UnsupportedMediaType => Create(status, "unsupported_media_type", "The body must be application/json, in UTF-8."),
            StatusCodes.Status429TooManyRequests => Create(status, "rate_limited", "Too many requests."),
            StatusCodes.Status503ServiceUnavailable => Create(status, "unavailable", "The service is unavailable."),
            _ => Create(status, "error", "The request failed.")
        };
    }

    /// <summary>Erreur d'une adresse : une page dans l'espace client, du JSON ailleurs.</summary>
    public static IResult FromStatusFor(HttpContext context, int status)
    {
        return Accounts.AccountPages.Owns(context) ? Accounts.AccountPages.Error(context, status) : FromStatus(status);
    }

    /// <summary>Une exception ne sort jamais telle quelle : seule son type est journalisé, jamais une valeur soumise.</summary>
    public static Task WriteException(HttpContext context)
    {
        var exception = context.Features.Get<IExceptionHandlerFeature>()?.Error;
        if (exception is BadHttpRequestException bad)
            return FromStatusFor(context, bad.StatusCode).ExecuteAsync(context);

        // Formulaire illisible, par exemple avec plus de mille champs
        if (exception is InvalidDataException)
            return FromStatusFor(context, StatusCodes.Status400BadRequest).ExecuteAsync(context);

        if (exception is Endpoints.InvalidInputException input)
            return Invalid(input.Field, input.Message).ExecuteAsync(context);

        LogUnexpected(context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Tessera.Errors"),
            exception?.GetType().FullName ?? "inconnue", exception?.TargetSite?.DeclaringType?.FullName ?? "inconnu");
        var problem = Accounts.AccountPages.Owns(context)
            ? Accounts.AccountPages.Error(context, StatusCodes.Status500InternalServerError)
            : Create(StatusCodes.Status500InternalServerError, "internal_error", "An unexpected error occurred.");
        return problem.ExecuteAsync(context);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Exception imprévue {Type} dans {Source}")]
    private static partial void LogUnexpected(ILogger logger, string type, string source);
}
