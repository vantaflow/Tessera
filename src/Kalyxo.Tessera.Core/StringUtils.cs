using System.Text;
using System.Text.RegularExpressions;

namespace Kalyxo.Tessera.Core.Utilities
{
    /// <summary>
    /// Text cleaning, masking, formatting, encoding and case conversion helpers.
    /// </summary>
    public static class StringUtils
    {
        private static readonly Regex PhoneRegex = new Regex(@"[^\d+]", RegexOptions.Compiled);
        private static readonly Regex NumberRegex = new Regex(@"[^\d.,-]", RegexOptions.Compiled);
        private static readonly Regex WhitespaceRegex = new Regex(@"\s+", RegexOptions.Compiled);
        private static readonly Regex EmailRegex = new Regex(@"^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$", RegexOptions.Compiled);

        /// <summary>
        /// Removes all white space, including tabs and line breaks.
        /// </summary>
        /// <returns>The result, or an empty string for a blank input.</returns>
        public static string RemoveWhitespace(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            return WhitespaceRegex.Replace(input.Trim(), "");
        }

        /// <summary>
        /// Trims the text and replaces each run of white space with the replacement.
        /// </summary>
        /// <returns>The result, or an empty string for a blank input.</returns>
        public static string NormalizeWhitespace(string input, string replacement = " ")
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            return WhitespaceRegex.Replace(input.Trim(), replacement);
        }

        /// <summary>
        /// Keeps only ASCII letters and digits; accented and non-Latin letters are removed.
        /// </summary>
        /// <param name="input">Text to filter.</param>
        /// <param name="keepSpaces">Whether to also keep white space.</param>
        /// <returns>The result, or an empty string for a blank input.</returns>
        public static string RemoveSpecialCharacters(string input, bool keepSpaces = false)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            var pattern = keepSpaces ? @"[^a-zA-Z0-9\s]" : @"[^a-zA-Z0-9]";
            return Regex.Replace(input, pattern, "");
        }

        /// <summary>
        /// Removes accents and other non-spacing marks. Letters without a decomposition, such as "ø", are unchanged.
        /// </summary>
        /// <returns>The result, or an empty string for a blank input.</returns>
        public static string RemoveDiacritics(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            var normalizedString = input.Normalize(NormalizationForm.FormD);
            var stringBuilder = new StringBuilder();

            foreach (var c in normalizedString)
            {
                var unicodeCategory = System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c);
                if (unicodeCategory != System.Globalization.UnicodeCategory.NonSpacingMark)
                {
                    stringBuilder.Append(c);
                }
            }

            return stringBuilder.ToString().Normalize(NormalizationForm.FormC);
        }

        /// <summary>
        /// Keeps only the digits, including non-ASCII decimal digits.
        /// </summary>
        /// <returns>The digits, or an empty string for a blank input.</returns>
        public static string ExtractNumbers(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            return new string(input.Where(char.IsDigit).ToArray());
        }

        /// <summary>
        /// Keeps only the letters of any alphabet.
        /// </summary>
        /// <returns>The letters, or an empty string for a blank input.</returns>
        public static string ExtractLetters(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            return new string(input.Where(char.IsLetter).ToArray());
        }

        /// <summary>
        /// Keeps only the letters and digits of any alphabet.
        /// </summary>
        /// <returns>The result, or an empty string for a blank input.</returns>
        public static string ExtractAlphanumeric(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            return new string(input.Where(char.IsLetterOrDigit).ToArray());
        }

        /// <summary>
        /// Removes every character other than digits and "+".
        /// </summary>
        /// <returns>The result, or an empty string for a blank input.</returns>
        public static string CleanPhoneNumber(string phoneNumber)
        {
            if (string.IsNullOrWhiteSpace(phoneNumber))
                return string.Empty;

            return PhoneRegex.Replace(phoneNumber.Trim(), "");
        }

        /// <summary>
        /// Cleans the number and places its characters, "+" included, on the "#" positions of the layout. Characters
        /// beyond the number of "#" are dropped; separators remain when the number is shorter.
        /// </summary>
        /// <param name="phoneNumber">Number to format.</param>
        /// <param name="format">Layout where "#" stands for one character of the number.</param>
        /// <returns>The formatted text, or an empty string if nothing remains after cleaning.</returns>
        public static string FormatPhoneNumber(string phoneNumber, string format = "### ### ### ##")
        {
            var cleanNumber = CleanPhoneNumber(phoneNumber);
            if (string.IsNullOrWhiteSpace(cleanNumber))
                return string.Empty;

            var digits = cleanNumber.ToCharArray();
            var result = new StringBuilder();
            var digitIndex = 0;

            foreach (var c in format)
            {
                if (c == '#')
                {
                    if (digitIndex < digits.Length)
                    {
                        result.Append(digits[digitIndex]);
                        digitIndex++;
                    }
                }
                else
                {
                    result.Append(c);
                }
            }

            return result.ToString();
        }

        /// <summary>
        /// Keeps the first characters and masks the rest.
        /// </summary>
        /// <param name="input">Text to mask.</param>
        /// <param name="visibleChars">Number of characters left visible at the start; must not be negative.</param>
        /// <param name="maskChar">Masking character.</param>
        /// <returns>The masked text, fully masked when not longer than visibleChars; a blank input is returned unchanged.</returns>
        public static string MaskString(string input, int visibleChars = 4, char maskChar = '*')
        {
            if (string.IsNullOrWhiteSpace(input))
                return input;

            if (input.Length <= visibleChars)
                return new string(maskChar, input.Length);

            var visible = input.Substring(0, visibleChars);
            var masked = new string(maskChar, input.Length - visibleChars);
            return visible + masked;
        }

        /// <summary>
        /// Masks the middle of a text, keeping characters at the start and at the end.
        /// </summary>
        /// <param name="input">Text to mask.</param>
        /// <param name="startVisible">Characters left visible at the start; must not be negative.</param>
        /// <param name="endVisible">Characters left visible at the end; must not be negative.</param>
        /// <param name="maskChar">Masking character.</param>
        /// <returns>The masked text, fully masked when not longer than both visible parts; a blank input is returned unchanged.</returns>
        public static string MaskStringMiddle(string input, int startVisible = 2, int endVisible = 2, char maskChar = '*')
        {
            if (string.IsNullOrWhiteSpace(input))
                return input;

            if (input.Length <= startVisible + endVisible)
                return new string(maskChar, input.Length);

            var start = input.Substring(0, startVisible);
            var end = input.Substring(input.Length - endVisible);
            var middle = new string(maskChar, input.Length - startVisible - endVisible);

            return start + middle + end;
        }

        /// <summary>
        /// Upper-cases the first character and lower-cases all the others, using the current culture.
        /// </summary>
        /// <returns>The result; a blank input is returned unchanged.</returns>
        public static string CapitalizeFirstLetter(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return input;

            return char.ToUpper(input[0]) + input.Substring(1).ToLower();
        }

        /// <summary>
        /// Lower-cases the text and upper-cases the first character of each space-separated word, using the current
        /// culture. Repeated, leading and trailing spaces are removed.
        /// </summary>
        /// <returns>The result; a blank input is returned unchanged.</returns>
        public static string CapitalizeWords(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return input;

            var words = input.ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i++)
            {
                if (words[i].Length > 0)
                {
                    words[i] = char.ToUpper(words[i][0]) + words[i].Substring(1);
                }
            }

            return string.Join(" ", words);
        }

        /// <summary>
        /// Lower-cases the text, then applies the en-US title casing.
        /// </summary>
        /// <returns>The result; a blank input is returned unchanged.</returns>
        public static string ToTitleCase(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return input;

            var textInfo = new System.Globalization.CultureInfo("en-US", false).TextInfo;
            return textInfo.ToTitleCase(input.ToLower());
        }

        /// <summary>
        /// Reverses the order of the UTF-16 characters; surrogate pairs and combining marks are not preserved.
        /// </summary>
        /// <returns>The reversed text; a blank input is returned unchanged.</returns>
        public static string ReverseString(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return input;

            return new string(input.Reverse().ToArray());
        }

        /// <summary>
        /// Tells whether the text reads the same both ways, considering only ASCII letters and digits and ignoring
        /// case. Accented letters are skipped, and a non-blank text without any ASCII letter or digit returns true.
        /// </summary>
        /// <returns>False for a blank input.</returns>
        public static bool IsPalindrome(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return false;

            var cleaned = RemoveSpecialCharacters(input).ToLower();
            var reversed = ReverseString(cleaned);
            return cleaned == reversed;
        }

        /// <summary>
        /// Shortens a text so that, suffix included, it is maxLength characters long. When truncation is needed,
        /// maxLength must be at least the suffix length.
        /// </summary>
        /// <param name="input">Text to shorten.</param>
        /// <param name="maxLength">Maximum length of the result.</param>
        /// <param name="suffix">Text appended to a shortened result.</param>
        /// <returns>The result; short or blank inputs are returned unchanged.</returns>
        public static string Truncate(string input, int maxLength, string suffix = "...")
        {
            if (string.IsNullOrWhiteSpace(input) || input.Length <= maxLength)
                return input;

            return input.Substring(0, maxLength - suffix.Length) + suffix;
        }

        /// <summary>
        /// Keeps the first space-separated words and appends the suffix.
        /// </summary>
        /// <param name="input">Text to shorten.</param>
        /// <param name="maxWords">Number of words kept.</param>
        /// <param name="suffix">Text appended to a shortened result.</param>
        /// <returns>The result; the input unchanged if it is blank or has no more words than maxWords.</returns>
        public static string TruncateWords(string input, int maxWords, string suffix = "...")
        {
            if (string.IsNullOrWhiteSpace(input))
                return input;

            var words = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length <= maxWords)
                return input;

            return string.Join(" ", words.Take(maxWords)) + suffix;
        }

        /// <summary>
        /// Pads the start of a text up to the total length, with "0" by default. The input must not be null.
        /// </summary>
        public static string PadLeft(string input, int totalLength, char paddingChar = '0')
        {
            return input.PadLeft(totalLength, paddingChar);
        }

        /// <summary>
        /// Pads the end of a text up to the total length, with "0" by default. The input must not be null.
        /// </summary>
        public static string PadRight(string input, int totalLength, char paddingChar = '0')
        {
            return input.PadRight(totalLength, paddingChar);
        }

        /// <summary>
        /// Returns the first characters of a text. The length must not be negative.
        /// </summary>
        /// <returns>The result; the input unchanged if it is blank or not longer than the length.</returns>
        public static string Left(string input, int length)
        {
            if (string.IsNullOrWhiteSpace(input) || length >= input.Length)
                return input;

            return input.Substring(0, length);
        }

        /// <summary>
        /// Returns the last characters of a text. The length must not be negative.
        /// </summary>
        /// <returns>The result; the input unchanged if it is blank or not longer than the length.</returns>
        public static string Right(string input, int length)
        {
            if (string.IsNullOrWhiteSpace(input) || length >= input.Length)
                return input;

            return input.Substring(input.Length - length);
        }

        /// <summary>
        /// Returns part of a text, limiting the start index and length to the end of the text.
        /// </summary>
        /// <param name="input">Source text.</param>
        /// <param name="startIndex">Zero-based start; a negative value is treated as 0.</param>
        /// <param name="length">Number of characters; must not be negative.</param>
        /// <returns>The substring, or an empty string if the input is blank or the start is past the end.</returns>
        public static string Mid(string input, int startIndex, int length)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            if (startIndex < 0)
                startIndex = 0;

            if (startIndex >= input.Length)
                return string.Empty;

            if (startIndex + length > input.Length)
                length = input.Length - startIndex;

            return input.Substring(startIndex, length);
        }

        /// <summary>
        /// Inserts a text at a position, limited to the bounds of the input.
        /// </summary>
        /// <param name="input">Source text; if blank, it is discarded and only insertText is returned.</param>
        /// <param name="index">Zero-based position.</param>
        /// <param name="insertText">Text to insert.</param>
        public static string InsertAt(string input, int index, string insertText)
        {
            if (string.IsNullOrWhiteSpace(input))
                return insertText ?? string.Empty;

            if (index < 0)
                index = 0;

            if (index > input.Length)
                index = input.Length;

            return input.Insert(index, insertText);
        }

        /// <summary>
        /// Removes characters from a text, stopping at its end.
        /// </summary>
        /// <param name="input">Source text.</param>
        /// <param name="startIndex">Zero-based start.</param>
        /// <param name="length">Number of characters; must not be negative.</param>
        /// <returns>The result; the input unchanged if it is blank or the start is out of range.</returns>
        public static string RemoveAt(string input, int startIndex, int length)
        {
            if (string.IsNullOrWhiteSpace(input) || startIndex < 0 || startIndex >= input.Length)
                return input;

            if (startIndex + length > input.Length)
                length = input.Length - startIndex;

            return input.Remove(startIndex, length);
        }

        /// <summary>
        /// Replaces the first occurrence of a value, ignoring case.
        /// </summary>
        /// <param name="input">Source text.</param>
        /// <param name="oldValue">Value searched; a blank value, even made of spaces, replaces nothing.</param>
        /// <param name="newValue">Replacement; must not be null.</param>
        public static string ReplaceFirst(string input, string oldValue, string newValue)
        {
            if (string.IsNullOrWhiteSpace(input) || string.IsNullOrWhiteSpace(oldValue))
                return input;

            var index = input.IndexOf(oldValue, StringComparison.OrdinalIgnoreCase);
            if (index == -1)
                return input;

            return input.Remove(index, oldValue.Length).Insert(index, newValue);
        }

        /// <summary>
        /// Replaces the last occurrence of a value, ignoring case.
        /// </summary>
        /// <param name="input">Source text.</param>
        /// <param name="oldValue">Value searched; a blank value, even made of spaces, replaces nothing.</param>
        /// <param name="newValue">Replacement; must not be null.</param>
        public static string ReplaceLast(string input, string oldValue, string newValue)
        {
            if (string.IsNullOrWhiteSpace(input) || string.IsNullOrWhiteSpace(oldValue))
                return input;

            var index = input.LastIndexOf(oldValue, StringComparison.OrdinalIgnoreCase);
            if (index == -1)
                return input;

            return input.Remove(index, oldValue.Length).Insert(index, newValue);
        }

        /// <summary>
        /// Counts non-overlapping occurrences of a substring, using ordinal comparison.
        /// </summary>
        /// <param name="input">Text searched.</param>
        /// <param name="substring">Value counted.</param>
        /// <param name="ignoreCase">Whether case is ignored.</param>
        /// <returns>The count; 0 if either text is blank, so white space cannot be counted.</returns>
        public static int CountOccurrences(string input, string substring, bool ignoreCase = true)
        {
            if (string.IsNullOrWhiteSpace(input) || string.IsNullOrWhiteSpace(substring))
                return 0;

            var comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var count = 0;
            var index = 0;

            while ((index = input.IndexOf(substring, index, comparison)) != -1)
            {
                count++;
                index += substring.Length;
            }

            return count;
        }

        /// <summary>
        /// Tells whether the text contains all the values, ignoring case.
        /// </summary>
        /// <returns>False also when the input is blank, no value is given or one value is blank.</returns>
        public static bool ContainsAll(string input, params string[] substrings)
        {
            if (string.IsNullOrWhiteSpace(input) || substrings == null || substrings.Length == 0)
                return false;

            return substrings.All(substring => !string.IsNullOrWhiteSpace(substring) && input.Contains(substring, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Tells whether the text contains at least one of the values, ignoring case. Blank values are ignored.
        /// </summary>
        public static bool ContainsAny(string input, params string[] substrings)
        {
            if (string.IsNullOrWhiteSpace(input) || substrings == null || substrings.Length == 0)
                return false;

            return substrings.Any(substring => !string.IsNullOrWhiteSpace(substring) && input.Contains(substring, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Joins the values with the separator, skipping null and blank ones.
        /// </summary>
        public static string JoinStrings(string separator, params string[] values)
        {
            return string.Join(separator, values.Where(v => !string.IsNullOrWhiteSpace(v)));
        }

        /// <summary>
        /// Splits a text on a separator string; empty entries are removed by default.
        /// </summary>
        /// <returns>The parts, or an empty array for a blank input.</returns>
        public static string[] SplitString(string input, string separator, StringSplitOptions options = StringSplitOptions.RemoveEmptyEntries)
        {
            if (string.IsNullOrWhiteSpace(input))
                return Array.Empty<string>();

            return input.Split(new[] { separator }, options);
        }

        /// <summary>
        /// Generates a random string from ASCII digits, letters and symbols using a cryptographic random number
        /// generator. A character type that is included is not guaranteed to appear.
        /// </summary>
        /// <param name="length">Number of characters; must not be negative.</param>
        /// <param name="includeNumbers">Whether digits can be used.</param>
        /// <param name="includeLetters">Whether upper and lower case letters can be used.</param>
        /// <param name="includeSymbols">Whether symbols can be used.</param>
        /// <returns>The string. Excluding all three types throws an ArgumentException.</returns>
        public static string GenerateRandomString(int length, bool includeNumbers = true, bool includeLetters = true, bool includeSymbols = false)
        {
            const string numbers = "0123456789";
            const string letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
            const string symbols = "!@#$%^&*()_+-=[]{}|;:,.<>?";

            var characters = string.Empty;
            if (includeNumbers) characters += numbers;
            if (includeLetters) characters += letters;
            if (includeSymbols) characters += symbols;

            if (string.IsNullOrWhiteSpace(characters))
                throw new ArgumentException("At least one character type must be included");

            var result = new char[length];

            for (int i = 0; i < length; i++)
            {
                // Unpredictable source: these strings may end up used as codes or temporary passwords
                result[i] = characters[System.Security.Cryptography.RandomNumberGenerator.GetInt32(characters.Length)];
            }

            return new string(result);
        }

        /// <summary>
        /// Generates a random string of letters and digits with <see cref="GenerateRandomString"/>.
        /// </summary>
        public static string GenerateRandomAlphaNumeric(int length)
        {
            return GenerateRandomString(length, true, true, false);
        }

        /// <summary>
        /// Generates a random string of digits with <see cref="GenerateRandomString"/>; it can start with 0.
        /// </summary>
        public static string GenerateRandomNumeric(int length)
        {
            return GenerateRandomString(length, true, false, false);
        }

        /// <summary>
        /// Generates a random string of ASCII letters with <see cref="GenerateRandomString"/>.
        /// </summary>
        public static string GenerateRandomLetters(int length)
        {
            return GenerateRandomString(length, false, true, false);
        }

        /// <summary>
        /// Encodes the UTF-8 bytes of a text in Base64.
        /// </summary>
        /// <returns>The encoded text, or an empty string for a blank input, including one made only of white space.</returns>
        public static string ToBase64(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            var bytes = Encoding.UTF8.GetBytes(input);
            return Convert.ToBase64String(bytes);
        }

        /// <summary>
        /// Decodes Base64 data as UTF-8 text. Invalid Base64 throws a FormatException.
        /// </summary>
        /// <returns>The decoded text, or an empty string for a blank input.</returns>
        public static string FromBase64(string base64String)
        {
            if (string.IsNullOrWhiteSpace(base64String))
                return string.Empty;

            var bytes = Convert.FromBase64String(base64String);
            return Encoding.UTF8.GetString(bytes);
        }

        /// <summary>
        /// Percent-encodes a text with Uri.EscapeDataString.
        /// </summary>
        /// <returns>The result, or an empty string for a blank input.</returns>
        public static string UrlEncode(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            return Uri.EscapeDataString(input);
        }

        /// <summary>
        /// Decodes percent escapes with Uri.UnescapeDataString; "+" is not turned into a space.
        /// </summary>
        /// <returns>The result, or an empty string for a blank input.</returns>
        public static string UrlDecode(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            return Uri.UnescapeDataString(input);
        }

        /// <summary>
        /// Encodes a text for HTML.
        /// </summary>
        /// <returns>The result, or an empty string for a blank input.</returns>
        public static string HtmlEncode(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            return System.Web.HttpUtility.HtmlEncode(input);
        }

        /// <summary>
        /// Decodes HTML character references.
        /// </summary>
        /// <returns>The result, or an empty string for a blank input.</returns>
        public static string HtmlDecode(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            return System.Web.HttpUtility.HtmlDecode(input);
        }

        /// <summary>
        /// Replaces control characters and a fixed list of forbidden file name characters, whatever the operating
        /// system. A name made only of dots and spaces is replaced entirely.
        /// </summary>
        /// <param name="input">Proposed file name.</param>
        /// <param name="replacement">Only its first character is used; must not be empty.</param>
        /// <returns>The result, or an empty string for a blank input.</returns>
        public static string SanitizeForFileName(string input, string replacement = "_")
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            // Same fixed list as FileUtils.SanitizeFileName: the result does not depend on the operating system
            return FileUtils.ReplaceForbiddenFileNameChars(input, replacement[0], keepPathSeparators: false);
        }

        /// <summary>
        /// Like <see cref="SanitizeForFileName"/> but keeps "/", "\" and a drive letter colon. It does not confine
        /// the path: "../" segments are kept.
        /// </summary>
        /// <param name="input">Proposed path.</param>
        /// <param name="replacement">Only its first character is used; must not be empty.</param>
        /// <returns>The result, or an empty string for a blank input.</returns>
        public static string SanitizeForPath(string input, string replacement = "_")
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            // Same fixed list as FileUtils.SanitizeFileName: the result does not depend on the operating system
            return FileUtils.ReplaceForbiddenFileNameChars(input, replacement[0], keepPathSeparators: true);
        }

        /// <summary>
        /// Keeps only the digits of a number and groups them. Letters are removed, so this does not preserve an
        /// IBAN.
        /// </summary>
        /// <param name="accountNumber">Number to format.</param>
        /// <param name="groupSize">Digits per group; must be greater than 0 (0 makes the method loop until memory runs out).</param>
        /// <param name="separator">Text between groups.</param>
        /// <returns>The grouped digits, or an empty string for a blank input.</returns>
        public static string FormatAccountNumber(string accountNumber, int groupSize = 4, string separator = " ")
        {
            if (string.IsNullOrWhiteSpace(accountNumber))
                return string.Empty;

            var cleanNumber = ExtractNumbers(accountNumber);
            var groups = new List<string>();

            for (int i = 0; i < cleanNumber.Length; i += groupSize)
            {
                var group = cleanNumber.Substring(i, Math.Min(groupSize, cleanNumber.Length - i));
                groups.Add(group);
            }

            return string.Join(separator, groups);
        }

        /// <summary>
        /// Groups the digits of a card number with <see cref="FormatAccountNumber"/>; nothing is masked or
        /// validated.
        /// </summary>
        /// <param name="cardNumber">Number to format.</param>
        /// <param name="groupSize">Digits per group; must be greater than 0.</param>
        /// <param name="separator">Text between groups.</param>
        public static string FormatCardNumber(string cardNumber, int groupSize = 4, string separator = " ")
        {
            return FormatAccountNumber(cardNumber, groupSize, separator);
        }

        /// <summary>
        /// Formats an amount with two decimals in the fr-FR style, optionally followed by the currency text. No
        /// conversion is applied.
        /// </summary>
        /// <param name="amount">Amount to format.</param>
        /// <param name="currency">Text appended after a space.</param>
        /// <param name="showCurrency">Whether to append the currency.</param>
        public static string FormatAmountForDisplay(decimal amount, string currency = "XOF", bool showCurrency = true)
        {
            var formattedAmount = amount.ToString("N2", new System.Globalization.CultureInfo("fr-FR"));
            return showCurrency ? $"{formattedAmount} {currency}" : formattedAmount;
        }

        /// <summary>
        /// Returns the first standalone group of three upper-case ASCII letters. It is not checked against a list of
        /// currencies.
        /// </summary>
        /// <returns>The group, or an empty string if there is none.</returns>
        public static string ExtractCurrencyCode(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            var match = Regex.Match(input, @"\b[A-Z]{3}\b");
            return match.Success ? match.Value : string.Empty;
        }

        /// <summary>
        /// Checks the text against a simple email pattern. It is not a full address validation, and a single
        /// trailing line feed is accepted.
        /// </summary>
        public static bool IsValidEmail(string email)
        {
            return !string.IsNullOrWhiteSpace(email) && EmailRegex.IsMatch(email);
        }

        /// <summary>
        /// Returns the input when the whole text matches the email pattern. It does not find an address inside a
        /// longer text.
        /// </summary>
        /// <returns>The address, or an empty string.</returns>
        public static string ExtractEmail(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            var match = EmailRegex.Match(input);
            return match.Success ? match.Value : string.Empty;
        }

        /// <summary>
        /// Returns at most one address, when the whole text matches the email pattern. It does not find addresses
        /// inside a longer text.
        /// </summary>
        /// <returns>An array with the address, or an empty array.</returns>
        public static string[] ExtractEmails(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return Array.Empty<string>();

            var matches = EmailRegex.Matches(input);
            return matches.Cast<Match>().Select(m => m.Value).ToArray();
        }

        /// <summary>
        /// Removes every sequence going from "&lt;" to the next "&gt;". It does not decode entities and is not a
        /// protection against HTML injection.
        /// </summary>
        /// <returns>The result, or an empty string for a blank input.</returns>
        public static string RemoveHtmlTags(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            return Regex.Replace(input, @"<[^>]*>", "");
        }

        /// <summary>
        /// Removes control characters that are not white space; other invisible characters are kept.
        /// </summary>
        /// <returns>The result, or an empty string for a blank input.</returns>
        public static string StripNonPrintableCharacters(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            return new string(input.Where(c => char.IsControl(c) == false || char.IsWhiteSpace(c)).ToArray());
        }

        /// <summary>
        /// Splits the text on the separator, lower-cases the first word and capitalizes the following ones.
        /// </summary>
        /// <returns>The joined words, or an empty string for a blank input.</returns>
        public static string ConvertToCamelCase(string input, string separator = " ")
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            var words = input.Split(separator, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
                return string.Empty;

            var result = words[0].ToLower();
            for (int i = 1; i < words.Length; i++)
            {
                result += CapitalizeFirstLetter(words[i]);
            }

            return result;
        }

        /// <summary>
        /// Splits the text on the separator and capitalizes each word, lower-casing its other letters.
        /// </summary>
        /// <returns>The joined words, or an empty string for a blank input.</returns>
        public static string ConvertToPascalCase(string input, string separator = " ")
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            var words = input.Split(separator, StringSplitOptions.RemoveEmptyEntries);
            return string.Join("", words.Select(CapitalizeFirstLetter));
        }

        /// <summary>
        /// Lower-cases upper-case letters and inserts "_" before one that follows a character that is not upper
        /// case. Spaces and punctuation are kept, and an acronym followed by a word is not split.
        /// </summary>
        /// <returns>The result, or an empty string for a blank input.</returns>
        public static string ConvertToSnakeCase(string input)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            var result = new StringBuilder();
            for (int i = 0; i < input.Length; i++)
            {
                var c = input[i];
                if (char.IsUpper(c))
                {
                    if (i > 0 && !char.IsUpper(input[i - 1]))
                        result.Append('_');
                    result.Append(char.ToLower(c));
                }
                else
                {
                    result.Append(c);
                }
            }

            return result.ToString();
        }

        /// <summary>
        /// Applies <see cref="ConvertToSnakeCase"/> and replaces every "_", including existing ones, with "-".
        /// </summary>
        public static string ConvertToKebabCase(string input)
        {
            return ConvertToSnakeCase(input).Replace('_', '-');
        }
    }
}
