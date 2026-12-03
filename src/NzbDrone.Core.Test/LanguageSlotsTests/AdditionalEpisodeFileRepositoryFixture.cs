using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Languages;
using NzbDrone.Core.LanguageSlots;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.Qualities;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Core.Tv;

namespace NzbDrone.Core.Test.LanguageSlotsTests
{
    [TestFixture]
    public class AdditionalEpisodeFileRepositoryFixture : DbTest<AdditionalEpisodeFileRepository, AdditionalEpisodeFile>
    {
        private EpisodeFile _english;
        private EpisodeFile _danish;
        private Episode _episode;

        [SetUp]
        public void Setup()
        {
            _english = Db.Insert(Builder<EpisodeFile>.CreateNew()
                .With(f => f.SeriesId = 1)
                .With(f => f.Languages = new List<Language> { Language.English })
                .With(f => f.Quality = new QualityModel())
                .BuildNew());

            _danish = Db.Insert(Builder<EpisodeFile>.CreateNew()
                .With(f => f.SeriesId = 1)
                .With(f => f.Languages = new List<Language> { Language.Danish })
                .With(f => f.Quality = new QualityModel())
                .BuildNew());

            _episode = Db.Insert(Builder<Episode>.CreateNew()
                .With(e => e.SeriesId = 1)
                .With(e => e.EpisodeFileId = _english.Id)
                .BuildNew());

            Subject.Insert(new AdditionalEpisodeFile { SeriesId = 1, EpisodeId = _episode.Id, EpisodeFileId = _danish.Id });
        }

        [Test]
        public void should_get_links_by_series_episode_and_file()
        {
            Subject.GetBySeries(1).Should().HaveCount(1);
            Subject.GetBySeries(2).Should().BeEmpty();
            Subject.GetByEpisodeIds(new List<int> { _episode.Id }).Should().ContainSingle(l => l.EpisodeFileId == _danish.Id);
            Subject.GetByEpisodeIds(new List<int>()).Should().BeEmpty();
            Subject.GetByEpisodeFileId(_danish.Id).Should().ContainSingle(l => l.EpisodeId == _episode.Id);
        }

        [Test]
        public void should_lazy_load_episodes_of_additional_file()
        {
            var file = Db.All<EpisodeFile>().Single(f => f.Id == _danish.Id);

            file.Episodes.Value.Should().ContainSingle(e => e.Id == _episode.Id);
        }

        [Test]
        public void should_still_lazy_load_episodes_of_primary_file()
        {
            var file = Db.All<EpisodeFile>().Single(f => f.Id == _english.Id);

            file.Episodes.Value.Should().ContainSingle(e => e.Id == _episode.Id);
        }

        [Test]
        public void should_delete_for_series()
        {
            Subject.DeleteForSeriesIds(new List<int> { 1 });

            AllStoredModels.Should().BeEmpty();
        }
    }
}
