using System.Globalization;
using System.Text;

namespace Kalyxo.Tessera.Core.Utilities
{
    /// <summary>
    /// Reason why the text of a payment QR code was refused.
    /// </summary>
    public enum EmvQrCodeError
    {
        /// <summary>The text is a valid payment QR code.</summary>
        None,
        /// <summary>The text does not follow the EMVCo structure.</summary>
        Format,
        /// <summary>The text ends before its last field.</summary>
        Truncated,
        /// <summary>The structure is right but the checksum is wrong.</summary>
        Checksum
    }

    /// <summary>
    /// Text of EMVCo merchant-presented payment QR codes: writing and strict reading.
    /// </summary>
    public static class EmvQrCode
    {
        private const int MaxPayloadLength = 512;
        private const int MaxFieldLength = 99;
        private const int MaxAmountLength = 13;
        private const string ChecksumHeader = "6304";

        // ISO 4217 numeric codes whose number of decimals is not two
        private static readonly HashSet<string> CurrenciesWithoutDecimals = new(StringComparer.Ordinal)
        {
            "108", "152", "174", "262", "324", "352", "392", "410", "548", "600", "646", "704", "800", "940", "950", "952", "953"
        };

        private static readonly HashSet<string> CurrenciesWithThreeDecimals = new(StringComparer.Ordinal)
        {
            "048", "368", "400", "414", "434", "512", "788"
        };

        /// <summary>
        /// Number of decimals of a currency given by its ISO 4217 numeric code.
        /// </summary>
        /// <param name="numericCode">Three digits, for instance "952" for XOF.</param>
        /// <returns>0, 3 or 4 for the exceptions of ISO 4217, 2 for any other code.</returns>
        public static int CurrencyDecimals(string numericCode)
        {
            if (CurrenciesWithoutDecimals.Contains(numericCode))
                return 0;

            if (CurrenciesWithThreeDecimals.Contains(numericCode))
                return 3;

            // Units of account: Unidad de Fomento (Chile) and Unidad Previsional (Uruguay)
            return numericCode is "990" or "927" ? 4 : 2;
        }

        /// <summary>
        /// Writes the text of a payment QR code. Nothing is rounded or shortened: a value that does not fit is refused.
        /// </summary>
        /// <param name="data">Payment to write. An amount of zero means that the payer enters the amount.</param>
        /// <exception cref="ArgumentException">A field is invalid; ParamName is the name of the property.</exception>
        public static string Write(EmvPaymentData data)
        {
            ArgumentNullException.ThrowIfNull(data);

            RequireDigits(data.MerchantCategoryCode, 4, nameof(data.MerchantCategoryCode));
            RequireDigits(data.CurrencyCode, 3, nameof(data.CurrencyCode));
            if (data.CountryCode is not { Length: 2 } || !data.CountryCode.All(char.IsAsciiLetterUpper))
                throw new ArgumentException("The country must be two capital letters.", nameof(data.CountryCode));

            // Tips and fees are read but not written: leaving them out in silence would change what the payer owes
            if (!string.IsNullOrEmpty(data.TipOrFeeIndicator) || data.FixedFee != null || data.PercentageFee != null)
                throw new ArgumentException("Writing a tip or a fee is not supported.", nameof(data.TipOrFeeIndicator));

            var amount = FormatAmount(data.Amount, data.CurrencyCode);
            var payload = new StringBuilder();
            Append(payload, "00", "01");
            Append(payload, "01", InitiationMethod(data.PointOfInitiationMethod, amount.Length > 0));
            Append(payload, "29", MerchantAccount(data));
            Append(payload, "52", data.MerchantCategoryCode);
            Append(payload, "53", data.CurrencyCode);
            if (amount.Length > 0)
                Append(payload, "54", amount);

            Append(payload, "58", data.CountryCode);
            Append(payload, "59", ToPrintableText(data.MerchantName, 25, nameof(data.MerchantName)));
            Append(payload, "60", ToPrintableText(data.MerchantCity, 15, nameof(data.MerchantCity)));

            if (!string.IsNullOrEmpty(data.AdditionalData))
                Append(payload, "62", RequirePrintable(data.AdditionalData, MaxFieldLength, nameof(data.AdditionalData)));

            payload.Append(ChecksumHeader);
            if (payload.Length + 4 > MaxPayloadLength)
                throw new ArgumentException($"The QR code would exceed {MaxPayloadLength} characters.", nameof(data));

            return payload.Append(Checksum(payload.ToString())).ToString();
        }

        /// <summary>
        /// Reads the text of a payment QR code. The structure, the mandatory fields, the amount, the fees and the
        /// checksum are checked. When <see cref="EmvPaymentData.TipOrFeeIndicator"/> is set, the payer owes a tip or
        /// a fee on top of the amount. Before paying, check that the merchant GUID and identifier are filled and known:
        /// they stay empty for card-scheme accounts, and only the first account of the code is returned.
        /// </summary>
        /// <returns>The payment, or null with the reason of the refusal.</returns>
        public static (EmvPaymentData? Data, EmvQrCodeError Error) Read(string payload)
        {
            if (string.IsNullOrEmpty(payload) || payload.Length > MaxPayloadLength)
                return (null, EmvQrCodeError.Format);

            if (!IsSafeToDisplay(payload))
                return (null, EmvQrCodeError.Format);

            var error = ReadFields(payload, out var fields);
            if (error != EmvQrCodeError.None)
                return (null, error);

            if (fields[0] != ("00", "01"))
                return (null, EmvQrCodeError.Format);

            var last = fields[^1];
            if (last.Tag != "63")
                return (null, EmvQrCodeError.Truncated);

            var expected = Checksum(payload.Substring(0, payload.Length - last.Value.Length));
            if (!expected.Equals(last.Value, StringComparison.OrdinalIgnoreCase))
                return (null, EmvQrCodeError.Checksum);

            var data = new EmvPaymentData { MerchantCategoryCode = "", CurrencyCode = "", CountryCode = "" };
            return fields.All(field => Apply(data, field.Tag, field.Value)) && IsComplete(data, fields)
                ? (data, EmvQrCodeError.None)
                : (null, EmvQrCodeError.Format);
        }

        /// <summary>
        /// CRC-16/CCITT-FALSE of the UTF-8 bytes of a text, as four hexadecimal digits.
        /// </summary>
        public static string Checksum(string text)
        {
            var crc = 0xFFFF;
            foreach (var value in Encoding.UTF8.GetBytes(text))
            {
                crc ^= value << 8;
                for (var bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1;
                }

                crc &= 0xFFFF;
            }

            return crc.ToString("X4", CultureInfo.InvariantCulture);
        }

        private static void Append(StringBuilder payload, string tag, string value)
        {
            payload.Append(tag).Append(value.Length.ToString("D2", CultureInfo.InvariantCulture)).Append(value);
        }

        // Whole amounts are written without decimals, the others with all the decimals of the currency
        private static string FormatAmount(decimal amount, string currencyCode)
        {
            const string Field = nameof(EmvPaymentData.Amount);
            if (amount < 0)
                throw new ArgumentException("The amount cannot be negative.", Field);

            if (amount == 0)
                return string.Empty;

            var decimals = CurrencyDecimals(currencyCode);
            if (!FitsCurrency(amount, currencyCode))
                throw new ArgumentException($"The amount has more than the {decimals} decimals of the currency.", Field);

            var isWhole = decimal.Truncate(amount) == amount;
            var text = amount.ToString(isWhole ? "F0" : "F" + decimals, CultureInfo.InvariantCulture);
            if (text.Length > MaxAmountLength)
                throw new ArgumentException($"The amount exceeds {MaxAmountLength} characters.", Field);

            return text;
        }

        // 11: the code can be paid several times; 12: a new code for each payment
        private static string InitiationMethod(string method, bool hasAmount)
        {
            if (string.IsNullOrEmpty(method))
                return hasAmount ? "12" : "11";

            if (method != "11" && method != "12")
                throw new ArgumentException("The method must be 11 (static) or 12 (dynamic).", nameof(EmvPaymentData.PointOfInitiationMethod));

            return method;
        }

        private static string MerchantAccount(EmvPaymentData data)
        {
            var account = new StringBuilder();
            Append(account, "00", RequirePrintable(data.MerchantGuid, 32, nameof(data.MerchantGuid)));

            if (!string.IsNullOrEmpty(data.MerchantIdentifier))
            {
                // The whole template holds 99 characters, headers included
                var available = MaxFieldLength - account.Length - 4;
                Append(account, "01", RequirePrintable(data.MerchantIdentifier, available, nameof(data.MerchantIdentifier)));
            }

            return account.ToString();
        }

        private static void RequireDigits(string value, int length, string field)
        {
            if (value == null || value.Length != length || !value.All(char.IsAsciiDigit))
                throw new ArgumentException($"{length} digits are expected.", field);
        }

        private static string RequirePrintable(string value, int maxLength, string field)
        {
            if (string.IsNullOrEmpty(value) || !value.All(IsPrintable))
                throw new ArgumentException("Only printable ASCII characters are accepted, and at least one is needed.", field);

            if (value.Length > maxLength)
                throw new ArgumentException($"The value exceeds {maxLength} characters.", field);

            return value;
        }

        // Many readers count bytes where EMVCo counts characters: plain ASCII is read the same way by all of them
        private static string ToPrintableText(string value, int maxLength, string field)
        {
            // string.Normalize throws on an invalid character, without naming the field
            if (value != null && !IsSafeToDisplay(value))
                throw new ArgumentException("The value contains an invalid character.", field);

            var text = new StringBuilder();
            foreach (var c in (value ?? string.Empty).Normalize(NormalizationForm.FormD))
            {
                if (char.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                    continue;

                text.Append(c switch
                {
                    'œ' => "oe", 'Œ' => "OE", 'æ' => "ae", 'Æ' => "AE", 'ß' => "ss",
                    'ø' => "o", 'Ø' => "O", 'ł' => "l", 'Ł' => "L", 'đ' => "d", 'Đ' => "D", 'ı' => "i",
                    '\u2018' or '\u2019' or '\u02BC' => "'",
                    '\u2010' or '\u2011' or '\u2013' or '\u2014' => "-",
                    _ when char.IsWhiteSpace(c) => " ",
                    _ => c.ToString()
                });
            }

            var words = text.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return RequirePrintable(string.Join(' ', words), maxLength, field);
        }

        // The name read from a code is shown to the payer: control characters, line breaks and marks that reverse the
        // direction of the text could make it look like another one. Joiners (U+200C, U+200D) are normal in some languages.
        private static bool IsSafeToDisplay(string text)
        {
            foreach (var rune in text.EnumerateRunes())
            {
                var isDirectionMark = rune.Value is 0x061C or 0x200E or 0x200F or (>= 0x202A and <= 0x202E) or (>= 0x2066 and <= 0x2069);
                var category = Rune.GetUnicodeCategory(rune);
                var isUnsafe = category is UnicodeCategory.Control or UnicodeCategory.LineSeparator
                    or UnicodeCategory.ParagraphSeparator or UnicodeCategory.OtherNotAssigned;

                // An invalid sequence, such as half a character, is enumerated as U+FFFD
                if (isDirectionMark || isUnsafe || rune == Rune.ReplacementChar)
                    return false;
            }

            return true;
        }

        private static bool IsPrintable(char c)
        {
            return c is >= ' ' and <= '~';
        }

        private static EmvQrCodeError ReadFields(string payload, out List<(string Tag, string Value)> fields)
        {
            fields = new List<(string Tag, string Value)>();
            var tags = new HashSet<string>(StringComparer.Ordinal);
            var index = 0;

            while (index < payload.Length)
            {
                var header = payload.AsSpan(index, Math.Min(4, payload.Length - index));
                foreach (var c in header)
                {
                    if (!char.IsAsciiDigit(c))
                        return EmvQrCodeError.Format;
                }

                if (header.Length < 4)
                    return EmvQrCodeError.Truncated;

                var tag = header.Slice(0, 2).ToString();
                var length = (header[2] - '0') * 10 + (header[3] - '0');
                index += 4;

                // An empty field, or the same field twice, makes the payment ambiguous
                if (length == 0 || !tags.Add(tag))
                    return EmvQrCodeError.Format;

                if (index + length > payload.Length)
                    return EmvQrCodeError.Truncated;

                fields.Add((tag, payload.Substring(index, length)));
                index += length;
            }

            return EmvQrCodeError.None;
        }

        private static bool Apply(EmvPaymentData data, string tag, string value)
        {
            switch (tag)
            {
                case "00":
                    data.PayloadFormatIndicator = value;
                    return true;
                case "01":
                    data.PointOfInitiationMethod = value;
                    return value is "11" or "12";
                case "52":
                    data.MerchantCategoryCode = value;
                    return true;
                case "53":
                    data.CurrencyCode = value;
                    return true;
                case "54":
                    data.Amount = ReadAmount(value) ?? 0;
                    return data.Amount > 0;
                case "55":
                    data.TipOrFeeIndicator = value;
                    return value is "01" or "02" or "03";
                case "56":
                    data.FixedFee = ReadAmount(value);
                    return data.FixedFee > 0;
                case "57":
                    data.PercentageFee = value.Length <= 5 ? ReadAmount(value) : null;
                    return data.PercentageFee is > 0 and < 100;
                case "58":
                    data.CountryCode = value;
                    return true;
                case "59":
                    data.MerchantName = value;
                    return true;
                case "60":
                    data.MerchantCity = value;
                    return true;
                case "62":
                    data.AdditionalData = value;
                    return true;
                case "63":
                    data.Crc = value;
                    return true;
                default:
                    return ReadMerchantAccount(data, tag, value);
            }
        }

        // An amount present but equal to zero is refused by the callers: only a missing amount means "payer's choice"
        private static decimal? ReadAmount(string value)
        {
            var isAmount = value.Length <= MaxAmountLength
                && char.IsAsciiDigit(value[0])
                && value.All(c => char.IsAsciiDigit(c) || c == '.')
                && value.Count(c => c == '.') <= 1;
            return isAmount ? decimal.Parse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture) : null;
        }

        // Without a currency or a beneficiary, an amount means nothing: the caller could charge the wrong one
        private static bool IsComplete(EmvPaymentData data, List<(string Tag, string Value)> fields)
        {
            var hasAccount = fields.Exists(field => string.CompareOrdinal(field.Tag, "02") >= 0 && string.CompareOrdinal(field.Tag, "51") <= 0);
            var hasIdentity = data.MerchantCategoryCode.Length == 4 && data.MerchantCategoryCode.All(char.IsAsciiDigit)
                && data.CurrencyCode.Length == 3 && data.CurrencyCode.All(char.IsAsciiDigit)
                && data.CountryCode.Length == 2 && data.CountryCode.All(char.IsAsciiLetterUpper)
                && !string.IsNullOrWhiteSpace(data.MerchantName)
                && !string.IsNullOrWhiteSpace(data.MerchantCity);

            return hasAccount
                && hasIdentity
                && FitsCurrency(data.Amount, data.CurrencyCode)
                && FitsCurrency(data.FixedFee ?? 0, data.CurrencyCode)
                && (data.TipOrFeeIndicator == "02") == (data.FixedFee != null)
                && (data.TipOrFeeIndicator == "03") == (data.PercentageFee != null);
        }

        internal static bool FitsCurrency(decimal amount, string currencyCode)
        {
            return decimal.Round(amount, CurrencyDecimals(currencyCode)) == amount;
        }

        // Tags 26 to 51 hold one account each; the first one is kept. Other tags are not used here and are accepted.
        private static bool ReadMerchantAccount(EmvPaymentData data, string tag, string value)
        {
            var isAccount = string.CompareOrdinal(tag, "26") >= 0 && string.CompareOrdinal(tag, "51") <= 0;
            if (!isAccount || !string.IsNullOrEmpty(data.MerchantGuid))
                return true;

            if (ReadFields(value, out var fields) != EmvQrCodeError.None)
                return false;

            data.MerchantGuid = fields.Find(field => field.Tag == "00").Value ?? string.Empty;
            data.MerchantIdentifier = fields.Find(field => field.Tag == "01").Value ?? string.Empty;
            return true;
        }
    }
}
