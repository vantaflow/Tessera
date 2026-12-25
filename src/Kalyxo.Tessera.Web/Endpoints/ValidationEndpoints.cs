using Kalyxo.Tessera.Core.Utilities;
using PhoneNumbers;

namespace Kalyxo.Tessera.Web.Endpoints;

public sealed record IbanRequest(string Iban);

public sealed record IbanResponse(bool Valid, string? Reason, string? CountryCode, bool? InRegistry, string? Formatted);

public sealed record BicRequest(string Bic);

public sealed record BicResponse(bool Valid, string? Reason, string? CountryCode);

public sealed record VatNumberRequest(string VatNumber, string? CountryCode = null);

public sealed record VatNumberResponse(bool Valid, string? Reason, string? CountryCode, bool CheckDigitVerified);

public sealed record PhoneRequest(string Number, string? CountryCode = null);

public sealed record PhoneResponse(bool Valid, string? Reason, string? CountryCode, string? E164, string? National, string? International, string? Type);

/// <summary>IBAN, BIC, numéros de TVA et de téléphone.</summary>
internal static class ValidationEndpoints
{
    private const int MaxCodeLength = 64;

    public static void MapValidation(this RouteGroupBuilder api)
    {
        api.MapPost("/iban/validate", ValidateIban).Documented<IbanResponse>(new RouteDoc(
            "Validate an IBAN",
            "Checks the country, the length, the structure and the check digits. `reason` is `format`, `country`, `length`, `structure` or `checksum`. `inRegistry` is `false` for the 22 countries, such as Morocco or Senegal, that use IBANs without being in the official registry. A valid IBAN may still belong to no account.",
            "Valider un IBAN",
            "Contrôle le pays, la longueur, la structure et la clé. `reason` vaut `format`, `country`, `length`, `structure` ou `checksum`. `inRegistry` est `false` pour les 22 pays, comme le Maroc ou le Sénégal, qui utilisent des IBAN sans être au registre officiel. Un IBAN valide peut n’appartenir à aucun compte.",
            "/v1/iban/validate",
            """{"iban":"FR14 2004 1010 0505 0001 3M02 606"}""",
            """{"valid":true,"reason":null,"countryCode":"FR","inRegistry":true,"formatted":"FR14 2004 1010 0505 0001 3M02 606"}"""));

        api.MapPost("/bic/validate", ValidateBic).Documented<BicResponse>(new RouteDoc(
            "Validate a BIC",
            "Checks the form (8 or 11 characters) and the country. `reason` is `format` or `country`. The bank itself is not looked up.",
            "Valider un BIC",
            "Contrôle la forme (8 ou 11 caractères) et le pays. `reason` vaut `format` ou `country`. La banque elle-même n’est pas recherchée.",
            "/v1/bic/validate",
            """{"bic":"BNPAFRPPXXX"}""",
            """{"valid":true,"reason":null,"countryCode":"FR"}"""));

        api.MapPost("/vat/validate", ValidateVatNumber).Documented<VatNumberResponse>(new RouteDoc(
            "Validate a VAT number",
            "European Union and United Kingdom. `countryCode` is only needed when the number has no two-letter prefix. `checkDigitVerified` is `false` when only the format could be checked. `reason` is `country` or `invalid`. The number is not looked up in VIES: it may belong to no company.",
            "Valider un numéro de TVA",
            "Union européenne et Royaume-Uni. `countryCode` ne sert que si le numéro n’a pas son préfixe de deux lettres. `checkDigitVerified` est `false` quand seul le format a pu être contrôlé. `reason` vaut `country` ou `invalid`. Le numéro n’est pas cherché dans VIES : il peut n’appartenir à aucune entreprise.",
            "/v1/vat/validate",
            """{"vatNumber":"FR40303265045"}""",
            """{"valid":true,"reason":null,"countryCode":"FR","checkDigitVerified":true}"""));

        api.MapPost("/phone/parse", ParsePhone).Documented<PhoneResponse>(new RouteDoc(
            "Parse a phone number",
            "All countries. `countryCode` is only needed for a number without its international prefix. `reason` is `format`, `country`, `length` or `invalid`; the three written forms are then `null`.",
            "Lire un numéro de téléphone",
            "Tous les pays. `countryCode` ne sert que pour un numéro sans indicatif international. `reason` vaut `format`, `country`, `length` ou `invalid` ; les trois écritures sont alors `null`.",
            "/v1/phone/parse",
            """{"number":"77 123 45 67","countryCode":"SN"}""",
            """{"valid":true,"reason":null,"countryCode":"SN","e164":"+221771234567","national":"77 123 45 67","international":"+221 77 123 45 67","type":"mobile"}"""));
    }

    private static IbanResponse ValidateIban(IbanRequest request)
    {
        var iban = Input.Text(request.Iban, "iban", MaxCodeLength);
        var error = BankCodes.CheckIban(iban);
        if (error != BankCodeError.None)
            return new IbanResponse(false, Reason(error), null, null, null);

        var country = ValidationUtils.GetIbanCountryCode(iban);
        return new IbanResponse(true, null, country, BankCodes.IsInIbanRegistry(country), ValidationUtils.FormatIban(iban));
    }

    private static BicResponse ValidateBic(BicRequest request)
    {
        var bic = Input.Text(request.Bic, "bic", MaxCodeLength);
        var error = BankCodes.CheckBic(bic);
        return error == BankCodeError.None
            ? new BicResponse(true, null, ValidationUtils.GetBicCountryCode(bic))
            : new BicResponse(false, Reason(error), null);
    }

    private static VatNumberResponse ValidateVatNumber(VatNumberRequest request)
    {
        var number = Input.Text(request.VatNumber, "vatNumber", MaxCodeLength);
        var country = request.CountryCode == null ? null : Input.CountryCode(request.CountryCode, "countryCode");

        var check = ValidationUtils.CheckVatNumber(number, country);
        string? reason = null;
        if (!check.IsValid)
            reason = check.CountryCode == null ? "country" : "invalid";

        return new VatNumberResponse(check.IsValid, reason, check.CountryCode, check.IsKeyVerified);
    }

    private static PhoneResponse ParsePhone(PhoneRequest request)
    {
        var text = Input.Text(request.Number, "number", MaxCodeLength);
        var country = request.CountryCode == null ? null : Input.CountryCode(request.CountryCode, "countryCode");
        var phones = PhoneNumberUtil.GetInstance();

        // La bibliothèque lit aussi les lettres (« 0800 FLEURS ») et les postes internes : les accepter changerait
        // le numéro sans le dire.
        if (!text.All(c => char.IsAsciiDigit(c) || char.IsWhiteSpace(c) || "+-./()".Contains(c)))
            return Refused("format");

        PhoneNumber number;
        try
        {
            number = phones.Parse(text, country);
        }
        catch (NumberParseException exception)
        {
            return Refused(exception.ErrorType switch
            {
                ErrorType.INVALID_COUNTRY_CODE => "country",
                ErrorType.TOO_SHORT_NSN or ErrorType.TOO_SHORT_AFTER_IDD or ErrorType.TOO_LONG => "length",
                _ => "format"
            });
        }

        if (phones.IsPossibleNumberWithReason(number) is not PhoneNumberUtil.ValidationResult.IS_POSSIBLE)
            return Refused("length");

        if (!phones.IsValidNumber(number))
            return Refused("invalid");

        var region = phones.GetRegionCodeForNumber(number);
        return new PhoneResponse(true, null, region is { Length: 2 } ? region : null,
            phones.Format(number, PhoneNumberFormat.E164),
            phones.Format(number, PhoneNumberFormat.NATIONAL),
            phones.Format(number, PhoneNumberFormat.INTERNATIONAL),
            phones.GetNumberType(number).ToString().ToLowerInvariant());
    }

    private static PhoneResponse Refused(string reason) => new(false, reason, null, null, null, null, null);

    private static string Reason(BankCodeError error) => error.ToString().ToLowerInvariant();
}
