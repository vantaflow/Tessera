using System.Globalization;

namespace Kalyxo.Tessera.Core.Utilities
{
    /// <summary>
    /// Country lookups and formatting helpers based on a built-in table. Country names, capitals and region
    /// labels are written in French.
    /// </summary>
    public static class CountryUtils
    {
        private static readonly Dictionary<string, CountryInfo> _countries = new()
        {
            // Afrique de l'Ouest (UEMOA, sauf la Guinée)
            { "BF", new CountryInfo("BF", "BFA", "Burkina Faso", "226", "XOF", "Ouagadougou", "fr") },
            { "BJ", new CountryInfo("BJ", "BEN", "Bénin", "229", "XOF", "Porto-Novo", "fr") },
            { "CI", new CountryInfo("CI", "CIV", "Côte d'Ivoire", "225", "XOF", "Yamoussoukro", "fr") },
            { "GN", new CountryInfo("GN", "GIN", "Guinée", "224", "GNF", "Conakry", "fr") },
            { "ML", new CountryInfo("ML", "MLI", "Mali", "223", "XOF", "Bamako", "fr") },
            { "NE", new CountryInfo("NE", "NER", "Niger", "227", "XOF", "Niamey", "fr") },
            { "SN", new CountryInfo("SN", "SEN", "Sénégal", "221", "XOF", "Dakar", "fr") },
            { "TG", new CountryInfo("TG", "TGO", "Togo", "228", "XOF", "Lomé", "fr") },
            
            // Afrique Centrale (CEMAC)
            { "CM", new CountryInfo("CM", "CMR", "Cameroun", "237", "XAF", "Yaoundé", "fr") },
            { "CF", new CountryInfo("CF", "CAF", "République Centrafricaine", "236", "XAF", "Bangui", "fr") },
            { "TD", new CountryInfo("TD", "TCD", "Tchad", "235", "XAF", "N'Djamena", "fr") },
            { "CG", new CountryInfo("CG", "COG", "Congo-Brazzaville", "242", "XAF", "Brazzaville", "fr") },
            { "GA", new CountryInfo("GA", "GAB", "Gabon", "241", "XAF", "Libreville", "fr") },
            { "GQ", new CountryInfo("GQ", "GNQ", "Guinée Équatoriale", "240", "XAF", "Malabo", "fr") },
            
            // Autres pays africains
            { "MA", new CountryInfo("MA", "MAR", "Maroc", "212", "MAD", "Rabat", "ar") },
            { "DZ", new CountryInfo("DZ", "DZA", "Algérie", "213", "DZD", "Alger", "ar") },
            { "TN", new CountryInfo("TN", "TUN", "Tunisie", "216", "TND", "Tunis", "ar") },
            { "EG", new CountryInfo("EG", "EGY", "Égypte", "20", "EGP", "Le Caire", "ar") },
            { "ZA", new CountryInfo("ZA", "ZAF", "Afrique du Sud", "27", "ZAR", "Pretoria", "en") },
            { "NG", new CountryInfo("NG", "NGA", "Nigeria", "234", "NGN", "Abuja", "en") },
            { "KE", new CountryInfo("KE", "KEN", "Kenya", "254", "KES", "Nairobi", "en") },
            { "GH", new CountryInfo("GH", "GHA", "Ghana", "233", "GHS", "Accra", "en") },
            { "ET", new CountryInfo("ET", "ETH", "Éthiopie", "251", "ETB", "Addis-Abeba", "am") },
            { "UG", new CountryInfo("UG", "UGA", "Ouganda", "256", "UGX", "Kampala", "en") },
            { "TZ", new CountryInfo("TZ", "TZA", "Tanzanie", "255", "TZS", "Dodoma", "sw") },
            { "RW", new CountryInfo("RW", "RWA", "Rwanda", "250", "RWF", "Kigali", "en") },
            { "BI", new CountryInfo("BI", "BDI", "Burundi", "257", "BIF", "Gitega", "fr") },
            { "DJ", new CountryInfo("DJ", "DJI", "Djibouti", "253", "DJF", "Djibouti", "fr") },
            { "ER", new CountryInfo("ER", "ERI", "Érythrée", "291", "ERN", "Asmara", "ti") },
            { "SO", new CountryInfo("SO", "SOM", "Somalie", "252", "SOS", "Mogadiscio", "so") },
            { "LR", new CountryInfo("LR", "LBR", "Libéria", "231", "LRD", "Monrovia", "en") },
            { "SL", new CountryInfo("SL", "SLE", "Sierra Leone", "232", "SLE", "Freetown", "en") },
            { "GM", new CountryInfo("GM", "GMB", "Gambie", "220", "GMD", "Banjul", "en") },
            { "GW", new CountryInfo("GW", "GNB", "Guinée-Bissau", "245", "XOF", "Bissau", "pt") },
            { "CV", new CountryInfo("CV", "CPV", "Cap-Vert", "238", "CVE", "Praia", "pt") },
            { "ST", new CountryInfo("ST", "STP", "Sao Tomé-et-Principe", "239", "STN", "São Tomé", "pt") },
            { "MU", new CountryInfo("MU", "MUS", "Maurice", "230", "MUR", "Port Louis", "en") },
            { "SC", new CountryInfo("SC", "SYC", "Seychelles", "248", "SCR", "Victoria", "en") },
            { "KM", new CountryInfo("KM", "COM", "Comores", "269", "KMF", "Moroni", "ar") },
            { "MG", new CountryInfo("MG", "MDG", "Madagascar", "261", "MGA", "Antananarivo", "mg") },
            { "MW", new CountryInfo("MW", "MWI", "Malawi", "265", "MWK", "Lilongwe", "en") },
            { "ZM", new CountryInfo("ZM", "ZMB", "Zambie", "260", "ZMW", "Lusaka", "en") },
            { "ZW", new CountryInfo("ZW", "ZWE", "Zimbabwe", "263", "ZWG", "Harare", "en") },
            { "BW", new CountryInfo("BW", "BWA", "Botswana", "267", "BWP", "Gaborone", "en") },
            { "NA", new CountryInfo("NA", "NAM", "Namibie", "264", "NAD", "Windhoek", "en") },
            { "SZ", new CountryInfo("SZ", "SWZ", "Eswatini", "268", "SZL", "Mbabane", "en") },
            { "LS", new CountryInfo("LS", "LSO", "Lesotho", "266", "LSL", "Maseru", "en") },
            { "AO", new CountryInfo("AO", "AGO", "Angola", "244", "AOA", "Luanda", "pt") },
            { "MZ", new CountryInfo("MZ", "MOZ", "Mozambique", "258", "MZN", "Maputo", "pt") },
            { "CD", new CountryInfo("CD", "COD", "République Démocratique du Congo", "243", "CDF", "Kinshasa", "fr") },
            
            // Autres pays africains manquants
            { "LY", new CountryInfo("LY", "LBY", "Libye", "218", "LYD", "Tripoli", "ar") },
            { "SD", new CountryInfo("SD", "SDN", "Soudan", "249", "SDG", "Khartoum", "ar") },
            { "SS", new CountryInfo("SS", "SSD", "Soudan du Sud", "211", "SSP", "Juba", "en") },
            { "MR", new CountryInfo("MR", "MRT", "Mauritanie", "222", "MRU", "Nouakchott", "ar") },
            
            // Europe complète
            { "FR", new CountryInfo("FR", "FRA", "France", "33", "EUR", "Paris", "fr") },
            { "BE", new CountryInfo("BE", "BEL", "Belgique", "32", "EUR", "Bruxelles", "fr") },
            { "CH", new CountryInfo("CH", "CHE", "Suisse", "41", "CHF", "Berne", "de") },
            { "DE", new CountryInfo("DE", "DEU", "Allemagne", "49", "EUR", "Berlin", "de") },
            { "IT", new CountryInfo("IT", "ITA", "Italie", "39", "EUR", "Rome", "it") },
            { "ES", new CountryInfo("ES", "ESP", "Espagne", "34", "EUR", "Madrid", "es") },
            { "PT", new CountryInfo("PT", "PRT", "Portugal", "351", "EUR", "Lisbonne", "pt") },
            { "NL", new CountryInfo("NL", "NLD", "Pays-Bas", "31", "EUR", "Amsterdam", "nl") },
            { "LU", new CountryInfo("LU", "LUX", "Luxembourg", "352", "EUR", "Luxembourg", "fr") },
            { "GB", new CountryInfo("GB", "GBR", "Royaume-Uni", "44", "GBP", "Londres", "en") },
            { "IE", new CountryInfo("IE", "IRL", "Irlande", "353", "EUR", "Dublin", "en") },
            { "AT", new CountryInfo("AT", "AUT", "Autriche", "43", "EUR", "Vienne", "de") },
            { "SE", new CountryInfo("SE", "SWE", "Suède", "46", "SEK", "Stockholm", "sv") },
            { "NO", new CountryInfo("NO", "NOR", "Norvège", "47", "NOK", "Oslo", "no") },
            { "DK", new CountryInfo("DK", "DNK", "Danemark", "45", "DKK", "Copenhague", "da") },
            { "FI", new CountryInfo("FI", "FIN", "Finlande", "358", "EUR", "Helsinki", "fi") },
            { "PL", new CountryInfo("PL", "POL", "Pologne", "48", "PLN", "Varsovie", "pl") },
            { "CZ", new CountryInfo("CZ", "CZE", "République Tchèque", "420", "CZK", "Prague", "cs") },
            { "SK", new CountryInfo("SK", "SVK", "Slovaquie", "421", "EUR", "Bratislava", "sk") },
            { "HU", new CountryInfo("HU", "HUN", "Hongrie", "36", "HUF", "Budapest", "hu") },
            { "RO", new CountryInfo("RO", "ROU", "Roumanie", "40", "RON", "Bucarest", "ro") },
            { "BG", new CountryInfo("BG", "BGR", "Bulgarie", "359", "EUR", "Sofia", "bg") },
            { "HR", new CountryInfo("HR", "HRV", "Croatie", "385", "EUR", "Zagreb", "hr") },
            { "SI", new CountryInfo("SI", "SVN", "Slovénie", "386", "EUR", "Ljubljana", "sl") },
            { "EE", new CountryInfo("EE", "EST", "Estonie", "372", "EUR", "Tallinn", "et") },
            { "LV", new CountryInfo("LV", "LVA", "Lettonie", "371", "EUR", "Riga", "lv") },
            { "LT", new CountryInfo("LT", "LTU", "Lituanie", "370", "EUR", "Vilnius", "lt") },
            { "GR", new CountryInfo("GR", "GRC", "Grèce", "30", "EUR", "Athènes", "el") },
            { "CY", new CountryInfo("CY", "CYP", "Chypre", "357", "EUR", "Nicosie", "el") },
            { "MT", new CountryInfo("MT", "MLT", "Malte", "356", "EUR", "La Valette", "mt") },
            { "IS", new CountryInfo("IS", "ISL", "Islande", "354", "ISK", "Reykjavik", "is") },
            { "AL", new CountryInfo("AL", "ALB", "Albanie", "355", "ALL", "Tirana", "sq") },
            { "MK", new CountryInfo("MK", "MKD", "Macédoine du Nord", "389", "MKD", "Skopje", "mk") },
            { "ME", new CountryInfo("ME", "MNE", "Monténégro", "382", "EUR", "Podgorica", "sr") },
            { "RS", new CountryInfo("RS", "SRB", "Serbie", "381", "RSD", "Belgrade", "sr") },
            { "BA", new CountryInfo("BA", "BIH", "Bosnie-Herzégovine", "387", "BAM", "Sarajevo", "bs") },
            { "AD", new CountryInfo("AD", "AND", "Andorre", "376", "EUR", "Andorre-la-Vieille", "ca") },
            { "MC", new CountryInfo("MC", "MCO", "Monaco", "377", "EUR", "Monaco", "fr") },
            { "LI", new CountryInfo("LI", "LIE", "Liechtenstein", "423", "CHF", "Vaduz", "de") },
            { "VA", new CountryInfo("VA", "VAT", "Vatican", "379", "EUR", "Vatican", "la") },
            { "SM", new CountryInfo("SM", "SMR", "Saint-Marin", "378", "EUR", "Saint-Marin", "it") },
            { "RU", new CountryInfo("RU", "RUS", "Russie", "7", "RUB", "Moscou", "ru") },
            { "UA", new CountryInfo("UA", "UKR", "Ukraine", "380", "UAH", "Kiev", "uk") },
            { "BY", new CountryInfo("BY", "BLR", "Bélarus", "375", "BYN", "Minsk", "be") },
            { "MD", new CountryInfo("MD", "MDA", "Moldavie", "373", "MDL", "Chisinau", "ro") },
            { "XK", new CountryInfo("XK", "XKX", "Kosovo", "383", "EUR", "Pristina", "sq") },
            
            // Amérique complète
            { "US", new CountryInfo("US", "USA", "États-Unis", "1", "USD", "Washington", "en") },
            { "CA", new CountryInfo("CA", "CAN", "Canada", "1", "CAD", "Ottawa", "en") },
            { "MX", new CountryInfo("MX", "MEX", "Mexique", "52", "MXN", "Mexico", "es") },
            { "BR", new CountryInfo("BR", "BRA", "Brésil", "55", "BRL", "Brasilia", "pt") },
            { "AR", new CountryInfo("AR", "ARG", "Argentine", "54", "ARS", "Buenos Aires", "es") },
            { "CL", new CountryInfo("CL", "CHL", "Chili", "56", "CLP", "Santiago", "es") },
            { "CO", new CountryInfo("CO", "COL", "Colombie", "57", "COP", "Bogota", "es") },
            { "PE", new CountryInfo("PE", "PER", "Pérou", "51", "PEN", "Lima", "es") },
            { "VE", new CountryInfo("VE", "VEN", "Venezuela", "58", "VES", "Caracas", "es") },
            { "EC", new CountryInfo("EC", "ECU", "Équateur", "593", "USD", "Quito", "es") },
            { "BO", new CountryInfo("BO", "BOL", "Bolivie", "591", "BOB", "La Paz", "es") },
            { "PY", new CountryInfo("PY", "PRY", "Paraguay", "595", "PYG", "Asuncion", "es") },
            { "UY", new CountryInfo("UY", "URY", "Uruguay", "598", "UYU", "Montevideo", "es") },
            { "GY", new CountryInfo("GY", "GUY", "Guyana", "592", "GYD", "Georgetown", "en") },
            { "SR", new CountryInfo("SR", "SUR", "Suriname", "597", "SRD", "Paramaribo", "nl") },
            { "GF", new CountryInfo("GF", "GUF", "Guyane Française", "594", "EUR", "Cayenne", "fr") },
            { "CR", new CountryInfo("CR", "CRI", "Costa Rica", "506", "CRC", "San Jose", "es") },
            { "PA", new CountryInfo("PA", "PAN", "Panama", "507", "PAB", "Panama", "es") },
            { "GT", new CountryInfo("GT", "GTM", "Guatemala", "502", "GTQ", "Guatemala", "es") },
            { "SV", new CountryInfo("SV", "SLV", "El Salvador", "503", "USD", "San Salvador", "es") },
            { "HN", new CountryInfo("HN", "HND", "Honduras", "504", "HNL", "Tegucigalpa", "es") },
            { "NI", new CountryInfo("NI", "NIC", "Nicaragua", "505", "NIO", "Managua", "es") },
            { "CU", new CountryInfo("CU", "CUB", "Cuba", "53", "CUP", "La Havane", "es") },
            { "JM", new CountryInfo("JM", "JAM", "Jamaïque", "1", "JMD", "Kingston", "en") },
            { "HT", new CountryInfo("HT", "HTI", "Haïti", "509", "HTG", "Port-au-Prince", "fr") },
            { "DO", new CountryInfo("DO", "DOM", "République Dominicaine", "1", "DOP", "Saint-Domingue", "es") },
            { "BB", new CountryInfo("BB", "BRB", "Barbade", "1", "BBD", "Bridgetown", "en") },
            { "TT", new CountryInfo("TT", "TTO", "Trinité-et-Tobago", "1", "TTD", "Port of Spain", "en") },
            { "BS", new CountryInfo("BS", "BHS", "Bahamas", "1", "BSD", "Nassau", "en") },
            { "BZ", new CountryInfo("BZ", "BLZ", "Belize", "501", "BZD", "Belmopan", "en") },
            { "GL", new CountryInfo("GL", "GRL", "Groenland", "299", "DKK", "Nuuk", "kl") },
            { "AG", new CountryInfo("AG", "ATG", "Antigua-et-Barbuda", "1", "XCD", "Saint John's", "en") },
            { "DM", new CountryInfo("DM", "DMA", "Dominique", "1", "XCD", "Roseau", "en") },
            { "GD", new CountryInfo("GD", "GRD", "Grenade", "1", "XCD", "Saint-Georges", "en") },
            { "KN", new CountryInfo("KN", "KNA", "Saint-Christophe-et-Niévès", "1", "XCD", "Basseterre", "en") },
            { "LC", new CountryInfo("LC", "LCA", "Sainte-Lucie", "1", "XCD", "Castries", "en") },
            { "VC", new CountryInfo("VC", "VCT", "Saint-Vincent-et-les-Grenadines", "1", "XCD", "Kingstown", "en") },
            { "PR", new CountryInfo("PR", "PRI", "Porto Rico", "1", "USD", "San Juan", "es") },
            
            // Asie complète
            { "CN", new CountryInfo("CN", "CHN", "Chine", "86", "CNY", "Pékin", "zh") },
            { "JP", new CountryInfo("JP", "JPN", "Japon", "81", "JPY", "Tokyo", "ja") },
            { "IN", new CountryInfo("IN", "IND", "Inde", "91", "INR", "New Delhi", "hi") },
            { "KR", new CountryInfo("KR", "KOR", "Corée du Sud", "82", "KRW", "Séoul", "ko") },
            { "KP", new CountryInfo("KP", "PRK", "Corée du Nord", "850", "KPW", "Pyongyang", "ko") },
            { "TH", new CountryInfo("TH", "THA", "Thaïlande", "66", "THB", "Bangkok", "th") },
            { "VN", new CountryInfo("VN", "VNM", "Vietnam", "84", "VND", "Hanoi", "vi") },
            { "PH", new CountryInfo("PH", "PHL", "Philippines", "63", "PHP", "Manille", "en") },
            { "MY", new CountryInfo("MY", "MYS", "Malaisie", "60", "MYR", "Kuala Lumpur", "ms") },
            { "SG", new CountryInfo("SG", "SGP", "Singapour", "65", "SGD", "Singapour", "en") },
            { "ID", new CountryInfo("ID", "IDN", "Indonésie", "62", "IDR", "Jakarta", "id") },
            { "BN", new CountryInfo("BN", "BRN", "Brunei", "673", "BND", "Bandar Seri Begawan", "ms") },
            { "KH", new CountryInfo("KH", "KHM", "Cambodge", "855", "KHR", "Phnom Penh", "km") },
            { "LA", new CountryInfo("LA", "LAO", "Laos", "856", "LAK", "Vientiane", "lo") },
            { "MM", new CountryInfo("MM", "MMR", "Myanmar", "95", "MMK", "Naypyidaw", "my") },
            { "BD", new CountryInfo("BD", "BGD", "Bangladesh", "880", "BDT", "Dhaka", "bn") },
            { "LK", new CountryInfo("LK", "LKA", "Sri Lanka", "94", "LKR", "Colombo", "si") },
            { "MV", new CountryInfo("MV", "MDV", "Maldives", "960", "MVR", "Male", "dv") },
            { "NP", new CountryInfo("NP", "NPL", "Népal", "977", "NPR", "Kathmandou", "ne") },
            { "BT", new CountryInfo("BT", "BTN", "Bhoutan", "975", "BTN", "Thimphou", "dz") },
            { "PK", new CountryInfo("PK", "PAK", "Pakistan", "92", "PKR", "Islamabad", "ur") },
            { "AF", new CountryInfo("AF", "AFG", "Afghanistan", "93", "AFN", "Kaboul", "ps") },
            { "IR", new CountryInfo("IR", "IRN", "Iran", "98", "IRR", "Téhéran", "fa") },
            { "IQ", new CountryInfo("IQ", "IRQ", "Irak", "964", "IQD", "Bagdad", "ar") },
            { "SY", new CountryInfo("SY", "SYR", "Syrie", "963", "SYP", "Damas", "ar") },
            { "LB", new CountryInfo("LB", "LBN", "Liban", "961", "LBP", "Beyrouth", "ar") },
            { "JO", new CountryInfo("JO", "JOR", "Jordanie", "962", "JOD", "Amman", "ar") },
            { "PS", new CountryInfo("PS", "PSE", "Palestine", "970", "ILS", "Ramallah", "ar") },
            { "IL", new CountryInfo("IL", "ISR", "Israël", "972", "ILS", "Jérusalem", "he") },
            { "KZ", new CountryInfo("KZ", "KAZ", "Kazakhstan", "7", "KZT", "Astana", "kk") },
            { "KG", new CountryInfo("KG", "KGZ", "Kirghizistan", "996", "KGS", "Bichkek", "ky") },
            { "UZ", new CountryInfo("UZ", "UZB", "Ouzbékistan", "998", "UZS", "Tachkent", "uz") },
            { "TM", new CountryInfo("TM", "TKM", "Turkménistan", "993", "TMT", "Achgabat", "tk") },
            { "TJ", new CountryInfo("TJ", "TJK", "Tadjikistan", "992", "TJS", "Douchanbé", "tg") },
            { "MN", new CountryInfo("MN", "MNG", "Mongolie", "976", "MNT", "Oulan-Bator", "mn") },
            { "AZ", new CountryInfo("AZ", "AZE", "Azerbaïdjan", "994", "AZN", "Bakou", "az") },
            { "GE", new CountryInfo("GE", "GEO", "Géorgie", "995", "GEL", "Tbilissi", "ka") },
            { "AM", new CountryInfo("AM", "ARM", "Arménie", "374", "AMD", "Erevan", "hy") },
            { "TL", new CountryInfo("TL", "TLS", "Timor oriental", "670", "USD", "Dili", "pt") },
            { "HK", new CountryInfo("HK", "HKG", "Hong Kong", "852", "HKD", "Hong Kong", "zh") },
            { "MO", new CountryInfo("MO", "MAC", "Macao", "853", "MOP", "Macao", "zh") },
            { "TW", new CountryInfo("TW", "TWN", "Taïwan", "886", "TWD", "Taipei", "zh") },
            
            // Moyen-Orient complet
            { "SA", new CountryInfo("SA", "SAU", "Arabie Saoudite", "966", "SAR", "Riyad", "ar") },
            { "AE", new CountryInfo("AE", "ARE", "Émirats Arabes Unis", "971", "AED", "Abu Dhabi", "ar") },
            { "QA", new CountryInfo("QA", "QAT", "Qatar", "974", "QAR", "Doha", "ar") },
            { "KW", new CountryInfo("KW", "KWT", "Koweït", "965", "KWD", "Koweït City", "ar") },
            { "BH", new CountryInfo("BH", "BHR", "Bahreïn", "973", "BHD", "Manama", "ar") },
            { "OM", new CountryInfo("OM", "OMN", "Oman", "968", "OMR", "Mascate", "ar") },
            { "YE", new CountryInfo("YE", "YEM", "Yémen", "967", "YER", "Sanaa", "ar") },
            { "TR", new CountryInfo("TR", "TUR", "Turquie", "90", "TRY", "Ankara", "tr") },
            
            // Océanie complète
            { "AU", new CountryInfo("AU", "AUS", "Australie", "61", "AUD", "Canberra", "en") },
            { "NZ", new CountryInfo("NZ", "NZL", "Nouvelle-Zélande", "64", "NZD", "Wellington", "en") },
            { "FJ", new CountryInfo("FJ", "FJI", "Fidji", "679", "FJD", "Suva", "en") },
            { "PG", new CountryInfo("PG", "PNG", "Papouasie-Nouvelle-Guinée", "675", "PGK", "Port Moresby", "en") },
            { "VU", new CountryInfo("VU", "VUT", "Vanuatu", "678", "VUV", "Port Vila", "en") },
            { "WS", new CountryInfo("WS", "WSM", "Samoa", "685", "WST", "Apia", "en") },
            { "TO", new CountryInfo("TO", "TON", "Tonga", "676", "TOP", "Nuku'alofa", "en") },
            { "SB", new CountryInfo("SB", "SLB", "Îles Salomon", "677", "SBD", "Honiara", "en") },
            { "KI", new CountryInfo("KI", "KIR", "Kiribati", "686", "AUD", "Tarawa", "en") },
            { "TV", new CountryInfo("TV", "TUV", "Tuvalu", "688", "AUD", "Funafuti", "en") },
            { "NR", new CountryInfo("NR", "NRU", "Nauru", "674", "AUD", "Yaren", "en") },
            { "PW", new CountryInfo("PW", "PLW", "Palaos", "680", "USD", "Ngerulmud", "en") },
            { "FM", new CountryInfo("FM", "FSM", "États Fédérés de Micronésie", "691", "USD", "Palikir", "en") },
            { "MH", new CountryInfo("MH", "MHL", "Îles Marshall", "692", "USD", "Majuro", "en") },
            { "NC", new CountryInfo("NC", "NCL", "Nouvelle-Calédonie", "687", "XPF", "Nouméa", "fr") },
            { "PF", new CountryInfo("PF", "PYF", "Polynésie Française", "689", "XPF", "Papeete", "fr") },
            { "AS", new CountryInfo("AS", "ASM", "Samoa Américaines", "1", "USD", "Pago Pago", "en") },
            { "GU", new CountryInfo("GU", "GUM", "Guam", "1", "USD", "Hagåtña", "en") },
            { "MP", new CountryInfo("MP", "MNP", "Îles Mariannes du Nord", "1", "USD", "Saipan", "en") },
            { "VI", new CountryInfo("VI", "VIR", "Îles Vierges Américaines", "1", "USD", "Charlotte Amalie", "en") },
            { "CK", new CountryInfo("CK", "COK", "Îles Cook", "682", "NZD", "Avarua", "en") },
            { "NU", new CountryInfo("NU", "NIU", "Niue", "683", "NZD", "Alofi", "en") },
            { "TK", new CountryInfo("TK", "TKL", "Tokelau", "690", "NZD", "Fakaofo", "en") },
            { "WF", new CountryInfo("WF", "WLF", "Wallis-et-Futuna", "681", "XPF", "Mata-Utu", "fr") },
            { "PN", new CountryInfo("PN", "PCN", "Pitcairn", "64", "NZD", "Adamstown", "en") }
        };

        private static readonly Dictionary<string, string> _iso2ToIso3 = _countries.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Iso3);
        private static readonly Dictionary<string, string> _iso3ToIso2 = _countries.ToDictionary(kvp => kvp.Value.Iso3, kvp => kvp.Key);
        private static readonly Dictionary<string, string> _phoneToIso2 = new();
        private static readonly Dictionary<string, CountryInfo> _currencyToCountries = new();

        static CountryUtils()
        {
            // Initialiser les mappings téléphone -> ISO2
            foreach (var kvp in _countries)
            {
                var phoneCode = kvp.Value.PhoneCode;
                if (!_phoneToIso2.ContainsKey(phoneCode))
                {
                    _phoneToIso2[phoneCode] = kvp.Key;
                }
            }

            // Initialiser les mappings devise -> pays
            foreach (var kvp in _countries)
            {
                var currency = kvp.Value.CurrencyCode;
                if (!_currencyToCountries.ContainsKey(currency))
                {
                    _currencyToCountries[currency] = kvp.Value;
                }
            }
        }

        /// <summary>
        /// Returns the country with the given ISO 3166-1 alpha-2 code, ignoring case and surrounding spaces.
        /// </summary>
        /// <returns>The shared table entry (changing its properties affects later lookups), or null if the code is blank or unknown.</returns>
        public static CountryInfo? GetCountryByIso2(string iso2Code)
        {
            if (string.IsNullOrWhiteSpace(iso2Code))
                return null;

            var normalizedCode = iso2Code.ToUpperInvariant().Trim();
            return _countries.TryGetValue(normalizedCode, out var country) ? country : null;
        }

        /// <summary>
        /// Returns the country with the given three-letter code, ignoring case and surrounding spaces.
        /// </summary>
        /// <returns>The country, or null if the code is blank or unknown.</returns>
        public static CountryInfo? GetCountryByIso3(string iso3Code)
        {
            if (string.IsNullOrWhiteSpace(iso3Code))
                return null;

            var normalizedCode = iso3Code.ToUpperInvariant().Trim();
            return _iso3ToIso2.TryGetValue(normalizedCode, out var iso2) ? _countries[iso2] : null;
        }

        /// <summary>
        /// Returns one country for a dialing code. When several countries share the code, only the first one of the
        /// table is returned (for example US for "1" and RU for "7").
        /// </summary>
        /// <param name="phoneCode">Dialing code digits without "+" or "00".</param>
        /// <returns>The country, or null if the code is blank or unknown.</returns>
        public static CountryInfo? GetCountryByPhoneCode(string phoneCode)
        {
            if (string.IsNullOrWhiteSpace(phoneCode))
                return null;

            var normalizedCode = phoneCode.Trim();
            return _phoneToIso2.TryGetValue(normalizedCode, out var iso2) ? _countries[iso2] : null;
        }

        /// <summary>
        /// Returns one country using the currency. When several countries share it, only the first one of the table
        /// is returned (for example BF for XOF, CM for XAF and FR for EUR).
        /// </summary>
        /// <param name="currencyCode">Currency code; case is ignored.</param>
        /// <returns>The country, or null if the code is blank or unknown.</returns>
        public static CountryInfo? GetCountryByCurrency(string currencyCode)
        {
            if (string.IsNullOrWhiteSpace(currencyCode))
                return null;

            var normalizedCode = currencyCode.ToUpperInvariant().Trim();
            return _currencyToCountries.TryGetValue(normalizedCode, out var country) ? country : null;
        }

        private const int MaxSearchedNameLength = 100;

        /// <summary>
        /// Finds a country by its French name, ignoring case, accents and hyphens. An exact match is tried first,
        /// then the first name starting with the text, the first name containing it, and last the longest country
        /// name found as whole words inside the text. A partial text can therefore return another country than the
        /// one intended.
        /// </summary>
        /// <param name="countryName">French country name, part of it, or a text containing it.</param>
        /// <returns>The country, or null if nothing matches, if the text has no letter or digit, or if it is longer than 100 characters once normalized.</returns>
        public static CountryInfo? GetCountryByName(string countryName)
        {
            if (string.IsNullOrWhiteSpace(countryName))
                return null;

            var name = NormalizeName(countryName);

            // The longest country name has about 30 characters: a much longer text is not a name,
            // and searching it would cost time for nothing
            if (name.Length == 0 || name.Length > MaxSearchedNameLength)
                return null;

            var compare = CultureInfo.InvariantCulture.CompareInfo;
            const CompareOptions Loose = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
            var countries = _countries.Values.Select(c => (Country: c, Name: NormalizeName(c.Name))).ToList();

            // Exact name first (case, accents, hyphens ignored), so that "Nigeria" is not answered with "Niger";
            // then a name starting with the text, a name containing it,
            // and last the longest name found as whole words inside the text
            return countries.FirstOrDefault(c => compare.Compare(c.Name, name, Loose) == 0).Country
                ?? countries.FirstOrDefault(c => compare.IsPrefix(c.Name, name, Loose)).Country
                ?? countries.FirstOrDefault(c => compare.IndexOf(c.Name, name, Loose) >= 0).Country
                ?? countries
                    .Where(c => ContainsWholeWords(name, c.Name, compare, Loose))
                    .OrderByDescending(c => c.Name.Length)
                    .Select(c => c.Country)
                    .FirstOrDefault();
        }

        // Hyphens of any kind and white space (tabs and line breaks included) count as one space,
        // typographic apostrophes as a plain one; invisible and control characters are dropped.
        // A text without any letter or digit gives an empty string.
        private static string NormalizeName(string value)
        {
            var builder = new System.Text.StringBuilder(value.Length);
            var hasLetterOrDigit = false;

            foreach (var c in value)
            {
                var category = char.GetUnicodeCategory(c);
                var isSeparator = char.IsWhiteSpace(c) || category == UnicodeCategory.DashPunctuation;

                if (isSeparator)
                {
                    if (builder.Length > 0 && builder[builder.Length - 1] != ' ')
                        builder.Append(' ');
                }
                else if (category != UnicodeCategory.Format && category != UnicodeCategory.Control)
                {
                    builder.Append(c == '\u2019' || c == '\u02BC' ? '\'' : c);
                    hasLetterOrDigit |= char.IsLetterOrDigit(c);
                }
            }

            return hasLetterOrDigit ? builder.ToString().TrimEnd() : string.Empty;
        }

        // True when "words" appears in "text" without a letter or digit right before or right after it
        private static bool ContainsWholeWords(string text, string words, CompareInfo compare, CompareOptions options)
        {
            var start = 0;
            while (start < text.Length)
            {
                var index = compare.IndexOf(text.AsSpan(start), words, options, out var matchLength);
                if (index < 0)
                    return false;

                index += start;

                var end = index + matchLength;
                var freeBefore = index == 0 || !char.IsLetterOrDigit(text[index - 1]);
                var freeAfter = end >= text.Length || !char.IsLetterOrDigit(text[end]);
                if (freeBefore && freeAfter)
                    return true;

                start = index + 1;
            }

            return false;
        }

        /// <summary>
        /// Converts a three-letter country code to the two-letter code.
        /// </summary>
        /// <returns>The alpha-2 code, or null if the input is blank or unknown.</returns>
        public static string? GetIso2FromIso3(string iso3Code)
        {
            if (string.IsNullOrWhiteSpace(iso3Code))
                return null;

            var normalizedCode = iso3Code.ToUpperInvariant().Trim();
            return _iso3ToIso2.TryGetValue(normalizedCode, out var iso2) ? iso2 : null;
        }

        /// <summary>
        /// Converts a two-letter country code to the three-letter code.
        /// </summary>
        /// <returns>The alpha-3 code, or null if the input is blank or unknown.</returns>
        public static string? GetIso3FromIso2(string iso2Code)
        {
            if (string.IsNullOrWhiteSpace(iso2Code))
                return null;

            var normalizedCode = iso2Code.ToUpperInvariant().Trim();
            return _iso2ToIso3.TryGetValue(normalizedCode, out var iso3) ? iso3 : null;
        }

        /// <summary>
        /// Returns the dialing code (without "+") of a country given by its two-letter code.
        /// </summary>
        /// <returns>The dialing code, or null if the country is unknown.</returns>
        public static string? GetPhoneCodeFromIso2(string iso2Code)
        {
            var country = GetCountryByIso2(iso2Code);
            return country?.PhoneCode;
        }

        /// <summary>
        /// Returns the dialing code (without "+") of a country given by its three-letter code.
        /// </summary>
        /// <returns>The dialing code, or null if the country is unknown.</returns>
        public static string? GetPhoneCodeFromIso3(string iso3Code)
        {
            var country = GetCountryByIso3(iso3Code);
            return country?.PhoneCode;
        }

        /// <summary>
        /// Returns the currency code of a country given by its two-letter code. The table holds one currency per
        /// country.
        /// </summary>
        /// <returns>The currency code, or null if the country is unknown.</returns>
        public static string? GetCurrencyFromIso2(string iso2Code)
        {
            var country = GetCountryByIso2(iso2Code);
            return country?.CurrencyCode;
        }

        /// <summary>
        /// Returns the currency code of a country given by its three-letter code. The table holds one currency per
        /// country.
        /// </summary>
        /// <returns>The currency code, or null if the country is unknown.</returns>
        public static string? GetCurrencyFromIso3(string iso3Code)
        {
            var country = GetCountryByIso3(iso3Code);
            return country?.CurrencyCode;
        }

        /// <summary>
        /// Returns the capital, as a French name, of a country given by its two-letter code.
        /// </summary>
        /// <returns>The capital, or null if the country is unknown.</returns>
        public static string? GetCapitalFromIso2(string iso2Code)
        {
            var country = GetCountryByIso2(iso2Code);
            return country?.Capital;
        }

        /// <summary>
        /// Returns the capital, as a French name, of a country given by its three-letter code.
        /// </summary>
        /// <returns>The capital, or null if the country is unknown.</returns>
        public static string? GetCapitalFromIso3(string iso3Code)
        {
            var country = GetCountryByIso3(iso3Code);
            return country?.Capital;
        }

        /// <summary>
        /// Returns the language code of a country given by its two-letter code. The table holds a single language
        /// per country.
        /// </summary>
        /// <returns>The language code, or null if the country is unknown.</returns>
        public static string? GetLanguageFromIso2(string iso2Code)
        {
            var country = GetCountryByIso2(iso2Code);
            return country?.LanguageCode;
        }

        /// <summary>
        /// Returns the language code of a country given by its three-letter code. The table holds a single language
        /// per country.
        /// </summary>
        /// <returns>The language code, or null if the country is unknown.</returns>
        public static string? GetLanguageFromIso3(string iso3Code)
        {
            var country = GetCountryByIso3(iso3Code);
            return country?.LanguageCode;
        }

        /// <summary>
        /// Tells whether the two-letter code is in the country table, ignoring case and surrounding spaces.
        /// </summary>
        public static bool IsValidIso2Code(string iso2Code)
        {
            return !string.IsNullOrWhiteSpace(iso2Code) && 
                   _countries.ContainsKey(iso2Code.ToUpperInvariant().Trim());
        }

        /// <summary>
        /// Tells whether the three-letter code is in the country table, ignoring case and surrounding spaces.
        /// </summary>
        public static bool IsValidIso3Code(string iso3Code)
        {
            return !string.IsNullOrWhiteSpace(iso3Code) && 
                   _iso3ToIso2.ContainsKey(iso3Code.ToUpperInvariant().Trim());
        }

        /// <summary>
        /// Tells whether the dialing code (digits without "+") belongs to a country of the table.
        /// </summary>
        public static bool IsValidPhoneCode(string phoneCode)
        {
            return !string.IsNullOrWhiteSpace(phoneCode) && 
                   _phoneToIso2.ContainsKey(phoneCode.Trim());
        }

        /// <summary>
        /// Tells whether the currency code is used by a country of the table, ignoring case and surrounding spaces.
        /// </summary>
        public static bool IsValidCurrencyCode(string currencyCode)
        {
            return !string.IsNullOrWhiteSpace(currencyCode) && 
                   _currencyToCountries.ContainsKey(currencyCode.ToUpperInvariant().Trim());
        }

        /// <summary>
        /// Returns all countries of the table, sorted by French name.
        /// </summary>
        public static IEnumerable<CountryInfo> GetAllCountries()
        {
            return _countries.Values.OrderBy(c => c.Name);
        }

        /// <summary>
        /// Returns the countries of a region as labelled by <see cref="GetRegion"/>, sorted by name; case is
        /// ignored, accents are not. Without an exact label, every region containing the text is included: "Afrique"
        /// does not include UEMOA, CEMAC, Maghreb or Océan Indien, and an empty string matches all countries.
        /// </summary>
        /// <param name="region">French region label or part of it; must not be null.</param>
        public static IEnumerable<CountryInfo> GetCountriesByRegion(string region)
        {
            var normalizedRegion = region.ToLowerInvariant().Trim();
            var regions = _countries.Values
                .Select(c => (Country: c, Region: GetRegion(c.Iso2).ToLowerInvariant()))
                .ToList();

            // Exact region first: "Asie" must not also return "Asie centrale".
            // Without an exact match, part of a region name is accepted ("Afrique").
            var exact = regions.Where(r => r.Region == normalizedRegion).ToList();
            var found = exact.Count > 0 ? exact : regions.Where(r => r.Region.Contains(normalizedRegion)).ToList();

            return found.Select(r => r.Country).OrderBy(c => c.Name);
        }

        /// <summary>
        /// Returns the countries using a currency, sorted by French name.
        /// </summary>
        /// <param name="currencyCode">Currency code, case ignored; must not be null.</param>
        public static IEnumerable<CountryInfo> GetCountriesByCurrency(string currencyCode)
        {
            var normalizedCurrency = currencyCode.ToUpperInvariant().Trim();
            return _countries.Values
                .Where(c => c.CurrencyCode.Equals(normalizedCurrency, StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => c.Name);
        }

        /// <summary>
        /// Returns the countries whose single table language matches the code, sorted by French name.
        /// </summary>
        /// <param name="languageCode">Language code such as "fr", case ignored; must not be null.</param>
        public static IEnumerable<CountryInfo> GetCountriesByLanguage(string languageCode)
        {
            var normalizedLanguage = languageCode.ToLowerInvariant().Trim();
            return _countries.Values
                .Where(c => c.LanguageCode.Equals(normalizedLanguage, StringComparison.OrdinalIgnoreCase))
                .OrderBy(c => c.Name);
        }

        /// <summary>
        /// Returns the countries whose French name, two-letter code, three-letter code or capital contains the text,
        /// sorted by name. Case is ignored, accents are not.
        /// </summary>
        /// <returns>The matches, or an empty sequence if the term is blank.</returns>
        public static IEnumerable<CountryInfo> SearchCountries(string searchTerm)
        {
            if (string.IsNullOrWhiteSpace(searchTerm))
                return Enumerable.Empty<CountryInfo>();

            var normalizedTerm = searchTerm.ToLowerInvariant().Trim();
            return _countries.Values
                .Where(c => c.Name.ToLowerInvariant().Contains(normalizedTerm) ||
                           c.Iso2.ToLowerInvariant().Contains(normalizedTerm) ||
                           c.Iso3.ToLowerInvariant().Contains(normalizedTerm) ||
                           c.Capital.ToLowerInvariant().Contains(normalizedTerm))
                .OrderBy(c => c.Name);
        }

        /// <summary>
        /// Returns the French label of the single region assigned to a country, such as "UEMOA", "CEMAC", "Maghreb",
        /// "Europe" or "Afrique de l'Ouest".
        /// </summary>
        /// <returns>The region label, or "Unknown" if the country code is blank or unknown.</returns>
        public static string GetRegion(string iso2Code)
        {
            var country = GetCountryByIso2(iso2Code);
            if (country == null)
                return "Unknown";

            return country.Iso2 switch
            {
                // UEMOA
                "BF" or "BJ" or "CI" or "GW" or "ML" or "NE" or "SN" or "TG" => "UEMOA",
                
                // CEMAC
                "CM" or "CF" or "TD" or "CG" or "GA" or "GQ" => "CEMAC",
                
                // Maghreb
                "MA" or "DZ" or "TN" or "LY" => "Maghreb",
                
                // Afrique du Nord
                "EG" or "SD" => "Afrique du Nord",
                
                // Afrique de l'Est
                "KE" or "UG" or "TZ" or "RW" or "BI" or "ET" or "SO" or "DJ" or "ER" or "SS" => "Afrique de l'Est",
                
                // Afrique Australe
                "ZA" or "ZW" or "ZM" or "MW" or "BW" or "NA" or "SZ" or "LS" or "MZ" => "Afrique Australe",
                
                // Afrique Centrale
                "CD" or "AO" => "Afrique Centrale",
                
                // Afrique de l'Ouest (non-UEMOA)
                "NG" or "GH" or "LR" or "SL" or "GM" or "GN" or "CV" or "ST" or "MR" => "Afrique de l'Ouest",
                
                // Océan Indien
                "MU" or "SC" or "KM" or "MG" => "Océan Indien",
                
                // Europe
                "FR" or "BE" or "CH" or "DE" or "IT" or "ES" or "PT" or "NL" or "LU" or "GB" or "IE" or
                "AT" or "SE" or "NO" or "DK" or "FI" or "PL" or "CZ" or "SK" or "HU" or "RO" or "BG" or
                "HR" or "SI" or "EE" or "LV" or "LT" or "GR" or "CY" or "MT" or "IS" or "AL" or "MK" or
                "ME" or "RS" or "BA" or "AD" or "MC" or "LI" or "VA" or "SM" or "RU" or "UA" or "BY" or
                "MD" or "XK" => "Europe",

                // Amérique du Nord
                "US" or "CA" or "MX" or "GL" => "Amérique du Nord",

                // Amérique du Sud
                "BR" or "AR" or "CL" or "CO" or "PE" or "VE" or "EC" or "BO" or "PY" or "UY" or "GY" or
                "SR" or "GF" => "Amérique du Sud",

                // Amérique centrale et Caraïbes
                "CR" or "PA" or "GT" or "SV" or "HN" or "NI" or "BZ" or "CU" or "JM" or "HT" or "DO" or
                "BB" or "TT" or "BS" or "VI" or "AG" or "DM" or "GD" or "KN" or "LC" or "VC" or "PR" => "Amérique centrale et Caraïbes",

                // Asie
                "CN" or "JP" or "IN" or "KR" or "KP" or "TH" or "VN" or "PH" or "MY" or "SG" or "ID" or
                "BN" or "KH" or "LA" or "MM" or "BD" or "LK" or "MV" or "NP" or "BT" or "PK" or "AF" or
                "MN" or "AZ" or "GE" or "AM" or "TL" or "HK" or "MO" or "TW" => "Asie",

                // Asie centrale
                "KZ" or "KG" or "UZ" or "TM" or "TJ" => "Asie centrale",

                // Moyen-Orient
                "SA" or "AE" or "TR" or "IR" or "IQ" or "SY" or "LB" or "JO" or "PS" or "IL" or "QA" or
                "KW" or "BH" or "OM" or "YE" => "Moyen-Orient",

                // Océanie
                "AU" or "NZ" or "FJ" or "PG" or "VU" or "WS" or "TO" or "SB" or "KI" or "TV" or "NR" or
                "PW" or "FM" or "MH" or "NC" or "PF" or "AS" or "GU" or "MP" or "CK" or "NU" or "TK" or
                "WF" or "PN" => "Océanie",

                _ => "Autre"
            };
        }

        /// <summary>
        /// Tells whether the country is in the region labelled "UEMOA".
        /// </summary>
        public static bool IsInUEMOA(string iso2Code)
        {
            var region = GetRegion(iso2Code);
            return region.Equals("UEMOA", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Tells whether the country is in the region labelled "CEMAC".
        /// </summary>
        public static bool IsInCEMAC(string iso2Code)
        {
            var region = GetRegion(iso2Code);
            return region.Equals("CEMAC", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Tells whether the country is in the "UEMOA" or "Afrique de l'Ouest" region.
        /// </summary>
        public static bool IsInWestAfrica(string iso2Code)
        {
            var region = GetRegion(iso2Code);
            return region.Equals("UEMOA", StringComparison.OrdinalIgnoreCase) || 
                   region.Equals("Afrique de l'Ouest", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Tells whether the country is in the "CEMAC" or "Afrique Centrale" region.
        /// </summary>
        public static bool IsInCentralAfrica(string iso2Code)
        {
            var region = GetRegion(iso2Code);
            return region.Equals("CEMAC", StringComparison.OrdinalIgnoreCase) || 
                   region.Equals("Afrique Centrale", StringComparison.OrdinalIgnoreCase);
        }

        private static readonly string[] AfricanRegions =
        {
            "UEMOA", "CEMAC", "Maghreb", "Afrique du Nord", "Afrique de l'Est", "Afrique Australe",
            "Afrique Centrale", "Afrique de l'Ouest", "Océan Indien"
        };

        /// <summary>
        /// Tells whether the country's region is one of the African regions used by <see cref="GetRegion"/>.
        /// </summary>
        public static bool IsInAfrica(string iso2Code)
        {
            return AfricanRegions.Contains(GetRegion(iso2Code));
        }

        /// <summary>
        /// Tells whether the language recorded for the country is French. Only one language is recorded per country,
        /// so countries such as MA or CH return false.
        /// </summary>
        public static bool IsFrancophone(string iso2Code)
        {
            var country = GetCountryByIso2(iso2Code);
            return country?.LanguageCode.Equals("fr", StringComparison.OrdinalIgnoreCase) ?? false;
        }

        /// <summary>
        /// Tells whether the language recorded for the country is English. Only one language is recorded per
        /// country.
        /// </summary>
        public static bool IsAnglophone(string iso2Code)
        {
            var country = GetCountryByIso2(iso2Code);
            return country?.LanguageCode.Equals("en", StringComparison.OrdinalIgnoreCase) ?? false;
        }

        /// <summary>
        /// Tells whether the language recorded for the country is Portuguese. Only one language is recorded per
        /// country.
        /// </summary>
        public static bool IsLusophone(string iso2Code)
        {
            var country = GetCountryByIso2(iso2Code);
            return country?.LanguageCode.Equals("pt", StringComparison.OrdinalIgnoreCase) ?? false;
        }

        /// <summary>
        /// Tells whether the language recorded for the country is Arabic. Only one language is recorded per country,
        /// so TD returns false.
        /// </summary>
        public static bool IsArabophone(string iso2Code)
        {
            var country = GetCountryByIso2(iso2Code);
            return country?.LanguageCode.Equals("ar", StringComparison.OrdinalIgnoreCase) ?? false;
        }

        /// <summary>
        /// Tells whether the currency recorded for the country is XOF.
        /// </summary>
        public static bool UsesXOF(string iso2Code)
        {
            var country = GetCountryByIso2(iso2Code);
            return country?.CurrencyCode.Equals("XOF", StringComparison.OrdinalIgnoreCase) ?? false;
        }

        /// <summary>
        /// Tells whether the currency recorded for the country is XAF.
        /// </summary>
        public static bool UsesXAF(string iso2Code)
        {
            var country = GetCountryByIso2(iso2Code);
            return country?.CurrencyCode.Equals("XAF", StringComparison.OrdinalIgnoreCase) ?? false;
        }

        /// <summary>
        /// Tells whether the currency recorded for the country is EUR.
        /// </summary>
        public static bool UsesEuro(string iso2Code)
        {
            var country = GetCountryByIso2(iso2Code);
            return country?.CurrencyCode.Equals("EUR", StringComparison.OrdinalIgnoreCase) ?? false;
        }

        /// <summary>
        /// Tells whether the currency recorded for the country is USD.
        /// </summary>
        public static bool UsesUSD(string iso2Code)
        {
            var country = GetCountryByIso2(iso2Code);
            return country?.CurrencyCode.Equals("USD", StringComparison.OrdinalIgnoreCase) ?? false;
        }

        /// <summary>
        /// Returns a culture chosen from the country's language only, not from the country itself: for example fr-FR
        /// for every French-speaking country, en-US for English and ar-MA for Arabic.
        /// </summary>
        /// <returns>The culture, or the invariant culture if the country is unknown or its language is not mapped.</returns>
        public static CultureInfo GetCultureInfo(string iso2Code)
        {
            var country = GetCountryByIso2(iso2Code);
            if (country == null)
                return CultureInfo.InvariantCulture;

            return country.LanguageCode.ToLowerInvariant() switch
            {
                "fr" => new CultureInfo("fr-FR"),
                "en" => new CultureInfo("en-US"),
                "pt" => new CultureInfo("pt-PT"),
                "ar" => new CultureInfo("ar-MA"),
                "es" => new CultureInfo("es-ES"),
                "de" => new CultureInfo("de-DE"),
                "it" => new CultureInfo("it-IT"),
                "nl" => new CultureInfo("nl-NL"),
                "zh" => new CultureInfo("zh-CN"),
                "ja" => new CultureInfo("ja-JP"),
                "ko" => new CultureInfo("ko-KR"),
                "hi" => new CultureInfo("hi-IN"),
                "sw" => new CultureInfo("sw-KE"),
                "am" => new CultureInfo("am-ET"),
                "ti" => new CultureInfo("ti-ER"),
                "so" => new CultureInfo("so-SO"),
                "mg" => new CultureInfo("mg-MG"),
                "tr" => new CultureInfo("tr-TR"),
                _ => CultureInfo.InvariantCulture
            };
        }

        /// <summary>
        /// Returns the currency symbol of the culture given by <see cref="GetCultureInfo"/>, which is not
        /// necessarily the country's currency (a French-speaking XOF country gets the euro sign).
        /// </summary>
        /// <returns>The symbol (the generic currency sign for unmapped languages), or an empty string if the country is unknown.</returns>
        public static string GetCurrencySymbol(string iso2Code)
        {
            var country = GetCountryByIso2(iso2Code);
            if (country == null)
                return "";

            var culture = GetCultureInfo(iso2Code);
            return culture.NumberFormat.CurrencySymbol;
        }

        /// <summary>
        /// Formats an amount with the currency format of the culture given by <see cref="GetCultureInfo"/>. The
        /// symbol and decimals are those of that culture, not of the country's currency (a French-speaking XOF
        /// country gets euros).
        /// </summary>
        /// <param name="amount">Amount to format; no conversion is applied.</param>
        /// <param name="iso2Code">Two-letter country code used to choose the culture.</param>
        public static string FormatCurrency(decimal amount, string iso2Code)
        {
            var culture = GetCultureInfo(iso2Code);
            return amount.ToString("C", culture);
        }

        /// <summary>
        /// Formats a number with the "N" format of the culture given by <see cref="GetCultureInfo"/> (invariant
        /// culture for unknown countries).
        /// </summary>
        public static string FormatNumber(decimal number, string iso2Code)
        {
            var culture = GetCultureInfo(iso2Code);
            return number.ToString("N", culture);
        }

        /// <summary>
        /// Formats a date with the short date pattern of the culture given by <see cref="GetCultureInfo"/>
        /// (invariant culture for unknown countries).
        /// </summary>
        public static string FormatDate(DateTime date, string iso2Code)
        {
            var culture = GetCultureInfo(iso2Code);
            return date.ToString("d", culture);
        }

        /// <summary>
        /// Returns a fixed UTC offset label for a country, without daylight saving time. Many countries of the table
        /// are not covered; US, CA, MX and BR return a text describing several zones.
        /// </summary>
        /// <param name="iso2Code">Two-letter country code, case ignored; must not be null and is not trimmed.</param>
        /// <returns>A label such as "UTC+1", or "Unknown" for countries not covered.</returns>
        public static string GetTimeZone(string iso2Code)
        {
            return iso2Code.ToUpperInvariant() switch
            {
                // Afrique de l'Ouest (UTC+0)
                "BF" or "BJ" or "CI" or "GN" or "ML" or "NE" or "SN" or "TG" or "GH" or "SL" or "GM" or "GW" or "LR" => "UTC+0",
                
                // Afrique de l'Ouest (UTC+1)
                "NG" => "UTC+1",
                
                // Afrique Centrale (UTC+1)
                "CM" or "CF" or "TD" or "CG" or "GA" or "GQ" or "CD" or "AO" => "UTC+1",
                
                // Afrique de l'Est (UTC+2)
                "KE" or "UG" or "RW" or "BI" or "TZ" or "ET" or "DJ" => "UTC+3",
                
                // Afrique de l'Est (UTC+3)
                "SO" => "UTC+3",
                
                // Afrique Australe (UTC+2)
                "ZA" or "ZW" or "ZM" or "MW" => "UTC+2",
                
                // Afrique Australe (UTC+2)
                "BW" or "NA" => "UTC+2",
                
                // Afrique Australe (UTC+2)
                "SZ" or "LS" => "UTC+2",
                
                // Océan Indien (UTC+3)
                "MU" or "SC" => "UTC+4",
                
                // Océan Indien (UTC+3)
                "KM" => "UTC+3",
                
                // Océan Indien (UTC+3)
                "MG" => "UTC+3",
                
                // Maghreb (UTC+1)
                "MA" or "DZ" or "TN" => "UTC+1",
                
                // Afrique du Nord (UTC+2)
                "EG" => "UTC+2",
                
                // Europe (UTC+1)
                "FR" or "DE" or "CH" or "IT" or "ES" or "NL" or "BE" or "LU" => "UTC+1",
                
                // Europe (UTC+0)
                "GB" or "IE" or "PT" => "UTC+0",
                
                // Amérique du Nord
                "US" => "Multiple (EST, CST, MST, PST)",
                "CA" => "Multiple (EST, CST, MST, PST)",
                "MX" => "UTC-6 to UTC-8",
                
                // Amérique du Sud
                "BR" => "UTC-3 to UTC-5",
                "AR" => "UTC-3",
                
                // Asie
                "CN" => "UTC+8",
                "JP" => "UTC+9",
                "KR" => "UTC+9",
                "IN" => "UTC+5:30",
                
                // Moyen-Orient
                "SA" => "UTC+3",
                "AE" => "UTC+4",
                "TR" => "UTC+3",
                
                _ => "Unknown"
            };
        }

        /// <summary>
        /// Compares the labels returned by <see cref="GetTimeZone"/>. Two countries that are not covered both give
        /// "Unknown" and are reported as the same time zone.
        /// </summary>
        public static bool IsSameTimeZone(string iso2Code1, string iso2Code2)
        {
            var timezone1 = GetTimeZone(iso2Code1);
            var timezone2 = GetTimeZone(iso2Code2);
            return timezone1.Equals(timezone2, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Returns the UTC offset matching the label of <see cref="GetTimeZone"/>, without daylight saving time.
        /// </summary>
        /// <returns>The offset, or zero when the country is not covered or has several zones (US, CA, MX, BR), which cannot be told apart from a real UTC+0.</returns>
        public static TimeSpan GetTimeOffset(string iso2Code)
        {
            var timezone = GetTimeZone(iso2Code);
            
            return timezone switch
            {
                "UTC+0" => TimeSpan.FromHours(0),
                "UTC+1" => TimeSpan.FromHours(1),
                "UTC+2" => TimeSpan.FromHours(2),
                "UTC+3" => TimeSpan.FromHours(3),
                "UTC+4" => TimeSpan.FromHours(4),
                "UTC+5:30" => TimeSpan.FromHours(5.5),
                "UTC+8" => TimeSpan.FromHours(8),
                "UTC+9" => TimeSpan.FromHours(9),
                "UTC-3" => TimeSpan.FromHours(-3),
                "UTC-5" => TimeSpan.FromHours(-5),
                "UTC-6" => TimeSpan.FromHours(-6),
                "UTC-8" => TimeSpan.FromHours(-8),
                _ => TimeSpan.Zero
            };
        }

        /// <summary>
        /// Adds the offset of <see cref="GetTimeOffset"/> to a UTC date. The date is unchanged when the offset is
        /// unknown, and its Kind is not modified.
        /// </summary>
        public static DateTime ConvertToCountryTime(DateTime utcDateTime, string iso2Code)
        {
            var offset = GetTimeOffset(iso2Code);
            return utcDateTime.Add(offset);
        }

        /// <summary>
        /// Subtracts the offset of <see cref="GetTimeOffset"/> from a local date. The date is unchanged when the
        /// offset is unknown, and its Kind is not modified.
        /// </summary>
        public static DateTime ConvertFromCountryTime(DateTime localDateTime, string iso2Code)
        {
            var offset = GetTimeOffset(iso2Code);
            return localDateTime.Subtract(offset);
        }
    }

    /// <summary>
    /// Data of one country in the <see cref="CountryUtils"/> table.
    /// </summary>
    public class CountryInfo
    {
        /// <summary>
        /// ISO 3166-1 alpha-2 code.
        /// </summary>
        public string Iso2 { get; set; } = string.Empty;
        /// <summary>
        /// Three-letter country code.
        /// </summary>
        public string Iso3 { get; set; } = string.Empty;
        /// <summary>
        /// Country name, in French in the built-in table.
        /// </summary>
        public string Name { get; set; } = string.Empty;
        /// <summary>
        /// International dialing code, without "+".
        /// </summary>
        public string PhoneCode { get; set; } = string.Empty;
        /// <summary>
        /// Currency code.
        /// </summary>
        public string CurrencyCode { get; set; } = string.Empty;
        /// <summary>
        /// Capital city, in French or local spelling in the built-in table.
        /// </summary>
        public string Capital { get; set; } = string.Empty;
        /// <summary>
        /// Two-letter language code; one language per country.
        /// </summary>
        public string LanguageCode { get; set; } = string.Empty;

        /// <summary>
        /// Creates a country entry; the values are stored as given, without validation.
        /// </summary>
        public CountryInfo(string iso2, string iso3, string name, string phoneCode, string currencyCode, string capital, string languageCode)
        {
            Iso2 = iso2;
            Iso3 = iso3;
            Name = name;
            PhoneCode = phoneCode;
            CurrencyCode = currencyCode;
            Capital = capital;
            LanguageCode = languageCode;
        }

        /// <summary>
        /// Returns the name followed by the two-letter code in parentheses.
        /// </summary>
        public override string ToString()
        {
            return $"{Name} ({Iso2})";
        }
    }

    /// <summary>
    /// Fixed lists of two-letter country codes by region and language. They are maintained separately from
    /// <see cref="CountryUtils"/> and are not exhaustive.
    /// </summary>
    public static class RegionInfo
    {
        /// <summary>
        /// Country codes of the UEMOA list.
        /// </summary>
        public static readonly string[] UEMOA_Countries = { "BF", "BJ", "CI", "GW", "ML", "NE", "SN", "TG" };
        /// <summary>
        /// Country codes of the CEMAC list.
        /// </summary>
        public static readonly string[] CEMAC_Countries = { "CM", "CF", "TD", "CG", "GA", "GQ" };
        /// <summary>
        /// Country codes of the Maghreb list.
        /// </summary>
        public static readonly string[] Maghreb_Countries = { "MA", "DZ", "TN", "LY" };
        /// <summary>
        /// Country codes of the West Africa list, UEMOA members included.
        /// </summary>
        public static readonly string[] WestAfrica_Countries = { "BF", "BJ", "CI", "GN", "ML", "NE", "SN", "TG", "NG", "GH", "LR", "SL", "GM", "GW", "CV", "ST", "MR" };
        /// <summary>
        /// Country codes of the Central Africa list, CEMAC members included.
        /// </summary>
        public static readonly string[] CentralAfrica_Countries = { "CM", "CF", "TD", "CG", "GA", "GQ", "CD", "AO" };
        /// <summary>
        /// Country codes of the East Africa list.
        /// </summary>
        public static readonly string[] EastAfrica_Countries = { "KE", "UG", "TZ", "RW", "BI", "ET", "SO", "DJ", "ER", "SS" };
        /// <summary>
        /// Country codes of the Southern Africa list.
        /// </summary>
        public static readonly string[] SouthernAfrica_Countries = { "ZA", "ZW", "ZM", "MW", "BW", "NA", "SZ", "LS", "MZ" };
        /// <summary>
        /// Selected French-speaking countries. The list differs from <see cref="CountryUtils.IsFrancophone"/> (it
        /// includes MA and CH, for example).
        /// </summary>
        public static readonly string[] Francophone_Countries = { "BF", "BJ", "CI", "GN", "ML", "NE", "SN", "TG", "CM", "CF", "TD", "CG", "GA", "GQ", "CD", "MA", "DZ", "TN", "FR", "BE", "CH", "LU" };
        /// <summary>
        /// Selected English-speaking countries. The list differs from <see cref="CountryUtils.IsAnglophone"/> (it
        /// includes ET and TZ, for example).
        /// </summary>
        public static readonly string[] Anglophone_Countries = { "NG", "GH", "LR", "SL", "GM", "KE", "UG", "TZ", "RW", "ET", "ZA", "ZW", "ZM", "MW", "BW", "NA", "SZ", "LS", "GB", "IE", "US", "CA" };
        /// <summary>
        /// Selected Portuguese-speaking countries.
        /// </summary>
        public static readonly string[] Lusophone_Countries = { "GW", "CV", "ST", "PT", "AO", "MZ", "BR" };
        /// <summary>
        /// Selected Arabic-speaking countries. The list differs from <see cref="CountryUtils.IsArabophone"/> (it
        /// includes TD and DJ, for example).
        /// </summary>
        public static readonly string[] Arabophone_Countries = { "MA", "DZ", "TN", "LY", "EG", "SA", "AE", "TD", "DJ", "KM", "SO" };
    }
}
