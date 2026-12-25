using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Web.Endpoints;

public sealed record MerchantAccount(string Guid, string Id);

public sealed record QrRequest(
    string MerchantName, string MerchantCity, string CountryCode, string Currency, MerchantAccount MerchantAccount,
    string? Amount = null, string CategoryCode = "0000", string? Mode = null, bool Image = false);

public sealed record QrResponse(string Payload, string MerchantName, string MerchantCity, string? Amount, string Mode, string? Png);

public sealed record QrParseRequest(string Payload);

public sealed record QrTip(string Kind, string? Value);

public sealed record QrParseResponse(
    bool Valid, string? Reason, string? MerchantName = null, string? MerchantCity = null, string? CountryCode = null,
    string? Currency = null, string? Amount = null, MerchantAccount? MerchantAccount = null, string? CategoryCode = null,
    string? Mode = null, QrTip? Tip = null);

public sealed record RoundRequest(string Amount, int Decimals);

public sealed record RoundResponse(string Amount);

public sealed record VatRequest(string Amount, string Rate, int Decimals, bool AmountIncludesVat = false);

public sealed record VatResponse(string Net, string Vat, string Gross);

/// <summary>QR de paiement et montants. Tout montant entre et sort en texte.</summary>
internal static class PaymentEndpoints
{
    private const int MaxTextLength = 200;
    private const int MaxPayloadLength = 512;
    private const int ImageSize = 512;
    private const string Static = "11";
    private const string Dynamic = "12";

    // Le moteur nomme la propriété fautive ; l'appelant, lui, connaît le nom du champ JSON
    private static readonly Dictionary<string, string> QrFields = new()
    {
        [nameof(EmvPaymentData.MerchantName)] = "merchantName",
        [nameof(EmvPaymentData.MerchantCity)] = "merchantCity",
        [nameof(EmvPaymentData.CountryCode)] = "countryCode",
        [nameof(EmvPaymentData.Amount)] = "amount",
        [nameof(EmvPaymentData.MerchantCategoryCode)] = "categoryCode",
        [nameof(EmvPaymentData.MerchantGuid)] = "merchantAccount.guid",
        [nameof(EmvPaymentData.MerchantIdentifier)] = "merchantAccount.id",
    };

    public static void MapPayments(this RouteGroupBuilder api)
    {
        api.MapPost("/emv-qr", CreateQr);
        api.MapPost("/emv-qr/parse", ParseQr);
        api.MapPost("/amounts/round", Round);
        api.MapPost("/amounts/vat", BreakDownVat);
    }

    private static QrResponse CreateQr(QrRequest request)
    {
        var currency = Currencies.Find(request.Currency);
        if (currency == null || currency.Code != request.Currency)
            throw new InvalidInputException("currency", "An ISO 4217 code in capitals is expected, such as \"XOF\".");

        if (string.IsNullOrWhiteSpace(request.MerchantAccount.Id))
            throw new InvalidInputException("merchantAccount.id", "Without it, the QR code does not say who is paid.");

        var data = new EmvPaymentData
        {
            MerchantName = Input.Text(request.MerchantName, "merchantName", MaxTextLength),
            MerchantCity = Input.Text(request.MerchantCity, "merchantCity", MaxTextLength),
            CountryCode = request.CountryCode,
            CurrencyCode = currency.NumericCode,
            MerchantCategoryCode = request.CategoryCode,
            MerchantGuid = request.MerchantAccount.Guid,
            MerchantIdentifier = request.MerchantAccount.Id,
            Amount = request.Amount == null ? 0 : PositiveAmount(request.Amount),
            PointOfInitiationMethod = request.Mode switch
            {
                null => "",
                "static" => Static,
                "dynamic" => Dynamic,
                _ => throw new InvalidInputException("mode", "\"static\" or \"dynamic\" is expected.")
            }
        };

        string payload;
        try
        {
            payload = EmvQrCode.Write(data);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidInputException(QrFields.GetValueOrDefault(exception.ParamName ?? "", "request"), "This value cannot be written in a payment QR code.");
        }

        var written = EmvQrCode.Read(payload).Data ?? throw new InvalidOperationException("Le QR écrit ne se relit pas.");
        var image = request.Image ? Convert.ToBase64String(QrCodeUtils.GenerateQrCode(payload, ImageSize, ImageSize)) : null;
        return new QrResponse(payload, written.MerchantName, written.MerchantCity, AmountOf(written), ModeOf(written), image);
    }

    // Un montant nul serait lu comme « au choix du payeur » : c'est à l'appelant de le dire en l'omettant
    private static decimal PositiveAmount(string text)
    {
        var amount = Input.Number(text, "amount");
        return amount > 0 ? amount : throw new InvalidInputException("amount", "The amount must be positive. Leave it out to let the payer choose.");
    }

    private static QrParseResponse ParseQr(QrParseRequest request)
    {
        var (data, error) = EmvQrCode.Read(Input.Text(request.Payload, "payload", MaxPayloadLength));
        if (data == null)
            return new QrParseResponse(false, error.ToString().ToLowerInvariant());

        var hasAccount = !string.IsNullOrEmpty(data.MerchantGuid);
        return new QrParseResponse(true, null, data.MerchantName, data.MerchantCity, data.CountryCode,
            Currencies.Find(data.CurrencyCode)?.Code ?? data.CurrencyCode, AmountOf(data),
            hasAccount ? new MerchantAccount(data.MerchantGuid, data.MerchantIdentifier) : null,
            data.MerchantCategoryCode, ModeOf(data), TipOf(data));
    }

    private static string? AmountOf(EmvPaymentData data) => data.Amount == 0 ? null : Input.Write(data.Amount);

    private static string ModeOf(EmvPaymentData data) => data.PointOfInitiationMethod == Dynamic ? "dynamic" : "static";

    private static QrTip? TipOf(EmvPaymentData data)
    {
        return data.TipOrFeeIndicator switch
        {
            "01" => new QrTip("prompt", null),
            "02" => new QrTip("fixed", Input.Write(data.FixedFee!.Value)),
            "03" => new QrTip("percentage", Input.Write(data.PercentageFee!.Value)),
            _ => null
        };
    }

    private static RoundResponse Round(RoundRequest request)
    {
        var amount = Input.Number(request.Amount, "amount");
        return new RoundResponse(Input.Write(DecimalUtils.RoundToDecimalPlaces(amount, Input.Between(request.Decimals, 0, 4, "decimals"))));
    }

    private static VatResponse BreakDownVat(VatRequest request)
    {
        var amount = Input.Number(request.Amount, "amount");
        var rate = Input.Number(request.Rate, "rate");
        try
        {
            var detail = DecimalUtils.BreakDownVat(amount, rate, request.Decimals, request.AmountIncludesVat);
            return new VatResponse(Input.Write(detail.Net), Input.Write(detail.Vat), Input.Write(detail.Gross));
        }
        catch (ArgumentException exception)
        {
            throw new InvalidInputException(exception.ParamName!, "The value is out of range, or has more decimals than allowed.");
        }
    }
}
