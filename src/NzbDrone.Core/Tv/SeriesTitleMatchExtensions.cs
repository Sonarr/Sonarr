using System.Collections.Generic;
using System.Linq;

namespace NzbDrone.Core.Tv
{
    public static class SeriesTitleMatchExtensions
    {
        // Title matches win over original title matches, which win over English title matches
        public static List<Series> SelectBestTitleMatches(this List<Series> series, string cleanTitle)
        {
            var matches = series.Where(s => s.CleanTitle == cleanTitle).ToList();

            if (matches.Count == 0)
            {
                matches = series.Where(s => s.CleanOriginalTitle == cleanTitle).ToList();
            }

            if (matches.Count == 0)
            {
                matches = series.Where(s => s.CleanEnglishTitle == cleanTitle).ToList();
            }

            return matches;
        }

        public static bool MatchesOnlyEnglishTitle(this Series series, string cleanTitle)
        {
            return series.CleanEnglishTitle == cleanTitle &&
                   series.CleanTitle != cleanTitle &&
                   series.CleanOriginalTitle != cleanTitle;
        }
    }
}
