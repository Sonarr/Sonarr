using System.Collections.Generic;
using NzbDrone.Common.Extensions;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Languages;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.Tv
{
    public interface ISeriesTranslationRepository : IBasicRepository<SeriesTranslation>
    {
        List<SeriesTranslation> GetTranslations(int seriesId);
        List<SeriesTranslation> FindByTitle(string cleanTitle, Language language);
        List<SeriesTranslation> FindByTitleInexact(string cleanTitle, Language language);
        void DeleteTranslations(List<int> seriesIds);
    }

    public class SeriesTranslationRepository : BasicRepository<SeriesTranslation>, ISeriesTranslationRepository
    {
        public SeriesTranslationRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public List<SeriesTranslation> GetTranslations(int seriesId)
        {
            return Query(c => c.SeriesId == seriesId);
        }

        public List<SeriesTranslation> FindByTitle(string cleanTitle, Language language)
        {
            if (cleanTitle.IsNullOrWhiteSpace())
            {
                return new List<SeriesTranslation>();
            }

            cleanTitle = cleanTitle.ToLowerInvariant();

            return Query(t => t.CleanTitle == cleanTitle && t.Language == language);
        }

        public List<SeriesTranslation> FindByTitleInexact(string cleanTitle, Language language)
        {
            var condition = _database.DatabaseType == DatabaseType.PostgreSQL
                ? "strpos(@cleanTitle, \"SeriesTranslations\".\"CleanTitle\") > 0"
                : "instr(@cleanTitle, \"SeriesTranslations\".\"CleanTitle\")";

            // An empty title is found in every string, so it must be excluded
            return Query(Builder().Where<SeriesTranslation>(t => t.Language == language && t.CleanTitle != "")
                                  .Where(condition, new { cleanTitle }));
        }

        public void DeleteTranslations(List<int> seriesIds)
        {
            Delete(t => seriesIds.Contains(t.SeriesId));
        }
    }
}
