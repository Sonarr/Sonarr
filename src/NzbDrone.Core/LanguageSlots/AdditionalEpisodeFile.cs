using NzbDrone.Core.Datastore;

namespace NzbDrone.Core.LanguageSlots
{
    // Links an episode to an extra file when the series keeps one file per wanted language.
    // Episode.EpisodeFileId stays the primary file, so everything that only knows about one file keeps working.
    public class AdditionalEpisodeFile : ModelBase
    {
        public int SeriesId { get; set; }
        public int EpisodeId { get; set; }
        public int EpisodeFileId { get; set; }
    }
}
