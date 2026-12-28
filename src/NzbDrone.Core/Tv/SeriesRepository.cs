using System.Collections.Generic;
using System.Linq;
using Dapper;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Tv
{
    public interface ISeriesRepository : IBasicRepository<Series>
    {
        bool SeriesPathExists(string path);
        List<Series> FindAllByTitle(string cleanTitle);
        List<Series> FindAllByTitle(string cleanTitle, int year);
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

            var series = Query(s => s.CleanOriginalTitle == cleanTitle || s.CleanTitle == cleanTitle || s.CleanEnglishTitle == cleanTitle)
                                        .ToList();

            return PreferBestTitleMatches(series, cleanTitle);
        }

        public List<Series> FindAllByTitle(string cleanTitle, int year)
        {
            cleanTitle = cleanTitle.ToLowerInvariant();

            var series = Query(s => (s.CleanOriginalTitle == cleanTitle || s.CleanTitle == cleanTitle || s.CleanEnglishTitle == cleanTitle) && s.Year == year).ToList();

            return PreferBestTitleMatches(series, cleanTitle);
        }

        public List<Series> FindByTitleInexact(string cleanTitle)
        {
            var builder = Builder().Where($"(instr(@cleanTitle, \"Series\".\"CleanOriginalTitle\") OR instr(@cleanTitle, \"Series\".\"CleanTitle\") OR (\"Series\".\"CleanEnglishTitle\" <> '' AND instr(@cleanTitle, \"Series\".\"CleanEnglishTitle\")))", new { cleanTitle = cleanTitle });

            if (_database.DatabaseType == DatabaseType.PostgreSQL)
            {
                builder = Builder().Where($"((strpos(@cleanTitle, \"Series\".\"CleanOriginalTitle\") > 0) OR (strpos(@cleanTitle, \"Series\".\"CleanTitle\") > 0) OR (\"Series\".\"CleanEnglishTitle\" <> '' AND strpos(@cleanTitle, \"Series\".\"CleanEnglishTitle\") > 0))", new { cleanTitle = cleanTitle });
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

        private List<Series> PreferBestTitleMatches(List<Series> series, string cleanTitle)
        {
            if (series.Count <= 1)
            {
                return series;
            }

            var bestMatches = series.SelectBestTitleMatches(cleanTitle);

            return bestMatches.Count > 0 ? bestMatches : series;
        }
    }
}
