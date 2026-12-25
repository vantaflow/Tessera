using System.Globalization;

namespace Kalyxo.Tessera.Core.Utilities
{
    /// <summary>
    /// Reason why an IBAN or a BIC was refused.
    /// </summary>
    public enum BankCodeError
    {
        /// <summary>The code is valid.</summary>
        None,
        /// <summary>The text does not look like an IBAN or a BIC.</summary>
        Format,
        /// <summary>The country does not exist or does not use IBANs.</summary>
        Country,
        /// <summary>The length is not the one of the country.</summary>
        Length,
        /// <summary>Letters and digits are not where the country expects them.</summary>
        Structure,
        /// <summary>The check digits are wrong.</summary>
        Checksum
    }

    /// <summary>
    /// Offline checks of IBANs and BICs. A valid code can still belong to no account.
    /// </summary>
    public static class BankCodes
    {
        // Structure after the country and the check digits: n = digits, a = letters, c = letters or digits.
        // Source: SWIFT IBAN registry, release 101. "/" separates alternatives.
        private const string RegistryStructures =
            "AD 8n12c, AE 19n, AL 8n16c, AT 16n, AZ 4a20c, BA 16n, " +
            "BE 12n, BG 4a6n8c, BH 4a14c, BI 23n, BR 23n1a1c, BY 4c4n16c, " +
            "CH 5n12c, CR 18n, CY 8n16c, CZ 20n, DE 18n, DJ 23n, " +
            "DK 14n, DO 4c20n, EE 16n, EG 25n, ES 20n, FI 14n, " +
            "FK 2a12n, FO 14n, FR 10n11c2n, GB 4a14n, GE 2a16n, GI 4a15c, " +
            "GL 14n, GR 7n16c, GT 24c, HN 4a20n, HR 17n, HU 24n, " +
            "IE 4a14n, IL 19n, IQ 4a15n, IS 22n, IT 1a10n12c, JO 4a4n18c, " +
            "KW 4a22c, KZ 3n13c, LB 4n20c, LC 4a24c, LI 5n12c, LT 16n, " +
            "LU 3n13c, LV 4a13c, LY 21n, MC 10n11c2n, MD 20c, ME 18n, " +
            "MK 3n10c2n, MN 16n, MR 23n, MT 4a5n18c, MU 4a19n3a, NI 4a20n, " +
            "NL 4a10n, NO 11n, OM 3n16c, PK 4a16c, PL 24n, PS 4a21c, " +
            "PT 21n, QA 4a21c, RO 4a16c, RS 18n, RU 14n15c, SA 2n18c, " +
            "SC 4a20n3a, SD 14n, SE 20n, SI 15n, SK 20n, SM 1a10n12c, " +
            "SO 19n, ST 21n, SV 4a20n, TL 19n, TN 20n, TR 6n16c, " +
            "UA 6n19c, VA 18n, VG 4a16n, XK 16n, YE 4a4n18c";

        // Countries whose banks issue IBANs without being in the registry
        private const string UnregisteredStructures =
            "AO 21n, BF 2c22n, BJ 2c22n, CF 23n, CG 23n, CI 2c22n, " +
            "CM 23n, CV 21n, DZ 22n, GA 23n, GQ 23n, GW 2c19n/2c22n, " +
            "IR 22n, KM 10n11c2n, MA 24n, MG 23n, ML 2c22n, MZ 21n, " +
            "NE 2c22n, SN 2c22n, TD 23n, TG 2c22n";

        // ISO 3166-1 alpha-2 codes, and XK (Kosovo) used by banks
        private const string CountryCodes =
            "AD AE AF AG AI AL AM AO AQ AR AS AT AU AW AX AZ BA BB BD BE BF BG BH BI BJ BL BM BN " +
            "BO BQ BR BS BT BV BW BY BZ CA CC CD CF CG CH CI CK CL CM CN CO CR CU CV CW CX CY CZ " +
            "DE DJ DK DM DO DZ EC EE EG EH ER ES ET FI FJ FK FM FO FR GA GB GD GE GF GG GH GI GL " +
            "GM GN GP GQ GR GS GT GU GW GY HK HM HN HR HT HU ID IE IL IM IN IO IQ IR IS IT JE JM " +
            "JO JP KE KG KH KI KM KN KP KR KW KY KZ LA LB LC LI LK LR LS LT LU LV LY MA MC MD ME " +
            "MF MG MH MK ML MM MN MO MP MQ MR MS MT MU MV MW MX MY MZ NA NC NE NF NG NI NL NO NP " +
            "NR NU NZ OM PA PE PF PG PH PK PL PM PN PR PS PT PW PY QA RE RO RS RU RW SA SB SC SD " +
            "SE SG SH SI SJ SK SL SM SN SO SR SS ST SV SX SY SZ TC TD TF TG TH TJ TK TL TM TN TO " +
            "TR TT TV TW TZ UA UG UM US UY UZ VA VC VE VG VI VN VU WF WS YE YT ZA ZM ZW XK";

        private static readonly Dictionary<string, string[]> Registry = Load(RegistryStructures);
        private static readonly Dictionary<string, string[]> Unregistered = Load(UnregisteredStructures);
        private static readonly HashSet<string> Countries = new(CountryCodes.Split(' '), StringComparer.Ordinal);

        /// <summary>
        /// Checks an IBAN: country, length, structure and check digits. White space is ignored, as well as case.
        /// </summary>
        /// <param name="iban">IBAN, with or without spaces.</param>
        /// <returns>None when the IBAN is valid, otherwise the first reason found.</returns>
        public static BankCodeError CheckIban(string iban)
        {
            var text = Normalize(iban);
            if (text.Length < 5 || !text.All(IsUpperLetterOrDigit)
                || !char.IsAsciiLetterUpper(text[0]) || !char.IsAsciiLetterUpper(text[1])
                || !char.IsAsciiDigit(text[2]) || !char.IsAsciiDigit(text[3]))
                return BankCodeError.Format;

            var country = text.Substring(0, 2);
            if (!Registry.TryGetValue(country, out var structures) && !Unregistered.TryGetValue(country, out structures))
                return BankCodeError.Country;

            var account = text.Substring(4);
            var candidates = structures.Where(structure => Parts(structure).Sum(part => part.Length) == account.Length).ToList();
            if (candidates.Count == 0)
                return BankCodeError.Length;

            if (!candidates.Exists(structure => Matches(account, structure)))
                return BankCodeError.Structure;

            // Keys are computed as 98 minus a remainder: 00, 01 and 99 are never issued, but can pass the division
            var isIssuedKey = text.Substring(2, 2) is not ("00" or "01" or "99");
            return isIssuedKey && HasValidKey(text) ? BankCodeError.None : BankCodeError.Checksum;
        }

        /// <summary>
        /// Checks a BIC (SWIFT code): 8 or 11 characters, and a country that exists. The four characters before the
        /// country may include digits (ISO 9362:2014). White space and case are ignored.
        /// </summary>
        /// <returns>None when the BIC is valid, otherwise Format or Country.</returns>
        public static BankCodeError CheckBic(string bic)
        {
            var text = Normalize(bic);
            if ((text.Length != 8 && text.Length != 11)
                || !text.All(IsUpperLetterOrDigit)
                || !text.Substring(4, 2).All(char.IsAsciiLetterUpper))
                return BankCodeError.Format;

            return Countries.Contains(text.Substring(4, 2)) ? BankCodeError.None : BankCodeError.Country;
        }

        /// <summary>
        /// True for a two-letter country code of ISO 3166, in capitals, or XK (Kosovo).
        /// </summary>
        public static bool IsCountry(string countryCode)
        {
            return countryCode != null && Countries.Contains(countryCode);
        }

        /// <summary>
        /// True when the country is in the official IBAN registry. Morocco, Algeria, Senegal and about twenty others
        /// use IBANs without being in it: their IBANs are accepted, but a foreign bank may refuse them.
        /// </summary>
        /// <param name="countryCode">Two capital letters.</param>
        public static bool IsInIbanRegistry(string countryCode)
        {
            return countryCode != null && Registry.ContainsKey(countryCode);
        }

        /// <summary>
        /// Removes white space and puts the letters a to z in capitals. Every method that reads an IBAN or a BIC starts
        /// here, so that they all see the same text.
        /// </summary>
        public static string Normalize(string code)
        {
            return new string((code ?? string.Empty)
                .Where(c => !char.IsWhiteSpace(c))
                .Select(c => char.IsAsciiLetterLower(c) ? char.ToUpperInvariant(c) : c)
                .ToArray());
        }

        private static Dictionary<string, string[]> Load(string table)
        {
            return table.Split(", ").ToDictionary(entry => entry.Substring(0, 2), entry => entry.Substring(3).Split('/'));
        }

        // "2a22n" gives (2, 'a') and (22, 'n')
        private static IEnumerable<(int Length, char Kind)> Parts(string structure)
        {
            var start = 0;
            for (var i = 0; i < structure.Length; i++)
            {
                if (char.IsAsciiDigit(structure[i]))
                    continue;

                yield return (int.Parse(structure.AsSpan(start, i - start), CultureInfo.InvariantCulture), structure[i]);
                start = i + 1;
            }
        }

        private static bool Matches(string account, string structure)
        {
            var index = 0;
            foreach (var (length, kind) in Parts(structure))
            {
                var part = account.Substring(index, length);
                var isRight = kind switch
                {
                    'n' => part.All(char.IsAsciiDigit),
                    'a' => part.All(char.IsAsciiLetterUpper),
                    _ => true
                };
                if (!isRight)
                    return false;

                index += length;
            }

            return true;
        }

        // ISO 13616: country and key moved to the end, letters read as 10 to 35, remainder of the division by 97 equal to 1
        private static bool HasValidKey(string iban)
        {
            var remainder = 0;
            foreach (var c in iban.AsSpan(4).ToString() + iban.Substring(0, 4))
            {
                remainder = char.IsAsciiDigit(c)
                    ? (remainder * 10 + (c - '0')) % 97
                    : (remainder * 100 + (c - 'A' + 10)) % 97;
            }

            return remainder == 1;
        }

        private static bool IsUpperLetterOrDigit(char c)
        {
            return char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c);
        }
    }
}
