using System.Globalization;

namespace Kalyxo.Tessera.Web.Accounts;

/// <summary>Quota mensuel des clés de compte. Une clé interne n'en a pas, et rien n'est écrit pour elle.</summary>
public static class Quota
{
    private static readonly object TakenItem = new();

    /// <summary>
    /// Rend l'appel si le service a échoué. À placer autour du gestionnaire d'erreurs : une exception n'y devient un code
    /// qu'à la sortie, et un 400 passe par le même chemin qu'un 500.
    /// </summary>
    public static void UseQuotaRefund(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            await next(context);
            if (context.Response.StatusCode >= StatusCodes.Status500InternalServerError && context.Items[TakenItem] is (long accountId, string month))
                context.RequestServices.GetRequiredService<AccountStore>().GiveBack(accountId, month);
        });
    }

    /// <summary>Compte l'appel avant de le traiter. À placer après la limite de débit : un appel refusé n'est pas compté.</summary>
    public static void UseQuota(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            if (RequestGuard.KeyOf(context)?.AccountId is not { } accountId)
            {
                await next(context);
                return;
            }

            var now = context.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
            var month = AccountStore.Month(now);
            var take = context.RequestServices.GetRequiredService<AccountStore>().Take(accountId, month);
            if (!take.AccountExists)
            {
                await Problems.FromStatus(StatusCodes.Status401Unauthorized).ExecuteAsync(context);
                return;
            }

            if (take.Limit == 0)
            {
                await Problems.Create(StatusCodes.Status403Forbidden, "account_suspended", $"This account is suspended. Write to {Layout.Mail}.").ExecuteAsync(context);
                return;
            }

            var reset = NextMonth(now);
            // Au départ de la réponse : le gestionnaire d'erreurs efface les en-têtes posés avant lui
            context.Response.OnStarting(() =>
            {
                context.Response.Headers["Quota-Limit"] = take.Limit.ToString(CultureInfo.InvariantCulture);
                context.Response.Headers["Quota-Remaining"] = (take.Limit - (take.Calls ?? take.Limit)).ToString(CultureInfo.InvariantCulture);
                context.Response.Headers["Quota-Reset"] = ApiKeys.Text(reset);
                return Task.CompletedTask;
            });
            if (take.Calls == null)
            {
                context.Response.Headers.RetryAfter = ((long)Math.Ceiling((reset - now).TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                await Problems.Create(StatusCodes.Status429TooManyRequests, "quota_exceeded",
                    $"The monthly quota is used up. It starts again on {ApiKeys.Text(reset)}.").ExecuteAsync(context);
                return;
            }

            context.Items[TakenItem] = (accountId, month);
            await next(context);
        });
    }

    public static DateTimeOffset NextMonth(DateTimeOffset now) => new DateTimeOffset(now.UtcDateTime.Year, now.UtcDateTime.Month, 1, 0, 0, 0, TimeSpan.Zero).AddMonths(1);
}
