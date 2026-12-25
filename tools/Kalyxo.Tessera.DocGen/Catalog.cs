using System.Collections;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Kalyxo.Tessera.Core.Utilities;

namespace Kalyxo.Tessera.DocGen;

/// <summary>Une classe, dite en une ligne dans les deux langues.</summary>
internal sealed record Entry(string Name, string French, string English);

internal sealed record Domain(string French, string English, Entry[] Entries);

/// <summary>Rangement des classes par domaine, et exemples. Une classe publique oubliée ici fait échouer --strict.</summary>
internal static class Catalog
{
    public static readonly Domain[] Domains =
    [
        new("Validation", "Validation",
        [
            new("BankCodes", "IBAN et BIC : pays, longueur, structure et clé.", "IBANs and BICs: country, length, structure and check digits."),
            new("BankCodeError", "Pourquoi un IBAN ou un BIC est refusé.", "Why an IBAN or a BIC was refused."),
            new("ValidationUtils", "Cartes, numéros de TVA, adresses IP.", "Cards, VAT numbers, IP addresses."),
            new("VatNumberCheck", "Résultat du contrôle d’un numéro de TVA.", "Result of the check of a VAT number."),
        ]),
        new("Pays et devises", "Countries and currencies",
        [
            new("CountryUtils", "213 pays : codes, devise, indicatif, capitale, région.", "213 countries: codes, currency, calling code, capital, region."),
            new("CountryInfo", "Les données d’un pays.", "The data of one country."),
            new("RegionInfo", "Listes de pays par région et par langue.", "Lists of countries by region and language."),
            new("Currencies", "Devises ISO 4217 en vigueur et leurs décimales.", "Active ISO 4217 currencies and their decimals."),
            new("Currency", "Une devise.", "One currency."),
        ]),
        new("Téléphones", "Phone numbers",
        [
            new("PhoneUtils", "Mise en forme et masquage. Pour valider, préférez l’API.", "Formatting and masking. To validate, prefer the API."),
            new("PhoneNumberInfo", "Un numéro analysé.", "A parsed number."),
            new("PhonePattern", "La numérotation d’un pays.", "The numbering of one country."),
        ]),
        new("QR de paiement", "Payment QR codes",
        [
            new("EmvQrCode", "Écrit et lit un QR EMVCo, sans rien arrondir.", "Writes and reads an EMVCo code, without rounding."),
            new("EmvPaymentData", "Le contenu d’un QR de paiement.", "The content of a payment QR code."),
            new("EmvQrCodeError", "Pourquoi un QR est refusé.", "Why a QR code was refused."),
            new("EmvCodes", "Catégories de marchands.", "Merchant categories."),
            new("QrCodeUtils", "Images de QR, et QR de contact, de Wi-Fi ou d’adresse web.", "QR images, and codes for contacts, Wi-Fi or web addresses."),
            new("AdvancedQrCodeUtils", "QR en série.", "QR codes in batches."),
            new("ErrorCorrectionLevel", "Résistance d’un QR aux dégâts.", "How much damage a QR code survives."),
            new("WifiEncryptionType", "Protection d’un réseau Wi-Fi.", "Protection of a Wi-Fi network."),
        ]),
        new("Montants", "Amounts",
        [
            new("DecimalUtils", "TVA, pourcentages, arrondis et écriture des montants.", "VAT, percentages, rounding and writing of amounts."),
            new("DecimalFormatter", "Écrit et relit des montants avec vos réglages.", "Writes and reads amounts with your settings."),
            new("VatBreakdown", "Montant hors taxe, TVA et total.", "Net amount, VAT and total."),
        ]),
        new("Dates", "Dates",
        [
            new("DateTimeUtils", "Jours ouvrés, périodes, âges et formats.", "Business days, periods, ages and formats."),
        ]),
        new("Texte et fichiers", "Text and files",
        [
            new("StringUtils", "Nettoyage, masquage et noms de fichier sûrs.", "Cleaning, masking and safe file names."),
            new("StringExtensions", "Raccourcis sur les textes.", "Shortcuts on strings."),
            new("SerializationUtils", "JSON et XML.", "JSON and XML."),
            new("FileUtils", "Fichiers temporaires, types et tailles.", "Temporary files, types and sizes."),
            new("CryptographyUtils", "Pas encore relu pour la sécurité : ne protégez rien avec.", "Not reviewed for security yet: do not protect anything with it."),
        ]),
        new("Outils .NET", ".NET helpers",
        [
            new("ApiUtils", "Appels à une API REST.", "Calls to a REST API."),
            new("CollectionExtensions", "Raccourcis sur les listes.", "Shortcuts on lists."),
            new("ConfigurationExtensions", "Lecture des réglages.", "Reading of settings."),
            new("LoggingUtils", "Écriture sur la console, sans masquer les données.", "Writes to the console, without masking data."),
            new("ObjectExtensions", "Raccourcis sur les objets.", "Shortcuts on objects."),
            new("OpenApiGenerator", "Document OpenAPI.", "OpenAPI document."),
            new("PerformanceUtils", "Mesure de durée et cache.", "Timing and caching."),
            new("ReflectionUtils", "Lecture des types.", "Reading of types."),
            new("RestApiBuilder", "Petite API REST.", "Small REST API."),
            new("RestApiGenerator", "API REST depuis des contrôleurs.", "REST API from controllers."),
            new("RouteEndpoint", "Une route.", "One route."),
            new("TaskExtensions", "Raccourcis sur les tâches asynchrones.", "Shortcuts on asynchronous tasks."),
        ]),
        new("SOAP", "SOAP",
        [
            new("SoapClient", "Appelle un service SOAP.", "Calls a SOAP service."),
            new("AdvancedSoapUtils", "Cas SOAP moins courants.", "Less common SOAP cases."),
            new("SoapFault", "Une erreur SOAP.", "A SOAP error."),
            new("WsdlUtils", "Lecture d’un WSDL.", "Reading of a WSDL."),
            new("WsdlGenerator", "Écriture et contrôle d’un WSDL.", "Writing and check of a WSDL."),
            new("WsdlServiceBuilder", "Construit un service WSDL.", "Builds a WSDL service."),
            new("WsdlService", "Un service WSDL.", "A WSDL service."),
            new("WsdlServiceInfo", "Description d’un service WSDL.", "Description of a WSDL service."),
            new("ServiceContract", "Un contrat de service.", "A service contract."),
            new("ServiceEndpoint", "Une adresse de service.", "A service address."),
            new("ServiceInfo", "Description d’un service.", "Description of a service."),
            new("ServiceOperation", "Une opération.", "One operation."),
            new("ServiceParameter", "Un paramètre.", "One parameter."),
            new("PortInfo", "Un port.", "One port."),
        ]),
    ];

    /// <summary>
    /// Exemples d'une classe. Le code affiché est celui qui vient d'être exécuté, et le résultat est le sien : ils ne
    /// peuvent pas vieillir.
    /// </summary>
    public static IReadOnlyList<(string Code, string Result)> Examples(string type)
    {
        return type switch
        {
            nameof(BankCodes) =>
            [
                Run(BankCodes.CheckIban("MA64 0115 1900 0001 2050 0053 4921")),
                Run(BankCodes.CheckIban("FR15 2004 1010 0505 0001 3M02 606")),
                Run(BankCodes.CheckBic("BNPAFRPP")),
            ],
            nameof(ValidationUtils) =>
            [
                Run(ValidationUtils.IsValidIban("FR1420041010050500013M02606")),
                Run(ValidationUtils.IsValidVatNumber("FR40303265045")),
                Run(ValidationUtils.MaskCreditCard("4111111111111111")),
            ],
            nameof(CountryUtils) =>
            [
                Run(CountryUtils.GetCountryByIso2("SN")!.Capital),
                Run(CountryUtils.GetCurrencyFromIso2("MA")),
            ],
            nameof(Currencies) => [Run(Currencies.Find("TND")!.Decimals), Run(Currencies.Find("952")!.Code)],
            nameof(DecimalUtils) =>
            [
                Run(DecimalUtils.BreakDownVat(1000m, 19.25m, 0, amountIncludesVat: false)),
                Run(DecimalUtils.RoundToDecimalPlaces(2.345m, 2)),
            ],
            nameof(DateTimeUtils) => [Run(DateTimeUtils.AddBusinessDays(DateTime.Parse("2026-12-24", System.Globalization.CultureInfo.InvariantCulture), 2).ToString("yyyy-MM-dd"))],
            nameof(EmvQrCode) => [Run(EmvQrCode.CurrencyDecimals("952")), Run(EmvQrCode.Read("0002").Error)],
            nameof(StringUtils) => [Run(StringUtils.SanitizeForFileName("facture 12/2026?.pdf"))],
            _ => []
        };
    }

    private static (string Code, string Result) Run(object? value, [CallerArgumentExpression(nameof(value))] string code = "")
    {
        var text = value switch
        {
            string s => JsonSerializer.Serialize(s),
            bool b => b ? "true" : "false",
            IEnumerable => throw new InvalidOperationException("Une liste ne s'affiche pas en une ligne."),
            IFormattable number => number.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
            _ => value?.ToString() ?? "null"
        };
        return (code, text);
    }
}
