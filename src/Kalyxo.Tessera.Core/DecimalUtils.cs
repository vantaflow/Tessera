using System.Globalization;

namespace Kalyxo.Tessera.Core.Utilities
{
    /// <summary>
    /// Amount split into net, VAT and gross; net + VAT equals gross.
    /// </summary>
    /// <param name="Net">Amount without VAT.</param>
    /// <param name="Vat">VAT.</param>
    /// <param name="Gross">Amount including VAT.</param>
    public readonly record struct VatBreakdown(decimal Net, decimal Vat, decimal Gross);

    /// <summary>
    /// Rounding, formatting, parsing and calculation helpers for decimal values.
    /// </summary>
    public static class DecimalUtils
    {
        private static readonly CultureInfo FrenchCulture = new CultureInfo("fr-FR");
        private static readonly CultureInfo EnglishCulture = new CultureInfo("en-US");
        private static readonly CultureInfo InvariantCulture = CultureInfo.InvariantCulture;

        /// <summary>
        /// Rounds to the given number of decimals (0 to 28), midpoints away from zero.
        /// </summary>
        public static decimal RoundToDecimalPlaces(decimal value, int decimalPlaces)
        {
            return Math.Round(value, decimalPlaces, MidpointRounding.AwayFromZero);
        }

        /// <summary>
        /// Rounds to two decimals, midpoints away from zero.
        /// </summary>
        public static decimal RoundToTwoDecimals(decimal value)
        {
            return RoundToDecimalPlaces(value, 2);
        }

        /// <summary>
        /// Rounds to three decimals, midpoints away from zero.
        /// </summary>
        public static decimal RoundToThreeDecimals(decimal value)
        {
            return RoundToDecimalPlaces(value, 3);
        }

        /// <summary>
        /// Cuts the value toward zero at the given number of decimals. The value multiplied by 10 to that power must
        /// fit in a decimal.
        /// </summary>
        public static decimal TruncateToDecimalPlaces(decimal value, int decimalPlaces)
        {
            var factor = (decimal)Math.Pow(10, decimalPlaces);
            return Math.Truncate(value * factor) / factor;
        }

        /// <summary>
        /// Cuts the value toward zero at two decimals.
        /// </summary>
        public static decimal TruncateToTwoDecimals(decimal value)
        {
            return TruncateToDecimalPlaces(value, 2);
        }

        /// <summary>
        /// Cuts the value toward zero at three decimals.
        /// </summary>
        public static decimal TruncateToThreeDecimals(decimal value)
        {
            return TruncateToDecimalPlaces(value, 3);
        }

        /// <summary>
        /// Rounds toward negative infinity at the given number of decimals.
        /// </summary>
        public static decimal FloorToDecimalPlaces(decimal value, int decimalPlaces)
        {
            var factor = (decimal)Math.Pow(10, decimalPlaces);
            return Math.Floor(value * factor) / factor;
        }

        /// <summary>
        /// Rounds toward positive infinity at the given number of decimals.
        /// </summary>
        public static decimal CeilingToDecimalPlaces(decimal value, int decimalPlaces)
        {
            var factor = (decimal)Math.Pow(10, decimalPlaces);
            return Math.Ceiling(value * factor) / factor;
        }

        /// <summary>
        /// Formats with two decimals and the group separators of the culture.
        /// </summary>
        /// <param name="value">Value to format.</param>
        /// <param name="culture">Culture name; "fr", "en" and "invariant" are also accepted.</param>
        public static string FormatWithTwoDecimals(decimal value, string culture = "fr-FR")
        {
            var cultureInfo = GetCultureInfo(culture);
            return value.ToString("N2", cultureInfo);
        }

        /// <summary>
        /// Formats with three decimals and the group separators of the culture.
        /// </summary>
        /// <param name="value">Value to format.</param>
        /// <param name="culture">Culture name; "fr", "en" and "invariant" are also accepted.</param>
        public static string FormatWithThreeDecimals(decimal value, string culture = "fr-FR")
        {
            var cultureInfo = GetCultureInfo(culture);
            return value.ToString("N3", cultureInfo);
        }

        /// <summary>
        /// Formats with the given number of decimals and the group separators of the culture.
        /// </summary>
        /// <param name="value">Value to format.</param>
        /// <param name="decimalPlaces">Number of decimals shown.</param>
        /// <param name="culture">Culture name; "fr", "en" and "invariant" are also accepted.</param>
        public static string FormatWithDecimals(decimal value, int decimalPlaces, string culture = "fr-FR")
        {
            var cultureInfo = GetCultureInfo(culture);
            var format = $"N{decimalPlaces}";
            return value.ToString(format, cultureInfo);
        }

        /// <summary>
        /// Formats with the currency pattern of the culture, replacing the culture's symbol with the given code
        /// followed by a space. No conversion is applied and the decimals are those of the culture, not of the
        /// currency.
        /// </summary>
        /// <param name="value">Amount to format.</param>
        /// <param name="currencyCode">Text written in place of the symbol.</param>
        /// <param name="culture">Culture name; "fr", "en" and "invariant" are also accepted.</param>
        /// <returns>The formatted text; when the culture puts the symbol after the number, as fr-FR does, it ends with a space.</returns>
        public static string FormatCurrency(decimal value, string currencyCode = "XOF", string culture = "fr-FR")
        {
            var cultureInfo = GetCultureInfo(culture);
            return value.ToString("C", cultureInfo).Replace(cultureInfo.NumberFormat.CurrencySymbol, $"{currencyCode} ");
        }

        /// <summary>
        /// Same as <see cref="FormatCurrency"/> with a chosen number of decimals. The value 2 uses the culture's
        /// default number of currency decimals, which is not 2 in every culture.
        /// </summary>
        /// <param name="value">Amount to format.</param>
        /// <param name="currencyCode">Text written in place of the symbol, followed by a space.</param>
        /// <param name="decimalPlaces">Number of decimals shown.</param>
        /// <param name="culture">Culture name; "fr", "en" and "invariant" are also accepted.</param>
        public static string FormatCurrencyWithDecimals(decimal value, string currencyCode = "XOF", int decimalPlaces = 2, string culture = "fr-FR")
        {
            var cultureInfo = GetCultureInfo(culture);
            var format = decimalPlaces == 2 ? "C" : $"C{decimalPlaces}";
            return value.ToString(format, cultureInfo).Replace(cultureInfo.NumberFormat.CurrencySymbol, $"{currencyCode} ");
        }

        /// <summary>
        /// Parses a number written for the given culture. Group separators are accepted, so with "en-US" the text
        /// "1,5" is read as 15.
        /// </summary>
        /// <param name="value">Text to parse.</param>
        /// <param name="culture">Culture name; "fr", "en" and "invariant" are also accepted.</param>
        /// <returns>The parsed value, or 0 if the text is blank. Invalid text throws a FormatException.</returns>
        public static decimal ParseDecimal(string value, string culture = "fr-FR")
        {
            if (string.IsNullOrWhiteSpace(value))
                return 0m;

            var cultureInfo = GetCultureInfo(culture);
            return decimal.Parse(value, NumberStyles.Any, cultureInfo);
        }

        /// <summary>
        /// Parses a number written for the given culture without throwing on invalid text. Group separators are
        /// accepted.
        /// </summary>
        /// <param name="value">Text to parse.</param>
        /// <param name="culture">Culture name; "fr", "en" and "invariant" are also accepted.</param>
        /// <returns>The parsed value, or null if the text is blank or invalid.</returns>
        public static decimal? TryParseDecimal(string value, string culture = "fr-FR")
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var cultureInfo = GetCultureInfo(culture);
            return decimal.TryParse(value, NumberStyles.Any, cultureInfo, out var result) ? result : null;
        }

        /// <summary>
        /// Parses a number with the invariant culture ("." as decimal separator, "," as group separator).
        /// </summary>
        /// <returns>The parsed value, or 0 if the text is blank. Invalid text throws a FormatException.</returns>
        public static decimal ParseDecimalWithInvariantCulture(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return 0m;

            return decimal.Parse(value, NumberStyles.Any, InvariantCulture);
        }

        /// <summary>
        /// Parses a number with the invariant culture without throwing on invalid text.
        /// </summary>
        /// <returns>The parsed value, or null if the text is blank or invalid.</returns>
        public static decimal? TryParseDecimalWithInvariantCulture(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            return decimal.TryParse(value, NumberStyles.Any, InvariantCulture, out var result) ? result : null;
        }

        /// <summary>
        /// Removes every character other than digits, ".", "," and "-", including spaces and parentheses. Dots
        /// belonging to an abbreviation (as in "Rs.") are kept.
        /// </summary>
        /// <returns>The remaining characters; a null or blank input is returned unchanged.</returns>
        public static string RemoveCurrencySymbols(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return value;

            return System.Text.RegularExpressions.Regex.Replace(value, @"[^\d.,-]", "").Trim();
        }

        /// <summary>
        /// Applies <see cref="RemoveCurrencySymbols"/> and parses the result with the given culture. All digits of
        /// the text are joined together.
        /// </summary>
        /// <param name="value">Text containing an amount.</param>
        /// <param name="culture">Culture name; "fr", "en" and "invariant" are also accepted.</param>
        /// <returns>The parsed value, or 0 if nothing remains to parse. Invalid remaining text throws a FormatException.</returns>
        public static decimal ExtractDecimalFromString(string value, string culture = "fr-FR")
        {
            var cleanValue = RemoveCurrencySymbols(value);
            return ParseDecimal(cleanValue, culture);
        }

        /// <summary>
        /// Applies <see cref="RemoveCurrencySymbols"/> and tries to parse the result with the given culture. All
        /// digits of the text are joined together.
        /// </summary>
        /// <param name="value">Text containing an amount.</param>
        /// <param name="culture">Culture name; "fr", "en" and "invariant" are also accepted.</param>
        /// <returns>The parsed value, or null if nothing valid remains.</returns>
        public static decimal? TryExtractDecimalFromString(string value, string culture = "fr-FR")
        {
            var cleanValue = RemoveCurrencySymbols(value);
            return TryParseDecimal(cleanValue, culture);
        }

        /// <summary>
        /// Tells whether the text can be parsed as a number with the given culture; blank text is not valid.
        /// </summary>
        /// <param name="value">Text to check.</param>
        /// <param name="culture">Culture name; "fr", "en" and "invariant" are also accepted.</param>
        public static bool IsValidDecimalString(string value, string culture = "fr-FR")
        {
            return TryParseDecimal(value, culture) != null;
        }

        /// <summary>
        /// Adds two values and rounds the sum, midpoints away from zero.
        /// </summary>
        public static decimal AddWithPrecision(decimal value1, decimal value2, int decimalPlaces = 2)
        {
            return RoundToDecimalPlaces(value1 + value2, decimalPlaces);
        }

        /// <summary>
        /// Subtracts the second value from the first and rounds the result, midpoints away from zero.
        /// </summary>
        public static decimal SubtractWithPrecision(decimal value1, decimal value2, int decimalPlaces = 2)
        {
            return RoundToDecimalPlaces(value1 - value2, decimalPlaces);
        }

        /// <summary>
        /// Multiplies two values and rounds the product, midpoints away from zero.
        /// </summary>
        public static decimal MultiplyWithPrecision(decimal value1, decimal value2, int decimalPlaces = 2)
        {
            return RoundToDecimalPlaces(value1 * value2, decimalPlaces);
        }

        /// <summary>
        /// Divides the first value by the second and rounds the quotient, midpoints away from zero. A zero divisor
        /// throws a DivideByZeroException.
        /// </summary>
        public static decimal DivideWithPrecision(decimal value1, decimal value2, int decimalPlaces = 2)
        {
            if (value2 == 0)
                throw new DivideByZeroException("Cannot divide by zero");

            return RoundToDecimalPlaces(value1 / value2, decimalPlaces);
        }

        /// <summary>
        /// Returns the given percentage of a value. Only the result is rounded, midpoints away from zero.
        /// </summary>
        /// <param name="value">Base value.</param>
        /// <param name="percentage">Percentage, for example 19.25 for 19.25 percent.</param>
        /// <param name="decimalPlaces">Decimals of the result.</param>
        public static decimal CalculatePercentage(decimal value, decimal percentage, int decimalPlaces = 2)
        {
            return RoundToDecimalPlaces(value * percentage / 100m, decimalPlaces);
        }

        /// <summary>
        /// Returns which percentage of the total the part represents.
        /// </summary>
        /// <param name="part">Part of the total.</param>
        /// <param name="total">Reference total.</param>
        /// <param name="decimalPlaces">Decimals of the result.</param>
        /// <returns>The percentage (50 means half), or 0 if the total is 0.</returns>
        public static decimal CalculatePercentageOf(decimal part, decimal total, int decimalPlaces = 2)
        {
            if (total == 0)
                return 0m;

            return MultiplyWithPrecision(DivideWithPrecision(part, total, decimalPlaces + 2), 100m, decimalPlaces);
        }

        /// <summary>
        /// Returns the amount with VAT added.
        /// </summary>
        /// <param name="amount">Amount without VAT.</param>
        /// <param name="vatRate">VAT rate as a percentage.</param>
        /// <param name="decimalPlaces">Decimals of the result.</param>
        public static decimal ApplyVat(decimal amount, decimal vatRate, int decimalPlaces = 2)
        {
            return RoundToDecimalPlaces(amount + amount * vatRate / 100m, decimalPlaces);
        }

        /// <summary>
        /// Returns the amount without VAT from an amount including it. Only the result is rounded.
        /// </summary>
        /// <param name="amountWithVat">Amount including VAT.</param>
        /// <param name="vatRate">VAT rate as a percentage.</param>
        /// <param name="decimalPlaces">Decimals of the result.</param>
        public static decimal RemoveVat(decimal amountWithVat, decimal vatRate, int decimalPlaces = 2)
        {
            return DivideWithPrecision(amountWithVat * 100m, 100m + vatRate, decimalPlaces);
        }

        /// <summary>
        /// Returns the VAT on an amount that does not include it. Only the result is rounded. For an amount, its VAT
        /// and a total that always add up, use <see cref="BreakDownVat"/>.
        /// </summary>
        /// <param name="amount">Amount without VAT.</param>
        /// <param name="vatRate">VAT rate as a percentage.</param>
        /// <param name="decimalPlaces">Decimals of the result.</param>
        public static decimal CalculateVatAmount(decimal amount, decimal vatRate, int decimalPlaces = 2)
        {
            return CalculatePercentage(amount, vatRate, decimalPlaces);
        }

        /// <summary>
        /// Splits an amount into net, VAT and gross, so that net + VAT always equals gross. The amount given is kept
        /// as it is: only the VAT (or the net, when the amount includes VAT) is rounded, midpoints away from zero.
        /// </summary>
        /// <param name="amount">Amount, below 10^15 in absolute value; negative for a credit note.</param>
        /// <param name="rate">VAT rate as a percentage, from 0 to 100, with at most four decimals.</param>
        /// <param name="decimals">Decimals of the currency, from 0 to 4.</param>
        /// <param name="amountIncludesVat">True when the amount is the gross amount.</param>
        /// <exception cref="ArgumentException">A value is out of range, or more precise than allowed.</exception>
        public static VatBreakdown BreakDownVat(decimal amount, decimal rate, int decimals, bool amountIncludesVat)
        {
            if (decimals is < 0 or > 4)
                throw new ArgumentOutOfRangeException(nameof(decimals), "From 0 to 4 decimals are accepted.");

            if (rate is < 0 or > 100 || decimal.Round(rate, 4) != rate)
                throw new ArgumentOutOfRangeException(nameof(rate), "The rate goes from 0 to 100, with at most four decimals.");

            if (amount is <= -1_000_000_000_000_000m or >= 1_000_000_000_000_000m)
                throw new ArgumentOutOfRangeException(nameof(amount), "The amount must be below 10^15.");

            if (decimal.Round(amount, decimals) != amount)
                throw new ArgumentException($"The amount has more than {decimals} decimals.", nameof(amount));

            if (amountIncludesVat)
            {
                var net = RemoveVat(amount, rate, decimals);
                return new VatBreakdown(net, amount - net, amount);
            }

            var vat = CalculateVatAmount(amount, rate, decimals);
            return new VatBreakdown(amount, vat, amount + vat);
        }

        /// <summary>
        /// Tells whether the absolute difference between two values is at most the tolerance.
        /// </summary>
        public static bool IsApproximatelyEqual(decimal value1, decimal value2, decimal tolerance = 0.01m)
        {
            return Math.Abs(value1 - value2) <= tolerance;
        }

        /// <summary>
        /// Tells whether two values are equal once both are rounded to the given number of decimals.
        /// </summary>
        public static bool IsApproximatelyEqualWithPrecision(decimal value1, decimal value2, int decimalPlaces)
        {
            var rounded1 = RoundToDecimalPlaces(value1, decimalPlaces);
            var rounded2 = RoundToDecimalPlaces(value2, decimalPlaces);
            return rounded1 == rounded2;
        }

        /// <summary>
        /// Limits a value to the range from min to max. The bounds are not checked: if min is greater than max, max
        /// is returned.
        /// </summary>
        public static decimal Clamp(decimal value, decimal min, decimal max)
        {
            return Math.Min(Math.Max(value, min), max);
        }

        /// <summary>
        /// Returns the position of a value within a range, 0 at min and 1 at max; values outside the range are not
        /// clamped. Throws an ArgumentException if max is not greater than min.
        /// </summary>
        public static decimal NormalizeRange(decimal value, decimal min, decimal max, int decimalPlaces = 2)
        {
            if (max <= min)
                throw new ArgumentException("Max must be greater than min");

            var normalized = (value - min) / (max - min);
            return RoundToDecimalPlaces(normalized, decimalPlaces);
        }

        /// <summary>
        /// Returns the linear interpolation between start and end.
        /// </summary>
        /// <param name="start">Value for a factor of 0.</param>
        /// <param name="end">Value for a factor of 1.</param>
        /// <param name="factor">Position between them, clamped to 0..1.</param>
        /// <param name="decimalPlaces">Decimals of the result.</param>
        public static decimal Interpolate(decimal start, decimal end, decimal factor, int decimalPlaces = 2)
        {
            factor = Clamp(factor, 0m, 1m);
            return RoundToDecimalPlaces(start + (end - start) * factor, decimalPlaces);
        }

        /// <summary>
        /// Returns the final amount (principal plus interest) with interest compounded once a year. The power is
        /// computed in double precision.
        /// </summary>
        /// <param name="principal">Initial amount.</param>
        /// <param name="annualRate">Yearly rate as a percentage.</param>
        /// <param name="years">Number of whole years.</param>
        /// <param name="decimalPlaces">Decimals of the result.</param>
        public static decimal CalculateCompoundInterest(decimal principal, decimal annualRate, int years, int decimalPlaces = 2)
        {
            var rate = DivideWithPrecision(annualRate, 100m, decimalPlaces + 4);
            var amount = principal * (decimal)Math.Pow((double)rate + 1.0, years);
            return RoundToDecimalPlaces(amount, decimalPlaces);
        }

        /// <summary>
        /// Returns the final amount (principal plus simple interest). Only the result is rounded.
        /// </summary>
        /// <param name="principal">Initial amount.</param>
        /// <param name="annualRate">Yearly rate as a percentage.</param>
        /// <param name="years">Number of whole years.</param>
        /// <param name="decimalPlaces">Decimals of the result.</param>
        public static decimal CalculateSimpleInterest(decimal principal, decimal annualRate, int years, int decimalPlaces = 2)
        {
            return RoundToDecimalPlaces(principal + principal * annualRate * years / 100m, decimalPlaces);
        }

        /// <summary>
        /// Multiplies an amount by an exchange rate supplied by the caller and rounds the result. No rate is looked
        /// up.
        /// </summary>
        public static decimal ConvertCurrency(decimal amount, decimal exchangeRate, int decimalPlaces = 2)
        {
            return MultiplyWithPrecision(amount, exchangeRate, decimalPlaces);
        }

        /// <summary>
        /// Formats with two decimals, putting negative values in parentheses. The culture argument is not applied:
        /// separators follow the current thread culture.
        /// </summary>
        /// <param name="value">Value to format.</param>
        /// <param name="culture">Has no effect on the output.</param>
        public static string FormatAsAccounting(decimal value, string culture = "fr-FR")
        {
            var cultureInfo = GetCultureInfo(culture);
            var format = value < 0 ? $"({Math.Abs(value):N2})" : $"{value:N2}";
            return format;
        }

        /// <summary>
        /// Formats with the given number of decimals and the group separators of the culture.
        /// </summary>
        /// <param name="value">Value to format.</param>
        /// <param name="decimalPlaces">Number of decimals shown.</param>
        /// <param name="culture">Culture name; "fr", "en" and "invariant" are also accepted.</param>
        public static string FormatWithSeparator(decimal value, int decimalPlaces = 2, string culture = "fr-FR")
        {
            var cultureInfo = GetCultureInfo(culture);
            return value.ToString($"N{decimalPlaces}", cultureInfo);
        }

        /// <summary>
        /// Formats without group separators, with a fixed number of decimals and "." as decimal separator.
        /// </summary>
        public static string FormatWithoutSeparator(decimal value, int decimalPlaces = 2)
        {
            var format = $"0.{new string('0', decimalPlaces)}";
            return value.ToString(format, InvariantCulture);
        }

        /// <summary>
        /// Returns the fractional part of a value, with the sign of the value.
        /// </summary>
        public static decimal GetDecimalPart(decimal value)
        {
            return value - Math.Truncate(value);
        }

        /// <summary>
        /// Returns the integer part of a value, cut toward zero. Throws an OverflowException if it does not fit in
        /// an int.
        /// </summary>
        public static int GetIntegerPart(decimal value)
        {
            return (int)Math.Truncate(value);
        }

        /// <summary>
        /// Tells whether the value has no fractional part.
        /// </summary>
        public static bool IsWholeNumber(decimal value)
        {
            return GetDecimalPart(value) == 0m;
        }

        /// <summary>
        /// Returns the absolute value.
        /// </summary>
        public static decimal AbsoluteValue(decimal value)
        {
            return Math.Abs(value);
        }

        /// <summary>
        /// Returns the value with the opposite sign.
        /// </summary>
        public static decimal Negate(decimal value)
        {
            return -value;
        }

        /// <summary>
        /// Returns the larger of two values.
        /// </summary>
        public static decimal Max(decimal value1, decimal value2)
        {
            return Math.Max(value1, value2);
        }

        /// <summary>
        /// Returns the smaller of two values.
        /// </summary>
        public static decimal Min(decimal value1, decimal value2)
        {
            return Math.Min(value1, value2);
        }

        /// <summary>
        /// Returns the rounded sum of the values; 0 for an empty sequence.
        /// </summary>
        public static decimal Sum(IEnumerable<decimal> values, int decimalPlaces = 2)
        {
            return RoundToDecimalPlaces(values.Sum(), decimalPlaces);
        }

        /// <summary>
        /// Returns the rounded arithmetic mean. An empty sequence throws an InvalidOperationException.
        /// </summary>
        public static decimal Average(IEnumerable<decimal> values, int decimalPlaces = 2)
        {
            return RoundToDecimalPlaces(values.Average(), decimalPlaces);
        }

        /// <summary>
        /// Returns the rounded median; for an even count, the mean of the two middle values.
        /// </summary>
        /// <returns>The median, or 0 for an empty sequence.</returns>
        public static decimal Median(IEnumerable<decimal> values, int decimalPlaces = 2)
        {
            var sortedValues = values.OrderBy(x => x).ToList();
            var count = sortedValues.Count;
            
            if (count == 0)
                return 0m;
            
            if (count % 2 == 0)
                return RoundToDecimalPlaces((sortedValues[count / 2 - 1] + sortedValues[count / 2]) / 2m, decimalPlaces);
            
            return RoundToDecimalPlaces(sortedValues[count / 2], decimalPlaces);
        }

        private static CultureInfo GetCultureInfo(string culture)
        {
            return culture.ToLowerInvariant() switch
            {
                "fr" or "fr-fr" => FrenchCulture,
                "en" or "en-us" => EnglishCulture,
                "invariant" => InvariantCulture,
                _ => new CultureInfo(culture)
            };
        }

        /// <summary>
        /// Divides and rounds, returning a default value instead of failing when the denominator is 0.
        /// </summary>
        /// <param name="numerator">Value to divide.</param>
        /// <param name="denominator">Divisor.</param>
        /// <param name="defaultValue">Value returned, after rounding, when the divisor is 0.</param>
        /// <param name="decimalPlaces">Decimals of the result.</param>
        public static decimal SafeDivide(decimal numerator, decimal denominator, decimal defaultValue = 0m, int decimalPlaces = 2)
        {
            if (denominator == 0)
                return RoundToDecimalPlaces(defaultValue, decimalPlaces);

            return RoundToDecimalPlaces(numerator / denominator, decimalPlaces);
        }

        /// <summary>
        /// Returns the sample standard deviation (divisor n - 1). The square root is computed in double precision.
        /// </summary>
        /// <returns>The rounded deviation, or 0 when there are fewer than two values.</returns>
        public static decimal CalculateStandardDeviation(IEnumerable<decimal> values, int decimalPlaces = 2)
        {
            var valuesList = values.ToList();
            if (valuesList.Count < 2)
                return 0m;

            var mean = Average(valuesList, decimalPlaces + 4);
            var sumOfSquares = valuesList.Sum(x => (x - mean) * (x - mean));
            var variance = sumOfSquares / (valuesList.Count - 1);
            var stdDev = (decimal)Math.Sqrt((double)variance);

            return RoundToDecimalPlaces(stdDev, decimalPlaces);
        }

        /// <summary>
        /// Rounds to the nearest multiple of the increment. Unlike <see cref="RoundToDecimalPlaces"/>, a midpoint
        /// goes to the even multiple. Throws an ArgumentException if the increment is not positive.
        /// </summary>
        public static decimal RoundToNearest(decimal value, decimal increment)
        {
            if (increment <= 0)
                throw new ArgumentException("Increment must be greater than zero");

            return Math.Round(value / increment) * increment;
        }

        /// <summary>
        /// Rounds up, toward positive infinity, to a multiple of the increment. Throws an ArgumentException if the
        /// increment is not positive.
        /// </summary>
        public static decimal RoundUpToNearest(decimal value, decimal increment)
        {
            if (increment <= 0)
                throw new ArgumentException("Increment must be greater than zero");

            return Math.Ceiling(value / increment) * increment;
        }

        /// <summary>
        /// Rounds down, toward negative infinity, to a multiple of the increment. Throws an ArgumentException if the
        /// increment is not positive.
        /// </summary>
        public static decimal RoundDownToNearest(decimal value, decimal increment)
        {
            if (increment <= 0)
                throw new ArgumentException("Increment must be greater than zero");

            return Math.Floor(value / increment) * increment;
        }
    }

    /// <summary>
    /// Formats and parses decimal values according to the settings held by the instance.
    /// </summary>
    public class DecimalFormatter
    {
        /// <summary>
        /// Culture name used to format and parse; "fr", "en" and "invariant" are also accepted. Default "fr-FR".
        /// </summary>
        public string Culture { get; set; } = "fr-FR";
        /// <summary>
        /// Number of decimals written by <see cref="Format"/>. Default 2.
        /// </summary>
        public int DecimalPlaces { get; set; } = 2;
        /// <summary>
        /// Whether <see cref="Format"/> writes group separators. Default true.
        /// </summary>
        public bool UseGroupSeparator { get; set; } = true;
        /// <summary>
        /// Text used as currency symbol. Default empty.
        /// </summary>
        public string CurrencySymbol { get; set; } = "";
        /// <summary>
        /// Whether the symbol is written by <see cref="Format"/> and removed by <see cref="Parse"/>. Default false.
        /// </summary>
        public bool ShowCurrencySymbol { get; set; } = false;

        /// <summary>
        /// Formats a value; when enabled, the currency symbol is written before the number, followed by a space,
        /// whatever the culture.
        /// </summary>
        public string Format(decimal value)
        {
            var cultureInfo = GetCultureInfo(Culture);
            var format = UseGroupSeparator ? $"N{DecimalPlaces}" : $"F{DecimalPlaces}";
            var result = value.ToString(format, cultureInfo);

            if (ShowCurrencySymbol && !string.IsNullOrWhiteSpace(CurrencySymbol))
            {
                result = $"{CurrencySymbol} {result}";
            }

            return result;
        }

        /// <summary>
        /// Parses a text with the configured culture, after removing the currency symbol when it is shown.
        /// </summary>
        /// <returns>The parsed value, or 0 if the text is blank. Invalid text throws a FormatException.</returns>
        public decimal Parse(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return 0m;

            var cleanValue = value;
            if (ShowCurrencySymbol && !string.IsNullOrWhiteSpace(CurrencySymbol))
            {
                cleanValue = value.Replace(CurrencySymbol, "").Trim();
            }

            var cultureInfo = GetCultureInfo(Culture);
            return decimal.Parse(cleanValue, NumberStyles.Any, cultureInfo);
        }

        /// <summary>
        /// Same as <see cref="Parse"/> but without throwing.
        /// </summary>
        /// <returns>The parsed value, or null if the text is blank or if parsing fails for any reason.</returns>
        public decimal? TryParse(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            try
            {
                return Parse(value);
            }
            catch
            {
                return null;
            }
        }

        private CultureInfo GetCultureInfo(string culture)
        {
            return culture.ToLowerInvariant() switch
            {
                "fr" or "fr-fr" => new CultureInfo("fr-FR"),
                "en" or "en-us" => new CultureInfo("en-US"),
                "invariant" => CultureInfo.InvariantCulture,
                _ => new CultureInfo(culture)
            };
        }
    }
}
