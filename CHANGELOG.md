# Changelog

All notable changes to Tessera are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [2.0.0] - 2026-12-25

The library becomes Tessera, the engine of the Tessera service by Kalyxo (formerly KBA.CoreUtilities).

### Changed
- Namespaces are now `Kalyxo.Tessera.Core.Utilities` and `Kalyxo.Tessera.Core.Extensions`;
  the solution is `Kalyxo.Tessera.sln` and the project lives in `src/Kalyxo.Tessera.Core`.
- The only target is .NET 10. .NET 6, 7 and 8 are no longer supported.
- The library is no longer published as a NuGet package. Reference the project from source.
- `ValidationUtils.IsValidVatNumber` checks the check digit of 19 countries and the published format
  of 9 others (EU member states and the United Kingdom). A number that carries its two-letter prefix
  gives the same result with or without the `countryCode` argument; a number without prefix needs
  the argument. Any other country code returns `false`, and so does a number made only of zeros or
  carrying the prefix of another country. A few rare forms are checked on their format only: Spanish
  numbers starting with K, L or M, the old Irish form, French keys containing a letter, and the
  British GD and HA numbers. A French number whose key is two letters equal to a country code must
  carry the FR prefix.
- `ValidationUtils.IsValidCreditCard` refuses digits that are not ASCII digits.
- The project references the ASP.NET Core shared framework for every consumer (it did so for .NET 8
  only): an application using Tessera needs the ASP.NET Core runtime.
- `CountryUtils.GetRegion` gives a region to every country; new regions: "Amérique centrale et
  Caraïbes", "Asie centrale", "Océanie". Libya is now in "Maghreb" and Mozambique in "Afrique
  Australe". `IsInAfrica` is now false for an unknown code. The `RegionInfo` arrays follow `GetRegion`.
- `CountryUtils.GetCountriesByRegion` returns the exact region first ("Asie" no longer includes
  "Asie centrale"); part of a region name is still accepted when no region has that exact name.
- `CountryUtils.GetCountryByName` looks for the exact name first, ignoring case, accents and the
  difference between hyphens and spaces; a country name found inside a longer text must be a whole
  word, and a text longer than 100 characters is not searched.
- `PhoneUtils.GetPhonePatternsByRegion` follows `GetCountriesByRegion`: "Asie" no longer returns the
  patterns of the "Asie centrale" countries.
- `CountryUtils.GetCountryByPhoneCode("7")` returns Russia.
- `SerializationUtils.FromJson` reads property names without regard to case, and refuses a JSON
  object that gives the same property twice. `CreateJsonOptions`, `FromJsonStreamAsync`, `Convert`,
  `IsValidJson`, `MinifyJson`, `FormatJson` and `GetJsonPropertyValue` follow the same rule.
- `FileUtils.SanitizeFileName`, `StringUtils.SanitizeForFileName` and `StringUtils.SanitizeForPath`
  replace the same fixed list of characters on every operating system, control characters included
  (a name made only of tabs or line breaks is no longer returned unchanged by `SanitizeFileName`). A
  name made only of dots and spaces is replaced entirely. `SanitizeForPath` keeps `/`, `\` and the colon of a
  Windows drive letter; it does not confine a path: `..` segments are kept.
- `QrCodeUtils.GetCurrencyDescription`: numeric codes 924 (ZWG), 925 (SLE), 926 (VED), 928 (VES),
  929 (MRU) and 937 (VEF) are described correctly.
- `CryptographyUtils`: `VerifyPassword` and `VerifyHMAC` compare in constant time; `GenerateOTP` and
  the random string generators draw without modulo bias from the system random number generator.

### Added
- 18 countries and territories: Russia, Ukraine, Turkey, Belarus, Moldova, Timor-Leste, Mauritania
  (added with the fix below), six Caribbean states, Hong Kong, Macao, Taiwan, Puerto Rico, Kosovo.
- An xUnit test project, `tests/Kalyxo.Tessera.Core.Tests`, run by continuous integration, which
  fails when fewer tests than expected were executed.

### Fixed
- `CountryUtils` threw an exception on first use: 15 country codes were declared more than once.
- UEMOA listed Guinea instead of Guinea-Bissau.
- Currencies: Bulgaria and Croatia (EUR), Kiribati and Tuvalu (AUD), Sierra Leone (SLE), Zimbabwe (ZWG).
- 122 countries had no region.
- `GetCountryByName("Nigeria")` returned Niger and `GetCountryByName("Somalie")` returned Mali.
- Capitals of Kazakhstan (Astana) and Burundi (Gitega).
- `IsValidVatNumber` accepted French numbers with a wrong key, rejected a prefixed number when the
  country code was also given, and accepted a number of one country presented as another.
- `SanitizeFileName` left `*` and `?` in place on macOS and Linux.
- `RestApiBuilder` and `SoapClient` were compiled for .NET 8 only.

### Removed
- NuGet package metadata and the publication workflow.
- The `System.IdentityModel.Tokens.Jwt` dependency, which was not used.

## 1.x (as KBA.CoreUtilities)

### [1.0.0] - 2025-10-27

#### ✨ Initial Release

##### 🌍 Country Utilities
- Complete database of 200+ countries with ISO2, ISO3, phone codes
- Currency codes, capitals, and official languages for each country
- Regional groupings (UEMOA, CEMAC, Maghreb, etc.)
- Currency and date formatting per country
- Time zone information and conversion
- Language classification (Francophone, Anglophone, Lusophone, Arabophone)

##### 📱 Phone Utilities
- International phone number validation for 200+ countries
- Phone number formatting (E.164, international, national)
- Mobile number detection and validation
- Country code extraction from phone numbers
- Support for all international dialing codes

##### 💰 QR Code Utilities
- **EMVCo-compliant QR code generation** for worldwide payment systems
- Support for **all ISO 4217 currencies** (170+ currencies)
- GetCurrencyDescription with complete worldwide currency database
- Mobile money QR code generation (Orange Money, Wave, Free Money, etc.)
- Specialized QR codes (vCard, WiFi, SMS, Email, Location, Events)
- QR code reading and parsing
- EMV payment data validation
- Industry-specific payment templates (retail, restaurant, transportation, e-commerce)

##### 🕒 DateTime Utilities
- Comprehensive date/time formatting (ISO 8601, RFC 3339, Unix timestamps)
- Relative time formatting ("2 hours ago", "in 3 days")
- Business days calculations (add, count, list)
- Start/end of periods (day, week, month, quarter, year)
- Date range generators (today, this week, last month, etc.)
- Age calculations
- Weekend/weekday validation
- Time zone conversions
- Week number and quarter calculations
- Duration formatting and parsing
- Date rounding and truncation

##### 📄 Serialization Utilities
- Optimized JSON serialization/deserialization
- XML serialization/deserialization
- JSON ↔ XML conversion
- JSON validation, minification, formatting, and pretty-printing
- XML validation against XSD schemas
- File operations (async/sync)
- Stream operations for large files
- Batch serialization
- Deep cloning
- JSON merging and comparison
- Property extraction by path

##### 🌐 API Utilities
- REST API consumption (GET, POST, PUT, DELETE)
- GraphQL support
- Bearer token authentication
- Basic authentication
- Custom headers management
- Query string builder
- Retry policies with exponential backoff
- File download and upload
- Multipart form data support
- SOAP web service client
- WSDL service builder

##### 🔢 Decimal Utilities
- Precise rounding for financial calculations
- Percentage calculations
- Discount applications
- Decimal comparison with tolerance
- Currency-aware operations

##### 📝 String Utilities
- String truncation with ellipsis
- Accent/diacritic removal
- Slug generation
- Case conversions (camelCase, PascalCase, snake_case, kebab-case)
- Capitalization and title case
- Validation (email, URL, numeric, alpha, alphanumeric)

##### 📊 Logging Utilities
- Structured logging helpers
- Logger factory methods
- Context-aware logging

#### 🎯 Key Features

- ✅ **Production-ready**: Battle-tested in financial services
- ✅ **EMV Compliant**: Full EMVCo QR code specification support
- ✅ **Worldwide Support**: All countries, currencies, and payment systems
- ✅ **Type-safe**: Strongly typed with full IntelliSense support
- ✅ **Async-first**: Modern async/await patterns throughout
- ✅ **Well-documented**: Comprehensive XML documentation and examples
- ✅ **High Performance**: Optimized for speed and memory efficiency
- ✅ **Zero breaking changes**: Stable public API

#### 📦 Dependencies

- .NET 8.0+
- System.Text.Json 8.0.5
- System.ComponentModel.Annotations 5.0.0
- Microsoft.Extensions.Logging.Abstractions 8.0.0
- System.IdentityModel.Tokens.Jwt 7.1.2
- QRCoder 1.6.0
- ZXing.Net 0.16.9
- System.Drawing.Common 8.0.0
- System.ServiceModel.Http 8.0.0

#### 🌟 Highlights for African FinTech

- Full support for UEMOA (XOF) and CEMAC (XAF) currencies
- Mobile money QR code generation for all African operators
- Phone validation for all African countries
- Regional grouping and filtering
- Time zone support for African regions
- Francophone, Anglophone, and Lusophone country classification

### Version History

| Version | Release Date | Description |
|---------|--------------|-------------|
| 1.0.0   | 2025-10-27   | Initial release with complete utilities suite |
