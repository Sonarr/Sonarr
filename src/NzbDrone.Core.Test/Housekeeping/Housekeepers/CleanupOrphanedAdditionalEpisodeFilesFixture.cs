using System.Collections.Generic;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Housekeeping.Housekeepers;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.Housekeeping.Housekeepers
{
    [TestFixture]
    public class CleanupOrphanedAdditionalEpisodeFilesFixture : DbTest<CleanupOrphanedAdditionalEpisodeFiles, AdditionalEpisodeFile>
    {
        private EpisodeFile GivenEpisodeFile()
        {
            var episodeFile = Builder<EpisodeFile>.CreateNew()
                .With(h => h.Languages = new List<Language> { Language.Danish })
                .With(h => h.Quality = new QualityModel())
                .BuildNew();

            return Db.Insert(episodeFile);
        }

        private Episode GivenEpisode(int episodeFileId)
        {
            var episode = Builder<Episode>.CreateNew()
                .With(e => e.EpisodeFileId = episodeFileId)
                .BuildNew();

            return Db.Insert(episode);
        }

        [Test]
        public void should_delete_link_without_episode()
        {
            var file = GivenEpisodeFile();

            Db.Insert(new AdditionalEpisodeFile { SeriesId = 1, EpisodeId = 1000, EpisodeFileId = file.Id });

            Subject.Clean();
            AllStoredModels.Should().BeEmpty();
        }

        [Test]
        public void should_delete_link_without_episode_file()
        {
            var episode = GivenEpisode(0);

            Db.Insert(new AdditionalEpisodeFile { SeriesId = 1, EpisodeId = episode.Id, EpisodeFileId = 1000 });

            Subject.Clean();
            AllStoredModels.Should().BeEmpty();
        }

        [Test]
        public void should_delete_link_to_primary_file()
        {
            var file = GivenEpisodeFile();
            var episode = GivenEpisode(file.Id);

            Db.Insert(new AdditionalEpisodeFile { SeriesId = 1, EpisodeId = episode.Id, EpisodeFileId = file.Id });

            Subject.Clean();
            AllStoredModels.Should().BeEmpty();
        }

        [Test]
        public void should_keep_valid_link()
        {
            var primary = GivenEpisodeFile();
            var additional = GivenEpisodeFile();
            var episode = GivenEpisode(primary.Id);

            Db.Insert(new AdditionalEpisodeFile { SeriesId = 1, EpisodeId = episode.Id, EpisodeFileId = additional.Id });

            Subject.Clean();
            AllStoredModels.Should().HaveCount(1);
        }
    }
}
