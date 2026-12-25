namespace Kalyxo.Tessera.Core.Utilities
{
    /// <summary>
    /// VAT number rules of the 27 EU member states and the United Kingdom.
    /// Each rule receives the number without its country prefix, in upper case and without separators.
    /// A rule checks the published format and, when listed as "key", the check digit of the country.
    /// No network call is made: a number can pass these rules and still not be assigned to a company.
    /// </summary>
    internal static class VatRules
    {
        private const string SpanishIdLetters = "TRWAGMYFPDXBNJZSQVHLCKE";
        private const string SpanishCompanyLetters = "JABCDEFGHI";
        private const string IrishLetters = "WABCDEFGHIJKLMNOPQRSTUV";

        private static readonly Dictionary<string, Func<string, bool>> Rules = new(StringComparer.Ordinal)
        {
            // Format and key
            ["AT"] = IsAustrian,
            ["BE"] = IsBelgian,
            ["DE"] = n => HasDigits(n, 9) && HasIso7064Mod11Mod10Key(n),
            ["DK"] = n => HasDigits(n, 8) && WeightedSum(n, 2, 7, 6, 5, 4, 3, 2, 1) % 11 == 0,
            ["EL"] = IsGreek,
            ["ES"] = IsSpanish,
            ["FI"] = n => HasDigits(n, 8) && WeightedSum(n, 7, 9, 10, 5, 8, 4, 2, 1) % 11 == 0,
            ["FR"] = IsFrench,
            ["GB"] = IsBritish,
            ["HR"] = n => HasDigits(n, 11) && HasIso7064Mod11Mod10Key(n),
            ["HU"] = n => HasDigits(n, 8) && WeightedSum(n, 9, 7, 3, 1, 9, 7, 3, 1) % 10 == 0,
            ["IE"] = IsIrish,
            ["IT"] = n => HasDigits(n, 11) && IsValidLuhn(n),
            ["LU"] = n => HasDigits(n, 8) && Mod(n.Substring(0, 6), 89) == ToInt(n.Substring(6)),
            ["NL"] = IsDutch,
            ["PL"] = n => HasDigits(n, 10) && WeightedSum(n.Substring(0, 9), 6, 5, 7, 2, 3, 4, 5, 6, 7) % 11 == n[9] - '0',
            ["PT"] = IsPortuguese,
            ["SE"] = n => HasDigits(n, 12) && IsValidLuhn(n.Substring(0, 10)),
            ["SK"] = n => HasDigits(n, 10) && Mod(n, 11) == 0,

            // Format only
            ["BG"] = n => HasDigits(n, 9, 10),
            ["CY"] = n => n.Length == 9 && IsAsciiDigits(n.Substring(0, 8)) && char.IsAsciiLetterUpper(n[8]),
            ["CZ"] = n => HasDigits(n, 8, 9, 10),
            ["EE"] = n => HasDigits(n, 9),
            ["LT"] = n => HasDigits(n, 9, 12),
            ["LV"] = n => HasDigits(n, 11),
            ["MT"] = n => HasDigits(n, 8),
            ["RO"] = n => n.Length >= 2 && n.Length <= 10 && IsAsciiDigits(n),
            ["SI"] = n => HasDigits(n, 8),
        };

        /// <summary>
        /// Greece uses the prefix EL for VAT; its ISO code GR is accepted as the same country.
        /// </summary>
        public static string NormalizeCountry(string countryCode)
        {
            return countryCode == "GR" ? "EL" : countryCode;
        }

        /// <summary>
        /// Says whether the rule of a valid number includes its check digits, or its format only.
        /// </summary>
        public static bool HasCheckedKey(string countryCode, string number)
        {
            return countryCode switch
            {
                "AT" or "BE" or "DE" or "DK" or "EL" or "FI" or "HR" or "HU" or "IT" or "LU" or "NL" or "PL" or "PT" or "SE" or "SK" => true,
                "ES" => "KLM".IndexOf(number[0]) < 0,
                "FR" => IsAsciiDigits(number.Substring(0, 2)),
                "GB" => number.Length != 5,
                "IE" => char.IsAsciiDigit(number[1]),
                // Format only, and any country added without being listed here: never claim a check that was not made
                _ => false
            };
        }

        public static bool IsKnownCountry(string countryCode)
        {
            return Rules.ContainsKey(countryCode);
        }

        public static bool IsValid(string countryCode, string number)
        {
            // A number whose digits are all zero satisfies most weighted sums, and is never a real number
            if (!number.Any(c => c >= '1' && c <= '9'))
                return false;

            return Rules.TryGetValue(countryCode, out var rule) && rule(number);
        }

        /// <summary>
        /// Luhn check on a string of ASCII digits.
        /// </summary>
        public static bool IsValidLuhn(string digits)
        {
            var sum = 0;
            var alternate = false;

            for (var i = digits.Length - 1; i >= 0; i--)
            {
                var digit = digits[i] - '0';

                if (alternate)
                {
                    digit *= 2;
                    if (digit > 9)
                        digit -= 9;
                }

                sum += digit;
                alternate = !alternate;
            }

            return sum % 10 == 0;
        }

        // Austria: U + 8 digits; odd positions as they are, even positions doubled and reduced to the sum of their digits
        private static bool IsAustrian(string n)
        {
            if (n.Length != 9 || n[0] != 'U' || !IsAsciiDigits(n.Substring(1)))
                return false;

            var sum = 0;
            for (var i = 0; i < 7; i++)
            {
                var digit = n[i + 1] - '0';
                sum += i % 2 == 0 ? digit : SumOfDigits(digit * 2);
            }

            return (10 - (sum + 4) % 10) % 10 == n[8] - '0';
        }

        // Belgium: 10 digits starting with 0 or 1; the last two are 97 minus the first eight modulo 97
        private static bool IsBelgian(string n)
        {
            return HasDigits(n, 10)
                && (n[0] == '0' || n[0] == '1')
                && 97 - Mod(n.Substring(0, 8), 97) == ToInt(n.Substring(8));
        }

        // Greece: 9 digits; weights 256 down to 2, modulo 11 then modulo 10
        private static bool IsGreek(string n)
        {
            return HasDigits(n, 9)
                && WeightedSum(n.Substring(0, 8), 256, 128, 64, 32, 16, 8, 4, 2) % 11 % 10 == n[8] - '0';
        }

        // Spain: 9 characters; personal numbers (DNI, NIE) or company numbers (CIF)
        private static bool IsSpanish(string n)
        {
            if (n.Length != 9)
                return false;

            // Individuals without a national identity number (K, L, M): format only, the key is not checked
            if ("KLM".IndexOf(n[0]) >= 0)
                return IsAsciiDigits(n.Substring(1, 7)) && char.IsAsciiLetterUpper(n[8]);

            var middle = n.Substring(1, 7);
            if (!IsAsciiDigits(middle))
                return false;

            var first = n[0];
            var last = n[8];

            if (first >= '0' && first <= '9')
                return SpanishIdLetters[Mod(n.Substring(0, 8), 23)] == last;

            var foreigner = "XYZ".IndexOf(first);
            if (foreigner >= 0)
                return SpanishIdLetters[Mod(foreigner + middle, 23)] == last;

            if ("ABCDEFGHJNPQRSUVW".IndexOf(first) < 0)
                return false;

            var sum = 0;
            for (var i = 0; i < 7; i++)
            {
                var digit = middle[i] - '0';
                sum += i % 2 == 0 ? SumOfDigits(digit * 2) : digit;
            }

            var control = (10 - sum % 10) % 10;
            return last == (char)('0' + control) || last == SpanishCompanyLetters[control];
        }

        // France: 2-character key + 9-digit SIREN.
        // Numeric key: (12 + 3 × (SIREN mod 97)) mod 97.
        // A key containing a letter (never I or O) exists for some companies: format only, the key is not checked.
        private static bool IsFrench(string n)
        {
            if (n.Length != 11 || !IsAsciiDigits(n.Substring(2)))
                return false;

            var key = n.Substring(0, 2);
            if (IsAsciiDigits(key))
                return ToInt(key) == (12 + 3 * Mod(n.Substring(2), 97)) % 97;

            return key.All(c => char.IsAsciiDigit(c) || (char.IsAsciiLetterUpper(c) && c != 'I' && c != 'O'));
        }

        // United Kingdom: 9 digits, or 12 digits for a branch (the key covers the first nine).
        // The weighted sum modulo 97 is 0 for the original series and 42 for the series issued since 2010.
        private static bool IsBritish(string n)
        {
            // Government departments (GD001 to GD499) and health authorities (HA500 to HA999): format only.
            // GD000 is refused like every number made only of zeros.
            if (n.Length == 5 && IsAsciiDigits(n.Substring(2)))
            {
                var isLow = n[2] <= '4';
                return (n.StartsWith("GD", StringComparison.Ordinal) && isLow)
                    || (n.StartsWith("HA", StringComparison.Ordinal) && !isLow);
            }

            if (!HasDigits(n, 9, 12))
                return false;

            var remainder = WeightedSum(n.Substring(0, 9), 8, 7, 6, 5, 4, 3, 2, 10, 1) % 97;
            return remainder == 0 || remainder == 42;
        }

        // Ireland: 7 digits + check letter, optionally followed by a second letter that enters the sum
        private static bool IsIrish(string n)
        {
            if (n.Length != 8 && n.Length != 9)
                return false;

            // Old form (digit, letter or + or *, five digits, letter): format only, the key is not checked
            if (n.Length == 8 && char.IsAsciiDigit(n[0]) && (char.IsAsciiLetterUpper(n[1]) || n[1] == '+' || n[1] == '*'))
                return IsAsciiDigits(n.Substring(2, 5)) && char.IsAsciiLetterUpper(n[7]);

            var digits = n.Substring(0, 7);
            if (!IsAsciiDigits(digits))
                return false;

            var sum = WeightedSum(digits, 8, 7, 6, 5, 4, 3, 2);
            if (n.Length == 9)
            {
                var rank = IrishLetters.IndexOf(n[8]);
                if (rank < 0)
                    return false;

                sum += 9 * rank;
            }

            return IrishLetters[sum % 23] == n[7];
        }

        // Netherlands: 9 digits + B + 2 digits. Companies: modulo 11 on the first nine digits.
        // Sole proprietors (numbers issued since 2020): "NL" + number, letters as 10..35, modulo 97 = 1.
        private static bool IsDutch(string n)
        {
            if (n.Length != 12 || n[9] != 'B' || !IsAsciiDigits(n.Substring(0, 9)) || !IsAsciiDigits(n.Substring(10)))
                return false;

            if (WeightedSum(n.Substring(0, 8), 9, 8, 7, 6, 5, 4, 3, 2) % 11 == n[8] - '0')
                return true;

            // N = 23, L = 21, B = 11
            return Mod("2321" + n.Substring(0, 9) + "11" + n.Substring(10), 97) == 1;
        }

        // Portugal: 9 digits; weights 9 down to 2, 11 minus the sum modulo 11, 10 and 11 count as 0
        private static bool IsPortuguese(string n)
        {
            if (!HasDigits(n, 9))
                return false;

            var control = 11 - WeightedSum(n.Substring(0, 8), 9, 8, 7, 6, 5, 4, 3, 2) % 11;
            if (control >= 10)
                control = 0;

            return control == n[8] - '0';
        }

        // ISO 7064 MOD 11,10 over all digits but the last, which is the key (Germany, Croatia)
        private static bool HasIso7064Mod11Mod10Key(string digits)
        {
            var product = 10;
            for (var i = 0; i < digits.Length - 1; i++)
            {
                var sum = (digits[i] - '0' + product) % 10;
                if (sum == 0)
                    sum = 10;

                product = 2 * sum % 11;
            }

            return (11 - product) % 10 == digits[digits.Length - 1] - '0';
        }

        private static bool HasDigits(string value, params int[] allowedLengths)
        {
            return allowedLengths.Contains(value.Length) && IsAsciiDigits(value);
        }

        // char.IsDigit also accepts non-ASCII digits, which the arithmetic below would misread
        private static bool IsAsciiDigits(string value)
        {
            return value.Length > 0 && value.All(char.IsAsciiDigit);
        }

        private static int WeightedSum(string digits, params int[] weights)
        {
            var sum = 0;
            for (var i = 0; i < weights.Length; i++)
            {
                sum += (digits[i] - '0') * weights[i];
            }

            return sum;
        }

        private static int SumOfDigits(int value)
        {
            return value / 10 + value % 10;
        }

        // Remainder of a number written as a string of ASCII digits, of any length
        private static int Mod(string digits, int divisor)
        {
            var remainder = 0;
            foreach (var c in digits)
            {
                remainder = (remainder * 10 + (c - '0')) % divisor;
            }

            return remainder;
        }

        private static int ToInt(string digits)
        {
            var value = 0;
            foreach (var c in digits)
            {
                value = value * 10 + (c - '0');
            }

            return value;
        }
    }
}
