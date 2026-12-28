using System.Collections.Generic;
using System.Linq;
using Dapper;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Tv
{
    public interface ISeriesRepository : IBasicRepository<Series>
    {
        bool SeriesPathExists(string path);
        List<Series> FindAllByTitle(string cleanTitle);
        List<Series> FindAllByTitle(string cleanTitle, int year);
        List<Series> FindAllByEnglishTitle(string cleanTitle);
        List<Series> FindAllByEnglishTitle(string cleanTitle, int year);
        List<Series> FindByTitleInexact(string cleanTitle);
        Series FindByTvdbId(int tvdbId);
        List<Series> FindByTvRageId(int tvRageId);
        List<Series> FindByImdbId(string imdbId);
        List<Series> FindByTmdbId(int tmdbId);
        Series FindByPath(string path);
        List<Series> FindByIds(List<int> ids);
        List<Series> FindByStatus(SeriesStatusType status);
        Dictionary<int, int> AllSeriesTvdbIds();
        Dictionary<int, string> AllSeriesPaths();
        Dictionary<int, List<int>> AllSeriesTags();
        Dictionary<int, int> AllSeriesQualityProfiles();
    }

    public class SeriesRepository : BasicRepository<Series>, ISeriesRepository
    {
        public SeriesRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public bool SeriesPathExists(string path)
        {
            return Query(c => c.Path == path).Any();
        }

        public List<Series> FindAllByTitle(string cleanTitle)
        {
            cleanTitle = cleanTitle.ToLowerInvariant();

            var series = Query(s => s.CleanOriginalTitle == cleanTitle || s.CleanTitle == cleanTitle)
                                        .ToList();

            return PreferCleanTitleMatches(series, cleanTitle);
        }

        public List<Series> FindAllByTitle(string cleanTitle, int year)
        {
            cleanTitle = cleanTitle.ToLowerInvariant();

            var series = Query(s => (s.CleanOriginalTitle == cleanTitle || s.CleanTitle == cleanTitle) && s.Year == year).ToList();

            return PreferCleanTitleMatches(series, cleanTitle);
        }

        public List<Series> FindAllByEnglishTitle(string cleanTitle)
        {
            if (cleanTitle.IsNullOrWhiteSpace())
            {
                return new List<Series>();
            }

            return Query(EnglishTitleBuilder(cleanTitle));
        }

        public List<Series> FindAllByEnglishTitle(string cleanTitle, int year)
        {
            if (cleanTitle.IsNullOrWhiteSpace())
            {
                return new List<Series>();
            }

            return Query(EnglishTitleBuilder(cleanTitle).Where<Series>(s => s.Year == year));
        }

        public List<Series> FindByTitleInexact(string cleanTitle)
        {
            var parameters = new { cleanTitle = cleanTitle, englishId = Language.English.Id };
            var builder = Builder().Where($"(instr(@cleanTitle, \"Series\".\"CleanOriginalTitle\") OR instr(@cleanTitle, \"Series\".\"CleanTitle\") OR {EnglishTitleExists("instr(@cleanTitle, \"SeriesTranslations\".\"CleanTitle\") > 0")})", parameters);

            if (_database.DatabaseType == DatabaseType.PostgreSQL)
            {
                builder = Builder().Where($"((strpos(@cleanTitle, \"Series\".\"CleanOriginalTitle\") > 0) OR (strpos(@cleanTitle, \"Series\".\"CleanTitle\") > 0) OR {EnglishTitleExists("strpos(@cleanTitle, \"SeriesTranslations\".\"CleanTitle\") > 0")})", parameters);
            }

            return Query(builder).ToList();
        }

        public Series FindByTvdbId(int tvdbId)
        {
            return Query(s => s.TvdbId == tvdbId).SingleOrDefault();
        }

        public List<Series> FindByTvRageId(int tvRageId)
        {
            return Query(s => s.TvRageId == tvRageId).ToList();
        }

        public List<Series> FindByImdbId(string imdbId)
        {
            return Query(s => s.ImdbId == imdbId).ToList();
        }

        public List<Series> FindByTmdbId(int tmdbId)
        {
            return Query(s => s.TmdbId == tmdbId).ToList();
        }

        public Series FindByPath(string path)
        {
            return Query(s => s.Path == path)
                        .FirstOrDefault();
        }

        public List<Series> FindByIds(List<int> ids)
        {
            return Query(s => ids.Contains(s.Id));
        }

        public List<Series> FindByStatus(SeriesStatusType status)
        {
            return Query(s => s.Status == status);
        }

        public Dictionary<int, int> AllSeriesTvdbIds()
        {
            using (var conn = _database.OpenConnection())
            {
                var strSql = "SELECT \"Id\" AS Key, \"TvdbId\" AS Value FROM \"Series\"";
                return conn.Query<KeyValuePair<int, int>>(strSql).ToDictionary(x => x.Key, x => x.Value);
            }
        }

        public Dictionary<int, string> AllSeriesPaths()
        {
            using (var conn = _database.OpenConnection())
            {
                var strSql = "SELECT \"Id\" AS Key, \"Path\" AS Value FROM \"Series\"";
                return conn.Query<KeyValuePair<int, string>>(strSql).ToDictionary(x => x.Key, x => x.Value);
            }
        }

        public Dictionary<int, List<int>> AllSeriesTags()
        {
            using (var conn = _database.OpenConnection())
            {
                var strSql = "SELECT \"Id\" AS Key, \"Tags\" AS Value FROM \"Series\" WHERE \"Tags\" IS NOT NULL";
                return conn.Query<KeyValuePair<int, List<int>>>(strSql).ToDictionary(x => x.Key, x => x.Value);
            }
        }

        public Dictionary<int, int> AllSeriesQualityProfiles()
        {
            using (var conn = _database.OpenConnection())
            {
                var strSql = "SELECT \"Id\" AS Key, \"QualityProfileId\" AS Value FROM \"Series\"";
                return conn.Query<KeyValuePair<int, int>>(strSql).ToDictionary(x => x.Key, x => x.Value);
            }
        }

        private SqlBuilder EnglishTitleBuilder(string cleanTitle)
        {
            return Builder().Where("\"Series\".\"Id\" IN (SELECT \"SeriesId\" FROM \"SeriesTranslations\" WHERE \"Language\" = @englishId AND \"CleanTitle\" = @cleanTitle)",
                new { cleanTitle = cleanTitle.ToLowerInvariant(), englishId = Language.English.Id });
        }

        // An empty title is found in every string, so it must be excluded
        private static string EnglishTitleExists(string condition)
        {
            return "EXISTS (SELECT 1 FROM \"SeriesTranslations\" WHERE \"SeriesTranslations\".\"SeriesId\" = \"Series\".\"Id\" " +
                   $"AND \"SeriesTranslations\".\"Language\" = @englishId AND \"SeriesTranslations\".\"CleanTitle\" <> '' AND {condition})";
        }

        private List<Series> PreferCleanTitleMatches(List<Series> series, string cleanTitle)
        {
            if (series.Count <= 1)
            {
                return series;
            }

            var exactMatches = series.Where(s => s.CleanTitle == cleanTitle).ToList();

            return exactMatches.Count > 0 ? exactMatches : series;
        }
    }
}
