using System.Collections.Generic;
using System.Linq;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Messaging.Events;

namespace NzbDrone.Core.LanguageSlots
{
    public interface IAdditionalEpisodeFileRepository : IBasicRepository<AdditionalEpisodeFile>
    {
        List<AdditionalEpisodeFile> GetBySeries(int seriesId);
        List<AdditionalEpisodeFile> GetByEpisodeIds(List<int> episodeIds);
        List<AdditionalEpisodeFile> GetByEpisodeFileId(int episodeFileId);
        void DeleteForSeriesIds(List<int> seriesIds);
    }

    public class AdditionalEpisodeFileRepository : BasicRepository<AdditionalEpisodeFile>, IAdditionalEpisodeFileRepository
    {
        public AdditionalEpisodeFileRepository(IMainDatabase database, IEventAggregator eventAggregator)
            : base(database, eventAggregator)
        {
        }

        public List<AdditionalEpisodeFile> GetBySeries(int seriesId)
        {
            return Query(l => l.SeriesId == seriesId);
        }

        public List<AdditionalEpisodeFile> GetByEpisodeIds(List<int> episodeIds)
        {
            if (!episodeIds.Any())
            {
                return new List<AdditionalEpisodeFile>();
            }

            return Query(l => episodeIds.Contains(l.EpisodeId));
        }

        public List<AdditionalEpisodeFile> GetByEpisodeFileId(int episodeFileId)
        {
            return Query(l => l.EpisodeFileId == episodeFileId);
        }

        public void DeleteForSeriesIds(List<int> seriesIds)
        {
            Delete(l => seriesIds.Contains(l.SeriesId));
        }
    }
}
