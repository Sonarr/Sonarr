using System.Collections.Generic;
using System.Text.RegularExpressions;
using NzbDrone.Core.Languages;

namespace NzbDrone.Core.Tv
{
    public static class SeriesTitleNormalizer
    {
        private static readonly Dictionary<int, string> PreComputedTitles = new()
        {
            { 281588, "a to z" },
        };

        // English articles are always removed by Parser.NormalizeTitle
        private static readonly Dictionary<Language, Regex> ArticleRegexes = new()
        {
            { Language.Dutch, BuildArticleRegex(@"de|het|een") },
            { Language.Flemish, BuildArticleRegex(@"de|het|een") },
            { Language.French, BuildArticleRegex(@"le|la|les|un|une", @"l") },
            { Language.German, BuildArticleRegex(@"der|die|das|ein|eine") },
            { Language.Italian, BuildArticleRegex(@"il|lo|la|i|gli|le|un|uno|una", @"l|un") },
            { Language.Portuguese, BuildArticleRegex(@"o|os|as|um|uma") },
            { Language.PortugueseBrazil, BuildArticleRegex(@"o|os|as|um|uma") },
            { Language.Spanish, BuildArticleRegex(@"el|la|los|las|un|una") },
            { Language.SpanishLatino, BuildArticleRegex(@"el|la|los|las|un|una") },
        };

        public static string Normalize(string title, int tvdbId)
        {
            return Normalize(title, tvdbId, Language.English);
        }

        public static string Normalize(string title, int tvdbId, Language language)
        {
            if (PreComputedTitles.TryGetValue(tvdbId, out var value))
            {
                return value;
            }

            if (language != null && ArticleRegexes.TryGetValue(language, out var articleRegex))
            {
                title = articleRegex.Replace(title, string.Empty);
            }

            return Parser.Parser.NormalizeTitle(title).ToLower();
        }

        private static Regex BuildArticleRegex(string articles, string elidedArticles = null)
        {
            var pattern = $@"^(?:(?:{articles})\s+";

            if (elidedArticles != null)
            {
                pattern += $@"|(?:{elidedArticles})['\u2019]";
            }

            return new Regex(pattern + @")(?=\w)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        }
    }
}
