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
        api.MapGet("/countries", ListCountries).Documented<CountriesResponse>(new RouteDoc(
            "List the countries",
            "213 countries and territories. Names, capitals and regions are in French. `region` keeps one region, by its exact name.",
            "Lister les pays",
            "213 pays et territoires, avec noms, capitales et régions en français. `region` garde une seule région, par son nom exact.",
            "/v1/countries?region=Maghreb",
            null,
            """{"countries": [{"iso2": "DZ", "iso3": "DZA", "name": "Algérie", "phoneCode": "213", "currency": "DZD", "capital": "Alger", "region": "Maghreb"}, {"iso2": "LY", "iso3": "LBY", "name": "Libye", "phoneCode": "218", "currency": "LYD", "capital": "Tripoli", "region": "Maghreb"}, {"iso2": "MA", "iso3": "MAR", "name": "Maroc", "phoneCode": "212", "currency": "MAD", "capital": "Rabat", "region": "Maghreb"}, {"iso2": "TN", "iso3": "TUN", "name": "Tunisie", "phoneCode": "216", "currency": "TND", "capital": "Tunis", "region": "Maghreb"}]}"""));

        api.MapGet("/countries/{code}", FindCountry).ProducesError(StatusCodes.Status404NotFound).Documented<CountryResponse>(new RouteDoc(
            "Find a country",
            "By its two-letter or three-letter ISO code, in capitals.",
            "Trouver un pays",
            "Par son code ISO à deux ou trois lettres, en capitales.",
            "/v1/countries/SN",
            null,
            """{"iso2":"SN","iso3":"SEN","name":"Sénégal","phoneCode":"221","currency":"XOF","capital":"Dakar","region":"UEMOA"}"""));

        api.MapGet("/currencies/{code}/countries", ListCurrencyCountries).ProducesError(StatusCodes.Status404NotFound).Documented<CurrencyCountriesResponse>(new RouteDoc(
            "Find the countries of a currency",
            "By its ISO 4217 code, in capitals. `decimals` is the number of `decimals` of an amount in this currency.",
            "Trouver les pays d’une devise",
            "Par son code ISO 4217, en capitales. `decimals` est le nombre de décimales d’un montant dans cette devise.",
            "/v1/currencies/TND/countries",
            null,
            """{"currency": "TND", "decimals": 3, "countries": [{"iso2": "TN", "iso3": "TUN", "name": "Tunisie", "phoneCode": "216", "currency": "TND", "capital": "Tunis", "region": "Maghreb"}]}"""));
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
