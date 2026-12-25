using System;
using System.Linq;
using System.Text.RegularExpressions;

namespace Kalyxo.Tessera.Core.Utilities
{
    /// <summary>
    /// Result of the check of a VAT number.
    /// </summary>
    /// <param name="IsValid">True when the number follows the rule of its country.</param>
    /// <param name="CountryCode">Country of the rule applied ("EL" for Greece); null when it is missing or not supported.</param>
    /// <param name="IsKeyVerified">True when the check digits were verified, false when only the format was.</param>
    public readonly record struct VatNumberCheck(bool IsValid, string? CountryCode, bool IsKeyVerified);

    /// <summary>
    /// Provides advanced validation utilities for financial and business data
    /// </summary>
    public static class ValidationUtils
    {
        #region IBAN Validation

        /// <summary>
        /// Validates an IBAN (International Bank Account Number)
        /// </summary>
        public static bool IsValidIban(string iban)
        {
            return BankCodes.CheckIban(iban) == BankCodeError.None;
        }

        /// <summary>
        /// Formats an IBAN with spaces for readability
        /// </summary>
        public static string FormatIban(string iban)
        {
            if (string.IsNullOrWhiteSpace(iban))
                return iban;

            iban = BankCodes.Normalize(iban);
            
            if (!IsValidIban(iban))
                return iban;

            // Format with spaces every 4 characters
            return Regex.Replace(iban, ".{4}", "$0 ").Trim();
        }

        /// <summary>
        /// Gets the country code from an IBAN
        /// </summary>
        public static string GetIbanCountryCode(string iban)
        {
            if (string.IsNullOrWhiteSpace(iban))
                return string.Empty;

            iban = BankCodes.Normalize(iban);
            
            if (iban.Length >= 2)
                return iban.Substring(0, 2);

            return string.Empty;
        }

        #endregion

        #region Credit Card Validation

        /// <summary>
        /// Validates a credit card number using Luhn algorithm
        /// </summary>
        public static bool IsValidCreditCard(string cardNumber)
        {
            if (string.IsNullOrWhiteSpace(cardNumber))
                return false;

            // Remove spaces and dashes
            cardNumber = cardNumber.Replace(" ", "").Replace("-", "");

            // Must be digits only
            if (!cardNumber.All(char.IsAsciiDigit))
                return false;

            // Must be between 13 and 19 digits
            if (cardNumber.Length < 13 || cardNumber.Length > 19)
                return false;

            return VatRules.IsValidLuhn(cardNumber);
        }

        /// <summary>
        /// Gets the credit card type (Visa, MasterCard, Amex, etc.)
        /// </summary>
        public static string GetCreditCardType(string cardNumber)
        {
            if (string.IsNullOrWhiteSpace(cardNumber))
                return "Unknown";

            cardNumber = cardNumber.Replace(" ", "").Replace("-", "");

            if (!cardNumber.All(char.IsAsciiDigit))
                return "Unknown";

            // Visa: starts with 4
            if (cardNumber.StartsWith("4"))
                return "Visa";

            // MasterCard: starts with 51-55 or 2221-2720
            if (Regex.IsMatch(cardNumber, "^5[1-5]") || 
                (cardNumber.Length >= 4 && int.TryParse(cardNumber.Substring(0, 4), out var first4) && first4 >= 2221 && first4 <= 2720))
                return "MasterCard";

            // American Express: starts with 34 or 37
            if (cardNumber.StartsWith("34") || cardNumber.StartsWith("37"))
                return "American Express";

            // Discover: starts with 6011, 622126-622925, 644-649, 65
            if (cardNumber.StartsWith("6011") || cardNumber.StartsWith("65") ||
                Regex.IsMatch(cardNumber, "^64[4-9]") ||
                (cardNumber.Length >= 6 && int.TryParse(cardNumber.Substring(0, 6), out var first6) && first6 >= 622126 && first6 <= 622925))
                return "Discover";

            // Diners Club: starts with 36 or 38 or 300-305
            if (cardNumber.StartsWith("36") || cardNumber.StartsWith("38") ||
                (cardNumber.Length >= 3 && int.TryParse(cardNumber.Substring(0, 3), out var first3) && first3 >= 300 && first3 <= 305))
                return "Diners Club";

            // JCB: starts with 3528-3589
            if (cardNumber.Length >= 4 && int.TryParse(cardNumber.Substring(0, 4), out var jcbFirst4) && jcbFirst4 >= 3528 && jcbFirst4 <= 3589)
                return "JCB";

            return "Unknown";
        }

        /// <summary>
        /// Masks a credit card number (shows only last 4 digits)
        /// </summary>
        public static string MaskCreditCard(string cardNumber, char maskChar = '*')
        {
            if (string.IsNullOrWhiteSpace(cardNumber))
                return cardNumber;

            cardNumber = cardNumber.Replace(" ", "").Replace("-", "");

            if (cardNumber.Length <= 4)
                return cardNumber;

            return new string(maskChar, cardNumber.Length - 4) + cardNumber.Substring(cardNumber.Length - 4);
        }

        #endregion

        #region BIC/SWIFT Validation

        /// <summary>
        /// Validates a BIC/SWIFT code
        /// </summary>
        public static bool IsValidBic(string bic)
        {
            return BankCodes.CheckBic(bic) == BankCodeError.None;
        }

        /// <summary>
        /// Gets the country code from a BIC/SWIFT code
        /// </summary>
        public static string GetBicCountryCode(string bic)
        {
            if (string.IsNullOrWhiteSpace(bic))
                return string.Empty;

            bic = BankCodes.Normalize(bic);

            if (bic.Length >= 6)
                return bic.Substring(4, 2);

            return string.Empty;
        }

        #endregion

        #region VAT Number Validation

        /// <summary>
        /// Validates the VAT number of an EU member state or of the United Kingdom:
        /// format, and check digit for the countries listed in <see cref="VatRules"/>.
        /// Any other country code returns false.
        /// A number without its two-letter prefix needs the countryCode argument.
        /// A French number whose key is two letters equal to a country code (for instance "DE") must carry
        /// the FR prefix: without it, it is read as a number of that country and refused for France.
        /// </summary>
        public static bool IsValidVatNumber(string vatNumber, string countryCode = null)
        {
            return CheckVatNumber(vatNumber, countryCode).IsValid;
        }

        /// <summary>
        /// Same check as <see cref="IsValidVatNumber"/>, with the country found and whether the check digits could be
        /// verified. Some countries and a few rare forms are checked on their format only.
        /// </summary>
        /// <param name="vatNumber">VAT number, with or without its two-letter prefix.</param>
        /// <param name="countryCode">Country; needed when the number has no prefix.</param>
        public static VatNumberCheck CheckVatNumber(string vatNumber, string? countryCode = null)
        {
            var isCountryGiven = !string.IsNullOrWhiteSpace(countryCode);
            if (isCountryGiven)
                countryCode = VatRules.NormalizeCountry(countryCode!.Trim().ToUpperInvariant());

            // Without a known country, nothing can be checked; a number without a country may still have a prefix
            if (isCountryGiven && !VatRules.IsKnownCountry(countryCode!))
                return new VatNumberCheck(false, null, false);

            if (string.IsNullOrWhiteSpace(vatNumber))
                return new VatNumberCheck(false, isCountryGiven ? countryCode : null, false);

            // Separators are ignored: any white space (non-breaking spaces included), hyphens and dots
            vatNumber = new string(vatNumber.Where(c => !char.IsWhiteSpace(c) && c != '-' && c != '.').ToArray())
                .ToUpperInvariant();

            var prefix = vatNumber.Length >= 2 && char.IsLetter(vatNumber[0]) && char.IsLetter(vatNumber[1])
                ? VatRules.NormalizeCountry(vatNumber.Substring(0, 2))
                : null;

            if (!isCountryGiven)
            {
                // No country code provided: the two-letter prefix is the country.
                // A number without prefix cannot be checked: the country must be given.
                if (prefix == null)
                    return new VatNumberCheck(false, null, false);

                countryCode = prefix;
                vatNumber = vatNumber.Substring(2);
            }
            else
            {
                // A number carrying the prefix of another country is refused. This comes first because a French
                // key may be two letters: without it, "DE123456789" given as French would pass on its format.
                if (prefix != null && prefix != countryCode && VatRules.IsKnownCountry(prefix))
                    return new VatNumberCheck(false, countryCode, false);

                // The prefix is removed only when it matches the country code
                if (prefix == countryCode)
                    vatNumber = vatNumber.Substring(2);
            }

            // Format and, where the rule is known, check digit of the country; unknown country: false
            if (!VatRules.IsKnownCountry(countryCode!))
                return new VatNumberCheck(false, null, false);

            var isValid = VatRules.IsValid(countryCode!, vatNumber);
            return new VatNumberCheck(isValid, countryCode, isValid && VatRules.HasCheckedKey(countryCode!, vatNumber));
        }

        #endregion

        #region SSN/Tax ID Validation

        /// <summary>
        /// Validates a US Social Security Number
        /// </summary>
        public static bool IsValidUsSSN(string ssn)
        {
            if (string.IsNullOrWhiteSpace(ssn))
                return false;

            ssn = ssn.Replace("-", "").Replace(" ", "");

            // Must be exactly 9 digits
            if (!Regex.IsMatch(ssn, @"^\d{9}$"))
                return false;

            // Cannot be all zeros in any group
            if (ssn.StartsWith("000") || ssn.Substring(3, 2) == "00" || ssn.Substring(5, 4) == "0000")
                return false;

            // Cannot be 666 in first group
            if (ssn.StartsWith("666"))
                return false;

            // Cannot start with 9 (reserved for ITIN)
            if (ssn.StartsWith("9"))
                return false;

            return true;
        }

        /// <summary>
        /// Validates a US Employer Identification Number (EIN)
        /// </summary>
        public static bool IsValidUsEIN(string ein)
        {
            if (string.IsNullOrWhiteSpace(ein))
                return false;

            ein = ein.Replace("-", "").Replace(" ", "");

            // Must be exactly 9 digits
            if (!Regex.IsMatch(ein, @"^\d{9}$"))
                return false;

            // First two digits must be valid campus/area numbers
            var prefix = int.Parse(ein.Substring(0, 2));
            
            // Valid prefixes: 01-06, 10-16, 20-27, 30-39, 40-48, 50-68, 71-77, 80-88, 90-95, 98-99
            return (prefix >= 1 && prefix <= 6) ||
                   (prefix >= 10 && prefix <= 16) ||
                   (prefix >= 20 && prefix <= 27) ||
                   (prefix >= 30 && prefix <= 39) ||
                   (prefix >= 40 && prefix <= 48) ||
                   (prefix >= 50 && prefix <= 68) ||
                   (prefix >= 71 && prefix <= 77) ||
                   (prefix >= 80 && prefix <= 88) ||
                   (prefix >= 90 && prefix <= 95) ||
                   (prefix >= 98 && prefix <= 99);
        }

        #endregion

        #region ISBN Validation

        /// <summary>
        /// Validates an ISBN-10 or ISBN-13 number
        /// </summary>
        public static bool IsValidIsbn(string isbn)
        {
            if (string.IsNullOrWhiteSpace(isbn))
                return false;

            isbn = isbn.Replace("-", "").Replace(" ", "").ToUpperInvariant();

            if (isbn.Length == 10)
                return IsValidIsbn10(isbn);
            
            if (isbn.Length == 13)
                return IsValidIsbn13(isbn);

            return false;
        }

        private static bool IsValidIsbn10(string isbn)
        {
            if (isbn.Length != 10)
                return false;

            var sum = 0;
            for (var i = 0; i < 9; i++)
            {
                if (!char.IsDigit(isbn[i]))
                    return false;
                
                sum += (isbn[i] - '0') * (10 - i);
            }

            // Last character can be 'X' (representing 10)
            var lastChar = isbn[9];
            if (lastChar == 'X')
                sum += 10;
            else if (char.IsDigit(lastChar))
                sum += lastChar - '0';
            else
                return false;

            return sum % 11 == 0;
        }

        private static bool IsValidIsbn13(string isbn)
        {
            if (isbn.Length != 13 || !isbn.All(char.IsDigit))
                return false;

            var sum = 0;
            for (var i = 0; i < 12; i++)
            {
                var digit = isbn[i] - '0';
                sum += (i % 2 == 0) ? digit : digit * 3;
            }

            var checkDigit = (10 - (sum % 10)) % 10;
            return checkDigit == (isbn[12] - '0');
        }

        #endregion

        #region Additional Validations

        /// <summary>
        /// Validates a MAC address
        /// </summary>
        public static bool IsValidMacAddress(string macAddress)
        {
            if (string.IsNullOrWhiteSpace(macAddress))
                return false;

            // Accept formats: XX:XX:XX:XX:XX:XX or XX-XX-XX-XX-XX-XX
            return Regex.IsMatch(macAddress, @"^([0-9A-Fa-f]{2}[:-]){5}([0-9A-Fa-f]{2})$");
        }

        /// <summary>
        /// Validates an IPv4 address
        /// </summary>
        public static bool IsValidIPv4(string ipAddress)
        {
            if (string.IsNullOrWhiteSpace(ipAddress))
                return false;

            var parts = ipAddress.Split('.');
            if (parts.Length != 4)
                return false;

            foreach (var part in parts)
            {
                if (!int.TryParse(part, out var num) || num < 0 || num > 255)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Validates an IPv6 address
        /// </summary>
        public static bool IsValidIPv6(string ipAddress)
        {
            if (string.IsNullOrWhiteSpace(ipAddress))
                return false;

            return Regex.IsMatch(ipAddress, 
                @"^(([0-9a-fA-F]{1,4}:){7,7}[0-9a-fA-F]{1,4}|([0-9a-fA-F]{1,4}:){1,7}:|([0-9a-fA-F]{1,4}:){1,6}:[0-9a-fA-F]{1,4}|([0-9a-fA-F]{1,4}:){1,5}(:[0-9a-fA-F]{1,4}){1,2}|([0-9a-fA-F]{1,4}:){1,4}(:[0-9a-fA-F]{1,4}){1,3}|([0-9a-fA-F]{1,4}:){1,3}(:[0-9a-fA-F]{1,4}){1,4}|([0-9a-fA-F]{1,4}:){1,2}(:[0-9a-fA-F]{1,4}){1,5}|[0-9a-fA-F]{1,4}:((:[0-9a-fA-F]{1,4}){1,6})|:((:[0-9a-fA-F]{1,4}){1,7}|:)|fe80:(:[0-9a-fA-F]{0,4}){0,4}%[0-9a-zA-Z]{1,}|::(ffff(:0{1,4}){0,1}:){0,1}((25[0-5]|(2[0-4]|1{0,1}[0-9]){0,1}[0-9])\.){3,3}(25[0-5]|(2[0-4]|1{0,1}[0-9]){0,1}[0-9])|([0-9a-fA-F]{1,4}:){1,4}:((25[0-5]|(2[0-4]|1{0,1}[0-9]){0,1}[0-9])\.){3,3}(25[0-5]|(2[0-4]|1{0,1}[0-9]){0,1}[0-9]))$");
        }

        /// <summary>
        /// Validates a hexadecimal color code
        /// </summary>
        public static bool IsValidHexColor(string color)
        {
            if (string.IsNullOrWhiteSpace(color))
                return false;

            return Regex.IsMatch(color, @"^#?([0-9A-Fa-f]{3}|[0-9A-Fa-f]{6})$");
        }

        /// <summary>
        /// Validates a strong password (min 8 chars, uppercase, lowercase, digit, special char)
        /// </summary>
        public static bool IsStrongPassword(string password, int minLength = 8)
        {
            if (string.IsNullOrWhiteSpace(password) || password.Length < minLength)
                return false;

            var hasUpperCase = password.Any(char.IsUpper);
            var hasLowerCase = password.Any(char.IsLower);
            var hasDigit = password.Any(char.IsDigit);
            var hasSpecialChar = password.Any(c => !char.IsLetterOrDigit(c));

            return hasUpperCase && hasLowerCase && hasDigit && hasSpecialChar;
        }

        #endregion
    }
}
