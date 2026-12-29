using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Organizer;

namespace NzbDrone.Core.Parser
{
    public static class IsoLanguages
    {
        private static readonly HashSet<IsoLanguage> All = new HashSet<IsoLanguage>
                                                           {
                                                               new IsoLanguage("en", "", "eng", Language.English),
                                                               new IsoLanguage("fr", "fr", "fra", Language.French),
                                                               new IsoLanguage("es", "", "spa", Language.Spanish),
                                                               new IsoLanguage("de", "de", "deu", Language.German),
                                                               new IsoLanguage("it", "", "ita", Language.Italian),
                                                               new IsoLanguage("da", "", "dan", Language.Danish),
                                                               new IsoLanguage("nl", "", "nld", Language.Dutch),
                                                               new IsoLanguage("ja", "", "jpn", Language.Japanese),
                                                               new IsoLanguage("is", "", "isl", Language.Icelandic),
                                                               new IsoLanguage("zh", "cn", "zho", Language.Chinese),
                                                               new IsoLanguage("ru", "", "rus", Language.Russian),
                                                               new IsoLanguage("pl", "", "pol", Language.Polish),
                                                               new IsoLanguage("vi", "", "vie", Language.Vietnamese),
                                                               new IsoLanguage("sv", "", "swe", Language.Swedish),
                                                               new IsoLanguage("no", "", "nor", Language.Norwegian),
                                                               new IsoLanguage("nb", "", "nob", Language.Norwegian), // Norwegian Bokmål
                                                               new IsoLanguage("fi", "", "fin", Language.Finnish),
                                                               new IsoLanguage("tr", "", "tur", Language.Turkish),
                                                               new IsoLanguage("pt", "pt", "por", Language.Portuguese),
                                                               new IsoLanguage("nl", "", "nld", Language.Flemish),
                                                               new IsoLanguage("el", "", "ell", Language.Greek),
                                                               new IsoLanguage("ko", "", "kor", Language.Korean),
                                                               new IsoLanguage("hu", "", "hun", Language.Hungarian),
                                                               new IsoLanguage("he", "", "heb", Language.Hebrew),
                                                               new IsoLanguage("lt", "", "lit", Language.Lithuanian),
                                                               new IsoLanguage("cs", "", "ces", Language.Czech),
                                                               new IsoLanguage("ar", "", "ara", Language.Arabic),
                                                               new IsoLanguage("hi", "", "hin", Language.Hindi),
                                                               new IsoLanguage("bg", "", "bul", Language.Bulgarian),
                                                               new IsoLanguage("ml", "", "mal", Language.Malayalam),
                                                               new IsoLanguage("uk", "", "ukr", Language.Ukrainian),
                                                               new IsoLanguage("sk", "", "slk", Language.Slovak),
                                                               new IsoLanguage("th", "th", "tha", Language.Thai),
                                                               new IsoLanguage("pt", "br", "por", Language.PortugueseBrazil),
                                                               new IsoLanguage("es", "mx", "spa", Language.SpanishLatino),
                                                               new IsoLanguage("ro", "", "ron", Language.Romanian),
                                                               new IsoLanguage("lv", "", "lav", Language.Latvian),
                                                               new IsoLanguage("fa", "", "fas", Language.Persian),
                                                               new IsoLanguage("ca", "", "cat", Language.Catalan),
                                                               new IsoLanguage("hr", "", "hrv", Language.Croatian),
                                                               new IsoLanguage("sr", "", "srp", Language.Serbian),
                                                               new IsoLanguage("bs", "", "bos", Language.Bosnian),
                                                               new IsoLanguage("et", "", "est", Language.Estonian),
                                                               new IsoLanguage("ta", "", "tam", Language.Tamil),
                                                               new IsoLanguage("id", "", "ind", Language.Indonesian),
                                                               new IsoLanguage("mk", "", "mkd", Language.Macedonian),
                                                               new IsoLanguage("sl", "", "slv", Language.Slovenian),
                                                               new IsoLanguage("az", "", "aze", Language.Azerbaijani),
                                                               new IsoLanguage("uz", "", "uzb", Language.Uzbek),
                                                               new IsoLanguage("ms", "", "msa", Language.Malay),
                                                               new IsoLanguage("ur", "", "urd", Language.Urdu),
                                                               new IsoLanguage("rm", "", "roh", Language.Romansh),
                                                               new IsoLanguage("ka", "", "kat", Language.Georgian),
                                                               new IsoLanguage("ga", "", "gle", Language.Irish)
                                                           };

        // Keep the existing short code for the default language. Add a region only
        // when a different language in the catalog would otherwise use the same code.
        private static readonly IReadOnlyDictionary<Language, string> RegionalSubtitleCodes = All
            .GroupBy(language => language.TwoLetterCode)
            .SelectMany(group => group.Skip(1).Where(language => language.Language != group.First().Language &&
                                                               !string.IsNullOrEmpty(language.CountryCode)))
            .ToDictionary(language => language.Language,
                          language => $"{language.TwoLetterCode}-{language.CountryCode.ToUpperInvariant()}");

        private static readonly HashSet<string> SubtitleCultures = CultureInfo.GetCultures(CultureTypes.SpecificCultures)
            .Select(culture => culture.Name)
            .Concat(RegionalSubtitleCodes.Values)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Resolve an explicit locale separately from the default code used to write a language.
        internal static IsoLanguage FindRegionalSubtitleLanguage(string code)
        {
            return SubtitleCultures.Contains(code) ? Find(code) ?? Find(code[..2]) : null;
        }

        public static string GetSubtitleCode(Language language)
        {
            return RegionalSubtitleCodes.TryGetValue(language, out var code) ? code : Get(language)?.TwoLetterCode;
        }

        private static readonly Dictionary<string, Language> AlternateIsoCodeMappings = new Dictionary<string, Language>
        {
            { "cze", Language.Czech },
            { "dut", Language.Dutch },
            { "mac", Language.Macedonian },
            { "rum", Language.Romanian },
            { "yue", Language.Chinese },
            { "zhtw", Language.Chinese }
        };

        public static IsoLanguage Find(string isoCode)
        {
            var isoArray = isoCode.Split('-');
            var langCode = isoArray[0].ToLowerInvariant();

            if (langCode.Length == 2)
            {
                // Lookup ISO639-1 code
                var isoLanguages = All.Where(l => l.TwoLetterCode == langCode).ToList();

                if (isoArray.Length > 1)
                {
                    isoLanguages = isoLanguages.Any(l => l.CountryCode == isoArray[1].ToLowerInvariant()) ?
                        isoLanguages.Where(l => l.CountryCode == isoArray[1].ToLowerInvariant()).ToList() :
                        isoLanguages.Where(l => string.IsNullOrEmpty(l.CountryCode)).ToList();
                }

                return isoLanguages.FirstOrDefault();
            }
            else if (AlternateIsoCodeMappings.TryGetValue(isoCode, out var alternateLanguage))
            {
                return Get(alternateLanguage);
            }
            else if (langCode.Length == 3)
            {
                // Lookup ISO639-2T code
                if (FileNameBuilder.Iso639BTMap.TryGetValue(langCode, out var mapped))
                {
                    langCode = mapped;
                }

                return All.FirstOrDefault(l => l.ThreeLetterCode == langCode);
            }

            return null;
        }

        public static IsoLanguage Get(Language language)
        {
            return All.FirstOrDefault(l => l.Language == language);
        }

        public static IsoLanguage FindByName(string name)
        {
            return All.FirstOrDefault(l => l.Language.Name.Equals(name, StringComparison.InvariantCultureIgnoreCase));
        }
    }
}
