# Tessera

Tessera is a .NET library of validation, reference-data and formatting utilities for payment and
business applications. It is developed by Kalyxo and serves as the engine of the Tessera service.

It is not distributed as a NuGet package. To use it, reference the project from source.
The project references the ASP.NET Core shared framework (`RestApiBuilder` needs it), so an application
that uses Tessera needs the ASP.NET Core runtime, not only the .NET runtime.

## What it contains

| Area | Class | Notes |
|---|---|---|
| IBAN, payment cards, BIC | `ValidationUtils` | IBAN modulo 97, Luhn, card type |
| VAT numbers | `ValidationUtils.IsValidVatNumber` | EU member states and the United Kingdom: check digit for 19 countries, published format for the other 9 and for a few rare forms. A number without its two-letter prefix needs the `countryCode` argument. Offline only: a number can be well-formed and still not be assigned to a company |
| Countries, currencies, regions | `CountryUtils` | 213 countries and territories, ISO 3166 codes, ISO 4217 currencies |
| Phone numbers | `PhoneUtils` | Validation and formatting; some countries have no pattern yet |
| EMV payment QR codes | `QrCodeUtils` | Generation and CRC validation |
| Dates, amounts | `DateTimeUtils`, `DecimalUtils` | Business days count weekends only, not public holidays |
| JSON and XML | `SerializationUtils` | |
| Hashing and encryption | `CryptographyUtils` | See the warning below |
| Files and strings | `FileUtils`, `StringUtils`, extension classes | |

Country and region names are in French.

### Cryptography warning

`CryptographyUtils` has not been through a security review. Do not rely on it to protect secrets
until that review is done: use the .NET cryptography APIs or a reviewed library directly.

## Build and test

Requires the .NET SDK listed in `global.json`.

```bash
dotnet build Kalyxo.Tessera.sln -c Release
dotnet test Kalyxo.Tessera.sln -c Release
```

The xUnit test projects are `tests/Kalyxo.Tessera.Core.Tests` and `tests/Kalyxo.Tessera.Web.Tests`.
Continuous integration runs the same two commands on Linux and fails if fewer tests than expected were
executed.

## HTTP API

`src/Kalyxo.Tessera.Web` exposes part of the library over HTTP: validation, countries and currencies,
phone numbers, payment QR codes, amounts and dates. To try it:

```bash
export TESSERA_DATA="$(mktemp -d)"
dotnet run --project src/Kalyxo.Tessera.Web -- keys create test   # prints the access key once
dotnet run --project src/Kalyxo.Tessera.Web                       # then open http://127.0.0.1:8800/docs
```

`/docs` describes every route and `/openapi/v1.json` is its machine-readable form. Deployment is
described in [deploy/README.md](deploy/README.md) (in French).

## Use from another project

```xml
<ItemGroup>
  <ProjectReference Include="path/to/src/Kalyxo.Tessera.Core/Kalyxo.Tessera.Core.csproj" />
</ItemGroup>
```

```csharp
using Kalyxo.Tessera.Core.Utilities;

bool iban = ValidationUtils.IsValidIban("FR7630006000011234567890189");
bool vat = ValidationUtils.IsValidVatNumber("IE6388047V");
string? currency = CountryUtils.GetCurrencyFromIso2("SN"); // "XOF"
```

More examples: [QUICK_START_EXAMPLES.md](QUICK_START_EXAMPLES.md).

## Website

The website (<https://kalyxo.cc/tessera/>) is generated from the code: home page, .NET reference with examples that are
really run, and the page shown when the API is stopped. The API documentation is served by the API itself.

```bash
dotnet run --project tools/Kalyxo.Tessera.DocGen -c Release -- site --strict
```

`--strict` fails when a public member has no description, or when a class is missing from `Catalog.cs`. Continuous integration runs this command and
keeps the generated site as the `reference-site` artifact.

## License

MIT. See [LICENSE](LICENSE).
