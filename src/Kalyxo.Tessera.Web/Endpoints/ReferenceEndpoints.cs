using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Web.Endpoints;

public sealed record CountryResponse(string Iso2, string Iso3, string Name, string PhoneCode, string Currency, string Capital, string Region);

public sealed record CountriesResponse(IReadOnlyList<CountryResponse> Countries);

public sealed record CurrencyCountriesResponse(string Currency, int Decimals, IReadOnlyList<CountryResponse> Countries);

/// <summary>Pays et devises.</summary>
internal static class ReferenceEndpoints
{
    // Copie prise une fois : les objets du moteur sont modifiables et partagés, ils ne sortent jamais d'ici
    private static readonly IReadOnlyList<CountryResponse> Countries = CountryUtils.GetAllCountries()
        .Select(country => new CountryResponse(country.Iso2, country.Iso3, country.Name, country.PhoneCode, country.CurrencyCode,
            country.Capital, CountryUtils.GetRegion(country.Iso2)))
        .ToList();

    public static void MapReference(this RouteGroupBuilder api)
    {
        api.MapGet("/countries", ListCountries);
        api.MapGet("/countries/{code}", FindCountry);
        api.MapGet("/currencies/{code}/countries", ListCurrencyCountries);
    }

    private static CountriesResponse ListCountries(string? region = null)
    {
        if (region == null)
            return new CountriesResponse(Countries);

        // Le moteur accepte une partie du nom d'une région : ici, un libellé inexact est une erreur de l'appelant
        var found = Countries.Where(country => country.Region == region).ToList();
        return found.Count > 0 ? new CountriesResponse(found) : throw new InvalidInputException("region", "This region does not exist.");
    }

    private static IResult FindCountry(string code)
    {
        var country = Countries.FirstOrDefault(item => item.Iso2 == code || item.Iso3 == code);
        return country == null ? Problems.FromStatus(StatusCodes.Status404NotFound) : Results.Ok(country);
    }

    private static IResult ListCurrencyCountries(string code)
    {
        var currency = Currencies.Find(code);
        return currency == null || currency.Code != code
            ? Problems.FromStatus(StatusCodes.Status404NotFound)
            : Results.Ok(new CurrencyCountriesResponse(code, currency.Decimals, Countries.Where(country => country.Currency == code).ToList()));
    }
}
