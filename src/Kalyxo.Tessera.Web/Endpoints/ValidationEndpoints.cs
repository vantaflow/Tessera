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
        api.MapPost("/iban/validate", ValidateIban);
        api.MapPost("/bic/validate", ValidateBic);
        api.MapPost("/vat/validate", ValidateVatNumber);
        api.MapPost("/phone/parse", ParsePhone);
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
