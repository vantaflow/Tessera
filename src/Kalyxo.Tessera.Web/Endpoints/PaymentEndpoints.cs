using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.Web.Endpoints;

public sealed record MerchantAccount(string Guid, string Id);

public sealed record QrRequest(
    string MerchantName, string MerchantCity, string CountryCode, string Currency, MerchantAccount MerchantAccount,
    string? Amount = null, string CategoryCode = "0000", string? Mode = null, bool Image = false);

public sealed record QrResponse(string Payload, string MerchantName, string MerchantCity, string? Amount, string? Mode, string? Png);

public sealed record QrParseRequest(string Payload);

/// <param name="Id">Null quand le code ne nomme pas le bénéficiaire.</param>
public sealed record QrAccount(string Guid, string? Id);

public sealed record QrTip(string Kind, string? Value);

public sealed record QrParseResponse(
    bool Valid, string? Reason, string? MerchantName = null, string? MerchantCity = null, string? CountryCode = null,
    string? Currency = null, string? Amount = null, QrAccount? MerchantAccount = null, string? CategoryCode = null,
    string? Mode = null, QrTip? Tip = null, string? AdditionalData = null);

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
    private const decimal MaxAmount = 1_000_000_000_000_000m;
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
        api.MapPost("/emv-qr", CreateQr).Documented<QrResponse>(new RouteDoc(
            "Create a payment QR code",
            "EMVCo merchant-presented format. `merchantAccount` comes from your payment network. Leave `amount` out to let the payer choose. An amount more precise than its currency is refused, never rounded. Name and city are written in plain ASCII and returned as written. `mode` is `static` (can be paid several times) or `dynamic` (one payment); by default `dynamic` when there is an amount. With `\"image\": true`, `png` holds a PNG image in base64, 512 pixels wide at most.",
            "Créer un QR de paiement",
            "Format EMVCo, à présenter au payeur. `merchantAccount` vient de votre réseau de paiement. Sans `amount`, le payeur choisit le montant. Un montant plus précis que sa devise est refusé, jamais arrondi. Le nom et la ville sont écrits sans accents et rendus tels qu’écrits. `mode` vaut `static` (payable plusieurs fois) ou `dynamic` (un seul paiement) ; par défaut `dynamic` s’il y a un montant. Avec `\"image\": true`, `png` contient une image PNG en base64, de 512 pixels de large au plus.",
            "/v1/emv-qr",
            """{"merchantName":"Café Élégant","merchantCity":"Dakar","countryCode":"SN","currency":"XOF","amount":"1000","merchantAccount":{"guid":"com.example","id":"M-001"}}""",
            """{"payload": "00020101021229240011com.example0105M-001520400005303952540410005802SN5912Cafe Elegant6005Dakar630429EA", "merchantName": "Cafe Elegant", "merchantCity": "Dakar", "amount": "1000", "mode": "dynamic", "png": null}"""));

        api.MapPost("/emv-qr/parse", ParseQr).Documented<QrParseResponse>(new RouteDoc(
            "Read a payment QR code",
            "Give the text of the code, not its image. `reason` is `format`, `truncated`, `checksum` or `currency` (unknown). When `tip` is not `null`, the payer owes more than `amount`: `prompt` asks for a tip, `fixed` adds `value`, `percentage` adds `value` percent. `merchantAccount` is `null` for a card-scheme account, and its `id` is `null` when the code does not name the merchant: do not pay without checking it. When the code has several accounts, the first one is returned. `additionalData` is the raw reference data (invoice number...).",
            "Lire un QR de paiement",
            "Donnez le texte du code, pas son image. `reason` vaut `format`, `truncated`, `checksum` ou `currency` (inconnue). Si `tip` n’est pas `null`, le payeur doit plus que `amount` : `prompt` demande un pourboire, `fixed` ajoute `value`, `percentage` ajoute `value` pour cent. `merchantAccount` est `null` pour un compte de carte, et son `id` est `null` si le code ne nomme pas le marchand : ne payez pas sans vérifier. Si le code a plusieurs comptes, le premier est rendu. `additionalData` contient la référence brute (numéro de facture...).",
            "/v1/emv-qr/parse",
            """{"payload": "00020101021229240011com.example0105M-001520400005303952540410005802SN5912Cafe Elegant6005Dakar630429EA"}""",
            """{"valid": true, "reason": null, "merchantName": "Cafe Elegant", "merchantCity": "Dakar", "countryCode": "SN", "currency": "XOF", "amount": "1000", "merchantAccount": {"guid": "com.example", "id": "M-001"}, "categoryCode": "0000", "mode": "dynamic", "tip": null, "additionalData": null}"""));

        api.MapPost("/amounts/round", Round).Documented<RoundResponse>(new RouteDoc(
            "Round an amount",
            "Below 10^15, with 0 to 4 `decimals`; the answer always has as many as asked. Midpoints are rounded away from zero: 2.345 gives 2.35.",
            "Arrondir un montant",
            "Moins de 10^15, avec 0 à 4 décimales ; la réponse en a toujours le nombre demandé. Au milieu, l’arrondi s’éloigne de zéro : 2.345 donne 2.35.",
            "/v1/amounts/round",
            """{"amount":"2.345","decimals":2}""",
            """{"amount":"2.35"}"""));

        api.MapPost("/amounts/vat", BreakDownVat).Documented<VatResponse>(new RouteDoc(
            "Compute VAT",
            "`net` + `vat` always equals `gross`. The amount given is kept as it is; one more precise than `decimals` is refused. Set `amountIncludesVat` to `true` when the amount is the gross amount. The rate is yours: Tessera does not know the rate of a product.",
            "Calculer la TVA",
            "`net` + `vat` vaut toujours `gross`. Le montant donné est gardé tel quel ; plus précis que `decimals`, il est refusé. Mettez `amountIncludesVat` à `true` si le montant est TTC. Le taux vient de vous : Tessera ne connaît pas celui d’un produit.",
            "/v1/amounts/vat",
            """{"amount":"1000","rate":"19.25","decimals":0}""",
            """{"net":"1000","vat":"193","gross":"1193"}"""));
    }

    private static QrResponse CreateQr(QrRequest request)
    {
        var currency = Currencies.Find(request.Currency);
        if (currency == null || currency.Code != request.Currency)
            throw new InvalidInputException("currency", "An ISO 4217 code in capitals is expected, such as \"XOF\".");

        if (!BankCodes.IsCountry(request.CountryCode))
            throw new InvalidInputException("countryCode", "An ISO 3166 code in capitals is expected, such as \"SN\".");

        if (string.IsNullOrWhiteSpace(request.MerchantAccount.Guid))
            throw new InvalidInputException("merchantAccount.guid", "Without it, the QR code does not say which network is used.");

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

        // Sans devise connue, le montant ne veut rien dire
        var currency = Currencies.Find(data.CurrencyCode);
        if (currency == null)
            return new QrParseResponse(false, "currency");

        var hasAccount = !string.IsNullOrEmpty(data.MerchantGuid);
        return new QrParseResponse(true, null, data.MerchantName, data.MerchantCity, data.CountryCode,
            currency.Code, AmountOf(data), hasAccount ? new QrAccount(data.MerchantGuid, NullIfEmpty(data.MerchantIdentifier)) : null,
            data.MerchantCategoryCode, ModeOf(data), TipOf(data), NullIfEmpty(data.AdditionalData));
    }

    // Sans décimales pour un montant entier, comme dans le code ; sinon avec toutes celles de la devise
    private static string? AmountOf(EmvPaymentData data)
    {
        return data.Amount == 0 ? null : InCurrency(data.Amount, data.CurrencyCode);
    }

    private static string InCurrency(decimal amount, string currencyCode)
    {
        var isWhole = decimal.Truncate(amount) == amount;
        return Input.Write(amount, isWhole ? 0 : EmvQrCode.CurrencyDecimals(currencyCode));
    }

    private static string? ModeOf(EmvPaymentData data)
    {
        return data.PointOfInitiationMethod switch
        {
            Dynamic => "dynamic",
            Static => "static",
            _ => null
        };
    }

    private static string? NullIfEmpty(string? text) => string.IsNullOrEmpty(text) ? null : text;

    private static QrTip? TipOf(EmvPaymentData data)
    {
        return data.TipOrFeeIndicator switch
        {
            "01" => new QrTip("prompt", null),
            "02" => new QrTip("fixed", InCurrency(data.FixedFee!.Value, data.CurrencyCode)),
            "03" => new QrTip("percentage", Input.Write(data.PercentageFee!.Value)),
            _ => null
        };
    }

    private static RoundResponse Round(RoundRequest request)
    {
        var amount = Input.Number(request.Amount, "amount");
        if (Math.Abs(amount) >= MaxAmount)
            throw new InvalidInputException("amount", "The amount must be below 10^15.");

        var decimals = Input.Between(request.Decimals, 0, 4, "decimals");
        return new RoundResponse(Input.Write(DecimalUtils.RoundToDecimalPlaces(amount, decimals), decimals));
    }

    private static VatResponse BreakDownVat(VatRequest request)
    {
        var amount = Input.Number(request.Amount, "amount");
        var rate = Input.Number(request.Rate, "rate");
        try
        {
            var detail = DecimalUtils.BreakDownVat(amount, rate, request.Decimals, request.AmountIncludesVat);
            return new VatResponse(
                Input.Write(detail.Net, request.Decimals), Input.Write(detail.Vat, request.Decimals), Input.Write(detail.Gross, request.Decimals));
        }
        catch (ArgumentException exception)
        {
            throw new InvalidInputException(exception.ParamName!, "The value is out of range, or has more decimals than allowed.");
        }
    }
}
